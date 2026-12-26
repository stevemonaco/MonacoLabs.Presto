using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Shaders;
using MonacoLabs.Presto.Values;
using static MonacoLabs.Presto.PrestoKeys;

namespace PrestoGallery.Showcase.Pages;

/// <summary>
/// Paper lanterns on a night lake. Their own motion is <see cref="Composition.Additive"/> on the transform's X, Y and Rotate:
/// a formation home plus endless loops. Ripples, gusts and stirs layer <see cref="Composition.Offset"/> on top, and each
/// lantern has a hidden ghost that gets the same additive motion and never an offset.
/// </summary>
public partial class LanternLakePage : ShowcasePage
{
    private const int LanternCount = 48;
    private const int Seed = 11;
    private const double StageWidth = 960;
    private const double FarY = 70;
    private const double NearY = 460;
    private const double LanternWidth = 22;
    private const double LanternHeight = 30;
    private const double HaloSize = 72;
    private const double HaloOpacity = .55;
    private const double StreakWidth = 22;
    private const double StreakHeight = 96;
    private const double PoolDim = .3;
    private const double PoolLit = .8;
    private const double SwayAngle = 4;
    private const double FormationDuration = 1400;
    private const double FormationSweep = 360;
    private const double RippleReach = 260;
    private const double WaveSpeed = .6;
    private const double RippleLift = 26;
    private const double RipplePush = 16;
    private const double RippleTilt = 10;
    private const double GustPush = 40;
    private const double GustLean = 12;
    private const double GustSweep = 700;
    private const double StirStep = 6;
    private const double StirReach = 90;
    private const int RippleSlots = 4;
    private const int GustSlots = 2;
    private const double RippleLife = 700;
    private const double GustLife = GustSweep + 360 + 900;

    private static readonly Point[][] Layouts = [Scatter(), River(), Ring(), Heart()];
    private static readonly (Point At, double Spread)[] Washes = [.. Layouts.Select(WashOver)];

    /// <summary>The night water under the lanterns, which the Desktop head can warm.</summary>
    public static readonly ShaderProgram WaterProgram = ShaderProgram.Load(new("avares://PrestoGallery/Assets/Shaders/lake.sksl"));

    private static readonly ShaderProgram BandsProgram = ShaderProgram.Load(new("avares://PrestoGallery/Assets/Shaders/lake-bands.sksl"));

    private readonly Panel[] _lanterns = new Panel[LanternCount];
    private readonly Ellipse[] _halos = new Ellipse[LanternCount];
    private readonly Border[] _bodies = new Border[LanternCount];
    private readonly Rectangle[] _ghosts = new Rectangle[LanternCount];
    private readonly Rectangle[] _pools = new Rectangle[LanternCount];
    private readonly Line[] _hairlines = new Line[LanternCount];
    private readonly Control[] _movers;
    private Point? _press;
    private Point _lastStir;
    private int _ripples;
    private int _gusts;

