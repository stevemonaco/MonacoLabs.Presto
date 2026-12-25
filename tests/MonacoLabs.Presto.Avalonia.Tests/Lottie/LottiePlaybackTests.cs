using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Logging;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Lottie;

namespace MonacoLabs.Presto.Tests.Lottie;

/// <summary><see cref="LottieView.Playback"/>: what a view plays by itself while it is attached with a composition.</summary>
public sealed class LottiePlaybackTests : CompositorTestBase
{
    private static readonly LottiePlayback Looping = new() { Thread = AnimationThread.UIThread };
    private static readonly LottiePlayback Once = Looping with { Loop = false };

    public static TheoryData<AnimationThread, string> Orders => new MatrixTheoryData<AnimationThread, string>(
        [AnimationThread.UIThread, AnimationThread.PreferCompositor],
        ["Playback Composition Attach", "Playback Attach Composition", "Composition Playback Attach",
            "Composition Attach Playback", "Attach Playback Composition", "Attach Composition Playback"]);

    private int _completed;

    // 60 frames at 10 fps, so 50 engine frames of 16 ms play about 8 of them.
    private LottieView Shown(LottiePlayback? playback)
    {
        var view = new LottieView { Composition = LottieSegmentTests.Composition(), Playback = playback };
        view.PlaybackCompleted += (_, _) => _completed++;
        return LottieViewTests.Place(view);
    }

    private static double Drawn(LottieView view) => view.Handler?.DrawnFrame ?? view.Frame;

    // The frame the playback stands at, which a hidden view does not draw.
    private static double Playhead(LottieView view) => view.Handler?.Frame ?? view.Frame;

    [AvaloniaTheory]
    [MemberData(nameof(Orders))]
    public void EveryOrderOfPlaybackCompositionAndAttachEndsPlaying(AnimationThread thread, string order)
    {
        var view = new LottieView();

        foreach (var step in order.Split(' '))
        {
            if (step == "Playback")
                view.Playback = Looping with { Thread = thread };
            else if (step == "Composition")
                view.Composition = LottieSegmentTests.Composition();
            else
                LottieViewTests.Place(view);
        }
        Run(50);

        Assert.Equal(8, Drawn(view), tolerance: 0.3);
    }

