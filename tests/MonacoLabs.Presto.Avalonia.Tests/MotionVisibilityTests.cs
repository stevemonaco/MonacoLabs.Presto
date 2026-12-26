using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace MonacoLabs.Presto.Tests;

/// <summary>Looping <see cref="Motion"/> states while their element is not effectively visible: paused on either thread, unlike finite ones.</summary>
public sealed class MotionVisibilityTests : CompositorTestBase
{
    private static AnimationBuilder Linear() => Presto.Build().Duration(100).Ease(Eases.None);

    private static AnimationBuilder Sway() => Linear().Loop().Alternate().X(20);

    private static AnimationBuilder Wobble() => Linear().Loop().Keyframes(k => k.Frame(f => f.X(20)).Frame(f => f.X(0)));

    private static (Panel Panel, Border Box) Stage(AnimationThread thread, params MotionState[] states)
    {
        var box = Box();
        PrestoAvalonia.SetThread(box, thread);
        Motion.SetStates(box, [.. states]);
        var panel = new StackPanel { Children = { box } };
        Show(panel);
        return (panel, box);
    }

    private static MotionState State(string when, AnimationBuilder motion) => new() { When = when, Motion = motion };

    private static void AssertIdle()
    {
        Assert.False(Presto.Engine.IsRunning);
        Assert.False(CompositorClock.IsAnimating());
    }

    [AvaloniaTheory]
    [InlineData(false, AnimationThread.UIThread)]
    [InlineData(true, AnimationThread.UIThread)]
    [InlineData(false, AnimationThread.PreferCompositor)]
    [InlineData(true, AnimationThread.PreferCompositor)]
    public void HidingTheElementOrAnAncestorPausesTheLoopAndShowingResumesItFromItsPhase(bool ancestor, AnimationThread thread)
    {
        var (panel, box) = Stage(thread, State(".busy", Sway()));
        Control hidden = ancestor ? panel : box;
        box.Classes.Add("busy");
        Play(50);
        Assert.Equal(thread == AnimationThread.PreferCompositor, Holders(box).Count > 0);

        hidden.IsVisible = false;
        var hiddenAt = XOf(box);
        Assert.InRange(hiddenAt, 5, 15);
        Play(330);

        Assert.Equal(hiddenAt, XOf(box), 6);
        AssertIdle();

        hidden.IsVisible = true;
        Play(20);

        Assert.InRange(XOf(box), hiddenAt + 1, hiddenAt + 7);
        Assert.Single(PlayingOn(box));
    }

    [AvaloniaTheory]
    [InlineData("entered", AnimationThread.UIThread)]
    [InlineData("resumed", AnimationThread.UIThread)]
    [InlineData("replayed", AnimationThread.UIThread)]
    [InlineData("attached", AnimationThread.UIThread)]
    [InlineData("entered", AnimationThread.PreferCompositor)]
    [InlineData("resumed", AnimationThread.PreferCompositor)]
    [InlineData("replayed", AnimationThread.PreferCompositor)]
    [InlineData("attached", AnimationThread.PreferCompositor)]
    public void ALoopStartedWhileHiddenWaitsUntilShown(string path, AnimationThread thread)
    {
        var (panel, box) = Stage(thread, State(".busy", Wobble().WhenReduced(reduced => reduced.X(0).Loop(false))), State(".lifted", Linear().X(40)));
        if (path == "attached")
            panel.Children.Remove(box);
        if (path == "replayed")
            Presto.Defaults.ReducedMotion = true;
        if (path != "entered")
            box.Classes.Add("busy");
        if (path == "resumed")
            box.Classes.Add("lifted");
        Play(150);

        box.IsVisible = false;
        if (path == "entered")
            box.Classes.Add("busy");
        if (path == "resumed")
            box.Classes.Remove("lifted");
        if (path == "replayed")
            Presto.Defaults.ReducedMotion = false;
        if (path == "attached")
            panel.Children.Add(box);
        var start = XOf(box);
        Play(330);

        Assert.Equal(start, XOf(box), 6);
        AssertIdle();

        box.IsVisible = true;
        Play(50);
        var shown = XOf(box);
        Play(30);

        Assert.NotEqual(shown, XOf(box), 3);
        Assert.Single(PlayingOn(box));
    }

