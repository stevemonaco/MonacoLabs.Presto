using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto.Tests;

/// <summary>Port of anime.js tests/suites/animatables.test.js.</summary>
public sealed class AnimatablesTests : EngineTestBase
{
    [Fact]
    public void GetAndAnimateAnimatableValues()
    {
        var target = new StyleTarget();
        var animatable = Presto.CreateAnimatable(target, new()
        {
            ["TranslateX"] = 20,
            ["TranslateY"] = 30,
            ["Rotate"] = 40,
        });

        Assert.Equal(0, animatable.Get("TranslateX"));
        Assert.Equal(0, animatable.Get("TranslateY"));
        Assert.Equal(0, animatable.Get("Rotate"));

        animatable.Set("TranslateX", 100);
        animatable.Set("TranslateY", 150);
        animatable.Set("Rotate", 45);

        Assert.Equal(20, animatable.Animations["TranslateX"].Duration);
        Assert.Equal(30, animatable.Animations["TranslateY"].Duration);
        Assert.Equal(40, animatable.Animations["Rotate"].Duration);

        Frames.Advance(50, 16);

        Assert.Equal(100, animatable.Get("TranslateX"));
        Assert.Equal(150, animatable.Get("TranslateY"));
        Assert.Equal(45, animatable.Get("Rotate"));
    }

    [Fact]
    public void AnIdleAnimatableLeavesARunningAnimationOfItsPropertyAlone()
    {
        var target = new StyleTarget();
        var entrance = Presto.Animate(target, new() { ["TranslateX"] = 100, Duration = 160, Ease = Eases.None });
        Frames.Advance(80, 16);

        var animatable = Presto.CreateAnimatable(target, new() { ["TranslateX"] = 20 });
        Frames.Advance(160, 16);
        Assert.True(entrance.Completed);
        Assert.Equal("100px", target.TranslateX);

        animatable.Revert();
        Assert.Equal("100px", target.TranslateX);
    }

    [Fact]
    public void TheFirstSetTakesThePropertyFromARunningAnimation()
    {
        var target = new StyleTarget();
        var entrance = Presto.Animate(target, new() { ["TranslateX"] = 100, Duration = 1600, Ease = Eases.None });
        var animatable = Presto.CreateAnimatable(target, new() { ["TranslateX"] = 0 });
        Frames.Advance(800, 16);

        animatable.Set("TranslateX", 5);
        Frames.Advance(160, 16);

        Assert.True(entrance.Canceled);
        Assert.Equal("5px", target.TranslateX);
    }

    [Fact]
    public void RevertRestoresTheValueThePropertyHadBeforeTheFirstSet()
    {
        var target = new StyleTarget();
        var animatable = Presto.CreateAnimatable(target, new() { ["TranslateX"] = 0 });
        Presto.Set(target, new() { ["TranslateX"] = 40 });

        animatable.Set("TranslateX", 5);
        animatable.Revert();

        Assert.Equal("40px", target.TranslateX);
    }

    /// <summary>
    /// Retargeting a zero duration property with a real duration, long after the engine started, still eases every frame:
    /// stretching the setter duration must not scale the animation's creation offset past what a double can resolve.
    /// </summary>
    [Fact]
    public void RetargetingAZeroDurationPropertyLongAfterTheEngineStartedStillEases()
    {
        var keepAlive = Presto.CreateTimer();
        Frames.Advance(62000, 16);
        var stuck = new List<string>();
        for (var i = 0; i < 40; i++)
        {
            Frames.Advance(7.3 * (i % 5 + 1));
            var target = new StyleTarget();
            var animatable = Presto.CreateAnimatable(target, new() { ["TranslateX"] = 0 });
            for (var drag = 0; drag < 5; drag++)
            {
                animatable.Set("TranslateX", drag * 10, 0);
                Frames.Advance(16);
            }
            animatable.Set("TranslateX", 100, 1480, Eases.None);
            Frames.Advance(736, 16);
            var value = animatable.Get("TranslateX");
            if (value is < 60 or > 80)
                stuck.Add($"{i}:{value:0.#}");
            animatable.Revert();
        }

        Assert.True(stuck.Count == 0, "midway values: " + string.Join(" ", stuck));
        keepAlive.Cancel();
    }

    [Fact]
    public void GetAndAnimateAnimatableComplexValues()
    {
        var target = new StyleTarget();
        var animatable = Presto.CreateAnimatable(target, new() { ["BackgroundColor"] = 20 });

        Assert.Equal<double[]>([255, 255, 255, 1], animatable.GetChannels("BackgroundColor"));

        animatable.Set("BackgroundColor", [100, 200, 0, 1]);

        Assert.Equal(20, animatable.Animations["BackgroundColor"].Duration);

        Frames.Advance(50, 16);

        Assert.Equal<double[]>([100, 200, 0, 1], animatable.GetChannels("BackgroundColor"));
    }

    [Fact]
    public void GetAndSetAnimatableValues()
    {
        var target = new StyleTarget();
        var animatable = Presto.CreateAnimatable(target, new()
        {
            ["TranslateX"] = 0,
            ["TranslateY"] = 0,
            ["Rotate"] = 0,
        });

        Assert.Equal(0, animatable.Get("TranslateX"));
        Assert.Equal(0, animatable.Get("TranslateY"));
        Assert.Equal(0, animatable.Get("Rotate"));

        animatable.Set("TranslateX", 100).Set("TranslateY", 150).Set("Rotate", 45);

        Assert.Equal(100, animatable.Get("TranslateX"));
        Assert.Equal(150, animatable.Get("TranslateY"));
        Assert.Equal(45, animatable.Get("Rotate"));
    }

    [Fact]
    public void DefinesCustomUnitsForAnimatableValues()
    {
        var target = new StyleTarget();
        var animatable = Presto.CreateAnimatable(target, new()
        {
            ["TranslateX"] = new() { Unit = "em" },
            ["TranslateY"] = new() { Unit = "rem" },
            ["Rotate"] = new() { Unit = "rad", Duration = 50 },
            Duration = 40,
        });

        Assert.Equal(0, animatable.Get("TranslateX"));
        Assert.Equal(0, animatable.Get("TranslateY"));
        Assert.Equal(0, animatable.Get("Rotate"));

        animatable.Set("TranslateX", 10).Set("TranslateY", 15).Set("Rotate", 1);

        Frames.Advance(60, 16);

        Assert.Equal(10, animatable.Get("TranslateX"));
        Assert.Equal(15, animatable.Get("TranslateY"));
        Assert.Equal(1, animatable.Get("Rotate"));
        Assert.Equal("10em", Presto.Get(target, "TranslateX"));
        Assert.Equal("15rem", Presto.Get(target, "TranslateY"));
        Assert.Equal("1rad", Presto.Get(target, "Rotate"));
    }

