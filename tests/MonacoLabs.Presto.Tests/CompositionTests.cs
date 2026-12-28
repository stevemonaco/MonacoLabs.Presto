using System.Runtime.CompilerServices;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto.Tests;

/// <summary>Port of the composition cases of anime.js tweens.test.js, driven with hand-built tweens.</summary>
public sealed class CompositionTests : EngineTestBase
{
    private static Dictionary<string, object?> CreateTarget() => [];

    private static Timer CreateAnimation(double duration = 100, LoopCount? loop = null, bool autoplay = false) =>
        Presto.CreateTimer(new() { Duration = duration, Loop = loop, Autoplay = autoplay });

    /// <summary>Builds the tween an animation of one keyframe starting at <paramref name="start"/> would build, then composes it.</summary>
    private static Tween AddTween(
        Timer parent,
        object target,
        string property,
        double start,
        double duration,
        Composition composition = Composition.Replace,
        double toNumber = 0)
    {
        var tween = new Tween(parent, property, target, Presto.ResolveAccessor(target, property))
        {
            _composition = composition,
            _toNumber = toNumber,
            _updateDuration = duration,
            _changeDuration = duration,
            _absoluteStartTime = start,
            _absoluteUpdateStartTime = start,
            _absoluteEndTime = start + duration,
        };
        TweenList.AddChild(parent, tween);
        if (composition != Composition.Overlap)
            Composer.ComposeTween(tween, Composer.GetTweenSiblings(target, property, Presto.Engine));
        return tween;
    }

    [Fact]
    public void ReplacedTweensAreSortedByAbsoluteStartTime()
    {
        var target = CreateTarget();
        var first = AddTween(CreateAnimation(), target, "x", 0, 10);
        var last = AddTween(CreateAnimation(), target, "x", 40, 10);
        var middle = AddTween(CreateAnimation(), target, "x", 20, 10);

        var siblings = Composer.GetTweenSiblings(target, "x", Presto.Engine);
        Assert.Same(first, siblings._head);
        Assert.Same(middle, first._nextRep);
        Assert.Same(last, middle._nextRep);
        Assert.Same(last, siblings._tail);
    }

    [Fact]
    public void OverriddenTweensAreSkippedWhenInsertingASibling()
    {
        var target = CreateTarget();
        var overridden = AddTween(CreateAnimation(), target, "x", 0, 10);
        Composer.OverrideTween(overridden);

        var added = AddTween(CreateAnimation(), target, "x", 40, 10);

        var siblings = Composer.GetTweenSiblings(target, "x", Presto.Engine);
        Assert.Same(added, siblings._head);
        Assert.Same(overridden, added._nextRep);
        Assert.Null(added._prevRep);
    }

    [Fact]
    public void OverlappedSiblingIsTruncatedToTheNewTweenStart()
    {
        var target = CreateTarget();
        var animation = CreateAnimation();
        var truncated = AddTween(animation, target, "x", 0, 100);
        AddTween(animation, target, "y", 0, 100);

        AddTween(CreateAnimation(), target, "x", 40, 100);

        Assert.Equal(40, truncated._changeDuration);
        Assert.Equal(40, truncated._currentTime);
        Assert.True(truncated._isOverlapped);
        Assert.False(truncated._isOverridden);
    }

    [Fact]
    public void OverlappedSiblingIsOverriddenWhenTruncatedToNothing()
    {
        var target = CreateTarget();
        var animation = CreateAnimation();
        var overridden = AddTween(animation, target, "x", 0, 100);
        AddTween(animation, target, "y", 0, 100);

        AddTween(CreateAnimation(), target, "x", 0, 100);

        Assert.True(overridden._isOverlapped);
        Assert.True(overridden._isOverridden);
        Assert.Equal(Constants.MinValue, overridden._changeDuration);
        Assert.Equal(Constants.MinValue, overridden._currentTime);
    }

    [Fact]
    public void PreviousAnimationIsCanceledOnlyOnceAllItsTweensAreOverlapped()
    {
        var target = CreateTarget();
        var animation = CreateAnimation(autoplay: true);
        AddTween(animation, target, "x", 0, 100);
        AddTween(animation, target, "y", 0, 100);

        var replacement = CreateAnimation();
        AddTween(replacement, target, "x", 40, 100);

        var overlapped = 0;
        TweenList.ForEachChildren(animation, tween =>
        {
            if (tween._isOverlapped)
                overlapped++;
        });
        Assert.Equal(1, overlapped);
        Assert.False(animation._canceled);
        Assert.False(animation.Paused);

        AddTween(replacement, target, "y", 40, 100);

        Assert.True(animation._canceled);
        Assert.True(animation.Paused);
    }

    [Fact]
    public void LoopedPreviousAnimationIsOverriddenWithItsKeyframeChain()
    {
        var target = CreateTarget();
        var looping = CreateAnimation(50, loop: 1);
        var firstKeyframe = AddTween(looping, target, "x", 0, 25);
        var secondKeyframe = AddTween(looping, target, "x", 25, 25);

        Assert.False(firstKeyframe._isOverlapped);

        AddTween(CreateAnimation(), target, "x", 60, 20);

        Assert.True(firstKeyframe._isOverridden);
        Assert.True(secondKeyframe._isOverridden);
        Assert.True(looping._canceled);
    }

    [Fact]
    public void DistinctAnimationsWithSameIdOverrideLoopedSiblings()
    {
        var target = new StyleTarget();
        var first = Presto.Animate(target, new()
        {
            Id = "shared",
            ["X"] = new TweenParams[]
            {
                new() { To = 50, Duration = 25 },
                new() { To = 100, Duration = 25 },
            },
            Loop = 1,
        });
        var firstKeyframe = TestHelpers.GetTweenAtIndex(first, 0)!;
        var secondKeyframe = TestHelpers.GetTweenAtIndex(first, 1)!;

        Frames.Advance(60, 10);

        var second = Presto.Animate(target, new()
        {
            Id = "shared",
            ["X"] = 200,
            Duration = 20,
        });

        Assert.Equal(first.Id, second.Id);
        Assert.True(firstKeyframe._isOverridden);
        Assert.True(secondKeyframe._isOverridden);
        Assert.True(first.Canceled);
        Assert.False(second.Canceled);
    }

