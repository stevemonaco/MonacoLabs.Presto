using System.Runtime.CompilerServices;

namespace MonacoLabs.Presto.Tests;

/// <summary>Port of anime.js leaks.test.js: the engine holds no tickable once everything it ran has completed.</summary>
public sealed class LeaksTests : EngineTestBase
{
    [Fact]
    public void EngineShouldNotContainAnyActiveTickable()
    {
        var target = new StyleTarget();
        Presto.Animate(target, new() { ["X"] = 100, Duration = 20 });
        Presto.Animate(target, new() { ["Opacity"] = TweenValue.FromTo(0, 1), Duration = 30, Delay = 10 });
        Presto.Set(target, new() { ["Y"] = 50 });
        Presto.CreateTimer(new() { Duration = 15 });
        var last = Presto.CreateTimer(new() { Duration = 40 });

        RunUntil(() => last.Completed);
        Frames.Advance(48, 16);

        Assert.Null(Presto.Engine._tail);
        Assert.False(Presto.Engine._hasChildren);
    }

    /// <summary>The additive lookups hold a paused animation's target strongly; the animation itself lists it in <see cref="Animation.Targets"/>.</summary>
    [Fact]
    public void TheEngineLetsGoOfTheTargetsRemovedFromAPausedAnimation()
    {
        var target = RemoveFromAPausedAnimation();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(target.IsAlive);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference RemoveFromAPausedAnimation()
    {
        var target = new StyleTarget();
        var animation = Presto.Animate(target, new() { ["X"] = 100, Duration = 1000, Composition = Composition.Additive });
        Frames.Advance(100, 10);
        animation.Pause();
        Frames.Advance(16);
        Presto.Remove(target);
        return new WeakReference(target);
    }
}
