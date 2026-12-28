using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MonacoLabs.Presto.Events;
using MonacoLabs.Presto.Transforms;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// Covers <c>PrestoAvalonia.OnScroll</c>, porting tests/suites/scroll.test.js — where upstream scrolls the document,
/// these set a headless <see cref="ScrollViewer"/>'s offset and tick the frame source.
/// </summary>
/// <remarks>
/// The stage is a 200 by 200 scroller holding a 100 unit target 300 units in, so with the default thresholds the target
/// enters at an offset of 100, leaves at 400 and travels 300 in between.
/// </remarks>
public sealed class ScrollObserverTests : BridgeTestBase
{
    private const double ViewportSize = 200;
    private const double TargetSize = 100;
    private const double Lead = 300;
    private const double WakeWindow = 500;

    private static (Window Window, ScrollViewer Scroller, Border Target) Show(
        Orientation orientation = Orientation.Vertical, double lead = Lead, double trail = Lead)
    {
        var stage = Stage(orientation, lead, trail);
        stage.Window.Show();
        Dispatcher.UIThread.RunJobs();
        return stage;
    }

    private static (Window Window, ScrollViewer Scroller, Border Target) Stage(
        Orientation orientation, double leadSize = Lead, double trailSize = Lead)
    {
        var target = new Border { Background = Brushes.Red };
        var lead = new Border();
        var trail = new Border();
        foreach (var (control, size) in new[] { (target, TargetSize), (lead, leadSize), (trail, trailSize) })
        {
            if (orientation == Orientation.Horizontal)
                control.Width = size;
            else
                control.Height = size;
        }

        var scroller = new ScrollViewer
        {
            Width = ViewportSize,
            Height = ViewportSize,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new StackPanel { Orientation = orientation, Children = { lead, target, trail } },
        };
        return (new Window { Content = scroller, Width = 300, Height = 300 }, scroller, target);
    }

    private ScrollObserver Observe(ScrollObserverParams parameters)
    {
        var observer = PrestoAvalonia.OnScroll(parameters);
        Frames.Advance(16);
        return observer;
    }

    private void ScrollTo(ScrollViewer scroller, double offset, Orientation orientation = Orientation.Vertical)
    {
        scroller.Offset = orientation == Orientation.Horizontal ? new Vector(offset, 0) : new Vector(0, offset);
        Dispatcher.UIThread.RunJobs();
        // Two frames: the observers are ticked on the first, and the direction is sampled at 30 fps.
        Frames.Advance(40, 20);
    }

    [AvaloniaFact]
    public void TheObserverKeepsTheSuppliedId()
    {
        var (_, _, target) = Show();
        var observer = Observe(new ScrollObserverParams { Target = target, Id = "my-scroll-observer" });

        Assert.Equal("my-scroll-observer", observer.Id);
    }

    [AvaloniaFact]
    public void TheHorizontalAxisWatchesTheHorizontalOffset()
    {
        var (_, scroller, target) = Show(Orientation.Horizontal);
        var observer = Observe(new ScrollObserverParams { Target = target, Axis = Orientation.Horizontal });

        Assert.True(observer.Horizontal);
        Assert.Equal(100d, observer.OffsetStart);

        ScrollTo(scroller, 250, Orientation.Horizontal);

        Assert.Equal(.5, observer.Progress);
        Assert.True(observer.IsInView);
    }

    [AvaloniaFact]
    public void AKeywordThresholdIsMeasuredAgainstTheContainerSize()
    {
        var (_, _, target) = Show();
        var observer = Observe(new ScrollObserverParams { Target = target, Enter = "center start" });

        Assert.Equal(200d, observer.OffsetStart);
        Assert.Equal(400d, observer.OffsetEnd);
        Assert.Equal(200d, observer.Distance);
    }

    [AvaloniaFact]
    public void APercentageThresholdIsThatFractionOfTheContainerSize()
    {
        var (_, _, target) = Show();
        var observer = Observe(new ScrollObserverParams { Target = target, Enter = "75% top" });

        Assert.Equal(150d, observer.OffsetStart);
        Assert.Equal(250d, observer.Distance);
    }

    [AvaloniaFact]
    public void ABareNumberThresholdIsPixels()
    {
        var (_, _, target) = Show();
        var observer = Observe(new ScrollObserverParams { Target = target, Enter = 120d });

        Assert.Equal(180d, observer.OffsetStart);
        Assert.Equal(220d, observer.Distance);
    }

    [AvaloniaFact]
    public void ARelativeOperatorMovesTheThresholdOffTheKeyword()
    {
        var (_, _, target) = Show();
        var observer = Observe(new ScrollObserverParams { Target = target, Enter = "bottom-=120 top" });

        Assert.Equal(220d, observer.OffsetStart);
        Assert.Equal(180d, observer.Distance);
    }

