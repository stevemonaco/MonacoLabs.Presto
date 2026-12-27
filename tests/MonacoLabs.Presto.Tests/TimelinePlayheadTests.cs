using MonacoLabs.Presto.Core;

namespace MonacoLabs.Presto.Tests;

public sealed class TimelinePlayheadTests : EngineTestBase
{
    private static Timeline PausedTimeline(double duration = 1000) =>
        Presto.CreateTimeline(new() { Autoplay = false }).Add(new TimerParams { Duration = duration }, 0);

    [Fact]
    public void ASpanWithToBelowFromPlaysTheTimerBackwards()
    {
        var timer = Presto.CreateTimer(new() { Duration = 1000 });
        var timeline = Presto.CreateTimeline(new() { Autoplay = false }).Sync(timer, 1000, 0);

        Assert.True(timer.Paused);
        Assert.Equal(1000, timeline.Duration);
        timeline.Seek(250);
        Assert.Equal(750, timer.CurrentTime);
        timeline.Seek(1000);
        Assert.Equal(0, timer.CurrentTime);
    }

    [Fact]
    public void ASpanTakesItsOwnDurationAndEase()
    {
        var timer = Presto.CreateTimer(new() { Duration = 1000 });
        var timeline = Presto.CreateTimeline(new() { Autoplay = false }).Sync(timer, 200, 600, duration: 100, ease: Eases.InQuad);

        Assert.Equal(100, timeline.Duration);
        timeline.Seek(50);
        Assert.Equal(300, timer.CurrentTime, 6);
    }

    [Fact]
    public void TwoSpansOfOneTimerHandOverAtTheLaterOnesStart()
    {
        var timer = Presto.CreateTimer(new() { Duration = 1000 });
        var timeline = Presto.CreateTimeline(new() { Autoplay = false })
            .Sync(timer, 0, 1000, 0)
            .Sync(timer, 1000, 0, 500);

        timeline.Seek(400);
        Assert.Equal(400, timer.CurrentTime);
        timeline.Seek(600);
        Assert.Equal(900, timer.CurrentTime);
        timeline.Seek(1500);
        Assert.Equal(0, timer.CurrentTime);
    }

    [Fact]
    public void TheDefaultSyncIsTheSpanFromZeroToTheDuration()
    {
        var timer = Presto.CreateTimer(new() { Duration = 800, PlaybackRate = 2 });
        var spanned = Presto.CreateTimer(new() { Duration = 800, PlaybackRate = 2 });
        var timeline = Presto.CreateTimeline(new() { Autoplay = false }).Sync(timer, 100);
        var spanTimeline = Presto.CreateTimeline(new() { Autoplay = false }).Sync(spanned, 0, 800, 100);

        Assert.Equal(900, timeline.Duration);
        Assert.Equal(spanTimeline.Duration, timeline.Duration);
        foreach (var time in new double[] { 50, 300, 700, 900 })
        {
            timeline.Seek(time);
            spanTimeline.Seek(time);
            Assert.Equal(spanned.CurrentTime, timer.CurrentTime);
        }
    }

    [Fact]
    public void TweenToPausesTheTimelineAndLandsWhereASeekToTheLabelLands()
    {
        var target = new StyleTarget();
        var reference = new StyleTarget();
        Timeline Build(StyleTarget styled, out TimelineLabel mid) => Presto.CreateTimeline()
            .Add(styled, new() { ["X"] = 100, Duration = 1000 })
            .Label("mid", out mid, 600)
            .Add(styled, new() { ["Y"] = 50, Duration = 400 }, "mid");
        var timeline = Build(target, out var mid);
        var referenceTimeline = Build(reference, out _);
        referenceTimeline.Pause();
        referenceTimeline.Seek(mid);

        var tween = timeline.TweenTo(mid);
        Assert.True(timeline.Paused);
        RunUntil(() => tween.Completed);
        Frames.Advance(100);

        Assert.True(timeline.Paused);
        Assert.Equal(600, timeline.CurrentTime);
        Assert.Equal(reference.X, target.X);
        Assert.Equal(reference.Y, target.Y);
    }

    [Fact]
    public void TweenToTakesTheDistanceAsItsDuration()
    {
        var timeline = PausedTimeline();
        timeline.Speed = 2;
        timeline.Seek(200);

        var tween = timeline.TweenTo(800);
        Assert.Equal(600, tween.Duration);
        Frames.Advance(16);
        Frames.Advance(200);
        Assert.Equal(200 + tween.CurrentTime, timeline.CurrentTime, 6);

        RunUntil(() => tween.Completed);
        Assert.Equal(800, timeline.CurrentTime);
    }