    [Fact]
    public void AnimatableOnBeginCallbacks()
    {
        var began = 0;
        var animatable = Presto.CreateAnimatable(new StyleTarget(), new()
        {
            ["TranslateX"] = 10,
            ["TranslateY"] = 10,
            ["Rotate"] = 5,
            OnBegin = _ => began++,
        });

        animatable.Set("TranslateX", 100).Set("TranslateY", 100).Set("Rotate", 100);
        Frames.Advance(20, 16);
        animatable.Set("TranslateX", -100).Set("TranslateY", -100).Set("Rotate", -100);
        Frames.Advance(20, 16);

        Assert.Equal(2, began);
    }

    [Fact]
    public void AnimatableOnCompleteCallbacks()
    {
        var completes = 0;
        var animatable = Presto.CreateAnimatable(new StyleTarget(), new()
        {
            ["TranslateX"] = 40,
            ["TranslateY"] = 40,
            ["Rotate"] = 5,
            OnComplete = _ => completes++,
        });

        animatable.Set("TranslateX", 100).Set("TranslateY", 100).Set("Rotate", 100);
        Frames.Advance(20, 16);
        animatable.Set("TranslateX", -100).Set("TranslateY", -100).Set("Rotate", -100);
        Frames.Advance(60, 16);
        animatable.Set("TranslateX", -50).Set("TranslateY", -50).Set("Rotate", -50);
        Frames.Advance(60, 16);

        Assert.Equal(2, completes);
    }

    [Fact]
    public void AnimatableOnUpdateCallbacks()
    {
        var updates = 0;
        var animatable = Presto.CreateAnimatable(new StyleTarget(), new()
        {
            ["TranslateX"] = 20,
            ["TranslateY"] = 20,
            ["Rotate"] = 5,
            OnUpdate = _ => updates++,
        });

        animatable.Set("TranslateX", 100).Set("TranslateY", 100).Set("Rotate", 100);
        Frames.Advance(20, 16);
        animatable.Set("TranslateX", -100).Set("TranslateY", -100).Set("Rotate", -100);
        Frames.Advance(20, 16);

        Assert.InRange(updates, 2, 5);
    }

    [Theory]
    [InlineData(300)]
    [InlineData(3000)]
    public void TheCallbacksLastAsLongAsTheSet(double duration)
    {
        var (updates, completes) = (0, 0);
        var animatable = Presto.CreateAnimatable(new StyleTarget(), new()
        {
            ["X"] = 100,
            OnUpdate = _ => updates++,
            OnComplete = _ => completes++,
        });

        animatable.Set("X", 100, duration);
        Frames.Advance(duration - 50, 16);
        var updatesBeforeTheEnd = updates;

        Assert.Equal(0, completes);
        Frames.Advance(100, 16);
        Assert.Equal(1, completes);
        Assert.True(updates > updatesBeforeTheEnd);
    }

    [Fact]
    public void StaggersAnimatableDurationsPerTarget()
    {
        IndexedTarget[] targets = [new(), new(), new()];
        var animatable = Presto.CreateAnimatable(targets, new() { ["TranslateX"] = new() { Duration = Presto.Stagger(10) } });

        var animation = animatable.Animations["TranslateX"];
        Assert.Equal(20, animation.Duration);
        Assert.Equal(10, TestHelpers.GetTweenAtIndex(animation, 1)!._changeDuration);
        Assert.Equal(20, TestHelpers.GetTweenAtIndex(animation, 2)!._changeDuration);
    }

    [Fact]
    public void OverrideAnAnimatableDurationAndEaseOnSet()
    {
        var target = new StyleTarget();
        var animatable = Presto.CreateAnimatable(target, new() { ["TranslateX"] = 20 });

        animatable.Set("TranslateX", 100, 60, "linear");

        Assert.Equal(60, animatable.Animations["TranslateX"].Duration);

        Frames.Advance(18); // Resume backdates the start time by 12 ms, so this frame lands on the tween's midpoint.

        Assert.Equal(50, animatable.Get("TranslateX"));
    }

    [Fact]
    public void ARetargetedSpringKeepsItsMomentumWhenVelocityIsPreserved()
    {
        var animatable = MomentumFollower(new StyleTarget(), preserveVelocity: true);

        animatable.Set("X", 100);
        Frames.Advance(160, 16);
        var before = Velocity(animatable);
        animatable.Set("X", 0);

        Assert.True(before > .1, $"moving at {before} per ms before the retarget");
        Assert.Equal(before, Velocity(animatable), before * .02);
    }

    [Fact]
    public void ARetargetedSpringStartsFromRestWithoutPreservedVelocity()
    {
        var animatable = MomentumFollower(new StyleTarget(), preserveVelocity: false);

        animatable.Set("X", 100);
        Frames.Advance(160, 16);
        var before = Velocity(animatable);
        animatable.Set("X", 0);

        var after = Velocity(animatable);
        Assert.True(Math.Abs(after) < before * .02, $"{after} per ms after the retarget against {before} before it");
    }

    [Fact]
    public void AMomentumSpringCarriesOnPastWhereItTurnedBeforeHeadingToItsNewTarget()
    {
        var target = new StyleTarget();
        var animatable = MomentumFollower(target, preserveVelocity: true);

        animatable.Set("X", 100);
        Frames.Advance(160, 16);
        var turnedAt = target.X;
        animatable.Set("X", 0);
        var peak = turnedAt;
        for (var i = 0; i < 10; i++)
        {
            Frames.Advance(16);
            peak = Math.Max(peak, target.X);
        }

        Assert.True(peak > turnedAt + 1, $"peaked at {peak} after turning at {turnedAt}");
        RunUntil(() => animatable.Animations["X"].Paused);
        Assert.Equal(0, target.X);
    }

    [Fact]
    public void AMomentumSpringSettlesOnItsTargetAndCompletesOnce()
    {
        var completes = 0;
        var target = new StyleTarget();
        var animatable = Presto.CreateAnimatable(target, new()
        {
            ["X"] = new(),
            Ease = new Spring(stiffness: 120, damping: 12),
            PreserveVelocity = true,
            OnComplete = _ => completes++,
        });

        animatable.Set("X", 100);
        Frames.Advance(80, 16);
        animatable.Set("X", -50);
        RunUntil(() => animatable.Animations["X"].Paused);
        Frames.Advance(32, 16);

        Assert.Equal(-50, target.X);
        Assert.Equal(1, completes);
    }

