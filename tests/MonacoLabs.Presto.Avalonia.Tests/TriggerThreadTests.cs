using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Logging;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="PrestoAvalonia.ThreadProperty"/> on the <see cref="Animate"/> triggers: the thread each play gets, and the trigger rules holding on the render thread as on the UI thread.</summary>
public sealed class TriggerThreadTests : CompositorTestBase
{
    private static AnimationBuilder SlideX(double to = 40) => Presto.Build().X(to).Duration(100).Ease(Eases.None);

    private static AnimationBuilder LoopX() => SlideX().Loop();

    private static CompositorAnimation? OnCompositor(Visual visual) =>
        CompositorRegistry.Holder(visual, CompositorTrackKind.Translation) as CompositorAnimation;

    /// <summary>Where the animation of <paramref name="visual"/> has moved it, on whichever thread it runs.</summary>
    private static double At(Visual visual) => OnCompositor(visual)?.ScratchOf(visual)?.X ?? X(visual);

    // The engine stops listing a paused animation, so it is found while it still plays.
    private static Func<bool> PausedOf(Visual visual)
    {
        if (OnCompositor(visual) is { } compositor) return () => compositor.Paused;
        var animation = Assert.Single(Presto.GetAnimations(visual));
        return () => animation.Paused;
    }

    private static bool Playing(Visual visual) => OnCompositor(visual) != null || Presto.GetAnimations(visual).Count > 0;

    private static Border Bar(AnimationThread thread)
    {
        var bar = ShowBar();
        PrestoAvalonia.SetThread(bar, thread);
        return bar;
    }

    private static void AssertThread(AnimationThread thread, Visual visual)
    {
        Assert.Equal(thread != AnimationThread.UIThread, OnCompositor(visual) != null);
        Assert.Equal(thread == AnimationThread.UIThread ? 1 : 0, Presto.GetAnimations(visual).Count);
    }

    private static void Tap(Border bar)
    {
        var window = WindowOf(bar);
        var at = bar.TranslatePoint(new Point(5, 10), window)!.Value;
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
    }