    [Fact]
    public void ALaterTweenToTakesOverFromWhereTheEarlierOneIs()
    {
        var timeline = PausedTimeline();
        timeline.TweenTo(1000);
        RunUntil(() => timeline.CurrentTime >= 400);
        var reached = timeline.CurrentTime;

        var second = timeline.TweenTo(0);
        Assert.Equal(reached, timeline.CurrentTime);
        Assert.Equal(reached, second.Duration);

        RunUntil(() => second.Completed);
        Frames.Advance(200);
        Assert.Equal(0, timeline.CurrentTime);
    }

    [Fact]
    public void TweenToFiresTheCallsItCrosses()
    {
        var calls = 0;
        var timeline = PausedTimeline().Call(_ => calls++, 500);

        var forwards = timeline.TweenTo(800);
        RunUntil(() => forwards.Completed);
        Assert.Equal(1, calls);

        var backwards = timeline.TweenTo(0);
        RunUntil(() => backwards.Completed);
        Assert.Equal(2, calls);
    }

    [Fact]
    public void TweenFromToSeeksToItsStartAtOnce()
    {
        var timeline = PausedTimeline();

        var tween = timeline.TweenFromTo(300, 700);
        Assert.Equal(300, timeline.CurrentTime);
        Assert.Equal(400, tween.Duration);

        RunUntil(() => tween.Completed);
        Assert.Equal(700, timeline.CurrentTime);
    }

    [Fact]
    public void TweenToAnUnknownLabelThrows()
    {
        var timeline = PausedTimeline();

        Assert.Throws<ArgumentException>(() => timeline.TweenTo("missing"));
        Assert.Throws<ArgumentException>(() => timeline.TweenFromTo(0, "missing"));
        Assert.Equal(0, timeline.CurrentTime);
    }

    [Fact]
    public void UnderReduceAllTweenToLandsAtOnce()
    {
        Presto.Defaults.ReduceAll = true;
        var timeline = PausedTimeline();
        timeline.Seek(600);

        var tween = timeline.TweenTo(0, 600);
        Frames.Advance(16);

        Assert.Equal(Constants.MinValue, tween.Duration);
        Assert.True(tween.Completed);
        Assert.Equal(0, timeline.CurrentTime);
    }

    private static Timeline Moving(StyleTarget target, TimelineParams? parameters = null) =>
        Presto.CreateTimeline(parameters ?? new()).Add(target, new() { ["X"] = 1000, Duration = 1000, Ease = "linear" }, 0);

    [Fact]
    public void APlayedFrameStopsExactlyOnAPausePoint()
    {
        var target = new StyleTarget();
        var reference = new StyleTarget();
        Timeline? stopped = null;
        var timeline = Moving(target).Add(target, new() { ["Y"] = 50, Duration = 100 }, 500).AddPause(500, t => stopped = t);
        var referenceTimeline = Moving(reference, new() { Autoplay = false }).Add(reference, new() { ["Y"] = 50, Duration = 100 }, 500);
        referenceTimeline.Seek(500);

        RunUntil(() => timeline.Paused);
        Frames.Advance(100);

        Assert.Same(timeline, stopped);
        Assert.Equal(500, timeline.CurrentTime);
        Assert.Equal(reference.X, target.X);
        Assert.Equal(reference.Y, target.Y);
    }

    [Fact]
    public void ResumingLeavesThePointItRestsOn()
    {
        var target = new StyleTarget();
        var stops = 0;
        var timeline = Moving(target).AddPause(500, _ => stops++);
        RunUntil(() => timeline.Paused);

        timeline.Resume();
        Frames.Advance(16);
        Assert.False(timeline.Paused);
        Assert.True(timeline.CurrentTime > 500);

        timeline.Pause().Seek(500);
        timeline.Play();
        Frames.Advance(16);
        Assert.False(timeline.Paused);

        timeline.Pause().Seek(500);
        timeline.Reverse();
        Frames.Advance(16);
        Assert.False(timeline.Paused);
        Assert.True(timeline.IterationTime < 500);
        Assert.Equal(1, stops);
    }

    [Fact]
    public void PlayingBackwardsStopsOnThePointToo()
    {
        var target = new StyleTarget();
        var reference = new StyleTarget();
        var timeline = Moving(target, new() { Autoplay = false }).AddPause(300);
        Moving(reference, new() { Autoplay = false }).Seek(300);
        timeline.Seek(900);

        timeline.Reverse();
        RunUntil(() => timeline.Paused);

        Assert.Equal(300, timeline.IterationTime);
        Assert.Equal(reference.X, target.X);
    }