    [Fact]
    public void AdditiveTweensShareOneLookupTweenPerProperty()
    {
        var target = CreateTarget();
        var first = AddTween(CreateAnimation(), target, "x", 0, 100, Composition.Additive, toNumber: 100);

        var siblings = Composer.GetTweenSiblings(target, "x", Presto.Engine.Additive);
        var lookupTween = siblings._head;
        Assert.NotNull(lookupTween);
        Assert.NotSame(first, lookupTween);
        Assert.Equal(100, lookupTween._fromNumber);
        Assert.Equal(-100, first._fromNumber);
        Assert.Equal(0, first._toNumber);
        Assert.Same(first, siblings._tail);
        TweenList.CheckIntact(siblings);
        TweenList.CheckIntact(Presto.Engine.Additive.Animation!);

        var second = AddTween(CreateAnimation(), target, "x", 0, 100, Composition.Additive, toNumber: 50);
        AddTween(CreateAnimation(), target, "y", 0, 100, Composition.Additive, toNumber: 25);
        var ySiblings = Composer.GetTweenSiblings(target, "y", Presto.Engine.Additive);

        Assert.Same(lookupTween, siblings._head);
        Assert.Equal(50, lookupTween._fromNumber);
        Assert.Equal(50, second._fromNumber);
        Assert.Equal(0, second._toNumber);
        Assert.Same(second, siblings._tail);
        Assert.Null(lookupTween._prevAdd);
        Assert.Same(first, lookupTween._nextAdd);
        TweenList.CheckIntact(siblings);
        TweenList.CheckIntact(ySiblings);
        TweenList.CheckIntact(Presto.Engine.Additive.Animation!);
    }

    [Fact]
    public void AdditiveUpdateSumsTheAdditiveTweensIntoTheLookupTween()
    {
        var target = CreateTarget();
        var first = AddTween(CreateAnimation(), target, "x", 0, 100, Composition.Additive, toNumber: 100);
        var second = AddTween(CreateAnimation(), target, "x", 0, 100, Composition.Additive, toNumber: 50);
        first._number = 10;
        second._number = 5;

        Presto.Engine.Additive.Update();

        var lookupTween = Composer.GetTweenSiblings(target, "x", Presto.Engine.Additive)._head!;
        Assert.Equal(lookupTween._fromNumber + 15, lookupTween._toNumber);
    }

    [Fact]
    public void SeekingAPausedAdditiveAnimationWritesTheSumWithoutAnEngineUpdate()
    {
        var target = new StyleTarget();
        var animation = Presto.Animate(target, new()
        {
            ["X"] = 100,
            Duration = 100,
            Ease = "linear",
            Composition = Composition.Additive,
            Autoplay = false,
        });

        animation.Seek(50);
        Assert.Equal(50, target.X, 6);

        animation.Seek(20);
        Assert.Equal(20, target.X, 6);
    }

    [Fact]
    public void SeekingACanceledAdditiveAnimationRecomposesItFromItsOwnValues()
    {
        var target = new StyleTarget();
        var animation = Presto.Animate(target, new()
        {
            ["X"] = new TweenParams[] { new() { To = 200 }, new() { To = 0 } },
            Duration = 200,
            Ease = "linear",
            Composition = Composition.Additive,
            Autoplay = false,
        });
        animation.Seek(50);

        animation.Cancel();
        animation.Seek(50);
        Assert.Equal(100, target.X, 6);

        animation.Seek(150);
        Assert.Equal(100, target.X, 6);
    }

    [Fact]
    public void SeekingACanceledAdditiveColorAnimationSumsTheKeyframeThatHasNotRenderedAtItsFrom()
    {
        var target = new StyleTarget();
        var animation = Presto.Animate(target, new()
        {
            ["BackgroundColor"] = new TweenParams[] { new() { To = "rgb(155,255,255)" }, new() { To = "rgb(55,255,255)" } },
            Duration = 200,
            Ease = "linear",
            Composition = Composition.Additive,
            Autoplay = false,
        });
        animation.Seek(50);
        var firstPlay = target.BackgroundColor;

        animation.Cancel();
        animation.Seek(50);
        Assert.Equal(firstPlay, target.BackgroundColor);
    }

    [Theory]
    [InlineData("BackgroundColor", "rgb(155,200,255)", "rgb(55,100,255)")]
    [InlineData("TranslateX", "10px 20px", "30px 5px")]
    public void AdditiveColorAndComplexSumsAreTheBasePlusTheDeltasOnEveryFrame(string property, string firstTo, string secondTo)
    {
        var target = new StyleTarget { TranslateX = "0px 0px" };
        var first = Presto.Animate(target, new() { [property] = firstTo, Duration = 400, Loop = true, Alternate = true, Composition = Composition.Additive })._headTween!;
        var second = Presto.Animate(target, new() { [property] = secondTo, Duration = 300, Loop = true, Composition = Composition.Additive })._headTween!;
        var lookupTween = Composer.GetTweenSiblings(target, first.Property, Presto.Engine.Additive)._head!;
        var from = Helpers.CloneNumbers(lookupTween._fromNumbers);

        for (var frame = 0; frame < 60; frame++)
        {
            Frames.Advance(16);
            for (var i = 0; i < from.Length; i++)
            {
                Assert.Equal(from[i] + second._numbers[i] + first._numbers[i], lookupTween._toNumbers[i]);
            }
        }

        Assert.Equal(from, lookupTween._fromNumbers);
        Assert.All(first._toNumbers, to => Assert.Equal(0, to));
    }

    [Fact]
    public void RemoveTweenSiblingsDropsTheLookupTweenWithTheLastAdditiveTween()
    {
        var target = CreateTarget();
        var first = AddTween(CreateAnimation(), target, "x", 0, 100, Composition.Additive, toNumber: 100);
        var second = AddTween(CreateAnimation(), target, "x", 0, 100, Composition.Additive, toNumber: 50);
        var siblings = Composer.GetTweenSiblings(target, "x", Presto.Engine.Additive);
        var lookupTween = siblings._head!;

        Composer.RemoveTweenSiblings(first);

        Assert.Same(lookupTween, siblings._head);
        Assert.Same(second, siblings._tail);

        Composer.RemoveTweenSiblings(second);

        Assert.Null(siblings._head);
        Assert.Null(siblings._tail);
        Assert.NotSame(siblings, Composer.GetTweenSiblings(target, "x", Presto.Engine.Additive));

        var stillOwnedByTheAdditiveAnimation = false;
        TweenList.ForEachChildren(Presto.Engine.Additive.Animation!, tween => stillOwnedByTheAdditiveAnimation |= ReferenceEquals(tween, lookupTween));
        Assert.False(stillOwnedByTheAdditiveAnimation);
    }

    [Fact]
    public void CancelRemovesTweenSiblingsAndSeekReAddsThem()
    {
        var target = CreateTarget();
        var animation = CreateAnimation();
        AddTween(animation, target, "x", 0, 50);
        AddTween(animation, target, "y", 0, 50);
        var later = AddTween(CreateAnimation(), target, "x", 10, 50);

        Assert.Equal(2, TestHelpers.GetTweenCount(animation));
        var tween = TestHelpers.GetTweenAtIndex(animation, 0)!;
        Assert.Same(later, tween._nextRep);

        animation.Cancel();

        Assert.True(animation._canceled);
        Assert.True(animation.Paused);
        Assert.Null(tween._nextRep);
        Assert.Null(later._prevRep);
        Assert.Same(later, Composer.GetTweenSiblings(target, "x", Presto.Engine)._head);

        animation.Seek(0);

        Assert.False(animation._canceled);
        Assert.Same(later, tween._nextRep);
        Assert.Same(tween, Composer.GetTweenSiblings(target, "x", Presto.Engine)._head);
    }

