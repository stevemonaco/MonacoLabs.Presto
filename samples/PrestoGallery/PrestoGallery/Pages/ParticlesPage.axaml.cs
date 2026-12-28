using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Compositor;
using PrestoGallery.Showcase;

namespace PrestoGallery.Pages;

/// <summary>
/// An emitter playground over a <see cref="ParticleScene"/>: every control feeds one <see cref="EmitterParams"/>, printed
/// beneath the stage, and the live count is read from the scene on the render thread a few times a second. Below it are
/// sections for recipes on a pannable board, curves and color ramps, blending, a comet on a path, inherited velocity
/// and particles over and under a sheet.
/// </summary>
public partial class ParticlesPage : ShowcasePage
{
    private static readonly Color[][] Palettes =
    [
        [Palette.Coral.Color, Palette.Amber.Color, Palette.Lime.Color, Palette.Aqua.Color, Palette.Accent.Color, Palette.Violet.Color],
        [Palette.Amber.Color, Palette.Coral.Color, Color.FromRgb(0xFF, 0xE8, 0xA3)],
        [Palette.AccentPale.Color, Palette.AccentBright.Color, Palette.Aqua.Color],
        [Palette.Ink.Color],
    ];

    private static readonly Point FlameAt = new(80, 280);
    private static readonly Point SmokeAt = new(205, 220);
    private static readonly Point SparksAt = new(200, 150);

    #region snippet ParticlesHex
    private static PrestoColor Hex(string color) => PrestoColor.Parse(color);
    #endregion

    #region snippet ParticlesFlame
    private static readonly EmitterParams Flame = new()
    {
        Rate = 90, Lifetime = (1000, 1700), Speed = (0.06, 0.13), Spread = 9, Gravity = -0.00004, Area = (22, 4),
        Size = ParticleCurve.Through((0, 8), (0.25, 28, Eases.OutQuad), (1, 6)),
        Opacity = ParticleCurve.Through((0, 0), (0.06, 0.9), (1, 0.9)),
        Colors = [Hex("#FFFFFF"), Hex("#FFF0DC"), Hex("#FFE2C4")],
        ColorOverLife = new(
            (0, Hex("#FFFBEA")), (0.2, Hex("#FFD84A")), (0.4, Hex("#FF8A1E")), (0.6, Hex("#D8301A")),
            (0.75, Hex("#4A3A3A")), (1, Hex("#3A3A3A00"))),
    };
    #endregion

    #region snippet ParticlesSmoke
    private static readonly EmitterParams Smoke = new()
    {
        Burst = 26, Lifetime = (1500, 2400), Speed = (0.01, 0.07), Spread = 180, Gravity = -0.00003, Drag = 1.2, Area = (44, 28),
        Size = ParticleCurve.Through((0, 16), (0.3, 40, Eases.OutQuad), (1, 64)),
        Opacity = ParticleCurve.Through((0, 0), (0.3, 0.2, Eases.InQuad), (0.5, 0.18), (1, 0)),
        Colors = [Hex("#FFFFFF"), Hex("#DDE4F0")],
        ColorOverLife = new((0, Hex("#F4EDE4")), (0.4, Hex("#A8ADB8")), (1, Hex("#4A505C"))),
    };
    #endregion

    #region snippet ParticlesGlows
    private static readonly EmitterParams GlowFlame = new()
    {
        Rate = 45, Lifetime = (900, 1500), Speed = (0.07, 0.15), Spread = 10, Gravity = -0.00004, Area = (18, 4),
        Size = ParticleCurve.Through((0, 24), (0.3, 64, Eases.OutQuad), (1, 20)),
        Opacity = ParticleCurve.Through((0, 0), (0.1, 0.5), (1, 0)),
        ColorOverLife = new((0, Hex("#FFC24A")), (0.4, Hex("#FF7A1E")), (1, Hex("#D8301A"))),
    };

    private static readonly EmitterParams Sparks = new()
    {
        Burst = 70, Lifetime = (500, 1100), Speed = (0.03, 0.26), Spread = 180, Gravity = 0.00012, Drag = 2.5,
        Size = new(34, 12), Opacity = new(0.9, 0),
        Colors = [Hex("#FFB547"), Hex("#FF6B7A"), Hex("#FFD84A")],
    };
    #endregion

    #region snippet ParticlesCometEmitters
    private static readonly Point[] Track = [new(40, 220), new(170, 70), new(320, 200), new(470, 80), new(600, 190)];

