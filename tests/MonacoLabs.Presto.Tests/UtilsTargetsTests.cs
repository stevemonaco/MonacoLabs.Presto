using MonacoLabs.Presto.Targets;

namespace MonacoLabs.Presto.Tests;

/// <summary>Port of the target cases of anime.js tests/suites/utils.test.js: <c>utils.get</c>, <c>utils.set</c> and <c>utils.remove</c>.</summary>
public sealed class UtilsTargetsTests : EngineTestBase
{
    [Fact]
    public void GetObjectProperties()
    {
        var target = new TestObject();

        Assert.Equal(10d, Presto.Get(target, "PlainValue"));
        Assert.Equal("10px", Presto.Get(target, "ValueWithUnit"));
        Assert.Equal("16 32 64 128", Presto.Get(target, "MultiplePlainValues"));
        Assert.Equal("16px 32em 64% 128ch", Presto.Get(target, "MultipleValuesWithUnits"));
    }

    [Fact]
    public void GetReadsTheCanonicalPropertyOfAnAlias()
    {
        var adapter = new AliasAdapter();
        Presto.Adapters.Add(adapter);
        try
        {
            var target = new TestObject();

            Assert.Equal("10px", Presto.Get(target, "Alias"));
            Assert.Equal(10d, Presto.Get(target, "Alias", withUnit: false));
        }
        finally
        {
            Presto.Adapters.Remove(adapter);
        }
    }

    [Fact]
    public void UndefinedTargetsHaveNothingToGetOrRemove()
    {
        Assert.Null(Presto.Get(null, "PlainValue"));
        Assert.Empty(Presto.Remove(null));
    }

    [Fact]
    public void SetObjectProperties()
    {
        var target = new TestObject();

        Presto.Set(target, new()
        {
            ["PlainValue"] = 42,
            ["ValueWithUnit"] = "42px",
            ["MultiplePlainValues"] = "40 41 42 43",
            ["MultipleValuesWithUnits"] = "40px 41em 42% 43ch",
        });

        Assert.Equal(42, target.PlainValue);
        Assert.Equal("42px", target.ValueWithUnit);
        Assert.Equal("40 41 42 43", target.MultiplePlainValues);
        Assert.Equal("40px 41em 42% 43ch", target.MultipleValuesWithUnits);
    }

    [Fact]
    public void SetWritesTheToValueOfAFunctionReturningAFromToPair()
    {
        var target = new TestObject();

        Presto.Set(target, new() { ["PlainValue"] = new FunctionValue((_, _, _) => TweenValue.FromTo(10, 42)) });

        Assert.Equal(42, target.PlainValue);
    }

    [Theory]
    [InlineData("ease")]
    [InlineData("function")]
    [InlineData("property")]
    [InlineData("keyframes")]
    [InlineData("defaults")]
    public void SetWritesAtOnceAndLeavesASpringAlone(string where)
    {
        var target = new TestObject();
        var completions = 0;
        var spring = Eases.Spring(stiffness: 120, damping: 12);
        spring.OnComplete = _ => completions++;
        var previous = Presto.Defaults.Ease;
        if (where == "defaults")
            Presto.Defaults.Ease = spring;
        try
        {
            var set = Presto.Set(target, where switch
            {
                "ease" => new() { ["PlainValue"] = 42, Ease = spring },
                "function" => new() { ["PlainValue"] = 42, Ease = new FunctionValue((_, _, _) => TweenValue.Of(spring)) },
                "property" => new() { ["PlainValue"] = new TweenParams { To = 42, Ease = spring } },
                "keyframes" => new() { ["PlainValue"] = new TweenValue[] { new TweenParams { To = 10 }, new TweenParams { To = 42, Ease = spring } } },
                _ => new() { ["PlainValue"] = 42 },
            });

            Assert.Equal(42, target.PlainValue);
            Assert.True(set.Completed);
            Assert.Equal((0, null), (completions, spring.Parent));
        }
        finally
        {
            Presto.Defaults.Ease = previous;
        }
    }

    /// <summary>Upstream measures CSS units against the DOM; the core scales the angle units and adopts any other unit as is.</summary>
    [Fact]
    public void GetObjectPropertiesAndConvertUnit()
    {
        var target = new StyleTarget { Rotate = "45deg" };

        Assert.Equal("45deg", Presto.Get(target, "Rotate", "deg"));
        Assert.Equal("0.7854rad", Presto.Get(target, "Rotate", "rad"));
        Assert.Equal("0.125turn", Presto.Get(target, "Rotate", "turn"));
        Assert.Equal(45d, Presto.Get(target, "Rotate", false));
    }

