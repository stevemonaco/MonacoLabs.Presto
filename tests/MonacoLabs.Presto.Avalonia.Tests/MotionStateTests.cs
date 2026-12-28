using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Path = Avalonia.Controls.Shapes.Path;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="Motion"/> states: entering and leaving, layering, token sources, arrival snaps and detach (MOTION-KIT-PLAN §2.5).</summary>
public sealed class MotionStateTests : CompositorTestBase
{
    private enum FormState
    {
        Idle,
        Error,
        Busy,
    }

    private static readonly Point Inside = new(25, 25);
    private static readonly Point Outside = new(150, 150);

    private static AnimationBuilder Linear() => Presto.Build().Duration(100).Ease(Eases.None);

    private static AnimationBuilder Springy() => Presto.Build().Ease(Eases.Spring(stiffness: 40, damping: 8));

    private static MotionStates States(string when, AnimationBuilder motion, AnimationBuilder? leave = null) =>
        [new MotionState { When = when, Motion = motion, Leave = leave }];

    private static Border Box(AnimationThread thread)
    {
        var box = Box();
        PrestoAvalonia.SetThread(box, thread);
        return box;
    }

    private static double Get(Visual visual, string property) => (double)Presto.Get(MirrorOf(visual), property)!;

    private void AssertCarriesOn(Func<double> value, Action interrupt)
    {
        var start = value();
        Play(20);
        var stood = value();
        interrupt();
        Play(20);
        // Loose, as a UI-thread animation starts 12 ms ahead.
        Assert.InRange((value() - stood) / (stood - start), .6, 1.6);
    }

