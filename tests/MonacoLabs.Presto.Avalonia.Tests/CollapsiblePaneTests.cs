using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// <see cref="Pane"/> (Phase 64e): a 120-wide column with a minimum of 80 beside a star column, its content in a clipping
/// cell, in a 300x100 window.
/// </summary>
public sealed class CollapsiblePaneTests : CompositorTestBase
{
    private const double MinWidth = 80;

    [AvaloniaFact]
    public void CollapsingEasesToZeroAndExpandingRestoresTheDraggedWidth()
    {
        var (column, content) = Stage();
        column.Width = new GridLength(150);
        Tick();

        Pane.Collapse(column, content);
        Run(3);
        Assert.InRange(column.ActualWidth, 1, 149);
        Run(40);
        Assert.Equal(0, column.ActualWidth);
        Assert.True(Pane.IsCollapsed(column));

        Pane.Expand(column, content);
        Run(3);
        Assert.InRange(column.ActualWidth, 1, 149);
        Run(60);
        Assert.Equal(150, column.ActualWidth);
        Assert.False(Pane.IsCollapsed(column));

        // The column ends on a local width, so a splitter's write takes effect.
        column.Width = new GridLength(130);
        Tick();
        Assert.Equal(130, column.ActualWidth);
    }

    [AvaloniaFact]
    public void MinWidthIsLiftedWhileTheWidthMovesAndRestoredOnceExpanded()
    {
        var (column, content) = Stage();

        Pane.Toggle(column, content);
        Assert.Equal(0, column.MinWidth);
        Run(40);
        Assert.Equal(0, column.MinWidth);

        Pane.Toggle(column, content);
        Run(3);
        Assert.Equal(0, column.MinWidth);
        Run(60);
        Assert.Equal(MinWidth, column.MinWidth);
        Assert.Equal(120, column.ActualWidth);
    }

    [AvaloniaFact]
    public void BelowItsMinimumTheContentKeepsItsWidthAndIsClipped()
    {
        var (column, content) = Stage();

        Pane.Collapse(column, content);
        var clipped = false;
        for (var i = 0; i < 40 && column.ActualWidth > 0; i++)
        {
            Run(1);
            if (column.ActualWidth is <= 0 or >= MinWidth)
                continue;
            clipped = true;
            Assert.True(content.Bounds.Width >= MinWidth, $"The content reflowed to {content.Bounds.Width} in a {column.ActualWidth} column.");
            Assert.Equal(0, content.Bounds.X);
        }
        Assert.True(clipped);
    }

    [AvaloniaFact]
    public void AColumnWithoutAMinWidthExpandsBackToItsWidth()
    {
        var (column, content) = Stage(minWidth: 0);

        Pane.Collapse(column, content);
        Run(40);
        Pane.Expand(column, content);
        Run(60);

        Assert.Equal(120, column.ActualWidth);
    }

    [AvaloniaFact]
    public void UnderReducedMotionTheWidthJumps()
    {
        Presto.Defaults.ReducedMotion = true;
        var (column, content) = Stage();

        Pane.Collapse(column, content);
        Run(1);
        Assert.Equal(0, column.ActualWidth);

        Pane.Expand(column, content);
        Run(1);
        Assert.Equal(120, column.ActualWidth);
        Assert.Equal(MinWidth, column.MinWidth);
    }

