using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Interactivity;
using Avalonia.Media;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Compositor;
using PrestoGallery.Showcase;

namespace PrestoGallery.Pages;

public partial class CompositorPage : ShowcasePage
{
    #region snippet ThreadBuilders
    private static readonly AnimationBuilder Fits = Presto.Build().X(150).Duration(1000).Ease(Eases.InOutSine).Loop().Alternate();
    private static readonly AnimationBuilder Unfit = Presto.Build().X(150).Blur(3).Duration(1000).Ease(Eases.InOutSine).Loop().Alternate();
    #endregion

    #region snippet XamlBuilders
    public static readonly AnimationBuilder Sway = Presto.Build().X(150).Duration(1000).Ease(Eases.InOutSine).Loop().Alternate();
    public static readonly AnimationBuilder Deal = Presto.Build().X(from: 60, to: 0).Opacity(from: 0, to: 1).Duration(700).Delay(Presto.Stagger(250)).Ease(Eases.OutQuint);
    public static readonly AnimationBuilder Fold = Presto.Build().X(-60).Opacity(0).Duration(700).Delay(Presto.Stagger(250)).Ease(Eases.InQuad);
    #endregion

    #region snippet BrushBuilders
    private static readonly AnimationBuilder Recolor = Presto.Build().Background(TweenValue.Of(Palette.Coral)).Duration(1400).Ease(Eases.InOutSine).Loop().Alternate();
    private static readonly AnimationBuilder Sweep = Presto.Build().Background(TweenValue.Of(Conic(360))).Duration(3000).Ease(Eases.None).Loop();
    private static readonly AnimationBuilder Drift = Presto.Build().Background(TweenValue.Of(Radial(.7))).Duration(1600).Ease(Eases.InOutSine).Loop().Alternate();

    private static ConicGradientBrush Conic(double angle) => new()
    {
        Angle = angle,
        GradientStops = { new GradientStop(Palette.Accent.Color, 0), new GradientStop(Palette.Aqua.Color, .5), new GradientStop(Palette.Accent.Color, 1) },
    };

