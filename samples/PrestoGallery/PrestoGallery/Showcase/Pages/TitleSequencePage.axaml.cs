using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Shaders;
using MonacoLabs.Presto.Text;
using MonacoLabs.Presto.Values;
using static MonacoLabs.Presto.PrestoKeys;
using Path = Avalonia.Controls.Shapes.Path;

namespace PrestoGallery.Showcase.Pages;

/// <summary>
/// A cinema-style title sequence on one scrubbable timeline: Parallax prism stage awakened via FilteredImage color
/// grading, a Screen-blended SkSL ShaderCanvas optical light layer, serif WriteIn prologue, motion-path comet with
/// additive render-thread particles, keyframe-diamond morph into the Presto monogram badge framed by concentric
/// squircle rings, variable-font outline reveal, prismatic diffraction-foil Shine, and frosted BackdropBlur cards.
/// </summary>
public partial class TitleSequencePage : ShowcasePage
{
    private const double CometFlight = 940;

    private static readonly TimelineLabel Open = new("open"), CometBeat = new("comet"), Ignite = new("ignite"),
        Morph = new("morph"), TitleBeat = new("title"), Tagline = new("tagline"),
        ShineBeat = new("shine"), CardsBeat = new("cards"), Out = new("out");

    /// <summary>The title stage's optical light shader, which the Desktop head can warm.</summary>
    public static readonly ShaderProgram BackdropProgram =
        ShaderProgram.Load(new("avares://PrestoGallery/Assets/Shaders/title-backdrop.sksl"));

    private static readonly ShaderProgram FoilProgram =
        ShaderProgram.Load(new("avares://PrestoGallery/Assets/Shaders/diffraction-foil.sksl"));

    private static readonly EmitterParams BurstGlow = new()
    {
        Burst = 28, Lifetime = (420, 860), Speed = (0.04, 0.24), Spread = 180, Drag = 3.2,
        Size = ParticleCurve.Through((0, 12), (0.2, 30, Eases.OutQuad), (1, 4)),
        Opacity = new(0.85, 0),
        ColorOverLife = new(
            (0, PrestoColor.Parse("#FFFFFF")), (0.25, PrestoColor.Parse("#82B4FF")),
            (0.6, PrestoColor.Parse("#2DD4BF")), (1, PrestoColor.Parse("#A77BFF00"))),
        Shape = ParticleShape.Glow() with { Blend = Blend.Add },
    };

    private static readonly EmitterParams BurstStreaks = new()
    {
        Burst = 36, Lifetime = (340, 720), Speed = (0.15, 0.46), Spread = 180, Drag = 3.6,
        Size = new(4.5, 1), Opacity = new(0.95, 0),
        Colors = [PrestoColor.Parse("#FFFFFF"), PrestoColor.Parse("#82B4FF"), PrestoColor.Parse("#2DD4BF"), PrestoColor.Parse("#FFB547")],
        Shape = ParticleShape.Streak with { Blend = Blend.Add },
    };

    private static readonly EmitterParams StreakSparks = new()
    {
        Burst = 18, Lifetime = (280, 580), Speed = (0.12, 0.32), Angle = 0, Spread = 28, Drag = 3.4,
        Size = new(4, 1), Opacity = new(0.9, 0),
        Colors = [PrestoColor.Parse("#2DD4BF"), PrestoColor.Parse("#C3DBFF"), PrestoColor.Parse("#FFFFFF")],
        Shape = ParticleShape.Streak with { Blend = Blend.Add },
    };

    private static readonly EmitterParams Stardust = new()
    {
        Burst = 28, Lifetime = (600, 1200), Speed = (0.01, 0.05), Angle = -90, Spread = 55, Area = (460, 38),
        Size = ParticleCurve.Through((0, 4), (0.35, 16, Eases.OutQuad), (1, 0)),
        Opacity = new(0.75, 0),
        Colors = [PrestoColor.Parse("#C3DBFF"), PrestoColor.Parse("#2DD4BF"), PrestoColor.Parse("#FFB547")],
        Shape = ParticleShape.Glow() with { Blend = Blend.Add },
    };

    private readonly ShaderEffect _backdrop = new(BackdropProgram);
    private Timeline? _timeline;
    private bool _scrubbing;
    private bool _syncing;

