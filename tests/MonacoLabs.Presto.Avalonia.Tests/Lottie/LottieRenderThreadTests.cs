using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using MonacoLabs.Presto.Lottie;
using MonacoLabs.Presto.Lottie.Prebuilt;

namespace MonacoLabs.Presto.Tests.Lottie;

/// <summary>A <see cref="LottieView.Playback"/> played by the render loop rather than by the UI-thread engine.</summary>
public sealed class LottieRenderThreadTests : CompositorTestBase
{
    private static readonly LottiePlayback Once = new() { Loop = false, Speed = 4 };

    private int _completed;

    private LottieView View(LottiePlayback? playback)
    {
        var view = new LottieView { Composition = LottieViewTests.Bar(), Playback = playback };
        view.PlaybackCompleted += (_, _) =>
        {
            Assert.True(Dispatcher.UIThread.CheckAccess());
            _completed++;
        };
        return view;
    }

    private LottieView Playing(LottiePlayback? playback = null) => LottieViewTests.Place(View(playback ?? new()));

    // The bar's left edge, 8 px per frame drawn, or -1 when the rendered frame has no bar.
    private static double Left(LottieView view) => Extent(view, Colors.Red)?.Left ?? -1;

    private static double Moved(LottieView view)
    {
        Assert.True(Pump(() => Left(view) >= 20), "render-thread playback never advanced");
        return Left(view);
    }

    private static double Holds(LottieView view)
    {
        Tick();
        var left = Left(view);
        TickFor(100);
        Assert.Equal(left, Left(view));
        return left;
    }

    // The bar's left edge in a snapshot of the view, or -1 when the snapshot has no bar.
    private static double SnapshotLeft(LottieView view)
    {
        using var bitmap = new RenderTargetBitmap(new PixelSize(100, 100));
        bitmap.Render(view);
        return Extent(ShowInWindow(new Image { Source = bitmap }), Colors.Red)?.Left ?? -1;
    }

    // Compositor frames alone, as while the UI thread is blocked.
    private static void RenderFor(double ms)
    {
        for (var elapsed = 0d; elapsed < ms; elapsed += Frame)
        {
            CompositorClock.Advance(Frame);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.PreferCompositor)]
    [InlineData(AnimationThread.Compositor)]
    public void ItAdvancesWithoutTheUIThreadEngineWhileFrameStandsStill(AnimationThread thread)
    {
        var view = Playing(new() { Thread = thread });

        var first = Moved(view);
        Assert.True(Pump(() => Left(view) != first), "render-thread playback stopped advancing");

        Assert.Equal((0d, 0d), (view.Frame, view.Progress));
    }

    [AvaloniaTheory]
    [InlineData("Frame")]
    [InlineData("Progress")]
    public void WritingFrameOrProgressStopsItAtTheFrameWritten(string property)
    {
        var view = Playing();
        Moved(view);

        if (property == "Frame")
            view.Frame = 5;
        else
            view.Progress = 0.5;

        Assert.Equal(40, Holds(view));
        Assert.Equal((5d, 0.5), (view.Frame, view.Progress));
        Assert.Empty(Followers(Presto.Engine));

        view.RestartPlayback();
        Tick();
        Assert.True(Pump(() => Left(view) is > 0 and < 40), "render-thread playback did not restart");
    }

    [AvaloniaFact]
    public void NoFrameIsBlankOrOutOfOrderAsItStartsAndEnds()
    {
        var view = Playing(Once);
        List<double> lefts = [Left(view)];
        void Watch(int ticks)
        {
            for (var i = 0; i < ticks; i++)
            {
                Tick(Frame);
                lefts.Add(Left(view));
            }
        }

        Watch(30);
        Assert.Equal(1, _completed);
        Assert.Equal((0d, 80d), (lefts[0], lefts[^1]));
        Assert.Equal(lefts.Order(), lefts);

        lefts = [];
        view.Frame = 0;
        Tick();
        view.RestartPlayback();
        Watch(30);
        Assert.Equal(2, _completed);
        Assert.Equal((0d, 80d), (lefts[0], lefts[^1]));
        Assert.Equal(lefts.Order(), lefts);
    }

    [AvaloniaFact]
    public void AResizeReachesTheVisualInTheFrameThatShowsIt()
    {
        var view = Playing(new() { Speed = 0.01 });

        view.Width = view.Height = 50;
        Tick();

        Assert.Equal(new(0, 0, 10, 50), Box(view));
    }

