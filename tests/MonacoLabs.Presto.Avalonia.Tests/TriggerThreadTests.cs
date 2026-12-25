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

    // The engine stops listing a paused animation, so it is found while it still plays.
    private static Func<bool> PausedOf(Visual visual)
    {
        if (OnCompositor(visual) is { } compositor)
            return () => compositor.Paused;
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

    private static void Tap(Border bar, double x = 5)
    {
        var window = WindowOf(bar);
        var at = bar.TranslatePoint(new Point(x, 10), window)!.Value;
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
        Assert.All(new[] { attached, tapped, changed, cued }, bar => Assert.InRange(XOf(bar), 5, 39));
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
        Assert.InRange(XOf(bar), 5, 39);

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
        Assert.Equal(0, XOf(bar));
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
        var hiddenAt = XOf(bar);

        bar.IsVisible = false;
        Run(30);
        Assert.True(paused());
        Assert.Equal(hiddenAt, XOf(bar));

        bar.IsVisible = true;
        Assert.False(paused());
        Run(1);
        Assert.InRange(XOf(bar), hiddenAt, hiddenAt + 15);
        Assert.Equal(30 + XOf(bar), Extent(bar, Colors.Red)!.Value.Left, 8d);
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
        Assert.Equal(0, XOf(added));

        added.IsVisible = true;
        Run(3);
        Assert.InRange(XOf(added), 5, 39);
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

        Assert.Equal(40, XOf(bar));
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
        if (OnCompositor(bar) is { } compositor)
            compositor.Pause();
        else
            Presto.GetAnimations(bar)[0].Pause();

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
        Assert.Equal(0, XOf(bar));
        Run(20);
        Assert.Equal(.5, bar.Opacity);

        Presto.Defaults.ReducedMotion = false;
        Assert.Equal(1, bar.Opacity);
        AssertThread(thread, bar);
        Run(3);
        Assert.InRange(XOf(bar), 5, 39);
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

        Assert.Equal(0, XOf(bar));
        AssertThread(thread, bar);
        Run(20);
        Assert.Equal(40, XOf(bar));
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
        var reached = XOf(bar);
        Assert.InRange(reached, 10, 39);

        cue.Raise();
        Run(1);
        Assert.InRange(XOf(bar), 0, reached - 1);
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
        for (var i = 0; i < 3; i++)
            Animate.SetOnAttached(Bar(AnimationThread.PreferCompositor), unfit);

        var noted = Assert.Single(log.Entries).Values;
        Assert.Equal(["Border", "Animate", "Width"], noted);

        Animate.SetOnAttached(Bar(AnimationThread.UIThread), Presto.Build().Property("Width", 60).Duration(100));
        Animate.SetOnAttached(Bar(AnimationThread.PreferCompositor), SlideX());
        Assert.Single(log.Entries);
    }

    private static AnimationBuilder Linear(double duration) => Presto.Build().Duration(duration).Ease(Eases.None);

    /// <summary>The motion of a state, trigger or arrival, whose shadow the compositor cannot carry.</summary>
    private static AnimationBuilder Raise(double duration = 160) => Linear(duration).Y(-20).ShadowBlur(0);

    private static void SetOn(Border card, AnimationBuilder motion) => Motion.SetStates(card, [new MotionState { When = ".on", Motion = motion }]);

    private static void AssertNoteless(LogSink log) =>
        Assert.DoesNotContain(log.Entries, entry => entry.Values.Contains("Animate") || entry.Message.Contains("multiply"));

    [AvaloniaTheory]
    [InlineData(5, 20)]
    [InlineData(20, 5)]
    public void ATapOnACardMovedByLiftPulsesWithItOnTheUIThreadAndTheNextOneAloneDoesNot(int lifted, int tapped)
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        AssertDrawsAsTheUIThread(120, (card, frame) =>
        {
            if (frame == 0)
            {
                SetOn(card, Recipes.Lift(distance: 20));
                Animate.SetOnTapped(card, Recipes.Pulse(intensity: 8, duration: 400));
            }
            if (frame == lifted)
                card.Classes.Add("on");
            if (frame == tapped)
            {
                Tap(card);
                if (tapped < lifted)
                    Commit(card);
            }
            if (frame == Math.Max(lifted, tapped))
                Assert.Empty(Holders(card));
            if (frame == 60)
                card.Classes.Remove("on");
            if (frame == 90)
            {
                // Somewhere else, or it would be a double tap.
                Tap(card, 20);
                Commit(card);
                Assert.Equal(PrestoAvalonia.GetThread(card) == AnimationThread.PreferCompositor ? 1 : 0, Holders(card).Count);
            }
        });
        AssertNoteless(log);
    }

    [AvaloniaTheory]
    [InlineData("OnAttached")]
    [InlineData("Arrive")]
    public void ALoopMovesForAHoverAndReturnsToTheCompositorAfterIt(string loop)
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        AssertDrawsAsTheUIThread(90, (card, frame) =>
        {
            var onCompositor = PrestoAvalonia.GetThread(card) == AnimationThread.PreferCompositor ? 1 : 0;
            if (frame == 0)
            {
                SetOn(card, Raise());
                var breathe = Recipes.Breathe(intensity: 10, duration: 320);
                if (loop == "OnAttached")
                    Animate.SetOnAttached(card, breathe);
                else
                    Presence.SetArrive(card, breathe);
                var canvas = (Canvas)card.Parent!;
                canvas.Children.Remove(card);
                canvas.Children.Add(card);
                Commit(card);
            }
            if (frame is 8 or 45)
            {
                Assert.Equal(onCompositor, Holders(card).Count);
                card.Classes.Add("on");
                Assert.Empty(Holders(card));
            }
            if (frame is 25 or 60)
                card.Classes.Remove("on");
            if (frame is 30 or 65)
                Assert.Empty(Holders(card));
            if (frame is 40 or 75)
            {
                Assert.Equal(onCompositor, Holders(card).Count);
                if (onCompositor == 1)
                    Assert.Null(card.RenderTransform);
            }
        });
        AssertNoteless(log);
    }

    [AvaloniaFact]
    public void ALoopAndAHeldStateThatOnlyATapKeptOnTheUIThreadBothReturn()
    {
        Border shown = null!;
        AssertDrawsAsTheUIThread(80, (card, frame) =>
        {
            shown = card;
            if (frame == 0)
            {
                SetOn(card, Linear(160).X(20));
                Animate.SetOnTapped(card, Raise(320));
                Animate.SetOnAttached(card, Recipes.Breathe(intensity: 10, duration: 320));
                Commit(card);
            }
            if (frame == 5)
            {
                card.Classes.Add("on");
                Commit(card);
            }
            if (frame == 25)
            {
                Tap(card, 30);
                Assert.Empty(Holders(card));
            }
        });

        Assert.Equal(2, Holders(shown).Count);
        Assert.Null(shown.RenderTransform);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AChangeDuringAnEntranceSharesTheUIThreadWithIt(bool entranceOnUIThread)
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        AssertDrawsAsTheUIThread(60, (card, frame) =>
        {
            if (frame == 0)
            {
                var grow = Linear(640).Scale(from: .5, to: 1);
                Presence.SetEnter(card, entranceOnUIThread ? grow.Blur(0) : grow);
                Animate.SetOnChanged(card, entranceOnUIThread ? Linear(320).Y(-20) : Raise(320));
                Animate.SetWatch(card, 1);
                var canvas = (Canvas)card.Parent!;
                canvas.Children.Remove(card);
                canvas.Children.Add(card);
                Commit(card);
            }
            if (frame != 10)
                return;
            Animate.SetWatch(card, 2);
            Assert.Empty(Holders(card));
        });
        Assert.DoesNotContain(log.Entries, entry => entry.Message.Contains("multiply"));
    }

    [AvaloniaTheory]
    [InlineData("state", true)]
    [InlineData("state", false)]
    [InlineData("arrival", true)]
    [InlineData("arrival", false)]
    [InlineData("exit", true)]
    [InlineData("exit", false)]
    [InlineData("trigger", true)]
    [InlineData("trigger", false)]
    public void ATriggerAndWhatItCombinesWithStandStillTogetherInAFreezeWhicheverStartsFirst(string other, bool triggerFirst)
    {
        var frozen = new List<(CardFrame Before, CardFrame After)>();
        AssertDrawsAsTheUIThread(40, (card, frame) =>
        {
            if (frame == 0)
            {
                var (trigger, unfit) = (Linear(960).Scale(1.5), Linear(960).Y(-40).ShadowBlur(0));
                Animate.SetOnChanged(card, trigger);
                Animate.SetWatch(card, 1);
                if (other == "state")
                    SetOn(card, unfit);
                else if (other == "arrival")
                    Presence.SetEnter(card, unfit);
                else if (other == "exit")
                    Presence.SetExit(card, unfit);
            }
            if (frame == 2)
            {
                if (triggerFirst)
                    Animate.SetWatch(card, 2);
                else
                    StartOther();
                Commit(card);
            }
            if (frame == 8)
            {
                if (triggerFirst)
                    StartOther();
                else
                    Animate.SetWatch(card, 2);
                Assert.Empty(Holders(card));
            }
            if (frame == 14)
                frozen.Add((FrameOf(card), Freeze(card)));

            void StartOther()
            {
                if (other == "state")
                    card.Classes.Add("on");
                else if (other == "trigger")
                    Animate.SetOnAttached(card, Linear(960).Y(-40).ShadowBlur(0));
                else
                    card.IsVisible = false;
                if (other == "arrival")
                    card.IsVisible = true;
            }
        });

        Assert.All(frozen, freeze => Assert.Equal(freeze.Before, freeze.After));
    }

    [AvaloniaFact]
    public void AStateJoinsATriggerOnTheUIThreadAndGoesBackWhenItEnds()
    {
        Border shown = null!;
        AssertDrawsAsTheUIThread(60, (card, frame) =>
        {
            shown = card;
            if (frame == 0)
            {
                SetOn(card, Linear(160).Scale(1.5));
                Animate.SetOnTapped(card, Raise(320));
                card.Classes.Add("on");
                Commit(card);
            }
            if (frame != 15)
                return;
            Tap(card);
            Assert.Empty(Holders(card));
        });

        Assert.Single(Holders(shown));
        Assert.Null(shown.RenderTransform);
    }

    [AvaloniaFact]
    public void ATriggerThatDoesNotCombineKeepsItsOwnThread()
    {
        var bar = Bar(AnimationThread.PreferCompositor);
        SetOn(bar, Recipes.Glow());
        bar.Classes.Add("on");

        Animate.SetOnAttached(bar, SlideX());
        Run(3);

        Assert.NotNull(OnCompositor(bar));
        Assert.Null(bar.RenderTransform);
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