    public TitleSequencePage()
    {
        InitializeComponent();
        _backdrop.Set("deep", Palette.AccentDeep.Color);
        _backdrop.Set("accent", Palette.Accent.Color);
        _backdrop.Set("aqua", Palette.Aqua.Color);
        _backdrop.Set("violet", Palette.Violet.Color);
        _backdrop.Set("amber", Palette.Amber.Color);
        // In the browser a software raster runs a program one pixel at a time, over a second for each frame of this stage.
        if (!App.Launch.SoftwareRendering)
        {
            Backdrop.ShaderEffect = _backdrop;
            TitleShine.ShaderEffect = new ShaderEffect(FoilProgram);
        }

        Scrubber.AddHandler(PointerPressedEvent, (_, _) => _scrubbing = true, RoutingStrategies.Tunnel);
        Scrubber.AddHandler(PointerReleasedEvent, (_, _) => _scrubbing = false, RoutingStrategies.Tunnel);
    }

    internal Timeline? Sequence => _timeline;

    protected override void OnAttached()
    {
        foreach (var path in new[] { Monogram, BadgeOutline, Trail, OuterFrame, InnerFrame, LeftRule, RightRule, IconShaders, IconParticles, IconType, IconTimelines })
            PrestoAvalonia.CreateDrawable(path);
        PrestoAvalonia.AfterArrange(Headline, Build);
    }

    private void Build()
    {
        var timeline = BuildSequence();
        if (Presto.Defaults.ReducedMotion)
            timeline.Pause().Seek(timeline.Labels[CardsBeat.Name]).Seek(timeline.IterationDuration);
        SyncBar(timeline);
    }