    public LanternLakePage()
    {
        InitializeComponent();
        FollowsReducedMotion = true;
        HowCode.Code = $"{Snippets.LakeOwnMotion}\n\n{Snippets.LakeRipple}\n\n{Snippets.LakeStir}\n\n{Snippets.LakeFormation}";
        Water.Background = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(.5, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(.5, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Palette.Background.Color, 0), new GradientStop(Palette.AccentDeep.Color, 1) },
        };
        // Only the palette is set from the UI thread: its snapshot would overwrite the wash the render thread animates (BRIDGE-SHADERS-021).
        var water = new ShaderEffect(WaterProgram);
        water.Set("night", Palette.Background.Color);
        water.Set("deep", Palette.AccentDeep.Color);
        water.Set("dim", Palette.AccentDim.Color);
        water.Set("pale", Palette.AccentPale.Color);
        water.Set("warm", Palette.Amber.Color);
        Water.ShaderEffect = water;
        Bands.ShaderEffect = new ShaderEffect(BandsProgram);
        var halo = Glow(0xA0);
        var streak = Glow(0xE0);
        streak.Center = streak.GradientOrigin = new RelativePoint(.5, 0, RelativeUnit.Relative);
        streak.RadiusY = new RelativeScalar(1, RelativeUnit.Relative);
        for (var i = 0; i < LanternCount; i++)
        {
            _halos[i] = new Ellipse
            {
                Width = HaloSize,
                Height = HaloSize,
                Margin = new Thickness((LanternWidth - HaloSize) / 2, (LanternHeight - HaloSize) / 2),
                Fill = halo,
                Opacity = HaloOpacity,
            };
            var body = _bodies[i] = new Border
            {
                CornerRadius = new CornerRadius(10, 10, 5, 5),
                Background = new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(.5, 0, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(.5, 1, RelativeUnit.Relative),
                    GradientStops = { new GradientStop(Palette.Amber.Color, 0), new GradientStop(Palette.Coral.Color, 1) },
                },
                Child = new Border
                {
                    Width = 12,
                    Height = 5,
                    Margin = new Thickness(0, -3, 0, 0),
                    CornerRadius = new CornerRadius(2),
                    VerticalAlignment = VerticalAlignment.Top,
                    Background = Palette.Background,
                },
            };
            _lanterns[i] = new Panel { Width = LanternWidth, Height = LanternHeight, Children = { _halos[i], body } };
            _ghosts[i] = new Rectangle
            {
                Width = LanternWidth,
                Height = LanternHeight,
                RadiusX = 7,
                RadiusY = 7,
                Stroke = Palette.AccentPale,
                StrokeThickness = 1,
                StrokeDashArray = [3, 2],
                Opacity = .8,
            };
            _hairlines[i] = new Line { Stroke = Palette.AccentPale, StrokeThickness = 1, Opacity = .6, IsVisible = false };
            // Scaled about the lantern's center, as the lantern is, so a far streak shrinks onto the lantern's waterline.
            _pools[i] = new Rectangle
            {
                Width = StreakWidth,
                Height = StreakHeight,
                Fill = streak,
                Opacity = PoolDim,
                RenderTransformOrigin = new RelativePoint(StreakWidth / 2, -LanternHeight / 2, RelativeUnit.Absolute),
            };
            Canvas.SetLeft(_pools[i], (LanternWidth - StreakWidth) / 2);
            Canvas.SetTop(_pools[i], LanternHeight);
            Lanterns.Children.Add(_lanterns[i]);
            Ghosts.Children.Add(_ghosts[i]);
            Hairlines.Children.Add(_hairlines[i]);
            Pools.Children.Add(_pools[i]);
        }
        _movers = [.. _lanterns, .. _ghosts, .. _pools];
    }

    /// <summary>How many lanterns float on the lake.</summary>
    public int Count => LanternCount;

    /// <summary>Whether each lantern's ghost shows, with a hairline to it while the lantern is apart from it.</summary>
    public bool ShowOwnMotion
    {
        get => OwnMotion.IsChecked == true;
        set => OwnMotion.IsChecked = value;
    }

    /// <summary>The formation the lanterns' homes come from.</summary>
    public LanternFormation Formation { get; private set; }

    /// <summary>Where lantern <paramref name="i"/>'s center is drawn on the stage.</summary>
    public Point Drawn(int i) => Center(_lanterns[i]);

    /// <summary>Where lantern <paramref name="i"/>'s ghost, its own motion alone, is drawn.</summary>
    public Point GhostDrawn(int i) => Center(_ghosts[i]);

    /// <summary>Where lantern <paramref name="i"/>'s reflection on the water is drawn, against the same origin as <see cref="Drawn"/>.</summary>
    public Point PoolDrawn(int i) => Center(_pools[i]);

    /// <summary>Lantern <paramref name="i"/>'s rotation in degrees.</summary>
    public double Tilt(int i) => Convert.ToDouble(Presto.Get(_lanterns[i], Rotate, withUnit: false));

    /// <summary>The opacity of lantern <paramref name="i"/>'s halo, which a ripple or a gust brightens.</summary>
    public double Brightness(int i) => _halos[i].Opacity;

    /// <summary>The gradient fill of lantern <paramref name="i"/>'s body, which a ripple or a gust brightens.</summary>
    public IBrush? Body(int i) => _bodies[i].Background;

    /// <summary>Lantern <paramref name="i"/>'s spot in the current formation, which its center rests on.</summary>
    public Point Home(int i) => Layouts[(int)Formation][i];

    /// <summary>
    /// Where the last <see cref="WashGlide"/> takes the water's warm wash: the formation's centroid and RMS spread. The water's
    /// animated uniforms live on the render thread, so tests read what the page asked for and its handle instead.
    /// </summary>
    internal (Point At, double Spread) WashTarget { get; private set; }

    /// <summary>The render-thread animation of the wash toward <see cref="WashTarget"/>.</summary>
    internal ShaderAnimation? WashGlide { get; private set; }

    /// <summary>The water's slot and the render-thread animation of the last ripple.</summary>
    internal (int Slot, ShaderAnimation Wave)? LastRipple { get; private set; }

    /// <summary>The water's slot and the render-thread animation of the last gust's band.</summary>
    internal (int Slot, ShaderAnimation Band)? LastGust { get; private set; }

    /// <summary>Sends every lantern to its home in <paramref name="formation"/>, gliding there while its loops play on.</summary>
    public void Choose(LanternFormation formation)
    {
        if (formation == Formation)
            return;
        Formation = formation;
        Picker.SelectedIndex = (int)formation;
        Scope.Execute(_ => GoHome(formation, glide: !Presto.Defaults.ReducedMotion));
    }

    /// <summary>Reverts everything the page plays and builds the lake again in Scatter.</summary>
    public void Reset()
    {
        Scope.Revert();
        Formation = LanternFormation.Scatter;
        Picker.SelectedIndex = 0;
        Scope.Execute(_ => OnAttached());
    }

    #region snippet LakeRipple
    /// <summary>Sends a ripple out from <paramref name="at"/>, in stage coordinates, through the lanterns within reach.</summary>
    public void Ripple(Point at) => Scope.Execute(_ =>
    {
        var reduced = Presto.Defaults.ReducedMotion;
        // The water's rings travel at WaveSpeed too, in one of its slots; under reduced motion the shader glows at the tap instead.
        var slot = _ripples++ % RippleSlots;
        LastRipple = (slot, Water.Animate(b => b
            .Property($"ripple{slot}", TweenValue.Of(at), duration: 0)
            .Property($"age{slot}", RippleLife, from: 0)
            .Duration(RippleLife)
            .Ease(Eases.None)));
        // From where each lantern is drawn now, drift included, so the wave meets it where it is.
        var near = Enumerable.Range(0, LanternCount)
            .Select(i => (i, away: (Vector)(Drawn(i) - at)))
            .Where(n => n.away.Length < RippleReach)
            .ToArray();
        double Falloff(int k) => 1 - (near[k].away.Length / RippleReach);
        double Side(int k) => near[k].away.X / Math.Max(near[k].away.Length, 1);
        FunctionValue arrival = (_, k, _) => near[k % near.Length].away.Length / WaveSpeed;
        FunctionValue push = (_, k, _) => RipplePush * Side(k) * Falloff(k);
        if (!reduced)
        {
            Presto.Animate(near.Select(n => _lanterns[n.i]).ToArray(), new AvaloniaAnimationParams
            {
                [Y] = new TweenParams[]
            {
                new() { To = (FunctionValue)((_, k, _) => -RippleLift * Falloff(k)), Duration = 260, Ease = Eases.OutQuad },
                new() { To = (FunctionValue)((_, k, _) => RippleLift * .3 * Falloff(k)), Duration = 380, Ease = Eases.InOutSine },
                new() { To = 0, Duration = 520, Ease = Eases.InOutSine },
            },
                [X] = Swell(push),
                [Rotate] = Swell((FunctionValue)((_, k, _) => RippleTilt * Side(k) * Falloff(k))),
                Delay = arrival,
                Composition = Composition.Offset,
            });
        }
        // A pool is the lantern's light on the water: it slides with the push but stays down when the lantern rises.
        if (!reduced)
        {
            Presto.Animate(near.Select(n => _pools[n.i]).ToArray(), new AvaloniaAnimationParams
            {
                [X] = Swell(push),
                Delay = arrival,
                Composition = Composition.Offset,
            });
        }

        Presto.Animate(near.Select(n => _bodies[n.i]).ToArray(), new AvaloniaAnimationParams
        {
            ["Background"] = Swell((FunctionValue)((_, k, _) => Light(Falloff(k))), Light(0)),
            Delay = arrival,
            Composition = Composition.Offset,
        });
        // The halos, first, brighten; the glow pools after them dip.
        Control[] glows = [.. near.Select(n => _halos[n.i]), .. near.Select(n => _pools[n.i])];
        Presto.Animate(glows, new AvaloniaAnimationParams
        {
            ["Opacity"] = Swell((FunctionValue)((_, k, _) => k < near.Length ? .45 * Falloff(k) : -.25 * Falloff(k - near.Length))),
            Delay = arrival,
            Composition = Composition.Offset,
        });
    });

    // Keyframes that end at 0, so the lantern settles back onto its own motion.
    private static TweenParams[] Swell(TweenValue amount, TweenValue? rest = null) =>
    [
        new() { To = amount, Duration = 360, Ease = Eases.OutQuad },
        new() { To = rest ?? 0, Duration = 900, Ease = Eases.InOutSine },
    ];

    // A warm white added to every stop of a lantern's gradient; alpha 0 leaves the stops opaque.
    private static PrestoColor Light(double share) => new(70 * share, 64 * share, 48 * share, 0);
    #endregion

    /// <summary>Wind from the left: an <see cref="Composition.Offset"/> sweep in order of where each lantern is drawn, pushing and leaning it and brightening its body and halo.</summary>
    public void Gust() => Scope.Execute(_ =>
    {
        FunctionValue sweep = (_, i, _) => Math.Clamp(Drawn(i).X / StageWidth, 0, 1) * GustSweep;
        if (!Presto.Defaults.ReducedMotion)
        {
            Presto.Animate(_lanterns, new AvaloniaAnimationParams
            {
                [X] = Swell(GustPush),
                [Rotate] = Swell(GustLean),
                Delay = sweep,
                Composition = Composition.Offset,
            });
            Presto.Animate(_pools, new AvaloniaAnimationParams { [X] = Swell(GustPush), Delay = sweep, Composition = Composition.Offset });
            // Two slots, so a gust on the heels of another does not snap the first one's band off the water.
            var slot = _gusts++ % GustSlots;
            LastGust = (slot, Water.Animate(b => b.Property($"gust{slot}", GustLife, from: 0).Duration(GustLife).Ease(Eases.None)));
        }
        Presto.Animate(_bodies, new AvaloniaAnimationParams { ["Background"] = Swell(Light(.6), Light(0)), Delay = sweep, Composition = Composition.Offset });
        Presto.Animate(_halos, new AvaloniaAnimationParams { ["Opacity"] = Swell(.3), Delay = sweep, Composition = Composition.Offset });
    });

    /// <summary>Nudges the lanterns near <paramref name="to"/> along the drag from <paramref name="from"/>; they stay where they are pushed.</summary>
    public void Stir(Point from, Point to) => Scope.Execute(_ =>
    {
        #region snippet LakeStir
        // A single keyframe leaves its amount in the property (CORE-COMPOSITION-053), so a stirred lantern bobs on where it was pushed.
        Vector step = to - from;
        var near = Enumerable.Range(0, LanternCount)
            .Select(i => (i, falloff: 1 - (Point.Distance(Drawn(i), to) / StirReach)))
            .Where(n => n.falloff > 0)
            .ToArray();
        // Each lantern and its glow pool on the water, which moves across the lake with it.
        Control[] stirred = [.. near.Select(n => _lanterns[n.i]), .. near.Select(n => _pools[n.i])];
        var nudge = new AvaloniaAnimationParams
        {
            [X] = (FunctionValue)((_, k, _) => step.X * near[k % near.Length].falloff),
            [Y] = (FunctionValue)((_, k, _) => step.Y * near[k % near.Length].falloff),
            Duration = 500,
            Ease = Eases.OutCubic,
            Composition = Composition.Offset,
        };
        if (Presto.Defaults.ReducedMotion)
            Presto.Set(stirred, nudge);
        else
            Presto.Animate(stirred, nudge);
        #endregion
    });

    protected override void OnAttached()
    {
        Water.Animate(b =>
        {
            b.Property("still", Presto.Defaults.ReducedMotion ? 1 : 0).Duration(0);
            for (var slot = 0; slot < RippleSlots; slot++)
                b.Property($"age{slot}", 0);
            for (var slot = 0; slot < GustSlots; slot++)
                b.Property($"gust{slot}", 0);
        });
        var random = Utils.CreateSeededRandom(Seed);
        // The loops come first, so each home after them becomes the base they swing from (CORE-COMPOSITION-021).
        if (!Presto.Defaults.ReducedMotion)
        {
            for (var i = 0; i < LanternCount; i++)
                Live(i, random);
        }
        GoHome(Formation, glide: false);
        Presto.CreateTimer(new TimerParams { OnUpdate = _ => DrawHairlines() });
    }

    private void DrawHairlines()
    {
        if (!ShowOwnMotion)
            return;
        for (var i = 0; i < LanternCount; i++)
        {
            var (lantern, ghost) = (Drawn(i), GhostDrawn(i));
            _hairlines[i].IsVisible = Point.Distance(lantern, ghost) > 1;
            _hairlines[i].StartPoint = lantern;
            _hairlines[i].EndPoint = ghost;
        }
    }

    #region snippet LakeOwnMotion
    // Each lantern draws its loops once and plays them on itself and its ghost, so the ghost is its own motion alone.
    private void Live(int i, RandomGenerator random)
    {
        Control[] twins = [_lanterns[i], _ghosts[i]];
        var (bob, drift, sway, flicker) = (random(1600, 2600), random(5000, 9000), random(2000, 3000), random(300, 800));
        var bobPhase = random(0, bob);
        Loop(twins, Y, random(4, 7, 1), bob, bobPhase);
        Loop([_pools[i]], "Opacity", PoolLit, bob, bobPhase);
        Loop([.. twins, _pools[i]], X, random(10, 18, 1), drift, random(0, drift));
        Loop(twins, Rotate, TweenValue.FromTo(-SwayAngle, SwayAngle), sway, random(0, sway));
        Loop([_halos[i]], "Opacity", HaloOpacity * random(.45, .7, 2), flicker, random(0, flicker));
    }

    private static void Loop(Control[] targets, PropertyKey property, TweenValue to, double period, double phase) =>
        Presto.Animate(targets, new AvaloniaAnimationParams
        {
            [property] = to,
            Duration = period,
            Ease = Eases.InOutSine,
            Loop = true,
            Alternate = true,
            Composition = Composition.Additive,
        }).Seek(phase);
    #endregion

    private void GoHome(LanternFormation formation, bool glide)
    {
        #region snippet LakeFormation
        // The movers are the lanterns, then their ghosts, then their glow pools, so i % LanternCount is the lantern.
        var spots = Layouts[(int)formation];
        var duration = glide ? FormationDuration : 0;
        FunctionValue delay = (_, i, _) => glide ? spots[i % LanternCount].X / StageWidth * FormationSweep : 0;
        Presto.Animate(_movers, new AvaloniaAnimationParams
        {
            [X] = (FunctionValue)((_, i, _) => spots[i % LanternCount].X - (LanternWidth / 2)),
            [Y] = (FunctionValue)((_, i, _) => spots[i % LanternCount].Y - (LanternHeight / 2)),
            [Scale] = (FunctionValue)((_, i, _) => 0.6 + (0.55 * Depth(spots[i % LanternCount]))),
            Duration = duration,
            Delay = delay,
            Ease = Eases.InOutCubic,
            Composition = Composition.Additive,
        });
        Presto.Animate(_lanterns, new AvaloniaAnimationParams
        {
            ["Opacity"] = (FunctionValue)((_, i, _) => 0.55 + (0.45 * Depth(spots[i]))),
            Duration = duration,
            Delay = delay,
            Ease = Eases.InOutCubic,
        });
        #endregion
        WashTarget = Washes[(int)formation];
        WashGlide = Water.Animate(b => b
            .Property("washAt", TweenValue.Of(WashTarget.At))
            .Property("washSpread", WashTarget.Spread)
            .Duration(duration)
            .Delay(glide ? FormationSweep / 2 : 0)
            .Ease(Eases.InOutCubic));
    }

    private void PickerChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is TabStrip { SelectedIndex: >= 0 and var index })
            Choose((LanternFormation)index);
    }

    private void GustClicked(object? sender, RoutedEventArgs e) => Gust();

    private void ResetClicked(object? sender, RoutedEventArgs e) => Reset();

    private void LakePressed(object? sender, PointerPressedEventArgs e)
    {
        _press = _lastStir = e.GetPosition(Lake);
        e.Pointer.Capture(Lake);
    }

    private void LakeMoved(object? sender, PointerEventArgs e)
    {
        if (_press == null)
            return;
        var at = e.GetPosition(Lake);
        if (Point.Distance(at, _lastStir) < StirStep)
            return;
        Stir(_lastStir, at);
        _lastStir = at;
    }

    // A press that never travelled a stir step is a tap.
    private void LakeReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_press is { } press && press == _lastStir)
            Ripple(press);
        _press = null;
        e.Pointer.Capture(null);
    }

    private static Point Center(Control element) =>
        new((double)Presto.Get(element, X)! + (element.Width / 2), (double)Presto.Get(element, Y)! + (element.Height / 2));

    // 0 on the far shore, 1 at the near edge.
    private static double Depth(Point spot) => Math.Clamp((spot.Y - FarY) / (NearY - FarY), 0, 1);

    private static (Point At, double Spread) WashOver(Point[] spots)
    {
        var at = new Point(spots.Average(spot => spot.X), spots.Average(spot => spot.Y));
        return (at, Math.Sqrt(spots.Average(spot => Vector.Dot(spot - at, spot - at))));
    }

    private static RadialGradientBrush Glow(byte alpha)
    {
        var color = Palette.Amber.Color;
        return new()
        {
            GradientStops =
            {
                new GradientStop(Color.FromArgb(alpha, color.R, color.G, color.B), 0),
                new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1),
            },
        };
    }

    private static Point[] Scatter()
    {
        var random = Utils.CreateSeededRandom(Seed);
        return [.. Enumerable.Range(0, LanternCount).Select(i => new Point(
            40 + (((i % 8) + .5) * (StageWidth - 80) / 8) + random(-28, 28, 1),
            FarY + 24 + (i / 8 * (NearY - FarY - 24) / 5) + random(-16, 16, 1)))];
    }

    // Two lanes of lanterns down a winding river, wider as it nears.
    private static Point[] River()
    {
        var bank = Along(t => new Point(70 + (820 * t), FarY + 30 + ((NearY - FarY - 90) * t) + (50 * Math.Sin(t * 2 * Math.PI))), LanternCount / 2, closed: false);
        return [.. Enumerable.Range(0, LanternCount).Select(i =>
        {
            var k = i / 2;
            Vector heading = bank[Math.Min(k + 1, bank.Length - 1)] - bank[Math.Max(k - 1, 0)];
            var normal = new Vector(-heading.Y, heading.X) / heading.Length;
            return bank[k] + (normal * (i % 2 == 0 ? -1 : 1) * (10 + (26 * k / (bank.Length - 1.0))));
        })];
    }

    private static Point[] Ring() =>
        Along(t => new Point(480 + (340 * Math.Cos(t * 2 * Math.PI)), 265 + (170 * Math.Sin(t * 2 * Math.PI))), LanternCount, closed: true);

    private static Point[] Heart() => Along(t =>
    {
        var a = t * 2 * Math.PI;
        var x = 16 * Math.Pow(Math.Sin(a), 3);
        var y = (13 * Math.Cos(a)) - (5 * Math.Cos(2 * a)) - (2 * Math.Cos(3 * a)) - Math.Cos(4 * a);
        return new Point(480 + (13.5 * x), 265 - (13.5 * (y + 2.5)));
    }, LanternCount, closed: true);

    // Evenly spaced by arc length, so the lanterns do not bunch where the curve turns fast.
    private static Point[] Along(Func<double, Point> curve, int count, bool closed)
    {
        const int Steps = 1000;
        var points = new Point[Steps + 1];
        var lengths = new double[Steps + 1];
        for (var s = 0; s <= Steps; s++)
        {
            points[s] = curve((double)s / Steps);
            if (s > 0)
                lengths[s] = lengths[s - 1] + Point.Distance(points[s - 1], points[s]);
        }
        var spacing = lengths[Steps] / (closed ? count : count - 1);
        var spots = new Point[count];
        for (int i = 0, s = 0; i < count; i++)
        {
            while (s < Steps && lengths[s] < i * spacing)
                s++;
            spots[i] = points[s];
        }
        return spots;
    }
}