    [Fact]
    public void RetargetingASettledMomentumSpringStartsFromRest()
    {
        var animatable = MomentumFollower(new StyleTarget(), preserveVelocity: true);

        animatable.Set("X", 100);
        RunUntil(() => animatable.Animations["X"].Paused);
        animatable.Set("X", 0);

        Assert.Equal(0, Velocity(animatable), .01);
    }

    [Fact]
    public void RepeatedRetargetsWithinOneFrameKeepTheMomentum()
    {
        var animatable = MomentumFollower(new StyleTarget(), preserveVelocity: true);

        animatable.Set("X", 100);
        Frames.Advance(160, 16);
        var before = Velocity(animatable);
        animatable.Set("X", 10).Set("X", -20);

        Assert.Equal(before, Velocity(animatable), before * .02);
    }

    [Fact]
    public void PreservedVelocityIgnoresAPropertyThatIsNotSpringEased()
    {
        var target = new StyleTarget();
        var animatable = Presto.CreateAnimatable(target, new() { ["X"] = 100, Ease = "linear", PreserveVelocity = true });

        animatable.Set("X", 100);
        Frames.Advance(48, 16);
        animatable.Set("X", 0);

        Assert.Equal(100, animatable.Animations["X"].Duration);
        Frames.Advance(16);
        Assert.True(target.X < 48, "a linear retarget heads straight for the new target");
    }

    [Fact]
    public void ASpringPassedToSetCarriesTheMomentumOfTheDeclaredOne()
    {
        var animatable = MomentumFollower(new StyleTarget(), preserveVelocity: true);

        animatable.Set("X", 100);
        Frames.Advance(160, 16);
        var before = Velocity(animatable);
        animatable.Set("X", 0, ease: new Spring(stiffness: 300, damping: 20));

        Assert.Equal(before, Velocity(animatable), before * .02);
    }

    [Fact]
    public void AChannelRetargetKeepsEachComplexChannelsMomentum()
    {
        var animatable = ChannelFollower(new TestObject(), "MultiplePlainValues", preserveVelocity: true);

        animatable.Set("MultiplePlainValues", [116, 32, 14, 228]);
        Frames.Advance(160, 16);
        var before = ChannelVelocities(animatable, "MultiplePlainValues");
        animatable.Set("MultiplePlainValues", [0, 32, 100, 128]);
        var after = ChannelVelocities(animatable, "MultiplePlainValues");

        foreach (var i in new[] { 0, 2, 3 })
        {
            Assert.True(Math.Abs(before[i]) > .05, $"channel {i} moving at {before[i]} per ms before the retarget");
            Assert.Equal(before[i], after[i], Math.Abs(before[i]) * .02);
        }
        Assert.Equal(0, before[1]);
        Assert.Equal(0, after[1]);
    }

    [Fact]
    public void AChannelRetargetKeepsEachColorChannelsMomentum()
    {
        var animatable = ChannelFollower(new StyleTarget(), "BackgroundColor", preserveVelocity: true);

        animatable.Set("BackgroundColor", [55, 155, 255, 1]);
        Frames.Advance(160, 16);
        var before = ChannelVelocities(animatable, "BackgroundColor");
        animatable.Set("BackgroundColor", [200, 0, 255, 1]);
        var after = ChannelVelocities(animatable, "BackgroundColor");

        foreach (var i in new[] { 0, 1 })
        {
            Assert.True(Math.Abs(before[i]) > .05, $"channel {i} moving at {before[i]} per ms before the retarget");
            Assert.Equal(before[i], after[i], Math.Abs(before[i]) * .02);
        }
    }

    [Fact]
    public void ChannelsThatDoNotMoveStayExactlyAtRest()
    {
        var animatable = ChannelFollower(new StyleTarget(), "BackgroundColor", preserveVelocity: true);

        animatable.Set("BackgroundColor", [55, 155, 255, 1]);
        Frames.Advance(160, 16);
        animatable.Set("BackgroundColor", [200, 0, 255, 1]);
        while (!animatable.Animations["BackgroundColor"].Paused)
        {
            Frames.Advance(16);
            var channels = animatable.GetChannels("BackgroundColor");
            Assert.Equal(255, channels[2]);
            Assert.Equal(1, channels[3]);
        }
    }

    [Fact]
    public void ChannelMomentumSettlesOnItsTargetAndCompletesOnce()
    {
        var completes = 0;
        var animatable = Presto.CreateAnimatable(new StyleTarget(), new()
        {
            ["BackgroundColor"] = new(),
            Ease = new Spring(stiffness: 120, damping: 12),
            PreserveVelocity = true,
            OnComplete = _ => completes++,
        });

        animatable.Set("BackgroundColor", [55, 155, 255, 1]);
        Frames.Advance(80, 16);
        animatable.Set("BackgroundColor", [200, 0, 30, .5]);
        RunUntil(() => animatable.Animations["BackgroundColor"].Paused);
        Frames.Advance(32, 16);

        Assert.Equal<double[]>([200, 0, 30, .5], animatable.GetChannels("BackgroundColor"));
        Assert.Equal(1, completes);
    }

    [Fact]
    public void RetargetingSettledChannelsStartsFromRest()
    {
        var animatable = ChannelFollower(new TestObject(), "MultiplePlainValues", preserveVelocity: true);

        animatable.Set("MultiplePlainValues", [116, 132, 14, 228]);
        RunUntil(() => animatable.Animations["MultiplePlainValues"].Paused);
        animatable.Set("MultiplePlainValues", [0, 0, 0, 0]);

        Assert.All(ChannelVelocities(animatable, "MultiplePlainValues"), v => Assert.Equal(0, v, .01));
    }

    [Fact]
    public void ChannelsStartFromRestWithoutPreservedVelocity()
    {
        var animatable = ChannelFollower(new TestObject(), "MultiplePlainValues", preserveVelocity: false);

        animatable.Set("MultiplePlainValues", [116, 132, 14, 228]);
        Frames.Advance(160, 16);
        var before = ChannelVelocities(animatable, "MultiplePlainValues");
        animatable.Set("MultiplePlainValues", [0, 0, 0, 0]);
        var after = ChannelVelocities(animatable, "MultiplePlainValues");

        Assert.True(before[0] > .05, $"moving at {before[0]} per ms before the retarget");
        Assert.All(after, v => Assert.True(Math.Abs(v) < before[0] * .02, $"{v} per ms after the retarget"));
    }