    private static readonly EmitterPath Ride = new()
    {
        Path = MotionPath.Through([.. Track.Select(p => (p.X, p.Y))]), Duration = 2600, Ease = Eases.InOutSine, AlignAngle = true,
    };

    private static readonly EmitterParams CometHead = new()
    {
        Along = Ride, Attached = true, Burst = 1, Lifetime = (Ride.Duration, Ride.Duration), Speed = (0, 0),
        Size = new(34, 34), Opacity = new(1, 1), Colors = [Hex("#DDF3FF")], Shape = ParticleShape.Glow(),
    };

    private static readonly EmitterParams CometTail = new()
    {
        Along = Ride, Rate = 260, Lifetime = (500, 1100), Speed = (0.02, 0.07), Angle = 180, Spread = 14,
        Size = new(7, 0), Opacity = new(0.9, 0), Colors = [Hex("#82B4FF"), Hex("#2DD4BF"), Hex("#C3DBFF")],
    };
    #endregion

    #region snippet ParticlesSparkler
    private const double LapTime = 3600;

    private static readonly MotionPath Eight = MotionPath.Through(
        [(320, 149), (470, 50), (590, 149), (470, 248), (320, 149), (170, 50), (50, 149), (170, 248)], closed: true);

    private static readonly EmitterParams Sparkler = new()
    {
        Rate = 260, Lifetime = (500, 1100), Speed = (0.01, 0.07), Spread = 180, Gravity = 0.0002, Drag = 1.2,
        Size = new(3, 1), Colors = [Hex("#FFB547"), Hex("#FFE8A3")], Shape = ParticleShape.Streak,
    };

    private static readonly EmitterParams Aqua = Sparkler with
    {
        Colors = [Hex("#2DD4BF"), Hex("#C3F5EC")],
        Along = new() { Path = Eight, Duration = LapTime, Loop = true },
    };
    #endregion

    private static readonly (ParticleCurve? Curve, string Code)[] SpinCurves =
    [
        (null, ""),
        (new(1, 0, Eases.OutQuad), "new(1, 0, Eases.OutQuad)"),
        (new(1, -1), "new(1, -1)"),
    ];

    private readonly (ParticleShape Shape, string Code, double Size)[] _shapes;

    // Touched only on the render thread, from Invoke.
    private readonly List<ParticleSystem> _systems = [];

    private Point? _origin;
    private double _angle = -90;
    private bool _aiming;
    private bool _streaming;
    private ParticleEffect? _aqua;
    private ParticleEffect? _amber;
    private IPointer? _held;
    private ParticleEffect? _overSheet;

    public ParticlesPage()
    {
        InitializeComponent();
        _shapes =
        [
            (ParticleShape.Rect, "ParticleShape.Rect", 8),
            (ParticleShape.RoundedRect(3), "ParticleShape.RoundedRect(3)", 10),
            (ParticleShape.Circle, "ParticleShape.Circle", 8),
            (ParticleShape.Glow(), "ParticleShape.Glow()", 24),
            (ParticleShape.Streak, "ParticleShape.Streak", 3),
            (ParticleShape.Glyph('*'), "ParticleShape.Glyph('*')", 22),
            (ParticleShape.Bitmap(new Bitmap(AssetLoader.Open(new Uri("avares://PrestoGallery/Assets/Icon.png")))), "ParticleShape.Bitmap(icon)", 24),
            (ParticleShape.FromGeometry((Geometry)Application.Current!.FindResource("HeartIcon")!, new Size(16, 16)), "ParticleShape.FromGeometry(heart, new Size(16, 16))", 16),
        ];
        Code.Code = Format(Params());
        BoardCode.Code = $"{Snippets.ParticlesBoard}\n\n{Snippets.ParticlesBoardSparkles}\n\n{Snippets.ParticlesBoardBurst}";
        FireCode.Code = $"{Snippets.ParticlesHex}\n\n{Snippets.ParticlesFlame}\n\n{Snippets.ParticlesSmoke}\n\n{Snippets.ParticlesFire}";
        BlendedCode.Code = $"{Snippets.ParticlesHex}\n\n{Snippets.ParticlesGlows}\n\n{Snippets.ParticlesBlend}\n\n{Snippets.ParticlesBlendLoop}";
        CometCode.Code = $"{Snippets.ParticlesHex}\n\n{Snippets.ParticlesCometEmitters}\n\n{Snippets.ParticlesCometTrack}\n{Snippets.ParticlesComet}";
        SparklerCode.Code = $"{Snippets.ParticlesHex}\n\n{Snippets.ParticlesSparkler}\n\n{Snippets.ParticlesFly}\n\n{Snippets.ParticlesLaps}\n\n{Snippets.ParticlesTakeover}";
        InheritSlider.ValueChanged += (_, _) =>
        {
            if (_held is null)
                Scope.Execute(_ => FlyAmber());
        };
        BlendBox.ItemsSource = Enum.GetValues<Blend>();
        BlendBox.SelectedItem = Blend.Add;
        BlendBox.SelectionChanged += (_, _) => Scope.Execute(_ => EmitBlended());
    }