    [AvaloniaTheory]
    [InlineData(false, AnimationThread.UIThread)]
    [InlineData(true, AnimationThread.UIThread)]
    [InlineData(false, AnimationThread.PreferCompositor)]
    [InlineData(true, AnimationThread.PreferCompositor)]
    public void OnlyAFormThatLoopsPauses(bool reducedLoops, AnimationThread thread)
    {
        Presto.Defaults.ReducedMotion = true;
        var motion = Linear().Opacity(0.2).Loop(!reducedLoops).WhenReduced(reduced => reduced.Opacity(0.2).Loop(reducedLoops));
        var (_, box) = Stage(thread, State(".busy", motion));
        box.Classes.Add("busy");
        Play(50);

        box.IsVisible = false;
        var hiddenAt = OpacityOf(box);
        Play(330);

        Assert.Equal(reducedLoops ? hiddenAt : 0.2, OpacityOf(box), 6);
        AssertIdle();
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AFiniteStateFinishesWhileHidden(AnimationThread thread)
    {
        var (_, box) = Stage(thread, State(".busy", Sway()), State(".on", Linear().Opacity(0.5)));
        box.Classes.AddRange(["busy", "on"]);
        Play(50);

        box.IsVisible = false;
        Play(150);
        box.IsVisible = true;

        Assert.Equal(0.5, OpacityOf(box), 6);
    }

    [AvaloniaTheory]
    [InlineData(false, AnimationThread.UIThread)]
    [InlineData(true, AnimationThread.UIThread)]
    [InlineData(false, AnimationThread.PreferCompositor)]
    [InlineData(true, AnimationThread.PreferCompositor)]
    public void LeavingALoopWhileHiddenReachesRestAndStaysThere(bool keyframed, AnimationThread thread)
    {
        var (_, box) = Stage(thread, State(".busy", keyframed ? Wobble() : Sway()));
        box.Classes.Add("busy");
        Play(50);

        box.IsVisible = false;
        Play(10);
        box.Classes.Remove("busy");
        Play(150);
        AssertNothingLeft(box);

        box.IsVisible = true;
        Play(50);
        AssertNothingLeft(box);
        AssertIdle();
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ShowingDoesNotResumeAPauseMadeElsewhere(AnimationThread thread)
    {
        var (_, box) = Stage(thread, State(".busy", Sway()));
        box.Classes.Add("busy");
        Play(50);
        if (thread == AnimationThread.UIThread)
            Assert.Single(Presto.GetAnimations(box)).Pause();
        else
            Assert.Single(Holders(box)).Pause();
        var pausedAt = XOf(box);

        box.IsVisible = false;
        box.IsVisible = true;
        Play(50);

        Assert.Equal(pausedAt, XOf(box), 6);
        AssertIdle();
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ShowingDoesNotReviveALoopCanceledWhileHidden(AnimationThread thread)
    {
        var (_, box) = Stage(thread, State(".busy", Sway()));
        box.Classes.Add("busy");
        Play(50);
        box.IsVisible = false;
        if (thread == AnimationThread.UIThread)
            Assert.Single(Presto.GetAnimations(box)).Cancel();
        else
            Assert.Single(Holders(box)).Cancel();

        box.IsVisible = true;
        Play(50);

        Assert.Empty(PlayingOn(box));
        AssertIdle();
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void DetachingWhileHiddenRevertsTheLoop(AnimationThread thread)
    {
        var (panel, box) = Stage(thread, State(".busy", Sway()));
        box.Classes.Add("busy");
        Play(50);
        box.IsVisible = false;

        panel.Children.Remove(box);

        Assert.Empty(Presto.GetAnimations(box));
        Assert.Empty(Holders(box));
        Assert.Equal(0, XOf(box), 6);
    }

    [AvaloniaFact]
    public void VisibilityIsWatchedOnlyWhileAStateCanLoop()
    {
        var handlers = typeof(Visual).GetField("IsEffectivelyVisibleChanged", BindingFlags.Instance | BindingFlags.NonPublic)!; // The event is internal.
        var (_, box) = Stage(AnimationThread.UIThread, State(".on", Linear().X(20)));
        Assert.Null(handlers.GetValue(box));

        Motion.SetStates(box, [State(".on", Linear().X(20)), State(".busy", Sway())]);
        Assert.NotNull(handlers.GetValue(box));

        Motion.SetStates(box, [State(".on", Linear().X(20))]);
        Assert.Null(handlers.GetValue(box));

        Motion.SetStates(box, [State(".busy", Sway())]);
        box.ClearValue(Motion.StatesProperty);
        Assert.Null(handlers.GetValue(box));
    }
}