    [Fact]
    public void PreservedVelocityIgnoresChannelsThatAreNotSpringEased()
    {
        var animatable = Presto.CreateAnimatable(new StyleTarget(), new() { ["BackgroundColor"] = 100, Ease = "linear", PreserveVelocity = true });

        animatable.Set("BackgroundColor", [55, 155, 255, 1]);
        Frames.Advance(48, 16);
        animatable.Set("BackgroundColor", [200, 0, 255, 1]);

        Assert.Equal(100, animatable.Animations["BackgroundColor"].Duration);
        Assert.Null(animatable.Animations["BackgroundColor"]._headTween!._channelEases);
    }

    [Fact]
    public void AFlingWithoutAVelocityContinuesARunningSetAtItsSpeed()
    {
        var animatable = Presto.CreateAnimatable(new StyleTarget(), new() { ["X"] = 1000, Ease = "outQuad" });

        animatable.Set("X", 500);
        Frames.Advance(160, 16);
        var before = Velocity(animatable);
        animatable.Fling("X");

        Assert.True(before > .1, $"moving at {before} per ms before the fling");
        Assert.Equal(before, Velocity(animatable), before * .02);
    }

    [Fact]
    public void AFlingTravelsPowerTimesVelocityTimesTimeConstant()
    {
        var target = new StyleTarget();
        var animatable = Presto.CreateAnimatable(target, new() { ["X"] = 100 });

        animatable.Fling("X", .5, new Inertia(3) { Power = 2, TimeConstant = 200 });
        RunUntil(() => animatable.Animations["X"].Paused);

        Assert.Equal(200, target.X, 1e-9);
    }

    [Fact]
    public void AFlingWithoutAVelocityIgnoresTheSettingsVelocity()
    {
        var target = new StyleTarget();
        var animatable = Presto.CreateAnimatable(target, new() { ["X"] = 100 });

        animatable.Fling("X", new Inertia(3));
        RunUntil(() => animatable.Animations["X"].Paused);

        Assert.Equal(0, target.X);
    }

    [Fact]
    public void AFlingPastABoundSettlesOnIt()
    {
        var target = new StyleTarget();
        var animatable = Presto.CreateAnimatable(target, new() { ["X"] = 100 });

        animatable.Fling("X", 2, new Inertia() { Min = -50, Max = 300 });
        var peak = 0d;
        while (!animatable.Animations["X"].Paused)
        {
            Frames.Advance(16);
            peak = Math.Max(peak, target.X);
        }

        Assert.True(peak > 300, $"peaked at {peak}");
        Assert.Equal(300, target.X, 1e-9);
    }

    [Fact]
    public void AFlingOutwardFromABoundGoesOutAndBack()
    {
        var target = new StyleTarget();
        var animatable = Presto.CreateAnimatable(target, new() { ["X"] = 100 });

        animatable.Fling("X", 1, new Inertia() { Max = 0 });
        var peak = 0d;
        while (!animatable.Animations["X"].Paused)
        {
            Frames.Advance(16);
            peak = Math.Max(peak, target.X);
        }

        Assert.True(peak > 1, $"peaked at {peak}");
        Assert.Equal(0, target.X, 1e-9);
    }

    [Fact]
    public void ASetAfterAFlingUsesTheDeclaredEaseAndDurationAgain()
    {
        var animatable = Presto.CreateAnimatable(new StyleTarget(), new() { ["X"] = 100, Ease = "linear" });

        animatable.Fling("X", 1);
        Frames.Advance(48, 16);
        animatable.Set("X", 0);

        Assert.Equal(100, animatable.Animations["X"].Duration);
        Assert.Equal(.25, animatable.Animations["X"]._headTween!._ease(.25));
    }

    [Fact]
    public void AChannelSetAfterAFlingUsesTheDeclaredEaseAndDurationAgain()
    {
        var animatable = Presto.CreateAnimatable(new StyleTarget(), new() { ["X"] = 100, Ease = "linear" });

        animatable.Fling("X", 1);
        Frames.Advance(48, 16);
        animatable.Set("X", [0]);

        Assert.Equal(100, animatable.Animations["X"].Duration);
        Assert.Equal(.25, animatable.Animations["X"]._headTween!._ease(.25));
    }

    [Fact]
    public void FlingRejectsAColorProperty()
    {
        var animatable = Presto.CreateAnimatable(new StyleTarget(), new() { ["BackgroundColor"] = 100 });

        Assert.Throws<NotSupportedException>(() => animatable.Fling("BackgroundColor", 1));
        Assert.Throws<NotSupportedException>(() => animatable.Fling("BackgroundColor"));
    }

    [Fact]
    public void RevertAFlungAnimatable()
    {
        var target = new StyleTarget { X = 10 };
        var animatable = Presto.CreateAnimatable(target, new() { ["X"] = 100 });

        animatable.Fling("X", 1);
        Frames.Advance(48, 16);
        animatable.Revert();
        animatable.Fling("X", 1);
        Frames.Advance(48, 16);

        Assert.Equal(10, target.X);
    }

    [Fact]
    public void ReduceAllLandsASetWithADurationOnTheNextFrame()
    {
        var target = new StyleTarget();
        var animatable = Presto.CreateAnimatable(target, new() { ["X"] = 100, ["BackgroundColor"] = 100 });
        Presto.Defaults.ReduceAll = true;

        animatable.Set("X", 100, 500).Set("BackgroundColor", [55, 155, 255, 1], 500);
        Frames.Advance(16);

        Assert.Equal(100, target.X);
        Assert.Equal<double[]>([55, 155, 255, 1], animatable.GetChannels("BackgroundColor"));
        Assert.False(Presto.Engine._hasChildren);
    }

    [Fact]
    public void ReduceAllLandsAMomentumSetOnTheNextFrame()
    {
        var target = new StyleTarget();
        var scalar = MomentumFollower(target, preserveVelocity: true);
        var channels = ChannelFollower(target, "BackgroundColor", preserveVelocity: true);

        scalar.Set("X", 100);
        channels.Set("BackgroundColor", [55, 155, 255, 1]);
        Frames.Advance(80, 16);
        Presto.Defaults.ReduceAll = true;
        scalar.Set("X", -50);
        channels.Set("BackgroundColor", [200, 0, 30, .5]);
        Frames.Advance(16);

        Assert.Equal(-50, target.X);
        Assert.Equal<double[]>([200, 0, 30, .5], channels.GetChannels("BackgroundColor"));
        Assert.False(Presto.Engine._hasChildren);
    }