    /// <summary>A target near the start of the content would enter before scroll 0, which <c>"max"</c> clamps away.</summary>
    [AvaloniaFact]
    public void MaxClampsTheEnterThresholdToWhatTheContainerCanScroll()
    {
        var (_, _, target) = Show(lead: 100);
        var observer = Observe(new ScrollObserverParams { Target = target, Enter = "max start" });

        Assert.Equal(0d, observer.OffsetStart);
        Assert.Equal(200d, observer.OffsetEnd);
    }

    /// <summary>A target near the end of the content would leave past the last scroll position, which <c>"min"</c> clamps away.</summary>
    [AvaloniaFact]
    public void MinClampsTheLeaveThresholdToWhatTheContainerCanScroll()
    {
        var (_, _, target) = Show(trail: 100);
        var observer = Observe(new ScrollObserverParams { Target = target, Leave = "min end" });

        Assert.Equal(100d, observer.OffsetStart);
        Assert.Equal(300d, observer.OffsetEnd);
    }

    [AvaloniaFact]
    public void SyncTrueIsASmoothSyncOfOne()
    {
        var (_, _, target) = Show();
        var observer = Observe(new ScrollObserverParams { Target = target, Sync = true });

        Assert.True(observer.Sync);
        Assert.Equal(1d, observer.SyncSmooth);
    }

    [AvaloniaFact]
    public void SyncANumberIsThatSmoothing()
    {
        var (_, _, target) = Show();
        var observer = Observe(new ScrollObserverParams { Target = target, Sync = 0.5 });

        Assert.True(observer.Sync);
        Assert.Equal(.5, observer.SyncSmooth);
    }

    [AvaloniaFact]
    public void SyncLinearIsASmoothSyncOfOne()
    {
        var (_, _, target) = Show();
        var observer = Observe(new ScrollObserverParams { Target = target, Sync = "linear" });

        Assert.True(observer.Sync);
        Assert.Equal(1d, observer.SyncSmooth);
    }

    [AvaloniaFact]
    public void SyncAnEaseNameIsAnEasedSync()
    {
        var (_, _, target) = Show();
        var observer = Observe(new ScrollObserverParams { Target = target, Sync = "inOutQuad" });

        Assert.True(observer.Sync);
        Assert.Null(observer.SyncSmooth);
        Assert.NotNull(observer.SyncEase);
    }

    /// <summary>Upstream "ScrollObserver callbacks are assigned", asserted by driving them.</summary>
    [AvaloniaFact]
    public void TheEnterAndLeaveCallbacksFireInBothDirections()
    {
        var (_, scroller, target) = Show();
        var log = new List<string>();
        var updates = 0;
        var observer = Observe(new ScrollObserverParams
        {
            Target = target,
            OnEnter = _ => log.Add("enter"),
            OnLeave = _ => log.Add("leave"),
            OnEnterForward = _ => log.Add("enterForward"),
            OnLeaveForward = _ => log.Add("leaveForward"),
            OnEnterBackward = _ => log.Add("enterBackward"),
            OnLeaveBackward = _ => log.Add("leaveBackward"),
            OnUpdate = _ => updates++,
        });

        Assert.Empty(log);

        ScrollTo(scroller, 250);
        Assert.Equal(["enter", "enterForward"], log);
        Assert.True(observer.IsInView);
        Assert.True(updates > 0);

        ScrollTo(scroller, 450);
        Assert.Equal(["enter", "enterForward", "leave", "leaveForward"], log);
        Assert.False(observer.IsInView);

        // One step back before the next threshold, so the 30 fps direction sampling has the backward flag set.
        ScrollTo(scroller, 430);
        ScrollTo(scroller, 250);
        Assert.Equal(["enter", "enterForward", "leave", "leaveForward", "enter", "enterBackward"], log);
        Assert.True(observer.Backward);

        ScrollTo(scroller, 50);
        Assert.Equal(
            ["enter", "enterForward", "leave", "leaveForward", "enter", "enterBackward", "leave", "leaveBackward"],
            log);
    }

    [AvaloniaFact]
    public void LinkPausesWhatItIsGivenAndKeepsIt()
    {
        var (_, _, target) = Show();
        var animation = target.Animate(new() { ["X"] = 100 });
        var observer = Observe(new ScrollObserverParams { Target = target }).Link(animation);

        Assert.Same(animation, observer.Linked);
        Assert.True(animation.Paused);
    }

    /// <summary>The default <c>"play pause"</c> sync, upstream's method-based mode.</summary>
    [AvaloniaFact]
    public void TheDefaultSyncPlaysTheLinkedObjectOnEnterAndPausesItOnLeave()
    {
        var (_, scroller, target) = Show();
        var animation = target.Animate(new() { ["X"] = 100, Duration = 1000, Autoplay = false });
        Observe(new ScrollObserverParams { Target = target }).Link(animation);

        Assert.True(animation.Paused);

        ScrollTo(scroller, 250);
        Assert.False(animation.Paused);

        ScrollTo(scroller, 450);
        Assert.True(animation.Paused);
    }

