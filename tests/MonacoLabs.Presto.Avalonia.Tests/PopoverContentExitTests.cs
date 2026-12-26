using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// <see cref="Presence.ExitOnHideProperty"/> and <see cref="Presence.EnterOnShowProperty"/> on a popup's presenter or its
/// content's root: the content leaves before the popup closes, timed against <see cref="Popover.CloseProperty"/>, and
/// enters on every open.
/// </summary>
public sealed class PopoverContentExitTests : CompositorTestBase
{
    private static readonly string[] s_owners = ["flyout", "flyout style", "menu style", "context", "popup", "popup root"];

    public PopoverContentExitTests() => StepPopoverPolling();

    public static TheoryData<string> Owners => new(s_owners);

    public static MatrixTheoryData<string, bool> OwnersWithAndWithoutClose => new(s_owners, [false, true]);

    public static MatrixTheoryData<string, MotionOrder> Orders => new(["flyout", "context", "popup"], [MotionOrder.Together, MotionOrder.BeforeChildren, MotionOrder.AfterChildren]);

    public static MatrixTheoryData<string, MotionOrder> Reopened => new(["context", "popup"], [MotionOrder.Together, MotionOrder.AfterChildren]);

    private static AnimationBuilder Fade => Presto.Build().Opacity(to: 0).Duration(160).Ease("linear");

    private static AnimationBuilder FadeFromLast => Fade.Delay(Presto.Stagger(160, new() { From = StaggerFrom.Last }));