    [Fact]
    public void ReduceAllLandsAFlingOnItsProjectedRestOnTheNextFrame()
    {
        var (thrown, bounded, continued, reference) = (new StyleTarget(), new StyleTarget(), new StyleTarget(), new StyleTarget());
        var unreduced = Presto.CreateAnimatable(reference, new() { ["X"] = 1000, Ease = "outQuad" });
        unreduced.Set("X", 500);
        Frames.Advance(160, 16);
        unreduced.Fling("X");
        RunUntil(() => unreduced.Animations["X"].Paused);
        var running = Presto.CreateAnimatable(continued, new() { ["X"] = 1000, Ease = "outQuad" });
        running.Set("X", 500);
        Frames.Advance(160, 16);
        Presto.Defaults.ReduceAll = true;

        Presto.CreateAnimatable(thrown, new() { ["X"] = 100 }).Fling("X", .5, new Inertia(3) { Power = 2, TimeConstant = 200 });
        Presto.CreateAnimatable(bounded, new() { ["X"] = 100 }).Fling("X", 2, new Inertia() { Min = -50, Max = 300 });
        running.Fling("X");
        Frames.Advance(16);

        Assert.Equal(200, thrown.X, 1e-9);
        Assert.Equal(300, bounded.X, 1e-9);
        Assert.Equal(reference.X, continued.X, 1e-9);
        Assert.False(Presto.Engine._hasChildren);
    }

    [Fact]
    public void ReduceAllRaisesOneUpdateAndOneCompletePerRetarget()
    {
        var calls = new List<string>();
        var animatable = Presto.CreateAnimatable(new StyleTarget(), new()
        {
            ["X"] = 100,
            ["Y"] = 100,
            OnBegin = _ => calls.Add("begin"),
            OnUpdate = _ => calls.Add("update"),
            OnComplete = _ => calls.Add("complete"),
        });
        Presto.Defaults.ReduceAll = true;

        animatable.Set("X", 100, 500);
        Frames.Advance(48, 16);
        animatable.Fling("Y", 1);
        Frames.Advance(48, 16);

        Assert.Equal(["begin", "update", "complete", "begin", "update", "complete"], calls);
    }

    [Fact]
    public void ClearingReduceAllRestoresTheDurationsASetWouldHaveLeft()
    {
        var target = new StyleTarget();
        Presto.Defaults.ReduceAll = true;
        var animatable = Presto.CreateAnimatable(target, new() { ["X"] = 100, ["Y"] = 100, Ease = "linear" });

        animatable.Set("X", 100).Set("Y", 100, 400);
        Frames.Advance(16);
        Presto.Defaults.ReduceAll = false;
        animatable.Set("X", 0).Set("Y", 0);

        Assert.Equal(100, animatable.Animations["X"].Duration);
        Assert.Equal(400, animatable.Animations["Y"].Duration);
        Frames.Advance(16);
        Assert.InRange(target.X, 1, 99);
    }

    [Fact]
    public void AnAnimatableCreatedInAReduceAllScopeLandsItsRetargetsOutsideIt()
    {
        var target = new StyleTarget();
        var scope = Presto.CreateScope(new() { Defaults = d => d.ReduceAll = true });
        var animatable = scope.Execute(_ => Presto.CreateAnimatable(target, new() { ["X"] = 100 }));

        animatable.Set("X", 100, 500);
        Frames.Advance(16);

        Assert.Equal(100, target.X);
    }

    [Fact]
    public void ReducedMotionAloneLeavesASetWithADurationEasing()
    {
        var target = new StyleTarget();
        var animatable = Presto.CreateAnimatable(target, new() { ["X"] = 100 });
        Presto.Defaults.ReducedMotion = true;

        animatable.Set("X", 100, 400);
        Frames.Advance(16);

        Assert.InRange(target.X, 0.001, 99);
    }

    [Fact]
    public void PropertyAnimationsReplaceUnlessThePropertySetsAComposition()
    {
        Presto.Defaults.Composition = Composition.Overlap;

        var animatable = Presto.CreateAnimatable(new StyleTarget(), new() { ["X"] = 100, ["Y"] = new() { Composition = Composition.Overlap } });

        Assert.Equal(Composition.Replace, animatable.Animations["X"]._headTween!.Composition);
        Assert.Equal(Composition.Overlap, animatable.Animations["Y"]._headTween!.Composition);
    }

    [Fact]
    public void AnOffsetPropertyThrows() =>
        Assert.Throws<ArgumentException>(() => Presto.CreateAnimatable(new StyleTarget(), new() { ["X"] = new() { Composition = Composition.Offset } }));

    [Fact]
    public void PlaybackRateAndFrameRateReachEveryPropertyAnimation()
    {
        var animatable = Presto.CreateAnimatable(new StyleTarget(), new() { ["X"] = 100, ["Y"] = 100, PlaybackRate = 2, FrameRate = 30 });

        Assert.All(animatable.Animations.Values, animation =>
        {
            Assert.Equal(2, animation.Speed);
            Assert.Equal(30, animation.Fps);
        });
    }

    [Fact]
    public void AnUndeclaredPropertyReadsAsNothingAndIgnoresSetAndFling()
    {
        var target = new StyleTarget();
        var animatable = Presto.CreateAnimatable(target, new() { ["X"] = 100 });

        Assert.Equal(0, animatable.Get("Y"));
        Assert.Empty(animatable.GetChannels("Y"));
        Assert.Same(animatable, animatable.Set("Y", 50));
        Assert.Same(animatable, animatable.Set("Y", [50d]));
        Assert.Same(animatable, animatable.Fling("Y", 1));
        Assert.Same(animatable, animatable.Fling("Y"));
        Frames.Advance(200, 16);
        Assert.Equal(0, target.Y);
    }

    [Fact]
    public void EachCallbackReceivesTheAnimatable()
    {
        var received = new List<Animatable>();
        var animatable = Presto.CreateAnimatable(new StyleTarget(), new()
        {
            ["X"] = 50,
            OnBegin = received.Add,
            OnUpdate = received.Add,
            OnComplete = received.Add,
        });

        animatable.Set("X", 100);
        Frames.Advance(200, 16);

        Assert.True(received.Count >= 3);
        Assert.All(received, callee => Assert.Same(animatable, callee));
    }

