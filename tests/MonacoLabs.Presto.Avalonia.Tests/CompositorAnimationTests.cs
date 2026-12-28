using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.Composition.Animations;
using Avalonia.Threading;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// Covers what a compositor animation puts on screen (COMPOSITOR-PLAN §4.3). A server animation never writes back to the
/// client side composition visual, so the rendered frame is the only thing there is to assert on.
/// </summary>
public sealed class CompositorAnimationTests : CompositorTestBase
{
    /// <remarks>
    /// The version guard for COMPOSITOR-PLAN §2.2: invalidating forces <c>SynchronizeCompositionProperties</c> to write
    /// <c>Opacity</c> again, and the fade survives it only because the client setter's equality guard drops the unchanged
    /// write that would otherwise reach the server as <c>SetAnimatedValue</c> and remove the animation. Re-run this test
    /// whenever <c>AvaloniaVersion</c> in Directory.Packages.props moves.
    /// </remarks>
    [AvaloniaFact]
    public void InvalidateVisualDoesNotStopACompositorFade()
    {
        var bar = ShowBar();
        var opaque = Capture(bar);
        _ = bar.AnimateOnCompositor(new() { ["Opacity"] = 0, Duration = 2000, Ease = "linear" });
        Assert.True(Pump(() => Difference(opaque, Capture(bar)) > 0), "the fade never reached the render thread");

        bar.InvalidateVisual();
        Dispatcher.UIThread.RunJobs();
        var interrupted = Difference(opaque, Capture(bar));

        Assert.True(Pump(() => Difference(opaque, Capture(bar)) > interrupted), "invalidating the visual stopped the fade");
    }

    [AvaloniaFact]
    public void TranslationMovesThePixels()
    {
        var bar = ShowBar();
        Assert.Equal(new Rect(30, 40, 40, 20), Extent(bar, Colors.Red));

        _ = bar.AnimateOnCompositor(new() { ["X"] = 20, ["Y"] = 30, Duration = 300, Ease = "linear" });

        Assert.True(Pump(() => Extent(bar, Colors.Red) == new Rect(50, 70, 40, 20)), "the translation never arrived");
    }

    [AvaloniaFact]
    public void AScrimAnimatesItsOverlayOnTheRenderThread()
    {
        var bar = ShowBar();

        var dim = bar.AnimateOnCompositor(new() { ["Scrim"] = .5, Duration = 400, Ease = "linear" });

        // The engine's frames stand still, so only the render thread can have dimmed the bar.
        Assert.True(Pump(() => Center(bar).R is > 135 and < 250), "the scrim never started");
        Assert.True(Pump(() => Center(bar).R < 131), "the scrim never arrived");
        AssertNear(Color.FromRgb(128, 0, 0), Center(bar));
        Assert.Equal(new Rect(30, 40, 40, 20), Extent(bar, pixel => pixel != Colors.White));
        var overlay = Assert.IsType<CompositionSolidColorVisual>(ElementComposition.GetElementChildVisual(bar));
        Assert.Same(dim, CompositorRegistry.Holder(bar, CompositorTrackKind.Scrim));

        Frames.Advance(200);
        Assert.Equal(.25, (double)Presto.Get(bar, "Scrim")!, 2);
        Frames.Advance(400);
        Assert.True(dim.Completed);
        Assert.Equal(.5, (double)Presto.Get(bar, "Scrim")!, 6);

        var undim = bar.AnimateOnCompositor(new() { ["Scrim"] = 0, Duration = 100, Ease = "linear" });
        Tick();
        Assert.Same(overlay, ElementComposition.GetElementChildVisual(bar));
        Play(200);

        Assert.True(undim.Completed);
        Assert.Null(ElementComposition.GetElementChildVisual(bar));
        Assert.Equal(Colors.Red, Center(bar));
    }

    [AvaloniaFact]
    public void ARevertedOrRemovedScrimTrackLeavesTheRestOfItsAnimation()
    {
        var bar = ShowBar();
        var animation = bar.AnimateOnCompositor(new() { ["Scrim"] = 1, ["X"] = 20, Duration = 2000, Ease = "linear" });
        Assert.True(Pump(() => Center(bar).R < 250), "the scrim never started");

        PrestoAvalonia.Remove(bar, property: "Scrim");
        Tick();
        var frozen = Extent(bar, pixel => pixel != Colors.White)!.Value;

        Assert.Null(CompositorRegistry.Holder(bar, CompositorTrackKind.Scrim));
        Assert.Same(animation, CompositorRegistry.Holder(bar, CompositorTrackKind.Translation));
        Assert.True(Pump(() => Extent(bar, pixel => pixel != Colors.White)?.Left > frozen.Left + 2), "removing the scrim stopped the translation too");

        _ = animation.Revert();
        Tick();

        Assert.Null(ElementComposition.GetElementChildVisual(bar));
        Assert.Equal(new Rect(30, 40, 40, 20), Extent(bar, Colors.Red));
    }