    [AvaloniaFact]
    public void WithoutAPlaybackTheViewPlaysNothing()
    {
        var view = Shown(null);
        view.RestartPlayback();
        Run(50);

        Assert.Null(new LottieView().Playback);
        Assert.Equal(0, view.Frame);
        Assert.Empty(Presto.GetAnimations(view));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, "IDLE", false, 1, 28)]
    [InlineData(AnimationThread.UIThread, "idle", true, 2, 24)]
    [InlineData(AnimationThread.UIThread, null, false, 0.5, 4)]
    [InlineData(AnimationThread.PreferCompositor, "IDLE", false, 1, 28)]
    [InlineData(AnimationThread.PreferCompositor, "idle", true, 2, 24)]
    [InlineData(AnimationThread.PreferCompositor, null, false, 0.5, 4)]
    public void ItPlaysItsSegmentInItsDirectionAtItsSpeed(AnimationThread thread, string? segment, bool reverse, double speed, double frame)
    {
        var view = Shown(new() { Segment = segment, Reverse = reverse, Speed = speed, Thread = thread });

        Run(50);

        Assert.Equal(frame, Drawn(view), tolerance: 0.5);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ItLoopsTheWholeCompositionForwardsByDefault(AnimationThread thread)
    {
        Assert.Equal(new() { Segment = null, Loop = true, Reverse = false, Speed = 1, Thread = AnimationThread.PreferCompositor }, new LottiePlayback());
        var view = LottieViewTests.Place(new LottieView { Composition = LottieViewTests.Bar(), Playback = new() { Thread = thread } });

        Run(100);

        Assert.Equal(6, Drawn(view), tolerance: 0.3);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AChangedCompositionPlaysItsOwnRangeFromItsStart(AnimationThread thread)
    {
        var view = Shown(Once with { Thread = thread });
        Run(50);

        view.Composition = LottieViewTests.Bar(inPoint: 5);

        Assert.Equal(5, view.Frame);
        Run(50);
        Assert.Equal(13, Drawn(view), tolerance: 0.3);
        Run(20);
        Assert.Equal(15, view.Frame);
        Assert.Equal(1, _completed);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AChangedPlaybackOrARestartStartsOverButAnEqualRecordDoesNot(AnimationThread thread)
    {
        var playback = Looping with { Thread = thread };
        var view = Shown(playback);
        Run(50);

        view.Playback = playback with { };
        Run(10);
        Assert.Equal(9.6, Drawn(view), tolerance: 0.3);

        view.RestartPlayback();
        Run(10);
        Assert.Equal(1.6, Drawn(view), tolerance: 0.3);

        view.Playback = playback with { Segment = "idle" };
        Run(10);
        Assert.Equal(21.6, Drawn(view), tolerance: 0.3);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, false)]
    [InlineData(AnimationThread.UIThread, true)]
    [InlineData(AnimationThread.PreferCompositor, false)]
    [InlineData(AnimationThread.PreferCompositor, true)]
    public void AClearedPlaybackOrADetachHoldsTheFrameReached(AnimationThread thread, bool detach)
    {
        var view = Shown(Looping with { Thread = thread });
        Run(50);
        var reached = Drawn(view);

        if (detach)
            WindowOf(view).Content = null;
        else
            view.Playback = null;
        Run(10);

        Assert.InRange(reached, 7, 9);
        Assert.Equal(reached, view.Frame);
        Assert.Equal(reached / 60, view.Progress, 6);
        Assert.Empty(Followers(Presto.Engine));
        view.Frame = 3;
        Assert.Equal(3, view.Frame);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ReattachingStartsOver(AnimationThread thread)
    {
        var view = Shown(Looping with { Thread = thread });
        var window = WindowOf(view);
        Run(100);

        window.Content = null;
        window.Content = view;
        Run(50);

        Assert.Equal(8, Drawn(view), tolerance: 0.3);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AMissingMarkerIsLoggedAndHoldsTheInPoint(AnimationThread thread)
    {
        var view = Shown(Looping with { Thread = thread });
        Run(50);
        using var log = new LogSink(LogArea.Control, LogEventLevel.Warning);

        view.Playback = Looping with { Segment = "missing", Thread = thread };
        Run(10);

        Assert.Equal(["missing", "intro, outro, idle"], Assert.Single(log.Entries).Values);
        Assert.Equal(0, Drawn(view));
        Assert.Empty(Presto.GetAnimations(view));
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    public void ANonPositiveSpeedThrows(double speed)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LottiePlayback { Speed = speed });
        Assert.Throws<ArgumentOutOfRangeException>(() => new LottiePlaybackExtension { Speed = speed }.ProvideValue(null!));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ItPlaysNothingInDesignMode(AnimationThread thread)
    {
        var isDesignMode = typeof(Design).GetProperty(nameof(Design.IsDesignMode))!; // The setter is internal.
        isDesignMode.SetValue(null, true);
        try
        {
            var view = Shown(Looping with { Thread = thread });
            Run(50);

            Assert.Equal(0, Drawn(view));
        }
        finally
        {
            isDesignMode.SetValue(null, false);
        }
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, "View")]
    [InlineData(AnimationThread.UIThread, "Ancestor")]
    [InlineData(AnimationThread.UIThread, "App")]
    [InlineData(AnimationThread.PreferCompositor, "View")]
    [InlineData(AnimationThread.PreferCompositor, "Ancestor")]
    public void HidingPausesAndShowingResumesWhereItWas(AnimationThread thread, string hidden)
    {
        var view = Shown(Looping with { Thread = thread });
        void Hide(bool hide)
        {
            if (hidden == "View")
                view.IsVisible = !hide;
            else if (hidden == "Ancestor")
                view.GetVisualParent()!.IsVisible = !hide;
            else
                Presto.Engine.Hidden = hide;
        }
        Run(50);

        Hide(true);
        Run(1);
        var reached = Playhead(view);
        Run(50);
        Assert.Equal(reached, Playhead(view));
        Assert.False(view.Handler?.Engine!.IsRunning ?? Frames.IsRunning);

        Hide(false);
        Run(10);
        Assert.Equal(reached + 1.6, Playhead(view), tolerance: 0.3);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void StartingWhileHiddenWaitsAtTheStart(AnimationThread thread)
    {
        var view = new LottieView { Composition = LottieSegmentTests.Composition(), IsVisible = false };
        LottieViewTests.Place(view);

        view.Playback = Looping with { Segment = "idle", Thread = thread };
        Run(50);
        Assert.Equal(20, Playhead(view));

        view.IsVisible = true;
        Run(50);
        Assert.Equal(28, Playhead(view), tolerance: 0.3);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void UnderReducedMotionOneStartedWhileHiddenCompletesOnceShown(AnimationThread thread)
    {
        Presto.Defaults.ReducedMotion = true;
        var view = Shown(null);
        view.IsVisible = false;

        view.Playback = Looping with { Thread = thread };
        Run(5);
        Assert.Equal(0, _completed);

        view.IsVisible = true;
        Run(5);
        Assert.Equal(1, _completed);
        Assert.Equal(60, view.Frame);
    }

    [AvaloniaFact]
    public void ShowingDoesNotResumeAPauseTheViewDidNotMake()
    {
        var view = Shown(Looping);
        var animation = Assert.Single(Presto.GetAnimations(view));
        animation.Pause();

        view.IsVisible = false;
        view.IsVisible = true;

        Assert.True(animation.Paused);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void PlaybackCompletedIsRaisedOnceAtTheEndWhichIsHeld(AnimationThread thread)
    {
        var view = Shown(Once with { Segment = "intro", Speed = 4, Thread = thread });

        Run(25);
        Assert.Equal(0, _completed);
        Run(50);

        Assert.Equal(1, _completed);
        Assert.Equal(20, view.Frame);
        view.Playback = null;
        Assert.Equal(20, view.Frame);
        view.Frame = 3;
        Assert.Equal(3, view.Frame);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, "Stop")]
    [InlineData(AnimationThread.UIThread, "Replace")]
    [InlineData(AnimationThread.UIThread, "Detach")]
    [InlineData(AnimationThread.PreferCompositor, "Stop")]
    [InlineData(AnimationThread.PreferCompositor, "Replace")]
    [InlineData(AnimationThread.PreferCompositor, "Detach")]
    public void PlaybackCompletedIsNotRaisedForOneThatWasCutShort(AnimationThread thread, string cut)
    {
        var view = Shown(Once with { Segment = "intro", Speed = 4, Thread = thread });
        Run(10);

        if (cut == "Stop")
            view.Playback = null;
        else if (cut == "Replace")
            view.Playback = Looping with { Thread = thread };
        else
            WindowOf(view).Content = null;
        Run(50);

        Assert.Equal(0, _completed);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, false, 28)]
    [InlineData(AnimationThread.UIThread, true, 40)]
    [InlineData(AnimationThread.PreferCompositor, false, 28)]
    [InlineData(AnimationThread.PreferCompositor, true, 40)]
    public void APlaybackCompletedHandlerCanStartTheNextPlayback(AnimationThread thread, bool reduced, double frame)
    {
        Presto.Defaults.ReducedMotion = reduced;
        var view = new LottieView { Composition = LottieSegmentTests.Composition() };
        view.PlaybackCompleted += (_, _) => view.Playback = Looping with { Segment = "idle", Thread = thread };
        LottieViewTests.Place(view);

        view.Playback = Once with { Segment = "intro", Speed = 4, Thread = thread };
        for (var i = 0; i < 100 && view.Frame < 20; i++)
            Run(1);
        Run(50);

        Assert.Equal(frame, Drawn(view), tolerance: 0.3);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, true, false)]
    [InlineData(AnimationThread.UIThread, false, true)]
    [InlineData(AnimationThread.PreferCompositor, true, false)]
    [InlineData(AnimationThread.PreferCompositor, false, true)]
    public void UnderReducedMotionALoopLandsOnTheSegmentsEndAndCompletes(AnimationThread thread, bool reducedMotion, bool reduceAll)
    {
        Presto.Defaults.ReducedMotion = reducedMotion;
        Presto.Defaults.ReduceAll = reduceAll;

        var view = Shown(Looping with { Segment = "intro", Thread = thread });
        Run(5);

        Assert.Equal(20, view.Frame);
        Assert.Equal(1, _completed);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AReducedMotionChangeReplaysALoop(AnimationThread thread)
    {
        var view = Shown(Looping with { Segment = "intro", Thread = thread });
        Run(50);

        Presto.Defaults.ReducedMotion = true;
        Run(5);
        Assert.Equal(20, view.Frame);

        Presto.Defaults.ReducedMotion = false;
        Run(50);
        Assert.Equal(8, Drawn(view), tolerance: 0.3);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AReducedMotionChangeLeavesAFinitePlaybackAlone(AnimationThread thread)
    {
        var view = Shown(Once with { Thread = thread });
        Run(50);

        Presto.Defaults.ReducedMotion = true;
        Run(50);

        Assert.Equal(16, Drawn(view), tolerance: 0.3);
    }

    [AvaloniaFact]
    public void OnTheUIThreadTheNextTickOverwritesAFrameWrite()
    {
        var view = Shown(Looping);
        Run(50);

        view.Frame = 40;
        Run(1);

        Assert.Equal(8, view.Frame, tolerance: 0.5);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, "Stop")]
    [InlineData(AnimationThread.UIThread, "Show")]
    [InlineData(AnimationThread.UIThread, "ReducedMotion")]
    [InlineData(AnimationThread.PreferCompositor, "Stop")]
    [InlineData(AnimationThread.PreferCompositor, "ReducedMotion")]
    public void ACallersPlayReplacesPlaybackAndKeepsRunning(AnimationThread thread, string then)
    {
        var view = Shown(Looping with { Thread = thread });
        Run(10);
        view.IsVisible = then != "Show";

        var animation = view.Play("idle");
        if (then == "Stop")
            view.Playback = null;
        else if (then == "Show")
            view.IsVisible = true;
        else
            Presto.Defaults.ReducedMotion = true;
        Run(50);

        Assert.Same(animation, Assert.Single(Presto.GetAnimations(view)));
        Assert.Equal(28, view.Frame, tolerance: 0.3);
        Assert.Equal(0, _completed);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void StartingReplacesACallersPlay(AnimationThread thread)
    {
        var view = Shown(null);
        var animation = view.Play("idle");
        Run(10);

        view.Playback = Looping with { Thread = thread };
        Run(50);

        Assert.True(animation.Canceled);
        Assert.Equal(8, Drawn(view), tolerance: 0.3);
        view.Playback = null;
        view.Frame = 3;
        Assert.Equal(3, view.Frame);
    }

    [AvaloniaFact]
    public void TheMarkupExtensionSetsPlaybackFromXaml()
    {
        var view = new LottieXamlView().Declared;
        Assert.Equal(Once with { Segment = "on" }, view.Playback);

        ShowInWindow((Control)view.Parent!.Parent!);
        Run(50);

        Assert.Equal(40, view.Frame);
    }
}