    [Fact]
    public void FlingPlansOfDifferentLengthsEachEndOnTheirOwnRest()
    {
        var near = new StyleTarget { X = 250 };
        var far = new StyleTarget();
        var animatable = Presto.CreateAnimatable(new[] { near, far }, new() { ["X"] = 100 });
        var settings = new Inertia { Power = 2, TimeConstant = 200, Max = 300 };
        var nearLength = Length(InertiaSolver.Resolve(250, .5, settings));
        var farLength = Length(InertiaSolver.Resolve(0, .5, settings));
        Assert.NotEqual(nearLength, farLength);

        animatable.Fling("X", .5, settings);
        var animation = animatable.Animations["X"];

        Assert.Equal(Math.Max(nearLength, farLength), animation.Duration, 6);
        RunUntil(() => animation.Paused);
        Assert.Equal(300, near.X, 1e-9);
        Assert.Equal(200, far.X, 1e-9);

        static double Length(InertiaSolver.Plan plan) => plan.Duration + (plan.Then?.Duration ?? 0);
    }

    [Fact]
    public void AfterRevertGetIsZeroAndGetChannelsEmpty()
    {
        var animatable = Presto.CreateAnimatable(new StyleTarget(), new() { ["X"] = 0, ["BackgroundColor"] = 0 });
        animatable.Set("X", 50).Set("BackgroundColor", [0d, 0, 0, 1]);
        Frames.Advance(16);

        animatable.Revert();

        Assert.Equal(0, animatable.Get("X"));
        Assert.Empty(animatable.GetChannels("BackgroundColor"));
    }

    [Fact]
    public void ARetargetedSpringStartsFromRestWhenPreserveVelocityIsNeverSet()
    {
        var animatable = Presto.CreateAnimatable(new StyleTarget(), new() { ["X"] = new(), Ease = new Spring(stiffness: 120, damping: 12) });

        animatable.Set("X", 100);
        Frames.Advance(160, 16);
        var before = Velocity(animatable);
        animatable.Set("X", 0);

        var after = Velocity(animatable);
        Assert.True(Math.Abs(after) < before * .02, $"{after} per ms after the retarget against {before} before it");
    }

    private static Animatable MomentumFollower(StyleTarget target, bool preserveVelocity) =>
        Presto.CreateAnimatable(target, new() { ["X"] = new(), Ease = new Spring(stiffness: 120, damping: 12), PreserveVelocity = preserveVelocity });

    /// <summary>How fast the X tween moves at its current time, in units per ms, from a central difference of its ease.</summary>
    private static double Velocity(Animatable animatable)
    {
        const double step = 1e-4;
        var tween = animatable.Animations["X"]._headTween!;
        var progress = tween._currentTime / tween._updateDuration;
        var before = Math.Max(0, progress - step);
        var after = Math.Min(1, progress + step);
        return (tween._ease(after) - tween._ease(before)) / ((after - before) * tween._updateDuration) * (tween._toNumber - tween._fromNumber);
    }

    private static Animatable ChannelFollower(object target, string property, bool preserveVelocity, Composition? composition = null) =>
        Presto.CreateAnimatable(target, new() { [property] = new() { Composition = composition }, Ease = new Spring(stiffness: 120, damping: 12), PreserveVelocity = preserveVelocity });

    /// <summary>How fast each displayed channel of the property moves at its current time, in units per ms, blended as the renderer blends it.</summary>
    private static double[] ChannelVelocities(Animatable animatable, string property)
    {
        const double step = 1e-4;
        var tween = animatable.Animations[property]._headTween!;
        var progress = tween._currentTime / tween._updateDuration;
        var before = Math.Max(0, progress - step);
        var after = Math.Min(1, progress + step);
        var velocities = new double[tween._numbers.Length];
        for (var i = 0; i < velocities.Length; i++)
        {
            velocities[i] = (Channel(tween, i, after) - Channel(tween, i, before)) / ((after - before) * tween._updateDuration);
        }
        return velocities;
    }

    private static double Channel(Tween tween, int i, double time)
    {
        var progress = (tween._channelEases?[i] ?? tween._ease)(time);
        var (from, to) = (tween._fromNumbers[i], tween._toNumbers[i]);
        return tween._valueType == ValueKind.Color && i < 3
            ? Renderer.ColorLerp(from, to, 1, 1, false, progress)
            : from + (to - from) * progress;
    }

    [Fact]
    public void RevertAnAnimatable()
    {
        var target = new StyleTarget();
        var animatable = Presto.CreateAnimatable(target, new()
        {
            ["TranslateX"] = new() { Unit = "em" },
            ["TranslateY"] = new() { Unit = "rem" },
            ["Rotate"] = new() { Unit = "rad", Duration = 50 },
            Duration = 40,
        });

        Assert.Single(animatable.Targets);

        animatable.Set("TranslateX", 10);
        animatable.Revert();

        Assert.Empty(animatable.Targets);
        Assert.Empty(animatable.Animations);
        Assert.Equal("0px", target.TranslateX);
    }