    [AvaloniaTheory]
    [MemberData(nameof(OwnersWithAndWithoutClose))]
    public void ThePopupStaysOpenWhileItsContentLeavesFromTheLastRowAndOpensCleanAgain(string owner, bool withClose)
    {
        var stage = Stage(owner, FadeFromLast, withClose ? Fade : null);

        for (var open = 0; open < 2; open++)
        {
            stage.Open();
            Tick();
            AssertAtRest(stage);
            var closed = 0;
            void Count(object? sender, EventArgs e) => closed++;
            var popup = (Popup)stage.Presenter().Parent!;
            popup.Closed += Count;

            stage.Close();
            Run(6);
            Assert.Equal(1, stage.Rows[0].Opacity);
            Assert.InRange(stage.Rows[1].Opacity, .2, .8);

            stage.Close();
            Run(7);
            Assert.True(stage.IsOpen());
            Assert.Equal(0, stage.Rows[1].Opacity);
            Assert.InRange(stage.Rows[0].Opacity, .2, .9);
            Assert.Equal(1, stage.Presenter().Opacity);

            if (withClose)
            {
                Run(10);
                Assert.True(stage.IsOpen());
                Assert.Equal(0, stage.Rows[0].Opacity);
                Assert.InRange(stage.Presenter().Opacity, .2, .8);
            }
            Run(10);
            AssertClosed(stage);
            Assert.Equal(1, closed);
            popup.Closed -= Count;
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Orders))]
    public void TheHideOrderTimesCloseAgainstTheContent(string owner, MotionOrder order)
    {
        var stage = Stage(owner, Fade, Fade, order);
        stage.Open();
        Tick();

        stage.Close();
        Run(6);

        var (own, content) = (stage.Presenter().Opacity, stage.Rows[0].Opacity);
        if (order == MotionOrder.AfterChildren)
            Assert.Equal(1, own);
        else
            Assert.InRange(own, .2, .8);
        if (order == MotionOrder.BeforeChildren)
            Assert.Equal(1, content);
        else
            Assert.InRange(content, .2, .8);

        Run(10);
        Assert.Equal(order != MotionOrder.Together, stage.IsOpen());
        Run(10);
        AssertClosed(stage);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Reopened))]
    public void ReopenedMidCloseEveryExitPlaysBackTogether(string owner, MotionOrder order)
    {
        var stage = Stage(owner, Fade, Fade, order);
        var entered = 0;
        Presence.SetEnterOnShow(stage.Host, true);
        foreach (var row in stage.Rows)
            Presence.SetEnter(row, Presto.Build().X(from: 0).Duration(16).OnBegin(_ => entered++));
        stage.Open();
        Run(5);
        Assert.Equal(2, entered);
        stage.Close();
        Run(order == MotionOrder.Together ? 6 : 16);
        var (own, content) = (stage.Presenter().Opacity, stage.Rows[0].Opacity);
        Assert.InRange(own, .2, .8);

        if (stage.Owner is ContextMenu)
            stage.Anchor.RaiseEvent(new ContextRequestedEventArgs());
        else
            stage.Open();
        Run(4);

        Assert.InRange(stage.Presenter().Opacity, own + .15, own + .45);
        Assert.InRange(stage.Rows[0].Opacity, content + .15, content + .45);
        Run(15);
        Assert.True(stage.IsOpen());
        Assert.Equal(2, entered);
        AssertAtRest(stage);

        stage.Close();
        Run(6);
        Assert.InRange(stage.Rows[0].Opacity, .2, .8);
        Run(20);
        AssertClosed(stage);
    }

    [AvaloniaTheory]
    [InlineData("flyout")]
    [InlineData("menu style")]
    public void ShownAtAnotherTargetMidCloseTheContentIsBackAtRest(string owner)
    {
        var stage = Stage(owner, Fade, Fade);
        var other = new Button { Width = 60, Height = 30, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };
        ((Panel)stage.Window.Content!).Children.Add(other);
        stage.Open();
        Tick();
        stage.Close();
        Run(6);

        ((PopupFlyoutBase)stage.Owner).ShowAt(other);
        Tick();

        AssertAtRest(stage);
        Run(30);
        Assert.True(stage.IsOpen());
        AssertAtRest(stage);
    }

    [AvaloniaTheory]
    [InlineData("flyout")]
    [InlineData("menu style")]
    [InlineData("context")]
    [InlineData("popup")]
    [InlineData("popup root")]
    [InlineData("popup single")]
    public void AnAnchorLeavingMidCloseClosesAtOnce(string owner)
    {
        var stage = Stage(owner, Fade, Fade);
        stage.Open();
        Tick();
        stage.Close();
        Run(6);
        Assert.InRange(stage.Rows[0].Opacity, .2, .8);

        ((Panel)stage.Window.Content!).Children.Remove(stage.Owner as Popup ?? (Control)stage.Anchor);

        AssertClosed(stage);
    }

    [AvaloniaTheory]
    [InlineData("flyout", false, false)]
    [InlineData("flyout", true, false)]
    [InlineData("context", false, false)]
    [InlineData("context", true, false)]
    [InlineData("popup", false, false)]
    [InlineData("popup", true, false)]
    [InlineData("popup single", false, false)]
    [InlineData("popup single", true, false)]
    [InlineData("flyout", false, true)]
    [InlineData("popup", false, true)]
    public void ReducedOrWithNothingToPlayThePopupClosesAtOnce(string owner, bool reduceAll, bool nothing)
    {
        Presto.Defaults.ReducedMotion = !reduceAll && !nothing;
        Presto.Defaults.ReduceAll = reduceAll;
        var stage = Stage(owner, nothing ? null : FadeFromLast, nothing ? null : Fade);
        stage.Open();
        Tick();

        stage.Close();
        if (stage.Owner is Popup)
            Frames.Advance(Frame);

        AssertClosed(stage);
    }

    [AvaloniaTheory]
    [InlineData("popup", false)]
    [InlineData("popup", true)]
    [InlineData("popup single", false)]
    [InlineData("popup single", true)]
    public void ALightDismissedPopupTakesItsContentWithTheGhost(string owner, bool withClose)
    {
        var stage = Stage(owner, Fade, withClose ? Fade : null);
        stage.Open();
        Tick();

        Press(stage.Window, new Point(190, 190));

        Assert.False(stage.IsOpen());
        Assert.Equal(withClose ? 1 : 0, Ghosts(stage.Window).Count);
        Run(15);
        AssertClosed(stage);
        stage.Open();
        Assert.True(stage.IsOpen());
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AToolTipTakesItsContentWithTheGhost(bool withClose)
    {
        var (window, anchor) = PopupStage();
        var tip = Hover(window, anchor);
        CloseTip(window, anchor, "local");
        var root = (Control)tip.Content!;
        Presence.SetExitOnHide(root, true);
        Presence.SetExit(root, Fade);
        if (withClose)
            Popover.SetClose(tip, Fade);
        ToolTip.SetIsOpen(anchor, true);
        Tick();

        ToolTip.SetIsOpen(anchor, false);

        Assert.False(tip.IsAttachedToVisualTree());
        Assert.Empty(PlayingOn(root));
        Assert.Equal(withClose ? 1 : 0, Ghosts(window).Count);
        Run(15);
        Assert.Empty(Ghosts(window));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.PreferCompositor)]
    [InlineData(AnimationThread.Compositor)]
    public void TheContentLeavesOnTheUIThreadWhateverItInherits(AnimationThread thread)
    {
        var stage = Stage("flyout", Fade, Fade);
        PrestoAvalonia.SetThread(stage.Host, thread);
        stage.Open();
        Tick();

        stage.Close();
        Run(6);

        Assert.All(stage.Rows, row =>
        {
            Assert.Single(Presto.GetAnimations(row));
            Assert.InRange(row.Opacity, .2, .8);
        });
        Run(20);
        AssertClosed(stage);
    }

    [AvaloniaFact]
    public void RemovingTheLastLeavingRowClosesThePopup()
    {
        var stage = Stage("flyout", Fade, null);
        stage.Open();
        Tick();
        stage.Close();
        Run(3);

        ((Panel)stage.Host).Children.Clear();

        AssertClosed(stage);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Owners))]
    public void EnterOnShowReplaysTheContentsEntrancesOnEveryOpen(string owner)
    {
        var stage = Stage(owner, null, null);
        stage.Set(Presence.ExitOnHideProperty, false);
        stage.Set(Presence.EnterOnShowProperty, true);
        var entered = new List<int>();
        Presence.SetEnter(stage.Rows[0], Enter(0));
        Presence.SetArrive(stage.Rows[1], Enter(1));

        for (var open = 0; open < 2; open++)
        {
            entered.Clear();
            stage.Open();
            Assert.Equal([0d, 0d], stage.Rows.Select(row => row.Opacity));

            Run(6);
            Assert.InRange(stage.Rows[0].Opacity, .2, .8);
            Assert.Equal(0, stage.Rows[1].Opacity);
            Run(20);
            Assert.Equal([0, 1], entered);
            AssertAtRest(stage);
            stage.Close();
            AssertClosed(stage);
        }

        AnimationBuilder Enter(int row) =>
            Presto.Build().Opacity(from: 0, to: 1).Duration(160).Ease("linear").Delay(Presto.Stagger(160)).OnBegin(_ => entered.Add(row));
    }

    [AvaloniaFact]
    public void TheRootOfATemplateIsReadOnTheFirstOpen()
    {
        var (window, anchor) = PopupStage();
        var row = Row(Fade);
        var flyout = new Flyout
        {
            Content = "item",
            ContentTemplate = new FuncDataTemplate<string>((_, _) =>
            {
                var root = new StackPanel { Children = { row } };
                Presence.SetExitOnHide(root, true);
                return root;
            }),
        };
        flyout.ShowAt(anchor);
        Tick();

        flyout.Hide();
        Run(6);

        Assert.True(flyout.IsOpen);
        Assert.InRange(row.Opacity, .2, .8);
        Run(10);
        Assert.False(flyout.IsOpen);
        Assert.Empty(Ghosts(window));
    }

    private static void AssertAtRest(Staged stage)
    {
        foreach (var control in stage.Rows.Prepend(stage.Presenter()))
            Assert.Equal(1, control.Opacity);
        Assert.Empty(Ghosts(stage.Window));
    }

    private void AssertClosed(Staged stage)
    {
        Assert.False(stage.IsOpen());
        AssertAtRest(stage);
        foreach (var control in stage.Rows.Prepend(stage.Presenter()))
            Assert.Empty(Presto.GetAnimations(control));
        Tick();
        Assert.Null(Extent(stage.Window, Colors.Lime));
        Frames.Advance(Frame);
        Assert.Null(Presto.Engine._head);
    }

    private static Border Row(AnimationBuilder? exit)
    {
        var row = Lime();
        Presence.SetExit(row, exit);
        return row;
    }

    private sealed record Staged(Window Window, Button Anchor, AvaloniaObject Owner, Control Host, Control[] Rows, Action<AvaloniaProperty<bool>, bool> Set, Action Open, Action Close, Func<bool> IsOpen, Func<Control> Presenter);

    /// <summary>
    /// An owner over two lime rows that leave with <paramref name="exit"/>. <see cref="Presence.ExitOnHideProperty"/> is set on
    /// its presenter, through a style for the <c>"style"</c> ones, or on its content's root: the rows' panel, or for
    /// <c>"popup single"</c> the only row, which leaves with nothing but wrappers around it.
    /// </summary>
    private static Staged Stage(string owner, AnimationBuilder? exit, AnimationBuilder? close, MotionOrder? order = null)
    {
        var (window, anchor) = PopupStage();
        Control[] rows = owner == "popup single" ? [Row(exit)] : [Row(exit), Row(exit)];
        if (owner is "context" or "menu style")
        {
            rows = Array.ConvertAll(rows, row =>
            {
                row.ClearValue(Presence.ExitProperty);
                var item = new MenuItem { Header = row };
                Presence.SetExit(item, exit);
                return (Control)item;
            });
        }
        if (owner == "context")
        {
            var menu = new ContextMenu();
            foreach (var row in rows)
                menu.Items.Add(row);
            anchor.ContextMenu = menu;
            return Staged(menu, menu, () => menu.Open(anchor), menu.Close, () => menu.IsOpen, () => menu);
        }
        if (owner == "menu style")
        {
            var menu = new MenuFlyout();
            foreach (var row in rows)
                menu.Items.Add(row);
            return Staged(menu, window, () => menu.ShowAt(anchor), menu.Hide, () => menu.IsOpen, () => menu.Popup.Child!);
        }
        var root = rows[0];
        if (rows.Length > 1)
        {
            var panel = new StackPanel();
            panel.Children.AddRange(rows);
            root = panel;
        }
        if (owner.StartsWith("popup", StringComparison.Ordinal))
        {
            var popup = new Popup { Child = new Border { Child = root }, PlacementTarget = anchor, IsLightDismissEnabled = true };
            ((Panel)window.Content!).Children.Add(popup);
            return Staged(popup, owner == "popup" ? popup.Child : root, () => popup.IsOpen = true, () => popup.IsOpen = false, () => popup.IsOpen, () => popup.Child);
        }
        var flyout = new Flyout { Content = root };
        return Staged(flyout, owner == "flyout style" ? window : root, () => flyout.ShowAt(anchor), flyout.Hide, () => flyout.IsOpen, () => flyout.Popup.Child!);

        Staged Staged(AvaloniaObject popover, Control host, Action open, Action hide, Func<bool> isOpen, Func<Control> presenter)
        {
            Popover.SetClose(popover, close);
            Set(Presence.ExitOnHideProperty, true);
            if (order is { } set)
                Presence.SetHideOrder(host, set);
            return new(window, anchor, popover, host, rows, Set, open, hide, isOpen, presenter);

            void Set(AvaloniaProperty<bool> property, bool value)
            {
                if (host == window)
                    window.Styles.Add(new Style(x => owner == "menu style" ? x.OfType<MenuFlyoutPresenter>() : x.OfType<FlyoutPresenter>()) { Setters = { new Setter(property, value) } });
                else
                    host.SetValue(property, value);
            }
        }
    }
}