    private static void Click(Window window, Point point)
    {
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void HoverEasesToTheTargetAndBackToRest(AnimationThread thread)
    {
        var box = Box(thread);
        var window = Show(box);
        Motion.SetHover(box, Linear().Scale(1.2));

        window.MouseMove(Inside);
        Play(50);
        Assert.InRange(Get(box, "Scale"), 1.05, 1.15);
        Play(100);
        Assert.Equal(1.2, Get(box, "Scale"), 6);

        window.MouseMove(Outside);
        Play(50);
        Assert.InRange(Get(box, "Scale"), 1.05, 1.15);
        Play(100);
        Assert.Equal(1, Get(box, "Scale"), 6);
        AssertNothingLeft(box);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AHoverLiftingTheElementFromUnderThePointerHoldsUntilThePointerLeavesItsSlot(AnimationThread thread)
    {
        var box = Box(thread);
        var window = Show(box);
        Motion.SetHover(box, Linear().Y(-10));

        window.MouseMove(new Point(25, 45));
        Play(150);
        window.MouseMove(new Point(26, 46));
        Play(150);

        Assert.False(box.IsPointerOver);
        Assert.Equal(-10, Get(box, "Y"), 6);

        window.MouseMove(new Point(26, 60));
        Play(150);
        Assert.Equal(0, Get(box, "Y"), 6);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void TheReturnUsesLeaveTiming(AnimationThread thread)
    {
        var box = Box(thread);
        var window = Show(box);
        Motion.SetStates(box, States(":pointerover", Linear().Opacity(0.5), Presto.Build().Duration(400).Ease(Eases.None)));
        window.MouseMove(Inside);
        Play(200);
        Assert.Equal(0.5, OpacityOf(box), 6);

        window.MouseMove(Outside);
        Play(200);
        Assert.InRange(OpacityOf(box), 0.7, 0.8);
        Play(250);
        Assert.Equal(1, OpacityOf(box), 6);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void RestFollowsALocalValueChangedMidHover(AnimationThread thread)
    {
        var box = Box(thread);
        var window = Show(box);
        Motion.SetHover(box, Linear().Opacity(0.5));
        window.MouseMove(Inside);
        Play(200);

        box.Opacity = 0.8;
        Assert.Equal(0.5, OpacityOf(box), 6);

        window.MouseMove(Outside);
        Play(200);
        Assert.Equal(0.8, OpacityOf(box), 6);
        Assert.Empty(PlayingOn(box));
        Assert.Equal(0.8, (double)box.GetBaseValue((AvaloniaProperty)Visual.OpacityProperty)!, 6);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void PressLayersOverHoverOnASharedScale(AnimationThread thread)
    {
        var box = Box(thread);
        var window = Show(box);
        Motion.SetHover(box, Linear().Scale(1.2).Opacity(0.5));
        Motion.SetPress(box, Linear().Scale(0.9));
        window.MouseMove(Inside);
        Play(200);

        window.MouseDown(Inside, MouseButton.Left);
        Play(200);
        Assert.Equal(0.9, Get(box, "Scale"), 6);
        Assert.Equal(0.5, OpacityOf(box), 6);

        window.MouseUp(Inside, MouseButton.Left);
        Play(200);
        Assert.Equal(1.2, Get(box, "Scale"), 6);

        Click(window, Inside);
        Play(200);
        window.MouseMove(Outside);
        Play(200);
        Assert.Equal(1, Get(box, "Scale"), 6);
        Assert.Equal(1, OpacityOf(box), 6);
        AssertNothingLeft(box);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void LeavingMidEnterReturnsFromTheCurrentValue(AnimationThread thread)
    {
        var box = Box(thread);
        var window = Show(box);
        Motion.SetHover(box, Linear().X(100));
        window.MouseMove(Inside);
        Play(50);
        var midway = Get(box, "X");
        Assert.InRange(midway, 30, 70);

        window.MouseMove(Outside);
        Play(10);
        Assert.InRange(Get(box, "X"), midway - 15, midway - 1);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.Compositor)]
    public void ASpringyHoverInterruptedByAPressAndItsReleaseKeepsItsSpeed(AnimationThread thread)
    {
        var box = Box(thread);
        var window = Show(box);
        Motion.SetHover(box, Springy().Scale(2));
        Motion.SetPress(box, Springy().Scale(0.5));
        window.MouseMove(Inside);
        Play(80);

        AssertCarriesOn(() => Get(box, "Scale"), () => window.MouseDown(Inside, MouseButton.Left));
        Play(160);
        AssertCarriesOn(() => Get(box, "Scale"), () => window.MouseUp(Inside, MouseButton.Left));

        Play(4000, 20);
        Assert.Equal(2, Get(box, "Scale"));
        Assert.Empty(PlayingOn(box));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, false)]
    [InlineData(AnimationThread.UIThread, true)]
    [InlineData(AnimationThread.Compositor, false)]
    [InlineData(AnimationThread.Compositor, true)]
    public void LeavingMidEnterReturnsWithTheSpeedItHad(AnimationThread thread, bool withLeave)
    {
        var box = Box(thread);
        var window = Show(box);
        Motion.SetStates(box, withLeave ? States(":pointerover", Linear().Scale(2), Springy()) : States(":pointerover", Springy().Scale(2)));
        window.MouseMove(Inside);
        Play(50);

        AssertCarriesOn(() => Get(box, "Scale"), () => window.MouseMove(Outside));

        Play(4000, 20);
        AssertNothingLeft(box);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.Compositor)]
    public void AStateThatIsNotASpringHandsItsSpeedToOneThatIs(AnimationThread thread)
    {
        var box = Box(thread);
        Show(box);
        Motion.SetStates(box, [.. States(".on", Linear().X(100)), .. States(".hot", Springy().X(0))]);
        box.Classes.Add("on");
        Play(50);

        AssertCarriesOn(() => Get(box, "X"), () => box.Classes.Add("hot"));
    }

    [AvaloniaFact]
    public void AClassAddedAndRemovedFromCodeEntersAndLeaves()
    {
        var box = Box();
        Show(box);
        Motion.SetStates(box, States(".selected", Linear().Opacity(0.4)));

        box.Classes.Add("selected");
        Play(200);
        Assert.Equal(0.4, OpacityOf(box), 6);

        box.Classes.Remove("selected");
        Play(200);
        Assert.Equal(1, OpacityOf(box), 6);
    }

    // A plain geometry tween resamples a two-figure shape as one polyline, which loses the bar until the return settles.
    [AvaloniaFact]
    public void AGeometryMorphedByAStateMorphsBackToRest()
    {
        var rest = Geometry.Parse("M6,5 L15,12 L6,19 Z M17,5 L19,5 L19,19 L17,19 Z");
        var path = new Path { Data = rest, Fill = Brushes.Black };
        Show(path);
        Motion.SetStates(path, States(".on", Linear().Data(PrestoAvalonia.MorphTo(Geometry.Parse("M6,5 L12.5,12 L6,19 Z M12.5,5 L19,12 L12.5,19 Z")))));
        path.Classes.Add("on");
        Play(200);

        path.Classes.Remove("on");
        Play(50);
        Assert.True(path.Data!.FillContains(new Point(18, 12)));
        Assert.True(path.Data.FillContains(new Point(7, 12)));
        Play(200);
        Assert.Same(rest, path.Data);
    }

    [AvaloniaFact]
    public void AGeometryMorphedByAStateReturnsToRestAtOnceWithAZeroDurationLeave()
    {
        var rest = Geometry.Parse("M6,5 L15,12 L6,19 Z M17,5 L19,5 L19,19 L17,19 Z");
        var path = new Path { Data = rest, Fill = Brushes.Black };
        Show(path);
        Motion.SetStates(path, States(".on", Linear().Data(PrestoAvalonia.MorphTo(Geometry.Parse("M6,5 L12.5,12 L6,19 Z M12.5,5 L19,12 L12.5,19 Z"))), Presto.Build().Duration(0)));
        path.Classes.Add("on");
        Play(200);

        path.Classes.Remove("on");
        Play(16);

        Assert.Same(rest, path.Data);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AZeroDurationReturnToRestSettles(AnimationThread thread)
    {
        var box = Box(thread);
        Show(box);
        Motion.SetStates(box, States(".on", Linear().Opacity(0.4), Presto.Build().Duration(0)));
        box.Classes.Add("on");
        Play(200);

        box.Classes.Remove("on");
        Play(16);
        box.Opacity = 0.8;

        Assert.Equal(0.8, OpacityOf(box), 6);
    }

    [AvaloniaFact]
    public void AMorphingStateActiveAtAttachSnapsToItsShape()
    {
        var panel = new StackPanel();
        Show(panel);
        var path = new Path { Data = Geometry.Parse("M0,0 L10,0 L10,10 Z"), Fill = Brushes.Black };
        path.Classes.Add("on");
        Motion.SetStates(path, States(".on", Linear().Data(PrestoAvalonia.MorphTo(Geometry.Parse("M0,0 L20,0 L20,20 L0,20 Z")))));

        panel.Children.Add(path);

        Assert.True(path.Data!.FillContains(new Point(2, 18)));
        Play(16);
        Assert.Empty(Presto.GetAnimations(path));
    }

    [AvaloniaFact]
    public void CheckedOnAToggleButtonEnters()
    {
        var toggle = new ToggleButton { Content = "t" };
        Show(toggle);
        Motion.SetStates(toggle, States(":checked", Linear().X(10)));

        toggle.IsChecked = true;
        Play(200);
        Assert.Equal(10, Get(toggle, "X"), 6);

        toggle.IsChecked = false;
        Play(200);
        Assert.Equal(0, Get(toggle, "X"), 6);
    }

    [AvaloniaFact]
    public void StateTokensMatchEnumNamesAndSeveralAtOnce()
    {
        var box = Box();
        Show(box);
        Motion.SetStates(box,
        [
            new MotionState { When = "Error", Motion = Linear().X(10) },
            new MotionState { When = "Busy", Motion = Linear().Y(5) },
        ]);

        Motion.SetState(box, FormState.Error);
        Play(200);
        Assert.Equal(10, Get(box, "X"), 6);
        Assert.Equal(0, Get(box, "Y"), 6);

        Motion.SetState(box, "Error, Busy");
        Play(200);
        Assert.Equal(10, Get(box, "X"), 6);
        Assert.Equal(5, Get(box, "Y"), 6);

        Motion.SetState(box, FormState.Idle);
        Play(200);
        Assert.Equal(0, Get(box, "X"), 6);
        Assert.Equal(0, Get(box, "Y"), 6);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AReattachedElementSnapsToItsActiveStates(AnimationThread thread)
    {
        var panel = new StackPanel();
        Show(panel);
        var box = Box(thread);
        panel.Children.Add(box);
        Motion.SetStates(box, States(".selected", Linear().Opacity(0.4)));
        box.Classes.Add("selected");
        Play(200);

        panel.Children.Remove(box);
        Assert.Equal(1, OpacityOf(box), 6);
        panel.Children.Add(box);

        Assert.Equal(0.4, OpacityOf(box), 6);
        Play(16);
        Assert.Empty(PlayingOn(box));
        Assert.Equal(0.4, OpacityOf(box), 6);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ALoopingStateActiveAtAttachKeepsLooping(AnimationThread thread)
    {
        var panel = new StackPanel();
        Show(panel);
        var box = Box(thread);
        box.Classes.Add("busy");
        Motion.SetStates(box, States(".busy", Presto.Build().Ease(Eases.None).Loop()
            .Keyframes(k => k.Frame(f => f.X(20).Duration(100)).Frame(f => f.X(0).Duration(100)))));

        panel.Children.Add(box);
        Play(50);

        Assert.InRange(Get(box, "X"), 5, 15);
        Assert.Single(PlayingOn(box));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void DetachRevertsEveryStateAnimation(AnimationThread thread)
    {
        var panel = new StackPanel();
        Show(panel);
        var box = Box(thread);
        panel.Children.Add(box);
        Motion.SetStates(box,
        [
            new MotionState { When = ".selected", Motion = Linear().Opacity(0.4) },
            new MotionState { When = ".busy", Motion = Linear().X(20) },
        ]);
        box.Classes.Add("selected");
        Play(200);
        box.Classes.Add("busy");
        Play(50);

        panel.Children.Remove(box);

        Assert.Empty(PlayingOn(box));
        Assert.Equal(1, OpacityOf(box), 6);
        Assert.Equal(0, Get(box, "X"), 6);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AKeyframedLoopingStateLoopsWhileActiveAndReturnsToRest(AnimationThread thread)
    {
        var box = Box(thread);
        Show(box);
        var wobble = Presto.Build().Ease(Eases.None).Loop()
            .Keyframes(k => k.Frame(f => f.X(20).Duration(100)).Frame(f => f.X(0).Duration(100)));
        Motion.SetStates(box, States(".busy", wobble, Presto.Build().Duration(100)));

        box.Classes.Add("busy");
        Play(100);
        Assert.InRange(Get(box, "X"), 15, 20);
        Play(750);
        Assert.InRange(Get(box, "X"), 5, 15);
        Assert.Single(PlayingOn(box));

        box.Classes.Remove("busy");
        Play(200);
        Assert.Equal(0, Get(box, "X"), 6);
        Assert.Empty(PlayingOn(box));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ReturningToALowerLoopingStateResumesItsLoop(AnimationThread thread)
    {
        var box = Box(thread);
        Show(box);
        Motion.SetStates(box,
        [
            new MotionState { When = ".busy", Motion = Linear().Loop().Alternate().X(20) },
            new MotionState { When = ".lifted", Motion = Linear().X(40) },
        ]);
        box.Classes.Add("busy");
        Play(50);
        box.Classes.Add("lifted");
        Play(200);
        Assert.Equal(40, Get(box, "X"), 6);

        box.Classes.Remove("lifted");
        Play(250);
        var x = Get(box, "X");
        Play(50);

        Assert.NotEqual(x, Get(box, "X"), 3);
        Assert.Single(PlayingOn(box));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AHeldLoopingStateReplaysInItsNewFormWhenTheFlagFlips(AnimationThread thread)
    {
        var box = Box(thread);
        Show(box);
        Motion.SetStates(box, States(".busy", Linear().Loop().Alternate().X(20).WhenReduced(reduced => reduced.Opacity(0.5).Loop(false).Alternate(false))));
        box.Classes.Add("busy");
        Play(50);
        Assert.InRange(Get(box, "X"), 1, 19);

        Presto.Defaults.ReducedMotion = true;
        Play(200);

        Assert.Equal(0, Get(box, "X"), 6);
        Assert.Equal(0.5, OpacityOf(box), 6);

        Presto.Defaults.ReducedMotion = false;
        Play(150);
        var x = Get(box, "X");
        Play(30);

        Assert.Equal(1, OpacityOf(box), 6);
        Assert.NotEqual(x, Get(box, "X"), 3);
    }

    [AvaloniaTheory]
    [InlineData(false, AnimationThread.UIThread)]
    [InlineData(true, AnimationThread.UIThread)]
    [InlineData(false, AnimationThread.PreferCompositor)]
    [InlineData(true, AnimationThread.PreferCompositor)]
    public void AHeldLoopWhoseReducedFormIsEmptyLoopsOnceTheFlagClears(bool enteredReduced, AnimationThread thread)
    {
        var box = Box(thread);
        if (enteredReduced)
            Presto.Defaults.ReducedMotion = true;
        Show(box);
        Motion.SetStates(box, States(".busy", Linear().Loop().Alternate().X(20).WhenReduced(reduced => reduced.Loop(false).Alternate(false))));
        box.Classes.Add("busy");
        Play(50);

        Presto.Defaults.ReducedMotion = true;
        Play(200);
        Assert.Equal(0, Get(box, "X"), 6);

        Presto.Defaults.ReducedMotion = false;
        Play(50);

        Assert.InRange(Get(box, "X"), 1, 19);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AHeldFiniteStateKeepsItsValuesUntilLeft(AnimationThread thread)
    {
        var box = Box(thread);
        Show(box);
        Motion.SetStates(box, States(".on", Linear().X(20).WhenReduced(reduced => reduced.Opacity(0.5))));
        box.Classes.Add("on");
        Play(150);

        Presto.Defaults.ReducedMotion = true;
        Play(150);

        Assert.Equal(20, Get(box, "X"), 6);
        Assert.Equal(1, OpacityOf(box), 6);

        box.Classes.Remove("on");
        Play(150);
        box.Classes.Add("on");
        Play(150);

        Assert.Equal(0, Get(box, "X"), 6);
        Assert.Equal(0.5, OpacityOf(box), 6);
    }

    [AvaloniaFact]
    public void AReplayLeavesAHeldFiniteStateOnTheSameElementInItsForm()
    {
        var box = Box();
        Show(box);
        Motion.SetStates(box,
        [
            new MotionState { When = ".busy", Motion = Linear().Loop().Alternate().X(20).WhenReduced(reduced => reduced.X(10).Loop(false).Alternate(false)) },
            new MotionState { When = ".on", Motion = Linear().Y(30).WhenReduced(reduced => reduced.Opacity(0.5)) },
        ]);
        box.Classes.Add("busy");
        box.Classes.Add("on");
        Play(150);

        Presto.Defaults.ReducedMotion = true;
        Play(200);

        Assert.Equal(10, Get(box, "X"), 6);
        Assert.Equal(30, Get(box, "Y"), 6);
        Assert.Equal(1, OpacityOf(box), 6);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ReturningToALowerKeyframedStateReplaysItsKeyframes(AnimationThread thread)
    {
        var box = Box(thread);
        Show(box);
        Motion.SetStates(box,
        [
            new MotionState
            {
                When = ".busy",
                Motion = Presto.Build().Ease(Eases.None).Keyframes(k => k.Frame(f => f.X(20).Duration(100)).Frame(f => f.X(0).Duration(100))),
            },
            new MotionState { When = ".lifted", Motion = Linear().X(40) },
        ]);
        box.Classes.Add("busy");
        box.Classes.Add("lifted");
        Play(300);
        Assert.Equal(40, Get(box, "X"), 6);

        box.Classes.Remove("lifted");
        Play(100);
        Assert.InRange(Get(box, "X"), 15, 25);
        Play(150);
        Assert.Equal(0, Get(box, "X"), 6);
    }

    [AvaloniaFact]
    public void NothingIsTrackedInDesignMode()
    {
        var isDesignMode = typeof(Design).GetProperty(nameof(Design.IsDesignMode))!; // The setter is internal.
        var box = Box();
        var window = Show(box);
        isDesignMode.SetValue(null, true);
        IDisposable handle;
        try
        {
            Motion.SetHover(box, Linear().Scale(1.2));
            Motion.SetLocalStates(box, States(":pointerover", Linear().X(10)));
            handle = box.WhileHover(Linear().Opacity(0.5));
        }
        finally
        {
            isDesignMode.SetValue(null, false);
        }

        window.MouseMove(Inside);
        Play(200);
        Assert.Empty(PlayingOn(box));
        handle.Dispose();
    }

    [AvaloniaFact]
    public void SettingTheAttachedPropertyValidatesTheState() =>
        Assert.Throws<NotSupportedException>(() => Motion.SetHover(Box(), Presto.Build().X("+=4")));

    [AvaloniaFact]
    public void PressIsSynthesizedOnABorder()
    {
        var box = Box();
        var window = Show(box);
        Motion.SetPress(box, Linear().Opacity(0.5));

        window.MouseDown(Inside, MouseButton.Left);
        Play(200);
        Assert.Equal(0.5, OpacityOf(box), 6);
        Assert.DoesNotContain(":pressed", box.Classes);

        window.MouseUp(Inside, MouseButton.Left);
        Play(200);
        Assert.Equal(1, OpacityOf(box), 6);
    }

    [AvaloniaFact]
    public void ARightButtonPressDoesNotCount()
    {
        var box = Box();
        var window = Show(box);
        Motion.SetStates(box, States(":pressed", Linear().Opacity(0.5)));

        window.MouseDown(Inside, MouseButton.Right);
        Play(200);
        Assert.Equal(1, OpacityOf(box), 6);
    }

    [AvaloniaFact]
    public void AButtonsOwnHandledPressStillCounts()
    {
        var button = new Button { Content = "press", Width = 80, Height = 30 };
        var window = Show(button);
        Motion.SetPress(button, Linear().Opacity(0.5));

        window.MouseDown(Center(button, window), MouseButton.Left);
        Play(200);
        Assert.Equal(0.5, OpacityOf(button), 6);

        window.MouseUp(Center(button, window), MouseButton.Left);
        Play(200);
        Assert.Equal(1, OpacityOf(button), 6);
    }

    [AvaloniaFact]
    public void CaptureLossEndsThePress()
    {
        var box = Box();
        var window = Show(box);
        Motion.SetPress(box, Linear().Opacity(0.5));
        IPointer? pointer = null;
        box.PointerPressed += (_, e) => pointer = e.Pointer;

        window.MouseDown(Inside, MouseButton.Left);
        Play(200);
        Assert.Equal(0.5, OpacityOf(box), 6);

        pointer!.Capture(window);
        Play(200);
        Assert.Equal(1, OpacityOf(box), 6);
    }

    [AvaloniaFact]
    public void FocusSugarPlaysOnKeyboardFocusButNotOnAClick()
    {
        var first = new Button { Content = "one", Width = 80, Height = 30 };
        var second = new Button { Content = "two", Width = 80, Height = 30 };
        var window = Show(new StackPanel { Children = { first, second } });
        Motion.SetFocus(first, Linear().Opacity(0.5));

        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, "	");
        Play(200);
        Assert.Equal(0.5, OpacityOf(first), 6);

        Click(window, Center(second, window));
        Play(200);
        Assert.Equal(1, OpacityOf(first), 6);

        Click(window, Center(first, window));
        Play(200);
        Assert.True(first.IsFocused);
        Assert.Equal(1, OpacityOf(first), 6);
    }

    [AvaloniaFact]
    public void AFocusConditionPlaysOnKeyboardFocusAndOnAClick()
    {
        var first = new Button { Content = "one", Width = 80, Height = 30 };
        var second = new Button { Content = "two", Width = 80, Height = 30 };
        var window = Show(new StackPanel { Children = { first, second } });
        Motion.SetStates(first, States(":focus", Linear().Opacity(0.5)));

        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, "	");
        Play(200);
        Assert.Equal(0.5, OpacityOf(first), 6);

        Click(window, Center(second, window));
        Play(200);
        Assert.Equal(1, OpacityOf(first), 6);

        Click(window, Center(first, window));
        Play(200);
        Assert.Equal(0.5, OpacityOf(first), 6);
    }

    [AvaloniaFact]
    public void WhileHoverPlaysOnHoverAndMatchesItsBuilderTwin()
    {
        var card = Box();
        var twin = Box();
        var cardWindow = Show(card);
        var twinWindow = Show(twin);
        card.WhileHover(b => b.Y(-4).Scale(1.02));
        twin.WhileHover(Presto.Build().Y(-4).Scale(1.02));

        cardWindow.MouseMove(Inside);
        twinWindow.MouseMove(Inside);
        Play(100);
        Assert.InRange(Get(card, "Y"), -3.99, -0.01);
        Assert.Equal(Get(twin, "Y"), Get(card, "Y"), 6);
        Assert.Equal(Get(twin, "Scale"), Get(card, "Scale"), 6);

        Play(2000);
        Assert.Equal(-4, Get(card, "Y"), 6);
        Assert.Equal(1.02, Get(card, "Scale"), 6);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ACodeStateWinsOverADeclaredStateForASharedProperty(AnimationThread thread)
    {
        var box = Box(thread);
        Show(box);
        box.While(".selected", Linear().Opacity(0.7));
        Motion.SetStates(box, States(".selected", Linear().Opacity(0.4).X(10)));

        box.Classes.Add("selected");
        Play(200);
        Assert.Equal(0.7, OpacityOf(box), 6);
        Assert.Equal(10, Get(box, "X"), 6);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void DisposingMidStateReturnsToRest(AnimationThread thread)
    {
        var box = Box(thread);
        Show(box);
        var handle = box.While(".selected", Linear().Opacity(0.5));
        box.Classes.Add("selected");
        Play(50);

        handle.Dispose();
        handle.Dispose();
        Play(200);
        Assert.Equal(1, OpacityOf(box), 6);
        Assert.Empty(PlayingOn(box));

        box.Classes.Remove("selected");
        box.Classes.Add("selected");
        Play(200);
        Assert.Equal(1, OpacityOf(box), 6);
    }

    [AvaloniaFact]
    public void AStyleSharedStatesListKeepsSeparateStatePerControl()
    {
        var view = new MotionXamlView();
        Show(view);
        var first = view.FindControl<Border>("First")!;
        var second = view.FindControl<Border>("Second")!;
        var third = view.FindControl<Border>("Third")!;
        Assert.Same(Motion.GetStates(first), Motion.GetStates(second));
        Assert.Same(Motion.GetStates(first), Motion.GetStates(third));

        first.Classes.Add("selected");
        Play(200);
        second.Classes.Add("selected");
        Play(50);
        Assert.Equal(0.4, OpacityOf(first), 6);
        Assert.InRange(OpacityOf(second), 0.6, 0.8);
        Assert.Equal(1, OpacityOf(third), 6);

        first.Classes.Remove("selected");
        Play(200);
        Assert.Equal(1, OpacityOf(first), 6);
        Assert.Equal(0.4, OpacityOf(second), 6);
        Assert.Equal(1, OpacityOf(third), 6);
    }

    [AvaloniaFact]
    public void LocalStatesAddToAStylesStatesAndWinSharedProperties()
    {
        var view = new MotionXamlView();
        Show(view);
        var tile = view.FindControl<Border>("First")!;
        Motion.SetLocalStates(tile, [
            new MotionState { When = ".selected", Motion = Linear().Scale(1.2) },
            new MotionState { When = ".hot", Motion = Linear().Opacity(0.7) },
        ]);
        Assert.NotNull(Motion.GetStates(tile));

        tile.Classes.Add("selected");
        Play(200);
        Assert.Equal(0.4, OpacityOf(tile), 6);
        Assert.Equal(1.2, Get(tile, "Scale"), 6);

        tile.Classes.Add("hot");
        Play(200);
        Assert.Equal(0.7, OpacityOf(tile), 6);

        tile.Classes.Remove("hot");
        Play(200);
        Assert.Equal(0.4, OpacityOf(tile), 6);
    }

    [AvaloniaFact]
    public void ACodeStateWinsOverStatesAndLocalStates()
    {
        var box = Box();
        Show(box);
        box.While(".selected", Linear().Opacity(0.9));
        Motion.SetStates(box, States(".selected", Linear().Opacity(0.4)));
        Motion.SetLocalStates(box, States(".selected", Linear().Opacity(0.7)));

        box.Classes.Add("selected");
        Play(200);
        Assert.Equal(0.9, OpacityOf(box), 6);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ClearingLocalStatesReturnsItsPropertiesToRestWhileStatesHold(AnimationThread thread)
    {
        var box = Box(thread);
        Show(box);
        Motion.SetStates(box, States(".selected", Linear().Opacity(0.4)));
        Motion.SetLocalStates(box, States(".selected", Linear().Scale(1.2)));
        box.Classes.Add("selected");
        Play(200);

        Motion.SetLocalStates(box, null);
        Play(200);
        Assert.Equal(1, Get(box, "Scale"), 6);
        Assert.Equal(0.4, OpacityOf(box), 6);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ClearingEveryStatePropertyReleasesTheTrackerAndRevertsAtOnce(AnimationThread thread)
    {
        var box = Box(thread);
        Show(box);
        Motion.SetHover(box, Linear().X(10));
        Motion.SetPress(box, Linear().X(5));
        Motion.SetFocus(box, Linear().Rotate(10));
        Motion.SetStates(box, States(".selected", Linear().Opacity(0.4)));
        Motion.SetLocalStates(box, States(".selected", Linear().Scale(1.2)));
        box.Classes.Add("selected");
        Play(50);

        Motion.SetHover(box, null);
        Motion.SetPress(box, null);
        Motion.SetFocus(box, null);
        Motion.SetStates(box, null);
        Motion.SetLocalStates(box, null);
        Tick();
        AssertNothingLeft(box);

        box.Classes.Remove("selected");
        box.Classes.Add("selected");
        Play(200);
        Assert.Empty(PlayingOn(box));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AStatesListChangeRebuildsAndAnimatesToTheNewWinners(AnimationThread thread)
    {
        var box = Box(thread);
        Show(box);
        var states = States(".selected", Linear().Opacity(0.4));
        var localStates = States(".selected", Linear().Scale(1.2));
        Motion.SetStates(box, states);
        Motion.SetLocalStates(box, localStates);
        box.Classes.Add("selected");
        Play(200);

        localStates.Add(new MotionState { When = ".selected", Motion = Linear().Scale(0.8) });
        Play(50);
        Assert.InRange(Get(box, "Scale"), 0.9, 1.1);
        Play(150);
        Assert.Equal(0.8, Get(box, "Scale"), 6);

        states.Clear();
        Play(200);
        Assert.Equal(1, OpacityOf(box), 6);
        Assert.Equal(0.8, Get(box, "Scale"), 6);
    }

    [AvaloniaFact]
    public void ADescendantSelectorSettingStateDrivesTheChild()
    {
        var view = new MotionXamlView();
        var window = Show(view);
        var card = view.FindControl<Border>("Card")!;
        var arrow = view.FindControl<Path>("Arrow")!;

        window.MouseMove(Center(card, window));
        Play(200);
        Assert.Equal("hot", Motion.GetState(arrow));
        Assert.Equal(10, Get(arrow, "X"), 6);

        window.MouseMove(Outside);
        Play(200);
        Assert.Null(Motion.GetState(arrow));
        Assert.Equal(0, Get(arrow, "X"), 6);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ALeavePerPropertyDelayHoldsThatPropertyBeforeItReturns(AnimationThread thread)
    {
        var box = Box(thread);
        var window = Show(box);
        Motion.SetStates(box, States(":pointerover", Linear().Opacity(0.5).X(20), Linear().Property("Opacity", delay: 100)));
        window.MouseMove(Inside);
        Play(200);

        window.MouseMove(Outside);
        Play(80);
        Assert.Equal(0.5, OpacityOf(box), 6);
        Assert.InRange(Get(box, "X"), 1, 8);
        Play(170);
        Assert.Equal(1, OpacityOf(box), 6);
        Assert.Empty(PlayingOn(box));
    }

    [AvaloniaFact]
    public void AStatePropertyWithNoRestThrowsWhenTheStateIsSet()
    {
        var box = Box();

        Assert.Throws<NotSupportedException>(() => Motion.SetStates(box, States(".busy", Presto.Build().Property("NoSuchProperty", 1))));
        Assert.Throws<NotSupportedException>(() => Box().While(".busy", Presto.Build().Property("NoSuchProperty", 1)));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void TwoSpellingsOfOnePropertyShareAWinner(AnimationThread thread)
    {
        var box = Box(thread);
        var window = Show(box);
        Motion.SetHover(box, Linear().Opacity(0.5));
        Motion.SetStates(box, States(".selected", Linear().Property("Visual.Opacity", 0.3)));
        window.MouseMove(Inside);
        box.Classes.Add("selected");
        Play(200);
        Assert.Equal(0.3, OpacityOf(box), 6);

        box.Classes.Remove("selected");
        Play(200);
        Assert.Equal(0.5, OpacityOf(box), 6);
    }

    [AvaloniaFact]
    public void AHoverStateSetWhileThePointerIsAlreadyOverStartsHovered()
    {
        var box = Box();
        var window = Show(box);
        window.MouseMove(Inside);
        Assert.True(box.IsPointerOver);

        Motion.SetHover(box, Linear().Scale(1.2));
        Play(200);

        Assert.Equal(1.2, Get(box, "Scale"), 6);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AConditionChangeWhileDetachedPlaysNothing(AnimationThread thread)
    {
        var panel = new StackPanel();
        Show(panel);
        var box = Box(thread);
        panel.Children.Add(box);
        Motion.SetStates(box, States(".selected", Linear().Opacity(0.4)));
        panel.Children.Remove(box);

        box.Classes.Add("selected");
        Play(200);

        Assert.Empty(PlayingOn(box));
        Assert.Equal(1, OpacityOf(box), 6);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void StateAnimationsCarryTheMotionOrigin(AnimationThread thread)
    {
        List<Timer> created = [];
        Presto.Engine.Diagnostics.Enabled = true;
        Presto.Engine.Diagnostics.TimerCreated += created.Add;
        try
        {
            var box = Box(thread);
            var window = Show(box);
            Motion.SetHover(box, Linear().Opacity(0.5));

            window.MouseMove(Inside);
            Play(200);
            window.MouseMove(Outside);
            Play(16);

            Assert.Equal(2, created.Count);
            Assert.All(created, timer => Assert.Equal("Motion", timer.Origin));
        }
        finally
        {
            Presto.Engine.Diagnostics.TimerCreated -= created.Add;
        }
    }

    [AvaloniaFact]
    public void DetachedControlWithSharedMotionStatesIsCollectable()
    {
        var sharedStates = States(".selected", Linear().Opacity(0.4));
        var sharedLocalStates = States(".selected", Linear().Scale(1.2));
        var panel = new StackPanel();
        var window = Show(panel);

        var detached = AttachAndRemove(panel, sharedStates, sharedLocalStates);
        Dispatcher.UIThread.RunJobs();
        FlushAndCollect(window);

        Assert.False(detached.IsAlive, "a shared MotionStates list kept a detached control alive");

        var other = Box();
        Motion.SetStates(other, sharedStates);
        Motion.SetLocalStates(other, sharedLocalStates);
        panel.Children.Add(other);
        panel.Children.Remove(other);

        sharedStates.Add(new MotionState { When = ".warm", Motion = Linear().X(30) });
        other.Classes.Add("warm");
        panel.Children.Add(other);

        Assert.Equal(30, Get(other, "X"), 6);
        Assert.Empty(Presto.GetAnimations(other));

        sharedLocalStates.Add(new MotionState { When = ".warm", Motion = Linear().Y(20) });
        Play(200);

        Assert.Equal(20, Get(other, "Y"), 6);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference AttachAndRemove(Panel panel, MotionStates states, MotionStates localStates)
    {
        var box = Box();
        Motion.SetStates(box, states);
        Motion.SetLocalStates(box, localStates);
        panel.Children.Add(box);
        box.Classes.Add("selected");
        Play(200);
        panel.Children.Remove(box);
        return new WeakReference(box);
    }
}
