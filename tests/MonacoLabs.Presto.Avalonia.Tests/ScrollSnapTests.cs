using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using MonacoLabs.Presto.Events;

namespace MonacoLabs.Presto.Tests;

/// <summary>Covers <see cref="ScrollObserverParams.Snap"/>, which upstream has no counterpart of.</summary>
/// <remarks>
/// The stage is <see cref="ScrollObserverTests"/>'s: a 200 by 200 scroller holding a 100 unit target 300 units in, so the
/// default thresholds run from an offset of 100 to 400. Each snap waits 150 ms for the scroll to settle, then takes 400 ms.
/// </remarks>
public sealed class ScrollSnapTests : BridgeTestBase
{
    private const double SettleAndSnap = 600;

    private ScrollObserver Observe(ScrollObserverParams parameters)
    {
        var observer = PrestoAvalonia.OnScroll(parameters);
        Frames.Advance(16);
        return observer;
    }

    [AvaloniaFact]
    public void AnIncrementSnapEasesToTheNearestStepOnceSettledLandsExactlyAndLetsTheEngineIdle()
    {
        var (_, scroller, target, _) = ScrollStage.Show();
        Observe(new ScrollObserverParams { Target = target, Snap = .25 });

        ScrollStage.ScrollTo(scroller, 160);
        Frames.Advance(100, 16);
        Assert.Equal(160, scroller.Offset.Y);

        Frames.Advance(250, 16);
        Assert.InRange(scroller.Offset.Y, 160.5, 174.5);

        Frames.Advance(SettleAndSnap, 16);
        Assert.Equal(175, scroller.Offset.Y);

        Frames.Advance(1000, 16);
        Assert.False(Presto.Engine.IsRunning);
        Assert.Equal(175, scroller.Offset.Y);
    }

    [AvaloniaFact]
    public void ASnapTakesASpringWhichSetsItsOwnDuration()
    {
        var (_, scroller, target, _) = ScrollStage.Show();
        var spring = Springs.Gentle;
        Observe(new ScrollObserverParams { Target = target, Snap = (ScrollSnap).25 with { Ease = spring, Duration = 50 } });

        ScrollStage.ScrollTo(scroller, 160);
        Frames.Advance(350, 16);
        Assert.InRange(scroller.Offset.Y, 160.5, 174.5);

        Frames.Advance(spring.SettlingDuration, 16);
        Assert.Equal(175, scroller.Offset.Y);
    }

