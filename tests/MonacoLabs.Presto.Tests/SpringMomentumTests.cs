using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="AnimationParams.PreserveVelocity"/>: a spring that replaces a moving tween starts at the speed of the value.</summary>
public sealed class SpringMomentumTests : EngineTestBase
{
    private static readonly Spring Stiff = new(stiffness: 120, damping: 12);

    [Fact]
    public void ASpringStartsAtTheSpeedOfTheSpringItReplaces()
    {
        var target = new StyleTarget();
        var old = Presto.Animate(target, new() { ["X"] = 100, Ease = new Spring(stiffness: 120, damping: 12) });
        Frames.Advance(160, 16);
        var twin = new StyleTarget();
        var copy = Presto.Animate(twin, new() { ["X"] = 100, Ease = new Spring(stiffness: 120, damping: 12), Autoplay = false });
        var before = Speed(copy, () => twin.X, old.CurrentTime);

        var next = Throw(target, 0);

        Assert.True(before > .1, $"moving at {before} per ms before the takeover");
        Assert.Equal(before, Speed(next, () => target.X), before * .02);
    }

    [Fact]
    public void ATweenThatIsNotASpringHandsItsSpeedOver()
    {
        var target = Moving();

        var next = Throw(target, 0);

        Assert.Equal(1, Speed(next, () => target.X), .02);
        next.Seek(next.Duration);
        Assert.Equal(0, target.X);
    }

    [Fact]
    public void ATweensOwnSpringKeepsTheSpeed()
    {
        var target = Moving();

        var next = Presto.Animate(target, new() { ["X"] = new TweenParams { To = 0, Ease = Stiff }, Ease = "linear", PreserveVelocity = true });

        Assert.Equal(1, Speed(next, () => target.X), .02);
    }

    [Fact]
    public void EachChannelOfAComplexValueKeepsItsSpeed()
    {
        var target = new TestObject { MultiplePlainValues = "0 0 50 0" };
        Presto.Animate(target, new() { ["MultiplePlainValues"] = "1000 500 50 -1000", Duration = 1000, Ease = "linear" });
        Frames.Advance(160, 16);

        var next = Presto.Animate(target, new() { ["MultiplePlainValues"] = "0 700 50 -900", Ease = Stiff, PreserveVelocity = true });
        var tween = next._headTween!;
        var speeds = Speeds(next, tween, 4);

        Assert.Equal(1, speeds[0], .02);
        Assert.Equal(.5, speeds[1], .02);
        Assert.Equal(0, speeds[2]);
        Assert.Equal(-1, speeds[3], .02);
        next.Seek(next.Duration);
        Assert.Equal("0 700 50 -900", target.MultiplePlainValues);
    }

    [Theory]
    [InlineData("rgba(20,200,90,1)", "rgba(220,40,90,1)", "rgba(30,120,250,1)")]
    [InlineData("rgba(20,200,90,.2)", "rgba(220,40,120,1)", "rgba(30,120,250,.5)")]
    [InlineData("rgba(20,200,90,1)", "rgba(220,40,120,.4)", "rgba(200,60,20,1)")]
    public void EachChannelOfAColorKeepsItsSpeed(string from, string to, string then)
    {
        var target = new ColorTarget();
        var old = Presto.Animate(target, new() { ["Background"] = new TweenParams { From = from, To = to }, Duration = 1000, Ease = "linear" });
        Frames.Advance(400, 16);
        var time = old.CurrentTime;
        var twin = new ColorTarget();
        var copy = Presto.Animate(twin, new() { ["Background"] = new TweenParams { From = from, To = to }, Duration = 1000, Ease = "linear", Autoplay = false });
        var before = Speeds(copy, copy._headTween!, 4, time);

        var next = Presto.Animate(target, new() { ["Background"] = then, Ease = Stiff, PreserveVelocity = true });
        var after = Speeds(next, next._headTween!, 4);

        Assert.True(Math.Abs(before[0]) > .05, $"red moving at {before[0]} per ms before the takeover");
        for (var i = 0; i < 4; i++)
            Assert.Equal(before[i], after[i], Math.Max(1e-3, Math.Abs(before[i]) * .03));
    }

