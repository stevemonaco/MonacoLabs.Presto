using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Shaders;

namespace PrestoGallery.Showcase.Pages;

/// <summary>
/// <see cref="Glass"/> over live content: a player bar on a scrolling photo wall, a lens to drag, a toolbar whose button sheds drops in a
/// <see cref="GlassGroup"/>, a pane with every property to tune and one drawn by programs of the gallery's own.
/// </summary>
public partial class GlassPage : ShowcasePage
{
    public static readonly FuncValueConverter<double, Color> SmokeAt = new(Darkened);
    public static readonly FuncValueConverter<double, CornerRadius> Rounded = new(radius => new(radius));

    // Dark enough for Palette.Ink to keep a contrast of 4.5:1 over a white backdrop.
    public static readonly Color Smoke = Darkened(.64);
    public static readonly IBrush Cover = Palette.HueGradient(190).ToImmutable();

    // Decoded near the size they show at: three 1920 px photos fill Skia's default GPU cache of 29 MB, and are then uploaded anew every frame.
    public static readonly Bitmap HarborTile = Tile("port-blanc.jpg");
    public static readonly Bitmap SunsetTile = Tile("margarita-sunset.jpg");
    public static readonly Bitmap SteppeTile = Tile("mongolia.jpg");

    private static readonly Color[] DropColors = [Tinted(Palette.Coral), Tinted(Palette.Amber), Tinted(Palette.Accent)];

    private static readonly AvaloniaProperty[] Look =
    [
        WidthProperty, HeightProperty, Glass.CornerRadiusProperty, Glass.ThicknessProperty, Glass.BevelProperty, Glass.DispersionProperty,
        Glass.FrostProperty, Glass.TintProperty, Glass.RimProperty, Glass.LightAngleProperty,
    ];

    // The values of the sliders, in the order of Look.
    private static readonly Dictionary<string, double[]> LookValues = new()
    {
        ["Slab"] = [460, 260, 48, 44, 40, .25, 0, .12, .8, 225],
        ["Frosted"] = [560, 300, 36, 20, 24, .1, 16, .3, .6, 225],
        ["Prism"] = [520, 220, 20, 90, 110, 1, 0, .04, 1, 300],
        ["Bubble"] = [320, 320, 160, 70, 160, .15, 0, 0, 1, 235],
        ["Smoked"] = [620, 180, 90, 60, 60, .3, 5, .62, .5, 200],
    };

    private static readonly Dictionary<string, GlassSample> Samples = new()
    {
        ["Rain"] = new("rainy-window.sksl", "amount", 0, 1, .6),
        ["Water"] = new("shallow-water.sksl", "height", 0, 60, 28),
        ["Fluted"] = new("fluted-glass.sksl", "rib", 8, 80, 32),
    };

    private const double EdgeBand = 12;

    private static readonly Cursor Move = new(StandardCursorType.SizeAll);

    // By the side of the pane, as the signs of X and Y from its middle.
    private static readonly Dictionary<Vector, Cursor> EdgeCursors = new()
    {
        [new(-1, 0)] = new(StandardCursorType.SizeWestEast),
        [new(1, 0)] = new(StandardCursorType.SizeWestEast),
        [new(0, -1)] = new(StandardCursorType.SizeNorthSouth),
        [new(0, 1)] = new(StandardCursorType.SizeNorthSouth),
        [new(-1, -1)] = new(StandardCursorType.TopLeftCorner),
        [new(1, -1)] = new(StandardCursorType.TopRightCorner),
        [new(-1, 1)] = new(StandardCursorType.BottomLeftCorner),
        [new(1, 1)] = new(StandardCursorType.BottomRightCorner),
    };

    private readonly Slider[] _look;

    private ShaderEffect? _effect;
    private Animation? _time;
    private GlassSample _sample = Samples["Rain"];
    private bool _open;
    private Vector _pulled;
    private Vector _grab;

    public GlassPage()
    {
        InitializeComponent();
        _look = [WidthSlider, HeightSlider, CornerSlider, ThicknessSlider, BevelSlider, DispersionSlider, FrostSlider, TintSlider, RimSlider, LightAngleSlider];
        ToolbarCode.CSharp = string.Join("\n\n", Snippets.GlassPick, Snippets.GlassSpread);
        Tuned.PropertyChanged += TunedChanged;
        PrintLook();
        Tuned.AddHandler(PointerPressedEvent, TunedPressed, RoutingStrategies.Tunnel);
        Tuned.PointerMoved += TunedMoved;
    }

    protected override void OnAttached()
    {
        Wall.IsPaused = Presto.Defaults.ReducedMotion;
        _open = false;
        foreach (var drop in Drops.Children)
            drop.IsEnabled = false;
        Scope.Execute(_ => Spread(false).Complete());
        LensCode.CSharp = Snippet.Of(PrestoAvalonia.CreateDraggable(Lens, new() { Container = Table })).Code;
        PrestoAvalonia.CreateDraggable(Tuned, new() { Container = Bench, Cursor = new() { Enabled = false } });
        Show(_sample);
    }