    [AvaloniaTheory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void ACanceledRunHandsTheColumnToTheSplitter(bool collapse, bool above)
    {
        var (column, content) = Stage();
        content.Margin = new Thickness(0, 0, 6, 0);
        if (!collapse)
        {
            Pane.Collapse(column, content);
            Run(40);
        }
        var run = Pane.Toggle(column, content);
        RunTo(column, above);
        var width = column.Width.Value;

        run.Cancel();
        Tick();

        Assert.Equal(width, column.Width.Value);
        Assert.Equal(above ? MinWidth : 0, column.MinWidth);
        Assert.Equal(above ? 6 : width - MinWidth, content.Margin.Right);
        Assert.Equal(collapse, Pane.IsCollapsed(column));

        column.Width = new GridLength(130);
        Run(3);
        Assert.Equal(130, column.ActualWidth);
        run.Revert();
        Tick();
        Assert.Equal(130, column.ActualWidth);

        if (!collapse)
            Pane.Collapse(column, content);
        Run(40);
        Pane.Expand(column, content);
        Run(60);
        Assert.Equal(collapse ? 120 : 130, column.ActualWidth);
        Assert.Equal((MinWidth, 6), (column.MinWidth, content.Margin.Right));
    }

    [AvaloniaTheory]
    [InlineData("at rest")]
    [InlineData("collapsed")]
    [InlineData("mid-collapse")]
    public void ARevertedRunRestoresTheColumn(string when)
    {
        var (column, content) = Stage();
        content.Margin = new Thickness(0, 0, 6, 0);
        if (when != "at rest")
            Pane.Collapse(column, content);
        if (when == "collapsed")
            Run(40);
        if (when == "mid-collapse")
            RunTo(column, above: false);
        var before = State();

        var run = Pane.Toggle(column, content);
        Run(4);
        Assert.NotEqual(before, State());
        run.Revert();
        Run(3);

        Assert.Equal(before, State());
        if (when != "at rest")
            Pane.Expand(column, content);
        Run(60);
        Assert.Equal((120, MinWidth, 6), (column.ActualWidth, column.MinWidth, content.Margin.Right));
        column.Width = new GridLength(130);
        Tick();
        Assert.Equal(130, column.ActualWidth);

        (GridLength, double, Thickness, bool) State() => (column.Width, column.MinWidth, content.Margin, Pane.IsCollapsed(column));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMutedCompleteStillHandsTheColumnBack(bool replaced)
    {
        var (column, content) = Stage();

        Complete(Pane.Collapse(column, content));
        Assert.Equal((0, 0, -MinWidth), (column.ActualWidth, column.MinWidth, content.Margin.Right));
        var expand = Pane.Expand(column, content);
        Complete(expand);
        Assert.Equal((120, MinWidth, 0), (column.ActualWidth, column.MinWidth, content.Margin.Right));

        column.Width = new GridLength(130);
        Tick();
        Assert.Equal(130, column.ActualWidth);
        expand.Revert();
        Tick();
        Assert.Equal((130, MinWidth, 0), (column.ActualWidth, column.MinWidth, content.Margin.Right));

        void Complete(Animation run)
        {
            Run(3);
            if (replaced)
                run.OnComplete = null;
            run.Complete(muteCallbacks: !replaced);
            Tick();
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ACompletedRunCompletesItsWaits(bool reduced)
    {
        Presto.Defaults.ReducedMotion = reduced;
        var (column, content) = Stage();

        foreach (var width in (double[])[0, 120])
        {
            var run = Pane.Toggle(column, content);
            var (then, orCancel) = (run.Then(), run.ThenOrCancel());
            Run(60);

            Assert.Equal(width, column.ActualWidth);
            Assert.Same(run, await orCancel.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Same(run, await then.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.True(run.Completed);
            Assert.Same(run, await run.ThenOrCancel().WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Same(run, await run.Then().WaitAsync(TimeSpan.FromSeconds(5)));
        }
    }

    [AvaloniaFact]
    public void ARunReplacedByAnotherLeavesTheColumnToIt()
    {
        var (column, content) = Stage();
        var collapse = Pane.Collapse(column, content);
        RunTo(column, above: true);
        var from = column.Width.Value;

        var expand = Pane.Expand(column, content);
        Assert.True(collapse.Canceled);
        Assert.Equal((from, 0), (column.Width.Value, column.MinWidth));
        Run(2);
        collapse.Cancel();
        Assert.Equal(0, column.MinWidth);
        Assert.InRange(column.ActualWidth, from, 119);
        Assert.False(expand.Canceled);

        Run(60);
        Assert.Equal((120, MinWidth), (column.ActualWidth, column.MinWidth));
        Assert.False(Pane.IsCollapsed(column));
    }

    [AvaloniaFact]
    public void AnotherAnimationOfTheWidthTakesOverFromARun()
    {
        var (column, content) = Stage();
        var run = Pane.Collapse(column, content);
        RunTo(column, above: true);
        var from = column.Width.Value;

        Presto.Animate(column, new() { ["Width"] = 200, Duration = 160, Ease = "linear" });
        Assert.True(run.Canceled);
        Run(2);
        Assert.InRange(column.ActualWidth, from, 160);
        Run(20);
        Assert.Equal((200, MinWidth), (column.ActualWidth, column.MinWidth));
    }

    [AvaloniaTheory]
    [InlineData(GridUnitType.Star)]
    [InlineData(GridUnitType.Auto)]
    public void AStarOrAutoColumnThrows(GridUnitType unit)
    {
        var (column, content) = Stage();
        column.Width = new GridLength(1, unit);
        Tick();

        Assert.Throws<ArgumentException>(() => Pane.Collapse(column, content));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACollapsedPanesContentIsOutOfTheAutomationTreeFromTheStart(bool reduced)
    {
        Presto.Defaults.ReducedMotion = reduced;
        var (column, content, button, window) = ButtonStage();
        var peer = AutomationTree.Peer(content);
        Assert.True(AutomationTree.Exposes(window, button));

        Pane.Collapse(column, content);
        Assert.False(AutomationTree.Exposes(window, button));
        Run(40);
        Assert.False(AutomationTree.Exposes(window, button));

        Pane.Expand(column, content);
        Assert.True(AutomationTree.Exposes(window, button));
        Assert.Same(peer, AutomationTree.Peer(content));
        Run(60);
        Assert.True(AutomationTree.Exposes(window, button));
    }

    [AvaloniaFact]
    public void ACollapsedPanesContentKeepsItsFocusWhichAClientCanPlaceInTheWindow()
    {
        var (column, content, button, window) = ButtonStage();
        Assert.True(AutomationTree.Exposes(window, button));
        AssertInWindow();
        button.Focus();

        Pane.Collapse(column, content);
        Run(40);

        Assert.True(button.IsFocused);
        Assert.True(content.IsEffectivelyVisible);
        AssertInWindow();

        void AssertInWindow()
        {
            var root = AutomationTree.Peer(button);
            while (root.GetParent() is { } parent)
                root = parent;
            Assert.Same(AutomationTree.Peer(window), root);
        }
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACollapseCutShortLeavesItsContentInTheAutomationTree(bool revert)
    {
        var (column, content, button, window) = ButtonStage();
        var run = Pane.Collapse(column, content);
        RunTo(column, above: false);

        if (revert)
            run.Revert();
        else
            run.Cancel();

        Assert.True(AutomationTree.Exposes(window, button));
        Run(5);
        Assert.True(AutomationTree.Exposes(window, button));
    }

    [AvaloniaFact]
    public void ACollapsedPanesContentReturnsToTheAutomationTreeWhenSomethingElseShowsIt()
    {
        var (column, content, button, window) = ButtonStage();
        var cell = (Border)content.Parent!;
        var elsewhere = new Border();
        ((Grid)cell.Parent!).Children.Add(elsewhere);
        Grid.SetColumn(elsewhere, 1);
        Pane.Collapse(column, content);
        Run(40);

        column.Width = new GridLength(100);
        Tick();
        Assert.True(AutomationTree.Exposes(window, button));
        column.Width = new GridLength(0);
        Tick();
        Assert.False(AutomationTree.Exposes(window, button));

        cell.Child = null;
        elsewhere.Child = content;
        Tick();
        Assert.True(AutomationTree.Exposes(window, button));
        elsewhere.Child = null;
        cell.Child = content;
        Tick();
        Assert.False(AutomationTree.Exposes(window, button));
    }

    [AvaloniaTheory]
    [InlineData("button", false)]
    [InlineData("button", true)]
    [InlineData("tab stop", false)]
    [InlineData("tab stop", true)]
    [InlineData("list", false)]
    [InlineData("list", true)]
    public void TabSkipsACollapsedPanesContentUntilItExpands(string kind, bool backwards)
    {
        var (column, content, before, after, window) = TabStage(kind);
        var (from, to) = backwards ? (after, before) : (before, after);
        AssertEnters();

        Pane.Collapse(column, content);
        Assert.Same(to, TabFrom());
        Run(40);
        Assert.Same(to, TabFrom());

        Pane.Expand(column, content);
        AssertEnters();
        Run(60);
        AssertEnters();

        void AssertEnters() => Assert.Contains(content, TabFrom().GetSelfAndVisualAncestors());

        Visual TabFrom()
        {
            from.Focus();
            PressTab(window, backwards);
            return (Visual)window.FocusManager!.GetFocusedElement()!;
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TabLeavesACollapsedPaneFromTheControlThatKeptTheFocus(bool backwards)
    {
        var (column, content, before, after, window) = TabStage("button");
        ((Border)content).Child!.Focus();
        Pane.Collapse(column, content);
        Run(40);

        PressTab(window, backwards);

        Assert.Same(backwards ? before : after, window.FocusManager!.GetFocusedElement());
    }

    [AvaloniaTheory]
    [InlineData("expand")]
    [InlineData("cancel")]
    [InlineData("revert")]
    [InlineData("splitter")]
    public void TheAppsOwnTabSettingsReturnWithTheContent(string how)
    {
        var (column, content) = Stage();
        KeyboardNavigation.SetTabNavigation(content, KeyboardNavigationMode.Cycle);
        KeyboardNavigation.SetIsTabStop(content, false);
        var run = Pane.Collapse(column, content);
        Assert.Equal(KeyboardNavigationMode.None, KeyboardNavigation.GetTabNavigation(content));
        if (how is "cancel" or "revert")
            RunTo(column, above: false);
        else
            Run(40);
        KeyboardNavigation.SetTabNavigation(content, KeyboardNavigationMode.Contained);

        if (how == "expand")
            Pane.Expand(column, content);
        else if (how == "cancel")
            run.Cancel();
        else if (how == "revert")
            run.Revert();
        else
            column.Width = new GridLength(100);
        Tick();

        Assert.Equal(KeyboardNavigationMode.Contained, KeyboardNavigation.GetTabNavigation(content));
        Assert.False(KeyboardNavigation.GetIsTabStop(content));
        Assert.False(content.IsAnimating(KeyboardNavigation.IsTabStopProperty));
        Assert.False(content.IsAnimating(KeyboardNavigation.TabOnceActiveElementProperty));
    }

    private static void PressTab(Window window, bool backwards) =>
        window.KeyPress(Key.Tab, backwards ? RawInputModifiers.Shift : RawInputModifiers.None, PhysicalKey.Tab, "\t");

    /// <summary>The pane's column between two buttons, its content a bordered button, a button or a list with a selection.</summary>
    private static (ColumnDefinition Column, Control Content, Button Before, Button After, Window Window) TabStage(string kind)
    {
        Control content = kind switch
        {
            "tab stop" => new Button { Content = "b" },
            "list" => new ListBox { ItemsSource = new[] { "one", "two", "three" }, SelectedIndex = 1 },
            _ => new Border { Child = new Button { Content = "b" } },
        };
        var before = new Button { Content = "before" };
        var after = new Button { Content = "after" };
        var cell = new Border { ClipToBounds = true, Child = content };
        var column = new ColumnDefinition(new GridLength(120)) { MinWidth = MinWidth };
        var grid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(new GridLength(80)), column, new ColumnDefinition(GridLength.Star) },
            Children = { before, cell, after },
        };
        Grid.SetColumn(cell, 1);
        Grid.SetColumn(after, 2);
        var window = new Window { Content = grid, Width = 300, Height = 100 };
        window.Show();
        Tick();
        return (column, content, before, after, window);
    }

    /// <summary>Plays on until the moving column stands above or below its minimum.</summary>
    private void RunTo(ColumnDefinition column, bool above)
    {
        // In steps finer than a frame, as the ease crosses the minimum within the first.
        for (var i = 0; i < 400 && (column.ActualWidth is 0 or 120 || column.ActualWidth > MinWidth != above); i++)
        {
            Frames.Advance(1);
            Tick();
        }
        Assert.InRange(column.ActualWidth, above ? MinWidth : 1, above ? 119 : MinWidth);
    }

    private static (ColumnDefinition Column, Border Content, Button Button, Window Window) ButtonStage()
    {
        var (column, content) = Stage();
        var button = new Button { Content = "b" };
        content.Child = button;
        Tick();
        return (column, content, button, (Window)TopLevel.GetTopLevel(content)!);
    }

    private static (ColumnDefinition Column, Border Content) Stage(double minWidth = MinWidth)
    {
        var content = new Border { Background = Brushes.Red };
        var grid = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(new GridLength(120)) { MinWidth = minWidth }, new ColumnDefinition(GridLength.Star) },
            Children = { new Border { ClipToBounds = true, Child = content } },
        };
        new Window { Content = grid, Width = 300, Height = 100 }.Show();
        Tick();
        return (grid.ColumnDefinitions[0], content);
    }
}