    [Fact]
    public void AColorFadingToNothingStillLandsOnItsEnd()
    {
        var target = new ColorTarget();
        Presto.Animate(target, new() { ["Background"] = new TweenParams { From = "rgba(20,200,90,1)", To = "rgba(220,40,90,1)" }, Duration = 1000, Ease = "linear" });
        Frames.Advance(160, 16);

        var next = Presto.Animate(target, new() { ["Background"] = "rgba(0,0,0,0)", Ease = Stiff, PreserveVelocity = true });
        next.Seek(next.Duration);

        Assert.Equal(new PrestoColor(0, 0, 0, 0), target.Background);
    }

    [Fact]
    public void ARetargetToTheCurrentValueStillMoves()
    {
        var target = Moving();
        var stood = target.X;

        var next = Throw(target, stood);

        Assert.Equal(stood, target.X, .2);
        Assert.Equal(1, Speed(next, () => target.X), .02);
        next.Seek(100);
        Assert.True(target.X > stood + 20, $"moved from {stood} to {target.X}");
        next.Seek(next.Duration);
        Assert.Equal(stood, target.X);
    }

    [Fact]
    public void AChannelAlreadyAtItsEndStillMoves()
    {
        var target = new TestObject { MultiplePlainValues = "0 0 0 0" };
        Presto.Animate(target, new() { ["MultiplePlainValues"] = "1000 0 0 0", Duration = 1000, Ease = "linear" });
        Frames.Advance(160, 16);
        var stood = target.MultiplePlainValues;

        var next = Presto.Animate(target, new() { ["MultiplePlainValues"] = stood, Ease = Stiff, PreserveVelocity = true });

        Assert.Equal(1, Speeds(next, next._headTween!, 4)[0], .02);
    }

    [Fact]
    public async Task TheDurationIsThatOfTheThrownSpringAndThenCompletesWithIt()
    {
        var target = Moving();
        var next = Throw(target, target.X);
        var completed = false;
        var then = next.Then(_ => completed = true);

        Assert.True(next.Duration > Stiff.SettlingDuration, $"{next.Duration} against {Stiff.SettlingDuration} from rest");
        Frames.Advance(Stiff.SettlingDuration, 16);
        Assert.False(completed);
        RunUntil(() => completed);
        Assert.Equal(next.Duration, next.CurrentTime);
        await then;
    }

    [Fact]
    public void ALaterKeyframeStartsWhereTheThrownSpringEndsAndFromRest()
    {
        var target = Moving();

        var next = Presto.Animate(target, new()
        {
            ["X"] = new TweenParams[] { new() { To = 0, Ease = Stiff }, new() { To = 500, Ease = Stiff } },
            PreserveVelocity = true,
        });
        var first = next._headTween!;
        var second = first._next!;

        Assert.Equal(1, Speed(next, () => target.X), .02);
        Assert.NotEqual(Stiff.SettlingDuration, first.Duration);
        Assert.Equal(first.Duration, second.StartTime);
        Assert.Equal(Stiff.SettlingDuration, second.Duration);
        Assert.Equal(first.Duration + second.Duration, next.Duration);
        Assert.Equal(0, Speed(next, () => target.X, second.StartTime + .1), .02);
    }

    [Fact]
    public void AKeyframesShareOfTheAnimationsSpringKeepsTheSpeed()
    {
        var target = Moving();

        var next = Presto.Animate(target, new() { ["X"] = new TweenParams[] { new() { To = 0 }, new() { To = 500 } }, Ease = Stiff, PreserveVelocity = true });

        Assert.Equal(1, Speed(next, () => target.X), .02);
        Assert.Equal(Stiff.SettlingDuration / 2, next._headTween!._next!.Duration);
    }

    [Fact]
    public void TheOriginalSpringsOnCompleteIsNotRaisedByTheCopy()
    {
        var target = Moving();
        var raised = 0;
        var spring = new Spring(stiffness: 120, damping: 12, onComplete: _ => raised++);

        var next = Presto.Animate(target, new() { ["X"] = 0, Ease = spring, PreserveVelocity = true });
        RunUntil(() => next.Completed);

        Assert.True(next.Completed);
        Assert.Equal(0, raised);
    }

