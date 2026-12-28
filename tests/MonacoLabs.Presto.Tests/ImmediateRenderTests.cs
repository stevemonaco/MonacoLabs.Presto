using MonacoLabs.Presto.Core;

namespace MonacoLabs.Presto.Tests;

public sealed class ImmediateRenderTests : EngineTestBase
{
    private const double Untouched = 7;

    private sealed class Recorder
    {
        private double _x = Untouched;
        private double _y = Untouched;

        public int Writes { get; private set; }
        public double X { get => _x; set { _x = value; Writes++; } }
        public double Y { get => _y; set { _y = value; Writes++; } }
    }

    private static AnimationParams Fade(double delay = 100, double duration = 100) => new()
    {
        ["X"] = TweenValue.FromTo(100, 0),
        Duration = duration,
        Delay = delay,
        Ease = "linear",
        ImmediateRender = false,
    };

    [Fact]
    public void ADelayedFromLeavesTheTargetAloneUntilItsDelayEndsAndThenRendersAsUsual()
    {
        var deferred = new Recorder();
        var immediate = new Recorder();
        Presto.Animate(deferred, Fade());
        Presto.Animate(immediate, Fade() with { ImmediateRender = null });
        Assert.Equal(100, immediate.X);

        Frames.Advance(50);
        Assert.Equal(0, deferred.Writes);

        for (var i = 0; i < 10; i++)
        {
            Frames.Advance(16);
            if (deferred.Writes > 0)
                Assert.Equal(immediate.X, deferred.X);
        }
        Assert.Equal(0, deferred.X);
        Assert.True(deferred.Writes > 1);
    }