    /// <summary>Upstream's four-name sync, whose second pair replaces the first once the scroll turns around.</summary>
    [AvaloniaFact]
    public void AFourNameSyncRunsItsBackwardPairWhenTheScrollTurnsAround()
    {
        var (_, scroller, target) = Show();
        var animation = target.Animate(new() { ["X"] = 100, Duration = 1000, Autoplay = false });
        var observer = Observe(new ScrollObserverParams { Target = target, Sync = "play pause reverse play" }).Link(animation);

        ScrollTo(scroller, 250);
        Assert.False(animation.Paused);
        Assert.False(animation.Reversed);

        ScrollTo(scroller, 450);
        Assert.True(animation.Paused);

        // One step back before the next threshold, so the 30 fps direction sampling has the backward flag set.
        ScrollTo(scroller, 430);
        ScrollTo(scroller, 250);

        Assert.True(observer.Backward);
        Assert.True(animation.Reversed);
    }

    /// <summary>Upstream "ScrollObserver linked via autoplay", where the observer takes its target from the animation.</summary>
    [AvaloniaFact]
    public void AnObserverWithoutATargetTakesTheLinkedAnimationsControl()
    {
        var (_, scroller, target) = Show();
        var animation = target.Animate(new() { ["X"] = 100, Autoplay = false });
        var observer = PrestoAvalonia.OnScroll().Link(animation);
        Frames.Advance(16);

        Assert.Same(animation, observer.Linked);
        Assert.Same(target, observer.Target);
        Assert.Same(scroller, observer.Container!.Scroller);
    }

    /// <summary>Upstream "ScrollObserver linked timeline via autoplay".</summary>
    [AvaloniaFact]
    public void AnObserverWithoutATargetTakesTheLinkedTimelinesFirstControl()
    {
        var (_, _, target) = Show();
        var timeline = Presto.CreateTimeline(new TimelineParams { Autoplay = false })
            .Add(target, new AvaloniaAnimationParams { ["X"] = 100 })
            .Add(target, new AvaloniaAnimationParams { ["Y"] = 100 });
        var observer = PrestoAvalonia.OnScroll().Link(timeline);
        Frames.Advance(16);

        Assert.Same(timeline, observer.Linked);
        Assert.Same(target, observer.Target);
    }

    [AvaloniaFact]
    public void RepeatFalseRevertsTheObserverAfterCompletion()
    {
        var (_, scroller, target) = Show();
        var observer = Observe(new ScrollObserverParams { Target = target, Repeat = false });

        Assert.False(observer.Repeat);

        ScrollTo(scroller, 250);
        Assert.False(observer.Reverted);

        ScrollTo(scroller, 450);
        Assert.True(observer.Reverted);
        Assert.False(ScrollContainer.Containers.TryGetValue(scroller, out _));
    }

    [AvaloniaFact]
    public void RefreshUpdatesTheBounds()
    {
        var (_, _, target) = Show();
        var observer = Observe(new ScrollObserverParams { Target = target });

        Assert.Equal(Lead, observer.Offset);
        Assert.Equal(100d, observer.OffsetStart);
        Assert.Equal(400d, observer.OffsetEnd);
        Assert.Equal(300d, observer.Distance);

        target.Height = TargetSize * 2;
        Dispatcher.UIThread.RunJobs();
        observer.Refresh();

        Assert.Equal(500d, observer.OffsetEnd);
        Assert.Equal(400d, observer.Distance);
    }

    [AvaloniaFact]
    public void RefreshBeforeTheObserverResolvesDoesNothing()
    {
        var (_, _, target) = Show();
        var observer = PrestoAvalonia.OnScroll(new ScrollObserverParams { Target = target });

        observer.Refresh();
        Assert.False(observer.Ready);

        Frames.Advance(16);
        Assert.True(observer.Ready);
    }

    [AvaloniaFact]
    public void RefreshScrollRemeasuresEveryObserverOfTheScrollerAtOnce()
    {
        var (_, scroller, target) = Show();
        var first = Observe(new ScrollObserverParams { Target = target });
        var second = Observe(new ScrollObserverParams { Target = target, Enter = "center start" });

        target.Height = TargetSize * 2;
        Dispatcher.UIThread.RunJobs();
        PrestoAvalonia.RefreshScroll(scroller);

        Assert.Equal(500d, first.OffsetEnd);
        Assert.Equal(500d, second.OffsetEnd);
    }