    [Fact]
    public void ASpringThatIsTakenOverDoesNotRaiseItsOnCompleteWhenItsSpeedIsRead()
    {
        var target = new StyleTarget();
        var raised = 0;
        var spring = new Spring(stiffness: 120, damping: 5, onComplete: _ => raised++);
        Presto.Animate(target, new() { ["X"] = 100, Ease = spring });
        RunUntil(() => raised > 0);

        Throw(target, 0);

        Assert.Equal(1, raised);
    }

    [Theory]
    [InlineData(2, false, -2)]
    [InlineData(1, true, 1)]
    [InlineData(.5, false, -.5)]
    public void AnAnimationPlayingBackwardsHandsOverItsSpeedOnScreen(double rate, bool reversedTwice, double expected)
    {
        var target = new StyleTarget();
        var old = Presto.Animate(target, new() { ["X"] = 1000, Duration = 1000, Ease = "linear", PlaybackRate = rate });
        Frames.Advance(400, 16);
        old.Reverse();
        if (reversedTwice)
            old.Play();
        Frames.Advance(32, 16);

        var next = Throw(target, 500);

        Assert.Equal(expected, Speed(next, () => target.X), .05);
    }

    [Fact]
    public void AnOddAlternatingIterationHandsOverItsBackwardSpeed()
    {
        var target = new StyleTarget();
        Presto.Animate(target, new() { ["X"] = 1000, Duration = 1000, Ease = "linear", Loop = true, Alternate = true });
        Frames.Advance(1408, 16);

        Assert.Equal(-1, Speed(Throw(target, 500), () => target.X), .02);
    }

    [Fact]
    public void AnAnimationWithKeyframesHandsOverTheSpeedOfTheOneItPlays()
    {
        var target = new StyleTarget();
        // At twice the rate, the playhead is in the second keyframe while the absolute times are still in the first.
        Presto.Animate(target, new() { ["X"] = new[] { 0, 1000, 500 }, Duration = 2000, Ease = "linear", PlaybackRate = 2 });
        Frames.Advance(608, 16);

        Assert.Equal(-1, Speed(Throw(target, 0), () => target.X), .02);
    }

    [Fact]
    public void ThePlaybackEaseOfTheOldAnimationCounts()
    {
        var target = new StyleTarget();
        var old = Presto.Animate(target, new() { ["X"] = 1000, Duration = 1000, Ease = "linear", PlaybackEase = "inQuad" });
        Frames.Advance(500, 20);
        var expected = 2 * old.Progress;

        Assert.Equal(expected, Speed(Throw(target, 0), () => target.X), .03);
    }

    [Theory]
    [InlineData(-2, -2)]
    [InlineData(0, 0)]
    public void TheModifierOfTheOldTweenCounts(double factor, double expected)
    {
        var target = new StyleTarget();
        Presto.Animate(target, new() { ["X"] = 1000, Duration = 1000, Ease = "linear", Modifier = v => v * factor });
        Frames.Advance(160, 16);

        Assert.Equal(expected, Speed(Throw(target, 500), () => target.X), .05);
    }

    [Fact]
    public void AModifierThatRoundsHandsOverAboutTheUnroundedSpeed()
    {
        var target = new StyleTarget();
        Presto.Animate(target, new() { ["X"] = 1000, Duration = 1000, Ease = "linear", Modifier = Math.Round });
        Frames.Advance(160, 16);

        Assert.Equal(1, Speed(Throw(target, 500), () => target.X), .05);
    }

    [Theory]
    [InlineData(.5)]
    [InlineData(2)]
    public void TheNewAnimationsOwnRateDoesNotChangeTheSpeedOnScreen(double rate)
    {
        var target = Moving();

        var next = Presto.Animate(target, new() { ["X"] = 0, Ease = Stiff, PlaybackRate = rate, PreserveVelocity = true });

        Assert.Equal(1, Speed(next, () => target.X) * rate, .02);
    }