    protected override void OnAttached()
    {
        Particles.Scene = new ParticleScene();
        Presto.CreateTimer(new()
        {
            FrameRate = 4,
            OnUpdate = _ => Particles.Invoke<ParticleScene>(scene =>
            {
                var live = scene.Live;
                Dispatcher.UIThread.Post(() => LiveCount.Text = $"{live} live");
            }),
        });

        #region snippet ParticlesBoard
        Board.CreateTransformable(new() { PanAtRest = true, DoubleTapScale = null });
        #endregion
        FireStill.Children.Clear();
        BlendedStill.Children.Clear();
        CometStill.Children.Clear();
        SparklerStill.Children.Clear();
        #region snippet ParticlesCometTrack
        CometTrack.Data = PrestoAvalonia.MotionPathGeometry(Track);
        #endregion
        PrestoAvalonia.AfterArrange(OverSheet, Sparkle);
        PrestoAvalonia.AfterArrange(Card, () =>
        {
            #region snippet ParticlesBoardSparkles
            var sparkles = Recipes.Sparkles(BoardParticles, CardArea(), rate: 40);
            Card.Animate(new()
            {
                ["X"] = TweenValue.FromTo(-90, 90), Duration = 4000, Ease = Eases.InOutSine, Loop = true, Alternate = true,
                OnUpdate = _ => sparkles.MoveTo(CardArea().Center),
                WhenReduced = new() { ["X"] = 0, Duration = 0, Loop = false },
            });

            Rect CardArea() => new Rect(Card.Bounds.Size).TransformToAABB(Card.TransformToVisual(BoardParticles)!.Value);
            #endregion
        });
        BlendBox.IsVisible = InheritPanel.IsVisible = !Presto.Defaults.ReducedMotion;
        if (Presto.Defaults.ReducedMotion)
        {
            DrawStill(FireStill, Flame, FlameAt, 1600);
            DrawStill(FireStill, Smoke, SmokeAt, 600);
            DrawStill(BlendedStill, GlowFlame with { Shape = ParticleShape.Glow() }, FlameAt, 1600);
            DrawStill(BlendedStill, Sparks with { Shape = ParticleShape.Glow() }, SparksAt, 350);
            DrawStill(CometStill, CometTail, default, 1500);
            DrawStill(CometStill, CometHead, default, 1500);
            DrawStill(SparklerStill, Amber with { Shape = null }, default, 1500);
            DrawStill(SparklerStill, Aqua with { Shape = null }, default, 1500);
            return;
        }

        #region snippet ParticlesFire
        Fire.Emit(Flame, FlameAt);
        Fire.Emit(Smoke, SmokeAt);
        Presto.CreateTimer(new() { Duration = 2800, Loop = true, OnLoop = _ => Fire.Emit(Smoke, SmokeAt) });
        #endregion

        #region snippet ParticlesBlendLoop
        EmitBlended();
        Presto.CreateTimer(new() { Duration = 1400, Loop = true, OnLoop = _ => EmitSparks() });
        #endregion

        #region snippet ParticlesComet
        Launch();
        Presto.CreateTimer(new() { Duration = 3600, Loop = true, OnLoop = _ => Launch() });

        void Launch() => Comet.Emit([(CometTail, default), (CometHead, default)]);
        #endregion

        #region snippet ParticlesFly
        _aqua = Sparklers.Emit(Aqua, default(Point));
        FlyAmber();
        #endregion

        PrestoAvalonia.AfterArrange(Particles, () => Emit(Params()));
    }

    #region snippet ParticlesLaps
    private EmitterParams Amber => Sparkler with
    {
        InheritVelocity = InheritSlider.Value,
        Along = new() { Path = Eight, Duration = LapTime, Loop = true, Offset = LapTime / 4 },
    };

