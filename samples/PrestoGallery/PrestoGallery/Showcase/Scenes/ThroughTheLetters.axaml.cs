using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using static PrestoGallery.Showcase.Cards.Ornament;

namespace PrestoGallery.Showcase.Scenes;

/// <summary>A train window in the shape of a word, cut through a thick sheet for a viewer the pointer moves, with <see cref="TrainLand"/> going by behind it.</summary>
public partial class ThroughTheLetters : UserControl
{
    private static readonly FontFamily Archivo = new("avares://PrestoGallery/Assets/Fonts/Archivo#Archivo");

    private bool _inView = true;

    public ThroughTheLetters()
    {
        InitializeComponent();
        Lay();
        Pause.IsCheckedChanged += (_, _) => Run();
        EffectiveViewportChanged += (_, e) =>
        {
            var seen = e.EffectiveViewport.Intersect(new Rect(Bounds.Size));
            _inView = seen is { Width: > 0, Height: > 0 };
            Run();
        };
    }

    /// <summary>The cut-out, centered in the 1040 by 520 sheet.</summary>
    public static Geometry Word { get; } = Centered(PrestoAvalonia.TextOutline("DAWN", new Typeface(Archivo, weight: FontWeight.Bold, stretch: FontStretch.ExtraCondensed), 455));

    private IEnumerable<Marquee> Strips => Land.Children.Cast<Marquee>();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Look();
        Presto.Engine.ReducedMotionChanged += FollowReducedMotion;
        FollowReducedMotion(Presto.Engine);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Presto.Engine.ReducedMotionChanged -= FollowReducedMotion;
    }

    private static Geometry Centered(Geometry word) => At(word, 520 - word.Bounds.Center.X, 260 - word.Bounds.Center.Y);

    #region snippet ThroughTheLettersTrain
    // The walls and the land follow the same two values, so they cannot disagree about where the viewer is.
    private void Look()
    {
        var across = PrestoAvalonia.ParallaxValue(Sight, Orientation.Horizontal);
        var up = PrestoAvalonia.ParallaxValue(Sight, Orientation.Vertical).Map(lean => lean * WindowCamera.Rise / WindowCamera.Reach);
        Parallax.SetShiftX(Scene, across);
        Parallax.SetShiftY(Scene, up);
        Follow.Bind(Walls, CutOut.ShiftXProperty, across);
        Follow.Bind(Walls, CutOut.ShiftYProperty, up);
    }

    private void Lay()
    {
        foreach (var land in TrainLand.Strips)
        {
            var strip = new Marquee { Speed = land.Speed, Gap = 0, PauseOnHover = false, Margin = WindowCamera.Overhang, Content = land, ContentTemplate = TrainLand.Drawing };
            Parallax.SetDepth(strip, land.Depth);
            Land.Children.Add(strip);
        }
    }

    // A Marquee goes on ticking in a scroller when nobody can see it.
    private void Run()
    {
        foreach (var strip in Strips) strip.IsPaused = Pause.IsChecked == true || !_inView;
    }
    #endregion

    private void FollowReducedMotion(Engine engine)
    {
        Pause.IsVisible = !engine.Defaults.ReducedMotion;
        // A Marquee at rest reads the flag again only when it is arranged.
        foreach (var strip in Strips) strip.InvalidateArrange();
    }
}