    [AvaloniaFact]
    public void APausedSoughtOrCanceledScrimStandsWhereItsMirrorDoes()
    {
        var bar = ShowBar();
        var dim = bar.AnimateOnCompositor(new() { ["Scrim"] = 1, Duration = 400, Ease = "linear" });
        Tick();

        _ = dim.Pause().Seek(100);
        Tick();
        AssertNear(Color.FromRgb(191, 0, 0), Center(bar));
        Assert.False(Pump(() => Center(bar).R < 185, rounds: 8), "the paused scrim kept running");
        _ = dim.Seek(300);
        Tick();
        AssertNear(Color.FromRgb(64, 0, 0), Center(bar));

        _ = dim.Resume();
        Assert.True(Pump(() => Center(bar).R < 50), "the resumed scrim never moved");
        _ = dim.Cancel();
        var frozen = Center(bar);

        Assert.False(Pump(() => Center(bar) != frozen, rounds: 8), "the canceled scrim kept running");
        Assert.Null(CompositorRegistry.Holder(bar, CompositorTrackKind.Scrim));
        _ = dim.Revert();
        Tick();
        Assert.Null(ElementComposition.GetElementChildVisual(bar));
        Assert.Equal(Colors.Red, Center(bar));
    }

    [AvaloniaFact]
    public void ASecondScrimTakesTheOverlayOverFromWhereTheFirstsMirrorStands()
    {
        var bar = ShowBar();
        var first = bar.AnimateOnCompositor(new() { ["Scrim"] = 1, Duration = 1000, Ease = "linear" });
        Tick();
        var overlay = ElementComposition.GetElementChildVisual(bar);
        Frames.Advance(500);

        var (_, tracks) = CompositorCompiler.Compile(0, [bar], new() { ["Scrim"] = 0, Duration = 400, Ease = "linear" });
        var second = bar.AnimateOnCompositor(new() { ["Scrim"] = 0, Duration = 400, Ease = "linear" });
        Tick();

        Assert.Equal(.5, Assert.Single(tracks).Values[0][0], 2);
        Assert.Same(second, CompositorRegistry.Holder(bar, CompositorTrackKind.Scrim));
        Assert.Same(overlay, ElementComposition.GetElementChildVisual(bar));
        Assert.True(Pump(() => Center(bar) == Colors.Red), "the second scrim never undimmed the bar");
        Frames.Advance(2000);
        Assert.True(second.Completed);
        Assert.False(first.Completed, "the replaced scrim kept running");
        Assert.Null(ElementComposition.GetElementChildVisual(bar));
    }

    [AvaloniaFact]
    public void AScrimGoesOnWhenItsVisualDetachesAndAttachesAgain()
    {
        var bar = ShowBar();
        var canvas = (Canvas)bar.Parent!;
        _ = bar.AnimateOnCompositor(new() { ["Scrim"] = 1, Duration = 400, Ease = "linear" });
        Assert.True(Pump(() => Center(bar).R < 250), "the scrim never started");
        var overlay = ElementComposition.GetElementChildVisual(bar);

        canvas.Children.Remove(bar);
        Tick(Frame);
        canvas.Children.Add(bar);
        Tick(Frame);

        Assert.Same(overlay, ElementComposition.GetElementChildVisual(bar));
        var drawn = Center(bar).R;
        Assert.InRange(drawn, 30, 249);
        Assert.True(Pump(() => Center(bar) == Colors.Black), "the scrim stopped when its visual attached again");
    }

    [AvaloniaFact]
    public void RotationTurnsAboutTheCenterOfTheResizedControl()
    {
        var bar = ShowBar();
        _ = bar.AnimateOnCompositor(new() { ["Rotate"] = 90, Duration = 300, Ease = "linear" });

        bar.Width = 20;
        Canvas.SetLeft(bar, 40);
        Tick();

        Assert.True(Pump(() => Extent(bar, Colors.Red)?.Height > 15), "the bar never turned");
        var turned = Extent(bar, Colors.Red)!.Value;
        Assert.Equal(50, turned.Center.X, 1);
        Assert.Equal(50, turned.Center.Y, 1);
    }

    [AvaloniaTheory]
    [InlineData(null, "ScaleY", 30, 45, 40, 10)]
    [InlineData("50%,100%", "ScaleY", 30, 50, 40, 10)]
    [InlineData("0,0", "Scale", 30, 40, 20, 10)]
    public void AScalePivotsOnTheRenderTransformOrigin(string? origin, string property, double x, double y, double width, double height)
    {
        var bar = ShowBar();
        if (origin != null)
            bar.RenderTransformOrigin = RelativePoint.Parse(origin);

        _ = bar.AnimateOnCompositor(new() { [property] = 0.5, Duration = 300, Ease = "linear" });

        var expected = new Rect(x, y, width, height);
        Assert.True(Pump(() => Extent(bar, Colors.Red) == expected), $"the bar never scaled to {expected}, it stands at {Extent(bar, Colors.Red)}");
    }