    private Timeline BuildSequence()
    {
        #region snippet TitleSequenceTimeline
        var chars = PrestoAvalonia.SplitText(Headline, new SplitTextParams { Words = null, Chars = new SplitPieceParams(), Outlines = true }).Chars;
        TitleShine.Data = CombineOutlines(chars, Headline);

        var cardIcons = new Control[] { IconShaders, IconParticles, IconType, IconTimelines };
        var cardShines = new Control[] { CardShine0, CardShine1, CardShine2, CardShine3 };
        var streaks = new Control[] { TopStreak, BottomStreak };
        var flip = Eases.Spring(bounce: .32, duration: 720);
        var heroTilt = Eases.Spring(bounce: .34, duration: 780);
        var impact = Monogram.TranslatePoint(new Point(64, 26), Stage)!.Value;
        var streakOrigin = EmblemCanvas.TranslatePoint(new Point(18, 54), Stage)!.Value;
        var titleCenter = HeadlineHost.TranslatePoint(new Point(HeadlineHost.Bounds.Width / 2, HeadlineHost.Bounds.Height / 2), Stage)!.Value;
        var reduced = Presto.Defaults.ReducedMotion;

        var timeline = Presto.CreateTimeline()
            .Label(Open, 0)
            .Add(new[] { TopBar, BottomBar }, b => b.ScaleY(from: 0, to: 1).Duration(650).Ease(Eases.OutCubic), Open)
            .Add(BackdropArt, new AvaloniaAnimationParams
            {
                [FilteredImage.BrightnessProperty] = TweenValue.FromTo(0.22, 0.48),
                [FilteredImage.SaturateProperty] = TweenValue.FromTo(0.4, 0.72),
                [Blur] = TweenValue.FromTo(8, 3.5),
                Duration = 1200,
                Ease = Eases.OutSine,
            }, Open)
            .Add(_backdrop, b => b.Property("aura", from: 0.1, to: 0.45).Duration(950).Ease(Eases.OutSine), Open)
            // Serif prologue traces in, fills completely solid white, holds briefly, then lifts away before the comet lands.
            .Sync(Recipes.WriteIn(Prologue, duration: 520, ease: Eases.OutCubic, step: 20, hold: true), Open + 40)
            .Add(Prologue, b => b.Y(from: 0, to: -22).Opacity(from: 1, to: 0).Duration(380).Ease(Eases.InQuad), Open + 1500)
            .Label(CometBeat, 1460)
            .Sync(BuildComet(), CometBeat)
            .Add(new[] { OuterFrame, InnerFrame }, new()
            {
                [Draw] = TweenValue.FromTo("0 0", "0 1"),
                Duration = 1050,
                Ease = Eases.InOutCubic,
                Delay = Presto.Stagger(140),
            }, CometBeat + 200)
            .Label(Ignite, CometBeat + CometFlight)
            .Add(BackdropArt, new AvaloniaAnimationParams
            {
                [FilteredImage.BrightnessProperty] = new TweenParams[]
                {
                    new() { To = 1.32, Duration = 240, Ease = Eases.OutQuad },
                    new() { To = 1.0, Duration = 980, Ease = Eases.OutCubic },
                },
                [FilteredImage.SaturateProperty] = new TweenParams[]
                {
                    new() { To = 1.28, Duration = 240, Ease = Eases.OutQuad },
                    new() { To = 1.08, Duration = 980, Ease = Eases.OutCubic },
                },
                [Blur] = TweenValue.FromTo(3.5, 0),
                Duration = 540,
                Ease = Eases.OutCubic,
            }, Ignite)
            .Add(_backdrop, b => b.Property("flare", k => k.To(1, duration: 220, ease: Eases.OutQuad).To(0.24, duration: 960, ease: Eases.OutCubic)), Ignite)
            .Add(Shockwave, b => b.Scale(from: 0.45, to: 2.8).Opacity(k => k.To(0.85, duration: 60).To(0, duration: 600, ease: Eases.OutQuad)).Duration(660).Ease(Eases.OutCubic), Ignite)
            .Add(Monogram, new()
            {
                [Draw] = TweenValue.FromTo("0 0", "0 1"),
                [Scale] = new TweenParams { From = .58, To = 1, Ease = Eases.Spring(bounce: .44, duration: 640) },
                Duration = 720,
                Ease = Eases.InOutQuad,
            }, Ignite)
            .Add(BadgeOutline, new()
            {
                [Draw] = TweenValue.FromTo("0 0", "0 1"),
                Duration = 820,
                Ease = Eases.InOutCubic,
            }, Ignite + 100)
            .Label(Morph, Ignite + 920)
            // Animation keyframe diamond morphs into the Presto P monogram as the glossy squircle badge materializes in 3D.
            .Add(Monogram, new()
            {
                [Data] = PrestoAvalonia.MorphTo((Geometry)this.FindResource("PrestoMarkP")!),
                [ShadowColor] = "#0A1736",
                [ShadowY] = 3,
                [ShadowBlur] = TweenValue.FromTo(0, 8),
                [ShadowOpacity] = TweenValue.FromTo(0, 0.55),
                Duration = 660,
                Ease = Eases.InOutCubic,
            }, Morph)
            .Add(Monogram, b => b.Fill(k => k.Color("#2DD4BF00", "#FFFFFFFF", ColorSpace.Oklch, HueInterpolation.Shorter,
                duration: 600, ease: Eases.OutCubic)), Morph + 80)
            .Add(Monogram, b => b.Property(Shape.StrokeThicknessProperty, from: 3.4, to: 0).Duration(460).Ease(Eases.OutQuad), Morph + 220)
            .Add(BadgeSurface, new()
            {
                ["Opacity"] = TweenValue.FromTo(0, 1),
                [Scale] = new TweenParams { From = 0.84, To = 1, Ease = heroTilt },
                [ShadowColor] = "#4C8DFF",
                [ShadowBlur] = TweenValue.FromTo(0, 28),
                [ShadowOpacity] = TweenValue.FromTo(0, 0.52),
                Duration = 660,
                Ease = Eases.OutCubic,
            }, Morph + 80)
            .Add(BadgeOutline, b => b.Fill(k => k.Color("#FF6B7A00", "#4C8DFF38", ColorSpace.Oklch, HueInterpolation.Longer, duration: 340, ease: Eases.OutQuad)
                .Color("#4C8DFF00", ColorSpace.Oklch, duration: 360, ease: Eases.OutSine))
                .Opacity(from: 1, to: 0).Duration(700), Morph + 80)
            .Add(BadgeRig, new()
            {
                [RotateY] = new TweenParams { From = -22, To = 0, Ease = heroTilt },
                [RotateX] = new TweenParams { From = 12, To = 0, Ease = heroTilt },
                Duration = 760,
            }, Morph + 60)
            .Add(streaks, new()
            {
                [X] = new TweenParams { From = -28, To = 0, Ease = Eases.OutBack(1.8) },
                [ScaleX] = new TweenParams { From = 0.25, To = 1, Ease = Eases.OutCubic },
                ["Opacity"] = TweenValue.FromTo(0, 1),
                Duration = 460,
                Delay = Presto.Stagger(80),
            }, Morph + 240)
            .Add(new[] { OuterFrame, InnerFrame }, new()
            {
                [Scale] = new TweenParams[] { new() { To = 0.20, Duration = 240, Ease = Eases.OutQuad }, new() { To = 0, Duration = 600, Ease = Eases.InOutSine } },
                Composition = Composition.Offset,
            }, Morph + 220)
            .Add(MarkShine, b => b.Property("Position", from: 0, to: 1).Opacity(k => k.To(0.85, duration: 150).To(0, duration: 460)).Duration(610).Ease(Eases.InOutSine), Morph + 320)
            .Label(TitleBeat, Morph + 620)
            .Add(_backdrop, b => b.Property("horizon", k => k.To(1, duration: 420, ease: Eases.OutCubic).To(0.28, duration: 1080, ease: Eases.OutSine)), TitleBeat)
            .Add(chars, new AvaloniaAnimationParams
            {
                [RotateX] = TweenValue.FromTo(-82, 0),
                [Blur] = TweenValue.FromTo(14, 0),
                ["Opacity"] = TweenValue.FromTo(0, 1),
                [TextElement.FontVariationsProperty] = new TweenParams[]
                {
                    new() { From = "wght=150, wdth=72", To = "wght=900, wdth=116", Duration = 500, Ease = Eases.OutCubic },
                    new() { To = "wght=800, wdth=104", Duration = 360, Ease = Eases.InOutSine },
                },
                Duration = 860,
                Ease = Eases.OutCubic,
                Delay = Presto.Stagger(60, new() { From = StaggerFrom.Center }),
            }, TitleBeat)
            .Add(Headline, new()
            {
                [Warp] = new TweenParams[] { new() { To = .34 }, new() { To = 0 } },
                [WarpPhase] = TweenValue.FromTo(0, 2 * Math.PI),
                Duration = 800,
                Ease = Eases.InOutSine,
            }, TitleBeat + 820)
            .Label(Tagline, TitleBeat + 1160)
            .Add(new[] { LeftRule, RightRule }, new() { [Draw] = TweenValue.FromTo("0 0", "0 1"), Duration = 540, Ease = Eases.OutCubic }, Tagline)
            .Add(Subtitle, new()
            {
                [Text] = Presto.ScrambleText(new() { Chars = "uppercase", From = ScrambleFrom.Center }),
                ["Opacity"] = new TweenParams { From = 0, To = 1, Ease = Eases.Rough(points: 8, clamp: true, randomize: false, taper: RoughTaper.Out) },
                Duration = 900,
                Ease = Eases.OutQuad,
            }, Tagline)
            .Label(ShineBeat, Tagline + 840)
            .Add(TitleShine, b => b.Property("Position", from: 0, to: 1)
                .Opacity(k => k.To(0.95, duration: 150, ease: Eases.OutQuad).To(0.95, duration: 460).To(0, duration: 210, ease: Eases.InQuad))
                .Duration(820).Ease(Eases.InOutSine), ShineBeat)
            .Add(MarkShine, b => b.Property("Position", from: 0, to: 1).Opacity(k => k.To(0.65, duration: 140).To(0, duration: 440)).Duration(580).Ease(Eases.InOutSine), ShineBeat + 120)
            .Add(_backdrop, b => b.Property("sweep", from: 0, to: 1).Duration(820).Ease(Eases.InOutSine), ShineBeat)
            .Label(CardsBeat, ShineBeat + 740)
            .Add(Cards.Children, new()
            {
                [RotateY] = new TweenParams { From = 68, To = 0, Ease = flip },
                [Y] = new TweenParams { From = 28, To = 0, Ease = flip },
                [BackdropBlur] = TweenValue.FromTo(0, 14),
                ["Opacity"] = TweenValue.FromTo(0, 1),
                Duration = 800,
                Ease = Eases.OutQuart,
                Delay = Presto.Stagger(95),
            }, CardsBeat)
            .Add(cardIcons, new() { [Draw] = TweenValue.FromTo("0 0", "0 1"), Duration = 500, Ease = Eases.OutCubic, Delay = Presto.Stagger(95) }, CardsBeat + 220)
            .Add(cardShines, b => b.Property("Position", from: 0, to: 1)
                .Opacity(k => k.To(0.75, duration: 120).To(0, duration: 360)).Duration(480).Ease(Eases.InOutSine).Delay(Presto.Stagger(95)), CardsBeat + 360)
            .Add(_backdrop, b => b.Property("aura", to: 0.95).Property("flare", to: 0.18).Duration(780).Ease(Eases.OutSine), CardsBeat)
            .Set(BadgeRig, new() { [Perspective] = 760, [RotateY] = 0, [RotateX] = 0 }, 0)
            .Set(BadgeSurface, new() { ["Opacity"] = 0, [Scale] = 0.84, [ShadowBlur] = 0, [ShadowOpacity] = 0 }, 0)
            .Set(streaks, new() { ["Opacity"] = 0, [X] = -28, [ScaleX] = 0.25 }, 0)
            .Set(Cards.Children, new() { ["Opacity"] = 0, [RotateY] = 68, [Y] = 28, [Perspective] = 900, [BackdropBlur] = 0 }, 0)
            .Set(chars, new() { ["Opacity"] = 0, [RotateX] = -82, [Blur] = 14, [Perspective] = 680 }, 0)
            .Set(OuterFrame, new() { [Scale] = 1 }, 0)
            .Set(InnerFrame, new() { [Scale] = 1 }, 0)
            .Label(Out, "+=240")
            .Add(new TimerParams { Duration = 620 }, Out);

        timeline.Add(Camera, b => b.Scale(from: 1.07, to: 1).Duration(timeline.Duration).Ease(Eases.OutSine), Open);
        // Gentle opposing breath on the rounded-square aura frames; additive so the morph pulse stacks cleanly on top.
        timeline.Add(OuterFrame, new()
        {
            [Scale] = new TweenParams[] { new() { To = 1.05 }, new() { To = 1 } },
            Duration = timeline.Duration,
            Ease = Eases.InOutSine,
            Composition = Composition.Additive,
        }, Open);
        timeline.Add(InnerFrame, new()
        {
            [Scale] = new TweenParams[] { new() { To = 0.96 }, new() { To = 1 } },
            Duration = timeline.Duration,
            Ease = Eases.InOutSine,
            Composition = Composition.Additive,
        }, Open);

        if (!reduced)
        {
            var cometEmitter = BuildCometParticles();
            timeline
                .AddEffect(() => Particles.Emit(cometEmitter, default(Point)), CometBeat)
                .AddEffect(() => Particles.Emit([(BurstGlow, impact), (BurstStreaks, impact)]), Ignite)
                .AddEffect(() => Particles.Emit(StreakSparks, streakOrigin), Morph + 240)
                .AddEffect(() => Particles.Emit(Stardust, titleCenter), ShineBeat + 140);
        }
        timeline.Init();
        #endregion

        timeline.OnUpdate = SyncBar;
        timeline.OnComplete = SyncBar;
        if (LoopToggle.IsChecked == true)
            timeline.Loop = LoopCount.Infinite;
        _timeline = timeline;
        return timeline;
    }