    [AvaloniaFact]
    public void ASnapTakesAnEaseByName()
    {
        var (_, scroller, target, _) = ScrollStage.Show();
        Observe(new ScrollObserverParams { Target = target, Snap = (ScrollSnap).25 with { Ease = "inQuad" } });

        ScrollStage.ScrollTo(scroller, 160);
        Frames.Advance(350, 16);
        Assert.InRange(scroller.Offset.Y, 160.5, 166);

        Frames.Advance(SettleAndSnap, 16);
        Assert.Equal(175, scroller.Offset.Y);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AReducedSnapJumpsToItsStepOnceSettledAndLetsTheEngineIdle(bool reduceAll)
    {
        if (reduceAll)
            Presto.Defaults.ReduceAll = true;
        else
            Presto.Defaults.ReducedMotion = true;
        var (_, scroller, target, _) = ScrollStage.Show();
        Observe(new ScrollObserverParams { Target = target, Snap = .25 });

        ScrollStage.ScrollTo(scroller, 160);
        Frames.Advance(100, 16);
        Assert.Equal(160, scroller.Offset.Y);

        Frames.Advance(100, 16);
        Assert.Equal(175, scroller.Offset.Y);

        Frames.Advance(1000, 16);
        Assert.False(Presto.Engine.IsRunning);
        Assert.Equal(175, scroller.Offset.Y);
    }

    [AvaloniaFact]
    public void TheSnapWaitsWhileAPointerIsPressedOnTheScroller()
    {
        var (window, scroller, target, _) = ScrollStage.Show();
        Observe(new ScrollObserverParams { Target = target, Snap = .25 });

        window.MouseDown(new Point(100, 100), MouseButton.Left);
        ScrollStage.ScrollTo(scroller, 130);
        Frames.Advance(SettleAndSnap, 16);
        Assert.Equal(130, scroller.Offset.Y);

        window.MouseUp(new Point(100, 100), MouseButton.Left);
        Frames.Advance(SettleAndSnap, 16);
        Assert.Equal(100, scroller.Offset.Y);
    }

    [AvaloniaFact]
    public void ScrollContainerPointerDownDoesNotStickWhenReleasedOutside()
    {
        var (window, scroller, target, _) = ScrollStage.Show();
        var observer = Observe(new ScrollObserverParams { Target = target, Snap = .25 });

        window.MouseDown(new Point(100, 100), MouseButton.Left);
        Assert.True(observer.Container!.PointerDown);
        window.MouseMove(new Point(250, 250));
        window.MouseUp(new Point(250, 250), MouseButton.Left);
        Assert.False(observer.Container.PointerDown);

        ScrollStage.ScrollTo(scroller, 130);
        Frames.Advance(SettleAndSnap, 16);
        Assert.Equal(100, scroller.Offset.Y);

        // Releasing outside while already scrolled also restarts the snap wait.
        window.MouseDown(new Point(100, 100), MouseButton.Left);
        ScrollStage.ScrollTo(scroller, 160);
        Frames.Advance(SettleAndSnap, 16);
        Assert.Equal(160, scroller.Offset.Y);

        window.MouseMove(new Point(250, 250));
        window.MouseUp(new Point(250, 250), MouseButton.Left);
        Assert.False(observer.Container.PointerDown);

        Frames.Advance(SettleAndSnap, 16);
        Assert.Equal(175, scroller.Offset.Y);
    }

    private static IHeadlessTouchPointer TouchScroll(Window window)
    {
        var finger = window.TouchBegin(new Point(100, 150));
        for (var y = 135; y >= 90; y -= 15)
        {
            // The scroll recognizer measures its velocity by the clock.
            Thread.Sleep(10);
            window.TouchMove(finger, new Point(100, y));
        }
        return finger;
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ATouchScrollThatEndsLetsTheSnapRun(bool coasts)
    {
        var (window, scroller, target, _) = ScrollStage.Show();
        var container = Observe(new ScrollObserverParams { Target = target, Snap = .25 }).Container!;
        var coasted = false;
        scroller.AddHandler(InputElement.ScrollGestureInertiaStartingEvent, (_, _) => coasted = true, handledEventsToo: true);

        var finger = TouchScroll(window);
        Assert.True(scroller.Offset.Y > 0);
        Assert.True(container.PointerDown);

        // The recognizer starts no inertia once the finger has rested for 200 ms.
        if (!coasts)
            Thread.Sleep(250);
        window.TouchEnd(finger, new Point(100, 90));
        Assert.Equal(coasts, coasted);
        Assert.False(container.PointerDown);

        ScrollStage.ScrollTo(scroller, 130);
        Frames.Advance(SettleAndSnap, 16);
        Assert.Equal(100, scroller.Offset.Y);

        // A new touch ends the coasting gesture, which would otherwise keep scrolling into later tests.
        window.TouchEnd(window.TouchBegin(new Point(100, 100)), new Point(100, 100));
    }

    [AvaloniaFact]
    public void TheSnapWaitsWhileAFingerRestsMidScroll()
    {
        var (window, scroller, target, _) = ScrollStage.Show();
        Observe(new ScrollObserverParams { Target = target, Snap = .25 });
        ScrollStage.ScrollTo(scroller, 100);

        var finger = TouchScroll(window);
        var offset = scroller.Offset.Y;
        Assert.InRange(offset, 138, 174);
        Frames.Advance(SettleAndSnap, 16);
        Assert.Equal(offset, scroller.Offset.Y);

        Thread.Sleep(250);
        window.TouchEnd(finger, new Point(100, 90));
        Frames.Advance(SettleAndSnap, 16);
        Assert.Equal(175, scroller.Offset.Y);
    }

    [AvaloniaFact]
    public void ATouchScrollOfANestedScrollerThatLeavesTheTreeEndsWithTheFinger()
    {
        var nested = new ScrollViewer { Content = new Border { Height = 500, Background = Brushes.Blue } };
        var (window, scroller, target, _) = ScrollStage.Show(target: new Border { Child = nested });
        var container = Observe(new ScrollObserverParams { Target = target, Snap = .25 }).Container!;
        ScrollStage.ScrollTo(scroller, 250);

        var finger = TouchScroll(window);
        Assert.True(nested.Offset.Y > 0);
        target.Child = null;
        Assert.True(container.PointerDown);

        Thread.Sleep(250);
        window.TouchEnd(finger, new Point(100, 90));
        Assert.False(container.PointerDown);
    }

    [AvaloniaFact]
    public void LosingTheCaptureClearsThePressedPointer()
    {
        var (window, scroller, target, _) = ScrollStage.Show();
        var container = Observe(new ScrollObserverParams { Target = target, Snap = .25 }).Container!;
        IPointer? pointer = null;
        scroller.AddHandler(InputElement.PointerPressedEvent, (_, e) => pointer = e.Pointer, handledEventsToo: true);

        window.MouseDown(new Point(100, 100), MouseButton.Left);
        ScrollStage.ScrollTo(scroller, 130);
        Frames.Advance(SettleAndSnap, 16);
        Assert.Equal(130, scroller.Offset.Y);

        pointer!.Capture(null);
        Assert.False(container.PointerDown);
        Frames.Advance(SettleAndSnap, 16);
        Assert.Equal(100, scroller.Offset.Y);
    }

    [AvaloniaFact]
    public void AFunctionSnapLandsOnWhatTheFunctionReturns()
    {
        var (_, scroller, target, _) = ScrollStage.Show();
        Observe(new ScrollObserverParams { Target = target, Snap = Utils.Snap([0, .3, 1]) });

        ScrollStage.ScrollTo(scroller, 230);
        Frames.Advance(SettleAndSnap, 16);

        Assert.Equal(190, scroller.Offset.Y);
    }

    [AvaloniaTheory]
    [InlineData(160, 190, 300)]
    [InlineData(220, 190, 300)]
    [InlineData(280, 310, 700)]
    [InlineData(350, 310, 700)]
    public void LabelSnappingLandsOnTheLinkedTimelinesLabelsFromEitherSide(double from, double offset, double time)
    {
        var (_, scroller, target, _) = ScrollStage.Show();
        var timeline = Presto.CreateTimeline(new TimelineParams { Autoplay = false })
            .Add(target, new AvaloniaAnimationParams { ["Opacity"] = 0, Duration = 1000, Ease = Eases.None })
            .Label("first", 300)
            .Label("second", 700);
        Observe(new ScrollObserverParams { Target = target, Sync = true, Snap = ScrollSnap.Labels }).Link(timeline);

        ScrollStage.ScrollTo(scroller, from);
        Frames.Advance(SettleAndSnap, 16);

        Assert.Equal(offset, scroller.Offset.Y);
        Assert.Equal(time, timeline.CurrentTime, 6);
    }

    [AvaloniaFact]
    public void AUserScrollMidSnapStopsItAndANewSnapStartsFromThereOnceSettled()
    {
        var (_, scroller, target, _) = ScrollStage.Show();
        Observe(new ScrollObserverParams { Target = target, Snap = .25 });
        ScrollStage.ScrollTo(scroller, 130);
        Frames.Advance(350, 16);
        Assert.InRange(scroller.Offset.Y, 100.5, 129.5);

        ScrollStage.ScrollTo(scroller, 240);
        Frames.Advance(100, 16);
        Assert.Equal(240, scroller.Offset.Y);

        Frames.Advance(SettleAndSnap, 16);
        Assert.Equal(250, scroller.Offset.Y);
    }

    [AvaloniaTheory]
    [InlineData(50)]
    [InlineData(450)]
    public void NothingSnapsOutsideTheThresholds(double offset)
    {
        var (_, scroller, target, _) = ScrollStage.Show();
        Observe(new ScrollObserverParams { Target = target, Snap = .25 });

        ScrollStage.ScrollTo(scroller, offset);
        Frames.Advance(SettleAndSnap, 16);

        Assert.Equal(offset, scroller.Offset.Y);
    }

    [AvaloniaFact]
    public void RevertMidSnapStopsIt()
    {
        var (_, scroller, target, _) = ScrollStage.Show();
        var observer = Observe(new ScrollObserverParams { Target = target, Snap = .25 });
        ScrollStage.ScrollTo(scroller, 130);
        Frames.Advance(350, 16);

        observer.Revert();
        var offset = scroller.Offset.Y;
        Frames.Advance(SettleAndSnap, 16);

        Assert.Equal(offset, scroller.Offset.Y);
        Assert.NotEqual(100, offset);
    }

    [AvaloniaFact]
    public void DetachingTheTargetMidSnapStopsIt()
    {
        var stage = ScrollStage.Show();
        var observer = Observe(new ScrollObserverParams { Target = stage.Target, Snap = .25 });
        ScrollStage.ScrollTo(stage.Scroller, 130);
        Frames.Advance(350, 16);

        stage.Panel.Children.Remove(stage.Target);
        Dispatcher.UIThread.RunJobs();
        var offset = stage.Scroller.Offset.Y;
        Frames.Advance(SettleAndSnap, 16);

        Assert.Equal(offset, stage.Scroller.Offset.Y);
        Assert.NotEqual(100, offset);
        Assert.False(ScrollWriter.Of(stage.Scroller).Owns(observer, false));
    }
}