    [Fact]
    public void SetObjectPropertiesToSpecificUnit()
    {
        var target = new Dictionary<string, object?>
        {
            ["PlainValue"] = 10d,
            ["ValueWithUnit"] = "10px",
            ["MultiplePlainValues"] = "16 32 64 128",
            ["MultipleValuesWithUnits"] = "16px 32em 64% 128ch",
        };

        Presto.Set(target, new()
        {
            ["PlainValue"] = "42px",
            ["ValueWithUnit"] = "42rem",
            ["MultiplePlainValues"] = "40% 41px 42rem 43vh",
            ["MultipleValuesWithUnits"] = "40% 41px 42rem 43vh",
        });

        Assert.Equal("42px", target["PlainValue"]);
        Assert.Equal("42rem", target["ValueWithUnit"]);
        Assert.Equal("40% 41px 42rem 43vh", target["MultiplePlainValues"]);
        Assert.Equal("40% 41px 42rem 43vh", target["MultipleValuesWithUnits"]);
    }

    [Fact]
    public void RemoveTarget()
    {
        var target = new StyleTarget();
        var first = Presto.Animate(target, new() { ["X"] = 100, ["Y"] = 100 });
        var second = Presto.Animate(target, new() { ["Rotate"] = 180 });
        var third = Presto.Animate(target, new() { ["Scale"] = 2 });

        Assert.False(first.Paused);
        Assert.False(second.Paused);
        Assert.False(third.Paused);

        Presto.Remove(target);

        Assert.Equal(0, TestHelpers.GetTweenCount(first));
        Assert.Equal(0, TestHelpers.GetTweenCount(second));
        Assert.Equal(0, TestHelpers.GetTweenCount(third));
        Assert.True(first.Paused);
        Assert.True(second.Paused);
        Assert.True(third.Paused);
    }

    [Fact]
    public void RemoveTargetsWithObjectsRef()
    {
        var first = new TestObject();
        var second = new TestObject();
        var animation = Presto.Animate(new[] { first, second }, new() { ["PlainValue"] = 200, Duration = 100 });

        Assert.Equal(2, TestHelpers.GetTweenCount(animation));

        Presto.Remove(first);
        Assert.Equal(1, TestHelpers.GetTweenCount(animation));

        Presto.Remove(second);
        Assert.Equal(0, TestHelpers.GetTweenCount(animation));
        Assert.False(animation._hasChildren);
    }

    [Fact]
    public void RemoveTargetsFromMultipleAnimationsAtOnce()
    {
        var first = new TestObject();
        var second = new TestObject();
        var animation1 = Presto.Animate(new[] { first, second }, new() { ["PlainValue"] = 200, Duration = 100 });
        var animation2 = Presto.Animate(second, new() { ["PlainValue"] = 300, Duration = 100 });

        Presto.Remove(first);
        Assert.Equal(1, TestHelpers.GetTweenCount(animation1));
        Assert.Equal(1, TestHelpers.GetTweenCount(animation2));

        Presto.Remove(second);
        Assert.Equal(0, TestHelpers.GetTweenCount(animation1));
        Assert.Equal(0, TestHelpers.GetTweenCount(animation2));
    }

    [Fact]
    public void RemoveTargetsFromTimeline()
    {
        var first = new TestObject();
        var second = new TestObject();
        var tl = Presto.CreateTimeline(new() { Defaults = new() { Duration = 100 } })
            .Add(new[] { first, second }, new() { ["PlainValue"] = 200 })
            .Add(second, new() { ["PlainValue"] = 300 });

        Assert.True(tl._hasChildren);
        Assert.Equal(2, TestHelpers.GetTweenCount(TestHelpers.GetChildAtIndex(tl, 0)!));
        Assert.Equal(1, TestHelpers.GetTweenCount(TestHelpers.GetChildAtIndex(tl, 1)!));

        Presto.Remove(first);
        Assert.Equal(1, TestHelpers.GetTweenCount(TestHelpers.GetChildAtIndex(tl, 0)!));
        Assert.Equal(1, TestHelpers.GetTweenCount(TestHelpers.GetChildAtIndex(tl, 1)!));
        Assert.True(tl._hasChildren);

        Presto.Remove(second);
        Assert.Null(tl._head);
        Assert.Null(tl._tail);
        Assert.False(tl._hasChildren);
    }