    [Fact]
    public void WithoutADelayTheFirstWriteIsTheFirstFrame()
    {
        var target = new Recorder();
        Presto.Animate(target, Fade(delay: 0));
        Assert.Equal(0, target.Writes);

        Frames.Advance(16);
        Assert.Equal(1, target.Writes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResetAndRestartHoldTheTargetThroughTheDelayAgain(bool afterTheFirstWrite)
    {
        var target = new Recorder();
        var animation = Presto.Animate(target, Fade());
        Frames.Advance(afterTheFirstWrite ? 150 : 50);
        Assert.Equal(afterTheFirstWrite, target.Writes > 0);
        target.X = Untouched;
        var writes = target.Writes;

        animation.Reset();
        Assert.Equal(-100, animation.CurrentTime);
        animation.Restart();
        Frames.Advance(50);
        Assert.Equal(writes, target.Writes);

        Frames.Advance(80);
        Assert.NotEqual(Untouched, target.X);
    }

    [Fact]
    public void RestartingACompletedAnimationHoldsTheTargetThroughTheDelayAgain()
    {
        var target = new Recorder();
        var animation = Presto.Animate(target, Fade());
        RunUntil(() => animation.Canceled);
        target.X = Untouched;

        animation.Restart();
        Frames.Advance(50);
        Assert.Equal(Untouched, target.X);

        RunUntil(() => animation.Completed);
        Assert.Equal(0, target.X);
    }

    [Fact]
    public void RevivingACanceledAnimationHoldsTheTargetThroughTheDelayAgain()
    {
        var target = new Recorder();
        var animation = Presto.Animate(target, Fade());
        Frames.Advance(150);
        animation.Cancel();
        target.X = Untouched;

        animation.Canceled = false;
        Frames.Advance(50);
        Assert.Equal(Untouched, target.X);

        Frames.Advance(80);
        Assert.NotEqual(Untouched, target.X);
    }

    [Fact]
    public void ASeekBeforeTheStartWritesOnlyOnceTheTweenHasRendered()
    {
        var target = new Recorder();
        var animation = Presto.Animate(target, Fade() with { Autoplay = false });
        animation.Seek(-50);
        Assert.Equal(0, target.Writes);

        animation.Seek(50);
        Assert.Equal(50, target.X);
        animation.Seek(-50);
        Assert.Equal(100, target.X);
    }

    [Fact]
    public void AnInternalSeekDoesNotCountAsAWrite()
    {
        var target = new Recorder();
        var animation = Presto.Animate(target, Fade() with { Autoplay = false });

        animation.SeekTime(50, internalRender: true);
        animation.Seek(-50);

        Assert.Equal(0, target.Writes);
    }

    [Fact]
    public void ATimeJumpInsideTheDelayWritesNothingAndOnePastItLandsOnTheEnd()
    {
        var target = new Recorder();
        Presto.Animate(target, Fade(delay: 1000));

        Frames.Advance(500);
        Assert.Equal(0, target.Writes);
        Frames.Advance(1000);
        Assert.Equal(0, target.X);
    }

    [Fact]
    public void EachTweenWaitsForItsOwnStart()
    {
        var targets = new[] { new Recorder(), new Recorder(), new Recorder() };
        Presto.Animate(targets, Fade() with { Delay = Presto.Stagger(100) });
        var byFunction = new[] { new Recorder(), new Recorder() };
        Presto.Animate(byFunction, Fade() with { Delay = (FunctionValue)((_, i, _) => i * 300) });
        var byProperty = new Recorder();
        Presto.Animate(byProperty, new() { ["X"] = 0, ["Y"] = new TweenParams { From = 100, To = 0, Delay = 300 }, Duration = 100, ImmediateRender = false });

        Frames.Advance(50);
        Assert.NotEqual(Untouched, targets[0].X);
        Assert.Equal(0, targets[1].Writes);
        // More than the 200 ms tick threshold, so every tween is forced.
        Frames.Advance(210);
        Assert.NotEqual(Untouched, targets[2].X);
        Assert.Equal(0, byFunction[1].Writes);
        Assert.Equal(0, byProperty.X);
        Assert.Equal(Untouched, byProperty.Y);
        Frames.Advance(200);
        Assert.Equal(0, byFunction[1].X);
        Assert.Equal(0, byProperty.Y);
    }

    [Fact]
    public void KeyframesWaitForTheFirstOneAndThenRunAsUsual()
    {
        var deferred = new Recorder();
        var immediate = new Recorder();
        AnimationParams parameters = new()
        {
            ["X"] = new TweenParams[] { new() { From = 100, To = 50, Duration = 100 }, new() { From = 20, To = 0, Duration = 100, Delay = 50 } },
            Delay = 100, Ease = "linear", Autoplay = false,
        };
        var animation = Presto.Animate(deferred, parameters with { ImmediateRender = false });
        var usual = Presto.Animate(immediate, parameters);

        animation.Seek(-10);
        Assert.Equal(0, deferred.Writes);
        foreach (var time in new double[] { 0, 60, 120, 149, 160, 250, 130, 40, -20, 250, -100 })
        {
            animation.Seek(time);
            usual.Seek(time);
            Assert.Equal(immediate.X, deferred.X);
        }
    }

    [Fact]
    public void AReversedAnimationStartsFromItsLastTween()
    {
        var target = new Recorder();
        var animation = Presto.Animate(target, new()
        {
            ["X"] = TweenValue.FromTo(100, 0),
            ["Y"] = new TweenParams { From = 100, To = 0, Delay = 200 },
            Duration = 100, Ease = "linear", Reversed = true, Autoplay = false, ImmediateRender = false,
        });
        Assert.Equal(0, target.Writes);

        animation.Seek(50);
        Assert.Equal(Untouched, target.X);
        Assert.Equal(50, target.Y);
        animation.Seek(250);
        Assert.Equal(50, target.X);
    }

    [Fact]
    public void RevertRestoresAReversedPropertyOfWhichOnlyTheLastKeyframeRendered()
    {
        var target = new Recorder();
        var animation = Presto.Animate(target, new() { ["X"] = new double[] { 100, 50, 0 }.Select(v => (TweenValue)v).ToArray(), Duration = 200, Reversed = true, Autoplay = false, ImmediateRender = false });
        animation.Seek(20);
        Assert.NotEqual(Untouched, target.X);

        animation.Revert();

        Assert.Equal(Untouched, target.X);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoopsWriteTheirStartValuesAfterTheFirstIteration(bool alternate)
    {
        var deferred = new Recorder();
        var immediate = new Recorder();
        var parameters = Fade() with { Loop = 2, LoopDelay = 50, Alternate = alternate, Autoplay = false };
        var animation = Presto.Animate(deferred, parameters);
        var usual = Presto.Animate(immediate, parameters with { ImmediateRender = true });

        animation.Seek(-1);
        Assert.Equal(0, deferred.Writes);
        for (var time = 0d; time <= 400; time += 10)
        {
            animation.Seek(time);
            usual.Seek(time);
            Assert.Equal(immediate.X, deferred.X);
        }
    }

    [Fact]
    public void ASeekIntoALaterIterationReachesEveryTween()
    {
        var target = new Recorder();
        var animation = Presto.Animate(target, new()
        {
            ["X"] = TweenValue.FromTo(100, 0),
            ["Y"] = new TweenParams { From = 100, To = 0, Delay = 200 },
            Duration = 100, Ease = "linear", Loop = 1, Autoplay = false, ImmediateRender = false,
        });

        animation.Seek(350);

        Assert.Equal(50, target.X);
        Assert.Equal(100, target.Y);
    }

    [Fact]
    public void ThePlaybackEaseDecidesWhenATweenIsReached()
    {
        var target = new Recorder();
        var animation = Presto.Animate(target, new()
        {
            ["X"] = TweenValue.FromTo(100, 0),
            ["Y"] = new TweenParams { From = 100, To = 0, Delay = 100 },
            Duration = 100, Autoplay = false, ImmediateRender = false, PlaybackEase = (EaseValue)(Ease)(t => t * t),
        });

        animation.Seek(120);
        Assert.Equal(Untouched, target.Y);
        animation.Seek(160);
        Assert.NotEqual(Untouched, target.Y);
    }

    [Fact]
    public void WithAutoplayFalseCreationNeitherWritesNorInvokesOnRender()
    {
        var target = new Recorder();
        var renders = 0;
        var animation = Presto.Animate(target, Fade(delay: 0) with { Autoplay = false, OnRender = _ => renders++ });
        Assert.Equal(0, target.Writes);
        Assert.Equal(0, renders);

        animation.Seek(0);
        Assert.Equal(100, target.X);
    }

    [Fact]
    public void SettersLandWhenTheirDelayEndsAndAtOnceWithoutOne()
    {
        var delayed = new Recorder();
        var instant = new Recorder();
        Presto.Animate(instant, Fade(delay: 0, duration: 0));
        Presto.Animate(delayed, Fade(duration: 0));
        Assert.Equal(0, instant.X);

        Frames.Advance(50);
        Assert.Equal(0, delayed.Writes);
        Frames.Advance(60);
        Assert.Equal(0, delayed.X);
    }

    [Fact]
    public void PrestoSetWritesAtOnceWhateverImmediateRenderSays()
    {
        var target = new Recorder();
        Presto.Set(target, new() { ["X"] = 5, Delay = 100, Autoplay = false, ImmediateRender = false });
        var expected = target.X;
        var usual = new Recorder();
        Presto.Set(usual, new() { ["X"] = 5, Delay = 100, Autoplay = false });

        Assert.Equal(usual.X, expected);
        Presto.Defaults.ImmediateRender = false;
        Presto.Set(target, new() { ["X"] = 9 });
        Assert.Equal(9, target.X);
    }

    [Fact]
    public void ATimelineWritesAtInitResetAndRestartRatherThanWhenAChildIsAdded()
    {
        var target = new Recorder();
        var timeline = Presto.CreateTimeline(new() { Autoplay = false }).Add(target, Fade() with { ImmediateRender = null }, 200);
        Assert.Equal(0, target.Writes);

        timeline.Init();
        Assert.Equal(100, target.X);
        foreach (var rewind in new Action[] { () => timeline.Reset(), () => timeline.Restart() })
        {
            target.X = Untouched;
            rewind();
            Assert.Equal(100, target.X);
        }
    }

    [Fact]
    public void ATimelinesRewindsSkipOnlyTheChildrenThatAreNotImmediate()
    {
        var deferred = new Recorder();
        var immediate = new Recorder();
        var timeline = Presto.CreateTimeline(new() { Autoplay = false })
            .Add(deferred, Fade(delay: 0), 0)
            .Add(immediate, Fade(delay: 0) with { ImmediateRender = null }, 100)
            .Init();
        Assert.Equal(0, deferred.Writes);
        Assert.Equal(100, immediate.X);

        timeline.Reset();
        Assert.Equal(0, deferred.Writes);
        timeline.Seek(50);
        Assert.Equal(50, deferred.X);
        deferred.X = Untouched;
        timeline.Restart();
        Assert.Equal(Untouched, deferred.X);
        Frames.Advance(16);
        Assert.NotEqual(Untouched, deferred.X);
    }

    [Fact]
    public void AThrottledChildIsNotWrittenByARewindEither()
    {
        var target = new Recorder();
        var timeline = Presto.CreateTimeline(new() { Autoplay = false }).Add(target, Fade(delay: 0) with { FrameRate = 10 }, 0).Init();
        Frames.Advance(500);

        timeline.Reset();

        Assert.Equal(0, target.Writes);
    }

    private static AnimationParams Shown(double delay = 0) => Fade(delay) with { ImmediateRender = null };

    [Fact]
    public void AnAutoplayingTimelineDrawsEveryChildsStartBeforeItsFirstFrame()
    {
        var first = new Recorder();
        var later = new Recorder();
        Presto.CreateTimeline().Add(first, Shown(), 0).Add(later, Shown(), 500);
        Assert.Equal(0, later.Writes);

        Frames.Advance(16);

        Assert.Equal(100, later.X);
        Assert.InRange(first.X, 1, 99);
    }

    [Fact]
    public void TheFirstSeekOfAFreshTimelineDrawsEveryChildsStartFirst()
    {
        var first = new Recorder();
        var later = new Recorder();
        var timeline = Presto.CreateTimeline(new() { Autoplay = false }).Add(first, Shown(), 0).Add(later, Shown(delay: 100), 300);

        timeline.Seek(50);

        Assert.Equal(50, first.X);
        Assert.Equal(100, later.X);
        Assert.Equal(50, timeline.CurrentTime);
    }

    [Fact]
    public void AChildAddedAfterThePlayheadMovedWaitsForIt()
    {
        var first = new Recorder();
        var later = new Recorder();
        var timeline = Presto.CreateTimeline().Add(first, Shown(), 0);
        Frames.Advance(16);

        timeline.Add(later, Shown(), 300);
        Frames.Advance(16);
        Assert.Equal(0, later.Writes);

        RunUntil(() => later.Writes > 0);
        Assert.True(timeline.CurrentTime >= 300);
    }

    [Fact]
    public void AChildThatIsNotImmediateIsLeftOutOfTheStartPass()
    {
        var deferred = new Recorder();
        var immediate = new Recorder();
        var timeline = Presto.CreateTimeline(new() { Autoplay = false }).Add(deferred, Fade(delay: 0), 300).Add(immediate, Shown(), 300);

        timeline.Seek(50);

        Assert.Equal(0, deferred.Writes);
        Assert.Equal(100, immediate.X);
    }

    [Fact]
    public void TheStartPassFiresNothingAndACallStillFiresOnce()
    {
        var target = new Recorder();
        var calls = 0;
        var completions = 0;
        var timeline = Presto.CreateTimeline(new() { Autoplay = false, OnComplete = _ => completions++ })
            .Add(target, Shown() with { OnBegin = _ => completions++, OnComplete = _ => completions++ }, 300)
            .Call(_ => calls++, 200);

        timeline.Seek(50);
        Assert.Equal(0, calls);
        Assert.Equal(0, completions);
        Assert.False(timeline.Completed);

        timeline.Seek(250);
        Assert.Equal(1, calls);
        Assert.Equal(0, completions);
    }

    [Fact]
    public void TheStartPassSeeksATimerMovedBeforeItWasSyncedWithItsCallbacks()
    {
        var calls = 0;
        var synced = Presto.CreateTimeline(new() { Autoplay = false }).Add(new TimerParams { Duration = 100 }, 0).Call(_ => calls++, 30);
        synced.Seek(60);
        var timeline = Presto.CreateTimeline(new() { Autoplay = false }).Sync(synced, 100);
        calls = 0;

        timeline.Seek(50);

        Assert.Equal(0, synced.CurrentTime);
        Assert.Equal(1, calls);
    }

    [Fact]
    public void TheStartPassLeavesAnOutsideAnimationAloneUntilItsTakeover()
    {
        var target = new Recorder();
        var outside = Presto.Animate(target, new() { ["X"] = TweenValue.FromTo(0, 50), ["Y"] = 1, Duration = 1000, Ease = "linear" });
        Frames.Advance(16);

        var timeline = Presto.CreateTimeline().Add(target, Shown(), 200);
        Frames.Advance(16);
        Assert.False(outside.Canceled);
        Assert.Equal(outside.CurrentTime / 20, target.X, 6);

        RunUntil(() => timeline.CurrentTime >= 250);
        Assert.Equal(300 - timeline.CurrentTime, target.X, 3);
    }

    [Fact]
    public void TimelineChildrenWaitForTheirPositionAndDelay()
    {
        var target = new Recorder();
        var other = new Recorder();
        var timeline = Presto.CreateTimeline(new() { Autoplay = false, ImmediateRender = false })
            .Add(other, Fade(delay: 0, duration: 300), 0)
            .Label("flash", 100)
            .Add(target, Fade(delay: 50), "flash")
            .Init();

        timeline.Seek(140);
        Assert.Equal(0, target.Writes);
        timeline.Seek(200);
        Assert.Equal(50, target.X);
        timeline.Seek(20);
        Assert.Equal(100, target.X);
    }

    [Fact]
    public void SetChildrenWriteWhenThePlayheadReachesThem()
    {
        var target = new Recorder();
        var timeline = Presto.CreateTimeline(new() { Autoplay = false, ImmediateRender = false })
            .Set(target, new() { ["X"] = 1 }, 0)
            .Set(target, new() { ["Y"] = 2 }, 100)
            .Init();
        Assert.Equal(0, target.Writes);

        timeline.Seek(0);
        Assert.Equal(1, target.X);
        timeline.Seek(99);
        Assert.Equal(Untouched, target.Y);
        timeline.Seek(100);
        Assert.Equal(2, target.Y);
    }

    [Fact]
    public void ASyncedTimerIsNotDrivenBeforeItsPosition()
    {
        var target = new Recorder();
        var synced = Presto.Animate(target, Fade(delay: 0) with { Autoplay = false });
        synced.Seek(60);
        var timeline = Presto.CreateTimeline(new() { Autoplay = false, ImmediateRender = false }).Sync(synced, 100).Init();

        timeline.Seek(50);
        Assert.Equal(60, synced.CurrentTime);
        timeline.Seek(130);
        Assert.Equal(30, synced.CurrentTime);
        Assert.Equal(70, target.X);
    }

    [Fact]
    public void ALoopingTimelineWritesStartValuesFromItsSecondIteration()
    {
        var target = new Recorder();
        var timeline = Presto.CreateTimeline(new() { Autoplay = false, ImmediateRender = false, Loop = 1 }).Add(target, Fade(), 0).Init();

        timeline.Seek(50);
        Assert.Equal(0, target.Writes);
        timeline.Seek(150);
        timeline.Seek(250);
        Assert.Equal(100, target.X);
    }

    [Fact]
    public void AReversedTimelineReachesItsLastChildFirst()
    {
        var first = new Recorder();
        var last = new Recorder();
        var timeline = Presto.CreateTimeline(new() { Autoplay = false, ImmediateRender = false, Reversed = true })
            .Add(first, Fade(delay: 0), 0)
            .Add(last, Fade(delay: 0), 200)
            .Init();
        Assert.Equal(0, first.Writes + last.Writes);

        timeline.Seek(50);
        Assert.Equal(50, last.X);
        timeline.Seek(20);
        Assert.Equal(0, first.Writes);
        timeline.Seek(250);
        Assert.Equal(50, first.X);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(2, false)]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(2, true)]
    public void ReversingMidwayStartsNothingThePlayheadHasNotReached(int loop, bool inATimeline)
    {
        var first = new Recorder();
        var second = new Recorder();
        Timer timer = inATimeline
            ? Presto.CreateTimeline(new() { Autoplay = false, Loop = loop }).Add(first, Fade(delay: 0), 0).Add(second, Fade(delay: 0), 200)
            : Presto.Animate(new[] { first, second }, Fade() with { Delay = Presto.Stagger(200), Autoplay = false, Loop = loop });
        timer.Seek(80);

        timer.Reverse();
        Frames.Advance(28);
        Assert.Equal(60, first.X, 6);
        Assert.Equal(0, second.Writes);

        first.X = Untouched;
        timer.Reset();
        Assert.Equal(Untouched, first.X);
        Assert.Equal(0, second.Writes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RevertLeavesAPropertyThatWasNeverWrittenAlone(bool inATimeline)
    {
        var target = new Recorder();
        Timer timer = inATimeline
            ? Presto.CreateTimeline(new() { Autoplay = false }).Add(target, Fade(delay: 0), 0).Init()
            : Presto.Animate(target, Fade(delay: 0) with { Autoplay = false });
        target.X = 42;
        var writes = target.Writes;

        timer.Revert();

        Assert.Equal(42, target.X);
        Assert.Equal(writes, target.Writes);
    }

    [Fact]
    public void RevertRestoresOnlyThePropertiesThatWereWritten()
    {
        var target = new Recorder();
        var animation = Presto.Animate(target, new()
        {
            ["X"] = TweenValue.FromTo(100, 0),
            ["Y"] = new TweenParams { From = 100, To = 0, Delay = 200 },
            Duration = 100, Autoplay = false, ImmediateRender = false,
        });
        animation.Seek(50);
        target.Y = 42;

        animation.Revert();

        Assert.Equal(Untouched, target.X);
        Assert.Equal(42, target.Y);
    }

    [Fact]
    public void RevertInTheDelayAfterARestartRestoresTheOriginal()
    {
        var target = new Recorder();
        var animation = Presto.Animate(target, Fade());
        Frames.Advance(150);
        animation.Restart();

        animation.Revert();

        Assert.Equal(Untouched, target.X);
    }

    [Fact]
    public void AScopeRestoresTheOriginalAWaitingAnimationInheritedFromAPrunedOne()
    {
        var target = new Recorder();
        var scope = new Scope();
        scope.Add(_ =>
        {
            var written = Presto.Animate(target, Fade(delay: 0));
            written.Seek(50);
            written.Cancel();
            Presto.Animate(target, Fade(delay: 1000));
            for (var i = 0; i < 40; i++)
                Presto.CreateTimer(new() { Duration = 1, Autoplay = false });
        });

        scope.Revert();

        Assert.Equal(Untouched, target.X);
    }

    [Fact]
    public void AScopeLeavesAPropertyAloneThatNoAnimationWrote()
    {
        var target = new Recorder();
        var scope = new Scope();
        scope.Execute(_ =>
        {
            for (var i = 0; i < 70; i++)
                Presto.Animate(target, Fade(delay: 1000)).Cancel();
        });
        target.X = 42;

        scope.Revert();

        Assert.Equal(42, target.X);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAdditiveTweenWritesNothingUntilItStarts(bool inATimeline)
    {
        var target = new Recorder();
        var parameters = Fade() with { Composition = Composition.Additive };
        if (inATimeline)
            Presto.CreateTimeline().Add(target, parameters, 0);
        else
            Presto.Animate(target, parameters);

        Frames.Advance(50);
        Assert.Equal(0, target.Writes);
        Frames.Advance(100);
        Assert.InRange(target.X, 1, 99);
    }

    [Fact]
    public void AWaitingAdditiveTweenLeavesTheOneBeforeItRunning()
    {
        var target = new Recorder();
        Presto.Animate(target, new() { ["X"] = TweenValue.FromTo(0, 100), Duration = 400, Ease = "linear", Composition = Composition.Additive });
        Presto.Animate(target, new() { ["X"] = 200, Duration = 100, Delay = 200, Ease = "linear", Composition = Composition.Additive, ImmediateRender = false });

        Frames.Advance(88);
        Assert.Equal(25, target.X, 6);
        RunUntil(() => Presto.Engine._head == null);
        Assert.Equal(200, target.X);
    }

    [Fact]
    public void AnEarlierAnimationKeepsPlayingUntilTheTweenStartsAndIsThenCanceled()
    {
        var target = new Recorder();
        var earlier = Presto.Animate(target, new() { ["X"] = TweenValue.FromTo(0, 100), Duration = 400, Ease = "linear" });
        Frames.Advance(28);
        Presto.Animate(target, Fade(delay: 200));

        Frames.Advance(60);
        Assert.Equal(25, target.X, 6);
        Assert.False(earlier.Canceled);

        Frames.Advance(130);
        Assert.True(earlier.Canceled);
        Assert.InRange(target.X, 90, 100);
    }

    [Fact]
    public void ByDefaultAnEarlierAnimationIsCanceledWhenTheDelayedOneIsCreated()
    {
        var target = new Recorder();
        var earlier = Presto.Animate(target, new() { ["X"] = 100, Duration = 400 });
        Frames.Advance(28);

        Presto.Animate(target, new() { ["X"] = 0, Delay = 200 });

        Assert.True(earlier.Canceled);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEarlierAnimationWithAnotherPropertyGivesUpOnlyTheSharedOneAndByDefaultAtCreation(bool deferred)
    {
        var target = new Recorder();
        var earlier = Presto.Animate(target, new() { ["X"] = TweenValue.FromTo(0, 100), ["Y"] = TweenValue.FromTo(0, 100), Duration = 400, Ease = "linear" });
        Frames.Advance(28);
        Presto.Animate(target, Fade(delay: 200) with { ImmediateRender = !deferred });
        Frames.Advance(60);

        Assert.Equal(25, target.Y, 6);
        Assert.Equal(deferred ? 25 : 10, target.X, 6);

        RunUntil(() => earlier.Completed);
        Assert.Equal(100, target.Y);
        Assert.Equal(0, target.X);
    }

    [Fact]
    public void ALoopingAnimationKeepsLoopingUntilTheTweenStarts()
    {
        var target = new Recorder();
        var looping = Presto.Animate(target, new() { ["X"] = TweenValue.FromTo(0, 100), Duration = 100, Ease = "linear", Loop = true });
        Presto.Animate(target, Fade(delay: 200));

        Frames.Advance(138);
        Assert.Equal(50, target.X, 6);
        Frames.Advance(100);
        Assert.True(looping.Canceled);
        RunUntil(() => Presto.Engine._head == null);
        Assert.Equal(0, target.X);
    }

    [Fact]
    public void ANewerAnimationDoesNotOverrideAWaitingOne()
    {
        var target = new Recorder();
        Presto.Animate(target, new() { ["X"] = 50, Duration = 1000 });
        Presto.Animate(target, Fade(delay: 200));
        Frames.Advance(50);
        var newer = Presto.Animate(target, new() { ["X"] = 80, Duration = 1000 });

        RunUntil(() => newer.Canceled, max: 300);

        Assert.True(newer.Canceled);
        Assert.InRange(target.X, 80, 100);
    }

    [Fact]
    public void RestartingHoldsOffTheTakeoverUntilTheDelayEndsAgain()
    {
        var target = new Recorder();
        var next = Presto.Animate(target, Fade(delay: 200));
        RunUntil(() => next.Canceled);
        var earlier = Presto.Animate(target, new() { ["X"] = TweenValue.FromTo(0, 100), Duration = 1000, Ease = "linear" });

        next.Restart();
        Frames.Advance(88);
        Assert.Equal(10, target.X, 6);
        Assert.False(earlier.Canceled);

        Frames.Advance(130);
        Assert.Equal(70, target.X, 6);
    }

    [Fact]
    public void TheFirstStartOverridesALaterAnimationAndARestartDoesNot()
    {
        var target = new Recorder();
        var waiting = Presto.Animate(target, Fade(delay: 200));
        var later = Presto.Animate(target, new() { ["X"] = 80, Duration = 100, Delay = 1000 });
        Frames.Advance(100);
        Assert.False(later.Canceled);

        RunUntil(() => waiting.Completed);
        Assert.True(later.Canceled);

        var newer = Presto.Animate(target, new() { ["X"] = 80, Duration = 100, Delay = 1000 });
        waiting.Restart();
        RunUntil(() => waiting.Completed);
        Assert.False(newer.Canceled);
    }

    [Fact]
    public void ATimelineChildCancelsAFullyOverlappedAnimationWhenItIsAdded()
    {
        var target = new Recorder();
        var earlier = Presto.Animate(target, new() { ["X"] = TweenValue.FromTo(0, 100), Duration = 400, Ease = "linear" });
        Frames.Advance(28);

        Presto.CreateTimeline(new() { ImmediateRender = false }).Add(target, Fade(delay: 0), 200);

        Assert.True(earlier.Canceled);
    }

    private static AnimationParams Waiting(TweenValue x) => new() { ["X"] = x, Duration = 100, Delay = 100, Ease = "linear", Autoplay = false, ImmediateRender = false };

    [Fact]
    public void AnImplicitFromIsReadWhenThePropertyIsReached()
    {
        var target = new Recorder { X = 0 };
        var animation = Presto.Animate(target, Waiting(100));
        target.X = 60;

        animation.Seek(0);

        Assert.Equal(60, target.X);
    }

    [Fact]
    public void AQueuedMoveTakesOverFromWhereTheEarlierOneStands()
    {
        var target = new Recorder();
        var earlier = Presto.Animate(target, new() { ["X"] = TweenValue.FromTo(0, 100), Duration = 400, Ease = "linear" });
        Frames.Advance(28);
        Presto.Animate(target, new() { ["X"] = 0, Duration = 100, Delay = 200, Ease = "linear", ImmediateRender = false });

        var stood = target.X;
        while (!earlier.Canceled)
        {
            stood = target.X;
            Frames.Advance(16);
        }

        // The earlier move rendered first this frame, so it stands one frame on from the last value read.
        Assert.Equal(stood, target.X, tolerance: 5);
    }

    [Fact]
    public void ARelativeToAppliesToTheValueReadAtTheStart()
    {
        var target = new Recorder { X = 0 };
        var animation = Presto.Animate(target, Waiting("+=50"));
        target.X = 60;

        animation.Seek(100);

        Assert.Equal(110, target.X);
    }

    [Fact]
    public void AFunctionIsEvaluatedAtCreationAndTheRelativeValueItReturnsAppliesAtTheStart()
    {
        var target = new Recorder { X = 0 };
        var calls = 0;
        var animation = Presto.Animate(target, Waiting((FunctionValue)((_, _, _) => ++calls == 1 ? (TweenValue)"+=50" : 0)));
        target.X = 60;

        animation.Seek(100);

        Assert.Equal(1, calls);
        Assert.Equal(110, target.X);
    }

    [Fact]
    public void ARelativeFromAppliesToTheSiblingLiveAtTheStart()
    {
        var target = new Recorder { X = 0 };
        var animation = Presto.Animate(target, Waiting(new TweenParams { From = "+=10", To = 0 }));
        Presto.Animate(target, new() { ["X"] = 100, Duration = 50 });

        animation.Seek(0);

        Assert.Equal(110, target.X);
    }

    [Fact]
    public void LaterKeyframesChainOffTheStartValue()
    {
        var target = new Recorder { X = 0 };
        var animation = Presto.Animate(target, Waiting(new TweenParams[] { new() { To = "+=10" }, new() { To = "+=10" } }));
        target.X = 60;

        animation.Seek(50);
        Assert.Equal(70, target.X);
        animation.Seek(100);
        Assert.Equal(80, target.X);
    }

    [Fact]
    public void AUnitlessFromTakesTheUnitReadAtTheStart()
    {
        var target = new StyleTarget();
        var animation = Presto.Animate(target, new() { ["TranslateX"] = TweenValue.FromTo(0, 100), Duration = 100, Delay = 100, Ease = "linear", Autoplay = false, ImmediateRender = false });
        target.TranslateX = "5em";

        animation.Seek(50);

        Assert.Equal("50em", target.TranslateX);
    }

    [Fact]
    public void RestartReplaysTheValuesReadAtTheFirstStart()
    {
        var target = new Recorder { X = 0 };
        var animation = Presto.Animate(target, Waiting(100));
        target.X = 60;
        animation.Seek(100);
        Assert.Equal(100, target.X);

        animation.Restart();
        animation.Seek(50);

        Assert.Equal(80, target.X);
    }

    [Fact]
    public void RevertRestoresTheValueReadAtTheStart()
    {
        var target = new Recorder { X = 0 };
        var animation = Presto.Animate(target, Waiting(100));
        target.X = 60;
        animation.Seek(50);

        animation.Revert();

        Assert.Equal(60, target.X);
    }

    [Fact]
    public void AnInertiaReadsItsStartAtCreation()
    {
        var target = new Recorder { X = 0 };
        var inertia = new Inertia(2) { Max = 300 };
        var animation = Presto.Animate(target, Waiting(inertia));
        target.X = 60;

        animation.Seek(animation.Duration);

        Assert.Equal(0, animation._headTween!.GetFrom().Number);
        Assert.Equal(InertiaSolver.Resolve(0, inertia.Velocity, inertia).To, target.X, 6);
    }

    [Fact]
    public void ATimelineChildResolvesWhenItIsAdded()
    {
        var target = new Recorder { X = 0 };
        var timeline = Presto.CreateTimeline(new() { Autoplay = false, ImmediateRender = false }).Add(target, Waiting(100) with { Delay = 0 }, 100).Init();
        target.X = 60;

        timeline.Seek(150);

        Assert.Equal(50, target.X);
    }

    [Fact]
    public void RetargetingBeforeTheStartKeepsTheResolvedValues()
    {
        var animation = Presto.Animate(new Recorder { X = 0 }, Waiting(100) with { Autoplay = null });
        Frames.Advance(50);
        var target = new Recorder { X = 60 };

        animation.Retarget(target);
        animation.Seek(50);

        Assert.Equal(50, target.X);
    }

    [Fact]
    public void AnAdditiveTweenThatCreatesItsGroupAtTheStartTakesTheValueThen()
    {
        var target = new Recorder { X = 0 };
        Presto.Animate(target, Waiting(100) with { Autoplay = null, Composition = Composition.Additive });
        Frames.Advance(50);
        target.X = 60;

        Frames.Advance(60);
        Frames.Advance(16);
        Assert.InRange(target.X, 61, 80);
        RunUntil(() => Presto.Engine._head == null);
        Assert.Equal(100, target.X);
    }

    [Fact]
    public void AWaitingOffsetTakesItsBaseWhenItStarts()
    {
        var target = new Recorder { X = 0 };
        Presto.Animate(target, Waiting(10) with { Autoplay = null, Composition = Composition.Offset });
        Frames.Advance(50);
        Assert.Equal(1, target.Writes);
        target.X = 60;

        Frames.Advance(60);
        Assert.Equal(60, Composer.GetTweenSiblings(target, "X", Presto.Engine.Additive)._head!._fromNumber);
        RunUntil(() => Presto.Engine._head == null);
        Assert.Equal(70, target.X);
    }

    [Fact]
    public void GetFromReportsTheCreationValueUntilTheStart()
    {
        var target = new Recorder { X = 0 };
        var animation = Presto.Animate(target, Waiting(100));
        target.X = 60;
        var tween = animation._headTween!;
        Assert.Equal(0, tween.GetFrom().Number);

        animation.Seek(0);

        Assert.Equal(60, tween.GetFrom().Number);
    }

    [Fact]
    public void UnderReduceAllTheEndValueIsWrittenAtOnce()
    {
        Presto.Defaults.ReduceAll = true;
        var target = new Recorder();

        Presto.Animate(target, Fade());

        Assert.Equal(0, target.X);
    }

    [Fact]
    public void WhenReducedOverridesImmediateRender()
    {
        Presto.Defaults.ReducedMotion = true;
        var target = new Recorder();
        Presto.Animate(target, Fade() with { ImmediateRender = null, WhenReduced = new() { ["X"] = TweenValue.FromTo(100, 0), ImmediateRender = false } });
        Assert.Equal(0, target.Writes);

        Presto.Animate(target, Fade() with { WhenReduced = new() { ["X"] = TweenValue.FromTo(100, 0) } });
        Assert.Equal(0, target.Writes);
    }

    [Theory]
    [InlineData(true, false, false, false, true)]
    [InlineData(null, true, false, false, true)]
    [InlineData(null, null, true, false, true)]
    [InlineData(null, null, null, false, false)]
    [InlineData(false, true, true, true, false)]
    [InlineData(null, false, true, true, false)]
    [InlineData(null, null, false, true, false)]
    [InlineData(null, null, null, true, true)]
    public void TheValueComesFromTheParamsThenTheTimelineThenItsDefaultsThenTheEngines(bool? own, bool? timeline, bool? timelineDefaults, bool engine, bool immediate)
    {
        Presto.Defaults.ImmediateRender = engine;
        var target = new Recorder();

        Presto.CreateTimeline(new() { Autoplay = false, ImmediateRender = timeline, Defaults = new() { ImmediateRender = timelineDefaults } })
            .Add(target, Fade() with { ImmediateRender = own }, 0)
            .Init();

        Assert.Equal(immediate, target.Writes > 0);
    }

    [Fact]
    public void AScopesDefaultsApplyToWhatItCreates()
    {
        var inside = new Recorder();
        var outside = new Recorder();

        new Scope(new() { Defaults = defaults => defaults.ImmediateRender = false }).Execute(_ => Presto.Animate(inside, Fade() with { ImmediateRender = null }));
        Presto.Animate(outside, Fade() with { ImmediateRender = null });

        Assert.Equal(0, inside.Writes);
        Assert.Equal(100, outside.X);
    }

    [Fact]
    public void RetargetingBeforeTheStartWritesNothing()
    {
        var target = new Recorder();
        var animation = Presto.Animate(new Recorder(), Fade());
        Frames.Advance(50);

        animation.Retarget(target);
        Assert.Equal(0, target.Writes);

        Frames.Advance(100);
        Assert.NotEqual(0, target.Writes);
    }

    [Fact]
    public void WaitingAndRunningTicksDoNotAllocate()
    {
        var target = new StyleTarget();
        Presto.Animate(target, new() { ["X"] = 100, Duration = 1e6, Delay = 1e6, ImmediateRender = false });
        Assert.Equal(0, BytesPerTick());

        Presto.Animate(target, new() { ["Y"] = 100, Duration = 1e6, ImmediateRender = false });
        Assert.Equal(0, BytesPerTick());
    }
}
