using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Tests;

/// <summary>Covers <see cref="AnimationThread"/> and <see cref="PrestoAvalonia.CanAnimateOnCompositor(AnimationParams, out string?)"/> (BRIDGE-THREAD).</summary>
public sealed class AnimationThreadTests : CompositorTestBase
{
    private static AnimationBuilder Builder(string kind) => kind switch
    {
        "fits" => Presto.Build().X(20).Opacity(0.5).Duration(100).Ease("linear"),
        "x" => Presto.Build().X(20).Duration(100).Ease("linear"),
        "keeps speed" => Presto.Build().X(20).Ease(new Spring()).PreserveVelocity(),
        "property" => Presto.Build().X(20).Property("Width", 60).Duration(100).Ease("linear"),
        "setting" => Presto.Build().X(20).Opacity(0.5).Duration(100).Ease("linear").OnUpdate(_ => { }),
        "keyframes" => Presto.Build().Keyframes(k => k.Frame(f => f.X(10))).Duration(100),
        "recolor" => Presto.Build().Property("Background", "#0000ff").Duration(100).Ease("linear"),
        "mask" => Presto.Build().Property("OpacityMask", "#0000ff").Duration(100).Ease("linear"),
        "waiting" => Presto.Build().X(from: 40, to: 20).Delay(64).ImmediateRender(false).Duration(100).Ease("linear"),
        "waiting recolor" => Presto.Build().Property("Background", "#0000ff").Delay(64).ImmediateRender(false).Duration(100).Ease("linear"),
        "image" => Presto.Build().Property("Background", TweenValue.Of(new ImageBrush())).Duration(100).Ease("linear"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    [AvaloniaTheory]
    [InlineData("fits", AnimationThread.UIThread, false)]
    [InlineData("fits", AnimationThread.Compositor, true)]
    [InlineData("fits", AnimationThread.PreferCompositor, true)]
    [InlineData("property", AnimationThread.UIThread, false)]
    [InlineData("property", AnimationThread.PreferCompositor, false)]
    [InlineData("setting", AnimationThread.UIThread, false)]
    [InlineData("setting", AnimationThread.PreferCompositor, false)]
    [InlineData("recolor", AnimationThread.PreferCompositor, true)]
    [InlineData("waiting", AnimationThread.PreferCompositor, true)]
    [InlineData("waiting recolor", AnimationThread.PreferCompositor, false)]
    public void TheHandleReportsTheThreadTheModePicked(string kind, AnimationThread thread, bool onCompositor)
    {
        var animation = ShowBar().Animate(Builder(kind), thread);

        Assert.Equal(onCompositor, animation.OnCompositor);
        Assert.Equal(!onCompositor, animation.UIThread != null);
    }

    [AvaloniaTheory]
    [InlineData("property", "'Width' has no composition property. The compositor animates X, Y, Rotate, Scale, ScaleX, ScaleY, Opacity, Scrim and brush properties only.")]
    [InlineData("setting", "OnUpdate has no counterpart on the compositor.")]
    [InlineData("waiting recolor", "ImmediateRender has no counterpart on the compositor.")]
    [InlineData("mask", "'OpacityMask' has no composition property. The compositor animates X, Y, Rotate, Scale, ScaleX, ScaleY, Opacity, Scrim and brush properties only.")]
    public void ForcingTheCompositorThrowsWhatAnimateOnCompositorThrows(string kind, string message)
    {
        var forced = Assert.Throws<NotSupportedException>(() => ShowBar().Animate(Builder(kind), AnimationThread.Compositor));
        var direct = Assert.Throws<NotSupportedException>(() => ShowBar().AnimateOnCompositor(Builder(kind)));

        Assert.Equal(message, forced.Message);
        Assert.Equal(direct.Message, forced.Message);
    }

    [AvaloniaFact]
    public void ScrimHasACompositionCounterpart()
    {
        var dim = Presto.Build().Scrim(.4).X(20).Duration(100).Ease("linear");
        var bar = ShowBar();

        Assert.True(PrestoAvalonia.CanAnimateOnCompositor(dim, out var reason));
        Assert.Null(reason);
        Assert.True(bar.Animate(dim, AnimationThread.PreferCompositor).OnCompositor);
        Assert.True(ShowBar().Animate(dim, AnimationThread.Compositor).OnCompositor);
        Assert.NotNull(CompositorRegistry.Holder(bar, CompositorTrackKind.Scrim));
        Assert.Null(PrestoAvalonia.FallbackReason(bar, dim.ToParams()));
    }

    [AvaloniaTheory]
    [InlineData("whenDetached", "WhenDetached")]
    [InlineData("subclass", "A setting")]
    public void EverySettingTheCompositorDoesNotCarryIsRejected(string kind, string reason)
    {
        AnimationParams parameters = kind switch
        {
            "whenDetached" => new AvaloniaAnimationParams { ["X"] = 20, WhenDetached = WhenDetached.Continue },
            _ => new TaggedParams { ["X"] = 20, Tag = "tag" },
        };

        var thrown = Assert.Throws<NotSupportedException>(() => PrestoAvalonia.Animate(ShowBar(), parameters, AnimationThread.Compositor));

        Assert.Equal($"{reason} has no counterpart on the compositor.", thrown.Message);
        Assert.False(PrestoAvalonia.CanAnimateOnCompositor(parameters, out var actual));
        Assert.Equal(reason, actual);
    }

    private sealed record TaggedParams : AnimationParams
    {
        public string? Tag { get; init; }
    }

    [AvaloniaTheory]
    [InlineData("property")]
    [InlineData("setting")]
    public async Task AFallbackEndsWhereAnimateEnds(string kind)
    {
        var expected = ShowBar();
        var actual = ShowBar();

        var plain = expected.Animate(Builder(kind));
        var fallback = PrestoAvalonia.Animate(actual, Builder(kind), AnimationThread.PreferCompositor);
        Frames.Advance(200);

        Assert.Same(fallback, await fallback);
        Assert.True(plain.Completed);
        Assert.Equal(20, X(actual));
        Assert.Equal(X(expected), X(actual));
        Assert.Equal(expected.Width, actual.Width);
        Assert.Equal(expected.Opacity, actual.Opacity);
    }

    [AvaloniaFact]
    public void PreferringTheCompositorForAVisualAndANonVisualRunsBothOnTheUIThread()
    {
        var bar = ShowBar();
        var transform = new TranslateTransform();

        var animation = PrestoAvalonia.Animate(new object[] { bar, transform }, Builder("x"), AnimationThread.PreferCompositor);
        Frames.Advance(200);

        Assert.False(animation.OnCompositor);
        Assert.Equal(20, X(bar));
        Assert.Equal(20, transform.X);
    }

    [AvaloniaFact]
    public void ForcingTheCompositorForANonVisualThrowsNamingIt()
    {
        var thrown = Assert.Throws<NotSupportedException>(() => PrestoAvalonia.Animate(new TranslateTransform(), Builder("x"), AnimationThread.Compositor));

        Assert.Equal("TranslateTransform is not a Visual. The compositor animates Visuals only.", thrown.Message);
    }

    [AvaloniaFact]
    public async Task ACompositorHandleResolvesWithItsAnimation()
    {
        var bar = ShowBar();
        var animation = bar.Animate(Builder("fits"), AnimationThread.PreferCompositor);

        Run(10);

        Assert.Same(animation, await animation);
        Assert.True(animation.Compositor!.Completed);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.Compositor)]
    public void ThenRunsItsCallback(AnimationThread thread)
    {
        var animation = ShowBar().Animate(Builder("x"), thread);
        List<ThreadedAnimation> calls = [];
        animation.Then(calls.Add);
        Run(2);
        Assert.Empty(calls);

        Run(10);
        Assert.Equal([animation], calls);

        animation.Then(calls.Add);
        Assert.Equal([animation, animation], calls);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.Compositor)]
    public async Task ThenOrCancelResolvesWithTheHandleOnEitherThread(AnimationThread thread)
    {
        var bar = ShowBar();
        var animation = bar.Animate(Builder("x"), thread);
        var task = animation.ThenOrCancel();

        Run(10);

        Assert.Same(animation, await task);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.Compositor)]
    public async Task ThenOrCancelIsCanceledWhenTheLiveAnimationIsCanceled(AnimationThread thread)
    {
        var bar = ShowBar();
        var animation = bar.Animate(Builder("x"), thread);
        var task = animation.ThenOrCancel();
        Run(2);

        _ = animation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.True(animation.ThenOrCancel().IsCanceled);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.Compositor)]
    public void TheHandleDelegatesPlaybackToTheLiveAnimation(AnimationThread thread)
    {
        var bar = ShowBar();
        var animation = bar.Animate(Presto.Build().X(20).Duration(1000).Ease("linear"), thread);
        Frames.Advance(100);

        Assert.Same(animation, animation.Pause());
        var paused = animation.CurrentTime;
        Frames.Advance(100);
        Assert.Equal(paused, animation.CurrentTime);

        Assert.Same(animation, animation.Resume());
        Frames.Advance(100);
        Assert.True(animation.CurrentTime > paused);

        animation.Pause();
        Assert.Same(animation, animation.Play());
        var playing = animation.CurrentTime;
        Frames.Advance(100);
        Assert.True(animation.CurrentTime > playing);

        Assert.Same(animation, animation.Cancel());
        var canceled = animation.CurrentTime;
        Frames.Advance(100);
        Assert.Equal(canceled, animation.CurrentTime);

        Assert.Same(animation, animation.Revert());
        Assert.Equal(0, thread == AnimationThread.Compositor ? animation.CurrentTime : X(bar));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.Compositor)]
    public void TheHandleSeeksRestartsReversesAndCompletesTheLiveAnimation(AnimationThread thread)
    {
        var bar = ShowBar();
        var completions = 0;
        var animation = bar.Animate(Presto.Build().X(20).Duration(1000).Ease("linear").OnComplete(_ => completions++), thread).Pause();

        Assert.Same(animation, animation.Seek(1000, muteCallbacks: true));
        Assert.Equal(20, XOf(bar));
        Assert.Equal(0, completions);

        Assert.Same(animation, animation.Seek(400));
        Assert.Equal(8, XOf(bar));

        Assert.Same(animation, animation.Reverse());
        Frames.Advance(100);
        Assert.InRange(XOf(bar), 1, 7);

        animation.Pause();
        var turned = XOf(bar);
        Assert.Same(animation, animation.Alternate());
        Assert.Equal(turned, XOf(bar), 3);
        animation.Resume();
        Frames.Advance(100);
        Assert.True(XOf(bar) > turned);

        Assert.Same(animation, animation.Restart());
        Assert.Equal(0, XOf(bar));
        Frames.Advance(100);
        Assert.InRange(XOf(bar), 1, 3);

        Assert.Same(animation, animation.Complete());
        Assert.Equal(20, XOf(bar));
        Assert.Equal(1, completions);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, false)]
    [InlineData(AnimationThread.UIThread, true)]
    [InlineData(AnimationThread.Compositor, false)]
    [InlineData(AnimationThread.Compositor, true)]
    public void RestartAfterATurnPlaysFromTheBeginningThroughTheDelay(AnimationThread thread, bool completes)
    {
        var bar = ShowBar();
        var (begins, completions) = (0, 0);
        var animation = bar.Animate(Presto.Build().X(20).Duration(1000).Delay(200).Ease("linear").OnBegin(_ => begins++).OnComplete(_ => completions++), thread);
        Frames.Advance(700);
        animation.Reverse();
        Frames.Advance(completes ? 900 : 100);
        Assert.Equal(completes, animation.Completed);
        (begins, completions) = (0, 0);

        animation.Restart();

        Assert.Equal((0, 0), (begins, completions));
        Frames.Advance(150);
        Assert.Equal(0, XOf(bar));
        Assert.Equal(0, begins);
        Frames.Advance(550);
        Assert.InRange(XOf(bar), 9, 11);
        Assert.Equal((1, 0), (begins, completions));
        Frames.Advance(600);
        Assert.Equal(20, XOf(bar));
        Assert.Equal((1, 1), (begins, completions));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.Compositor)]
    public void RestartKeepsTheDirectionAnAnimationWasMadeWith(AnimationThread thread)
    {
        var bar = ShowBar();
        var animation = bar.Animate(Presto.Build().X(20).Duration(1000).Ease("linear").Reversed(), thread);
        Frames.Advance(500);

        animation.Restart();

        Assert.Equal(20, XOf(bar));
        Frames.Advance(250);
        Assert.InRange(XOf(bar), 14, 16);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.Compositor)]
    public void RestartReplaysTheStagger(AnimationThread thread)
    {
        var bars = new[] { ShowBar(), ShowBar() };
        var animation = PrestoAvalonia.Animate(bars, Presto.Build().X(20).Duration(200).Delay(Presto.Stagger(400)).Ease("linear"), thread);
        Frames.Advance(700);
        Assert.True(animation.Completed);

        animation.Restart();
        Frames.Advance(300);

        Assert.Equal([20d, 0], bars.Select(XOf));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.Compositor)]
    public void AMoveToTheEndIsUndoneByASeekInTheSameTurn(AnimationThread thread)
    {
        var bar = ShowBar();
        var animation = bar.Animate(Presto.Build().X(20).Duration(1000).Ease("linear"), thread);
        Frames.Advance(100);

        animation.Complete().Seek(400);
        Frames.Advance(100);
        Assert.Equal(400, animation.CurrentTime);
        Assert.Equal(8, XOf(bar));

        animation.Resume();
        Frames.Advance(50);
        animation.Complete().Seek(400).Resume();
        Frames.Advance(100);
        Assert.False(animation.Completed);
        Assert.InRange(XOf(bar), 9, 11);
    }
    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.Compositor)]
    public void TheHandleReadsTheLiveAnimationsProgressAndSpeed(AnimationThread thread)
    {
        var bar = ShowBar();
        var animation = bar.Animate(Presto.Build().X(20).Duration(1000).Ease("linear").Delay(50), thread);
        Assert.False(animation.Began);
        Frames.Advance(150);
        animation.Pause();

        Assert.True(animation.Began);
        Assert.False(animation.Completed);
        Assert.InRange(animation.CurrentTime, 50, 150);
        Assert.Equal(animation.CurrentTime / 1000, animation.Progress, 6);
        Assert.Equal(1, animation.Speed);

        animation.Progress = 0.5;
        animation.Speed = 2;

        Assert.Equal(10, XOf(bar));
        Assert.Equal(500, animation.CurrentTime);
        Assert.Equal(0.5, animation.Compositor?.Progress ?? animation.UIThread!.Progress);
        Assert.Equal(2, animation.Compositor?.Speed ?? animation.UIThread!.Speed);
        Assert.Equal(2, animation.Speed);

        animation.Progress = 1;

        Assert.True(animation.Completed);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.Compositor)]
    public void RevertingAScopeRevertsTheLiveAnimationOnce(AnimationThread thread)
    {
        var bar = ShowBar();
        var scope = Presto.CreateScope();
        var animation = scope.Execute(_ => bar.Animate(Builder("x"), thread));
        Frames.Advance(50);
        Assert.NotEqual(0, XOf(bar));

        var direct = Presto.CreateScope();
        direct.Execute(_ => thread == AnimationThread.Compositor ? (IRevertible)ShowBar().AnimateOnCompositor(Builder("x")) : ShowBar().Animate(Builder("x")));
        Assert.Equal(direct.RevertibleCount, scope.RevertibleCount);

        scope.Revert();

        Assert.Equal(0, XOf(bar));
        Assert.True(animation.ThenOrCancel().IsCanceled);

        IRevertible revertible = bar.Animate(Builder("x"), thread);
        Frames.Advance(50);
        Assert.NotEqual(0, XOf(bar));
        revertible.Revert();
        Assert.Equal(0, XOf(bar));
    }

    [AvaloniaTheory]
    [InlineData("fits", null)]
    [InlineData("keeps speed", null)]
    [InlineData("property", "Width")]
    [InlineData("setting", "OnUpdate")]
    [InlineData("keyframes", "Keyframes")]
    [InlineData("recolor", null)]
    [InlineData("waiting", null)]
    [InlineData("waiting recolor", "ImmediateRender")]
    [InlineData("mask", "OpacityMask")]
    [InlineData("image", "Background")]
    public void CanAnimateOnCompositorNamesWhatDoesNotFit(string kind, string? reason)
    {
        Assert.Equal(reason == null, PrestoAvalonia.CanAnimateOnCompositor(Builder(kind), out var actual));
        Assert.Equal(reason, actual);
    }

    [AvaloniaTheory]
    [InlineData("mask")]
    [InlineData("image")]
    public async Task PreferringTheCompositorFallsBackForABrushItCannotCarryAndEndsWhereAnimateEnds(string kind)
    {
        var expected = ShowBar();
        var actual = ShowBar();
        if (kind == "image")
            expected.Background = actual.Background = new ImageBrush();
        var property = kind == "mask" ? Visual.OpacityMaskProperty : Border.BackgroundProperty;
        var recolor = Recipes.Recolor(Colors.Blue, PrestoKeys.Of(property), duration: 100, ease: "linear");

        _ = expected.Animate(recolor);
        var fallback = PrestoAvalonia.Animate(actual, recolor, AnimationThread.PreferCompositor);
        Frames.Advance(200);

        Assert.False(fallback.OnCompositor);
        Assert.Same(fallback, await fallback);
        Assert.Equal(Colors.Blue, Assert.IsType<SolidColorBrush>(actual.GetValue(property)).Color);
        Assert.Equal(((SolidColorBrush)expected.GetValue(property)!).Color, ((SolidColorBrush)actual.GetValue(property)!).Color);
    }

    [AvaloniaTheory]
    [InlineData("wiggle")]
    [InlineData("wiggle reversed")]
    [InlineData("wiggle looped")]
    [InlineData("ends halfway")]
    [InlineData("starts halfway")]
    [InlineData("playback ease")]
    public void AnEaseThatEndsAnywhereDrawsAsOnTheUIThread(string kind)
    {
        if (kind == "playback ease")
            Presto.Defaults.PlaybackEase = Eases.InQuad;
        var parameters = new AnimationParams { ["X"] = 40, Duration = 320, Ease = Eases.Wiggle(2) };
        AssertPlaysAsTheUIThread(kind switch
        {
            "wiggle" => parameters,
            "wiggle reversed" => parameters with { Reversed = true },
            "wiggle looped" => parameters with { Loop = 1 },
            "ends halfway" => parameters with { Ease = (Ease)(t => t / 2) },
            "starts halfway" => parameters with { Ease = (Ease)(t => .5 + (t / 2)) },
            _ => parameters with { Ease = Eases.None },
        });
    }

    [AvaloniaTheory]
    [InlineData("there and back")]
    [InlineData("there and back twice")]
    [InlineData("there, back and there")]
    [InlineData("reversed")]
    [InlineData("eased")]
    [InlineData("sampled")]
    public void AnAlternatingRunRestsWhereItDoesOnTheUIThread(string kind)
    {
        var parameters = new AnimationParams { ["X"] = 40, Duration = 160, Loop = 1, Alternate = true, Ease = "linear" };
        AssertPlaysAsTheUIThread(kind switch
        {
            "there and back" => parameters,
            "there and back twice" => parameters with { Loop = 3 },
            "there, back and there" => parameters with { Loop = 2 },
            "reversed" => parameters with { Reversed = true },
            "eased" => parameters with { Ease = "outBack" },
            _ => new() { ["X"] = 40, ["Y"] = 20, Duration = 160, Loop = 1, Alternate = true, Ease = "outQuad" },
        });
    }

    [AvaloniaTheory]
    [InlineData("exact")]
    [InlineData("sampled")]
    [InlineData("reversed")]
    [InlineData("reversed, one longer than the other")]
    [InlineData("looped")]
    [InlineData("there and back")]
    [InlineData("without a delay")]
    [InlineData("engine default")]
    public void AWaitingAnimationDrawsAsOnTheUIThread(string kind)
    {
        var parameters = new AnimationParams { ["X"] = TweenValue.FromTo(40, 20), ["Opacity"] = TweenValue.FromTo(.2, 1), Duration = 160, Delay = 160, Ease = "linear", ImmediateRender = false };
        if (kind == "engine default")
            Presto.Defaults.ImmediateRender = false;
        AssertPlaysAsTheUIThread(kind switch
        {
            "exact" => parameters,
            "sampled" => parameters with { Ease = "outBack" },
            "reversed" => parameters with { Reversed = true },
            "reversed, one longer than the other" => new()
            {
                ["X"] = new TweenParams { From = 40, To = 20, Duration = 160 }, ["ScaleY"] = TweenValue.FromTo(.5, 1),
                Duration = 320, Delay = 96, Ease = "linear", Reversed = true, ImmediateRender = false,
            },
            "looped" => parameters with { Loop = 1, LoopDelay = 64 },
            "there and back" => parameters with { Loop = 1, Alternate = true },
            "without a delay" => parameters with { Delay = 0 },
            _ => parameters with { ImmediateRender = null },
        });
    }

    [AvaloniaFact]
    public void AWriteDuringTheDelayIsReadOnTheUIThreadAndNotOnTheCompositor()
    {
        var parameters = new AnimationParams { ["Opacity"] = .6, Duration = 160, Delay = 160, Ease = "linear", ImmediateRender = false };
        List<CardFrame> Play(AnimationThread thread) => PlayCard(thread, 22, (card, frame) =>
        {
            if (frame == 0)
            {
                PrestoAvalonia.Animate(card, parameters, thread);
                Commit(card);
            }
            if (frame == 4)
                card.Opacity = .2;
        });

        var uiThread = Play(AnimationThread.UIThread);
        var compositor = Play(AnimationThread.Compositor);

        // 16 ms past the delay: from .2 the card is mostly white, from 1 mostly red.
        AssertNear(Color.FromRgb(255, 194, 194), uiThread[10].Middle, 4);
        AssertNear(Color.FromRgb(255, 10, 10), compositor[10].Middle, 4);
        AssertNear(uiThread[^1].Middle, compositor[^1].Middle, 3);
    }

    private void AssertPlaysAsTheUIThread(AnimationParams parameters) => AssertDrawsAsTheUIThread(52, (card, frame) =>
    {
        if (frame != 0)
            return;
        PrestoAvalonia.Animate(card, parameters, PrestoAvalonia.GetThread(card));
        Commit(card);
    });
}