    private static Bitmap Tile(string file)
    {
        using var photo = AssetLoader.Open(new Uri($"avares://PrestoGallery/Assets/Photos/{file}"));
        return Bitmap.DecodeToWidth(photo, 800);
    }

    private static Color Darkened(double alpha) => new((byte)Math.Round(alpha * 255), Palette.Background.Color.R, Palette.Background.Color.G, Palette.Background.Color.B);

    private static Color Tinted(ISolidColorBrush brush) => new(0xB0, brush.Color.R, brush.Color.G, brush.Color.B);

    private void PlayClicked(object? sender, RoutedEventArgs e) => Wall.IsPaused = !Wall.IsPaused;

    private void TabClicked(object? sender, RoutedEventArgs e)
    {
        var tab = Tabs.Children.IndexOf((Button)sender!);
        Scope.Execute(_ => Pick(tab));
    }

    #region snippet GlassPick
    // The lens is a Glass like any other, so it slides and stretches on X and ScaleX.
    private void Pick(int tab)
    {
        Picker.Animate(b => b.X(tab * 72).Ease(Eases.Spring(bounce: .3, duration: 500)).WhenReduced(still => still.X(tab * 72).Duration(0)));
        Picker.Animate(b => b.ScaleX(k => k.To(1.3, duration: 160).To(1, duration: 380)).ScaleY(k => k.To(.9, duration: 160).To(1, duration: 380))
            .Ease(Eases.OutQuad).WhenReduced(still => still.ScaleX(1).ScaleY(1).Duration(0)));
        for (var i = 0; i < Places.Children.Count; i++)
            Places.Children[i].Animate(b => b.Opacity(i == tab ? 1 : 0).Duration(450).Ease(Eases.InOutQuad));
    }
    #endregion

    private void MoreClicked(object? sender, RoutedEventArgs e)
    {
        _open = !_open;
        foreach (var drop in Drops.Children)
            drop.IsEnabled = _open;
        Scope.Execute(_ => Spread(_open));
    }

    #region snippet GlassSpread
    // The group draws the shape its panels make wherever they are: a drop waits small inside the button and only has to rise.
    private Animation Spread(bool open)
    {
        FunctionValue y = (_, i, _) => open ? -78 - (72 * i) : 0;
        Plus.Animate(b => b.Rotate(open ? 135 : 0).Ease(Eases.Spring(bounce: .3, duration: 500)).WhenReduced(still => still.Rotate(open ? 135 : 0).Duration(0)));
        Presto.Build().Opacity(open ? 1 : 0).Duration(open ? 250 : 120).Delay(open ? 160 : 0).Animate(Drops.Children.Select(drop => ((Glass)drop).Child!));
        return Presto.Build().Y(y).Scale(open ? 1 : .2).Delay(Presto.Stagger(open ? 70 : 30)).Ease(Eases.Spring(bounce: open ? .3 : 0, duration: 620))
            .WhenReduced(still => still.Y(y).Scale(open ? 1 : .2).Delay(0).Duration(0))
            .Animate(Drops.Children);
    }
    #endregion

    private void DropClicked(object? sender, RoutedEventArgs e)
    {
        var drop = (Glass)((Button)sender!).Parent!;
        var color = DropColors[Drops.Children.IndexOf(drop)];
        drop.Animate(b => b.Property(Glass.TintProperty, (drop.Tint == color ? Smoke : color).ToString()).Duration(250));
    }

    private void LookClicked(object? sender, RoutedEventArgs e)
    {
        var values = LookValues[(string)((Button)sender!).Content!];
        Scope.Execute(_ =>
        {
            for (var i = 0; i < _look.Length; i++)
                _look[i].Animate(b => b.Property(RangeBase.ValueProperty, values[i]).Duration(700).Ease(Eases.InOutCubic).WhenReduced(still => still.Property(RangeBase.ValueProperty, values[i]).Duration(0)));
        });
    }

    // A press on an edge resizes, so it must not reach the draggable, which listens as the press bubbles.
    private void TunedPressed(object? sender, PointerPressedEventArgs e)
    {
        _pulled = e.Properties.IsLeftButtonPressed ? EdgeAt(e.GetPosition(Tuned)) : default;
        if (_pulled == default)
            return;
        var from = e.GetPosition(Bench) - Middle();
        _grab = new Vector(Tuned.Bounds.Width / 2, Tuned.Bounds.Height / 2) - new Vector(from.X * _pulled.X, from.Y * _pulled.Y);
        e.Pointer.Capture(Tuned);
        e.PreventGestureRecognition();
        e.Handled = true;
    }