    [AvaloniaFact]
    public void ChangingTheOriginMidAnimationMovesThePivotAtTheNextFrame()
    {
        var bar = ShowBar();
        _ = bar.AnimateOnCompositor(new() { ["ScaleY"] = new TweenValue[] { 0.5, 0.5 }, Duration = Held, Ease = "linear" });
        Assert.True(Pump(() => Extent(bar, Colors.Red) == new Rect(30, 45, 40, 10)), "the bar never scaled about its center");

        bar.RenderTransformOrigin = RelativePoint.Parse("50%,100%");
        Tick();

        Assert.Equal(new Rect(30, 50, 40, 10), Extent(bar, Colors.Red));
    }

    private static CompositorAnimationParams Flash(bool immediateRender) =>
        new() { ["Opacity"] = TweenValue.FromTo(0, 1), ["X"] = TweenValue.FromTo(20, 0), Delay = 160, Duration = 160, Ease = "linear", ImmediateRender = immediateRender };

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ImmediateRenderFalseLeavesTheVisualAloneUntilTheDelayEnds(bool immediateRender)
    {
        var bar = ShowBar();
        var untouched = Capture(bar);
        bar.AnimateOnCompositor(Flash(immediateRender));

        Tick();
        // The compositor alone, as while the UI thread is blocked.
        for (var elapsed = 0; elapsed < 144; elapsed += 16)
        {
            Tick(Frame);
            Assert.Equal(immediateRender, Difference(untouched, Capture(bar)) > 0);
        }
        Tick(32);

        Assert.True(Difference(untouched, Capture(bar)) > 0);
        TickFor(192);
        Assert.Equal(0, Difference(untouched, Capture(bar)));
    }

    [AvaloniaTheory]
    [InlineData("pause", 30)]
    [InlineData("pause before the commit", 30)]
    [InlineData("speed", 30)]
    [InlineData("seek inside the delay", 30)]
    [InlineData("seek past it", 50)]
    [InlineData("seek past it and back", 50)]
    [InlineData("restart", 30)]
    [InlineData("reverse", 30)]
    public void ControllingAWaitingAnimationWritesOnlyWhatThePlayheadHasReached(string kind, double left)
    {
        var bar = ShowBar();
        var animation = bar.AnimateOnCompositor(new() { ["X"] = TweenValue.FromTo(20, 0), Delay = 320, Duration = 60000, Ease = "linear", ImmediateRender = false });
        if (kind != "pause before the commit")
            Play(80);

        switch (kind)
        {
            case "speed":
                animation.Speed = .5;
                break;
            case "seek inside the delay":
                animation.Seek(-200);
                break;
            case "seek past it":
                animation.Pause().Seek(10);
                break;
            case "seek past it and back":
                animation.Pause().Seek(10).Seek(-100);
                break;
            case "restart":
                animation.Restart();
                break;
            case "reverse":
                animation.Reverse();
                break;
            default:
                animation.Pause();
                break;
        }
        Play(48);
        Assert.Equal(left, Box(bar).Left, 1d);

        animation.Resume();
        Play(48);
        Assert.Equal(left, Box(bar).Left, 1d);
        if (kind == "reverse")
            Assert.True(animation.Completed);
        Play(640);
        Assert.Equal(kind == "reverse" ? 30 : 50, Box(bar).Left, 1d);
    }

    /// <summary>Why the delay is drawn from a key frame of its own. Re-run this whenever <c>AvaloniaVersion</c> moves.</summary>
    [AvaloniaFact]
    public void AvaloniasSetInitialValueAfterDelayDrawsZeroThroughTheDelay()
    {
        var bar = ShowBar();
        var element = ElementComposition.GetElementVisual(bar)!;
        var fade = element.Compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(1, 1);
        fade.DelayTime = TimeSpan.FromMilliseconds(500);
        fade.DelayBehavior = AnimationDelayBehavior.SetInitialValueAfterDelay;

        element.StartAnimation("Opacity", fade);
        Tick(Frame);

        Assert.Equal(Colors.White, Center(bar));
    }

    [AvaloniaTheory]
    [InlineData("running", 40)]
    [InlineData("completed", 50)]
    [InlineData("reverted", 30)]
    public void AWaitingAnimationHoldsWhatTheOneBeforeItLeft(string earlier, double left)
    {
        var bar = ShowBar();
        var first = bar.AnimateOnCompositor(new() { ["X"] = 20, ["Opacity"] = TweenValue.FromTo(.5, .5), Duration = 160, Ease = "linear" });
        Play(earlier == "running" ? 80 : 240);
        if (earlier == "reverted")
            first.Revert();
        var before = Capture(bar);

        bar.AnimateOnCompositor(new() { ["X"] = TweenValue.FromTo(-20, 0), ["Opacity"] = TweenValue.FromTo(1, 1), Delay = 160, Duration = 160, Ease = "linear", ImmediateRender = false });
        Play(80);

        Assert.Equal(left, Extent(bar, pixel => pixel != Colors.White)!.Value.Left, 1d);
        if (earlier == "completed")
            Assert.Equal(0, Difference(before, Capture(bar)));
        Play(100);
        Assert.Equal(11, Box(bar).Left, 2d);
    }

