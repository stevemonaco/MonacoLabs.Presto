using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;

namespace MonacoLabs.Presto.Tests;

/// <summary>A propagation source times its followers' state animations with <c>StaggerChildren</c>, <c>DelayChildren</c> and <c>Order</c> (GAPS-PLAN §7.2).</summary>
public sealed class MotionOrchestrationTests : CompositorTestBase
{
    private readonly Dictionary<Control, double> _begins = [];
    private double _start;

    private Border Child(FunctionValue? delay = null)
    {
        var box = Box();
        var motion = Presto.Build().Duration(100).Ease(Eases.None).Opacity(0).OnBegin(_ => _begins[box] = Frames.Now - _start);
        if (delay != null)
            motion.Delay(delay);
        Motion.SetStates(box, [new MotionState { When = "Open", Motion = motion }]);
        return box;
    }

    /// <summary>The thread of the source, then the one of its followers.</summary>
    public static TheoryData<AnimationThread, AnimationThread> Threads => new()
    {
        { AnimationThread.UIThread, AnimationThread.UIThread },
        { AnimationThread.PreferCompositor, AnimationThread.PreferCompositor },
        { AnimationThread.PreferCompositor, AnimationThread.UIThread },
        { AnimationThread.UIThread, AnimationThread.PreferCompositor },
    };

    private static void Show(Panel parent, AnimationThread source, AnimationThread followers)
    {
        PrestoAvalonia.SetThread(parent, source);
        foreach (var child in parent.Children)
            PrestoAvalonia.SetThread(child, followers);
        Show(parent);
    }

    private void Open(Control parent, double run = 400)
    {
        _start = Frames.Now;
        Motion.SetState(parent, "Open");
        Play(run, 5);
    }