    // The pane grows around its middle, so the edge under the pointer is half its size away from there.
    private void TunedMoved(object? sender, PointerEventArgs e)
    {
        if (e.Pointer.Captured is null)
        {
            Tuned.Cursor = EdgeCursors.GetValueOrDefault(EdgeAt(e.GetPosition(Tuned)), Move);
            return;
        }
        if (e.Pointer.Captured != Tuned || _pulled == default)
            return;
        var to = e.GetPosition(Bench) - Middle();
        if (_pulled.X != 0)
            WidthSlider.Value = ((to.X * _pulled.X) + _grab.X) * 2;
        if (_pulled.Y != 0)
            HeightSlider.Value = ((to.Y * _pulled.Y) + _grab.Y) * 2;
        e.Handled = true;
    }

    private Point Middle() => Tuned.TranslatePoint(new Point(Tuned.Bounds.Width / 2, Tuned.Bounds.Height / 2), Bench)!.Value;

    // The side or corner the point is within EdgeBand of, measured from the drawn outline; (0, 0) further in.
    private Vector EdgeAt(Point point)
    {
        var half = new Vector(Tuned.Bounds.Width / 2, Tuned.Bounds.Height / 2);
        Vector from = point - (Point)half;
        var radius = Math.Min(Tuned.CornerRadius.TopLeft, Math.Min(half.X, half.Y));
        var (x, y) = (Math.Abs(from.X) - half.X + radius, Math.Abs(from.Y) - half.Y + radius);
        var outside = new Vector(Math.Max(0, x), Math.Max(0, y)).Length + Math.Min(0, Math.Max(x, y)) - radius;
        if (outside < -EdgeBand)
            return default;

        // A sharp corner still gets a corner's worth of room.
        var room = Math.Max(0, (EdgeBand * 2) - radius);
        var normal = new Vector(Math.Max(0, x + room), Math.Max(0, y + room));
        var least = normal.Length * Math.Sin(Math.PI / 8);
        return new(normal.X > least ? Math.Sign(from.X) : 0, normal.Y > least ? Math.Sign(from.Y) : 0);
    }

    private void TunedChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (Look.Contains(e.Property))
            PrintLook();
    }

    private void PrintLook()
    {
        var values = Look.Select(property => $"{property.Name}=\"{Tuned.GetValue(property) switch
        {
            double number => number.ToString("0.##", CultureInfo.InvariantCulture),
            CornerRadius corners => corners.TopLeft.ToString("0.##", CultureInfo.InvariantCulture),
            var color => color,
        }}\"");
        TunedCode.Code = $"<presto:Glass {string.Join("\n              ", values.Chunk(5).Select(line => string.Join(' ', line)))} />";
    }

    private void ProgramClicked(object? sender, RoutedEventArgs e)
    {
        var sample = Samples[(string)((Button)sender!).Content!];
        if (sample != _sample)
            Scope.Execute(_ => Show(sample));
    }

    private void Show(GlassSample sample)
    {
        _sample = sample;
        _time?.Cancel();
        (_effect, _time) = (null, null);
        (Knob.Minimum, Knob.Maximum, Knob.Value) = (sample.Minimum, sample.Maximum, sample.Value);
        Fit(sample.Program, sample.Uniform, sample.Value);
        KnobText.Text = $"{sample.Uniform} {Knob.Value:0.##}";
        (ProgramSource.Header, ProgramSource.Code) = ($"Assets/Shaders/{sample.Asset}", sample.Program.Source);
    }

    #region snippet GlassProgram
    // The program declares "uniform shader content", the live backdrop; its other uniforms are set and animated by name.
    private void Fit(ShaderProgram program, string uniform, double value)
    {
        _effect = new ShaderEffect(program) { [uniform] = value };
        Pane.ShaderEffect = _effect;
        if (program.Uniforms.Any(declared => declared.Name == "time"))
        {
            _time = Presto.Animate(_effect, b => b.Property("time", from: 10, to: 610).Duration(600_000).Ease(Eases.None).Loop()
                .WhenReduced(still => still.Property("time", 10).Duration(0).Loop(false)));
        }
    }

    private void KnobChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        if (_effect is null)
            return;
        _effect[_sample.Uniform] = e.NewValue;
        KnobText.Text = $"{_sample.Uniform} {e.NewValue:0.##}";
    }
    #endregion

    private sealed class GlassSample(string asset, string uniform, double minimum, double maximum, double value)
    {
        private readonly Lazy<ShaderProgram> _program = new(() => ShaderProgram.Load(new($"avares://PrestoGallery/Assets/Shaders/{asset}")));

        public string Asset => asset;

        public string Uniform => uniform;

        public double Minimum => minimum;

        public double Maximum => maximum;

        public double Value => value;

        public ShaderProgram Program => _program.Value;
    }
}