    /// <summary>Upstream "resizeTicker completing before target is resolved should not throw".</summary>
    [AvaloniaFact]
    public void CompletingTheResizeTickerBeforeTheObserverResolvesDoesNotThrow()
    {
        var (_, _, target) = Show();
        var observer = PrestoAvalonia.OnScroll(new ScrollObserverParams { Target = target });

        Assert.False(observer.Ready);
        observer.Container!.ResizeTicker.Complete();
        observer.Revert();
    }

    /// <summary>A target created during a layout pass has no ScrollViewer ancestor and no bounds until it has been through one.</summary>
    [AvaloniaFact]
    public void AnObserverOfAnUnlaidOutTargetResolvesOnceItLoads()
    {
        var (window, _, target) = Stage(Orientation.Vertical);
        var observer = PrestoAvalonia.OnScroll(new ScrollObserverParams { Target = target });
        Frames.Advance(16);

        Assert.False(observer.Ready);
        Assert.Null(observer.Container);

        window.Show();
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(16);

        Assert.True(observer.Ready);
        Assert.Equal(100d, observer.OffsetStart);
    }

    [AvaloniaFact]
    public void ALoadedTargetOutsideAScrollViewerThrowsFromOnScrollAndLink()
    {
        var target = new Border();
        new Window { Content = target }.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Throws<InvalidOperationException>(() => PrestoAvalonia.OnScroll(new ScrollObserverParams { Target = target }));
        var observer = PrestoAvalonia.OnScroll();
        Assert.Throws<InvalidOperationException>(() => observer.Link(target.Animate(new() { ["X"] = 100, Autoplay = false })));
        observer.Revert();
        Frames.Advance(16);
    }

    [AvaloniaFact]
    public void LinkingAnObjectWithNoControlThrowsFromLink()
    {
        var observer = PrestoAvalonia.OnScroll();

        Assert.Throws<InvalidOperationException>(() => observer.Link(Presto.CreateTimeline(new TimelineParams { Autoplay = false })));
        observer.Revert();
        Frames.Advance(16);
    }

    [AvaloniaFact]
    public void OnResizeFiresOnEveryContainerRefresh()
    {
        var (_, _, target) = Show();
        var resizes = 0;
        var observer = Observe(new ScrollObserverParams { Target = target, OnResize = _ => resizes++ });

        Assert.Equal(0, resizes);

        observer.Container!.RefreshObservers();
        Assert.Equal(1, resizes);

        observer.Container.RefreshObservers();
        Assert.Equal(2, resizes);
    }

    /// <summary>Upstream "Reverting an animation with onScroll should also revert the ScrollObserver".</summary>
    [AvaloniaFact]
    public void RevertingTheLinkedAnimationRevertsTheObserver()
    {
        var (_, scroller, target) = Show();
        var animation = target.Animate(new() { ["Rotate"] = 360, Autoplay = false });
        var observer = Observe(new ScrollObserverParams { Target = target }).Link(animation);

        Assert.True(ScrollContainer.Containers.TryGetValue(scroller, out _));

        animation.Revert();

        Assert.True(observer.Reverted);
        Assert.False(ScrollContainer.Containers.TryGetValue(scroller, out _));
    }