    // The core begins a delayed animation up to 10 ms early here, and one timed from its compositor commit up to 10 ms late.
    private void AssertBegins(Control child, double expected) => Assert.InRange(_begins[child], expected - 10, expected + 10);

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void StaggerChildrenBeginsEachChildItsAmountAfterThePrevious(AnimationThread source, AnimationThread followers)
    {
        var (a, b, c) = (Child(), Child(), Child());
        var parent = new StackPanel { Children = { a, b, c } };
        Motion.SetStaggerChildren(parent, 50);
        Show(parent, source, followers);

        Open(parent);

        AssertBegins(a, 0);
        AssertBegins(b, 50);
        AssertBegins(c, 100);
        Assert.All([a, b, c], child => Assert.Equal(0, OpacityOf(child), 6));
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void AFunctionDelayAddsToTheStaggerAndDelayChildren(AnimationThread source, AnimationThread followers)
    {
        var (a, b) = (Child((_, _, _) => 30), Child((_, _, _) => 30));
        var parent = new StackPanel { Children = { a, b } };
        Motion.SetStaggerChildren(parent, 50);
        Motion.SetDelayChildren(parent, 20);
        Show(parent, source, followers);

        Open(parent);

        AssertBegins(a, 50);
        AssertBegins(b, 100);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void StaggerFromLastReversesTheOrder(AnimationThread source, AnimationThread followers)
    {
        var (a, b, c) = (Child(), Child(), Child());
        var parent = new StackPanel { Children = { a, b, c } };
        Motion.SetStaggerChildren(parent, 50);
        Motion.SetStaggerFrom(parent, StaggerFrom.Last);
        Show(parent, source, followers);

        Open(parent);

        AssertBegins(a, 100);
        AssertBegins(b, 50);
        AssertBegins(c, 0);
    }

    [AvaloniaFact]
    public void StaggerFromRejectsAnElementOrAPointHoweverItIsSet()
    {
        foreach (var origin in new[] { StaggerFrom.Target(new Border()), StaggerFrom.Point(10, 20) })
        {
            var parent = new StackPanel { Styles = { new Style(x => x.OfType<StackPanel>()) { Setters = { new Setter(Motion.StaggerFromProperty, origin) } } } };

            Assert.Throws<ArgumentException>(() => Motion.SetStaggerFrom(new StackPanel(), origin));
            Assert.Throws<ArgumentException>(() => parent.ApplyStyling());
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void TheStaggerFollowsWhereChildrenAreLaidOutRatherThanTreeOrder(AnimationThread source, AnimationThread followers)
    {
        var (a, b, c) = (Child(), Child(), Child());
        Grid.SetRow(a, 2);
        Grid.SetRow(b, 1);
        var parent = new Grid { RowDefinitions = new("Auto,Auto,Auto"), Children = { a, b, c } };
        Motion.SetStaggerChildren(parent, 50);
        Show(parent, source, followers);

        Open(parent);

        AssertBegins(c, 0);
        AssertBegins(b, 50);
        AssertBegins(a, 100);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void DelayChildrenShiftsEveryChild(AnimationThread source, AnimationThread followers)
    {
        var (a, b) = (Child(), Child());
        var parent = new StackPanel { Children = { a, b } };
        Motion.SetDelayChildren(parent, 100);
        Motion.SetStaggerChildren(parent, 50);
        Show(parent, source, followers);

        Open(parent);

        AssertBegins(a, 100);
        AssertBegins(b, 150);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void BeforeChildrenStartsTheChildrenWhenTheParentsOwnAnimationEnds(AnimationThread source, AnimationThread followers)
    {
        var (a, b) = (Child(), Child());
        var parent = new StackPanel { Children = { a, b } };
        Motion.SetStates(parent, [new MotionState { When = "Open", Motion = Presto.Build().Duration(200).Ease(Eases.None).X(10) }]);
        Motion.SetOrder(parent, MotionOrder.BeforeChildren);
        Show(parent, source, followers);

        Open(parent);

        AssertBegins(a, 200);
        AssertBegins(b, 200);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void AParentsSpringEndsWhenItSettles(AnimationThread source, AnimationThread followers)
    {
        var spring = Eases.Spring(stiffness: 400, damping: 20);
        var child = Child();
        var parent = new StackPanel { Children = { child } };
        Motion.SetStates(parent, [new MotionState { When = "Open", Motion = Presto.Build().Ease(spring).X(10) }]);
        Motion.SetOrder(parent, MotionOrder.BeforeChildren);
        Show(parent, source, followers);

        Open(parent, spring.SettlingDuration + 50);

        AssertBegins(child, spring.SettlingDuration);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void AParentsSpringThatKeptItsSpeedEndsWhenItSettles(AnimationThread source, AnimationThread followers)
    {
        var spring = Eases.Spring(stiffness: 120, damping: 12);
        var child = Child();
        var parent = new StackPanel { Children = { child } };
        Motion.SetStates(parent,
        [
            new MotionState { When = "Away", Motion = Presto.Build().Duration(1000).Ease(Eases.None).X(1000) },
            new MotionState { When = "Open", Motion = Presto.Build().Ease(spring).X(10) },
        ]);
        Motion.SetOrder(parent, MotionOrder.BeforeChildren);
        Show(parent, source, followers);
        Motion.SetState(parent, "Away");
        Play(100);

        _start = Frames.Now;
        Motion.SetState(parent, "Open");
        var settles = source == AnimationThread.UIThread ? Assert.Single(Presto.GetAnimations(parent)).Duration : Assert.Single(Holders(parent)).End;
        Play(settles + 50, 5);

        Assert.True(Math.Abs(settles - spring.SettlingDuration) > 50, $"settles in {settles} ms, as from rest");
        AssertBegins(child, settles);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void AfterChildrenStartsTheParentWhenTheLastChildEnds(AnimationThread source, AnimationThread followers)
    {
        var (a, b) = (Child(), Child());
        var parent = new StackPanel { Children = { a, b } };
        Motion.SetStates(parent,
        [
            new MotionState { When = "Open", Motion = Presto.Build().Duration(100).Ease(Eases.None).X(10).OnBegin(_ => _begins[parent] = Frames.Now - _start) },
        ]);
        Motion.SetStaggerChildren(parent, 50);
        Motion.SetOrder(parent, MotionOrder.AfterChildren);
        Show(parent, source, followers);

        Open(parent);

        AssertBegins(b, 50);
        AssertBegins(parent, 150);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void AChildWithItsOwnStateIsLeftOutOfTheStagger(AnimationThread source, AnimationThread followers)
    {
        var (a, b, c) = (Child(), Child(), Child());
        Motion.SetState(b, "Closed");
        var parent = new StackPanel { Children = { a, b, c } };
        Motion.SetStaggerChildren(parent, 50);
        Show(parent, source, followers);

        Open(parent);

        AssertBegins(a, 0);
        AssertBegins(c, 50);
        Assert.False(_begins.ContainsKey(b));
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void ReturningMidStaggerNeverStartsTheWaitingChildrenAndReturnsTheOthersFromWhereTheyStand(AnimationThread source, AnimationThread followers)
    {
        var (a, b, c) = (Child(), Child(), Child());
        var parent = new StackPanel { Children = { a, b, c } };
        Motion.SetState(parent, "Closed");
        Motion.SetStaggerChildren(parent, 50);
        Show(parent, source, followers);

        Open(parent, 70);
        var (aStood, bStood) = (OpacityOf(a), OpacityOf(b));
        Assert.True(aStood < 0.5 && bStood < 1);
        Motion.SetState(parent, "Closed");
        Play(5, 5);
        Assert.InRange(OpacityOf(a), aStood, aStood + 0.2);

        Play(400, 5);
        Assert.False(_begins.ContainsKey(c));
        Assert.All([a, b, c], child => Assert.Equal(1, OpacityOf(child), 6));
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void ClearingTheParentStateStaggersTheChildrenBackToRest(AnimationThread source, AnimationThread followers)
    {
        var (a, b, c) = (Child(), Child(), Child());
        var parent = new StackPanel { Children = { a, b, c } };
        Motion.SetStaggerChildren(parent, 50);
        Show(parent, source, followers);
        Open(parent);

        parent.ClearValue(Motion.StateProperty);
        Play(30, 5);

        Assert.True(OpacityOf(a) > 0);
        Assert.Equal(0, OpacityOf(c), 6);
        Play(400, 5);
        Assert.All([a, b, c], child => Assert.Equal(1, OpacityOf(child), 6));
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void AZeroDurationReturnWaitsOutDelayChildren(AnimationThread source, AnimationThread followers)
    {
        var box = Box();
        Motion.SetStates(box, [new MotionState { When = "Open", Motion = Presto.Build().Duration(0).Opacity(0), Leave = Presto.Build().Duration(0) }]);
        var parent = new StackPanel { Children = { box } };
        Show(parent, source, followers);
        Open(parent, 16);
        Motion.SetDelayChildren(parent, 50);

        parent.ClearValue(Motion.StateProperty);
        Play(25, 5);

        Assert.Equal(0, OpacityOf(box), 6);
        Play(50, 5);
        Assert.Equal(1, OpacityOf(box), 6);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void UnderReduceAllEveryChildLandsAtOnce(AnimationThread source, AnimationThread followers)
    {
        Presto.Defaults.ReduceAll = true;
        var (a, b) = (Child(), Child());
        var parent = new StackPanel { Children = { a, b } };
        Motion.SetDelayChildren(parent, 100);
        Motion.SetStaggerChildren(parent, 50);
        Show(parent, source, followers);

        Open(parent, 16);

        Assert.All([a, b], child => Assert.Equal(0, OpacityOf(child), 6));
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void TogetherStartsTheParentAtOnceAlongsideItsDelayedChildren(AnimationThread source, AnimationThread followers)
    {
        var (a, b) = (Child(), Child());
        var parent = ParentWithOwnState(a, b);
        Motion.SetDelayChildren(parent, 100);
        Motion.SetOrder(parent, MotionOrder.Together);
        Show(parent, source, followers);

        Open(parent);

        AssertBegins(parent, 0);
        AssertBegins(a, 100);
        AssertBegins(b, 100);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void ByDefaultTheParentPlaysTogetherAndChildrenGetNoDelayOrStagger(AnimationThread source, AnimationThread followers)
    {
        var (a, b, c) = (Child(), Child(), Child());
        var parent = ParentWithOwnState(a, b, c);
        Show(parent, source, followers);

        Open(parent);

        Assert.Equal(MotionOrder.Together, Motion.GetOrder(parent));
        Assert.All<Control>([parent, a, b, c], control => AssertBegins(control, 0));
    }

    private StackPanel ParentWithOwnState(params Control[] children)
    {
        var parent = new StackPanel();
        parent.Children.AddRange(children);
        Motion.SetStates(parent,
        [
            new MotionState { When = "Open", Motion = Presto.Build().Duration(100).Ease(Eases.None).X(10).OnBegin(_ => _begins[parent] = Frames.Now - _start) },
        ]);
        return parent;
    }
}