    [Fact]
    public void ANewAnimationAlmostStoppedStartsFromRestWithoutAJump()
    {
        var target = Moving();
        var stood = target.X;

        var next = Presto.Animate(target, new() { ["X"] = stood, Ease = Stiff, PlaybackRate = 0, PreserveVelocity = true });

        Assert.Equal(stood, target.X);
        Assert.Equal(Stiff.SettlingDuration, next.Duration);
    }

    [Fact]
    public void ATimelinesChildHandsOverItsSpeedAtTheRateOfTheTimeline()
    {
        var target = new StyleTarget();
        Presto.CreateTimeline(new() { PlaybackRate = 2, Loop = true })
            .Add(target, new() { ["X"] = 1000, Duration = 1000, Ease = "linear", PlaybackRate = .75 })
            .Init();
        Frames.Advance(160, 16);

        Assert.Equal(1.5, Speed(Throw(target, 0), () => target.X), .03);
    }

    [Fact]
    public void ASpeedInAnotherUnitIsConvertedAsTheValueIs()
    {
        var target = new StyleTarget();
        Presto.Animate(target, new() { ["Rotate"] = "360deg", Duration = 1000, Ease = "linear" });
        Frames.Advance(160, 16);

        var next = Presto.Animate(target, new() { ["Rotate"] = "0rad", Ease = Stiff, PreserveVelocity = true });
        var tween = next._headTween!;

        // A millisecond at a time, as unit values are rounded to four decimals.
        Assert.Equal(2 * Math.PI / 1000, Speed(next, () => tween._number, step: 1), 3e-4);
    }

    [Fact]
    public void SpeedIsKeptInSeconds()
    {
        Presto.Engine.TimeUnit = TimeUnit.Seconds;
        var target = new StyleTarget();
        Presto.Animate(target, new() { ["X"] = 1000, Duration = 1, Ease = "linear" });
        Frames.Advance(160, 16);
        var spring = new Spring(stiffness: 120, damping: 12);

        var next = Presto.Animate(target, new() { ["X"] = 0, Ease = spring, PreserveVelocity = true });
        var from = target.X;
        next.Seek(1e-4);

        Assert.Equal(1000, (target.X - from) / 1e-4, 20d);
    }

    [Fact]
    public void ADelayedSpringStartsFromRest()
    {
        var target = Moving();

        var next = Presto.Animate(target, new() { ["X"] = 0, Ease = Stiff, Delay = 100, PreserveVelocity = true });

        AssertFromRest(next);
    }

    [Theory]
    [InlineData("paused")]
    [InlineData("completed")]
    [InlineData("waiting")]
    [InlineData("holding")]
    [InlineData("looping")]
    [InlineData("pausedTimeline")]
    public void ASpringStartsFromRestWhenTheOldTweenDoesNotMove(string state)
    {
        var target = new StyleTarget();
        var move = new AnimationParams { ["X"] = 1000, Duration = 100, Ease = "linear" };
        switch (state)
        {
            case "paused":
                Presto.Animate(target, move);
                Frames.Advance(48, 16);
                Presto.Engine._head!.Pause();
                break;
            case "completed":
                Presto.Animate(target, move);
                Frames.Advance(160, 16);
                break;
            case "waiting":
                Presto.Animate(target, move with { Delay = 500 });
                Frames.Advance(48, 16);
                break;
            case "holding":
                Presto.Animate(target, new() { ["X"] = new TweenParams[] { new() { To = 1000, Duration = 50 }, new() { To = 0, Duration = 50, Delay = 500 } }, Ease = "linear" });
                Frames.Advance(160, 16);
                break;
            case "looping":
                Presto.Animate(target, move with { Loop = true, LoopDelay = 500 });
                Frames.Advance(160, 16);
                break;
            default:
                var timeline = Presto.CreateTimeline().Add(target, move).Init();
                Frames.Advance(48, 16);
                timeline.Pause();
                break;
        }

        AssertFromRest(Throw(target, 200));
    }