    [AvaloniaFact]
    public void AScrollerDroppedWithAnUnrevertedObserverIsCollectable()
    {
        var (window, scroller) = ObserveAndRemove();
        Frames.Advance(WakeWindow * 2, 16);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(scroller.IsAlive, "the scroll registry kept the scroller alive");
        GC.KeepAlive(window);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private (Window Window, WeakReference Scroller) ObserveAndRemove()
    {
        var (window, scroller, target) = Show();
        Observe(new ScrollObserverParams { Target = target });
        ScrollTo(scroller, 250);
        window.Content = null;
        Dispatcher.UIThread.RunJobs();
        // The window's composition tree lets go of the scroller's visual only on its next render.
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        return (window, new WeakReference(scroller));
    }

    private static StackPanel Panel(ScrollViewer scroller) => (StackPanel)scroller.Content!;

    private void Reattach(ScrollViewer scroller, Border target)
    {
        Panel(scroller).Children.Insert(1, target);
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(16);
    }

    [AvaloniaFact]
    public void ADetachedTargetsObserverIsNotEvaluatedAndReleasesTheScroller()
    {
        var (_, scroller, target) = Show();
        var updates = 0;
        var observer = Observe(new ScrollObserverParams { Target = target, OnUpdate = _ => updates++ });
        ScrollTo(scroller, 250);

        Panel(scroller).Children.Remove(target);
        Dispatcher.UIThread.RunJobs();
        var seen = updates;
        ScrollTo(scroller, 200);

        Assert.Equal(seen, updates);
        Assert.False(observer.Ready);
        Assert.False(observer.Reverted);
        Assert.Null(observer.Container);
        Assert.False(ScrollContainer.Containers.TryGetValue(scroller, out _));
    }

    [AvaloniaFact]
    public void ReattachingResumesAndReportsTheCrossingTheNewPositionImpliesWithNoCallbackAtTheDetach()
    {
        var (_, scroller, target) = Show();
        var log = new List<string>();
        var observer = Observe(new ScrollObserverParams
        {
            Target = target,
            OnEnter = _ => log.Add("enter"),
            OnLeave = _ => log.Add("leave"),
        });
        ScrollTo(scroller, 250);
        Assert.Equal(["enter"], log);

        Panel(scroller).Children.Remove(target);
        Dispatcher.UIThread.RunJobs();
        ScrollTo(scroller, 50);
        Assert.Equal(["enter"], log);

        target.Height = TargetSize * 2;
        Reattach(scroller, target);

        Assert.True(observer.Ready);
        Assert.Same(scroller, observer.Container!.Scroller);
        Assert.Equal(500d, observer.OffsetEnd);
        Assert.Equal(["enter", "leave"], log);
        Assert.False(observer.IsInView);
    }

    [AvaloniaFact]
    public void ReattachingUnderAnotherScrollViewerWatchesTheNewOne()
    {
        var (_, scroller, target) = Show();
        var (_, other, _) = Show();
        var observer = Observe(new ScrollObserverParams { Target = target });

        Panel(scroller).Children.Remove(target);
        Dispatcher.UIThread.RunJobs();
        Reattach(other, target);

        Assert.True(observer.Ready);
        Assert.Same(other, observer.Container!.Scroller);
        Assert.False(ScrollContainer.Containers.TryGetValue(scroller, out _));
    }

    [AvaloniaFact]
    public void RevertWhileSuspendedEndsTheObserverAndALaterLoadDoesNothing()
    {
        var (_, scroller, target) = Show();
        var observer = Observe(new ScrollObserverParams { Target = target });
        Panel(scroller).Children.Remove(target);
        Dispatcher.UIThread.RunJobs();

        observer.Revert();
        Reattach(scroller, target);

        Assert.True(observer.Reverted);
        Assert.False(observer.Ready);
        Assert.Null(observer.Container);
        Assert.False(ScrollContainer.Containers.TryGetValue(scroller, out _));
    }

    [AvaloniaFact]
    public void ATargetDetachedForGoodIsCollectedWithItsObserverAndLinkedAnimation()
    {
        var (window, scroller, refs) = ObserveAndDetachTarget();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.All(refs, reference => Assert.False(reference.IsAlive));
        GC.KeepAlive(window);
        GC.KeepAlive(scroller);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private (Window Window, ScrollViewer Scroller, WeakReference[] Refs) ObserveAndDetachTarget()
    {
        var (window, scroller, target) = Show();
        var animation = target.Animate(new() { ["X"] = 100, Duration = 1000, Autoplay = false });
        var observer = Observe(new ScrollObserverParams { Target = target, Snap = .25 }).Link(animation);
        ScrollTo(scroller, 250);
        Panel(scroller).Children.Remove(target);
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(WakeWindow * 2, 16);
        return (window, scroller, [new(target), new(observer), new(animation)]);
    }

    /// <summary>The data timer pauses with the wake window, unlike upstream's, which is what lets the engine idle.</summary>
    [AvaloniaFact]
    public void TheEngineIdlesAfterTheWakeWindowAndWakesOnTheNextScroll()
    {
        var (_, scroller, target) = Show();
        var observer = Observe(new ScrollObserverParams { Target = target });

        ScrollTo(scroller, 250);
        Assert.True(Presto.Engine.IsRunning);

        Frames.Advance(WakeWindow * 2, 16);

        Assert.False(Presto.Engine.IsRunning);
        Assert.False(observer.Reverted);
        Assert.True(ScrollContainer.Containers.TryGetValue(scroller, out _));
        Assert.Equal(0d, observer.Velocity);

        ScrollTo(scroller, 300);
        ScrollTo(scroller, 260);

        Assert.True(Presto.Engine.IsRunning);
        Assert.True(observer.Backward);
        Assert.True(observer.Velocity > 0);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheEngineIdlesAfterAScrollWhateverTheDefaults(bool scoped)
    {
        static void Configure(PrestoDefaults defaults)
        {
            defaults.Loop = 5;
            defaults.Delay = 100;
        }

        var (_, scroller, target) = Show();
        if (scoped)
        {
            Presto.CreateScope(new ScopeParams { Defaults = Configure })
                .Add(_ => PrestoAvalonia.OnScroll(new ScrollObserverParams { Target = target }));
        }
        else
        {
            Configure(Presto.Defaults);
            PrestoAvalonia.OnScroll(new ScrollObserverParams { Target = target });
        }
        Frames.Advance(WakeWindow * 2, 16);
        Assert.False(Presto.Engine.IsRunning);

        ScrollTo(scroller, 250);
        Assert.True(Presto.Engine.IsRunning);

        Frames.Advance(WakeWindow * 2, 16);
        Assert.False(Presto.Engine.IsRunning);
    }

    [AvaloniaFact]
    public void ScrollingWithoutObserversDoesNotWakeTheEngine()
    {
        var (_, scroller, target) = Show();
        var value = PrestoAvalonia.ScrollValue(scroller);
        Scroll.SetSpeed(target, .5);
        var earlier = Observe(new ScrollObserverParams { Target = target });
        Frames.Advance(WakeWindow * 2, 16);
        earlier.Revert();
        Assert.False(Presto.Engine.IsRunning);

        scroller.Offset = new Vector(0, 250);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(250d, value.Value);
        Assert.Equal(.5 * (250 - (Lead - ViewportSize)), RenderTransformComposer.Get(target, TransformShorthand.Y), 6);
        Assert.False(Presto.Engine.IsRunning);

        var observer = Observe(new ScrollObserverParams { Target = target });

        Assert.True(Presto.Engine.IsRunning);
        Assert.Equal(0d, observer.Velocity);
    }

    [AvaloniaFact]
    public void AnObserverCreatedInsideAScopeRevertsWithIt()
    {
        var (_, scroller, target) = Show();
        var scope = Presto.CreateScope();
        ScrollObserver? observer = null;
        scope.Add(_ => observer = PrestoAvalonia.OnScroll(new ScrollObserverParams { Target = target }));
        Frames.Advance(16);
        Assert.True(observer!.Ready);

        scope.Revert();

        Assert.True(observer.Reverted);
        Assert.False(ScrollContainer.Containers.TryGetValue(scroller, out _));
    }

    [AvaloniaFact]
    public void RevertingTheScopeOfTheFirstObserverLeavesASmoothedSyncConverging()
    {
        var (_, scroller, target) = Show();
        var scope = Presto.CreateScope();
        scope.Add(_ => PrestoAvalonia.OnScroll(new ScrollObserverParams { Target = target }));
        var animation = target.Animate(new() { ["Opacity"] = TweenValue.FromTo(0, 1), Duration = 1000, Ease = Eases.None, Autoplay = false });
        Observe(new ScrollObserverParams { Target = target, Sync = .5 }).Link(animation);
        ScrollTo(scroller, 250);
        Assert.InRange(animation.Progress, .01, .4);

        scope.Revert();
        Frames.Advance(3000, 16);

        Assert.Equal(.5, animation.Progress, 3);
    }

    [AvaloniaFact]
    public void RevertingTheScopeOfTheFirstObserverKeepsThePendingRefresh()
    {
        var (_, scroller, target) = Show();
        var scope = Presto.CreateScope();
        scope.Add(_ => PrestoAvalonia.OnScroll(new ScrollObserverParams { Target = target }));
        var other = Observe(new ScrollObserverParams { Target = target });

        Panel(scroller).Children[0].Height = Lead + 50;
        Dispatcher.UIThread.RunJobs();
        scope.Revert();
        Assert.Equal(100d, other.OffsetStart);
        Frames.Advance(300, 16);

        Assert.Equal(150d, other.OffsetStart);
    }

    [AvaloniaFact]
    public void LinkingAgainAfterResolutionSwitchesToTheNewLinkedControlAndRemeasures()
    {
        var (_, scroller, target) = Show();
        var trail = (Border)((StackPanel)scroller.Content!).Children[2];
        var observer = PrestoAvalonia.OnScroll().Link(target.Animate(new() { ["X"] = 100, Autoplay = false }));
        Frames.Advance(16);
        Assert.Equal(100d, observer.OffsetStart);

        observer.Link(trail.Animate(new() { ["X"] = 100, Autoplay = false }));

        Assert.Same(trail, observer.Target);
        Assert.Equal(Lead + TargetSize, observer.Offset);
        Assert.Equal(200d, observer.OffsetStart);
    }

    [AvaloniaFact]
    public void MeasuringHoldsTheLinkedAnimationAtItsStartWithoutCallbacksAndRestoresItsTime()
    {
        var (_, _, target) = Show();
        var updates = 0;
        var animation = target.Animate(new()
        {
            ["Y"] = TweenValue.FromTo(0, 100),
            Duration = 1000,
            Ease = Eases.None,
            Autoplay = false,
            OnUpdate = _ => updates++,
        });
        var observer = Observe(new ScrollObserverParams { Target = target }).Link(animation);
        animation.Seek(500);
        Assert.Equal(50d, PrestoAvalonia.Get(target, "Y"));
        var before = updates;

        observer.Refresh();

        Assert.Equal(100d, observer.OffsetStart);
        Assert.Equal(500d, animation.CurrentTime);
        Assert.Equal(50d, PrestoAvalonia.Get(target, "Y"));
        Assert.Equal(before, updates);
    }

    [AvaloniaFact]
    public void ObserversAreEvaluatedInReverseOrderWhileScrollingBackward()
    {
        var (_, scroller, target) = Show();
        var log = new List<string>();
        Observe(new ScrollObserverParams { Target = target, Id = "first", OnEnter = self => log.Add(self.Id) });
        Observe(new ScrollObserverParams { Target = target, Id = "second", OnEnter = self => log.Add(self.Id) });

        ScrollTo(scroller, 250);
        Assert.Equal(["first", "second"], log);

        ScrollTo(scroller, 450);
        ScrollTo(scroller, 430);
        ScrollTo(scroller, 250);

        Assert.Equal(["first", "second", "second", "first"], log);
    }

    [AvaloniaFact]
    public void LandingExactlyOnAThresholdBeforeEverEnteringRunsTheEnterCallbacksOnceWithoutBeingInView()
    {
        var (_, scroller, target) = Show();
        var log = new List<string>();
        var observer = Observe(new ScrollObserverParams
        {
            Target = target,
            OnEnter = _ => log.Add("enter"),
            OnEnterForward = _ => log.Add("enterForward"),
        });

        ScrollTo(scroller, 100);

        Assert.Equal(["enter", "enterForward"], log);
        Assert.False(observer.IsInView);

        ScrollTo(scroller, 150);

        Assert.Equal(["enter", "enterForward"], log);
        Assert.True(observer.IsInView);
    }

    [AvaloniaFact]
    public void AnEvaluationRunsTheEnterCallbacksThenUpdateThenTheLeaveCallbacksThenTheCompletion()
    {
        var (_, scroller, target) = Show();
        var log = new List<string>();
        Observe(new ScrollObserverParams
        {
            Target = target,
            OnEnter = _ => log.Add("enter"),
            OnEnterForward = _ => log.Add("enterForward"),
            OnUpdate = _ => log.Add("update"),
            OnLeave = _ => log.Add("leave"),
            OnLeaveForward = _ => log.Add("leaveForward"),
            OnSyncComplete = _ => log.Add("complete"),
        });

        ScrollTo(scroller, 250);
        Assert.Equal(["enter", "enterForward", "update"], log[..3]);
        log.Clear();

        ScrollTo(scroller, 450);
        Assert.Equal(["update", "leave", "leaveForward", "complete"], log);
    }

    [AvaloniaFact]
    public void ASeekingSyncSeeksTheLinkedAnimationBeforeOnUpdate()
    {
        var (_, scroller, target) = Show();
        var seen = new List<double>();
        var animation = target.Animate(new() { ["Opacity"] = TweenValue.FromTo(0, 1), Duration = 1000, Ease = Eases.None, Autoplay = false });
        Observe(new ScrollObserverParams { Target = target, Sync = true, OnUpdate = _ => seen.Add(animation.CurrentTime) }).Link(animation);

        ScrollTo(scroller, 250);

        Assert.Equal(500d, seen[0]);
    }

    [AvaloniaFact]
    public void SyncFalseNeverDrivesTheLinkedObject()
    {
        var (_, scroller, target) = Show();
        var animation = target.Animate(new() { ["X"] = 100, Duration = 1000, Autoplay = false });
        var observer = Observe(new ScrollObserverParams { Target = target, Sync = false }).Link(animation);

        Assert.False(observer.Sync);

        ScrollTo(scroller, 250);
        Frames.Advance(200, 20);
        ScrollTo(scroller, 450);

        Assert.True(animation.Paused);
        Assert.Equal(0d, animation.CurrentTime);
    }

    [AvaloniaFact]
    public void RevertLeavesTheLinkedAnimationAsItIs()
    {
        var (_, _, target) = Show();
        var animation = target.Animate(new() { ["X"] = 100, Duration = 1000, Ease = Eases.None, Autoplay = false });
        var observer = Observe(new ScrollObserverParams { Target = target }).Link(animation);
        animation.Seek(300);

        observer.Revert();

        Assert.False(animation.Canceled);
        Assert.True(animation.Paused);
        Assert.Equal(300d, animation.CurrentTime);
        Assert.Equal(30d, PrestoAvalonia.Get(target, "X"));
    }

    [AvaloniaFact]
    public void WithoutPinOrSnapTheObserverLeavesTheTargetAndTheOffsetAlone()
    {
        var (_, scroller, target) = Show();
        var margin = target.Margin;
        Observe(new ScrollObserverParams { Target = target });

        ScrollTo(scroller, 237);
        Frames.Advance(2000, 20);

        Assert.Null(target.RenderTransform);
        Assert.Equal(margin, target.Margin);
        Assert.Equal(237d, scroller.Offset.Y);
    }

    [AvaloniaFact]
    public void ASyncedObserverSeeksTheLinkedAnimationToTheScrollProgress()
    {
        var (_, scroller, target) = Show();
        var animation = target.Animate(new()
        {
            ["Opacity"] = TweenValue.FromTo(0, 1),
            Duration = 1000,
            Ease = Eases.None,
            Autoplay = false,
        });
        Observe(new ScrollObserverParams { Target = target, Sync = true }).Link(animation);

        ScrollTo(scroller, 250);

        Assert.Equal(500d, animation.CurrentTime);
        Assert.Equal(.5, target.Opacity, 3);

        ScrollTo(scroller, 400);

        Assert.Equal(1000d, animation.CurrentTime);
        Assert.Equal(1d, target.Opacity, 3);
    }

    [AvaloniaFact]
    public void RemoveValueIsIdempotentOnMissingValues()
    {
        var (_, scroller, _) = Show();
        var value = PrestoAvalonia.ScrollValue(scroller);
        Assert.True(ScrollContainer.Containers.TryGetValue(scroller, out var container));

        container!.RemoveValue(new MotionValue(Presto.Engine, [], 0));
        container.RemoveValue(value);
        container.RemoveValue(value);

        Assert.False(ScrollContainer.Containers.TryGetValue(scroller, out _));
    }

    [AvaloniaFact]
    public void MutatingScrollContainerListsDuringUpdatesDoesNotThrow()
    {
        var (window, scroller, target) = Show();
        var cue1 = new Border();
        var cue2 = new Border();
        window.Content = null;
        window.Content = new Panel { Children = { scroller, cue1, cue2 } };
        Dispatcher.UIThread.RunJobs();

        var scope = Presto.CreateScope();
        MotionValue? v1 = null;
        scope.Add(_ => v1 = PrestoAvalonia.ScrollValue(scroller));
        var v2 = PrestoAvalonia.ScrollValue(scroller);
        v1!.Changed += _ => { };

        var p1 = target;
        var p2 = (Border)Panel(scroller).Children[2];
        Scroll.SetSpeed(p1, 0.5);
        Scroll.SetSpeed(p2, 0.5);
        Scroll.SetCueFor(cue1, scroller);
        Scroll.SetCueFor(cue2, scroller);

        // Let the engine idle so UpdateValues's first Assign wakes the frame source synchronously.
        Frames.Advance(WakeWindow * 2, 16);
        Assert.False(Presto.Engine.IsRunning);

        var valuesMutated = false;
        var parallaxUpdateMutated = false;
        var parallaxMeasureMutated = false;
        var cueMutated = false;

        var originalFrames = Presto.Engine.FrameSource;
        Presto.Engine.FrameSource = new StartCallbackFrameSource(originalFrames, () =>
        {
            if (valuesMutated)
                return;
            valuesMutated = true;
            scope.Revert();
        });

        var p1Translate = ((TransformGroup)p1.RenderTransform!).Children.OfType<TranslateTransform>().Single();
        p1Translate.PropertyChanged += (_, _) =>
        {
            if (parallaxUpdateMutated)
                return;
            parallaxUpdateMutated = true;
            Scroll.SetSpeed(p1, 1);
        };
        cue1.PropertyChanged += (_, e) =>
        {
            if (cueMutated || e.Property != Visual.OpacityProperty)
                return;
            cueMutated = true;
            Scroll.SetCueFor(cue1, null);
        };

        try
        {
            scroller.Offset = new Vector(0, 250);
            Dispatcher.UIThread.RunJobs();
        }
        finally
        {
            Presto.Engine.FrameSource = originalFrames;
        }

        Assert.True(valuesMutated);
        Assert.True(parallaxUpdateMutated);
        Assert.True(cueMutated);
        Assert.Equal(250d, v2.Value);
        Assert.Equal(1d, cue2.Opacity);

        // Viewport change triggers parallax.Measure() across _parallaxes; detaching mid-loop must not throw.
        var p3 = (Border)Panel(scroller).Children[0];
        Scroll.SetSpeed(p3, 0.5);
        var p2Translate = ((TransformGroup)p2.RenderTransform!).Children.OfType<TranslateTransform>().Single();
        p2Translate.PropertyChanged += (_, _) =>
        {
            if (parallaxMeasureMutated)
                return;
            parallaxMeasureMutated = true;
            Scroll.SetSpeed(p2, 1);
        };

        scroller.Height = 150;
        Dispatcher.UIThread.RunJobs();

        Assert.True(parallaxMeasureMutated);
        Assert.NotNull(p3.RenderTransform);
    }

    private sealed class StartCallbackFrameSource(IFrameSource inner, Action onStart) : IFrameSource
    {
        public double Now => inner.Now;

        public void Start(Action onFrame)
        {
            inner.Start(onFrame);
            onStart();
        }

        public void Stop() => inner.Stop();
    }
}
