using MonacoLabs.Presto.Core;

namespace MonacoLabs.Presto.Tests;

/// <summary>Repeat cancels and removals of additive animations keep every tween list intact (PLAN Phase 51, a deviation from upstream).</summary>
public sealed class TweenListIntegrityTests : EngineTestBase
{
    private static Animation Additive(StyleTarget target, double to) =>
        Presto.Animate(target, new() { ["X"] = to, Duration = 100, Composition = Composition.Additive });

    private static void AssertAllIntact(StyleTarget target, params Timer[] animations)
    {
        var additive = Presto.Engine.Additive;
        if (additive.Lookups.TryGetValue(target, out var properties))
        {
            foreach (var siblings in properties.Values)
                TweenList.CheckIntact(siblings);
        }
        if (additive.Animation is { } additiveAnimation)
            TweenList.CheckIntact(additiveAnimation);
        foreach (var animation in animations)
            TweenList.CheckIntact(animation);
    }

    [Fact]
    public void CancelingAnAdditiveAnimationTwiceKeepsTheListsIntactForTheNextOne()
    {
        var target = new StyleTarget();
        var first = Additive(target, 100);
        var second = Additive(target, 50);

        first.Cancel();
        first.Cancel();
        var third = Additive(target, 25);

        AssertAllIntact(target, first, second, third);
        Assert.Same(second._headTween, third._headTween!._prevAdd);
    }

    [Fact]
    public void CancelingAnOffsetAnimationTwiceKeepsTheListsIntact()
    {
        var target = new StyleTarget();
        var first = Presto.Animate(target, new() { ["X"] = 10, Duration = 100, Composition = Composition.Offset });
        var second = Additive(target, 50);
        Frames.Advance(50);

        first.Cancel();
        var lookupTween = Presto.Engine.Additive.Lookups[target]["X"]._head!;
        var leftBase = lookupTween._fromNumber;
        first.Cancel();

        Assert.Equal(leftBase, lookupTween._fromNumber);
        var third = Additive(target, 25);
        AssertAllIntact(target, first, second, third);
        Assert.Same(second._headTween, third._headTween!._prevAdd);
    }

    [Fact]
    public void RemovingATargetAfterRepeatedCancelsEmptiesTheLists()
    {
        var target = new StyleTarget();
        var first = Additive(target, 100);
        var second = Additive(target, 50);

        first.Cancel();
        first.Cancel();
        second.Cancel();
        var third = Additive(target, 25);
        Presto.Remove(target);

        AssertAllIntact(target, first, second, third);
        Assert.False(Presto.Engine.Additive.Lookups.ContainsKey(target));
        Assert.Null(Presto.Engine.Additive.Animation!._headTween);
        Assert.Null(third._headTween);
    }

    [Fact]
    public void CancelingACompletedAdditiveAnimationKeepsTheListsIntact()
    {
        var target = new StyleTarget();
        var first = Additive(target, 100);
        var second = Additive(target, 50);

        first.Complete();
        first.Cancel();
        var third = Additive(target, 25);

        AssertAllIntact(target, first, second, third);
        Assert.Same(second._headTween, third._headTween!._prevAdd);
    }

    [Fact]
    public void AnimatingAdditivelyAndCancelingTwentyThousandTargetsStaysFast()
    {
        var targets = new StyleTarget[20_000];
        for (var i = 0; i < targets.Length; i++)
            targets[i] = new StyleTarget();
        var clock = System.Diagnostics.Stopwatch.StartNew();

        Presto.Animate(targets, new() { ["X"] = 100, Duration = 100, Composition = Composition.Additive }).Cancel();

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(1), $"took {clock.Elapsed.TotalMilliseconds:0} ms");
    }
}