    // Emitter parameters cannot change in flight, so a new share takes a new effect, which picks up the aqua one's lap.
    private void FlyAmber()
    {
        _amber?.Stop();
        _amber = Sparklers.Emit(Amber, default(Point), inStepWith: _aqua);
    }
    #endregion

    #region snippet ParticlesTakeover
    private void SparklerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (Presto.Defaults.ReducedMotion || _held is not null || !e.GetCurrentPoint(SparklerStage).Properties.IsLeftButtonPressed)
            return;
        e.PreventGestureRecognition(); // the page must not scroll under the drag
        e.Pointer.Capture(SparklerStage);
        _held = e.Pointer;
        _amber?.Stop();
        Scope.Execute(_ => _amber = Sparklers.Emit(Sparkler with { InheritVelocity = InheritSlider.Value }, e.GetPosition(Sparklers)));
    }

    private void SparklerMoved(object? sender, PointerEventArgs e)
    {
        if (e.Pointer == _held)
            _amber?.MoveTo(e.GetPosition(Sparklers));
    }

    private void SparklerReleased(object? sender, PointerCaptureLostEventArgs e)
    {
        if (e.Pointer != _held)
            return;
        _held = null;
        Scope.Execute(_ => FlyAmber());
    }
    #endregion

    #region snippet ParticlesUnderTheUi
    private void Sparkle()
    {
        _overSheet = Recipes.Sparkles(OverSheet);
        Recipes.Sparkles(UnderSheet, into: BehindSheet);
    }

    // Hiding the page ends both effects, and they stay ended when it is back.
    private void SwitchPageClicked(object? sender, RoutedEventArgs e)
    {
        OtherPage.IsVisible = BadgePage.IsVisible;
        BadgePage.IsVisible = !BadgePage.IsVisible;
        if (BadgePage.IsVisible)
            Scope.Execute(_ => PrestoAvalonia.AfterArrange(OverSheet, Sparkle));
    }

    // The window's overlay does not scroll with the page.
    private void FollowScroll(object? sender, EffectiveViewportChangedEventArgs e) =>
        _overSheet?.MoveTo(OverSheet.TranslatePoint(new Rect(OverSheet.Bounds.Size).Center, TopLevel.GetTopLevel(OverSheet)!)!.Value);
    #endregion

    #region snippet ParticlesBlend
    private ParticleShape BlendedGlow => ParticleShape.Glow() with { Blend = (Blend)BlendBox.SelectedItem! };

    private void EmitBlended()
    {
        Blended.Scene = new ParticleScene(); // ends the effects running in the old one
        Blended.Emit(GlowFlame with { Shape = BlendedGlow }, FlameAt);
        EmitSparks();
    }

    private void EmitSparks() => Blended.Emit(Sparks with { Shape = BlendedGlow }, SparksAt);
    #endregion

    // Emit ignores reduced motion, so the page shows one moment of the effect instead of playing it.
    private void DrawStill(Canvas still, EmitterParams parameters, Point origin, double time)
    {
        var system = new ParticleSystem(parameters, origin.X, origin.Y);
        system.Start();
        for (var t = 0; t < time; t += 16)
            system.Step(16);
        foreach (var particle in system.Particles)
        {
            var color = particle.Color.ToAvalonia();
            IBrush fill = parameters.Shape is null
                ? new SolidColorBrush(color, particle.Opacity)
                : new RadialGradientBrush { Opacity = particle.Opacity, GradientStops = { new(color, 0), new(new Color(0, color.R, color.G, color.B), 1) } };
            var dot = new Ellipse { Width = particle.Size, Height = particle.Size, Fill = fill };
            Canvas.SetLeft(dot, particle.X - (particle.Size / 2));
            Canvas.SetTop(dot, particle.Y - (particle.Size / 2));
            still.Children.Add(dot);
        }
    }

    private void BoardTapped(object? sender, TappedEventArgs e)
    {
        #region snippet ParticlesBoardBurst
        var point = e.GetPosition(BoardParticles);
        Recipes.Burst(BoardParticles, new Rect(point, new Size()));
        #endregion
        if (!Presto.Defaults.ReducedMotion)
            return;
        TapMark.Margin = new Thickness(point.X - (TapMark.Width / 2), point.Y - (TapMark.Height / 2), 0, 0);
        Scope.Execute(_ => TapMark.Animate(new() { ["Opacity"] = TweenValue.FromTo(.8, 0), Duration = 400 }));
    }

    private EmitterParams Params()
    {
        var (shape, _, size) = _shapes[ShapeBox.SelectedIndex];
        return new()
        {
            Rate = RateSlider.Value,
            Burst = (int)BurstSlider.Value,
            Lifetime = (LifetimeSlider.Value * .6, LifetimeSlider.Value),
            Speed = (SpeedSlider.Value / 2, SpeedSlider.Value),
            Angle = _angle,
            Spread = SpreadSlider.Value,
            Gravity = GravitySlider.Value,
            Drag = DragSlider.Value,
            Spin = (-SpinSlider.Value, SpinSlider.Value),
            SpinOverLife = SpinCurves[SpinBox.SelectedIndex].Curve,
            Size = new(size, size),
            Colors = [.. Palettes[PaletteBox.SelectedIndex].Select(ColorExtensions.ToPresto)],
            Flutter = FlutterSlider.Value,
            Shape = shape,
        };
    }

    private string Format(EmitterParams p)
    {
        var colors = string.Join(", ", Palettes[PaletteBox.SelectedIndex].Select(c => $"new(0x{c.R:X2}, 0x{c.G:X2}, 0x{c.B:X2})"));
        var spinOverLife = p.SpinOverLife is null ? "" : $"{Environment.NewLine}    SpinOverLife = {SpinCurves[SpinBox.SelectedIndex].Code},";
        return $$"""
            new EmitterParams
            {
                Rate = {{N(p.Rate)}},
                Burst = {{p.Burst}},
                Lifetime = ({{N(p.Lifetime.Min)}}, {{N(p.Lifetime.Max)}}),
                Speed = ({{N(p.Speed.Min)}}, {{N(p.Speed.Max)}}),
                Angle = {{N(p.Angle)}},
                Spread = {{N(p.Spread)}},
                Gravity = {{N(p.Gravity)}},
                Drag = {{N(p.Drag)}},
                Spin = ({{N(p.Spin.Min)}}, {{N(p.Spin.Max)}}),{{spinOverLife}}
                Size = new({{N(p.Size.From)}}, {{N(p.Size.To)}}),
                Colors = [{{colors}}],
                Flutter = {{N(p.Flutter)}},
                Shape = {{_shapes[ShapeBox.SelectedIndex].Code}},
            }
            """;
    }

    private static string N(double value) => value.ToString("0.#####", CultureInfo.InvariantCulture);

    private void SettingsChanged(object? sender, RoutedEventArgs e)
    {
        if (_shapes is null)
            return;
        var p = Params();
        Code.Code = Format(p);
        if (_streaming)
            Emit(p with { Burst = 0 });
    }

    private void Emit(EmitterParams parameters)
    {
        var origin = _origin ?? new Point(Particles.Bounds.Width / 2, Particles.Bounds.Height * .75);
        Particles.Invoke<ParticleScene>(scene =>
        {
            foreach (var system in _systems)
                system.Stop();
            _systems.RemoveAll(system => system.IsFinished);
            _systems.Add(scene.Add(parameters, origin));
        });
        _streaming = parameters.Rate > 0;
    }

    private void EmitClicked(object? sender, RoutedEventArgs e) => Emit(Params());

    private void StopClicked(object? sender, RoutedEventArgs e)
    {
        Particles.Invoke<ParticleScene>(_ =>
        {
            foreach (var system in _systems)
                system.Stop();
        });
        _streaming = false;
    }

    private void ClearClicked(object? sender, RoutedEventArgs e)
    {
        Particles.Invoke<ParticleScene>(_ =>
        {
            foreach (var system in _systems)
            {
                system.Stop();
                system.Clear();
            }
            _systems.Clear();
        });
        _streaming = false;
    }

    private void StagePressed(object? sender, PointerPressedEventArgs e)
    {
        _origin = e.GetPosition(Particles);
        _aiming = true;
    }

    private void StageMoved(object? sender, PointerEventArgs e)
    {
        if (!_aiming)
            return;
        var delta = e.GetPosition(Particles) - _origin!.Value;
        if (Math.Abs(delta.X) + Math.Abs(delta.Y) < 8)
            return;
        _angle = Math.Round(Utils.RadToDeg(Math.Atan2(delta.Y, delta.X)));
        Code.Code = Format(Params());
    }

    private void StageReleased(object? sender, PointerReleasedEventArgs e)
    {
        _aiming = false;
        Emit(Params());
    }
}
