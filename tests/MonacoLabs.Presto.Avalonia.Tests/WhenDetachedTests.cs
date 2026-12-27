using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;

namespace MonacoLabs.Presto.Tests;

public sealed class WhenDetachedTests : BridgeTestBase
{
    private static readonly AnimationBuilder Fade = Presto.Build().Opacity(0).Duration(200).Ease("linear");

    private readonly StackPanel _panel = new();
    private readonly Window _window;

    public WhenDetachedTests() => _window = Show(_panel);

    [AvaloniaFact]
    public void ADetachedLoopPausesAndTheEngineIdles()
    {
        var box = Attached();
        var animation = Loop(box);
        Frames.Advance(200, 16);

        Detach(box);

        Assert.True(animation.Paused);
        Assert.False(animation.IsScheduled);
        Assert.Null(Presto.Engine._head);
        Assert.False(Frames.IsRunning);
    }

    [AvaloniaFact]
    public void ReattachingResumesAtTheSameProgress()
    {
        var box = Attached();
        var animation = Loop(box);
        Frames.Advance(200, 16);
        Detach(box);
        var stopped = animation.CurrentTime;
        var opacity = box.Opacity;

        _panel.Children.Add(box);
        Frames.Advance(500, 16);
        Assert.False(animation.Paused);
        Assert.InRange(animation.CurrentTime, stopped + 480, stopped + 530);
        Assert.NotEqual(opacity, box.Opacity);
    }