    [Theory]
    [InlineData(Composition.Overlap)]
    [InlineData(Composition.Additive)]
    [InlineData(Composition.Offset)]
    public void OnlyAReplaceKeepsTheSpeed(Composition composition)
    {
        var target = Moving();

        AssertFromRest(Presto.Animate(target, new() { ["X"] = 0, Ease = Stiff, Composition = composition, PreserveVelocity = true }));
    }

    [Fact]
    public void ATimelinesChildStartsFromRest()
    {
        var target = Moving();

        var timeline = Presto.CreateTimeline(new() { Defaults = new() { PreserveVelocity = true } })
            .Add(target, new() { ["X"] = 0, Ease = Stiff, PreserveVelocity = true });

        Assert.True(timeline.ChildDefaults.PreserveVelocity);
        AssertFromRest(timeline._head!);
    }

    [Fact]
    public void WithoutImmediateRenderASpringStartsFromRest()
    {
        var target = Moving();

        AssertFromRest(Presto.Animate(target, new() { ["X"] = 0, Ease = Stiff, ImmediateRender = false, PreserveVelocity = true }));
    }

    [Fact]
    public void WithAPlaybackEaseOrReversedASpringStartsFromRest()
    {
        AssertFromRest(Presto.Animate(Moving(), new() { ["X"] = 0, Ease = Stiff, PlaybackEase = "inOutQuad", PreserveVelocity = true }));
        AssertFromRest(Presto.Animate(Moving(), new() { ["X"] = 0, Ease = Stiff, Reversed = true, PreserveVelocity = true }));
    }

    [Fact]
    public void SetIsUnaffected()
    {
        var target = Moving();
        var set = Presto.Set(target, new() { ["X"] = 7, Ease = Stiff, Composition = Composition.Replace, PreserveVelocity = true });

        Assert.Equal((7, true), (target.X, set.Completed));
        Frames.Advance(200, 16);
        Assert.Equal(7, target.X);
    }

    [Fact]
    public void ReduceAllStillLandsAtOnce()
    {
        var target = Moving();
        Presto.Defaults.ReduceAll = true;
        var next = Throw(target, 7);
        Assert.Equal(7, target.X);
        Assert.True(next.Completed);
    }

    [Fact]
    public void AnEaseThatIsNotASpringIsLeftAlone()
    {
        var target = Moving();

        var next = Presto.Animate(target, new() { ["X"] = 0, Duration = 1000, Ease = "linear", PreserveVelocity = true });

        Assert.Equal(1000, next.Duration);
        Assert.True(Speed(next, () => target.X) < 0);
    }

