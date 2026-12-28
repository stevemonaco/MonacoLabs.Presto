// A cancelable token takes ThenOrCancel down another path; these tests cover the one without.
#pragma warning disable xUnit1051

namespace MonacoLabs.Presto.Tests;

/// <summary>Port of anime.js promises.test.js plus the C# awaitable.</summary>
public sealed class PromisesTests : EngineTestBase
{
    [Fact]
    public async Task ThenOnTimer()
    {
        var callbacks = 0;
        double? currentTimeInCallback = null;
        var task = Presto.CreateTimer(new() { Duration = 30 }).Then(self =>
        {
            callbacks++;
            currentTimeInCallback = self.CurrentTime;
        });
        Assert.False(task.IsCompleted);

        RunUntil(() => task.IsCompleted);
        var timer = await task;

        Assert.Equal(30, timer.CurrentTime);
        Assert.Equal(30, currentTimeInCallback);
        Assert.Equal(1, callbacks);
    }

    [Fact]
    public async Task ThenOnAnimation()
    {
        double? currentTimeInCallback = null;
        var animation = Presto.Animate(new StyleTarget(), new() { ["Y"] = 100, Duration = 30 });
        var task = animation.Then(self => currentTimeInCallback = self.CurrentTime);

        RunUntil(() => currentTimeInCallback != null);

        Assert.Same(animation, await task);
        Assert.Equal(30, currentTimeInCallback);
    }