    [Fact]
    public void RemoveTargetsOnASpecificAnimation()
    {
        var first = new TestObject();
        var second = new TestObject();
        var animation1 = Presto.Animate(new[] { first, second }, new() { ["PlainValue"] = 200, Duration = 100 });
        var animation2 = Presto.Animate(new[] { second, first }, new() { ["PlainValue"] = 300, Duration = 100 });

        Presto.Remove(second, animation1);
        Assert.Equal(1, TestHelpers.GetTweenCount(animation1));
        Assert.Equal(2, TestHelpers.GetTweenCount(animation2));

        Presto.Remove(first, animation2);
        Assert.Equal(1, TestHelpers.GetTweenCount(animation1));
        Assert.Equal(1, TestHelpers.GetTweenCount(animation2));

        Presto.Remove(first, animation1);
        Assert.Equal(0, TestHelpers.GetTweenCount(animation1));
        Assert.Equal(1, TestHelpers.GetTweenCount(animation2));

        Presto.Remove(second, animation2);
        Assert.Equal(0, TestHelpers.GetTweenCount(animation1));
        Assert.Equal(0, TestHelpers.GetTweenCount(animation2));
    }

    [Fact]
    public void RemoveReachesAPausedAnimation()
    {
        var target = new StyleTarget();
        var animation = Presto.Animate(target, new() { ["X"] = 100, Duration = 1000 });
        Frames.Advance(100, 10);
        PauseAndRelease(animation);
        var x = target.X;

        Presto.Remove(target);

        Assert.True(animation.Canceled);
        animation.Resume();
        Frames.Advance(200, 10);
        Assert.Equal(x, target.X);
    }

    [Fact]
    public void RemoveReachesAnAnimationThatWasNeverPlayed()
    {
        var target = new StyleTarget();
        var animation = Presto.Animate(target, new() { ["X"] = 100, Duration = 1000, Autoplay = false });

        Presto.Remove(target);

        Assert.True(animation.Canceled);
        animation.Play();
        Frames.Advance(200, 10);
        Assert.Equal(0, target.X);
    }