    [Fact]
    public void ALoopingTimelineStopsInEveryIteration()
    {
        var target = new StyleTarget();
        var timeline = Moving(target, new() { Loop = 2, LoopDelay = 100, Alternate = true }).AddPause(300);
        var stops = new List<double>();

        for (var i = 0; i < 4 && !timeline.Completed; i++)
        {
            RunUntil(() => timeline.Paused);
            if (timeline.Completed)
                break;
            Assert.Equal(300, timeline.IterationTime);
            Assert.Equal(300, target.X);
            stops.Add(timeline.CurrentTime);
            timeline.Resume();
        }

        Assert.Equal(new double[] { 300, 1800, 2500 }, stops);
    }

    [Fact]
    public void UnderAPlaybackEaseAPointStopsWhereItsChildrenAre()
    {
        var target = new StyleTarget();
        var timeline = Moving(target, new() { PlaybackEase = Eases.InQuad }).AddPause(400);

        RunUntil(() => timeline.Paused);

        Assert.Equal(400, target.X, 6);
        Assert.Equal(Math.Sqrt(.4) * 1000, timeline.CurrentTime, tolerance: 1e-3);
    }

    [Fact]
    public void SeeksScrubsAndTweenToPassThroughPausePoints()
    {
        var stops = 0;
        var timeline = Moving(new StyleTarget(), new() { Autoplay = false }).AddPause(500, _ => stops++);

        timeline.Seek(800);
        Assert.Equal(800, timeline.CurrentTime);
        var source = Presto.CreateMotionValue();
        timeline.Scrub(source);
        source.Set(.2);
        Frames.Advance(16);
        Assert.Equal(200, timeline.CurrentTime);
        timeline.Scrub(null);
        var tween = timeline.TweenTo(900);
        RunUntil(() => tween.Completed);
        Assert.Equal(900, timeline.CurrentTime);

        var parent = Presto.CreateTimeline().Sync(timeline);
        RunUntil(() => parent.Completed);

        Assert.Equal(1000, timeline.CurrentTime);
        Assert.Equal(0, stops);
    }

    [Fact]
    public void APointPastTheEndExtendsTheTimeline()
    {
        var a = new StyleTarget();
        var b = new StyleTarget();
        var stops = 0;
        var timeline = Presto.CreateTimeline()
            .Add(a, new() { ["X"] = 100, Duration = 2000 }, 0)
            .Add(b, new() { ["X"] = 100, Duration = 500 }, 0)
            .AddPause(1500)
            .Remove(a);
        Assert.Equal(1500, timeline.IterationDuration);

        var extended = Presto.CreateTimeline().Add(b, new() { ["Y"] = 100, Duration = 500 }).AddPause(1500).AddPause(onPause: _ => stops++);
        Assert.Equal(1500, extended.Duration);
        RunUntil(() => extended.Completed);

        Assert.True(extended.Completed);
        Assert.Equal(1500, extended.CurrentTime);
        Assert.Equal(0, stops);
    }

    [Fact]
    public void StretchScalesPausePoints()
    {
        var timeline = Moving(new StyleTarget()).AddPause(400).Stretch(2000);

        RunUntil(() => timeline.Paused);

        Assert.Equal(800, timeline.CurrentTime);
    }

    [Fact]
    public void ACallbackThatMovesThePlayheadOnThePointsTickIsNotPaused()
    {
        var stops = 0;
        var restarted = false;
        Timeline timeline = null!;
        timeline = Presto.CreateTimeline(new()
        {
            OnUpdate = self =>
            {
                if (restarted || self.CurrentTime < 300)
                    return;
                restarted = true;
                self.Restart();
            },
        }).Add(new TimerParams { Duration = 1000 }, 0).AddPause(300, _ => stops++);

        RunUntil(() => restarted);
        Assert.False(timeline.Paused);
        Assert.Equal(0, stops);

        RunUntil(() => timeline.Paused);
        Assert.Equal(300, timeline.CurrentTime);
        Assert.Equal(1, stops);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnderANegativeLoopDelayAPointStopsOnlyInTheIterationsThatReachIt(bool eased)
    {
        var timeline = Moving(new StyleTarget(), new() { Loop = 2, LoopDelay = -400, PlaybackEase = eased ? (EaseValue)Eases.None : default(EaseValue?) }).AddPause(300).AddPause(800);
        var stops = new List<double>();

        while (!timeline.Completed && stops.Count < 10)
        {
            RunUntil(() => timeline.Paused);
            if (timeline.Completed)
                break;
            stops.Add(Math.Round(timeline.CurrentTime, 3));
            timeline.Resume();
        }

        Assert.Equal(new double[] { 300, 900, 1500, 2000 }, stops);
    }
}