    [Fact]
    public async Task ThenOnTimeline()
    {
        var target = new StyleTarget();
        double? currentTimeInCallback = null;
        var tl = Presto.CreateTimeline(new())
            .Add(target, new() { ["X"] = 100, Duration = 15 })
            .Add(target, new() { ["Y"] = 100, Duration = 15 });
        var task = tl.Then(self => currentTimeInCallback = self.CurrentTime);

        RunUntil(() => task.IsCompleted);

        Assert.Same(tl, await task);
        Assert.Equal(30, currentTimeInCallback);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    [InlineData(40)]
    public async Task AZeroDurationTimelineChildResolvesItsWaits(double position)
    {
        var log = new List<string>();
        var tl = Presto.CreateTimeline(new())
            .Add(new StyleTarget(), new() { ["X"] = 100, Duration = 40 }, 0)
            .Add(new StyleTarget(), new() { ["Y"] = 100, Duration = 0, OnComplete = _ => log.Add("complete") }, position);
        var child = tl._tail!;
        var then = child.Then(_ => log.Add("then"));
        var orCancel = child.ThenOrCancel();
        Assert.False(then.IsCompleted);

        RunUntil(() => log.Count > 0);

        Assert.Equal(["complete", "then"], log);
        var limit = TimeSpan.FromSeconds(5);
        Assert.Same(child, await then.WaitAsync(limit));
        Assert.Same(child, await orCancel.WaitAsync(limit));
        RunUntil(() => tl.Completed);
        Assert.Equal(["complete", "then"], log);
    }

    [Fact]
    public async Task AZeroDurationChildCompletedByABackwardsLoopResolvesItsWaits()
    {
        var completions = 0;
        var tl = Presto.CreateTimeline(new() { Loop = 1, Reversed = true })
            .Add(new StyleTarget(), new() { ["X"] = 100, Duration = 40 }, 0)
            .Add(new TimerParams { Duration = 0, OnComplete = _ => completions++ }, 40);
        var child = tl._tail!;
        var then = child.Then();
        var orCancel = child.ThenOrCancel();

        RunUntil(() => completions > 0);

        Assert.Equal(1, tl._currentIteration);
        var limit = TimeSpan.FromSeconds(5);
        Assert.Same(child, await then.WaitAsync(limit));
        Assert.Same(child, await orCancel.WaitAsync(limit));
    }
    [Fact]
    public async Task AwaitAnAnimation()
    {
        static async Task<Animation> Await(Animation animation) => await animation;

        var animation = Presto.Animate(new StyleTarget(), new() { ["Y"] = 100, Duration = 30 });
        var pending = Await(animation);
        Assert.False(pending.IsCompleted);

        RunUntil(() => animation.Completed);

        Assert.Same(animation, await pending);
        Assert.Equal(30, animation.CurrentTime);
    }

    [Fact]
    public async Task ThenOnAnAlreadyCompletedTimerResolvesImmediately()
    {
        var timer = Presto.CreateTimer(new() { Duration = 30 });
        RunUntil(() => timer.Completed);
        var called = false;

        var task = timer.Then(_ => called = true);

        Assert.True(called);
        Assert.True(task.IsCompletedSuccessfully);
        Assert.Same(timer, await task);
    }

    [Fact]
    public async Task AwaitATimer()
    {
        static async Task<Timer> Await(Timer timer) => await timer;

        var timer = Presto.CreateTimer(new() { Duration = 30 });
        var pending = Await(timer);
        Assert.False(pending.IsCompleted);

        RunUntil(() => timer.Completed);

        Assert.Same(timer, await pending);
        Assert.Equal(30, timer.CurrentTime);
    }

    [Fact]
    public async Task ARestartedTimerResolvesANewThen()
    {
        var timer = Presto.CreateTimer(new() { Duration = 30 });
        var first = timer.Then();
        RunUntil(() => first.IsCompleted);

        _ = timer.Restart();
        var second = timer.Then();
        Assert.NotSame(first, second);
        Assert.False(second.IsCompleted);

        RunUntil(() => second.IsCompleted);

        Assert.Same(timer, await second);
        Assert.Equal(30, timer.CurrentTime);
    }

    [Fact]
    public void AThrowingThenCallbackStillCompletesTheTask()
    {
        var timer = Presto.CreateTimer(new() { Duration = 30 });
        var task = timer.Then(_ => throw new InvalidOperationException("callback"));

        Assert.Throws<InvalidOperationException>(() => RunUntil(() => timer.Completed));

        Assert.True(task.IsCompletedSuccessfully);
    }

    [Fact]
    public void CancelRevertAndAMutedCompleteLeaveAPendingThenIncomplete()
    {
        var canceled = Presto.Animate(new StyleTarget(), new() { ["Y"] = 100, Duration = 30 });
        var reverted = Presto.Animate(new StyleTarget(), new() { ["Y"] = 100, Duration = 30 });
        var completed = Presto.Animate(new StyleTarget(), new() { ["Y"] = 100, Duration = 30 });
        var tasks = new[] { canceled.Then(), reverted.Then(), completed.Then() };

        canceled.Cancel();
        reverted.Revert();
        completed.Complete(muteCallbacks: true);
        RunUntil(() => false, max: 100);

        Assert.All(tasks, task => Assert.False(task.IsCompleted));
    }

    [Fact]
    public void AnAnimationReplacedByCompositionLeavesItsThenIncomplete()
    {
        var target = new StyleTarget();
        var first = Presto.Animate(target, new() { ["Y"] = 100, Duration = 30 });
        var task = first.Then();
        Frames.Advance(16);

        var second = Presto.Animate(target, new() { ["Y"] = 0, Duration = 30 });
        RunUntil(() => second.Completed);

        Assert.True(first.Canceled);
        Assert.False(task.IsCompleted);
    }

    [Fact]
    public async Task ThenOrCancelCompletesWhenTheTimerCompletes()
    {
        var timer = Presto.CreateTimer(new() { Duration = 30 });
        var animation = Presto.Animate(new StyleTarget(), new() { ["Y"] = 100, Duration = 30 });
        var timerTask = timer.ThenOrCancel();
        var animationTask = animation.ThenOrCancel();

        _ = timer.Pause();
        RunUntil(() => animation.Completed);
        Assert.False(timerTask.IsCompleted);
        _ = timer.Resume();
        RunUntil(() => timer.Completed);

        Assert.Same(timer, await timerTask);
        Assert.Same(animation, await animationTask);
    }

    [Theory]
    [InlineData("revert")]
    [InlineData("cancel")]
    [InlineData("replace")]
    [InlineData("throw")]
    public async Task ThenOrCancelCompletesWhateverOnCompleteDoesToTheTimer(string how)
    {
        var target = new StyleTarget();
        void End(Timer self)
        {
            _ = how switch
            {
                "revert" => self.Revert(),
                "cancel" => self.Cancel(),
                "replace" => Presto.Animate(target, new() { ["Y"] = 0, Duration = 30 }),
                _ => throw new InvalidOperationException("callback"),
            };
        }
        var animation = Presto.Animate(target, new() { ["Y"] = 100, Duration = 30, OnComplete = End });
        var timeline = Presto.CreateTimeline(new() { OnComplete = End }).Add(new StyleTarget(), new() { ["X"] = 100, Duration = 60 });
        var animationTask = animation.ThenOrCancel();
        var timelineTask = timeline.ThenOrCancel();

        for (var frame = 0; frame < 10; frame++)
        {
            var thrown = Record.Exception(() => Frames.Advance(16));
            Assert.True(thrown == null || how == "throw", thrown?.ToString());
        }

        var limit = TimeSpan.FromSeconds(5);
        Assert.Same(animation, await animationTask.WaitAsync(limit));
        Assert.Same(timeline, await timelineTask.WaitAsync(limit));
    }

    [Fact]
    public async Task ThenOrCancelAfterARestartInOnCompleteWaitsForTheNextRun()
    {
        var runs = 0;
        Task<Timer>? next = null;
        var timer = Presto.CreateTimer(new()
        {
            Duration = 30,
            OnComplete = self =>
            {
                if (++runs == 1)
                    next = self.Restart().ThenOrCancel();
            },
        });
        var first = timer.ThenOrCancel();

        RunUntil(() => runs == 1);

        Assert.Same(timer, await first);
        Assert.False(next!.IsCompleted);
        RunUntil(() => runs == 2);
        Assert.Same(timer, await next);
    }
    [Fact]
    public async Task ThenOrCancelIsCanceledByCancelRevertAndAMutedComplete()
    {
        var canceled = Presto.Animate(new StyleTarget(), new() { ["Y"] = 100, Duration = 30 });
        var reverted = Presto.Animate(new StyleTarget(), new() { ["Y"] = 100, Duration = 30 });
        var completed = Presto.Animate(new StyleTarget(), new() { ["Y"] = 100, Duration = 30 });
        var tasks = new[] { canceled.ThenOrCancel(), reverted.ThenOrCancel(), completed.ThenOrCancel() };

        _ = canceled.Cancel();
        _ = reverted.Revert();
        _ = completed.Complete(muteCallbacks: true);

        foreach (var task in tasks)
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
    }

    [Fact]
    public async Task ThenOrCancelIsCanceledWhenCompositionReplacesTheAnimation()
    {
        var target = new StyleTarget();
        var first = Presto.Animate(target, new() { ["Y"] = 100, Duration = 30 });
        var task = first.ThenOrCancel();
        Frames.Advance(16);

        _ = Presto.Animate(target, new() { ["Y"] = 0, Duration = 30 });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
    }

    [Fact]
    public async Task ThenOrCancelIsCanceledWhenTheParentTimelineIsReverted()
    {
        var tl = Presto.CreateTimeline(new()).Add(new StyleTarget(), new() { ["X"] = 100, Duration = 30 });
        Timer? child = null;
        foreach (var c in tl.Children)
            child = c;
        var task = child!.ThenOrCancel();
        Frames.Advance(16);

        _ = tl.Revert();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
    }

    [Fact]
    public async Task ThenOrCancelOnACompletedOrCanceledTimerReturnsAtOnce()
    {
        var completed = Presto.CreateTimer(new() { Duration = 30 });
        RunUntil(() => completed.Completed);
        var canceled = Presto.CreateTimer(new() { Duration = 30 }).Cancel();

        var completedTask = completed.ThenOrCancel();
        var canceledTask = canceled.ThenOrCancel();

        Assert.True(completedTask.IsCompletedSuccessfully);
        Assert.Same(completed, await completedTask);
        Assert.True(canceledTask.IsCanceled);
    }

    [Fact]
    public async Task TheTokenCancelsTheWaitButNotTheTimer()
    {
        var timer = Presto.CreateTimer(new() { Duration = 100 });
        using var source = new CancellationTokenSource();
        var task = timer.ThenOrCancel(source.Token);
        var untokened = timer.ThenOrCancel();
        Frames.Advance(16);

        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.False(timer.Paused);
        RunUntil(() => timer.Completed);
        Assert.Same(timer, await untokened);
    }

    [Fact]
    public async Task ARevivedTimerKeepsItsCanceledTaskAndGivesANewOne()
    {
        var timer = Presto.CreateTimer(new() { Duration = 30 });
        var first = timer.ThenOrCancel();
        _ = timer.Cancel();

        _ = timer.Restart();
        var second = timer.ThenOrCancel();
        RunUntil(() => timer.Completed);

        Assert.True(first.IsCanceled);
        Assert.Same(timer, await second);
    }

    [Fact]
    public async Task ThenOrCancelResumesOutsideTheTick()
    {
        var tickThread = Environment.CurrentManagedThreadId;
        var ticking = false;
        var completing = Presto.CreateTimer(new() { Duration = 30 });
        var canceling = Presto.CreateTimer(new() { Duration = 100, OnUpdate = self => self.Cancel() });
        var resumedInTick = new bool[2];
        var continuations = new[]
        {
            completing.ThenOrCancel().ContinueWith(_ => resumedInTick[0] = ticking && Environment.CurrentManagedThreadId == tickThread, TaskContinuationOptions.ExecuteSynchronously),
            canceling.ThenOrCancel().ContinueWith(_ => resumedInTick[1] = ticking && Environment.CurrentManagedThreadId == tickThread, TaskContinuationOptions.ExecuteSynchronously),
        };

        while (!completing.Completed)
        {
            ticking = true;
            Frames.Advance(16);
            ticking = false;
        }
        await Task.WhenAll(continuations);

        Assert.True(canceling.Canceled);
        Assert.Equal([false, false], resumedInTick);
    }

    /// <summary>Real time rather than the manual clock: the default pump ticks the engine on the test thread through its SynchronizationContext and resolves the awaitable.</summary>
    [Fact]
    public void ThenResolvesOnTheDefaultFramePump()
    {
        using var context = new PumpingSynchronizationContext();
        Presto.Engine.FrameSource = new StopwatchFrameSource();
        var timer = Presto.CreateTimer(new() { Duration = 30 });
        Timer? resolved = null;
        var task = timer.Then(self => resolved = self);

        context.RunUntil(() => task.IsCompleted, TimeSpan.FromSeconds(5));

        Assert.True(task.IsCompletedSuccessfully);
        Assert.Same(timer, resolved);
        Assert.Equal(30, timer.CurrentTime);
        Assert.True(timer.Completed);
    }

    [Fact]
    public void ThenCallbacksRunAfterOnComplete()
    {
        var log = new List<string>();
        var timer = Presto.CreateTimer(new() { Duration = 30, OnComplete = _ => log.Add("complete") });
        timer.Then(_ => log.Add("then"));

        RunUntil(() => timer.Completed);

        Assert.Equal(["complete", "then"], log);
    }

    [Fact]
    public void SeveralThenCallsShareOneTaskAndRunEveryCallbackInOrder()
    {
        var log = new List<string>();
        var timer = Presto.CreateTimer(new() { Duration = 30 });

        var first = timer.Then(_ => log.Add("first"));
        var second = timer.Then(_ => log.Add("second"));
        RunUntil(() => timer.Completed);

        Assert.Same(first, second);
        Assert.True(first.IsCompleted);
        Assert.Equal(["first", "second"], log);
    }

    [Fact]
    public void ThenContinuationsNeverRunInsideTheTick()
    {
        var timer = Presto.CreateTimer(new() { Duration = 30 });
        var testThread = Environment.CurrentManagedThreadId;
        int? continuationThread = null;
        using var ran = new ManualResetEventSlim();
        _ = timer.Then().ContinueWith(_ =>
        {
            continuationThread = Environment.CurrentManagedThreadId;
            ran.Set();
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

        RunUntil(() => timer.Completed);

        Assert.True(ran.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.NotEqual(testThread, continuationThread);
    }
}