    private Timeline BuildComet()
    {
        var flight = PrestoAvalonia.CreateMotionPath(Trail);
        return Presto.CreateTimeline()
            .Add(Comet, new()
            {
                [X] = flight.X,
                [Y] = flight.Y,
                [Rotate] = flight.Rotate,
                ["Opacity"] = new TweenParams { From = 0, To = 1, Duration = 150 },
                [ShadowColor] = "#82B4FF",
                [ShadowBlur] = 18,
                [ShadowOpacity] = 1,
                Duration = CometFlight,
                Ease = Eases.InOutSine,
            }, 0)
            .Add(Trail, new()
            {
                [Draw] = new TweenParams[]
                {
                    new() { From = "0 0", To = "0 .5", Duration = CometFlight * .45 },
                    new() { To = "0.6 1", Duration = CometFlight * .3 },
                    new() { To = "1 1", Duration = CometFlight * .25 },
                },
                Ease = Eases.InOutSine,
            }, 0)
            .Add(Comet, b => b.Scale(0).Opacity(0).Duration(280).Ease(Eases.OutQuad), CometFlight);
    }

    private EmitterParams BuildCometParticles()
    {
        var origin = EmblemCanvas.TranslatePoint(default, Stage)!.Value;
        // Sample Trail's cubic Bezier in stage coordinates so the render-thread sparks ride the exact drawn arc.
        var p0 = new Point(origin.X - 510, origin.Y + 74);
        var p1 = new Point(origin.X - 300, origin.Y + 248);
        var p2 = new Point(origin.X - 84, origin.Y + 202);
        var p3 = new Point(origin.X + 64, origin.Y + 26);
        var pts = new (double X, double Y)[13];
        for (var i = 0; i < pts.Length; i++)
        {
            var t = i / (double)(pts.Length - 1);
            var u = 1 - t;
            var x = (u * u * u * p0.X) + (3 * u * u * t * p1.X) + (3 * u * t * t * p2.X) + (t * t * t * p3.X);
            var y = (u * u * u * p0.Y) + (3 * u * u * t * p1.Y) + (3 * u * t * t * p2.Y) + (t * t * t * p3.Y);
            pts[i] = (x, y);
        }
        return new EmitterParams
        {
            Along = new EmitterPath(MotionPath.Through(pts), CometFlight, Eases.InOutSine, AlignAngle: true),
            Rate = 240,
            Lifetime = (360, 760),
            Speed = (0.02, 0.08),
            Angle = 180,
            Spread = 18,
            Size = ParticleCurve.Through((0, 14), (0.3, 7), (1, 0)),
            Opacity = new(0.85, 0),
            ColorOverLife = new(
                (0, PrestoColor.Parse("#FFFFFF")), (0.3, PrestoColor.Parse("#82B4FF")),
                (0.7, PrestoColor.Parse("#2DD4BF")), (1, PrestoColor.Parse("#A77BFF00"))),
            Shape = ParticleShape.Glow() with { Blend = Blend.Add },
        };
    }