    [AvaloniaFact]
    public void AnUnplayedTweenOfTheFrameSurvivesItsStart()
    {
        var view = LottieViewTests.Place(View(null));
        var prepared = Presto.Animate(view, new() { ["Frame"] = 7, Duration = 50, Ease = "linear", Autoplay = false });

        view.Playback = new();
        Moved(view);
        view.Playback = null;
        prepared.Play();
        Play(200);

        Assert.Equal(7, view.Frame);
    }

    [AvaloniaFact]
    public void ItDrawsItsFinalFrameAndIdlesWhileTheUIThreadIsBlocked()
    {
        var expected = LottieViewTests.Place(new LottieView { Composition = LottieViewTests.Bar(), Frame = 10 });
        var view = Playing(Once);

        RenderFor(400);

        Assert.Equal(Capture(expected), Capture(view));
        Assert.False(view.Handler!.Engine!.IsRunning);
        Assert.Equal(0, view.Frame);
        Assert.Equal(0, _completed);

        Tick();
        Assert.Equal(1, _completed);
        Assert.Null(view.Handler);
        Assert.Equal((10d, 80d), (view.Frame, Holds(view)));
        Assert.Equal(1, _completed);
    }

    [AvaloniaFact]
    public void ShowingAfterTheEndDoesNotRunTheEngineAgain()
    {
        var host = LottieViewTests.Place(View(null));
        var handler = new LottieVisualHandler(new LottiePlayerHandle(LottieViewTests.Bar()), 0, Presto.Defaults with { }, (_, _) => _completed++);
        var visual = ElementComposition.GetElementVisual(host)!.Compositor.CreateCustomVisual(handler);
        ElementComposition.SetElementChildVisual(host, visual);
        visual.SendHandlerMessage(LottieRecipes.Frames(0, 10, 100, loop: false));
        Assert.True(Pump(() => _completed == 1 && !handler.Engine!.IsRunning), "the playback never ended");

        visual.SendHandlerMessage(new LottieVisualHandler.HiddenMessage(true));
        Tick(Frame);
        visual.SendHandlerMessage(new LottieVisualHandler.HiddenMessage(false));
        Tick(Frame);

        Assert.False(handler.Engine!.IsRunning);
        visual.SendHandlerMessage(LottieVisualHandler.DetachMessage);
        Tick();
    }

    [AvaloniaTheory]
    [InlineData("Stop")]
    [InlineData("Replace")]
    [InlineData("Detach")]
    [InlineData("Seek")]
    public void ACompletionStillOnItsWayIsDroppedOnceThePlaybackIsCutShort(string cut)
    {
        var view = Playing(Once);
        RenderFor(400);

        if (cut == "Stop")
            view.Playback = null;
        else if (cut == "Replace")
            view.Playback = new();
        else if (cut == "Detach")
            WindowOf(view).Content = null;
        else
            view.Frame = 5;
        TickFor(100);

        Assert.Equal(0, _completed);
    }

    [AvaloniaFact]
    public void TheViewAndItsVisualsShareOnePlayerReleasedOnDetach()
    {
        var before = LottiePlayerHandle.Live;
        var view = Playing(Once);
        void AssertShared()
        {
            Tick();
            Tick();
            Assert.Equal(before + 1, LottiePlayerHandle.Live);
        }
        AssertShared();

        Assert.True(Pump(() => _completed == 1));
        AssertShared();
        view.Playback = new();
        AssertShared();
        view.RestartPlayback();
        AssertShared();
        view.Playback = null;
        AssertShared();
        view.Composition = LottieViewTests.Bar();
        AssertShared();

        view.Playback = new();
        Moved(view);
        WindowOf(view).Content = null;
        Tick();
        Tick();
        Assert.Equal(before, LottiePlayerHandle.Live);
    }

    [AvaloniaFact]
    public void AnExitGhostTakenAfterTheDetachShowsTheFrameReached()
    {
        var before = LottiePlayerHandle.Live;
        var view = Playing();
        Presence.SetExit(view, HeldMove.Opacity(from: 1));
        var window = WindowOf(view);
        window.Content = null;
        var panel = new Panel { Children = { view } };
        window.Content = panel;
        Moved(view);

        panel.Children.Remove(view);
        Tick();
        Tick();

        Assert.Equal(view.Frame * 8, Box(window).Left, tolerance: 1);
        Assert.Equal(before, LottiePlayerHandle.Live);
    }

    [AvaloniaFact]
    public void ASnapshotShowsTheFrameReachedThroughTheSharedPlayer()
    {
        var before = LottiePlayerHandle.Live;
        var view = Playing();
        Moved(view);
        var reached = view.Handler!.DrawnFrame;

        Assert.Equal(reached * 8, SnapshotLeft(view), tolerance: 1);
        Assert.Equal(before + 1, LottiePlayerHandle.Live);
        Assert.True(Pump(() => view.Handler.DrawnFrame != reached), "the snapshot stopped render-thread playback");
    }