    [Fact]
    public void SetAndAnimationsOfAThousandTargetsDefaultToOverlap()
    {
        static StyleTarget[] Targets(int count) => Enumerable.Range(0, count).Select(_ => new StyleTarget()).ToArray();

        var set = Presto.Set(new StyleTarget(), new() { ["X"] = 1 });
        var thousand = Presto.Animate(Targets(1000), new() { ["X"] = 1, Autoplay = false });
        var fewer = Presto.Animate(Targets(999), new() { ["X"] = 1, Autoplay = false });
        var chosen = Presto.Animate(Targets(1000), new() { ["X"] = 1, Composition = Composition.Replace, Autoplay = false });

        Assert.Equal(Composition.Overlap, set._headTween!._composition);
        Assert.Equal(Composition.Overlap, thousand._headTween!._composition);
        Assert.Equal(Composition.Replace, fewer._headTween!._composition);
        Assert.Equal(Composition.Replace, chosen._headTween!._composition);
    }

    [Theory]
    [InlineData(999, null)]
    [InlineData(1000, null)]
    [InlineData(2, Composition.Overlap)]
    public void AKeyframeWaitsForItsOwnStartHoweverManyTargetsThereAre(int count, Composition? composition)
    {
        var targets = Enumerable.Range(0, count).Select(_ => new StyleTarget()).ToArray();
        var animation = Presto.Animate(targets, new()
        {
            ["X"] = TweenValue.Keyframes(0, -6, 4),
            Duration = 300,
            Delay = new FunctionValue((_, i, _) => i == 0 ? 0 : 500),
            Ease = "linear",
            Composition = composition,
        });

        Frames.Advance(50, 10);

        Assert.NotEqual(0, targets[0].X);
        Assert.Equal(0, targets[^1].X);

        foreach (var (time, expected) in new[] { (800d, 4d), (575, -3), (100, 0), (725, -1), (575, -3), (0, 0) })
        {
            animation.Seek(time);
            Assert.Equal(expected, targets[^1].X, 1e-6);
        }
    }

    [Fact]
    public void SeekingBackIntoTheGapBeforeADelayedOverlapKeyframeHoldsTheEarlierOne()
    {
        var target = new StyleTarget();
        var animation = Presto.Animate(target, new()
        {
            ["X"] = new TweenParams[] { new() { To = 10, Duration = 100 }, new() { From = 50, To = 60, Delay = 100, Duration = 100 } },
            Ease = "linear",
            Composition = Composition.Overlap,
            Autoplay = false,
        });

        foreach (var (time, expected) in new[] { (50d, 5d), (150, 10), (250, 55), (150, 10), (50, 5) })
        {
            animation.Seek(time);
            Assert.Equal(expected, target.X, 1e-6);
        }
    }

    [Fact]
    public void TheAdditivePassOverwritesAReplaceTweenWritingTheSameFrame()
    {
        var target = new StyleTarget();
        var replace = Presto.Animate(target, new() { ["X"] = 1000, Duration = 200, Ease = "linear" });
        Presto.Animate(target, new() { ["X"] = 100, Duration = 100, Ease = "linear", Composition = Composition.Additive });

        Frames.Advance(50, 10);

        Assert.False(replace.Canceled);
        Assert.InRange(target.X, 30, 70);

        Frames.Advance(100, 10);

        Assert.InRange(target.X, 600, 900);
    }

    [Fact]
    public void AZeroDurationAdditiveSetWritesItsValueBeforeItDetaches()
    {
        var target = new StyleTarget();

        var set = Presto.Set(target, new() { ["X"] = 100, Composition = Composition.Additive });

        Assert.Equal(100, target.X);
        Assert.True(set.Canceled);
        Assert.Empty(Presto.Engine.Additive.Lookups);

        Presto.Animate(target, new() { ["X"] = 250, Duration = 0, Composition = Composition.Additive });
        Assert.Equal(250, target.X);
    }

    [Fact]
    public void AnAdditiveTweenOverridesTheReplaceSiblingsAtOrAfterItsStart()
    {
        var target = CreateTarget();
        var firstAnimation = CreateAnimation();
        var first = AddTween(firstAnimation, target, "x", 0, 1000);
        AddTween(firstAnimation, target, "y", 0, 1000);
        var later = AddTween(CreateAnimation(), target, "x", 500, 200);
        Assert.False(later._isOverridden);

        Presto.Animate(target, new() { ["x"] = 10, Duration = 100, Delay = 100, Composition = Composition.Additive, Autoplay = false });

        Assert.True(later._isOverridden);
        Assert.False(first._isOverridden);
    }

    private static Animation PausedAdditive(StyleTarget target, double to = 100)
    {
        var animation = Presto.Animate(target, new() { ["X"] = to, Duration = 200, Ease = "linear", Composition = Composition.Additive, Autoplay = false });
        animation.Seek(100);
        return animation;
    }

    private static bool InAdditiveAnimation(Tween lookupTween)
    {
        for (var tween = Presto.Engine.Additive.Animation!._headTween; tween != null; tween = tween._next)
        {
            if (tween == lookupTween)
                return true;
        }
        return false;
    }

    [Fact]
    public void ParkingAPausedAdditiveAnimationTakesItsTargetsOutOfTheRenderedLookups()
    {
        var target = new StyleTarget();
        var animation = PausedAdditive(target);
        var additive = Presto.Engine.Additive;
        var lookupTween = Composer.GetTweenSiblings(target, "X", additive)._head!;

        additive.Park(animation);

        Assert.False(additive.Lookups.ContainsKey(target));
        Assert.True(additive.Parked.TryGetValue(target, out _));
        Assert.False(InAdditiveAnimation(lookupTween));
        target.X = -1;
        additive.Update();
        Assert.Equal(-1, target.X);
    }

    [Fact]
    public void UnparkingRestoresTheEntryAndResumeContinuesFromTheSameProgress()
    {
        var target = new StyleTarget();
        var animation = PausedAdditive(target);
        var additive = Presto.Engine.Additive;
        additive.Park(animation);
        target.X = -1;

        additive.Unpark(animation);

        Assert.True(additive.Lookups.TryGetValue(target, out var properties));
        Assert.False(additive.Parked.TryGetValue(target, out _));
        Assert.True(InAdditiveAnimation(properties["X"]._head!));
        additive.Update();
        Assert.Equal(50, target.X, 6);

        animation.Resume();
        Frames.Advance(50, 10);
        Assert.InRange(target.X, 60, 90);
    }