    [Fact]
    public void RemoveReachesAPausedTimelinesChildren()
    {
        StyleTarget removed = new(), kept = new();
        var tl = Presto.CreateTimeline(new() { Defaults = new() { Duration = 1000 } })
            .Add(removed, new() { ["X"] = 100 }, 0)
            .Add(kept, new() { ["X"] = 100, Duration = 500 }, 0);
        Frames.Advance(100, 10);
        PauseAndRelease(tl);
        var x = removed.X;

        Presto.Remove(removed);

        Assert.False(tl.Canceled);
        Assert.Equal(500, tl.IterationDuration);
        tl.Resume();
        Frames.Advance(200, 10);
        Assert.Equal(x, removed.X);
        Assert.True(kept.X > x);

        PauseAndRelease(tl);
        Presto.Remove(kept);

        Assert.True(tl.Canceled);
        Assert.False(tl._hasChildren);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemoveReachesAPausedAdditiveAnimation(bool parked)
    {
        var target = new StyleTarget();
        var animation = Presto.Animate(target, new() { ["X"] = 100, Duration = 1000, Composition = Composition.Additive });
        Frames.Advance(100, 10);
        PauseAndRelease(animation);
        if (parked)
            Presto.Engine.Additive.Park(animation);
        var x = target.X;

        Presto.Remove(target);

        Assert.True(animation.Canceled);
        Assert.False(Presto.Engine.Additive.Lookups.ContainsKey(target));
        Assert.False(Presto.Engine.Additive.Parked.TryGetValue(target, out _));
        animation.Resume();
        Frames.Advance(200, 10);
        Assert.Equal(x, target.X);
    }

    [Fact]
    public void RemoveOfOnePropertyLeavesAPausedAnimationsOthers()
    {
        var target = new StyleTarget();
        var animation = Presto.Animate(target, new() { ["X"] = 100, ["Y"] = 100, Duration = 1000 });
        Frames.Advance(100, 10);
        PauseAndRelease(animation);
        var (x, y) = (target.X, target.Y);

        Presto.Remove(target, property: "X");

        Assert.False(animation.Canceled);
        animation.Resume();
        Frames.Advance(200, 10);
        Assert.Equal(x, target.X);
        Assert.True(target.Y > y);
    }

    [Fact]
    public void RemoveMissesAPausedAnimationThatIsInNoSiblingList()
    {
        var target = new StyleTarget();
        var overlapping = Presto.Animate(target, new() { ["X"] = 100, Autoplay = false, Composition = Composition.Overlap });
        var waiting = Presto.Animate(target, new() { ["Y"] = 100, Autoplay = false, ImmediateRender = false });

        Presto.Remove(target);

        Assert.Equal(1, TestHelpers.GetTweenCount(overlapping));
        Assert.Equal(1, TestHelpers.GetTweenCount(waiting));
    }

    [Fact]
    public void RemoveLeavesAnAnimationThatItsOwnCancelStarts()
    {
        var target = new StyleTarget();
        Animation? next = null;
        Presto.Animate(target, new() { ["X"] = 100, OnPause = _ => next = Presto.Animate(target, new() { ["X"] = 50, Duration = 100 }) });

        Presto.Remove(target);

        Assert.False(next!.Canceled);
        Frames.Advance(200, 10);
        Assert.Equal(50, target.X);
    }

    private void PauseAndRelease(Timer timer)
    {
        timer.Pause();
        Frames.Advance(16);
        Assert.False(timer.IsScheduled);
    }

    [Fact]
    public void GetAnimationsListsTheRunningAnimationsOfATarget()
    {
        var target = new StyleTarget();
        var other = new StyleTarget();
        var moving = Presto.Animate(target, new() { ["X"] = 100, Duration = 1000 });
        var fading = Presto.Animate(new[] { other, target }, new() { ["Y"] = 100, Duration = 1000 });
        Presto.Animate(other, new() { ["X"] = 100, Duration = 1000 });

        Assert.Equal([moving, fading], Presto.GetAnimations(target));
        Assert.Equal([fading], Presto.GetAnimations(target, "Y"));
    }

    [Fact]
    public void GetAnimationsSkipsCompletedAndCanceledAnimations()
    {
        var target = new StyleTarget();
        var completed = Presto.Animate(target, new() { ["X"] = 100, Duration = 10 });
        var canceled = Presto.Animate(target, new() { ["Y"] = 100, Duration = 1000 });
        var running = Presto.Animate(target, new() { ["Opacity"] = 1, Duration = 1000 });

        Frames.Advance(50, 16);
        canceled.Cancel();

        Assert.True(completed.Completed);
        Assert.Equal([running], Presto.GetAnimations(target));
    }

    [Fact]
    public void GetAnimationsDropsAPausedAnimationOnceTheEngineReleasesIt()
    {
        var target = new StyleTarget();
        var paused = Presto.Animate(target, new() { ["X"] = 100, Duration = 1000 });
        Frames.Advance(50, 16);

        paused.Pause();
        Assert.Equal([paused], Presto.GetAnimations(target));

        Frames.Advance(16);
        Assert.Empty(Presto.GetAnimations(target));

        paused.Resume();
        Assert.Equal([paused], Presto.GetAnimations(target));
    }

    [Fact]
    public void GetAnimationsFindsTimelineChildren()
    {
        var target = new StyleTarget();
        var tl = Presto.CreateTimeline(new() { Defaults = new() { Duration = 100 } })
            .Add(target, new() { ["X"] = 100 })
            .Add(new StyleTarget(), new() { ["X"] = 100 });

        Assert.Same(TestHelpers.GetChildAtIndex(tl, 0), Assert.Single(Presto.GetAnimations(target)));
    }

    [Fact]
    public void CancelAnimationsWithNoTweensLeftAfterCallingRemove()
    {
        var target = new StyleTarget();
        var animation = Presto.Animate(target, new() { ["X"] = 100 });

        Presto.Remove(target);

        Assert.Equal(0, TestHelpers.GetTweenCount(animation));
        Assert.True(animation.Canceled);
        Assert.True(animation.Paused);
    }

    [Fact]
    public void AnAnimationEmptiedByRemoveCompletesWhenRestarted()
    {
        var target = new StyleTarget();
        var completed = 0;
        var animation = Presto.Animate(target, new() { ["X"] = 100, Duration = 100, OnComplete = _ => completed++ });
        Frames.Advance(50, 10);
        Presto.Remove(target);

        animation.Restart();
        Frames.Advance(50, 10);
        Assert.Equal(0, completed);
        Frames.Advance(100, 10);

        Assert.Equal(1, completed);
        Assert.Equal(100, animation.Duration);
    }

    [Fact]
    public void ALoopingTimelineKeepsItsLoopsAfterRemove()
    {
        var kept = new StyleTarget();
        var removed = new StyleTarget();
        var loops = 0;
        var tl = Presto.CreateTimeline(new() { Loop = 3, OnLoop = _ => loops++, Defaults = new() { Ease = "linear" } })
            .Add(kept, new() { ["X"] = 100, Duration = 200 }, 0)
            .Add(removed, new() { ["X"] = 100, Duration = 500 }, 0);
        Frames.Advance(100, 10);

        Presto.Remove(removed);

        Assert.Equal(500, tl.IterationDuration);
        Assert.Equal(2000, tl.Duration);
        RunUntil(() => tl.Completed);
        Assert.Equal(3, loops);
        Assert.Equal(100, kept.X);
    }

    [Fact]
    public void DoNotCancelAnimationsIfTweensLeftAfterCallingRemove()
    {
        var first = new StyleTarget();
        var second = new StyleTarget();
        var animation = Presto.Animate(new[] { first, second }, new() { ["X"] = 100 });

        Presto.Remove(first);

        Assert.Equal(1, TestHelpers.GetTweenCount(animation));
        Assert.False(animation.Canceled);
    }

    [Fact]
    public void RemoveSpecificTweenProperty()
    {
        var target = new StyleTarget();
        var animation = Presto.Animate(target, new() { ["X"] = 100, ["Y"] = 100 });

        Presto.Remove(target, animation, "X");

        Assert.Equal(1, TestHelpers.GetTweenCount(animation));
        Assert.Equal("Y", TestHelpers.GetTweenAtIndex(animation, 0)!.Property);
        Assert.False(animation.Canceled);
    }

    [Fact]
    public void RemoveSpecificTweenPropertyAndCancelTheAnimationIfNoTweensAreLeft()
    {
        var target = new StyleTarget();
        var animation = Presto.Animate(target, new() { ["X"] = 100, ["Y"] = 100 });

        Presto.Remove(target, animation, "X");
        Presto.Remove(target, animation, "Y");

        Assert.Equal(0, TestHelpers.GetTweenCount(animation));
        Assert.True(animation.Canceled);
        Assert.True(animation.Paused);
    }

    [Fact]
    public void SetOverlapsRunningTweensUnlessACompositionIsNamed()
    {
        var target = new StyleTarget();
        var running = Presto.Animate(target, new() { ["X"] = 100, Duration = 1000 });
        Frames.Advance(100, 16);

        var overlapping = Presto.Set(target, new() { ["X"] = 50 });

        Assert.Equal(Composition.Overlap, TestHelpers.GetTweenAtIndex(overlapping, 0)!.Composition);
        Assert.False(running.Canceled);
        Assert.False(TestHelpers.GetTweenAtIndex(running, 0)!.IsOverridden);

        var replacing = Presto.Set(target, new() { ["X"] = 50, Composition = Composition.Replace });

        Assert.Equal(Composition.Replace, TestHelpers.GetTweenAtIndex(replacing, 0)!.Composition);
    }

    [Fact]
    public void RevertingTheScopeRestoresWhatSetOverwrote()
    {
        var target = new StyleTarget { X = 10 };
        var scope = Presto.CreateScope();

        scope.Execute(_ => Presto.Set(target, new() { ["X"] = 50 }));
        Assert.Equal(50, target.X);
        scope.Revert();

        Assert.Equal(10, target.X);
    }

    [Fact]
    public void GetWithUnitReturnsTheRawValue()
    {
        var target = new TestObject();

        Assert.Equal("10px", Presto.Get(target, "ValueWithUnit", withUnit: true));
        Assert.Equal(10d, Presto.Get(target, "PlainValue", withUnit: true));
        Assert.Equal("16 32 64 128", Presto.Get(target, "MultiplePlainValues", withUnit: true));
    }

    [Fact]
    public void GetInAUnitIsNullForAValueWithoutASingleNumber()
    {
        var target = new TestObject();

        Assert.Null(Presto.Get(target, "MultiplePlainValues", "px"));
        Assert.Null(Presto.Get(target, "MultipleValuesWithUnits", "px"));
    }

    [Fact]
    public void TheFirstAdapterThatNamesAPropertyCanonicalizesIt()
    {
        ITargetAdapter[] adapters = [new RenamingAdapter(null), new RenamingAdapter("PlainValue"), new RenamingAdapter("ValueWithUnit")];
        foreach (var adapter in adapters)
            Presto.Adapters.Add(adapter);
        try
        {
            var target = new TestObject();

            Assert.Equal(10d, Presto.Get(target, "Alias"));
            Assert.Equal("10px", Presto.Get(target, "ValueWithUnit"));
        }
        finally
        {
            foreach (var adapter in adapters)
                Presto.Adapters.Remove(adapter);
        }
    }

    private sealed class RenamingAdapter(string? canonical) : ITargetAdapter
    {
        public IPropertyAccessor? Resolve(object target, string property) => null;

        public string? Canonicalize(object target, string property) => property == "Alias" ? canonical : null;
    }

    private sealed class AliasAdapter : ITargetAdapter
    {
        public IPropertyAccessor? Resolve(object target, string property) => null;

        public string? Canonicalize(object target, string property) => property == "Alias" ? "ValueWithUnit" : null;
    }
}