    [AvaloniaFact]
    public void CancelFreezesThePixelsWhereTheyAre()
    {
        var bar = ShowBar();
        var animation = bar.AnimateOnCompositor(new() { ["X"] = 40, Duration = 2000, Ease = "linear" });
        Assert.True(Pump(() => Extent(bar, Colors.Red)?.Left > 32), "the translation never started");

        _ = animation.Cancel();
        var frozen = Extent(bar, Colors.Red);

        Assert.False(Pump(() => Extent(bar, Colors.Red) != frozen, rounds: 8), "the canceled animation kept running");
    }

    [AvaloniaFact]
    public void CancelHandsVisualOpacityBackToTheControl()
    {
        var bar = ShowBar();
        var opaque = Capture(bar);
        var animation = bar.AnimateOnCompositor(new() { ["Opacity"] = 0, Duration = 2000, Ease = "linear" });
        Assert.True(Pump(() => Difference(opaque, Capture(bar)) > 0), "the fade never reached the render thread");

        _ = animation.Cancel();
        var frozen = Difference(opaque, Capture(bar));
        bar.Opacity = 0;

        Assert.Equal(0, bar.Opacity);
        Assert.True(Pump(() => Difference(opaque, Capture(bar)) > frozen), "the local opacity never reached the screen");
    }

    [AvaloniaFact]
    public void RevertPutsTheControlBackAsItWas()
    {
        var bar = ShowBar();
        var untouched = Capture(bar);
        var animation = bar.AnimateOnCompositor(new() { ["X"] = 40, ["Opacity"] = 0.2, Duration = 2000, Ease = "linear" });
        Assert.True(Pump(() => Difference(untouched, Capture(bar)) > 0), "the animation never started");

        _ = animation.Revert();

        Assert.True(Pump(() => Difference(untouched, Capture(bar)) == 0), "the reverted control is not what it was");
    }

    [AvaloniaFact]
    public async Task ThenResolvesWhenTheMirrorCompletes()
    {
        var bar = ShowBar();
        var animation = bar.AnimateOnCompositor(new() { ["X"] = 40, Duration = 200, Ease = "linear" });
        Assert.True(Pump(() => Extent(bar, Colors.Red)?.Left > 32), "the translation never started");

        Frames.Advance(400);

        Assert.Same(animation, await animation.Then());
        Assert.True(animation.Completed);
        Assert.Equal(1, animation.Progress);
    }

    [AvaloniaFact]
    public async Task ThenOrCancelCompletesWhenTheMirrorCompletes()
    {
        var bar = ShowBar();
        var animation = bar.AnimateOnCompositor(new() { ["X"] = 40, Duration = 200, Ease = "linear" });
        var tickThread = Environment.CurrentManagedThreadId;
        var ticking = false;
        var resumedInTick = (bool?)null;
        var task = animation.ThenOrCancel();
        var continuation = task.ContinueWith(_ => resumedInTick = ticking && Environment.CurrentManagedThreadId == tickThread, TaskContinuationOptions.ExecuteSynchronously);
        Assert.Same(task, animation.ThenOrCancel());
        Play(40);

        _ = animation.Pause();
        Frames.Advance(400);
        Assert.False(task.IsCompleted);
        _ = animation.Resume();
        ticking = true;
        Frames.Advance(400);
        Tick();
        ticking = false;

        Assert.Same(animation, await task);
        await continuation;
        Assert.False(resumedInTick);
    }