    [AvaloniaFact]
    public void TheThreadIsInheritedAndDefaultsToTheUIThread()
    {
        var bar = ShowBar();
        Assert.Equal(AnimationThread.UIThread, PrestoAvalonia.GetThread(bar));

        PrestoAvalonia.SetThread(WindowOf(bar), AnimationThread.PreferCompositor);

        Assert.Equal(AnimationThread.PreferCompositor, PrestoAvalonia.GetThread(bar));
        var added = new Border();
        Animate.SetOnAttached(added, SlideX());
        ((Canvas)bar.Parent!).Children.Add(added);
        Assert.NotNull(OnCompositor(added));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    [InlineData(AnimationThread.Compositor)]
    public void EveryTriggerPlaysOnTheThreadItsElementAsksFor(AnimationThread thread)
    {
        var (attached, tapped, changed, cued) = (Bar(thread), Bar(thread), Bar(thread), Bar(thread));
        var cue = new Cue();
        Animate.SetOnAttached(attached, SlideX());
        Animate.SetOnTapped(tapped, SlideX());
        Animate.SetOnChanged(changed, SlideX());
        Animate.SetCue(cued, cue);
        Animate.SetOnCue(cued, SlideX());

        Tap(tapped);
        Animate.SetWatch(changed, 1);
        Animate.SetWatch(changed, 2);
        cue.Raise();

        foreach (var bar in new[] { attached, tapped, changed, cued })
        {
            AssertThread(thread, bar);
        }
        Run(3);
        Assert.All(new[] { attached, tapped, changed, cued }, bar => Assert.InRange(At(bar), 5, 39));
    }

    [AvaloniaFact]
    public void AThreadChangeTakesEffectAtTheNextPlayAndLeavesARunningAnimationAlone()
    {
        var bar = Bar(AnimationThread.UIThread);
        var cue = new Cue();
        Animate.SetCue(bar, cue);
        Animate.SetOnCue(bar, SlideX());
        cue.Raise();
        var running = Assert.Single(Presto.GetAnimations(bar));

        PrestoAvalonia.SetThread(bar, AnimationThread.PreferCompositor);
        Assert.Same(running, Assert.Single(Presto.GetAnimations(bar)));
        Assert.Null(OnCompositor(bar));

        cue.Raise();
        Assert.True(running.Canceled);
        AssertThread(AnimationThread.PreferCompositor, bar);
    }

    [AvaloniaFact]
    public void ForcingTheCompositorThrowsWhenATriggerPlaysWhatItCannotCarry()
    {
        var bar = Bar(AnimationThread.Compositor);
        var builder = Presto.Build().Property("Width", 60).Duration(100);

        Animate.SetOnChanged(bar, builder);
        Animate.SetWatch(bar, 1);

        Assert.Throws<NotSupportedException>(() => Animate.SetWatch(bar, 2));
        Assert.Throws<NotSupportedException>(() => Animate.SetOnAttached(bar, builder));
    }

    [AvaloniaFact]
    public void ATextRevealStaysOnTheUIThread()
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var block = new TextBlock { Text = "Hello there", [TextReveal.PiecesProperty] = TextPieces.Words, [PrestoAvalonia.ThreadProperty] = AnimationThread.Compositor };
        ShowWhite(block);

        Animate.SetOnAttached(block, Presto.Build().Opacity(from: 0).Duration(100));
        Tick();

        var pieces = block.GetVisualDescendants().OfType<TextPiece>().ToList();
        Assert.Contains(pieces, piece => Presto.GetAnimations(piece).Count > 0);
        Assert.All(pieces, piece => Assert.Null(CompositorRegistry.Holder(piece, CompositorTrackKind.Opacity)));
        Assert.Empty(log.Entries);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void DetachingRevertsAndReattachingPlaysFromTheStart(AnimationThread thread)
    {
        var bar = Bar(thread);
        var canvas = (Canvas)bar.Parent!;
        Animate.SetOnAttached(bar, SlideX());
        Run(4);
        Assert.InRange(At(bar), 5, 39);

        canvas.Children.Remove(bar);
        Tick();
        Assert.False(Playing(bar));
        Assert.Equal(0d, X(bar));

        canvas.Children.Add(bar);
        AssertThread(thread, bar);
        Tick();
        Assert.Equal(30, Extent(bar, Colors.Red)!.Value.Left, 1d);
        Run(10);
        Assert.Equal(70, Extent(bar, Colors.Red)!.Value.Left, 1d);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ANewValueOrNullRevertsTheAnimation(AnimationThread thread)
    {
        var bar = Bar(thread);
        Animate.SetOnAttached(bar, SlideX());
        Run(4);

        Animate.SetOnAttached(bar, Presto.Build().Opacity(0).Duration(100).Ease(Eases.None));
        Tick();
        Assert.Equal(0, At(bar));
        AssertNear(Colors.Red, Row(bar, 50)[31], 4);
        Run(3);

        Animate.SetOnAttached(bar, null);
        Tick();
        Assert.Equal(1, bar.Opacity);
        Assert.Equal(Colors.Red, Center(bar));
        Assert.Empty(Presto.GetAnimations(bar));
        Assert.Null(CompositorRegistry.Holder(bar, CompositorTrackKind.Opacity));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ALoopPausesWhileHiddenAndResumesWhereItWas(AnimationThread thread)
    {
        var bar = Bar(thread);
        Animate.SetOnAttached(bar, LoopX());
        var paused = PausedOf(bar);
        Run(3);
        var hiddenAt = At(bar);

        bar.IsVisible = false;
        Run(30);
        Assert.True(paused());
        Assert.Equal(hiddenAt, At(bar));

        bar.IsVisible = true;
        Assert.False(paused());
        Run(1);
        Assert.InRange(At(bar), hiddenAt, hiddenAt + 15);
        Assert.Equal(30 + At(bar), Extent(bar, Colors.Red)!.Value.Left, 8d);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AttachingHiddenStartsPausedAndPlaysWhenShown(AnimationThread thread)
    {
        var canvas = (Canvas)ShowBar().Parent!;
        var added = new Border { IsVisible = false, [PrestoAvalonia.ThreadProperty] = thread };
        Animate.SetOnAttached(added, SlideX());

        canvas.Children.Add(added);
        var paused = PausedOf(added);
        Run(20);
        Assert.True(paused());
        Assert.Equal(0, At(added));

        added.IsVisible = true;
        Run(3);
        Assert.InRange(At(added), 5, 39);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ACompletedAnimationKeepsItsEndAndIsLeftAloneByVisibility(AnimationThread thread)
    {
        var bar = Bar(thread);
        Animate.SetOnAttached(bar, SlideX());
        Run(20);

        bar.IsVisible = false;
        Tick();
        bar.IsVisible = true;
        Run(5);

        Assert.Equal(40, At(bar));
        Assert.Equal(70, Box(bar).Left, 1d);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ShowingDoesNotResumeAPauseTheTriggerDidNotMake(AnimationThread thread)
    {
        var bar = Bar(thread);
        Animate.SetOnAttached(bar, LoopX());
        var paused = PausedOf(bar);
        Run(3);
        if (OnCompositor(bar) is { } compositor) compositor.Pause();
        else Presto.GetAnimations(bar)[0].Pause();

        bar.IsVisible = false;
        bar.IsVisible = true;

        Assert.True(paused());
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ALoopReplaysInItsOtherFormWhenTheFlagFlips(AnimationThread thread)
    {
        var bar = Bar(thread);
        Animate.SetOnAttached(bar, LoopX().WhenReduced(reduced => reduced.Opacity(.5).Loop(false)));
        Run(3);

        Presto.Defaults.ReducedMotion = true;
        Assert.Equal(0, At(bar));
        Run(20);
        Assert.Equal(.5, bar.Opacity);

        Presto.Defaults.ReducedMotion = false;
        Assert.Equal(1, bar.Opacity);
        AssertThread(thread, bar);
        Run(3);
        Assert.InRange(At(bar), 5, 39);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, 3)]
    [InlineData(AnimationThread.PreferCompositor, 3)]
    [InlineData(AnimationThread.PreferCompositor, 20)]
    public void ABuilderNamingAPropertyReplaysWhenItChanges(AnimationThread thread, int frames)
    {
        var bar = Bar(thread);
        Animate.SetOnAttached(bar, SlideX().ReplayOn(Control.TagProperty));
        AssertThread(thread, bar);
        Run(frames);

        bar.Tag = 1;

        Assert.Equal(0, At(bar));
        AssertThread(thread, bar);
        Run(20);
        Assert.Equal(40, At(bar));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AOneShotRestartsOnEachRaiseAndRevertsWhenItCompletes(AnimationThread thread)
    {
        var bar = Bar(thread);
        var completed = 0;
        var cue = new Cue();
        Animate.SetCue(bar, cue);
        Animate.SetOnCue(bar, SlideX().OnComplete(_ => completed++));
        cue.Raise();
        Run(4);
        var reached = At(bar);
        Assert.InRange(reached, 10, 39);

        cue.Raise();
        Run(1);
        Assert.InRange(At(bar), 0, reached - 1);
        Run(20);

        Assert.Equal(1, completed);
        Assert.False(Playing(bar));
        Assert.Equal(0d, X(bar));
        Assert.Equal(30, Box(bar).Left, 1d);

        cue.Raise();
        AssertThread(thread, bar);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AOneShotUnderReduceAllRevertsAtOnce(AnimationThread thread)
    {
        Presto.Defaults.ReduceAll = true;
        var bar = Bar(thread);
        var completed = 0;
        var cue = new Cue();
        Animate.SetCue(bar, cue);
        Animate.SetOnCue(bar, SlideX().OnComplete(_ => completed++));

        cue.Raise();
        Run(2);

        Assert.Equal(1, completed);
        Assert.False(Playing(bar));
        Assert.Equal(0d, X(bar));
        Assert.Equal(30, Box(bar).Left, 1d);
    }

    [AvaloniaFact]
    public void AFadeStartedInTheAttachDrawsOverAControlsOwnOpacity()
    {
        var canvas = (Canvas)ShowBar().Parent!;
        canvas.Children.Clear();
        var added = new Border { Background = Brushes.Red, Width = 100, Height = 100, Opacity = .5, [PrestoAvalonia.ThreadProperty] = AnimationThread.PreferCompositor };
        Animate.SetOnAttached(added, Presto.Build().Opacity(from: 0, to: 1).Duration(1000).Ease(Eases.None));

        canvas.Children.Add(added);
        Tick();
        AssertNear(Colors.White, Center(added), 6);
        TickFor(250);

        AssertNear(Color.FromRgb(255, 191, 191), Center(added), 8);
    }

    [AvaloniaFact]
    public void AFallbackIsNotedOncePerBuilderAndReason()
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var unfit = Presto.Build().Property("Width", 60).Duration(100);
        for (var i = 0; i < 3; i++) Animate.SetOnAttached(Bar(AnimationThread.PreferCompositor), unfit);

        var noted = Assert.Single(log.Entries).Values;
        Assert.Equal(["Border", "Animate", "Width"], noted);

        Animate.SetOnAttached(Bar(AnimationThread.UIThread), Presto.Build().Property("Width", 60).Duration(100));
        Animate.SetOnAttached(Bar(AnimationThread.PreferCompositor), SlideX());
        Assert.Single(log.Entries);
    }

    [AvaloniaFact]
    public void WarmingUpDrawsNothingAndLeavesNothingRunning()
    {
        var bar = ShowBar();
        var before = Capture(bar);
        var created = new List<Timer>();
        Presto.Engine.Diagnostics.Enabled = true;
        Presto.Engine.Diagnostics.TimerCreated += created.Add;
        try
        {
            PrestoAvalonia.WarmUpCompositor(bar);
        }
        finally
        {
            Presto.Engine.Diagnostics.TimerCreated -= created.Add;
        }
        Run(3);

        Assert.Equal(0, Difference(before, Capture(bar)));
        Assert.NotEmpty(created);
        Assert.All(created, timer => Assert.True(timer.Paused, "the warm-up left an animation running"));
        Assert.False(Playing(bar));
    }

    [AvaloniaFact]
    public void WarmingUpOutsideTheTreeWaitsForTheAttach()
    {
        var canvas = (Canvas)ShowBar().Parent!;
        var added = new Border();
        var created = new List<Timer>();
        Presto.Engine.Diagnostics.Enabled = true;
        Presto.Engine.Diagnostics.TimerCreated += created.Add;
        try
        {
            PrestoAvalonia.WarmUpCompositor(added);
            Assert.Empty(created);

            canvas.Children.Add(added);
            var ran = created.Count;
            Assert.NotEqual(0, ran);

            canvas.Children.Remove(added);
            canvas.Children.Add(added);
            Assert.Equal(ran, created.Count);
        }
        finally
        {
            Presto.Engine.Diagnostics.TimerCreated -= created.Add;
        }
    }
}
