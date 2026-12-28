using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Tests;

/// <summary>PAGE-TRANSITIONS-PLAN §4: <see cref="PrestoPageTransition.Start"/> on real hosts and on bare visuals.</summary>
public sealed class PageTransitionTests : CompositorTestBase
{
    private static AnimationBuilder FadeIn => Presto.Build().Opacity(from: 0).Duration(100).Ease("linear");

    private static AnimationBuilder FadeOut => Presto.Build().Opacity(0).Duration(100).Ease("linear");

    [AvaloniaFact]
    public void ASwapPlaysEnterOnTheNewPresenterAndExitOnTheOld()
    {
        var (host, first) = ShowHost(new PrestoPageTransition { Enter = FadeIn, Exit = FadeOut, Thread = AnimationThread.UIThread });
        var second = new Border { Background = Brushes.Green };
        Swap(host, second);

        Frames.Advance(50);

        Assert.InRange(Presenter(host, second).Opacity, 0.2, 0.8);
        Assert.InRange(Presenter(host, first).Opacity, 0.2, 0.8);
    }

    [AvaloniaFact]
    public void CompletionHidesTheOldPresenterBeforeRevertingAndLeavesNothingAnimated()
    {
        var (host, first) = ShowHost(new PrestoPageTransition { Enter = FadeIn, Exit = FadeOut, Thread = AnimationThread.UIThread });
        var second = new Border { Background = Brushes.Green };
        Swap(host, second);
        var (incoming, outgoing) = (Presenter(host, second), Presenter(host, first));
        var events = new List<string>();
        outgoing.PropertyChanged += (_, e) =>
        {
            if (e.Property == Visual.IsVisibleProperty || e.Property == Visual.OpacityProperty)
                events.Add(e.Property.Name);
        };

        Frames.Advance(120);
        events.Clear();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["IsVisible", "Opacity"], events);
        foreach (var presenter in new[] { incoming, outgoing })
        {
            Assert.False(presenter.IsAnimating(Visual.OpacityProperty));
            Assert.False(presenter.IsAnimating(Visual.RenderTransformProperty));
            Assert.False(presenter.IsAnimating(Visual.ZIndexProperty));
            Assert.Equal(1, presenter.Opacity);
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheIncomingHostsFirstFrameIsAtTheEntrancesStartValues(bool compositor)
    {
        var transition = new PrestoPageTransition { Enter = Presto.Build().Opacity(from: 0).Duration(300).Ease("linear"), Thread = compositor ? AnimationThread.Compositor : AnimationThread.UIThread };
        var host = new TransitioningContentControl { PageTransition = transition, Content = new Border { Background = Brushes.White } };
        var window = Show(host);
        window.Background = Brushes.White;
        Tick();

        host.Content = new Border { Background = Brushes.Red };
        window.UpdateLayout();
        Tick();

        Assert.Null(Extent(host, Colors.Red));
        Frames.Advance(400);
        Dispatcher.UIThread.RunJobs();
        Assert.True(Pump(() => Extent(host, Colors.Red) != null), "the incoming page never showed");
    }

    [AvaloniaFact]
    public void GoingBackPlaysTheForwardPairReversed()
    {
        var (from, to) = ShowPair();
        var transition = new PrestoPageTransition
        {
            Enter = Recipes.SlideIn(Edge.Right, distance: 100, duration: 100, ease: "linear"),
            Exit = Recipes.FadeOut(duration: 100, ease: "linear"),
            Thread = AnimationThread.UIThread,
        };

        _ = transition.Start(from, to, forward: false, CancellationToken.None);

        Assert.Equal(0, to.Opacity);
        Assert.Equal(0, X(from));
        Frames.Advance(50);
        Assert.InRange(X(from), 20, 80);
        Assert.InRange(to.Opacity, 0.2, 0.8);
    }

    [AvaloniaFact]
    public void GoingBackOnTheCompositorPlaysTheForwardPairReversed()
    {
        var (from, to) = ShowPair();
        var transition = new PrestoPageTransition
        {
            Enter = Recipes.SlideIn(Edge.Right, distance: 100, duration: 100, ease: "linear"),
            Exit = Recipes.FadeOut(duration: 100, ease: "linear"),
        };

        _ = transition.Start(from, to, forward: false, CancellationToken.None);

        var entering = (CompositorAnimation)CompositorRegistry.Holder(to, CompositorTrackKind.Opacity)!;
        var leaving = (CompositorAnimation)CompositorRegistry.Holder(from, CompositorTrackKind.Translation)!;
        Assert.Equal(0, entering.ScratchOf(to)!.Opacity);
        Assert.Equal(0, leaving.ScratchOf(from)!.X);
        Frames.Advance(50);
        Assert.InRange(leaving.ScratchOf(from)!.X, 20, 80);
    }

    [AvaloniaFact]
    public void GoingBackWithTheForwardPairNeverBlinksTheIncomingPage()
    {
        var (from, to) = ShowPair();
        from.IsVisible = false;
        WindowOf(to).Background = Brushes.White;
        var transition = new PrestoPageTransition
        {
            Enter = Presto.Build().X(from: 30).Opacity(from: 0).Duration(200).Ease("linear"),
            Exit = Presto.Build().Opacity(0).Duration(100).Ease("linear"),
        };

        var back = transition.Start(from, to, forward: false, CancellationToken.None);

        // Green over white keeps less red the more opaque it is.
        var arrived = false;
        for (var i = 0; i < 30 && !back.IsCompleted; i++)
        {
            Frames.Advance(Frame);
            Tick(Frame);
            Dispatcher.UIThread.RunJobs();
            var opacity = 1 - (Row(to, 100)[100].R / 255d);
            if (arrived)
                Assert.True(opacity > .9, $"the incoming page blinked back to {opacity} opacity");
            arrived |= opacity > .9;
        }
        Assert.True(arrived, "the incoming page never arrived");
        Assert.True(back.IsCompleted);
    }

    [AvaloniaFact]
    public void AnExplicitBackEnterWins()
    {
        var (from, to) = ShowPair();
        var transition = new PrestoPageTransition
        {
            Enter = Recipes.SlideIn(Edge.Right, distance: 100, duration: 100, ease: "linear"),
            Exit = Recipes.FadeOut(duration: 100, ease: "linear"),
            BackEnter = Recipes.SlideIn(Edge.Left, distance: 100, duration: 100, ease: "linear"),
            Thread = AnimationThread.UIThread,
        };

        _ = transition.Start(from, to, forward: false, CancellationToken.None);

        Assert.Equal(-100, X(to));
    }

    [AvaloniaTheory]
    [InlineData(true, 1, 0)]
    [InlineData(false, 0, 1)]
    public void IncomingAboveForwardStacksByDirection(bool forward, int incoming, int outgoing)
    {
        var (from, to) = ShowPair();
        var transition = new PrestoPageTransition { Enter = FadeIn, Exit = FadeOut, Thread = AnimationThread.UIThread };

        _ = transition.Start(from, to, forward, CancellationToken.None);

        Assert.Equal(incoming, to.ZIndex);
        Assert.Equal(outgoing, from.ZIndex);
        Assert.True(to.IsAnimating(Visual.ZIndexProperty));
    }

    [AvaloniaTheory]
    [InlineData(PageStacking.IncomingAbove, true, 1, 0)]
    [InlineData(PageStacking.IncomingAbove, false, 1, 0)]
    [InlineData(PageStacking.OutgoingAbove, true, 0, 1)]
    [InlineData(PageStacking.OutgoingAbove, false, 0, 1)]
    public void FixedStackingIgnoresTheDirection(PageStacking stacking, bool forward, int incoming, int outgoing)
    {
        var (from, to) = ShowPair();
        var transition = new PrestoPageTransition { Enter = FadeIn, Exit = FadeOut, Stacking = stacking, Thread = AnimationThread.UIThread };

        _ = transition.Start(from, to, forward, CancellationToken.None);

        Assert.Equal(incoming, to.ZIndex);
        Assert.Equal(outgoing, from.ZIndex);
        Assert.True(from.IsAnimating(Visual.ZIndexProperty));
    }

    [AvaloniaFact]
    public void StartWithAnAlreadyCanceledTokenTouchesNeitherHost()
    {
        var (from, to) = ShowPair();
        to.IsVisible = false;
        var transition = new PrestoPageTransition { Enter = FadeIn, Exit = FadeOut, Thread = AnimationThread.UIThread };

        var task = transition.Start(from, to, true, new CancellationToken(canceled: true));

        Assert.True(task.IsCompletedSuccessfully);
        Assert.False(to.IsVisible);
        Assert.Empty(Presto.GetAnimations(from));
        Assert.Empty(Presto.GetAnimations(to));
        Assert.False(from.IsAnimating(Visual.ZIndexProperty));
        Assert.False(to.IsAnimating(Visual.ZIndexProperty));
    }

    [AvaloniaFact]
    public void HostStackingWritesNothing()
    {
        var (from, to) = ShowPair();
        from.ZIndex = 5;
        var transition = new PrestoPageTransition { Enter = FadeIn, Exit = FadeOut, Stacking = PageStacking.Host, Thread = AnimationThread.UIThread };

        _ = transition.Start(from, to, true, CancellationToken.None);

        Assert.False(to.IsAnimating(Visual.ZIndexProperty));
        Assert.False(from.IsAnimating(Visual.ZIndexProperty));
        Assert.Equal(5, from.ZIndex);
    }

    [AvaloniaFact]
    public async Task ACanceledHostIsTakenOverFromWhereItStands()
    {
        var (a, b) = ShowPair();
        var transition = new PrestoPageTransition { Enter = FadeIn, Exit = FadeOut, Thread = AnimationThread.UIThread };
        using var first = new CancellationTokenSource();
        var firstTask = transition.Start(a, b, true, first.Token);
        Frames.Advance(50);
        var entered = b.Opacity;

        first.Cancel();
        var secondTask = transition.Start(b, a, true, CancellationToken.None);

        Assert.InRange(entered, 0.2, 0.8);
        Assert.Equal(entered, b.Opacity);
        Frames.Advance(16);
        Assert.True(b.Opacity < entered, "the mid-entrance host did not exit from where it stood");
        await firstTask;
        Assert.Equal(TaskStatus.RanToCompletion, firstTask.Status);

        Settle(() => secondTask.IsCompleted);
        await secondTask;
        foreach (var host in new[] { a, b })
        {
            Assert.False(host.IsAnimating(Visual.OpacityProperty));
            Assert.False(host.IsAnimating(Visual.ZIndexProperty));
        }
    }

    [AvaloniaFact]
    public void ASecondSwapMidTransitionTakesTheEnteringPresenterOverFromWhereItStands()
    {
        var (host, _) = ShowHost(new PrestoPageTransition { Enter = FadeIn, Exit = FadeOut, Thread = AnimationThread.UIThread });
        var second = new Border { Background = Brushes.Green };
        Swap(host, second);
        Frames.Advance(50);
        var entering = Presenter(host, second);
        var entered = entering.Opacity;

        Swap(host, new Border { Background = Brushes.Red });

        Assert.InRange(entered, 0.2, 0.8);
        Assert.Equal(entered, entering.Opacity);
        Frames.Advance(16);
        Assert.True(entering.Opacity < entered, "the mid-entrance presenter did not exit from where it stood");
        Settle(() => !entering.IsVisible);
        foreach (var presenter in host.GetVisualDescendants().OfType<ContentPresenter>())
        {
            Assert.False(presenter.IsAnimating(Visual.OpacityProperty));
            Assert.False(presenter.IsAnimating(Visual.ZIndexProperty));
        }
    }

    [AvaloniaFact]
    public async Task AnAnimationReplacingTheHostsFinishesTheTransition()
    {
        var (a, b) = ShowPair();
        var transition = new PrestoPageTransition { Enter = FadeIn, Exit = FadeOut, Thread = AnimationThread.UIThread };
        var task = transition.Start(a, b, true, CancellationToken.None);
        Frames.Advance(30);

        _ = Presto.Animate(a, new() { ["Opacity"] = 1, Duration = 1000 });
        _ = Presto.Animate(b, new() { ["Opacity"] = 1, Duration = 1000 });
        Tick();
        Dispatcher.UIThread.RunJobs();

        Assert.True(task.IsCompleted, "the transition waited on a host animation that was replaced");
        await task;
        Assert.False(a.IsVisible);
        Assert.False(a.IsAnimating(Visual.ZIndexProperty));
        Assert.False(b.IsAnimating(Visual.ZIndexProperty));
    }

    [AvaloniaFact]
    public async Task ACompositorAnimationReplacingTheHostsFinishesTheTransition()
    {
        var (a, b) = ShowPair();
        var transition = new PrestoPageTransition { Enter = FadeIn, Exit = FadeOut, Thread = AnimationThread.Compositor };
        var task = transition.Start(a, b, true, CancellationToken.None);
        Run(1);

        var replacing = new[] { a, b }.Select(host => host.AnimateOnCompositor(new() { ["Opacity"] = 1, Duration = 1000 })).ToArray();
        Dispatcher.UIThread.RunJobs();

        Assert.True(task.IsCompleted, "the transition waited on a host animation that was replaced");
        await task;
        Assert.False(a.IsVisible);
        Assert.False(a.IsAnimating(Visual.ZIndexProperty));
        Assert.False(b.IsAnimating(Visual.ZIndexProperty));
        Assert.All(replacing, animation => Assert.False(animation.Paused));
    }

    [AvaloniaFact]
    public void AnUnclaimedHostRevertsAfterOneFrame()
    {
        var (a, b) = ShowPair();
        var transition = new PrestoPageTransition { Enter = FadeIn, Exit = FadeOut, Thread = AnimationThread.UIThread };
        using var cancel = new CancellationTokenSource();
        _ = transition.Start(a, b, true, cancel.Token);
        Frames.Advance(50);

        cancel.Cancel();
        Assert.True(b.IsAnimating(Visual.OpacityProperty), "the canceled host reverted before a frame passed");
        Tick();
        Dispatcher.UIThread.RunJobs();

        foreach (var host in new[] { a, b })
        {
            Assert.False(host.IsAnimating(Visual.OpacityProperty));
            Assert.False(host.IsAnimating(Visual.ZIndexProperty));
            Assert.Equal(1, host.Opacity);
        }
    }

    [AvaloniaFact]
    public void EitherSideMayBeMissing()
    {
        var (from, to) = ShowPair();
        var transition = new PrestoPageTransition { Enter = FadeIn, Exit = FadeOut, Thread = AnimationThread.UIThread };

        var shown = transition.Start(null, to, true, CancellationToken.None);
        var dismissed = transition.Start(from, null, true, CancellationToken.None);
        Frames.Advance(50);

        Assert.InRange(to.Opacity, 0.2, 0.8);
        Assert.InRange(from.Opacity, 0.2, 0.8);
        Settle(() => shown.IsCompleted && dismissed.IsCompleted);
        Assert.True(shown.IsCompletedSuccessfully && dismissed.IsCompletedSuccessfully);
        Assert.False(from.IsVisible);
    }

    [AvaloniaFact]
    public void AutoRunsTransformAndOpacityOnTheCompositor()
    {
        var (from, to) = ShowPair();
        var transition = new PrestoPageTransition { Enter = Recipes.SlideIn(Edge.Right), Exit = Recipes.FadeOut() };

        _ = transition.Start(from, to, true, CancellationToken.None);

        Assert.IsType<CompositorAnimation>(CompositorRegistry.Holder(to, CompositorTrackKind.Translation));
        Assert.IsType<CompositorAnimation>(CompositorRegistry.Holder(from, CompositorTrackKind.Opacity));
        Assert.Empty(Presto.GetAnimations(to, "X"));
    }

    [AvaloniaFact]
    public void AutoFallsBackToTheUIThreadForBlur()
    {
        var (from, to) = ShowPair();
        var transition = new PrestoPageTransition { Enter = Recipes.BlurIn(), Exit = Recipes.FadeOut() };

        _ = transition.Start(from, to, true, CancellationToken.None);

        Assert.NotEmpty(Presto.GetAnimations(to, "Blur"));
        Assert.NotEmpty(Presto.GetAnimations(from, "Opacity"));
        Assert.Null(CompositorRegistry.Holder(from, CompositorTrackKind.Opacity));
    }

    [AvaloniaFact]
    public void AutoFallsBackToTheUIThreadForABrushAHostCannotCarry()
    {
        var (from, to) = ShowPair();
        to.Background = new ImageBrush();
        var transition = new PrestoPageTransition { Enter = Presto.Build().Property("Background", to: "#ff0000", from: "#00ff00").Duration(100).Ease("linear"), Exit = FadeOut };

        _ = transition.Start(from, to, true, CancellationToken.None);

        Assert.NotEmpty(Presto.GetAnimations(from, "Opacity"));
        Assert.Null(CompositorRegistry.Holder(from, CompositorTrackKind.Opacity));
        Assert.Null(CompositorRegistry.Holder(to, CompositorTrackKind.Brush, Border.BackgroundProperty));
    }

    [AvaloniaFact]
    public void ForcingTheCompositorWithBlurThrows()
    {
        var (from, to) = ShowPair();
        var transition = new PrestoPageTransition { Enter = Recipes.BlurIn(), Thread = AnimationThread.Compositor };

        Assert.Throws<NotSupportedException>(() => { _ = transition.Start(from, to, true, CancellationToken.None); });
    }

    [AvaloniaFact]
    public void ACompositorTakeOverStartsWhereTheCanceledSlideStood()
    {
        var (a, b) = ShowPair();
        var transition = new PrestoPageTransition
        {
            Enter = Presto.Build().X(from: 100).Duration(100).Ease("linear"),
            Exit = Presto.Build().X(-100).Duration(100).Ease("linear"),
        };
        using var first = new CancellationTokenSource();
        _ = transition.Start(a, b, true, first.Token);
        Frames.Advance(50);

        first.Cancel();
        _ = transition.Start(b, a, true, CancellationToken.None);

        var exit = (CompositorAnimation)CompositorRegistry.Holder(b, CompositorTrackKind.Translation)!;
        Assert.InRange(exit.ScratchOf(b)!.X, 20, 80);
    }

    [AvaloniaFact]
    public async Task ACompositorRunTakesOverAUIThreadRunWithoutDrawingItsOffsetTwice()
    {
        var page = ShowPage();
        var blur = new PrestoPageTransition { Enter = Presto.Build().X(from: 100).Opacity(from: 0).Blur(from: 2).Duration(100).Ease("linear") };
        using var first = new CancellationTokenSource();
        _ = blur.Start(null, page, true, first.Token);
        Frames.Advance(50);
        var stood = (X: X(page), page.Opacity);

        first.Cancel();
        var second = new PrestoPageTransition { Exit = HeldMove.X(-100).Opacity(0) }.Start(page, null, true, CancellationToken.None);
        Tick();

        Assert.InRange(stood.X, 20, 80);
        AssertDrawnAt(page, stood.X, stood.Opacity);
        _ = ((CompositorAnimation)CompositorRegistry.Holder(page, CompositorTrackKind.Translation)!).Complete();
        Settle(() => second.IsCompleted);
        await second;
        AssertNothingAnimated(page);
    }

    [AvaloniaFact]
    public async Task AUIThreadRunTakesOverACompositorRunFromWhereItsMirrorStood()
    {
        var page = ShowPage();
        var slide = new PrestoPageTransition { Enter = Presto.Build().X(from: 100).Opacity(from: 0).Duration(100).Ease("linear") };
        using var first = new CancellationTokenSource();
        _ = slide.Start(null, page, true, first.Token);
        Frames.Advance(50);
        var mirror = ((CompositorAnimation)CompositorRegistry.Holder(page, CompositorTrackKind.Translation)!).ScratchOf(page)!;
        var stood = (mirror.X, mirror.Opacity);

        first.Cancel();
        var blur = new PrestoPageTransition { Exit = Presto.Build().X(-100).Opacity(0).Blur(2).Duration(100).Ease("linear") };
        var second = blur.Start(page, null, true, CancellationToken.None);
        Tick();

        Assert.InRange(stood.X, 20, 80);
        AssertDrawnAt(page, stood.X, stood.Opacity);
        Frames.Advance(50);
        Tick();
        AssertDrawnAt(page, X(page), page.Opacity);
        Settle(() => second.IsCompleted);
        await second;
        AssertNothingAnimated(page);
    }

    [AvaloniaFact]
    public async Task AUIThreadRunTakesOverACompositorScrimFromWhereItStood()
    {
        var page = ShowPage();
        var dim = new PrestoPageTransition { Exit = Presto.Build().Scrim(1).Duration(100).Ease("linear") };
        using var first = new CancellationTokenSource();
        _ = dim.Start(page, null, true, first.Token);
        Frames.Advance(50);
        var stood = ((CompositorAnimation)CompositorRegistry.Holder(page, CompositorTrackKind.Scrim)!).ScratchOf(page)!.Scrim;

        first.Cancel();
        var undim = new PrestoPageTransition { Enter = Presto.Build().Scrim(0).Blur(from: 2).Duration(100).Ease("linear") };
        var second = undim.Start(null, page, true, CancellationToken.None);
        Tick();

        Assert.InRange(stood, .2, .8);
        Assert.Null(CompositorRegistry.Holder(page, CompositorTrackKind.Scrim));
        Assert.Equal(stood, (double)Presto.Get(page, "Scrim")!, 2);
        Assert.InRange(Dimmed(page), stood - .16, stood + .16);
        Frames.Advance(50);
        Tick();
        Assert.InRange((double)Presto.Get(page, "Scrim")!, .01, stood - .1);
        Assert.InRange(Dimmed(page), 0, stood - .1);
        Settle(() => second.IsCompleted);
        await second;
        Assert.Null(ElementComposition.GetElementChildVisual(page));
        AssertNothingAnimated(page);
    }

    [AvaloniaFact]
    public async Task ACompositorRunTakesOverAUIThreadScrimWithoutDrawingItTwice()
    {
        var page = ShowPage();
        var dim = new PrestoPageTransition { Exit = Presto.Build().Scrim(1).Duration(100).Ease("linear"), Thread = AnimationThread.UIThread };
        using var first = new CancellationTokenSource();
        _ = dim.Start(page, null, true, first.Token);
        Frames.Advance(50);
        var stood = (double)Presto.Get(page, "Scrim")!;
        var overlay = ElementComposition.GetElementChildVisual(page);

        first.Cancel();
        var second = new PrestoPageTransition { Enter = HeldMove.Scrim(0) }.Start(null, page, true, CancellationToken.None);
        Tick();

        Assert.InRange(stood, .2, .8);
        Assert.NotNull(overlay);
        Assert.Same(overlay, ElementComposition.GetElementChildVisual(page));
        var held = Assert.IsType<CompositorAnimation>(CompositorRegistry.Holder(page, CompositorTrackKind.Scrim));
        Assert.Empty(Presto.GetAnimations(page));
        Assert.Equal(stood, (double)Presto.Get(page, "Scrim")!, 2);
        Assert.InRange(Dimmed(page), stood - .16, stood + .16);
        _ = held.Complete();
        Settle(() => second.IsCompleted);
        await second;
        Assert.Null(ElementComposition.GetElementChildVisual(page));
        Assert.Null(CompositorRegistry.Holder(page, CompositorTrackKind.Scrim));
        AssertNothingAnimated(page);
    }

    [AvaloniaFact]
    public void AUIThreadRunTakesOverACompositorBrushFromWhereItsMirrorStood()
    {
        var page = ShowPage();
        var recolor = new PrestoPageTransition { Enter = Presto.Build().Property("Background", "#0000ff").Duration(100).Ease("linear") };
        using var first = new CancellationTokenSource();
        _ = recolor.Start(null, page, true, first.Token);
        Frames.Advance(50);
        var stood = Assert.IsType<SolidColorBrush>(CompositorScratch.Mirrored(page, Border.BackgroundProperty)).Color;

        first.Cancel();
        _ = new PrestoPageTransition { Exit = Presto.Build().Blur(2).Duration(100).Ease("linear") }.Start(page, null, true, CancellationToken.None);

        Assert.NotEqual(Colors.Red, stood);
        Assert.NotEqual(Colors.Blue, stood);
        Assert.Equal(stood, Assert.IsAssignableFrom<ISolidColorBrush>(page.Background).Color);
        Assert.Null(CompositorRegistry.Holder(page, CompositorTrackKind.Brush, Border.BackgroundProperty));
    }

    [AvaloniaTheory]
    [InlineData("shared axis", AnimationThread.UIThread)]
    [InlineData("shared axis", AnimationThread.PreferCompositor)]
    [InlineData("fade through", AnimationThread.UIThread)]
    [InlineData("fade through", AnimationThread.PreferCompositor)]
    [InlineData("push", AnimationThread.UIThread)]
    [InlineData("push", AnimationThread.PreferCompositor)]
    [InlineData("slide", AnimationThread.UIThread)]
    [InlineData("slide", AnimationThread.PreferCompositor)]
    [InlineData("no back pair", AnimationThread.UIThread)]
    [InlineData("no back pair", AnimationThread.PreferCompositor)]
    public void AReturningPageMovesFromWhereItStandsToRest(string pair, AnimationThread thread)
    {
        var transition = pair switch
        {
            "shared axis" => Recipes.PageSharedAxis(PageAxis.X, distance: 60, duration: 200, ease: Eases.None),
            "fade through" => Recipes.PageFadeThrough(duration: 200, ease: Eases.None),
            "push" => Recipes.PagePush(Edge.Right, duration: 200, ease: Eases.None),
            "slide" => Recipes.PageSlide(Edge.Right, duration: 200, ease: Eases.None),
            _ => new PrestoPageTransition { Enter = Presto.Build().X(from: 100).Duration(200).Ease("linear"), Exit = Presto.Build().X(-100).Opacity(0).Duration(200).Ease("linear") },
        };
        transition.Thread = thread;
        var page = ShowPage();
        using var first = new CancellationTokenSource();
        _ = transition.Start(page, null, true, first.Token);
        Run(2);
        var stood = Drawn(page);

        first.Cancel();
        var back = transition.Start(null, page, false, CancellationToken.None);

        Assert.NotEqual([0, 0, 0, 0], stood);
        Assert.Equal(stood, Drawn(page));
        Tick();
        AssertDrawnAt(page, stood[0], 1 - stood[2]);
        Assert.Equal(thread == AnimationThread.UIThread, Holders(page).Count == 0);
        var last = stood;
        while (!back.IsCompleted)
        {
            Frames.Advance(Frame);
            var now = Drawn(page);
            for (var i = 0; i < now.Length; i++)
                Assert.InRange(Math.Abs(now[i]), Math.Abs(last[i]) - (Math.Abs(stood[i]) * .3) - .001, Math.Abs(last[i]) + .001);
            last = now;
            Tick(Frame);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.All(last, away => Assert.Equal(0, away, 3));
        AssertNothingLeft(page);
        Assert.Equal(0, (double)Presto.Get(page, "Scrim")!);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public async Task AReturningPageUnderAnotherTransitionBringsEveryPropertyToRest(AnimationThread thread)
    {
        var page = ShowPage();
        var push = new PrestoPageTransition { Exit = Presto.Build().X(-100).Scrim(.4).Duration(100).Ease("linear"), Thread = thread };
        using var first = new CancellationTokenSource();
        _ = push.Start(page, null, true, first.Token);
        Frames.Advance(50);
        var stood = Drawn(page);

        first.Cancel();
        var back = new PrestoPageTransition { Enter = Presto.Build().Opacity(from: 0).Duration(200).Ease("linear"), Thread = thread }
            .Start(null, page, true, CancellationToken.None);

        Assert.InRange(stood[0], -80, -20);
        Assert.Equal(stood, Drawn(page));
        Frames.Advance(100);
        var halfway = Drawn(page);
        Assert.InRange(halfway[0] / stood[0], .3, .6);
        Assert.InRange(halfway[3] / stood[3], .3, .6);
        Assert.Equal(0, halfway[2]);
        Settle(() => back.IsCompleted);
        await back;
        AssertNothingLeft(page);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public async Task AReturnInterruptedAgainLeavesFromWhereItStands(AnimationThread thread)
    {
        var page = ShowPage();
        var transition = new PrestoPageTransition { Enter = SlideIn, Exit = Presto.Build().X(-100).Opacity(0).Duration(100).Ease("linear"), Thread = thread };
        using var first = new CancellationTokenSource();
        using var second = new CancellationTokenSource();
        _ = transition.Start(page, null, true, first.Token);
        Frames.Advance(60);
        first.Cancel();
        _ = transition.Start(null, page, true, second.Token);
        Frames.Advance(30);
        var stood = Drawn(page);

        second.Cancel();
        var leave = transition.Start(page, null, true, CancellationToken.None);

        Assert.InRange(stood[0], -60, -10);
        Assert.Equal(stood, Drawn(page));
        Frames.Advance(50);
        Assert.True(Drawn(page)[0] < stood[0], "the page did not leave from where it stood");
        Settle(() => leave.IsCompleted);
        await leave;
        Assert.False(page.IsVisible);
        page.IsVisible = true;
        TickFor(Frame * 2);
        AssertNothingLeft(page);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AReturnWithoutABackPairPlaysTheExitsEaseReversed(AnimationThread thread)
    {
        var page = ShowPage();
        var transition = new PrestoPageTransition { Exit = Presto.Build().X(-100).Duration(200).Ease("inCubic"), Thread = thread };
        using var first = new CancellationTokenSource();
        _ = transition.Start(page, null, true, first.Token);
        Frames.Advance(180);
        var stood = Drawn(page)[0];

        first.Cancel();
        _ = transition.Start(null, page, false, CancellationToken.None);
        Frames.Advance(100);

        Assert.InRange(Drawn(page)[0] / stood, .05, .2);
    }

    [AvaloniaFact]
    public void AReturningPagePlaysAKeyframedEntranceAsOneTween()
    {
        var page = ShowPage();
        using var first = new CancellationTokenSource();
        _ = new PrestoPageTransition { Exit = Presto.Build().X(-100).Y(-100).Duration(100).Ease("linear") }.Start(page, null, true, first.Token);
        Frames.Advance(50);
        var stood = Drawn(page);
        first.Cancel();

        var keyed = Presto.Build().Keyframes(keys => keys.At(50, frame => frame.X(300)).At(100, frame => frame.X(0)))
            .Y(keys => keys.To(300).To(0)).Duration(200).Ease("linear");
        _ = new PrestoPageTransition { Enter = keyed }.Start(null, page, true, CancellationToken.None);

        Assert.Equal(stood, Drawn(page));
        Frames.Advance(100);
        Assert.InRange(Drawn(page)[0] / stood[0], .3, .6);
        Assert.InRange(Drawn(page)[1] / stood[1], .3, .6);
        Assert.Throws<NotSupportedException>(() => { _ = new PrestoPageTransition { Enter = keyed, Thread = AnimationThread.Compositor }.Start(null, page, true, CancellationToken.None); });
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.PreferCompositor)]
    [InlineData(AnimationThread.Compositor)]
    public async Task APropertyTheCompositorCannotPlayBringsTheReturnToTheUIThread(AnimationThread thread)
    {
        var (page, other) = ShowPair();
        using var first = new CancellationTokenSource();
        _ = new PrestoPageTransition { Exit = Presto.Build().Blur(10).Opacity(0).Duration(100).Ease("linear") }.Start(page, other, true, first.Token);
        Frames.Advance(50);
        var (blur, opacity) = ((double)Presto.Get(page, "Blur")!, page.Opacity);

        first.Cancel();
        var back = new PrestoPageTransition { Enter = FadeIn, Exit = FadeOut, Thread = thread }.Start(other, page, true, CancellationToken.None);

        Assert.InRange(blur, 2, 8);
        Assert.Equal(opacity, OpacityOf(page), 5);
        var forced = thread == AnimationThread.Compositor;
        Assert.Equal(forced ? 0 : blur, (double)Presto.Get(page, "Blur")!, 5);
        Assert.All(new[] { page, other }, host => Assert.Equal(forced, CompositorRegistry.Holder(host, CompositorTrackKind.Opacity) != null));
        Settle(() => back.IsCompleted);
        await back;
        TickFor(Frame * 2);
        Assert.Null(page.Effect);
        AssertNothingLeft(page);
    }

    [AvaloniaTheory]
    [InlineData("no builder")]
    [InlineData("excluded effect")]
    [InlineData("brush without a codec")]
    public void WhatAReturningPageCannotPlayGoesToRestAtOnce(string cause)
    {
        var page = ShowPage();
        var image = new ImageBrush();
        page.Background = image;
        var exit = Presto.Build().Blur(10).Property("Background", to: "#ff0000", from: "#00ff00").Duration(100).Ease("linear");
        using var first = new CancellationTokenSource();
        _ = new PrestoPageTransition { Exit = exit }.Start(page, null, true, first.Token);
        Frames.Advance(50);
        first.Cancel();

        _ = new PrestoPageTransition
        {
            Enter = cause switch
            {
                "no builder" => null,
                "excluded effect" => Presto.Build().ShadowBlur(from: 20).Duration(100),
                _ => FadeIn,
            }
        }.Start(null, page, true, CancellationToken.None);

        Assert.Same(image, page.Background);
        Assert.Equal(cause == "brush without a codec", page.Effect is BlurEffect);
    }

    [AvaloniaFact]
    public void ASharedAxisScaleOnTheCompositorHonorsTheHostsOrigin()
    {
        var (from, to) = ShowPair();
        from.IsVisible = false;
        to.Background = Brushes.Red;
        to.RenderTransformOrigin = RelativePoint.TopLeft;
        ((Window)TopLevel.GetTopLevel(to)!).Background = Brushes.White;

        _ = Recipes.PageSharedAxis(PageAxis.Z).Start(null, to, true, CancellationToken.None);

        var far = new Rect(to.Bounds.Width - 2, to.Bounds.Height - 2, 2, 2);
        Assert.True(Pump(() => CountPixels(to, new Rect(0, 0, 2, 2), Colors.White) > 0 && CountPixels(to, far, Colors.White) == 0),
            "the incoming page did not grow from its top left corner");
    }

    [AvaloniaTheory]
    [InlineData(PageAxis.X)]
    [InlineData(PageAxis.Y)]
    public void ASharedAxisMovesBothPagesForTheWholeDuration(PageAxis axis)
    {
        var (from, to) = ShowPair();
        var transition = Recipes.PageSharedAxis(axis, distance: 40, duration: 200, ease: Eases.None);
        transition.Thread = AnimationThread.UIThread;
        double At(Visual host) => Convert.ToDouble(PrestoAvalonia.Get(host, axis.ToString()));

        var forward = transition.Start(from, to, forward: true, CancellationToken.None);

        Assert.Equal(40, At(to));
        Frames.Advance(100);
        Assert.InRange(At(to), 15, 25);
        Assert.InRange(At(from), -25, -15);
        Frames.Advance(80);
        Assert.InRange(At(to), 1, 8);
        Assert.InRange(At(from), -39, -32);
        Settle(() => forward.IsCompleted);

        _ = transition.Start(to, from, forward: false, CancellationToken.None);

        Assert.Equal(-40, At(from));
        Frames.Advance(100);
        Assert.InRange(At(from), -25, -15);
        Assert.InRange(At(to), 15, 25);
    }

    [AvaloniaFact]
    public void UpdateSeeksBothSidesOnTheUIThread()
    {
        var (from, to) = ShowPair();
        var transition = new PrestoPageTransition { Enter = SlideIn, Exit = FadeOut };

        transition.Update(0.5, from, to, true, 0, []);

        Assert.Equal(50, X(to), 3);
        Assert.Equal(0.5, from.Opacity, 3);
        Assert.Null(CompositorRegistry.Holder(to, CompositorTrackKind.Translation));
        Assert.Equal(1, to.ZIndex);
        transition.Update(0.25, from, to, true, 0, []);
        Assert.Equal(75, X(to), 3);
    }

    [AvaloniaFact]
    public void UpdateMovesAnEasedSlideInProportionToTheProgress()
    {
        var (from, to) = ShowPair();
        var eased = new PrestoPageTransition
        {
            Enter = Presto.Build().X(from: 100).Duration(100).Ease(Eases.OutCubic).PlaybackEase(Eases.InQuad),
            Exit = Presto.Build().X(-100, ease: Eases.OutBack()).Y(keys => keys.To(50, ease: Eases.OutQuart).To(100, ease: Eases.InQuart)).Duration(100),
        };
        var sprung = new PrestoPageTransition { Enter = Presto.Build().X(from: 100).Ease(Springs.Bouncy) };

        eased.Update(0.25, from, to, true, 0, []);

        Assert.Equal(75, X(to), 3);
        Assert.Equal(-25, X(from), 3);
        Assert.Equal(25, Convert.ToDouble(PrestoAvalonia.Get(from, "Y")), 3);
        eased.Update(0.75, from, to, true, 0, []);
        Assert.Equal(25, X(to), 3);
        Assert.Equal(75, Convert.ToDouble(PrestoAvalonia.Get(from, "Y")), 3);

        sprung.Update(0.25, null, to, true, 0, []);
        Assert.Equal(75, X(to), 3);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void UpdateKeepsStagedFadesStaged(bool sharedAxis)
    {
        var (from, to) = ShowPair();
        var transition = sharedAxis ? Recipes.PageSharedAxis(PageAxis.X) : Recipes.PageFadeThrough();

        foreach (var (progress, outgoing, incoming) in new[] { (.15, .5, 0d), (.3, 0, 0), (.65, 0, .5), (1, 0, 1), (.15, .5, 0) })
        {
            transition.Update(progress, from, to, true, 0, []);

            Assert.Equal(outgoing, from.Opacity, 3);
            Assert.Equal(incoming, to.Opacity, 3);
        }
    }

    [AvaloniaFact]
    public void ResetRevertsWhatUpdateApplied()
    {
        var (from, to) = ShowPair();
        var transition = new PrestoPageTransition { Enter = SlideIn, Exit = FadeOut };
        transition.Update(0.5, from, to, true, 0, []);

        transition.Reset(from);
        transition.Reset(to);

        Assert.Equal(0, X(to));
        Assert.Equal(1, from.Opacity);
        Assert.False(to.IsAnimating(Visual.ZIndexProperty));
        Assert.False(from.IsAnimating(Visual.OpacityProperty));
    }

    [AvaloniaFact]
    public void ResettingEitherHostOfTheProgressRunReleasesBoth()
    {
        var (from, to) = ShowPair();
        var transition = new PrestoPageTransition { Enter = SlideIn, Exit = FadeOut };
        transition.Update(0.5, from, to, true, 0, []);
        transition.Update(1, from, to, true, 0, []);

        transition.Reset(from);

        Assert.False(to.IsAnimating(Visual.ZIndexProperty));
        Assert.False(to.IsAnimating(Visual.RenderTransformProperty));
        Assert.Equal(1, from.Opacity);
    }

    [AvaloniaFact]
    public void UpdateIgnoresThePageLength()
    {
        var (from, to) = ShowPair();
        var transition = new PrestoPageTransition { Enter = SlideIn, Exit = FadeOut };

        transition.Update(0.5, from, to, true, 640, []);

        Assert.Equal(50, X(to), 3);
        Assert.Equal(0.5, from.Opacity, 3);
    }

    [AvaloniaFact]
    public void UpdateWithAnotherPairRevertsThePreviousRun()
    {
        var (a, b, c, d) = (new Border(), new Border(), new Border(), new Border());
        Show(new Grid { Children = { a, b, c, d } });
        var transition = new PrestoPageTransition { Enter = SlideIn, Exit = FadeOut };
        transition.Update(0.5, a, b, true, 0, []);

        transition.Update(0.5, c, d, true, 0, []);

        Assert.Equal(1, a.Opacity);
        Assert.Equal(0, X(b));
        Assert.False(b.IsAnimating(Visual.ZIndexProperty));
        Assert.Equal(0.5, c.Opacity, 3);
        Assert.Equal(50, X(d), 3);
    }

    [AvaloniaFact]
    public void HostsSharingATransitionSeekIndependently()
    {
        var (a, b, c, d, e) = (new Border(), new Border(), new Border(), new Border(), new Border());
        Show(new StackPanel { Children = { new Grid { Children = { a, b, e } }, new Grid { Children = { c, d } } } });
        var transition = new PrestoPageTransition { Enter = SlideIn, Exit = FadeOut };

        transition.Update(0.5, a, b, true, 0, []);
        transition.Update(0.25, c, d, true, 0, []);
        Assert.Equal(50, X(b), 3);
        Assert.Equal(0.5, a.Opacity, 3);
        Assert.Equal(75, X(d), 3);

        transition.Update(0.25, a, e, true, 0, []);
        Assert.Equal(0, X(b));
        Assert.Equal(75, X(e), 3);
        Assert.Equal(75, X(d), 3);
        Assert.Equal(0.75, c.Opacity, 3);

        transition.Reset(e);
        Assert.Equal(0, X(e));
        Assert.Equal(1, a.Opacity);
        Assert.Equal(75, X(d), 3);
        Assert.Equal(0.75, c.Opacity, 3);
    }

    [AvaloniaFact]
    public void UpdateAfterAStartTookAHostOverStopsThatStartAndSeeksAfresh()
    {
        var (a, b, c) = (new Border(), new Border(), new Border());
        Show(new Grid { Children = { a, b, c } });
        var transition = new PrestoPageTransition { Enter = SlideIn, Exit = FadeOut, Thread = AnimationThread.UIThread };
        transition.Update(0.5, a, b, true, 0, []);
        _ = transition.Start(b, c, true, CancellationToken.None);
        Frames.Advance(30);

        transition.Update(0.25, a, b, true, 0, []);
        Frames.Advance(50);

        Assert.Equal(75, X(b), 3);
        Assert.Equal(1, b.Opacity, 3);
        Assert.Equal(0.75, a.Opacity, 3);
    }

    [AvaloniaFact]
    public void UpdateSeeksAHostARunningStartHoldsFromItsBaseValues()
    {
        var (a, b, c) = (new Border(), new Border(), new Border());
        Show(new Grid { Children = { a, b, c } });
        var transition = new PrestoPageTransition { Enter = SlideIn, Exit = FadeOut, Thread = AnimationThread.UIThread };
        _ = transition.Start(a, b, true, CancellationToken.None);
        Frames.Advance(50);
        Assert.InRange(a.Opacity, 0.3, 0.7);

        transition.Update(0.25, a, c, true, 0, []);

        Assert.Equal(0.75, a.Opacity, 3);
    }

    [AvaloniaFact]
    public void UpdateWithVisibleItemsChangesNothing()
    {
        var (from, to) = ShowPair();
        var transition = new PrestoPageTransition { Enter = SlideIn, Exit = FadeOut };

        transition.Update(0.5, from, to, true, 0, [new PageTransitionItem(0, from, 0), new PageTransitionItem(1, to, 1)]);

        Assert.Equal(1, from.Opacity);
        Assert.Equal(0, X(to));
        Assert.False(to.IsAnimating(Visual.ZIndexProperty));
    }

    [AvaloniaFact]
    public void ACarouselSelectionChangeRunsTheTransitionEndToEnd()
    {
        var carousel = new Carousel
        {
            PageTransition = new PrestoPageTransition { Enter = FadeIn, Exit = FadeOut, Thread = AnimationThread.UIThread },
            ItemsSource = new[] { "one", "two" },
        };
        var window = Show(carousel);
        var first = carousel.ContainerFromIndex(0)!;

        carousel.SelectedIndex = 1;
        window.UpdateLayout();
        Frames.Advance(50);
        var second = carousel.ContainerFromIndex(1)!;
        Assert.InRange(second.Opacity, 0.2, 0.8);
        Assert.InRange(first.Opacity, 0.2, 0.8);
        Settle(() => !first.IsVisible);

        Assert.False(first.IsVisible);
        foreach (var container in new[] { first, second })
        {
            Assert.Equal(1, container.Opacity);
            Assert.False(container.IsAnimating(Visual.OpacityProperty));
            Assert.False(container.IsAnimating(Visual.ZIndexProperty));
        }
    }

    [AvaloniaFact]
    public async Task ANavigationPagePushAndPopRunTheTransitionAndKeepItsOwnValues()
    {
        var navigation = new NavigationPage { PageTransition = new PrestoPageTransition { Enter = FadeIn, Exit = FadeOut, Thread = AnimationThread.UIThread } };
        Show(navigation);
        await navigation.PushAsync(new ContentPage { Content = new Border { Background = Brushes.Blue } });
        var root = PagePresenter(navigation);

        var push = navigation.PushAsync(new ContentPage { Content = new Border { Background = Brushes.Green } });
        Settle(() => push.IsCompleted);
        await push;
        var pushed = PagePresenter(navigation);
        Assert.NotSame(root, pushed);
        AssertNavigationValues(pushed, zIndex: 1, root);

        var pop = navigation.PopAsync();
        Settle(() => pop.IsCompleted);
        await pop;
        Assert.Same(root, PagePresenter(navigation));
        AssertNavigationValues(root, zIndex: 0, pushed);
    }

    [AvaloniaFact]
    public async Task APageCoverPresentsAndDismissesANavigationPageModal()
    {
        var cover = Recipes.PageCover(duration: 100, ease: Eases.None);
        cover.Thread = AnimationThread.UIThread;
        var navigation = new NavigationPage { ModalTransition = cover };
        Show(navigation);
        await navigation.PushAsync(new ContentPage { Content = new Border { Background = Brushes.Blue } });
        ContentPresenter Modal() => navigation.GetVisualDescendants().OfType<ContentPresenter>().Single(p => p.Name == "PART_ModalPresenter");
        double Y(Visual host) => Convert.ToDouble(PrestoAvalonia.Get(host, "Y"));

        var present = navigation.PushModalAsync(new ContentPage { Content = new Border { Background = Brushes.Green } });
        Frames.Advance(50);

        var height = Modal().GetVisualParent()!.Bounds.Height;
        Assert.InRange(Y(Modal()), height * .2, height * .8);
        Settle(() => present.IsCompleted);
        await present;
        Assert.True(Modal().IsVisible);
        Assert.Null(Modal().RenderTransform);

        var dismiss = navigation.PopModalAsync();
        Frames.Advance(50);

        Assert.InRange(Y(Modal()), height * .2, height * .8);
        Settle(() => dismiss.IsCompleted);
        await dismiss;
        Assert.False(Modal().IsVisible);
        Assert.Null(Modal().RenderTransform);
    }

    private static ContentPresenter PagePresenter(NavigationPage navigation) =>
        navigation.GetVisualDescendants().OfType<ContentPresenter>()
            .Single(p => p.Name is "PART_PagePresenter" or "PART_PageBackPresenter" && p.IsVisible);

    private static void AssertNavigationValues(ContentPresenter current, int zIndex, ContentPresenter previous)
    {
        Assert.False(previous.IsVisible);
        Assert.Equal(zIndex, current.ZIndex);
        foreach (var presenter in new[] { current, previous })
        {
            Assert.Equal(1, presenter.Opacity);
            Assert.Null(presenter.RenderTransform);
            Assert.False(presenter.IsAnimating(Visual.OpacityProperty));
            Assert.False(presenter.IsAnimating(Visual.ZIndexProperty));
        }
    }

    private (TransitioningContentControl Host, object First) ShowHost(PrestoPageTransition transition)
    {
        var first = new Border { Background = Brushes.Blue };
        var host = new TransitioningContentControl { PageTransition = transition, Content = first };
        Show(host);
        return (host, first);
    }

    private static ContentPresenter Presenter(TransitioningContentControl host, object? content) =>
        host.GetVisualDescendants().OfType<ContentPresenter>().Single(p => p.Content == content);

    private static Border ShowPage()
    {
        var page = new Border { Background = Brushes.Red };
        Show(page).Background = Brushes.White;
        Tick();
        return page;
    }

    // Red over white loses green in proportion to opacity; a blurred edge sits at half that loss.
    private static void AssertDrawnAt(Border page, double x, double opacity)
    {
        var alpha = Row(page, (int)page.Bounds.Height / 2).Take((int)page.Bounds.Width).Select(c => 1 - (c.G / 255.0)).ToArray();
        var drawnOpacity = alpha.Max();
        var covered = alpha.Select(a => a >= drawnOpacity / 2).ToArray();
        var drawnX = covered[0] ? Array.LastIndexOf(covered, true) + 1 - alpha.Length : Array.IndexOf(covered, true);

        // One frame of a 100 ms linear run moves the page 16 px and its opacity by 0.16.
        Assert.InRange(drawnX, x - 16, x + 16);
        Assert.InRange(drawnOpacity, opacity - 0.16, opacity + 0.16);
    }

    // How far the page is drawn from rest, on either thread: X, Y, transparency and scrim.
    private static double[] Drawn(Border page)
    {
        var mirror = MirrorOf(page);
        return [mirror.X, mirror.Y, 1 - mirror.Opacity, mirror.Scrim];
    }
    private static double Dimmed(Border page) => 1 - (Row(page, (int)page.Bounds.Height / 2)[(int)page.Bounds.Width / 2].R / 255.0);

    private static void AssertNothingAnimated(Border page)
    {
        Assert.Null(page.RenderTransform);
        Assert.Null(page.Effect);
        Assert.False(page.IsAnimating(Visual.OpacityProperty));
        Assert.Null(CompositorRegistry.Holder(page, CompositorTrackKind.Translation));
        Assert.Null(CompositorRegistry.Holder(page, CompositorTrackKind.Opacity));
        Assert.Equal(1, page.Opacity);
    }

    private static (Border From, Border To) ShowPair()
    {
        var from = new Border { Background = Brushes.Blue };
        var to = new Border { Background = Brushes.Green };
        Show(new Grid { Children = { from, to } });
        Tick();
        return (from, to);
    }
}