    [AvaloniaFact]
    public void ASnapshotShowsFrameBeforeTheRenderThreadHasDrawn()
    {
        var view = LottieViewTests.Place(View(null));
        view.Frame = 5;

        view.Playback = new();

        Assert.Equal(40, SnapshotLeft(view));
    }

    [AvaloniaFact]
    public void TheViewIsNotDrawnTwiceOnScreen()
    {
        static LottieView Translucent(LottiePlayback? playback) =>
            LottieViewTests.Place(new LottieView { Composition = LottieViewTests.Bar(opacity: 50), Playback = playback });
        var still = Translucent(null);
        var playing = Translucent(new() { Speed = 0.01 });

        playing.InvalidateVisual();
        Tick();

        Assert.NotNull(playing.Handler);
        Assert.InRange(Row(still, 50)[10].R, 120, 135);
        Assert.Equal(Row(still, 50)[10], Row(playing, 50)[10]);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThePointerHitsThePlacedCompositionWhetherOrNotItPlays(bool playing)
    {
        // The composition fills the left 50 px of the window, and its bar never covers them all.
        var view = LottieViewTests.Place(View(playing ? new() : null), height: 50);
        Tick(Frame);
        var window = WindowOf(view);

        Assert.Equal(playing, view.Handler is not null);
        foreach (var (x, over) in new[] { (2, true), (48, true), (52, false) })
        {
            window.MouseMove(new Point(x, 25));
            Assert.Equal(over, view.IsPointerOver);
        }
    }

    [AvaloniaFact]
    public void ItUsesDefaultsSnapshottedOnTheUIThread()
    {
        Presto.Defaults.Duration = 123;
        var scope = Presto.CreateScope(new() { Defaults = defaults => defaults.Duration = 500 });

        // Placing ticks inside the scope, while Presto.Defaults are the scope's.
        var view = scope.Execute(_ => Playing());
        Presto.Defaults.Duration = 456;

        Assert.True(Pump(() => view.Handler!.Engine is not null), "the render-thread engine was never created");
        var defaults = view.Handler!.Engine!.Defaults;
        Assert.NotSame(Presto.Defaults, defaults);
        Assert.Equal((TweenValue)123, defaults.Duration);
    }

    [AvaloniaFact]
    public void ARedrawReusesTheLayerPaintUntilAFilterOrTheBoundsChange()
    {
        var view = View(new());
        view.Grayscale = 1;
        LottieViewTests.Place(view);
        Tick();
        var built = LottieVisualHandler.LayerPaintBuilds;

        for (var i = 0; i < 5; i++)
        {
            view.InvalidateVisual();
            Tick();
            Tick();
        }
        Assert.Equal(built, LottieVisualHandler.LayerPaintBuilds);

        view.Grayscale = 0.5;
        Tick();
        Tick();
        Assert.Equal(built + 1, LottieVisualHandler.LayerPaintBuilds);

        view.Width = 50;
        Tick();
        Tick();
        Assert.Equal(built + 2, LottieVisualHandler.LayerPaintBuilds);
    }

    [AvaloniaFact]
    public void TheViewIsListedAsRenderThreadWorkUntilItsPlaybackCompletes()
    {
        var view = Playing(Once);
        Assert.Equal(["Lottie LottieView"], WorkOf(view));

        view.IsVisible = false;
        Tick();
        Assert.Equal(["Lottie LottieView"], WorkOf(view));

        view.IsVisible = true;
        Assert.True(Pump(() => _completed == 1), "the playback never ended");
        Assert.Empty(WorkOf(view));
    }

    [AvaloniaTheory]
    [InlineData("Stop")]
    [InlineData("Seek")]
    [InlineData("Detach")]
    [InlineData("UIThread")]
    public void TheViewIsNoLongerListedOnceItsRenderThreadPlaybackIsCutShort(string cut)
    {
        var view = Playing();

        view.Playback = new() { Speed = 2 };
        Assert.Equal(["Lottie LottieView"], WorkOf(view));

        if (cut == "Stop")
            view.Playback = null;
        else if (cut == "Seek")
            view.Frame = 5;
        else if (cut == "Detach")
            WindowOf(view).Content = null;
        else
            view.Playback = new() { Thread = AnimationThread.UIThread };

        Assert.Empty(WorkOf(view));
    }
}