    private static RadialGradientBrush Radial(double at) => new()
    {
        Center = new(at, at, RelativeUnit.Relative),
        GradientOrigin = new(at, at, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Palette.AccentPale.Color, 0), new GradientStop(Palette.Violet.Color, .45), new GradientStop(Palette.AccentDeep.Color, 1) },
    };
    #endregion

    private readonly (Border Dot, TextBlock Readout, AnimationBuilder Builder, AnimationThread Thread)[] _lanes;
    private readonly Ellipse[] _dots;
    private readonly Canvas[] _tail;
    private CompositorAnimation[] _motions = [];
    private CompositorAnimation[] _brushMotions = [];

    public CompositorPage()
    {
        InitializeComponent();

        _dots = [.. OrbitScene.Dots.Select(dot =>
        {
            var ellipse = new Ellipse
            {
                Width = OrbitScene.DotRadius * 2,
                Height = OrbitScene.DotRadius * 2,
                Fill = OrbitScene.RingBrushes[dot.Ring],
            };
            Canvas.SetLeft(ellipse, dot.Center.X - OrbitScene.DotRadius);
            Canvas.SetTop(ellipse, dot.Center.Y - OrbitScene.DotRadius);
            return ellipse;
        })];

        // Each segment is a full-size layer, so its Rotate turns the ellipse on it around the middle of the panel.
        _tail = [.. Enumerable.Range(0, OrbitScene.TailLength).Select(i =>
        {
            var radius = OrbitScene.TailRadius(i);
            var head = new Ellipse { Width = radius * 2, Height = radius * 2, Fill = Palette.Aqua, Opacity = OrbitScene.TailOpacity(i) };
            Canvas.SetLeft(head, (OrbitScene.Extent / 2) - radius);
            Canvas.SetTop(head, (OrbitScene.Extent / 2) - OrbitScene.CometOrbit - radius);
            return new Canvas { Width = OrbitScene.Extent, Height = OrbitScene.Extent, Children = { head } };
        })];

        UiOrbit.Children.AddRange(_dots);
        UiOrbit.Children.AddRange(Enumerable.Reverse(_tail));

        _lanes = [.. new[] { Fits, Unfit }.SelectMany((builder, row) => Enum.GetValues<AnimationThread>().Select((thread, column) =>
        {
            var dot = new Border { Classes = { "dot" } };
            if (builder == Unfit) dot.Classes.Add("unfit");
            var readout = new TextBlock { Classes = { "caption" } };
            var lane = new StackPanel { Classes = { "lane" }, Children = { new Border { Classes = { "orbit", "lane" }, Child = dot }, readout } };
            Grid.SetRow(lane, row + 1);
            Grid.SetColumn(lane, column + 1);
            ThreadGrid.Children.Add(lane);
            return (dot, readout, builder, thread);
        }))];
        #region snippet ThreadQuery
        PrestoAvalonia.CanAnimateOnCompositor(Unfit, out var reason);
        UnfitLabel.Text = $"X + Blur · {reason} doesn't fit";
        #endregion
        ThreadCode.Code = $"{Snippets.ThreadBuilders}\n\n{Snippets.ThreadQuery}\n\n{Snippets.ThreadModes}";

        ConicSwatch.Background = Conic(0);
        UiConicSwatch.Background = Conic(0);
        RadialSwatch.Background = Radial(.3);
        UiRadialSwatch.Background = Radial(.3);
        BrushCode.Code = $"{Snippets.BrushBuilders}\n\n{Snippets.BrushTwins}";
        XamlCode.Code = $"{Snippets.ThreadTrigger}\n\n{Snippets.ThreadArrivals}\n\n{Snippets.XamlBuilders}";
        DealRows();
    }

    /// <summary>The looping compositor animations on the real controls, which the transport drives.</summary>
    public IReadOnlyList<CompositorAnimation> Motions => _motions;

    /// <summary>The brush lane's compositor animations, which the transport leaves alone so they stay in step with their UI-thread twins.</summary>
    public IReadOnlyList<CompositorAnimation> BrushMotions => _brushMotions;

    /// <summary>What each thread-mode lane reports: the fitting builder first, each in UIThread, Compositor, PreferCompositor order.</summary>
    public IReadOnlyList<string?> ThreadReadouts => [.. _lanes.Select(lane => lane.Readout.Text)];

    protected override void OnAttached()
    {
        Orbit.Scene = new OrbitScene();
        Presto.Animate(_dots, OrbitScene.RingAnimation);
        Presto.Animate(_tail, OrbitScene.CometAnimation);
        Presto.CreateTimer(new() { OnUpdate = _ => Orbit.Post(new OrbitScene.Heartbeat(Stopwatch.GetTimestamp())) });

        _motions =
        [
            PulseButton.AnimateOnCompositor(new() { ["Scale"] = 1.12, Duration = 700, Ease = Eases.InOutSine, Loop = true, Alternate = true }),
            BobCard.AnimateOnCompositor(new() { ["Y"] = -10, Duration = 900, Ease = Eases.InOutSine, Loop = true, Alternate = true }),
            Gear.AnimateOnCompositor(new() { ["Rotate"] = 360, Duration = 2400, Ease = Eases.None, Loop = true }),
            BreatheToggle.AnimateOnCompositor(new() { ["Opacity"] = .3, Duration = 1100, Ease = Eases.InOutSine, Loop = true, Alternate = true }),
        ];

        #region snippet BrushTwins
        _brushMotions = [SolidSwatch.AnimateOnCompositor(Recolor), ConicSwatch.AnimateOnCompositor(Sweep), RadialSwatch.AnimateOnCompositor(Drift)];
        Presto.Animate(UiSolidSwatch, Recolor.ToParams());
        Presto.Animate(UiConicSwatch, Sweep.ToParams());
        Presto.Animate(UiRadialSwatch, Drift.ToParams());
        #endregion

        foreach (var (dot, readout, builder, thread) in _lanes)
        {
            #region snippet ThreadModes
            try
            {
                var run = dot.Animate(builder, thread);
                readout.Text = run.OnCompositor ? "render thread" : "UI thread";
            }
            catch (NotSupportedException e)
            {
                readout.Text = e.Message;
            }
            #endregion
        }
    }

    private void Freeze(object? sender, RoutedEventArgs e) => UiThread.Freeze(TimeSpan.FromSeconds(2));

    /// <summary>Adds the same four rows to both lists.</summary>
    public void DealRows()
    {
        foreach (var rows in new[] { RenderRows, UiRows })
        {
            foreach (var row in new[] { "Queen of cups", "Two of wands", "The lantern", "Nine of coins" }) rows.Items.Add(row);
        }
    }

    /// <summary>Empties both lists, whose rows leave as ghosts.</summary>
    public void ClearRows()
    {
        RenderRows.Items.Clear();
        UiRows.Items.Clear();
    }

    private void DealAndFreeze(object? sender, RoutedEventArgs e)
    {
        DealRows();
        FreezeAfterCommit();
    }

    private void ClearAndFreeze(object? sender, RoutedEventArgs e)
    {
        ClearRows();
        FreezeAfterCommit();
    }

    // Arrivals start in this frame's layout and exits just before it, so the freeze waits for the frame that commits them.
    private void FreezeAfterCommit() => TopLevel.GetTopLevel(this)?.RequestAnimationFrame(_ => UiThread.Freeze(TimeSpan.FromSeconds(2)));

    private void PauseMotions(object? sender, RoutedEventArgs e)
    {
        foreach (var motion in _motions) motion.Pause();
    }

    private void ResumeMotions(object? sender, RoutedEventArgs e)
    {
        foreach (var motion in _motions) motion.Resume();
    }

    private void ReverseMotions(object? sender, RoutedEventArgs e)
    {
        foreach (var motion in _motions) motion.Reverse();
    }

    private void SpeedChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        foreach (var motion in _motions) motion.Speed = e.NewValue;
    }
}