    [Fact]
    public void RevertingAnAnimatableLeavesAPropertyWhoseAnimationWasRevertedFirstAlone()
    {
        var target = new StyleTarget();
        var animatable = Presto.CreateAnimatable(target, new() { ["X"] = new(), Duration = 40 });
        animatable.Set("X", 10, 0);

        animatable.Animations["X"].Revert();
        target.X = 42;
        animatable.Revert();

        Assert.Equal(42, target.X);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnAdditivePropertyEasesToEachValueItIsSetTo(bool immediateRender)
    {
        Presto.Defaults.ImmediateRender = immediateRender;
        var target = new StyleTarget { X = 50 };
        var animatable = AdditiveFollower(target, "X", 100);

        // Idle, after completing, mid-flight, and twice in one frame.
        EaseTo([100], 200);
        EaseTo([200], 48);
        EaseTo([300], 48);
        EaseTo([0, 20], 200);
        Assert.Equal(20, target.X);

        // Moved by something else while idle.
        target.X = 400;
        EaseTo([500], 200);
        Assert.Equal(500, target.X);

        void EaseTo(double[] values, double advance)
        {
            var from = target.X;
            foreach (var value in values)
                animatable.Set("X", value);
            Presto.Engine.Additive.Update();
            Assert.Equal(from, target.X, 1e-9);
            Frames.Advance(16);
            Assert.InRange(target.X, Math.Min(from, values[^1]) + 1, Math.Max(from, values[^1]) - 1);
            Frames.Advance(advance - 16, 16);
        }
    }

    [Fact]
    public void AnAdditiveColorEasesToEachValueItIsSetTo()
    {
        var target = new ColorTarget { Background = new(10, 200, 10, 1) };
        var animatable = AdditiveFollower(target, "Background", 100);

        animatable.Set("Background", [200, 10, 10, 1]);
        Frames.Advance(48, 16);
        var midway = target.Background;
        Assert.InRange(midway.R, 11, 199);
        Assert.Equal(midway.ToChannels(), animatable.GetChannels("Background"));

        animatable.Set("Background", [0, 0, 255, .5]);
        Presto.Engine.Additive.Update();
        AssertChannels(midway.ToChannels(), target.Background.ToChannels());
        Frames.Advance(200, 16);
        Assert.Equal(new PrestoColor(0, 0, 255, .5), target.Background);

        // The channels a shorter list leaves out stay, also when something else moved them.
        target.Background = new(1, 2, 3, 1);
        animatable.Set("Background", [90]);
        Frames.Advance(200, 16);
        Assert.Equal(new PrestoColor(90, 2, 3, 1), target.Background);
    }

    [Fact]
    public void AnAdditiveFlingCoastsFromWhereThePropertyStands()
    {
        var target = new StyleTarget { X = 50 };
        var animatable = AdditiveFollower(target, "X", 100);

        animatable.Fling("X", .5, new Inertia(3) { Power = 2, TimeConstant = 200 });
        RunUntil(() => animatable.Animations["X"].Paused);
        Assert.Equal(250, target.X, 1e-9);

        animatable.Set("X", 0, 1000);
        Frames.Advance(160, 16);
        var before = Velocity(animatable);
        animatable.Fling("X");
        Assert.True(before < -.1, $"moving at {before} per ms before the fling");
        Assert.Equal(before, Velocity(animatable), Math.Abs(before) * .02);

        animatable.Set("X", 0);
        Frames.Advance(1200, 16);
        Assert.Equal(0, target.X);
    }

    [Fact]
    public void AnAdditiveFlingOutwardFromABoundRestsOnItUnderAnOffset()
    {
        var target = new StyleTarget();
        var animatable = AdditiveFollower(target, "X", 100);
        var shake = Shake(target, 5000);

        animatable.Fling("X", 1, new Inertia() { Max = 0 });
        RunUntil(() => animatable.Animations["X"].Paused);
        Assert.Equal(0, animatable.Get("X"), 1e-9);
        RunUntil(() => shake.Completed);

        Assert.Equal(0, target.X, 1e-9);
    }

    [Fact]
    public void AnAdditivePropertyKeepsItsMomentum()
    {
        var target = new StyleTarget { X = 50 };
        var animatable = ChannelFollower(target, "X", preserveVelocity: true, Composition.Additive);

        animatable.Set("X", 150);
        Frames.Advance(160, 16);
        var before = Velocity(animatable);
        animatable.Set("X", 80).Set("X", 0);
        Assert.True(before > .1, $"moving at {before} per ms before the retarget");
        Assert.Equal(before, Velocity(animatable), before * .02);

        RunUntil(() => animatable.Animations["X"].Paused);
        Assert.Equal(0, target.X);
    }

    [Fact]
    public void AnAdditiveColorKeepsEachChannelsMomentum()
    {
        var target = new ColorTarget { Background = new(20, 240, 60, 1) };
        var animatable = ChannelFollower(target, "Background", preserveVelocity: true, Composition.Additive);

        animatable.Set("Background", [220, 40, 60, .2]);
        Frames.Advance(112, 16);
        var before = ChannelVelocities(animatable, "Background");
        animatable.Set("Background", [255, 200, 60, .9]);
        var after = ChannelVelocities(animatable, "Background");

        foreach (var i in new[] { 0, 1, 3 })
        {
            Assert.True(Math.Abs(before[i]) > 1e-3, $"channel {i} moving at {before[i]} per ms before the retarget");
            Assert.Equal(before[i], after[i], Math.Abs(before[i]) * .02);
        }
        RunUntil(() => animatable.Animations["Background"].Paused);
        Assert.Equal(new PrestoColor(255, 200, 60, .9), target.Background);
    }

    [Fact]
    public void AnAdditiveColorRetargetedAsItPassesItsTargetDoesNotFlash()
    {
        var highest = 0d;
        for (var time = 200; time < 600; time++)
        {
            var target = new ColorTarget { Background = new(0, 0, 0, 1) };
            var animatable = ChannelFollower(target, "Background", preserveVelocity: true, Composition.Additive);
            animatable.Set("Background", [100, 0, 0, 1]);
            Frames.Advance(time, 16);
            animatable.Set("Background", [150, 0, 0, 1]);
            for (var i = 0; i < 20; i++)
            {
                Frames.Advance(16);
                highest = Math.Max(highest, target.Background.R);
            }
            animatable.Revert();
        }

        Assert.InRange(highest, 150, 255);
    }

    [Fact]
    public void AnAdditivePropertyKeepsAnOffsetOnTop()
    {
        var target = new StyleTarget { X = 50 };
        var animatable = AdditiveFollower(target, "X", 100);
        var shake = Shake(target, 480);
        var amount = shake._headTween!;

        foreach (var to in new[] { 100, 300, 20 })
        {
            var before = target.X;
            animatable.Set("X", to);
            Presto.Engine.Additive.Update();
            Assert.Equal(before, target.X, 1e-9);
            Frames.Advance(to == 100 ? 48 : 160, 16);
            Assert.Equal(animatable.Get("X") + amount._number, target.X, 1e-9);
        }
        Assert.True(animatable.Animations["X"].Completed);
        Assert.False(shake.Completed);
        RunUntil(() => shake.Completed);

        Assert.Equal(20, target.X, 1e-9);
    }

    [Fact]
    public void ARetargetWorksOnAParkedAdditiveProperty()
    {
        var target = new StyleTarget { X = 50 };
        var animatable = AdditiveFollower(target, "X", 100);
        var additive = Presto.Engine.Additive;
        animatable.Set("X", 100);
        Frames.Advance(48, 16);
        var (animation, stood) = (animatable.Animations["X"], target.X);
        animation.Pause();
        additive.Park(animation);

        Assert.Equal(stood, animatable.Get("X"), 1e-9);
        Assert.True(additive.Parked.TryGetValue(target, out _));

        animatable.Set("X", 0);
        Frames.Advance(200, 16);
        Assert.Equal(0, target.X);
        Assert.Empty(additive.Lookups);
    }

    [Fact]
    public void AnIdleAdditiveAnimatableLeavesItsPropertyAlone()
    {
        var target = new StyleTarget();
        var untouched = AdditiveFollower(target, "X", 20);
        var used = AdditiveFollower(target, "Y", 20);
        var entrance = Presto.Animate(target, new() { ["X"] = 100, ["Y"] = 100, Duration = 160, Ease = Eases.None });
        Frames.Advance(80, 16);
        Assert.InRange(target.X, 40, 60);
        Frames.Advance(160, 16);
        Assert.True(entrance.Completed);
        Assert.Equal(100, target.X);

        used.Set("Y", 5);
        Frames.Advance(48, 16);
        Assert.Equal(5, target.Y);
        Assert.Empty(Presto.Engine.Additive.Lookups);

        target.X = 42;
        untouched.Revert();
        used.Revert();
        Assert.Equal((42, 100), (target.X, target.Y));
    }

    [Fact]
    public void AnAdditiveRetargetWritesOverALongerReplaceAnimationWhileItMoves()
    {
        var target = new StyleTarget();
        var animatable = AdditiveFollower(target, "X", 100);
        var entrance = Presto.Animate(target, new() { ["X"] = 100, Duration = 1600, Ease = Eases.None });
        Frames.Advance(800, 16);
        var stood = target.X;
        Assert.InRange(stood, 40, 60);

        animatable.Set("X", 5);
        Frames.Advance(48, 16);
        Assert.InRange(target.X, 5, stood - 1);
        Assert.Equal(animatable.Get("X"), target.X);

        // The entrance plays on beneath and has the property again once the retarget is done.
        RunUntil(() => animatable.Animations["X"].Completed);
        Frames.Advance(32, 16);
        Assert.InRange(target.X, stood + 1, 99);
        RunUntil(() => entrance.Completed);
        Assert.Equal(100, target.X);
    }

    [Theory]
    [InlineData(100, false)]
    [InlineData(0, false)]
    [InlineData(100, true)]
    public void GetAndValueOfReadAnAdditivePropertysValue(double duration, bool reduceAll)
    {
        var target = new StyleTarget { X = 50 };
        var animatable = AdditiveFollower(target, "X", duration);
        var value = animatable.ValueOf("X");
        Assert.Equal((50, 50), (animatable.Get("X"), value.Value));
        target.X = 40;
        Assert.Equal(40, animatable.Get("X"));
        Presto.Defaults.ReduceAll = reduceAll;

        animatable.Set("X", 100);
        if (duration > 0 && !reduceAll)
        {
            Assert.Equal(40, animatable.Get("X"), 1e-9);
            Frames.Advance(48, 16);
            Assert.InRange(target.X, 41, 99);
            Assert.Equal((target.X, target.X), (animatable.Get("X"), value.Value));
            Frames.Advance(100, 16);
        }
        Assert.Equal((100, 100, 100), (target.X, animatable.Get("X"), value.Value));
        Assert.Empty(Presto.Engine.Additive.Lookups);

        Presto.Defaults.ReduceAll = false;
        Shake(target, 480);
        Assert.NotEqual(100, target.X);
        Assert.Equal(100, animatable.Get("X"), 1e-9);
        animatable.Set("X", 200, 100);
        Frames.Advance(48, 16);
        Assert.InRange(animatable.Get("X"), 101, 199);
        Assert.Equal(animatable.Get("X"), value.Value);
        Assert.NotEqual(target.X, value.Value);
        Frames.Advance(100, 16);
        Assert.Equal((200, 200), (animatable.Get("X"), value.Value));
        Frames.Advance(400, 16);
        Assert.Equal(200, animatable.Get("X"), 1e-9);
    }

    [Fact]
    public void AnAdditivePropertyIsReadAndWrittenInItsUnit()
    {
        var target = new StyleTarget { Rotate = "180deg" };
        var animatable = Presto.CreateAnimatable(target, new() { ["Rotate"] = new() { Unit = "rad", Duration = 40, Composition = Composition.Additive } });
        Assert.Equal(Math.PI, animatable.Get("Rotate"), 1e-9);

        target.Rotate = "90deg";
        Assert.Equal(Math.PI / 2, animatable.Get("Rotate"), 1e-9);
        animatable.Set("Rotate", 1);
        Frames.Advance(60, 16);

        Assert.Equal("1rad", target.Rotate);
        Assert.Equal(1, animatable.Get("Rotate"));
    }

    [Fact]
    public void RetargetingAnAdditivePropertyMidFlightStaysInOneBurst()
    {
        var calls = new List<string>();
        StyleTarget[] targets = [new() { X = 10 }, new() { X = 20 }];
        var animatable = Presto.CreateAnimatable(targets, new()
        {
            ["X"] = new() { Duration = Presto.Stagger(100, new() { Start = 100 }), Composition = Composition.Additive },
            OnBegin = _ => calls.Add("begin"),
            OnComplete = _ => calls.Add("complete"),
        });

        animatable.Set("X", 100);
        Frames.Advance(48, 16);
        animatable.Set("X", 0);
        Frames.Advance(144, 16);
        Assert.Equal(0, targets[0].X);
        Assert.InRange(targets[1].X, .1, 90);
        Frames.Advance(100, 16);

        Assert.Equal(["begin", "complete"], calls);
        Assert.Equal((0, 0), (targets[0].X, targets[1].X));
        animatable.Revert();
        Assert.Equal((10, 20), (targets[0].X, targets[1].X));
    }

    private static Animatable AdditiveFollower(object target, string property, double duration) =>
        Presto.CreateAnimatable(target, new() { [property] = new() { Duration = duration, Composition = Composition.Additive } });

    private Animation Shake(StyleTarget target, double duration)
    {
        var shake = Presto.Animate(target, new() { ["X"] = 20, Duration = duration, Ease = "wiggle(2)", Composition = Composition.Offset });
        Frames.Advance(48, 16);
        return shake;
    }

    private static void AssertChannels(double[] expected, double[] actual) =>
        Assert.All(expected.Zip(actual), pair => Assert.Equal(pair.First, pair.Second, 1e-9));
}