    // Combines the split outline pieces into one geometry so TitleShine sweeps strictly inside the settled PRESTO letters.
    private static GeometryGroup CombineOutlines(IReadOnlyList<Control> chars, Visual host)
    {
        var group = new GeometryGroup { FillRule = FillRule.NonZero };
        foreach (var piece in chars)
        {
            if (piece is not Path { Data: { } data } || piece.TranslatePoint(default, host) is not { } at)
                continue;
            var clone = data.Clone();
            clone.Transform = new TranslateTransform(at.X, at.Y);
            group.Children.Add(clone);
        }
        return group;
    }

    private void SyncBar(MonacoLabs.Presto.Timer timer)
    {
        if (!_scrubbing)
        {
            _syncing = true;
            Scrubber.Value = timer.IterationProgress;
            _syncing = false;
        }
        TimeText.Text = string.Create(CultureInfo.InvariantCulture, $"{timer.IterationCurrentTime / 1000:0.0} s / {timer.IterationDuration / 1000:0.0} s");
        PlayPauseButton.Content = timer.Paused || timer.Completed ? "Play" : "Pause";
    }

    private void PlayPauseClicked(object? sender, RoutedEventArgs e)
    {
        if (_timeline is not { } timeline)
            return;
        if (timeline.Completed)
            timeline.Restart();
        else if (timeline.Paused)
            timeline.Play();
        else
            timeline.Pause();
        SyncBar(timeline);
    }

    private void ReplayClicked(object? sender, RoutedEventArgs e)
    {
        if (_timeline is not { } timeline)
            return;
        timeline.Restart();
        SyncBar(timeline);
    }

    private void LoopChanged(object? sender, RoutedEventArgs e)
    {
        if (_timeline is not { } timeline)
            return;
        var time = timeline.CurrentTime;
        timeline.Loop = LoopToggle.IsChecked == true ? LoopCount.Infinite : 0;
        if (time > timeline.Duration)
            timeline.CurrentTime = timeline.Duration - timeline.IterationDuration + (time % timeline.IterationDuration);
        if (timeline.Completed && LoopToggle.IsChecked == true)
            timeline.Restart();
        SyncBar(timeline);
    }

    private void Scrub(object? sender, RangeBaseValueChangedEventArgs e)
    {
        if (_syncing || _timeline is not { } timeline)
            return;
        timeline.IterationProgress = timeline.Reversed ? 1 - e.NewValue : e.NewValue;
        SyncBar(timeline);
    }
}