    [AvaloniaFact]
    public void ReattachingResumesTheAdditiveValueAtTheSameProgress()
    {
        var box = Attached();
        var animation = Loop(box, composition: Composition.Additive);
        Frames.Advance(200, 16);
        Detach(box);
        var stopped = animation.CurrentTime;
        Assert.True(Presto.Engine.Additive.Parked.TryGetValue(box, out _));

        _panel.Children.Add(box);
        Frames.Advance(500, 16);
        Assert.False(animation.Paused);
        Assert.InRange(animation.CurrentTime, stopped + 480, stopped + 530);
        Assert.Equal(1 - animation.CurrentTime % 1000 / 1000, box.Opacity, 3);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAdditiveAnimationCompletedWhileDetachedShowsItsFinalValueOnReattach(bool complete)
    {
        var box = Attached();
        var animation = Presto.Animate(box, new AvaloniaAnimationParams { [Visual.OpacityProperty] = 0, Duration = 1000, Ease = "linear", Composition = Composition.Additive });
        Frames.Advance(200, 16);
        Detach(box);

        if (complete)
        {
            animation.Complete();
        }
        else
        {
            animation.Resume();
            Frames.Advance(1000, 16);
        }
        Assert.True(animation.Completed);
        Attach(box);
        Frames.Advance(32, 16);

        Assert.Equal(0, box.Opacity, 6);
    }

    [AvaloniaTheory]
    [InlineData(Composition.Replace, false)]
    [InlineData(Composition.Additive, false)]
    [InlineData(Composition.Additive, true)]
    public void AControlDetachedForGoodIsCollectedWithItsAnimation(Composition composition, bool inTimeline)
    {
        var (box, animation) = AnimateAndRemove(composition, inTimeline);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(box.IsAlive);
        Assert.False(animation.IsAlive);
    }

    [AvaloniaFact]
    public void RevertWritesTheBaseValuesBack()
    {
        var box = Attached();
        var animation = Loop(box, WhenDetached.Revert);
        Frames.Advance(200, 16);
        Assert.NotEqual(1, box.Opacity);

        Detach(box);

        Assert.Equal(1, box.Opacity);
        Assert.True(animation.Canceled);
    }

    [AvaloniaFact]
    public void RevertLeavesAPropertyStillInItsDelayAlone()
    {
        var box = Attached();
        var animation = Presto.Animate(box, new AvaloniaAnimationParams
        {
            [Visual.OpacityProperty] = TweenValue.FromTo(0, 1),
            Duration = 200,
            Delay = 1000,
            ImmediateRender = false,
            WhenDetached = WhenDetached.Revert,
        });
        Frames.Advance(200, 16);
        box.Opacity = .5;

        Detach(box);

        Assert.Equal(.5, box.Opacity);
        Assert.True(animation.Canceled);
    }

    [AvaloniaFact]
    public void ContinueKeepsPlaying()
    {
        PrestoAvalonia.WhenDetached = WhenDetached.Continue;
        var box = Attached();
        var animation = Loop(box);
        Frames.Advance(200, 16);

        Detach(box);
        var detachedAt = animation.CurrentTime;
        Frames.Advance(100, 16);

        Assert.True(animation.IsScheduled);
        Assert.True(animation.CurrentTime > detachedAt);
    }

    [AvaloniaFact]
    public void AnAnimationOnABrushTheBridgeMadeFollowsItsVisual()
    {
        var box = Attached();
        Seeked(box, new AvaloniaAnimationParams { ["Background"] = "#0000ff" });
        var brush = (SolidColorBrush)box.Background!;
        var animation = Presto.Animate(brush, new AnimationParams { ["Opacity"] = 0, Duration = 1000, Loop = true });
        Frames.Advance(200, 16);

        Detach(box);

        Assert.True(animation.Paused);
    }

    [AvaloniaFact]
    public void AVisualAndAPlainObjectTogetherContinue()
    {
        var box = Attached();
        var animation = Presto.Animate(new object[] { box, new Plain() }, new AnimationParams { ["Opacity"] = 0, Duration = 1000, Loop = true });
        Frames.Advance(200, 16);

        Detach(box);

        Assert.False(animation.Paused);
        Assert.True(animation.IsScheduled);
    }

    [AvaloniaFact]
    public void AnAnimationCreatedBeforeAttachKeepsRunningAndPausesOnALaterDetach()
    {
        var box = Box();
        var animation = Loop(box);
        Frames.Advance(200, 16);
        Assert.False(animation.Paused);

        _panel.Children.Add(box);
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(100, 16);
        Assert.False(animation.Paused);

        Detach(box);
        Assert.True(animation.Paused);
    }

    [AvaloniaFact]
    public void AUserPauseBeforeDetachIsNotResumedOnReattach()
    {
        var box = Attached();
        var animation = Loop(box);
        Frames.Advance(200, 16);
        animation.Pause();

        Detach(box);
        _panel.Children.Add(box);
        Frames.Advance(100, 16);

        Assert.True(animation.Paused);
    }

    [AvaloniaFact]
    public void AUserResumeWhileDetachedResumes()
    {
        var box = Attached();
        var animation = Loop(box);
        Frames.Advance(200, 16);
        Detach(box);

        animation.Resume();
        Frames.Advance(100, 16);

        Assert.True(animation.IsScheduled);
        Assert.False(animation.Paused);
    }

    [AvaloniaFact]
    public void TheParamsOverrideWinsOverTheDefault()
    {
        PrestoAvalonia.WhenDetached = WhenDetached.Continue;
        var box = Attached();
        var animation = Loop(box, WhenDetached.Pause);
        Frames.Advance(200, 16);

        Detach(box);

        Assert.True(animation.Paused);
    }

    [AvaloniaFact]
    public void TheBuilderOverrideWinsOverTheDefault()
    {
        var box = Attached();
        var animation = box.Animate(b => b.Opacity(0).Duration(1000).Loop().WhenDetached(WhenDetached.Continue));
        Frames.Advance(200, 16);

        Detach(box);

        Assert.False(animation.Paused);
    }

    [AvaloniaFact]
    public void TheReducedFormKeepsTheOverride()
    {
        Presto.Defaults.ReducedMotion = true;
        var box = Attached();
        var animation = Loop(box, WhenDetached.Continue, new() { ["Opacity"] = 0.5, Duration = 1000 });
        Frames.Advance(200, 16);

        Detach(box);

        Assert.False(animation.Paused);
    }

    [AvaloniaFact]
    public void AnAwaitedThenCompletesAfterReattach()
    {
        var box = Attached();
        var done = Presto.Animate(box, new AnimationParams { ["Opacity"] = 0, Duration = 1000 }).Then();
        Frames.Advance(200, 16);

        Detach(box);
        Frames.Advance(2000, 16);
        Dispatcher.UIThread.RunJobs();
        Assert.False(done.IsCompleted);

        _panel.Children.Add(box);
        Frames.Advance(1000, 16);
        Dispatcher.UIThread.RunJobs();
        Assert.True(done.IsCompleted);
    }

    [AvaloniaFact]
    public void ATimelinePausesOnlyOnceEveryChildsVisualHasDetachedAndResumesOnReattach()
    {
        var (first, second) = (Attached(), Attached());
        var timeline = LoopOver(first, second);
        Frames.Advance(200, 16);

        Detach(first);
        Assert.False(timeline.Paused);
        Assert.True(timeline.IsScheduled);

        Detach(second);
        Assert.True(timeline.Paused);
        var stopped = timeline.CurrentTime;

        _panel.Children.Add(first);
        Frames.Advance(500, 16);
        Assert.False(timeline.Paused);
        Assert.InRange(timeline.CurrentTime, stopped + 480, stopped + 530);
    }

    [AvaloniaFact]
    public void ATimelineWithAPlainObjectChildContinues()
    {
        var box = Attached();
        var timeline = Presto.CreateTimeline(new TimelineParams { Loop = true })
            .Add(box, new AnimationParams { ["Opacity"] = 0, Duration = 1000 })
            .Add(new Plain(), new AnimationParams { ["Opacity"] = 0, Duration = 1000 }, 0);
        Frames.Advance(200, 16);

        Detach(box);

        Assert.False(timeline.Paused);
        Assert.True(timeline.IsScheduled);
    }

    [AvaloniaFact]
    public void RevertRevertsEveryChild()
    {
        PrestoAvalonia.WhenDetached = WhenDetached.Revert;
        var (first, second) = (Attached(), Attached());
        var timeline = LoopOver(first, second);
        Frames.Advance(200, 16);

        Detach(first);
        Detach(second);

        Assert.True(timeline.Canceled);
        Assert.Equal(1, first.Opacity);
        Assert.Equal(1, second.Opacity);
    }

    [AvaloniaFact]
    public void AnExitGhostRunsToCompletionWhenItsWindowCloses()
    {
        var box = Attached();
        var ghost = PrestoAvalonia.AnimateExit(box, Fade)!;
        _panel.Children.Remove(box);
        Frames.Advance(50, 16);

        _window.Close();
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(300, 16);

        Assert.True(ghost.UIThread!.Completed);
    }

    [AvaloniaFact]
    public void APresenceEnterOnADetachingControlIsRevertedByPresenceNotHeldPaused()
    {
        Timer? enter = null;
        var box = Box();
        Presence.SetEnter(box, Presto.Build().Opacity(from: 0).Duration(200).Ease("linear").OnBegin(t => enter = t));
        Attach(box);
        Frames.Advance(50, 16);

        Detach(box);

        Assert.True(enter!.Canceled);
        Assert.Equal(1, box.Opacity);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AMotionStateAnimationIsLeftToMotion(AnimationThread thread)
    {
        var box = Attached();
        PrestoAvalonia.SetThread(box, thread);
        Motion.SetStates(box, [new MotionState { When = ".selected", Motion = Presto.Build().Opacity(0.4).Duration(100).Ease("linear") }]);
        box.Classes.Add("selected");
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Frames.Advance(50, 10);
        Assert.Equal(thread == AnimationThread.PreferCompositor, FadeOf(box) is not null);
        Assert.InRange(OpacityOf(box), 0.6, 0.8);

        Detach(box);
        Assert.Equal(1, OpacityOf(box), 6);
        Attach(box);
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Frames.Advance(200, 10);

        Assert.Equal(0.4, OpacityOf(box), 6);
    }

    [AvaloniaFact]
    public void APageTransitionFinishesWhenItsPagesDetach()
    {
        var (from, to) = (Attached(), Attached());
        var transition = new PrestoPageTransition { Enter = Presto.Build().Opacity(from: 0).Duration(100).Ease("linear"), Exit = Fade, Thread = AnimationThread.UIThread };
        var done = transition.Start(from, to, true, CancellationToken.None);
        Frames.Advance(50, 16);

        Detach(from);
        Detach(to);
        Frames.Advance(300, 16);
        Dispatcher.UIThread.RunJobs();

        Assert.True(done.IsCompleted);
    }

    [AvaloniaFact]
    public void ALayoutTransitionFinishesWhenItsControlDetaches()
    {
        var spacer = new Border { Height = 10 };
        _panel.Children.Add(spacer);
        var box = Attached();
        var transition = box.AnimateLayout(200, Eases.None);
        spacer.Height += 40;
        _window.UpdateLayout();
        Frames.Advance(50, 16);
        Assert.False(transition.Completed);

        Detach(box);
        var detachedAt = transition.Progress;
        Frames.Advance(16);
        Assert.True(transition.Progress > detachedAt);

        Frames.Advance(300, 16);
        Assert.True(transition.Completed);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACompletedAnimationRestartedPausesAtTheNextDetach(bool prunedByReattach)
    {
        var box = Attached();
        var animation = Presto.Animate(box, new AnimationParams { ["Opacity"] = 0, Duration = 1000 });
        Frames.Advance(1100, 16);
        Assert.True(animation.Canceled);
        if (prunedByReattach)
        {
            Detach(box);
            Attach(box);
        }
        else
        {
            Presto.Animate(box, new AnimationParams { ["X"] = 100, Duration = 1000 });
        }

        animation.Restart();
        Detach(box);
        Assert.True(animation.Paused);
        Assert.False(animation.Canceled);

        Attach(box);
        Assert.False(animation.Paused);
    }

    [AvaloniaFact]
    public void ACompletedTimelineRestartedPausesAtTheNextDetach()
    {
        var (first, second) = (Attached(), Attached());
        var timeline = LoopOver(first, second);
        timeline.Loop = 0;
        Frames.Advance(1100, 16);
        Assert.True(timeline.Canceled);
        // Drops it from the list of the first alone.
        Detach(first);
        Attach(first);

        timeline.Restart();
        Detach(first);
        Assert.False(timeline.Paused);

        Detach(second);
        Assert.True(timeline.Paused);
        Assert.False(timeline.Canceled);
    }

    [AvaloniaFact]
    public void ARevertedAnimationRestartedRevertsAtTheNextDetach()
    {
        var box = Attached();
        var animation = Loop(box, WhenDetached.Revert);
        Frames.Advance(200, 16);
        Detach(box);
        Attach(box);

        animation.Restart();
        Frames.Advance(200, 16);
        Assert.NotEqual(1, box.Opacity);
        Detach(box);

        Assert.True(animation.Canceled);
        Assert.Equal(1, box.Opacity);
    }

    [AvaloniaTheory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public void AnAnimationCreatedInADetachHandlerPausesAtTheNextDetach(bool afterAnother, bool handlerFirst, bool removesParent)
    {
        var box = Box();
        var removed = removesParent ? new Border { Child = box } : box;
        Attach(removed);
        Animation? created = null;
        if (handlerFirst)
            box.DetachedFromVisualTree += Create;
        if (afterAnother)
            Loop(box);
        if (!handlerFirst)
            box.DetachedFromVisualTree += Create;

        Detach(removed);
        Assert.False(created!.Paused);
        Attach(removed);
        Detach(removed);

        Assert.True(created.Paused);

        void Create(object? sender, VisualTreeAttachmentEventArgs e) => created ??= LoopX(box);
    }

    [AvaloniaFact]
    public void AnAnimationCreatedInTheDetachHandlerOfAParentPausesAtTheNextDetach()
    {
        var box = Box();
        var parent = new Border { Child = box };
        Attach(parent);
        Animation? created = null;
        parent.DetachedFromVisualTree += (_, _) => created ??= LoopX(box);

        Detach(parent);
        Assert.False(created!.Paused);
        Attach(parent);
        Detach(parent);

        Assert.True(created.Paused);
    }

    [AvaloniaFact]
    public void AnAnimationCreatedAsItsWindowClosesPausesAtTheNextDetach()
    {
        var box = Box();
        var window = Show(box);
        Animation? created = null;
        box.DetachedFromVisualTree += (_, _) => created ??= LoopX(box);

        window.Close();
        window.Content = null;
        Assert.False(created!.Paused);
        Attach(box);
        Detach(box);

        Assert.True(created.Paused);
    }

    [AvaloniaFact]
    public void AnAnimationCreatedFromOnPauseLeavesTheOthersPaused()
    {
        var box = Attached();
        Animation? created = null;
        var canceled = Presto.Animate(box, new AnimationParams { ["Width"] = 100, Duration = 1000 });
        var creating = Presto.Animate(box, new AnimationParams { ["Height"] = 100, Duration = 1000, OnPause = _ => created ??= LoopX(box) });
        var loop = Loop(box);
        canceled.Cancel();

        Detach(box);

        Assert.True(creating.Paused);
        Assert.True(loop.Paused);
        Assert.False(created!.Paused);

        Attach(box);
        Detach(box);
        Assert.True(created.Paused);
    }

    [AvaloniaFact]
    public void ASetIsNotTracked()
    {
        var trackers = AvaloniaPropertyRegistry.Instance.GetRegisteredAttached(typeof(Border)).Single(p => p.Name == "Trackers");
        var box = Attached();

        Presto.Set(box, new AnimationParams { ["Opacity"] = .3 });
        Assert.Null(box.GetValue(trackers));

        Loop(box);
        Assert.NotNull(box.GetValue(trackers));
    }

    [AvaloniaFact]
    public void RepeatedPrestoSetCallsDoNotAccumulateInDetachTracker()
    {
        var trackers = AvaloniaPropertyRegistry.Instance.GetRegisteredAttached(typeof(Border)).Single(p => p.Name == "Trackers");
        var box = Attached();

        for (var i = 0; i < 50; i++)
        {
            Presto.Set(box, new AnimationParams { ["Opacity"] = i / 50.0 });
        }
        Assert.Null(box.GetValue(trackers));

        for (var i = 0; i < 50; i++)
        {
            var animation = Presto.Animate(box, new AnimationParams { ["Opacity"] = i / 50.0, Duration = 0, Autoplay = false });
            animation.Resume();
            Assert.True(animation.Completed);
            Assert.True(animation.Canceled);
        }
        Assert.Single(Assert.IsAssignableFrom<System.Collections.IEnumerable>(box.GetValue(trackers)));

        Detach(box);
        Assert.Null(box.GetValue(trackers));
    }

    private Timeline LoopOver(Border first, Border second) =>
        Presto.CreateTimeline(new TimelineParams { Loop = true })
            .Add(first, new AnimationParams { ["Opacity"] = 0, Duration = 1000, Ease = "linear" })
            .Add(second, new AnimationParams { ["Opacity"] = 0, Duration = 1000, Ease = "linear" }, 0);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private (WeakReference Box, WeakReference Animation) AnimateAndRemove(Composition composition, bool inTimeline)
    {
        var box = Attached();
        Timer animation = inTimeline
            ? Presto.CreateTimeline(new TimelineParams { Loop = true }).Add(box, new AnimationParams { ["Opacity"] = 0, Duration = 1000, Composition = composition })
            : Loop(box, composition: composition);
        Frames.Advance(200, 16);
        Detach(box);
        return (new WeakReference(box), new WeakReference(animation));
    }

    private Border Attached()
    {
        var box = Box();
        Attach(box);
        return box;
    }

    private void Attach(Border box)
    {
        _panel.Children.Add(box);
        Dispatcher.UIThread.RunJobs();
    }

    private void Detach(Border box)
    {
        _panel.Children.Remove(box);
        Dispatcher.UIThread.RunJobs();
        // The renderer holds a removed visual until its next pass, which would keep it alive past the collection test's GC.
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(16);
        Frames.Advance(16);
    }

    private static Animation LoopX(Border box) => Presto.Animate(box, new AnimationParams { ["X"] = 100, Duration = 1000, Loop = true });

    private static Animation Loop(Border box, WhenDetached? whenDetached = null, AvaloniaAnimationParams? whenReduced = null, Composition? composition = null) =>
        Presto.Animate(box, new AvaloniaAnimationParams
        {
            [Visual.OpacityProperty] = 0,
            Duration = 1000,
            Loop = true,
            Ease = "linear",
            WhenDetached = whenDetached,
            WhenReduced = whenReduced,
            Composition = composition,
        });

    private sealed class Plain
    {
        public double Opacity { get; set; } = 1;
    }
}