    [AvaloniaTheory]
    [InlineData("revert")]
    [InlineData("cancel")]
    [InlineData("replace")]
    [InlineData("throw")]
    public async Task ThenOrCancelCompletesWhateverOnCompleteDoesToTheAnimation(string how)
    {
        var bar = ShowBar();
        CompositorAnimation? animation = null;
        CompositorAnimation End() => how switch
        {
            "revert" => animation!.Revert(),
            "cancel" => animation!.Cancel(),
            "replace" => bar.AnimateOnCompositor(new() { ["X"] = 10, Duration = 200 }),
            _ => throw new InvalidOperationException("callback"),
        };
        animation = bar.AnimateOnCompositor(new() { ["X"] = 40, Duration = 200, OnComplete = _ => End() });
        var task = animation.ThenOrCancel();

        var thrown = Record.Exception(() => Play(400));

        Assert.True(thrown == null || how == "throw", thrown?.ToString());
        Assert.Same(animation, await task.WaitAsync(TimeSpan.FromSeconds(5)));
    }
    [AvaloniaTheory]
    [InlineData("cancel")]
    [InlineData("revert")]
    [InlineData("takeover")]
    [InlineData("remove")]
    public async Task ThenOrCancelIsCanceledByCancelRevertAndATakeover(string how)
    {
        var bar = ShowBar();
        var animation = bar.AnimateOnCompositor(new() { ["X"] = 40, Duration = 2000, Ease = "linear" });
        var task = animation.ThenOrCancel();
        Play(40);

        switch (how)
        {
            case "cancel":
                _ = animation.Cancel();
                break;
            case "revert":
                _ = animation.Revert();
                break;
            case "takeover":
                _ = bar.AnimateOnCompositor(new() { ["X"] = 10, Duration = 2000 });
                break;
            case "remove":
                Presto.Remove(bar);
                break;
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.False(animation.Then().IsCompleted);
    }

    [AvaloniaFact]
    public async Task ThenOrCancelOnACompletedOrCanceledAnimationReturnsAtOnce()
    {
        var bar = ShowBar();
        var unstarted = bar.AnimateOnCompositor(new() { ["Y"] = 40, Duration = 200, Autoplay = false });
        var completed = bar.AnimateOnCompositor(new() { ["X"] = 40, Duration = 200 });
        Play(400);
        var canceled = bar.AnimateOnCompositor(new() { ["Opacity"] = 0, Duration = 200 });
        Play(40);
        _ = canceled.Cancel();

        Assert.Same(unstarted, await unstarted.ThenOrCancel());
        Assert.True(completed.ThenOrCancel().IsCompletedSuccessfully);
        Assert.Same(completed, await completed.ThenOrCancel());
        Assert.True(canceled.ThenOrCancel().IsCanceled);
    }

    [AvaloniaFact]
    public async Task TheTokenCancelsTheWaitButNotTheAnimation()
    {
        var bar = ShowBar();
        var animation = bar.AnimateOnCompositor(new() { ["X"] = 40, Duration = 200, Ease = "linear" });
        using var source = new CancellationTokenSource();
        var task = animation.ThenOrCancel(source.Token);
        var untokened = animation.ThenOrCancel();
        Play(40);

        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.False(animation.Paused);
        Play(400);
        Assert.Same(animation, await untokened);
    }

    [AvaloniaFact]
    public async Task ARestartedAnimationKeepsItsCanceledTaskAndGivesANewOne()
    {
        var bar = ShowBar();
        var animation = bar.AnimateOnCompositor(new() { ["X"] = 40, Duration = 200, Ease = "linear", Autoplay = false });
        _ = animation.Seek(100);
        var first = animation.ThenOrCancel();
        _ = animation.Cancel();

        _ = animation.Restart();
        var second = animation.ThenOrCancel();
        Play(400);

        Assert.True(first.IsCanceled);
        Assert.NotSame(first, second);
        Assert.Same(animation, await second);
    }

    [AvaloniaFact]
    public void EveryCompletionHandsTheDrawnOpacityBackToTheControl()
    {
        var bar = ShowBar();
        bar.Opacity = 0;
        var animation = bar.AnimateOnCompositor(new() { ["Opacity"] = 1, Duration = 200, Ease = "linear" });

        Frames.Advance(400);
        Assert.Equal(1, bar.Opacity);

        _ = animation.Reverse();
        Frames.Advance(400);
        Assert.True(animation.Completed);
        Assert.Equal(0, bar.Opacity);

        _ = animation.Play();
        Frames.Advance(400);
        Assert.Equal(1, bar.Opacity);
    }

    [AvaloniaFact]
    public void UniformStaggeredTargetsEachLandOnTheirEndValue()
    {
        Color[] colors = [Colors.Red, Colors.Blue, Colors.Lime];
        var bars = colors.Select(color => new Border { Background = new SolidColorBrush(color), Width = 20, Height = 10 }).ToArray();
        var canvas = new Canvas();
        for (var i = 0; i < bars.Length; i++)
        {
            Canvas.SetLeft(bars[i], 10);
            Canvas.SetTop(bars[i], 10 + (30 * i));
            canvas.Children.Add(bars[i]);
        }
        new Window { Content = canvas, Background = Brushes.White, Width = 100, Height = 100 }.Show();
        Tick();

        var animation = PrestoAvalonia.AnimateOnCompositor(bars, new()
        {
            ["X"] = new TweenValue[] { 40, 20 }, Duration = 200, Delay = Presto.Stagger(100), Ease = "linear",
        });
        Frames.Advance(300);

        Assert.False(animation.Completed);
        Assert.InRange(animation.Progress, .4, .7);

        Frames.Advance(200);

        Assert.True(animation.Completed);
        Assert.Equal(1, animation.Progress);
        for (var i = 0; i < bars.Length; i++)
        {
            var end = new Rect(30, 10 + (30 * i), 20, 10);
            Assert.True(Pump(() => Extent(bars[i], colors[i]) == end), $"bar {i} never reached {end}");
        }
    }

    [AvaloniaFact]
    public void ACycleShorterThanAMillisecondPlaysOverOne()
    {
        var bar = ShowBar();
        var track = Assert.Single(CompositorCompiler.Compile(0, [bar], new() { ["X"] = 40, Duration = 0 }).Tracks);

        var animation = CompositorTracks.Build(ElementComposition.GetElementVisual(bar)!, track);

        Assert.Equal(TimeSpan.Zero, track.Duration);
        Assert.Equal(TimeSpan.FromMilliseconds(1), animation.Duration);
    }

    [AvaloniaFact]
    public async Task ATargetOutsideTheTreeStartsWhenItAttaches()
    {
        var bar = new Border { Background = Brushes.Red, Width = 40, Height = 20 };
        var animation = bar.AnimateOnCompositor(new() { ["X"] = 40, Duration = 200, Ease = "linear" });
        Frames.Advance(500);

        new Window { Content = new Canvas { Children = { bar } }, Background = Brushes.White, Width = 100, Height = 100 }.Show();
        Tick();
        Assert.Equal(0, Extent(bar, Colors.Red)!.Value.Left);
        Frames.Advance(100);
        Assert.InRange(animation.Progress, .3, .7);
        Assert.False(animation.Completed);

        Frames.Advance(200);
        Assert.Same(animation, await animation.Then());
        Assert.True(Pump(() => Extent(bar, Colors.Red)?.Left == 40), "the attached target never moved");
    }

    [AvaloniaFact]
    public void TimingReadsTheTargetThatFinishesLast()
    {
        var bars = ShowBars();
        var animation = PrestoAvalonia.AnimateOnCompositor(bars, new()
        {
            ["X"] = 40, Duration = 400, Delay = (FunctionValue)((_, i, _) => i == 1 ? 200 : 0), PlaybackRate = 2, Ease = "linear",
        });

        Frames.Advance(50);
        Assert.False(animation.Began);

        Frames.Advance(100);
        Assert.True(animation.Began);
        Assert.InRange(animation.CurrentTime, 50, 150);
        Assert.InRange(animation.Progress, .1, .4);
        Assert.Equal(2, animation.Speed);
    }

    [AvaloniaFact]
    public void OnlyTheLongestTargetBeginsAndTheLastToFinishCompletesOnce()
    {
        var bars = ShowBars();
        var begun = new List<Timer>();
        var completed = new List<Timer>();
        _ = PrestoAvalonia.AnimateOnCompositor(bars, new()
        {
            ["X"] = 40,
            Duration = 200,
            Delay = (FunctionValue)((_, i, _) => i == 1 ? 200 : 0),
            Ease = "linear",
            OnBegin = begun.Add,
            OnComplete = completed.Add,
        });

        Frames.Advance(100);
        Assert.Empty(begun);
        Frames.Advance(250);
        Assert.Empty(completed);
        Frames.Advance(100);

        var begin = Assert.Single(begun);
        Assert.Same(begin, Assert.Single(completed));
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnUnsetAutoplayFollowsTheEngineDefault(bool autoplay)
    {
        Presto.Defaults.Autoplay = autoplay;
        var bar = ShowBar();
        var animation = bar.AnimateOnCompositor(new() { ["X"] = 40, Duration = 400, Ease = "linear" });

        Assert.Equal(autoplay, Pump(() => Extent(bar, Colors.Red)!.Value.Left > 30, rounds: 8));

        if (!autoplay)
            _ = animation.Resume();
        Frames.Advance(100);
        Assert.InRange(animation.Progress, .1, .5);
    }

    [AvaloniaFact]
    public void AnUnsetPlaybackRateStartsAtTheDefaultSpeed()
    {
        var animation = ShowBar().AnimateOnCompositor(new() { ["X"] = 40, Duration = 400, Ease = "linear" });

        Assert.Equal(1, animation.Speed);
    }

    [AvaloniaFact]
    public void WithoutATargetTheTimingReadsItsRestValues()
    {
        var animation = PrestoAvalonia.AnimateOnCompositor(Array.Empty<Visual>(), new() { ["X"] = 40, Duration = 400, PlaybackRate = 2 });
        Frames.Advance(100);

        Assert.Equal(1, animation.Speed);
        Assert.Equal(0, animation.CurrentTime);
        Assert.False(animation.Began);
    }

    [AvaloniaFact]
    public void ASolidRecolorDrawsThePremultipliedMidpointAtHalfTime()
    {
        var bar = ShowBar();
        var reference = new Border { Background = Brushes.Red };
        Presto.Animate(reference, new AnimationParams { ["Background"] = "#800000ff", Duration = 1000, Ease = "linear", Autoplay = false }).Seek(500);
        _ = bar.AnimateOnCompositor(new() { ["Background"] = "#800000ff", Duration = 1000, Ease = "linear" });

        Tick();
        Tick(500);

        var midway = ((ISolidColorBrush)reference.Background!).Color;
        AssertNear(OverWhite(midway), Center(bar), 1);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGradientDrawsItsUnchangingColorsThroughEveryIteration(bool alternate)
    {
        var bar = ShowBar();
        static TweenValue At(double x) => TweenValue.Of(new LinearGradientBrush
        {
            StartPoint = new(x, 0, RelativeUnit.Absolute),
            EndPoint = new(x + 20, 0, RelativeUnit.Absolute),
            GradientStops = [new GradientStop(Colors.Blue, 0), new GradientStop(Colors.Lime, 1)],
        });
        var animation = bar.AnimateOnCompositor(new() { ["Background"] = TweenValue.FromTo(At(-60), At(60)), Duration = 200, Loop = 3, Alternate = alternate, Ease = "linear" });

        Tick();
        for (var iteration = 0; iteration < 4; iteration++)
        {
            var backwards = alternate && iteration % 2 == 1;
            // The band starts left of the bar, leaving its last color there, and ends right of it.
            Tick(20);
            Assert.Equal(backwards ? Colors.Blue : Colors.Lime, Center(bar));
            Tick(160);
            Assert.Equal(backwards ? Colors.Lime : Colors.Blue, Center(bar));
            Tick(20);
        }

        animation.Pause().Seek(20);
        Tick();
        Assert.Equal(Colors.Lime, Center(bar));
        animation.Resume();
        Tick(100);
        Tick(60);
        Assert.Equal(Colors.Blue, Center(bar));
    }

    [AvaloniaFact]
    public void TheMirrorStartsWithTheCommitThatStartsTheRenderThread()
    {
        var bar = ShowBar();
        var reference = new Border { Background = Brushes.Red };
        var model = Presto.Animate(reference, new AnimationParams { ["Background"] = "#0000ff", Duration = 400, Ease = "linear", Autoplay = false });
        var animation = bar.AnimateOnCompositor(new() { ["Background"] = "#0000ff", Duration = 400, Ease = "linear" });

        // The UI thread runs on for 200 ms before the frame carrying the start commits.
        Frames.Advance(200);
        Tick();
        Run(12);

        Assert.False(animation.Completed, "the mirror finished while the render thread was halfway");
        Assert.InRange(animation.CurrentTime, 180, 210);
        model.Seek(animation.CurrentTime);
        AssertNear(((ISolidColorBrush)reference.Background!).Color, Center(bar), 8);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompletionLeavesTheCodecsEndBrushOnTheProperty(bool gradient)
    {
        var bar = ShowBar();
        TweenValue end = gradient
            ? TweenValue.Of(new LinearGradientBrush { GradientStops = [new GradientStop(Colors.Blue, 0), new GradientStop(Colors.Blue, 1)] })
            : "#0000ff";
        _ = bar.AnimateOnCompositor(new() { ["Background"] = end, Duration = 200, Ease = "linear" });
        Tick();
        Assert.IsAssignableFrom<CompositionBrush>(bar.Background);

        Frames.Advance(400);

        if (gradient)
            Assert.IsType<LinearGradientBrush>(bar.Background);
        else
            Assert.Equal(Colors.Blue, Assert.IsType<SolidColorBrush>(bar.Background).Color);
        Assert.True(Pump(() => Center(bar) == Colors.Blue), "the end brush was not drawn");
    }

    [AvaloniaFact]
    public void RevertDrawsTheControlsOwnBrushAgain()
    {
        var bar = ShowBar();
        var animation = bar.AnimateOnCompositor(new() { ["Background"] = "#0000ff", Duration = 2000, Ease = "linear" });
        Assert.True(Pump(() => Center(bar) != Colors.Red), "the recolor never started");

        _ = animation.Revert();

        Assert.Same(Brushes.Red, bar.Background);
        Assert.True(Pump(() => Center(bar) == Colors.Red), "the control's own brush was not drawn");
    }

    [AvaloniaFact]
    public void CancelLeavesTheBrushPixelsWhereTheyStand()
    {
        var bar = ShowBar();
        var animation = bar.AnimateOnCompositor(new() { ["Background"] = "#0000ff", Duration = 2000, Ease = "linear" });
        Run(30);
        var moving = Center(bar);

        _ = animation.Cancel();
        Tick();
        var frozen = Center(bar);

        AssertNear(moving, frozen, 6);
        Assert.IsType<SolidColorBrush>(bar.Background);
        Assert.False(Pump(() => Center(bar) != frozen, rounds: 8), "the canceled recolor kept running");
        Assert.False(animation.Then().IsCompleted);
    }

    [AvaloniaFact]
    public void ADetachedTargetsBrushStopsTickingAndResumesFromTheMirrorOnAttach()
    {
        var bar = ShowBar();
        var canvas = (Canvas)bar.Parent!;
        _ = bar.AnimateOnCompositor(new() { ["Background"] = "#0000ff", Duration = 2000, Ease = "linear", Loop = LoopCount.Infinite });
        Run(5);
        Assert.True(CompositorClock.IsAnimating());

        canvas.Children.Remove(bar);
        Tick();
        Assert.False(CompositorClock.IsAnimating());

        Frames.Advance(1000);
        canvas.Children.Add(bar);
        Tick();

        Assert.True(CompositorClock.IsAnimating());
        AssertNear(((ISolidColorBrush)PrestoAvalonia.Get(bar, "Background")!).Color, Center(bar), 4);
    }

    [AvaloniaFact]
    public void GetReadsABrushPropertyFromTheMirror()
    {
        var bar = ShowBar();
        var animation = bar.AnimateOnCompositor(new() { ["Background"] = "#0000ff", Duration = 1000, Ease = "linear" });
        Frames.Advance(500);
        var reference = new Border { Background = Brushes.Red };
        Presto.Animate(reference, new AnimationParams { ["Background"] = "#0000ff", Duration = 1000, Ease = "linear", Autoplay = false }).Seek(animation.CurrentTime);

        var read = Assert.IsType<SolidColorBrush>(PrestoAvalonia.Get(bar, "Background"));

        Assert.IsType<CompositionSolidColorBrush>(bar.Background);
        Assert.Equal(((ISolidColorBrush)reference.Background!).Color, read.Color);
        Assert.NotEqual(Colors.Red, read.Color);
    }

    private static Color OverWhite(Color color)
    {
        byte Over(byte channel) => (byte)Math.Round((channel * color.A / 255d) + (255 - color.A));
        return Color.FromRgb(Over(color.R), Over(color.G), Over(color.B));
    }

    private static Border[] ShowBars()
    {
        var bars = new[] { new Border(), new Border(), new Border() };
        new Window { Content = new StackPanel { Children = { bars[0], bars[1], bars[2] } } }.Show();
        Tick();
        return bars;
    }

    [AvaloniaFact]
    public void RevertLeavesEveryMirrorAtZeroRatherThanBeforeItsDelay()
    {
        var bar = ShowBar();
        var animation = bar.AnimateOnCompositor(new() { ["X"] = 40, Duration = 200, Delay = 100, Ease = "linear" });
        Frames.Advance(150);

        _ = animation.Revert();

        Assert.Equal(0, animation.CurrentTime);
    }

    [AvaloniaFact]
    public void ReduceAllLandsACompositorAnimationOnItsEndValuesAtOnce()
    {
        var bar = ShowBar();
        Presto.Defaults.ReduceAll = true;

        var animation = bar.AnimateOnCompositor(Presto.Build().X(20).Duration(1000).Delay(500).Loop(2));
        Frames.Advance(16);

        Assert.True(animation.Completed);
        Assert.True(Pump(() => Extent(bar, Colors.Red) == new Rect(50, 40, 40, 20), rounds: 4), "the reduced move did not land at once");
    }

    [AvaloniaFact]
    public void ReduceAllLeavesAReducedAlternativeOnTheCompositorAlone()
    {
        var bar = ShowBar();
        Presto.Defaults.ReducedMotion = true;
        Presto.Defaults.ReduceAll = true;

        var animation = bar.AnimateOnCompositor(Presto.Build().X(20).WhenReduced(r => r.Opacity(0.5).Duration(300).Ease("linear")));
        Frames.Advance(150);

        Assert.False(animation.Completed);
        Assert.InRange(animation.Progress, 0.3, 0.7);
    }

    [AvaloniaFact]
    public void ACompositorLoopKeepsItsFormWhenTheFlagFlips()
    {
        var bar = ShowBar();
        var animation = bar.AnimateOnCompositor(Presto.Build().X(20).Duration(300).Ease("linear").Loop(true).WhenReduced(r => r.Opacity(0.5)));
        Assert.True(Pump(() => Extent(bar, Colors.Red)?.Left > 32), "the loop never started");

        Presto.Defaults.ReducedMotion = true;
        var moved = Extent(bar, Colors.Red);

        // Only the full form keeps the bar pure red while it moves.
        Assert.True(Pump(() => Extent(bar, Colors.Red) is { } now && now != moved), "the loop left its full form when the flag flipped");
        Assert.False(animation.Completed);
    }

    [AvaloniaFact]
    public void DictionaryParamsOnTheCompositorPlayTheirReducedForm()
    {
        var bar = ShowBar();
        var completed = false;
        Presto.Defaults.ReducedMotion = true;

        var animation = PrestoAvalonia.RunOnCompositor(bar, new AvaloniaAnimationParams
        {
            ["X"] = 20,
            Duration = 1000,
            OnComplete = _ => completed = true,
            WhenReduced = new() { [Visual.OpacityProperty] = 0.5, Duration = 300, Ease = "linear" },
        });
        Frames.Advance(150);
        Assert.InRange(animation.Progress, 0.3, 0.7);

        Frames.Advance(300);
        Assert.True(completed);
        Assert.Equal(0.5, bar.Opacity);
    }
}