    [Fact]
    public void ComposingAnAdditiveTweenOnAParkedTargetUnparksItAndSums()
    {
        var target = new StyleTarget();
        var first = PausedAdditive(target);
        var additive = Presto.Engine.Additive;
        additive.Park(first);

        var second = Presto.Animate(target, new() { ["X"] = 50, Duration = 100, Ease = "linear", Composition = Composition.Additive, Autoplay = false });

        Assert.True(additive.Lookups.TryGetValue(target, out var properties));
        Assert.False(additive.Parked.TryGetValue(target, out _));
        var siblings = properties["X"];
        Assert.True(InAdditiveAnimation(siblings._head!));
        Assert.Same(second._headTween, siblings._tail);
        Assert.Same(first._headTween, second._headTween!._prevAdd);
        second.Seek(100);
        Assert.Equal(siblings._head!._fromNumber + first._headTween!._number, target.X, 6);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancelingOrRevertingAParkedAnimationRemovesItsTweensInPlace(bool revert)
    {
        var target = new StyleTarget();
        var first = PausedAdditive(target);
        var second = PausedAdditive(target, 50);
        var additive = Presto.Engine.Additive;
        additive.Park(first);
        Assert.True(additive.Parked.TryGetValue(target, out var properties));
        var siblings = properties["X"];

        if (revert)
            first.Revert();
        else
            first.Cancel();

        Assert.True(additive.Parked.TryGetValue(target, out _));
        Assert.Same(second._headTween, siblings._tail);
        Assert.Same(siblings._head, second._headTween!._prevAdd);
        TweenList.CheckIntact(siblings);

        if (revert)
            second.Revert();
        else
            second.Cancel();

        Assert.False(additive.Parked.TryGetValue(target, out _));
        Assert.False(additive.Lookups.ContainsKey(target));
        Assert.Null(siblings._head);
        TweenList.CheckIntact(siblings);
        TweenList.CheckIntact(additive.Animation!);
    }

    [Fact]
    public void ATimerCompletedWhileParkedWritesItsFinalSumAsItsTweensDetach()
    {
        var target = new StyleTarget();
        var animation = PausedAdditive(target);
        var additive = Presto.Engine.Additive;
        additive.Park(animation);

        animation.Complete();

        Assert.Equal(100, target.X, 6);
        Assert.False(additive.Parked.TryGetValue(target, out _));
        Assert.False(additive.Lookups.ContainsKey(target));
    }

    [Fact]
    public void AnEntryWithATweenOfAPlayingRootIsNotParked()
    {
        var target = new StyleTarget();
        var paused = PausedAdditive(target);
        Presto.Animate(target, new() { ["X"] = 50, Duration = 200, Composition = Composition.Additive });
        var additive = Presto.Engine.Additive;

        additive.Park(paused);

        Assert.True(additive.Lookups.ContainsKey(target));
        Assert.False(additive.Parked.TryGetValue(target, out _));
    }

    private static Animation PausedOffset(StyleTarget target, TweenValue amount, double duration = 100) =>
        Presto.Animate(target, new() { ["X"] = amount, Duration = duration, Ease = "linear", Composition = Composition.Offset, Autoplay = false });

    private static Tween AdditiveLookup(object target, string property = "X") => Composer.GetTweenSiblings(target, property, Presto.Engine.Additive)._head!;

    [Fact]
    public void AnOffsetAddsItsAmountWithoutMovingTheBase()
    {
        var target = new StyleTarget();
        var move = Presto.Animate(target, new() { ["X"] = 100, Duration = 200, Ease = "linear", Composition = Composition.Additive, Autoplay = false });
        var offset = PausedOffset(target, -20);
        var lookupTween = AdditiveLookup(target);

        Assert.Equal(100, lookupTween._fromNumber);
        Assert.Equal(0, offset._headTween!._fromNumber);
        Assert.Equal(-20, offset._headTween._toNumber);

        move.Seek(100);
        offset.Seek(50);

        Assert.Equal(40, target.X, 6);
        Assert.Equal(100, lookupTween._fromNumber);
    }

    [Fact]
    public void AnOffsetKeyframeHopLandsWhereItStarted()
    {
        var target = new StyleTarget { X = 30 };
        var hop = PausedOffset(target, new TweenParams[] { new() { To = -24 }, new() { To = 0 } }, duration: 200);

        hop.Seek(50);
        Assert.Equal(18, target.X, 6);
        hop.Seek(100);
        Assert.Equal(6, target.X, 6);
        hop.Seek(150);
        Assert.Equal(18, target.X, 6);
        hop.Seek(200);
        Assert.Equal(30, target.X, 6);

        var shaken = new StyleTarget { X = 30 };
        var shake = PausedOffset(shaken, new TweenParams[] { new() { To = 8 }, new() { To = -8 }, new() { To = "+=8" } }, duration: 300);
        shake.Seek(200);
        Assert.Equal(22, shaken.X, 6);
        shake.Seek(300);
        Assert.Equal(30, shaken.X, 6);
    }

    [Fact]
    public void ARetargetDuringAnOffsetEndsWithTheAmountOnTop()
    {
        var target = new StyleTarget();
        Presto.Animate(target, new() { ["X"] = 100, Duration = 200, Ease = "linear", Composition = Composition.Additive });
        Presto.Animate(target, new() { ["X"] = -14, Duration = 400, Ease = "linear", Composition = Composition.Offset });
        Frames.Advance(100, 16);

        Presto.Animate(target, new() { ["X"] = 200, Duration = 200, Ease = "linear", Composition = Composition.Additive });
        RunUntil(() => Presto.Engine._head == null);

        Assert.Equal(186, target.X, 6);
    }

    [Fact]
    public void AnOffsetAloneTakesThePropertysValueAsItsBase()
    {
        var target = new StyleTarget { X = 50 };
        var offset = PausedOffset(target, 10);

        Assert.Equal(50, AdditiveLookup(target)._fromNumber);
        offset.Seek(50);
        Assert.Equal(55, target.X, 6);
    }

    [Fact]
    public void ACompletedOffsetLeavesItsAmountInTheBase()
    {
        var target = new StyleTarget();
        Presto.Animate(target, new() { ["X"] = 100, Duration = 1000, Ease = "linear", Composition = Composition.Additive });
        var offset = Presto.Animate(target, new() { ["X"] = 10, Duration = 100, Composition = Composition.Offset });
        var lookupTween = AdditiveLookup(target);

        Frames.Advance(200, 16);

        Assert.True(offset.Canceled);
        Assert.Equal(110, lookupTween._fromNumber);
        RunUntil(() => Presto.Engine._head == null);
        Assert.Equal(110, target.X, 6);
    }

    [Fact]
    public void ACanceledOffsetStaysWhereItStands()
    {
        var target = new StyleTarget();
        var move = Presto.Animate(target, new() { ["X"] = 100, Duration = 1000, Ease = "linear", Composition = Composition.Additive, Autoplay = false });
        var offset = PausedOffset(target, 20);
        move.Seek(500);
        offset.Seek(50);

        offset.Cancel();
        Presto.Engine.Additive.Update();

        Assert.Equal(60, target.X, 6);
        move.Seek(1000);
        Assert.Equal(110, target.X, 6);
    }

    [Fact]
    public void SeekingACompletedOffsetBackDoesNotCountItTwice()
    {
        var target = new StyleTarget();
        Presto.Animate(target, new() { ["X"] = 100, Duration = 1000, Ease = "linear", Composition = Composition.Additive, Autoplay = false });
        var offset = PausedOffset(target, 20);
        var lookupTween = AdditiveLookup(target);
        offset.Complete();
        Assert.Equal(120, lookupTween._fromNumber);

        offset.Seek(50);

        Assert.Equal(100, lookupTween._fromNumber);
        Assert.Equal(10, target.X, 6);
    }

    [Fact]
    public void RevertingAnOffsetLeavesNoAmount()
    {
        var target = new StyleTarget { X = 30 };
        var move = Presto.Animate(target, new() { ["X"] = 100, Duration = 1000, Ease = "linear", Composition = Composition.Additive, Autoplay = false });
        var offset = PausedOffset(target, 20);
        var lone = new StyleTarget { X = 30 };
        var loneOffset = PausedOffset(lone, 20);
        offset.Seek(50);
        loneOffset.Seek(50);

        offset.Revert();
        loneOffset.Revert();

        Assert.Equal(100, AdditiveLookup(target)._fromNumber);
        move.Seek(500);
        Assert.Equal(65, target.X, 6);
        Assert.Equal(30, lone.X);
    }

    [Theory]
    [InlineData("wiggle(2)", Composition.Offset)]
    [InlineData("wiggle(2)", Composition.Additive)]
    [InlineData("slowMo(.7, .7, true)", Composition.Offset)]
    [InlineData("slowMo(.7, .7, true)", Composition.Additive)]
    public void AnOffsetWithAnEaseThatEndsAtZeroMovesAndReturns(string ease, Composition composition)
    {
        var target = new StyleTarget { X = 30 };
        var animation = Presto.Animate(target, new()
        {
            ["X"] = composition == Composition.Offset ? 20 : 50,
            Duration = 100,
            Ease = ease,
            Composition = composition,
            Autoplay = false,
        });
        var tween = animation._headTween!;

        foreach (var time in new[] { 10d, 15, 40, 60, 85 })
        {
            animation.Seek(time);
            Assert.NotEqual(30, target.X, 1d);
            Assert.Equal(30 + 20 * tween._ease(time / 100), target.X, 9);
        }
        animation.Seek(100);
        Assert.Equal(30, target.X, 9);
    }

    [Theory]
    [InlineData(Composition.Offset, 10, 33)]
    [InlineData(Composition.Additive, 40.5, 38)]
    public void AnAdditiveTweensModifierAppliesOnceToItsOwnDelta(Composition composition, double to, double midway)
    {
        var target = new StyleTarget { X = 30.5 };
        var animation = Presto.Animate(target, new()
        {
            ["X"] = to,
            Duration = 100,
            Ease = "linear",
            Modifier = v => v / 2,
            Composition = composition,
            Autoplay = false,
        });

        animation.Seek(50);

        Assert.Equal(midway, target.X, 9);
    }

    [Fact]
    public void AnAdditiveSpringCompletesOnceWhenItSettles()
    {
        var completions = 0;
        var target = new StyleTarget();
        var spring = new Spring(bounce: .3, duration: 300, onComplete: _ => completions++);
        Presto.Animate(target, new() { ["X"] = 100, Ease = spring, Composition = Composition.Additive });

        Frames.Advance(200, 10);
        Assert.Equal(0, completions);

        RunUntil(() => Presto.Engine._head == null);
        Assert.Equal(1, completions);
        Assert.Equal(100, target.X, 9);
    }

    [Fact]
    public void ATextModifierFormatsTheAdditiveSum()
    {
        var target = new Dictionary<string, object?> { ["Score"] = 10d };
        var count = Presto.Animate(target, new()
        {
            ["Score"] = new TweenParams { To = 20, TextModifier = v => $"{v} pts" },
            Duration = 100,
            Ease = "linear",
            Composition = Composition.Additive,
            Autoplay = false,
        });
        var bonus = Presto.Animate(target, new() { ["Score"] = 4, Duration = 100, Ease = "linear", Composition = Composition.Offset, Autoplay = false });

        count.Seek(50);
        Assert.Equal("15 pts", target["Score"]);
        bonus.Seek(100);
        Assert.Equal("19 pts", target["Score"]);
    }
    [Theory]
    [InlineData("BackgroundColor", "rgb(100,100,100)", "rgba(50,20,10,0)", new double[] { 150, 120, 110, 1 })]
    [InlineData("TranslateX", "10px 20px", "5px -5px", new double[] { 15, 15 })]
    public void OffsetColorAndComplexAmountsAddChannelByChannel(string property, string from, string amount, double[] expected)
    {
        var target = new StyleTarget();
        Presto.Set(target, new() { [property] = from });
        var offset = Presto.Animate(target, new() { [property] = amount, Duration = 100, Ease = "linear", Composition = Composition.Offset, Autoplay = false });
        var tween = offset._headTween!;
        var lookupTween = AdditiveLookup(target, tween.Property);

        Assert.All(tween._fromNumbers, number => Assert.Equal(0, number));
        offset.Seek(50);
        for (var i = 0; i < expected.Length; i++)
            Assert.Equal(lookupTween._fromNumbers[i] + tween._numbers[i], lookupTween._toNumbers[i]);
        offset.Seek(100);
        Assert.Equal(expected, lookupTween._toNumbers);
    }

    [Fact]
    public void AnOffsetOverridesTheReplaceSiblingsAtOrAfterItsStart()
    {
        var target = CreateTarget();
        var firstAnimation = CreateAnimation();
        var first = AddTween(firstAnimation, target, "x", 0, 1000);
        AddTween(firstAnimation, target, "y", 0, 1000);
        var later = AddTween(CreateAnimation(), target, "x", 500, 200);

        Presto.Animate(target, new() { ["x"] = 10, Duration = 100, Delay = 100, Composition = Composition.Offset, Autoplay = false });

        Assert.True(later._isOverridden);
        Assert.False(first._isOverridden);
    }

    [Fact]
    public void ParkingAPausedOffsetAnimationTakesItsTargetOutOfTheRenderedLookups()
    {
        var target = new StyleTarget();
        var animation = PausedOffset(target, 100, duration: 200);
        animation.Seek(100);
        var additive = Presto.Engine.Additive;
        var lookupTween = AdditiveLookup(target);

        additive.Park(animation);

        Assert.False(additive.Lookups.ContainsKey(target));
        Assert.True(additive.Parked.TryGetValue(target, out _));
        Assert.False(InAdditiveAnimation(lookupTween));

        additive.Unpark(animation);

        Assert.True(additive.Lookups.ContainsKey(target));
        Assert.True(InAdditiveAnimation(lookupTween));
    }

    private static TweenValue Lights(double mode, params double[] slots) => TweenValue.Of(new Strip(mode, slots));

    private static double[] Channels(StripTarget target) => [target.Lights.Mode, .. target.Lights.Slots];

    private static Animation PausedStrip(StripTarget target, TweenValue lights, Composition composition, double duration = 100) =>
        Presto.Animate(target, new() { ["Lights"] = lights, Duration = duration, Ease = "linear", Composition = composition, Autoplay = false });

    private static void WithStripCodec(Action test, IValueCodec? codec = null)
    {
        Presto.Codecs[typeof(Strip)] = codec ?? new StripCodec();
        try
        {
            test();
        }
        finally
        {
            Presto.Codecs.Remove(typeof(Strip));
        }
    }

    [Fact]
    public void AReshapedOffsetAddsItsAmountToEverySlotAndKeepsTheBasesMode() => WithStripCodec(() =>
    {
        var target = new StripTarget { Lights = new Strip(3, 10, 20, 30) };
        var glow = PausedStrip(target, Lights(9, 5), Composition.Offset);
        var lookupTween = AdditiveLookup(target, glow._headTween!.Property);

        glow.Seek(50);
        Assert.Equal([3, 12.5, 22.5, 32.5], Channels(target));
        glow.Seek(100);
        Assert.Equal([3, 15, 25, 35], Channels(target));
        Assert.Equal(ValueKind.Complex, lookupTween._valueType);
        Assert.Equal(5, lookupTween._strings.Length);
        Assert.Equal([0, 5, 5, 5], glow._headTween._toNumbers);
    });

    [Fact]
    public void AReshapedOffsetKeyframeEndingAtZeroReturnsExactlyToTheBase() => WithStripCodec(() =>
    {
        var target = new StripTarget { Lights = new Strip(3, 10, 20, 30) };
        var pulse = PausedStrip(target, new TweenParams[] { new() { To = Lights(9, 6) }, new() { To = Lights(9, 2) }, new() { To = Lights(9, 0) } }, Composition.Offset, duration: 300);

        pulse.Seek(100);
        Assert.Equal([3, 16, 26, 36], Channels(target));
        pulse.Seek(200);
        Assert.Equal([3, 12, 22, 32], Channels(target));
        pulse.Seek(300);
        Assert.Equal([3, 10, 20, 30], Channels(target));
    });

    [Fact]
    public void AnAdditiveTweenSumsIntoAGroupADifferentlyShapedOffsetCreated() => WithStripCodec(() =>
    {
        var target = new StripTarget { Lights = new Strip(3, 10, 20, 30) };
        var glow = PausedStrip(target, Lights(9, 5), Composition.Offset);
        var move = PausedStrip(target, new TweenValue[] { Lights(3, 0), Lights(3, 100) }, Composition.Additive);

        glow.Seek(100);
        Assert.Equal([3, 15, 25, 35], Channels(target));
        move.Seek(100);
        Assert.Equal([3, 105, 105, 105], Channels(target));
    });

    [Fact]
    public void AnAmountWithMoreSlotsGrowsTheBaseAndTheLiveSiblingsFollow() => WithStripCodec(() =>
    {
        var target = new StripTarget { Lights = new Strip(3, 10) };
        var glow = PausedStrip(target, Lights(9, 4), Composition.Offset);
        glow.Seek(50);
        Assert.Equal([3, 12], Channels(target));

        var sparkle = PausedStrip(target, Lights(7, 1, 2, 3), Composition.Offset);
        var lookupTween = AdditiveLookup(target, glow._headTween!.Property);
        Presto.Engine.Additive.Update();

        Assert.Equal([3, 10, 10, 10], lookupTween._fromNumbers);
        Assert.Equal(4, lookupTween._toNumbers.Length);
        Assert.Equal([0, 4, 4, 4], glow._headTween._toNumbers);
        Assert.Equal([0, 4, 4, 4], glow._headTween._ownToNumbers!);
        Assert.Equal([3, 12, 12, 12], Channels(target));
        sparkle.Seek(100);
        Assert.Equal([3, 13, 14, 15], Channels(target));
        glow.Seek(100);
        Assert.Equal([3, 15, 16, 17], Channels(target));
    });

    [Fact]
    public void SeekingBackAnOffsetWhoseBaseGrewSinceItLeftTakesItsAmountFromEverySlotOnce() => WithStripCodec(() =>
    {
        var target = new StripTarget { Lights = new Strip(3, 10) };
        PausedStrip(target, Lights(9, 0), Composition.Offset, duration: 1000);
        var glow = PausedStrip(target, Lights(9, 4), Composition.Offset);
        var lookupTween = AdditiveLookup(target, glow._headTween!.Property);

        glow.Complete();
        PausedStrip(target, Lights(7, 1, 2, 3), Composition.Offset);
        Assert.Equal([3, 14, 14, 14], lookupTween._fromNumbers);

        glow.Seek(50);
        Assert.Equal([3, 10, 10, 10], lookupTween._fromNumbers);
        Assert.Equal([3, 12, 12, 12], Channels(target));
    });

    [Fact]
    public void ARetargetDuringAReshapedOffsetEndsWithTheAmountOnTop() => WithStripCodec(() =>
    {
        var target = new StripTarget { Lights = new Strip(3, 10, 20, 30) };
        Presto.Animate(target, new() { ["Lights"] = Lights(9, 5), Duration = 400, Ease = "linear", Composition = Composition.Offset });
        Frames.Advance(100, 16);

        Presto.Animate(target, new() { ["Lights"] = Lights(3, 100, 200, 300), Duration = 200, Ease = "linear", Composition = Composition.Additive });
        RunUntil(() => Presto.Engine._head == null);

        Assert.Equal([3, 105, 205, 305], Channels(target));
    });

    [Fact]
    public void CompletingSeekingBackAndCancelingAReshapedOffsetKeepItsAmountOnce() => WithStripCodec(() =>
    {
        var target = new StripTarget { Lights = new Strip(3, 10, 20, 30) };
        var move = PausedStrip(target, Lights(3, 100, 200, 300), Composition.Additive, duration: 1000);
        var glow = PausedStrip(target, Lights(9, 20), Composition.Offset);
        var lookupTween = AdditiveLookup(target, glow._headTween!.Property);

        glow.Complete();
        Assert.Equal([3, 120, 220, 320], lookupTween._fromNumbers);

        glow.Seek(50);
        Assert.Equal([3, 100, 200, 300], lookupTween._fromNumbers);
        Assert.Equal([3, 20, 30, 40], Channels(target));

        glow.Cancel();
        Presto.Engine.Additive.Update();
        Assert.Equal([3, 20, 30, 40], Channels(target));
        move.Seek(1000);
        Assert.Equal([3, 110, 210, 310], Channels(target));
    });

    [Fact]
    public void WithoutTheReshapeHookAnAmountAddsToTheBasesFirstChannelsAndIsCutToItsLength()
    {
        WithStripCodec(() =>
        {
            var target = new StripTarget { Lights = new Strip(3, 10, 20, 30) };
            PausedStrip(target, Lights(9, 5), Composition.Offset).Seek(100);
            Assert.Equal([12, 15, 20, 30], Channels(target));
        }, new PlainStripCodec());

        WithStripCodec(() =>
        {
            var target = new StripTarget { Lights = new Strip(3, 10) };
            PausedStrip(target, Lights(9, 1, 2, 3), Composition.Offset).Seek(100);
            Assert.Equal([12, 11], Channels(target));
        }, new PlainStripCodec());
    }

    [Fact]
    public async Task AParkedTargetIsCollectableOnceNothingHoldsItsAnimation()
    {
        var target = ParkPausedAdditive();
        Frames.Advance(50, 10);

        for (var i = 0; i < 20 && target.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.False(target.IsAlive);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference ParkPausedAdditive()
    {
        var target = new StyleTarget();
        var animation = Presto.Animate(target, new() { ["X"] = 100, Duration = 200, Composition = Composition.Additive, Loop = true });
        animation.Pause();
        Presto.Engine.Additive.Park(animation);
        return new WeakReference(target);
    }

    private sealed class PlainStripCodec : IValueCodec
    {
        private readonly StripCodec _codec = new();

        public bool TryDecode(object value, DecomposedValue into) => _codec.TryDecode(value, into);

        public object Encode(double number, Tween tween) => _codec.Encode(number, tween);
    }

    [Fact]
    public void AResumedAnimationGivesWayToANewerReplace()
    {
        var target = new StyleTarget();
        var first = Presto.Animate(target, new() { ["X"] = 100, Duration = 500, Ease = "linear" });
        Frames.Advance(100, 10);
        first.Cancel();
        first.Resume();
        Frames.Advance(50, 10);

        var second = Presto.Animate(target, new() { ["X"] = -100, Duration = 100, Composition = Composition.Replace });

        Assert.True(first.Canceled);
        RunUntil(() => second.Completed);
        Frames.Advance(600, 10);
        Assert.Equal(-100, target.X);
    }

    [Theory]
    [InlineData("engine speed", "one property", true)]
    [InlineData("engine speed", "one property", false)]
    [InlineData("engine speed", "keyframes", true)]
    [InlineData("engine speed", "keyframes", false)]
    [InlineData("engine speed", "loop", true)]
    [InlineData("engine speed", "loop", false)]
    [InlineData("engine speed", "another property", true)]
    [InlineData("engine speed", "another property", false)]
    [InlineData("own speed", "one property", true)]
    [InlineData("own speed", "one property", false)]
    [InlineData("own speed", "keyframes", true)]
    [InlineData("own speed", "keyframes", false)]
    [InlineData("own speed", "loop", true)]
    [InlineData("own speed", "loop", false)]
    [InlineData("own speed", "another property", true)]
    [InlineData("own speed", "another property", false)]
    [InlineData("paused", "one property", true)]
    [InlineData("paused", "one property", false)]
    [InlineData("paused", "keyframes", true)]
    [InlineData("paused", "keyframes", false)]
    [InlineData("paused", "loop", true)]
    [InlineData("paused", "loop", false)]
    [InlineData("paused", "another property", true)]
    [InlineData("paused", "another property", false)]
    [InlineData("seeked back", "one property", true)]
    [InlineData("seeked back", "one property", false)]
    [InlineData("seeked back", "keyframes", true)]
    [InlineData("seeked back", "keyframes", false)]
    [InlineData("seeked back", "loop", true)]
    [InlineData("seeked back", "loop", false)]
    [InlineData("seeked back", "another property", true)]
    [InlineData("seeked back", "another property", false)]
    [InlineData("reversed", "one property", true)]
    [InlineData("reversed", "one property", false)]
    [InlineData("reversed", "keyframes", true)]
    [InlineData("reversed", "keyframes", false)]
    [InlineData("reversed", "loop", true)]
    [InlineData("reversed", "loop", false)]
    [InlineData("reversed", "another property", true)]
    [InlineData("reversed", "another property", false)]
    public void AnAnimationBehindItsAbsoluteTimesGivesWayWhole(string late, string kind, bool canceled)
    {
        var target = new StyleTarget();
        Presto.Engine.Speed = late == "engine speed" ? .1 : 1;
        try
        {
            var older = Presto.Animate(target, kind switch
            {
                "keyframes" => new() { ["X"] = new TweenValue[] { 100, 0, 100 }, Duration = 600, Ease = "linear" },
                "loop" => new() { ["X"] = 100, Duration = 600, Loop = 1 },
                "another property" => new() { ["X"] = 100, ["Y"] = new TweenParams { To = 100, Duration = 5000 }, Duration = 600 },
                _ => new() { ["X"] = 100, Duration = 600 },
            });
            if (late == "own speed")
                older.Speed = .1;
            Frames.Advance(480, 16);
            if (late == "paused")
            {
                older.Pause();
                Frames.Advance(960, 16);
                older.Resume();
            }
            else if (late == "seeked back")
            {
                older.Seek(50);
            }
            else if (late != "reversed")
            {
                Frames.Advance(960, 16);
            }
            else
            {
                older.Reverse();
                Frames.Advance(64, 16);
            }
            var stood = target.X;

            var newer = Presto.Animate(target, new() { ["X"] = -50, Duration = canceled ? 600 : 48, Ease = "linear" });

            Assert.Equal(stood, TestHelpers.GetTweenAtIndex(newer, 0)!._fromNumber, 6);
            Assert.Equal(kind != "another property", older.Canceled);
            Frames.Advance(48, 16);
            if (canceled)
                newer.Cancel();
            else
                RunUntil(() => newer.Completed);
            var end = target.X;
            Frames.Advance(20000, 16);
            Assert.Equal(end, target.X);
            Assert.True(canceled || end == -50);
            Assert.Equal(kind == "another property" && late != "reversed", target.Y > 0);
        }
        finally
        {
            Presto.Engine.Speed = 1;
        }
    }

    [Theory]
    [InlineData(10, false, false)]
    [InlineData(10, false, true)]
    [InlineData(10, true, false)]
    [InlineData(10, true, true)]
    [InlineData(28, false, false)]
    [InlineData(28, false, true)]
    [InlineData(28, true, false)]
    [InlineData(28, true, true)]
    [InlineData(50, false, false)]
    [InlineData(50, false, true)]
    [InlineData(50, true, false)]
    [InlineData(50, true, true)]
    public void ALoopingTimelineGivesAReplacedPropertyUpForTheIterationsToCome(int frames, bool alternate, bool canceled)
    {
        var target = new StyleTarget();
        var other = new StyleTarget();
        var timeline = Presto.CreateTimeline(new() { Loop = LoopCount.Infinite, Alternate = alternate })
            .Add(target, new() { ["X"] = 100, Duration = 300 })
            .Add(other, new() { ["X"] = 100, Duration = 300 });
        Frames.Advance(frames * 16, 16);

        var newer = Presto.Animate(target, new() { ["X"] = -50, Duration = canceled ? 600 : 48 });
        Frames.Advance(48, 16);
        if (canceled)
            newer.Cancel();
        else
            RunUntil(() => newer.Completed);
        var end = target.X;
        var moved = new HashSet<double>();
        for (var i = 0; i < 200; i++)
        {
            Frames.Advance(16);
            moved.Add(other.X);
            Assert.Equal(end, target.X);
        }

        Assert.True(canceled || end == -50);
        Assert.False(timeline.Canceled);
        Assert.True(moved.Count > 10);
    }

    [Fact]
    public void ALoopingTimelineIsCanceledOnceEveryChildIsReplaced()
    {
        var target = new StyleTarget();
        var timeline = Presto.CreateTimeline(new() { Loop = 5 })
            .Add(target, new() { ["X"] = 100, Duration = 300 })
            .Add(target, new() { ["Y"] = 100, Duration = 300 });
        Frames.Advance(480, 16);

        Presto.Animate(target, new() { ["X"] = -50, Duration = 48 });
        Assert.False(timeline.Canceled);
        Presto.Animate(target, new() { ["Y"] = -50, Duration = 48 });
        Assert.True(timeline.Canceled);

        Frames.Advance(5000, 16);
        Assert.Equal((-50, -50), (target.X, target.Y));
    }

    [Fact]
    public void ATimelinePlayingBackwardsGivesWayWithTheChildrenItHasCompleted()
    {
        var target = new StyleTarget();
        var timeline = Presto.CreateTimeline()
            .Add(target, new() { ["X"] = 100, Duration = 600 })
            .Add(target, new() { ["X"] = 40, Duration = 600 });
        Frames.Advance(832, 16);
        timeline.Reverse();
        Frames.Advance(64, 16);

        var newer = Presto.Animate(target, new() { ["X"] = -50, Duration = 48 });
        RunUntil(() => newer.Completed);
        Frames.Advance(5000, 16);

        Assert.True(timeline.Canceled);
        Assert.Equal(-50, target.X);
    }

    [Fact]
    public void AnAnimationBehindItsAbsoluteTimesPlaysOnUntilAWaitingOneStarts()
    {
        var target = new StyleTarget();
        var older = Presto.Animate(target, new() { ["X"] = 100, Duration = 600, Ease = "linear" });
        older.Speed = .1;
        Frames.Advance(640, 16);
        var newer = Presto.Animate(target, new() { ["X"] = -50, Duration = 48, Delay = 320, ImmediateRender = false });
        Frames.Advance(160, 16);
        Assert.False(older.Canceled);

        RunUntil(() => newer.Completed);
        Frames.Advance(10000, 16);

        Assert.True(older.Canceled);
        Assert.Equal(-50, target.X);
    }
    [Theory]
    [InlineData(false, false, Composition.Replace)]
    [InlineData(true, false, Composition.Replace)]
    [InlineData(false, true, Composition.Replace)]
    [InlineData(true, true, Composition.Replace)]
    [InlineData(false, true, Composition.Additive)]
    [InlineData(false, true, Composition.Offset)]
    public void ANewRootAnimationOverridesADelayedOne(bool withEarlier, bool keyframes, Composition composition)
    {
        var target = new StyleTarget();
        if (withEarlier)
            Presto.Animate(target, new() { ["X"] = 10, ["Y"] = 10, Duration = 2000 });
        var paused = 0;
        var completed = false;
        var delayed = Presto.Animate(target, new()
        {
            ["X"] = keyframes ? new TweenParams[] { new() { To = 100 }, new() { To = 200, Delay = 50 } } : 100,
            Duration = 200,
            Delay = 500,
            OnPause = _ => paused++,
            OnComplete = _ => completed = true,
        });
        Frames.Advance(100, 10);

        var newer = Presto.Animate(target, new() { ["X"] = -50, Duration = 100, Composition = composition });

        Assert.True(delayed.Canceled);
        Assert.Equal(1, paused);
        RunUntil(() => newer.Completed);
        var end = target.X;
        Frames.Advance(1000, 10);
        Assert.Equal(end, target.X);
        Assert.False(completed);
    }

    [Fact]
    public void ADelayedAnimationWithAnotherPropertyKeepsIt()
    {
        var target = new StyleTarget();
        var delayed = Presto.Animate(target, new() { ["X"] = 100, ["Y"] = 100, Duration = 200, Delay = 500 });
        Frames.Advance(100, 10);

        Presto.Animate(target, new() { ["X"] = -50, Duration = 100 });

        Assert.False(delayed.Canceled);
        RunUntil(() => delayed.Completed);
        Assert.True(delayed.Completed);
        Assert.Equal(-50, target.X);
        Assert.Equal(100, target.Y);
    }

    [Fact]
    public void ANewRootAnimationCancelsATimelineOnlyOnceAllItsLaterChildrenAreOverridden()
    {
        var target = new StyleTarget();
        var tl = Presto.CreateTimeline()
            .Add(target, new() { ["X"] = 100, Duration = 100 }, 500)
            .Add(target, new() { ["Y"] = 100, Duration = 100 }, 500);
        Frames.Advance(100, 10);

        Presto.Animate(target, new() { ["X"] = -50, Duration = 100 });
        Assert.False(tl.Canceled);

        Presto.Animate(target, new() { ["Y"] = -50, Duration = 100 });
        Assert.True(tl.Canceled);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAnimationNeverOverridesItsOwnKeyframes(bool withEarlier)
    {
        var target = new StyleTarget();
        if (withEarlier)
            Presto.Animate(target, new() { ["X"] = 10, ["Y"] = 10, Duration = 2000 });
        Frames.Advance(100, 10);

        var animation = Presto.Animate(target, new()
        {
            ["X"] = new TweenParams[] { new() { To = 100, Duration = 100, Delay = 100 }, new() { To = 50, Duration = 50, Delay = -150 } },
        });

        Assert.False(animation.Canceled);
        Assert.False(TestHelpers.GetTweenAtIndex(animation, 0)!.IsOverridden);
        Assert.False(TestHelpers.GetTweenAtIndex(animation, 1)!.IsOverridden);
    }

    [Fact]
    public void ARevivedAnimationLeavesANewerDelayedOneAlone()
    {
        var target = new StyleTarget();
        var older = Presto.Animate(target, new() { ["X"] = 100, Duration = 50 });
        RunUntil(() => older.Completed);
        Frames.Advance(100, 10);
        var newer = Presto.Animate(target, new() { ["X"] = -50, Duration = 100, Delay = 500 });

        older.Restart();

        Assert.False(newer.Canceled);
        RunUntil(() => newer.Completed);
        Assert.Equal(-50, target.X);
    }
}