    [Theory]
    [InlineData(null, null, false)]
    [InlineData(true, null, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    public void TheSettingComesFromTheCallThenTheDefaults(bool? byDefault, bool? own, bool keeps)
    {
        if (byDefault is { } value)
            Presto.Defaults.PreserveVelocity = value;
        var target = Moving();

        var next = Presto.Animate(target, new() { ["X"] = 0, Ease = Stiff, PreserveVelocity = own });

        Assert.Equal(keeps, next._headTween!._ease != Stiff.Ease);
    }

    [Fact]
    public void AScopesDefaultAppliesToWhatItCreates()
    {
        var (inside, outside) = (Moving(), Moving());
        Animation next = null!;

        new Scope(new() { Defaults = defaults => defaults.PreserveVelocity = true })
            .Execute(_ => next = Presto.Animate(inside, new() { ["X"] = 0, Ease = Stiff }));

        Assert.Equal(1, Speed(next, () => inside.X), .02);
        AssertFromRest(Presto.Animate(outside, new() { ["X"] = 0, Ease = Stiff }));
    }

    [Fact]
    public void AReducedFormCanTurnItOff()
    {
        Presto.Defaults.ReducedMotion = true;
        var target = Moving();

        AssertFromRest(Presto.Animate(target, new() { ["X"] = 0, Ease = Stiff, PreserveVelocity = true, WhenReduced = new() { ["X"] = 0, PreserveVelocity = false } }));
    }

    [Fact]
    public void ARestartReplaysTheThrownSpring()
    {
        var target = Moving();
        var next = Throw(target, 0);
        var duration = next.Duration;
        RunUntil(() => next.Completed);

        next.Restart();

        Assert.Equal(duration, next.Duration);
        Assert.Equal(1, Speed(next, () => target.X), .02);
    }

    [Fact]
    public void AnAnimationOfAnotherTargetTakesOverTheTweenItIsGiven()
    {
        var old = Presto.Animate(new StyleTarget(), new() { ["X"] = 1000, Duration = 1000, Ease = "linear", Autoplay = false });
        old.Seek(300);
        var scratch = new StyleTarget { X = 300 };

        var next = Presto.Animate(scratch, new()
        {
            ["X"] = 0, Ease = Stiff, Autoplay = false, PreserveVelocity = true, TakesOver = new Dictionary<string, Tween> { ["X"] = old._headTween! },
        });

        Assert.Equal(1, Speed(next, () => scratch.X), .02);
    }

    [Fact]
    public void AnAnimationThatIsGivenTheTweensItTakesOverLeavesTheCallersSpringAlone()
    {
        var spring = new Spring(stiffness: 120, damping: 12);

        var next = Presto.Animate(new StyleTarget(), new() { ["X"] = 100, Ease = spring, Autoplay = false, PreserveVelocity = true, TakesOver = new Dictionary<string, Tween>() });
        next.Seek(next.Duration);

        Assert.False(spring.Completed);
        Assert.Null(spring.Parent);
    }

    [Theory]
    [InlineData("10 20 30")]
    [InlineData("10 20")]
    public void ARefreshDropsTheThrownChannelsAndLandsOnTheNewEnd(string refreshed)
    {
        var target = new TestObject { MultiplePlainValues = "0 0" };
        Presto.Animate(target, new() { ["MultiplePlainValues"] = "1000 0", Duration = 1000, Ease = "linear" });
        Frames.Advance(160, 16);
        var end = "0 0";
        var next = Presto.Animate(target, new() { ["MultiplePlainValues"] = (FunctionValue)((_, _, _) => end), Ease = Stiff, PreserveVelocity = true });

        end = refreshed;
        next.Refresh().Seek(next.Duration);

        Assert.Equal(refreshed, target.MultiplePlainValues);
    }

    [Fact]
    public void ARefreshToAFarEndStartsFromRest()
    {
        var target = Moving();
        var end = target.X;
        var next = Presto.Animate(target, new() { ["X"] = (FunctionValue)((_, _, _) => end), Ease = Stiff, PreserveVelocity = true });
        var start = end;

        end = start + 500;
        next.Refresh();

        Assert.Equal(0, Speed(next, () => target.X), .02);
        for (var i = 0; i <= 100; i++)
        {
            next.Seek(i / 100d * next.Duration);
            Assert.InRange(target.X, start - 1, start + 1000);
        }
        Assert.Equal(end, target.X);
    }

    // At 1 per ms, a tenth or so of the way to 1000.
    private StyleTarget Moving()
    {
        var target = new StyleTarget();
        Presto.Animate(target, new() { ["X"] = 1000, Duration = 1000, Ease = "linear" });
        Frames.Advance(160, 16);
        return target;
    }

    private static Animation Throw(StyleTarget target, double to) => Presto.Animate(target, new() { ["X"] = to, Ease = Stiff, PreserveVelocity = true });

    private static void AssertFromRest(Timer animation)
    {
        var tween = animation._headTween!;
        Assert.Equal(Stiff.Ease, tween._ease);
        Assert.Null(tween._channelEases);
        Assert.Equal(Stiff.SettlingDuration, tween.Duration);
    }

    /// <summary>How fast <paramref name="value"/> moves at <paramref name="time"/> of the animation, in units per ms of its playhead.</summary>
    private static double Speed(Timer animation, Func<double> value, double time = 0, double step = .01)
    {
        animation.Seek(time);
        var from = value();
        animation.Seek(time + step);
        return (value() - from) / step;
    }

    private static double[] Speeds(Timer animation, Tween tween, int channels, double time = 0) =>
        [.. Enumerable.Range(0, channels).Select(i => Speed(animation, () => tween._numbers[i], time))];
}
