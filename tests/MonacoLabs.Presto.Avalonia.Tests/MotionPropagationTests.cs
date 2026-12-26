using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="Motion.StateProperty"/> set on an element drives the states of descendants that set none (GAPS-PLAN §7.2).</summary>
public sealed class MotionPropagationTests : CompositorTestBase
{
    private static AnimationBuilder Linear() => Presto.Build().Duration(100).Ease(Eases.None);

    private static Border Follower(AnimationThread thread)
    {
        var box = Box();
        PrestoAvalonia.SetThread(box, thread);
        Motion.SetStates(box,
        [
            new MotionState { When = "Open", Motion = Linear().Opacity(0.4) },
            new MotionState { When = "Closed", Motion = Linear().X(10) },
        ]);
        return box;
    }

    [AvaloniaTheory]
    [MemberData(nameof(MotionOrchestrationTests.Threads), MemberType = typeof(MotionOrchestrationTests))]
    public void AParentStatePlaysTheChildrensStatesAndClearingItReturnsThemToRest(AnimationThread one, AnimationThread other)
    {
        var first = Follower(one);
        var second = Follower(other);
        var parent = new StackPanel { Children = { first, second } };
        Show(parent);

        Motion.SetState(parent, "Open");
        Play(50);
        Assert.InRange(OpacityOf(first), 0.6, 0.8);
        Play(100);
        Assert.Equal(0.4, OpacityOf(first), 6);
        Assert.Equal(0.4, OpacityOf(second), 6);

        parent.ClearValue(Motion.StateProperty);
        Play(200);
        Assert.Equal(1, OpacityOf(first), 6);
        Assert.Equal(1, OpacityOf(second), 6);
        Assert.Empty(PlayingOn(first));
    }

    [AvaloniaTheory]
    [MemberData(nameof(MotionOrchestrationTests.Threads), MemberType = typeof(MotionOrchestrationTests))]
    public void AChildsOwnStateWinsAndItsChildrenFollowIt(AnimationThread one, AnimationThread other)
    {
        var grandchild = Follower(other);
        var child = Follower(one);
        child.Child = grandchild;
        var parent = new StackPanel { Children = { child } };
        Show(parent);
        Motion.SetState(child, "Closed");

        Motion.SetState(parent, "Open");
        Play(200);
        Assert.Equal(1, OpacityOf(child), 6);
        Assert.Equal(10, XOf(child), 6);
        Assert.Equal(1, OpacityOf(grandchild), 6);
        Assert.Equal(10, XOf(grandchild), 6);

        child.ClearValue(Motion.StateProperty);
        Play(200);
        Assert.Equal(0.4, OpacityOf(child), 6);
        Assert.Equal(0, XOf(child), 6);
        Assert.Equal(0.4, OpacityOf(grandchild), 6);
        Assert.Equal(0, XOf(grandchild), 6);
    }

    [AvaloniaFact]
    public void AGrandchildFollowsThroughAnElementWithoutMotion()
    {
        var grandchild = Follower(AnimationThread.UIThread);
        var parent = new StackPanel { Children = { new Border { Child = grandchild } } };
        Show(parent);

        Motion.SetState(parent, "Open");
        Play(200);
        Assert.Equal(0.4, OpacityOf(grandchild), 6);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AChildAddedUnderAnOpenParentArrivesSnapped(AnimationThread thread)
    {
        var parent = new StackPanel();
        Show(parent);
        Motion.SetState(parent, "Open");

        var child = Follower(thread);
        parent.Children.Add(child);

        Assert.Equal(0.4, OpacityOf(child), 6);
        Play(16);
        Assert.Empty(PlayingOn(child));
        Assert.Equal(0.4, OpacityOf(child), 6);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void DetachingTheParentRevertsTheChildren(AnimationThread thread)
    {
        var child = Follower(thread);
        var parent = new StackPanel { Children = { child } };
        var host = new StackPanel { Children = { parent } };
        Show(host);
        Motion.SetState(parent, "Open");
        Play(50);

        host.Children.Remove(parent);

        Assert.Empty(PlayingOn(child));
        Assert.Equal(1, OpacityOf(child), 6);
    }

    [AvaloniaFact]
    public void ItemsOfAnItemsControlFollowThroughTheirContainers()
    {
        var items = new List<Border>();
        var list = new ItemsControl
        {
            ItemsSource = new[] { "a", "b" },
            ItemTemplate = new FuncDataTemplate<string>((_, _) =>
            {
                var item = Follower(AnimationThread.UIThread);
                items.Add(item);
                return item;
            }),
            VerticalAlignment = VerticalAlignment.Top,
        };
        Show(list);

        Motion.SetState(list, "Open");
        Play(200);
        Assert.Equal(2, items.Count);
        Assert.All(items, item => Assert.Equal(0.4, OpacityOf(item), 6));
    }

    [AvaloniaFact]
    public void AChildsClassesAndPseudoClassesComeFromItself()
    {
        var child = new ToggleButton { Content = "child" };
        var parent = new ToggleButton { Content = child, IsChecked = true, Classes = { "selected" } };
        Motion.SetStates(child,
        [
            new MotionState { When = "Open.selected", Motion = Linear().Opacity(0.4) },
            new MotionState { When = "Open:checked", Motion = Linear().X(10) },
        ]);
        Show(parent);

        Motion.SetState(parent, "Open");
        Play(200);
        Assert.Equal(1, OpacityOf(child), 6);
        Assert.Equal(0, XOf(child), 6);

        child.Classes.Add("selected");
        child.IsChecked = true;
        Play(200);
        Assert.Equal(0.4, OpacityOf(child), 6);
        Assert.Equal(10, XOf(child), 6);
    }

    [AvaloniaFact]
    public void FollowersOfAStateTokensSourceStaggerAsFromAPlainValue()
    {
        var (first, second) = Staggered(tokens: true);

        Assert.Equal(Staggered(tokens: false), (first, second));
        Assert.Equal(0.4, first);
        Assert.InRange(second, 0.5, 0.8);
    }

    private (double First, double Second) Staggered(bool tokens)
    {
        var first = Box();
        var second = Box();
        Motion.SetStates(first, [new MotionState { When = "IsRunning", Motion = Linear().Opacity(0.4) }]);
        Motion.SetStates(second, [new MotionState { When = "IsRunning", Motion = Linear().Opacity(0.4) }]);
        var model = new TokensViewModel { Mode = TokenMode.Break };
        var parent = new StackPanel { DataContext = model, Children = { first, second } };
        Motion.SetStaggerChildren(parent, 50);
        Show(parent);
        if (tokens)
        {
            var extension = new StateTokensExtension(new Binding(nameof(TokensViewModel.Mode)), new Binding(nameof(TokensViewModel.IsRunning)));
            parent.Bind(Motion.StateProperty, (BindingBase)extension.ProvideValue(new ProvidedTarget(parent, Motion.StateProperty)));
        }

        if (tokens)
            model.IsRunning = true;
        else
            Motion.SetState(parent, "Break IsRunning");
        Play(100);

        return (Math.Round(OpacityOf(first), 1), Math.Round(OpacityOf(second), 1));
    }
}
