using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Core;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// <see cref="CompositorAnimation.MoveToUIThread"/> and <see cref="CompositorAnimation.MoveToCompositor"/>: a running animation changes
/// threads without a jump, keeping its timing, callbacks and handle, and <see cref="ThreadChoice.Combine"/> tells which have to.
/// </summary>
public sealed class ThreadMoveTests : CompositorTestBase
{
    private static AnimationParams Slide(double duration = 320) => new() { ["X"] = TweenValue.FromTo(-60, 0), ["Scale"] = TweenValue.FromTo(.5, 1), Duration = duration, Ease = "linear" };

    private static CompositorAnimation Start(Visual card, AnimationParams parameters) => PrestoAvalonia.RunOnCompositor(card, parameters);

    /// <summary>
    /// Asserts that <paramref name="parameters"/> started on the compositor and moved to the UI thread before frame <paramref name="moveAt"/> is
    /// drawn as on the UI thread throughout, with <paramref name="act"/> controlling both alike.
    /// </summary>
    private void AssertMovesUnseen(AnimationParams parameters, int moveAt, int frames = 40, Action<ThreadedAnimation, int>? act = null)
    {
        ThreadedAnimation? animation = null;
        AssertDrawsAsTheUIThread(frames, (card, frame) =>
        {
            if (frame == 0)
            {
                // The third of three, so a stagger has an offset to keep.
                object[] all = [new Border(), new Border(), card];
                animation = PrestoAvalonia.GetThread(card) == AnimationThread.UIThread
                    ? new(new Animation(card, parameters, null, 0, index: 2, allTargets: all).Init() as Animation, null)
                    : new(null, PrestoAvalonia.RunOnCompositor(card, parameters, 2, all, Presto.Build(), null));
                if (moveAt > 0)
                    Commit(card);
            }
            if (frame == moveAt && animation!.Compositor is { } compositor)
            {
                compositor.MoveToUIThread();
                Assert.Empty(Holders(card));
            }
            act?.Invoke(animation!, frame);
        });
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(16)]
    [InlineData(36)]
    public void AStaggeredArrivalMovesUnseenBeforeItsCommitInItsDelayMidwayAndDone(int moveAt) =>
        AssertMovesUnseen(Slide() with { Delay = Presto.Stagger(64) }, moveAt);

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(16)]
    [InlineData(36)]
    public void AnAnimationThatWaitsForItsDelayMovesUnseen(int moveAt) =>
        AssertMovesUnseen(Slide() with { Delay = Presto.Stagger(64), ImmediateRender = false }, moveAt);

    [AvaloniaFact]
    public void AMovedLoopThatStillWaitsReturnsToTheCompositorWaiting()
    {
        var bar = ShowBar();
        var loop = Start(bar, new() { ["X"] = TweenValue.FromTo(20, 30), Duration = 160, Delay = 320, Loop = true, Ease = "linear", ImmediateRender = false });
        Play(80);
        loop.MoveToUIThread();
        Play(80);
        loop.MoveToCompositor();
        Play(80);
        Assert.Equal(30, Box(bar).Left);

        Play(160);

        Assert.InRange(Box(bar).Left, 50, 60);
    }

    [AvaloniaFact]
    public void AnUnseededGatherGoesOnFromTheValuesItDrew()
    {
        TweenValue[]? from = null;
        var moved = PlayCard(AnimationThread.PreferCompositor, 30, (card, frame) =>
        {
            if (frame == 0)
            {
                Start(card, Recipes.Gather(distance: 40, duration: 320, ease: "linear").Resolve());
                Tick();
                var mirror = MirrorOf(card);
                from = [mirror.X, mirror.Y, mirror.Rotate];
            }
            if (frame == 10)
                Assert.Single(Holders(card)).MoveToUIThread();
        });

        AssertDrawnAlike(PlayCard(AnimationThread.UIThread, 30, (card, frame) =>
        {
            if (frame > 0)
                return;
            Presto.Animate(card, Recipes.Gather(duration: 320, ease: "linear").X(from: from![0]).Y(from: from[1]).Rotate(from: from[2]).Resolve());
            Commit(card);
        }), moved);
    }

    [AvaloniaFact]
    public void ASpringGoesOnAlongItsCurve() => AssertMovesUnseen(Slide() with { Ease = new Spring(bounce: .6, duration: 300) }, moveAt: 8, frames: 60);

    [AvaloniaFact]
    public void AnAlternatingLoopKeepsItsPhaseAndDirection() =>
        AssertMovesUnseen(Slide(160) with { Loop = true, Alternate = true, LoopDelay = 32, PlaybackRate = 1.5 }, moveAt: 14, frames: 50);

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARecolorMovesUnseen(bool gradient)
    {
        IBrush to = gradient
            ? new LinearGradientBrush { GradientStops = { new(Colors.Lime, 0), new(Colors.Blue, 1) } }
            : Brushes.Blue;
        AssertMovesUnseen(new() { ["Background"] = TweenValue.Of(to), Duration = 320, Ease = "linear" }, moveAt: 10, frames: 30);
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(26)]
    public void AScrimMovesUnseen(int moveAt) =>
        AssertMovesUnseen(new() { ["Scrim"] = TweenValue.FromTo(.1, .9), Duration = 320, Ease = "linear" }, moveAt, frames: 30);

    [AvaloniaFact]
    public void AMovedScrimLoopReturnsToTheCompositorOnOneOverlay()
    {
        var bar = ShowBar();
        var loop = Start(bar, new() { ["Scrim"] = TweenValue.FromTo(.2, .8), Duration = 160, Loop = true, Alternate = true, Ease = "linear" });
        Play(80);

        loop.MoveToUIThread();
        Play(40);
        Assert.Null(CompositorRegistry.Holder(bar, CompositorTrackKind.Scrim));
        Assert.InRange(Center(bar).R, 45, 210);

        loop.MoveToCompositor();
        Play(40);

        Assert.Same(loop, CompositorRegistry.Holder(bar, CompositorTrackKind.Scrim));
        Assert.Empty(Presto.GetAnimations(bar));
        Assert.InRange(Center(bar).R, 45, 210);
        var drawn = Center(bar).R;
        Assert.True(Pump(() => Math.Abs(Center(bar).R - drawn) > 20), "the scrim stopped when it returned to the compositor");
    }

    [AvaloniaTheory]
    [InlineData(6)]
    [InlineData(12)]
    public void PauseResumeAndReverseWorkAsBeforeAroundTheMove(int moveAt) =>
        AssertMovesUnseen(Slide(), moveAt, act: (animation, frame) =>
        {
            if (frame == 10)
                animation.Pause();
            if (frame == 14)
                animation.Play();
            if (frame == 18)
                Reverse(animation);
        });

    [AvaloniaFact]
    public void AnAnimationMovedAfterItCompletedStillReverses() =>
        AssertMovesUnseen(Slide(), moveAt: 24, frames: 60, (animation, frame) =>
        {
            if (frame == 28)
                Reverse(animation);
        });

    private static void Reverse(ThreadedAnimation animation)
    {
        animation.UIThread?.Reverse();
        animation.Compositor?.Reverse();
    }

    [AvaloniaFact]
    public async Task CallbacksFireOnceAcrossTheMove()
    {
        var bar = ShowBar();
        var log = new List<string>();
        var animation = Start(bar, Slide(100) with { OnBegin = _ => log.Add("begin"), OnComplete = _ => log.Add("complete") });
        var then = animation.Then(_ => log.Add("then"));
        animation.WhenEnded(() => log.Add("ended"));
        Play(40);

        animation.MoveToUIThread();
        Assert.Equal((true, false, false), (animation.Began, animation.Paused, animation.Completed));
        Assert.Equal(100, animation.End);
        Run(8);

        Assert.True(animation.Completed);
        Assert.Same(animation, await then);
        Assert.Equal(["begin", "complete", "then", "ended"], log);
    }

    [AvaloniaTheory]
    [InlineData("in its delay")]
    [InlineData("midway")]
    [InlineData("completed")]
    [InlineData("canceled")]
    public void RevertingAMovedAnimationUncoversTheControlsOwnValues(string when)
    {
        var bar = ShowBar();
        bar.Opacity = .8;
        bar.RenderTransformOrigin = RelativePoint.TopLeft;
        var animation = Start(bar, new() { ["X"] = 20, ["Scale"] = TweenValue.FromTo(.5, 1), ["Opacity"] = .4, ["Background"] = TweenValue.Of(Brushes.Blue), Duration = 100, Delay = when == "in its delay" ? 500 : 0 });
        Play(when == "completed" ? 200 : 40);

        animation.MoveToUIThread();
        Tick();
        if (when == "completed")
        {
            Assert.Equal((20, 1, .4, Colors.Blue), (X(bar), MirrorOf(bar).Scale, bar.Opacity, ((ISolidColorBrush)bar.Background!).Color));
            Assert.Null(Composer.GetTweenSiblings(bar, "X", Presto.Engine)._head);
        }
        else
        {
            Assert.Same(bar, Assert.Single(Presto.GetAnimations(bar)).Targets[0]);
        }

        if (when == "canceled")
            animation.Cancel();
        animation.Revert();
        Tick();

        AssertNothingLeft(bar);
        Assert.Equal((.8, Brushes.Red), (bar.Opacity, bar.Background));
        Assert.Equal(0, animation.CurrentTime);
    }

    [AvaloniaFact]
    public void PropertiesAnotherCompositorAnimationTookOverDoNotMove()
    {
        var bar = ShowBar();
        var arrival = Start(bar, new() { ["X"] = TweenValue.FromTo(40, 0), ["Opacity"] = TweenValue.FromTo(0, 1), Duration = 320, Ease = "linear" });
        Play(40);
        var state = Start(bar, new() { ["Opacity"] = .5, Duration = 160, Ease = "linear" });
        Play(40);

        arrival.MoveToUIThread();
        Play(320);

        Assert.Same(state, FadeOf(bar));
        Assert.True(state.Completed);
        Assert.Equal((.5, 0), (bar.Opacity, X(bar)));
        arrival.Revert();
        Assert.Same(state, FadeOf(bar));
        Assert.Null(bar.RenderTransform);
    }

    [AvaloniaFact]
    public void WhatATrackCarriedBesideItsTweensMovesWithIt()
    {
        var bar = ShowBar();
        Start(bar, new() { ["X"] = 20, Duration = 32, Ease = "linear" });
        Play(48);
        var second = Start(bar, new() { ["Y"] = 30, Duration = 320, Ease = "linear" });
        Play(160);
        Assert.Equal(50, Box(bar).Left);

        second.MoveToUIThread();
        Tick();
        Assert.Equal(new Rect(50, 55, 40, 20), Box(bar));
        second.Revert();
        Tick();
        AssertNothingLeft(bar);
    }

    [AvaloniaFact]
    public void AReplacingUIThreadAnimationTakesOverFromAMovedOne()
    {
        var bar = ShowBar();
        var ended = 0;
        var arrival = Start(bar, Slide());
        arrival.WhenEnded(() => ended++);
        Play(80);
        // Stands still for longer than the arrival lasts, so its tweens' absolute times are long past.
        arrival.Pause();
        Frames.Advance(1000);
        arrival.Resume();
        arrival.MoveToUIThread();
        Frames.Advance(16);

        var from = MirrorOf(bar).Scale;
        var state = Presto.Animate(bar, new() { ["Scale"] = 2, Duration = 64, Ease = "linear", Composition = Composition.Replace });
        Frames.Advance(16);
        Assert.InRange(MirrorOf(bar).Scale, from, 2);
        Assert.Equal(0, ended);
        Frames.Advance(400);
        Assert.Equal((2, 0), (MirrorOf(bar).Scale, X(bar)));
        arrival.Revert();
        Assert.Equal(2, MirrorOf(bar).Scale);
        state.Revert();

        var second = Start(bar, Slide());
        second.WhenEnded(() => ended++);
        Play(80);
        second.MoveToUIThread();
        Presto.Animate(bar, Slide() with { Composition = Composition.Replace });
        Assert.Equal(2, ended);
        Assert.False(second.Completed);
    }

    [AvaloniaFact]
    public async Task AMovedAnimationReplacedOnTheUIThreadCancelsItsThenOrCancel()
    {
        var bar = ShowBar();
        var animation = Start(bar, Slide());
        var task = animation.ThenOrCancel();
        Play(80);
        animation.MoveToUIThread();

        _ = Presto.Animate(bar, Slide() with { Composition = Composition.Replace });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.False(animation.Then().IsCompleted);
    }

    [AvaloniaFact]
    public void RemovingTheControlsAnimationsEndsAMovedOne()
    {
        var bar = ShowBar();
        var ended = 0;
        var animation = Start(bar, Slide());
        animation.WhenEnded(() => ended++);
        Play(80);
        animation.MoveToUIThread();

        Presto.Remove(bar);

        Assert.Equal(1, ended);
        Assert.Empty(Presto.GetAnimations(bar));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMovedLoopReturnsToTheCompositorAtItsPhase(bool paused)
    {
        var loop = new AnimationParams { ["Y"] = 40, ["Background"] = TweenValue.Of(Brushes.Blue), Duration = 160, Loop = true, Alternate = true, Ease = "linear" };
        AssertMovesUnseen(loop, moveAt: 7, frames: 50, (animation, frame) =>
        {
            if (frame != 22)
                return;
            if (paused)
                animation.Pause();
            if (animation.Compositor is not { } compositor)
                return;
            compositor.MoveToCompositor();
            Assert.Equal(paused, compositor.Paused);
        });
    }
    [AvaloniaFact]
    public void ALoopReturnsWithoutWhatWasReplaced()
    {
        var bar = ShowBar();
        var loop = Start(bar, Slide() with { Loop = true });
        Play(80);
        loop.MoveToUIThread();
        var state = Presto.Animate(bar, new() { ["Scale"] = 2, Duration = 16, Composition = Composition.Replace });
        Frames.Advance(100);
        state.Revert();

        loop.MoveToCompositor();

        Assert.Same(loop, CompositorRegistry.Holder(bar, CompositorTrackKind.Translation));
        Assert.Null(CompositorRegistry.Holder(bar, CompositorTrackKind.Scale));
        Assert.Null(bar.RenderTransform);
    }

    [AvaloniaTheory]
    [InlineData("X", "ScaleY", true)]
    [InlineData("Rotate", "SkewX", true)]
    [InlineData("RotateX", "Y", true)]
    [InlineData("Opacity", "Visual.Opacity", true)]
    [InlineData("Scrim", "Scrim", true)]
    [InlineData("Scrim", "Opacity", false)]
    [InlineData("Background", "Border.Background", true)]
    [InlineData("Background", "BorderBrush", false)]
    [InlineData("Opacity", "Scale", false)]
    [InlineData("Background", "X", false)]
    [InlineData("ShadowX", "X", false)]
    [InlineData("Blur", "Blur", false)]
    [InlineData("ClipInset", "Scale", false)]
    [InlineData("Width", "Width", false)]
    public void AnimationsCombineWhenBothMoveATransformOrWriteOneOpacityScrimOrBrush(string first, string second, bool combine)
    {
        var border = new Border();
        string[] other = ["Height", second];
        Assert.Equal(combine, ThreadChoice.Combine(border, [first], other));
        Assert.Equal(combine, ThreadChoice.Combine(border, other, MotionTracker.Moved(new() { Keyframes = (Keyframe[])[new() { [first] = 1 }, new() { ["Height"] = 1 }] })));
    }
}
