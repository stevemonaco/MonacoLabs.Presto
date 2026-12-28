using System.Collections.ObjectModel;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// Exits under one panel in one dispatcher turn form a batch whose ghosts start together from a Send-priority job,
/// indexed by where they stand, so staggers know the total.
/// </summary>
public sealed class PresenceExitBatchTests : BridgeTestBase
{
    private static readonly string[] Five = ["a", "b", "c", "d", "e"];

    private static AnimationBuilder FadeOut(TweenValue delay) => Presto.Build().Opacity(to: 0).Duration(100).Ease("linear").Delay(delay);

    private static ItemsControl List(ObservableCollection<string> items, AnimationBuilder exit, ITemplate<Panel?>? panel = null)
    {
        var list = new ItemsControl
        {
            ItemsSource = items,
            ItemTemplate = new FuncDataTemplate<string>((_, _) =>
            {
                var row = new Border { Height = 20, Background = Brushes.Red };
                Presence.SetExit(row, exit);
                return row;
            }),
        };
        if (panel is not null)
            list.ItemsPanel = panel;
        return list;
    }

    private static Dictionary<object, double> Delays(Window window, AnimationThread thread) =>
        GhostImages(window).ToDictionary(ghost => ghost.DataContext!, ghost => ExitOf(ghost, thread).Delay);

    private static Window Show(Control content, AnimationThread thread)
    {
        PrestoAvalonia.SetThread(content, thread);
        return Show(content);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ClearingAListBottomUpStaggersTheGhostsTopRowFirst(AnimationThread thread)
    {
        var items = new ObservableCollection<string>(Five);
        var window = Show(List(items, FadeOut(Presto.Stagger(50))), thread);

        for (var i = items.Count - 1; i >= 0; i--)
            items.RemoveAt(i);
        Dispatcher.UIThread.RunJobs();

        var delays = Delays(window, thread);
        for (var i = 0; i < Five.Length; i++)
            Assert.Equal(50 * i, delays[Five[i]]);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AStaggerFromLastDelaysTheTopGhostMost(AnimationThread thread)
    {
        var items = new ObservableCollection<string>(Five);
        var window = Show(List(items, FadeOut(Presto.Stagger(50, new() { From = StaggerFrom.Last }))), thread);

        items.Clear();
        Dispatcher.UIThread.RunJobs();

        var delays = Delays(window, thread);
        Assert.Equal(200, delays["a"]);
        Assert.Equal(0, delays["e"]);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AGridStaggerOverAClearedUniformGridDelaysByCellDistance(AnimationThread thread)
    {
        var items = new ObservableCollection<string>(Enumerable.Range(0, 9).Select(i => $"{i}"));
        var grid = new FuncTemplate<Panel?>(() => new UniformGrid { Columns = 3 });
        var window = Show(List(items, FadeOut(Presto.Stagger(50, new() { Grid = [3, 3] })), grid), thread);

        items.Clear();
        Dispatcher.UIThread.RunJobs();

        var delays = Delays(window, thread);
        for (var i = 0; i < 9; i++)
            Assert.Equal(50 * Math.Sqrt(((i % 3) * (i % 3)) + ((i / 3) * (i / 3))), delays[$"{i}"], tolerance: 0.5);
    }

    /// <summary>A canvas of 20-wide cells named by their <c>(x, top, height)</c>, in that order, which leave together.</summary>
    private static (Window Window, Canvas Canvas) ShowCanvas(AnimationThread thread, params (string Name, double X, double Top, double Height)[] cells)
    {
        var canvas = new Canvas { Width = 200, Height = 200 };
        var exit = FadeOut(Presto.Stagger(50));
        foreach (var (name, x, top, height) in cells)
        {
            var cell = new Border { Width = 20, Height = height, Background = Brushes.Red, DataContext = name };
            Canvas.SetLeft(cell, x);
            Canvas.SetTop(cell, top);
            Presence.SetExit(cell, exit);
            canvas.Children.Add(cell);
        }
        return (Show(canvas, thread), canvas);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void BarsOfDifferentHeightsOnOneBaselineLeaveLeftToRight(AnimationThread thread)
    {
        var (window, canvas) = ShowCanvas(thread, ("a", 0, 60, 40), ("b", 30, 20, 80), ("empty", 60, 100, 0), ("c", 90, 80, 20), ("d", 120, 40, 60));

        canvas.Children.Clear();
        Dispatcher.UIThread.RunJobs();

        var delays = Delays(window, thread);
        Assert.False(delays.ContainsKey("empty"));
        Assert.Equal([0, 50, 100, 150], new[] { delays["a"], delays["b"], delays["c"], delays["d"] });
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void TopAlignedCardsOfDifferentHeightsLeaveLeftToRight(AnimationThread thread)
    {
        var (window, canvas) = ShowCanvas(thread, ("c", 100, 0, 40), ("a", 0, 0, 60), ("e", 50, 70, 30), ("b", 50, 0, 20), ("d", 0, 70, 20));

        canvas.Children.Clear();
        Dispatcher.UIThread.RunJobs();

        var delays = Delays(window, thread);
        Assert.Equal([0, 50, 100, 150, 200], new[] { delays["a"], delays["b"], delays["c"], delays["d"], delays["e"] });
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ARightToLeftLineLeavesRightToLeft(AnimationThread thread)
    {
        var (window, canvas) = ShowCanvas(thread, ("a", 0, 80, 20), ("b", 30, 40, 60), ("c", 60, 60, 40));
        canvas.FlowDirection = FlowDirection.RightToLeft;
        Dispatcher.UIThread.RunJobs();
        var drawnAt = canvas.Children.ToDictionary(cell => cell.DataContext!, cell => cell.TranslatePoint(default, window)!.Value.X);

        canvas.Children.Clear();
        Dispatcher.UIThread.RunJobs();

        var delays = Delays(window, thread);
        Assert.True(drawnAt["a"] > drawnAt["b"] && drawnAt["b"] > drawnAt["c"]);
        Assert.Equal([0, 50, 100], new[] { delays["a"], delays["b"], delays["c"] });
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ARightToLeftLineOfItemsLeavesRightToLeft(AnimationThread thread)
    {
        var items = new ObservableCollection<string> { "a", "b", "c" };
        var list = List(items, FadeOut(Presto.Stagger(50)), new FuncTemplate<Panel?>(() => new UniformGrid { Rows = 1 }));
        list.FlowDirection = FlowDirection.RightToLeft;
        var window = Show(list, thread);

        items.Clear();
        Dispatcher.UIThread.RunJobs();

        var delays = Delays(window, thread);
        Assert.Equal([0, 50, 100], new[] { delays["a"], delays["b"], delays["c"] });
    }

    /// <summary>Six 20x20 cells, three to a row, that leave with the stagger <paramref name="stagger"/> gives for them.</summary>
    private static (Window Window, Border[] Cells) ShowCells(AnimationThread thread, Func<Border[], Stagger> stagger)
    {
        Border[] cells = [.. Enumerable.Range(0, 6).Select(i => new Border { Width = 20, Height = 20, Background = Brushes.Red, DataContext = $"{i}", Child = new Border() })];
        var exit = FadeOut(stagger(cells));
        foreach (var cell in cells)
            Presence.SetExit(cell, exit);
        var panel = new WrapPanel { Width = 60 };
        panel.Children.AddRange(cells);
        return (Show(panel, thread), cells);
    }

    private static double[] InOrder(Dictionary<object, double> delays) => [.. delays.OrderBy(pair => pair.Key).Select(pair => Math.Round(pair.Value, 1))];

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AnAutoGridMeasuresWhereTheGhostsStandForEachBatch(AnimationThread thread)
    {
        var (window, cells) = ShowCells(thread, _ => PrestoAvalonia.Stagger(50));
        var panel = (WrapPanel)window.Content!;

        panel.Children.Clear();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal([0, 50, 100, 50, 70.5, 112], InOrder(Delays(window, thread)));

        panel.Width = 40;
        panel.Children.AddRange(cells);
        Dispatcher.UIThread.RunJobs();
        panel.Children.Clear();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal([0, 50, 50, 70.5, 100, 112], InOrder(Delays(window, thread)));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, FlowDirection.LeftToRight)]
    [InlineData(AnimationThread.PreferCompositor, FlowDirection.LeftToRight)]
    [InlineData(AnimationThread.UIThread, FlowDirection.RightToLeft)]
    [InlineData(AnimationThread.PreferCompositor, FlowDirection.RightToLeft)]
    public void GhostsScatterFromAnElementThatStays(AnimationThread thread, FlowDirection direction)
    {
        var stays = new Border { Width = 20, Height = 20 };
        var (window, cells) = ShowCells(thread, _ => PrestoAvalonia.Stagger(50, new() { From = StaggerFrom.Target(stays) }));
        ((WrapPanel)window.Content!).Children.Add(stays);
        window.FlowDirection = direction;
        Dispatcher.UIThread.RunJobs();

        ((WrapPanel)window.Content!).Children.RemoveRange(0, cells.Length);
        Dispatcher.UIThread.RunJobs();

        // It stands a row below the cells, in the first column.
        Assert.Equal([100, 112, 141.5, 50, 70.5, 112], InOrder(Delays(window, thread)));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, false)]
    [InlineData(AnimationThread.UIThread, true)]
    [InlineData(AnimationThread.PreferCompositor, false)]
    [InlineData(AnimationThread.PreferCompositor, true)]
    public void GhostsScatterFromTheGhostOfAnElementThatLeavesWithThem(AnimationThread thread, bool inside)
    {
        var (window, _) = ShowCells(thread, cells => PrestoAvalonia.Stagger(50, new() { From = StaggerFrom.Target(inside ? cells[4].Child! : cells[4]) }));

        ((WrapPanel)window.Content!).Children.Clear();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal([70.5, 50, 70.5, 50, 0, 50], InOrder(Delays(window, thread)));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, false)]
    [InlineData(AnimationThread.UIThread, true)]
    [InlineData(AnimationThread.PreferCompositor, false)]
    [InlineData(AnimationThread.PreferCompositor, true)]
    public void GhostsScatterFromTheGhostOfTheContentOfAContainer(AnimationThread thread, bool virtualized)
    {
        var items = new ObservableCollection<string>(Five);
        var list = virtualized ? new ListBox() : new ItemsControl();
        list.ItemsSource = items;
        list.ItemTemplate = List(items, FadeOut(0)).ItemTemplate;
        var window = Show(list, thread);
        var exit = FadeOut(PrestoAvalonia.Stagger(50, new() { From = StaggerFrom.Target(list.ContainerFromItem("b")!) }));
        foreach (var row in list.GetVisualDescendants().OfType<Border>().Where(border => Presence.GetExit(border) is not null))
            Presence.SetExit(row, exit);

        for (var i = items.Count - 1; i >= 0; i--)
            items.RemoveAt(i);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal([50, 0, 50, 100, 150], InOrder(Delays(window, thread)));
    }

    /// <summary>The command that removes a row clears its mark right after, as a view model that ends a selection does.</summary>
    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, false, "c", new[] { 100d, 50, 0, 50, 100 })]
    [InlineData(AnimationThread.UIThread, true, "c", new[] { 100d, 50, 0, 50, 100 })]
    [InlineData(AnimationThread.PreferCompositor, false, "c", new[] { 100d, 50, 0, 50, 100 })]
    [InlineData(AnimationThread.PreferCompositor, true, "c", new[] { 100d, 50, 0, 50, 100 })]
    [InlineData(AnimationThread.UIThread, false, "", new[] { 0d, 50, 100, 150, 200 })]
    [InlineData(AnimationThread.PreferCompositor, true, "", new[] { 0d, 50, 100, 150, 200 })]
    [InlineData(AnimationThread.UIThread, false, "bd", new[] { 150d, 100, 50, 0, 50 })]
    [InlineData(AnimationThread.PreferCompositor, true, "bd", new[] { 150d, 100, 50, 0, 50 })]
    public void AnExitBatchSpreadsFromTheLastRowMarkedAsItLeftOrFromTheFirst(AnimationThread thread, bool virtualized, string origins, double[] expected)
    {
        Item[] all = [.. Five.Select(name => new Item(name) { IsOrigin = origins.Contains(name) })];
        var items = new ObservableCollection<Item>(all);
        var exit = (AnimationBuilder)new FadeExtension { Out = true, Stagger = 50, FromOrigin = true }.ProvideValue(null!);
        var list = virtualized ? new ListBox() : new ItemsControl();
        list.ItemsSource = items;
        list.ItemTemplate = new FuncDataTemplate<Item>((_, _) => new Border
        {
            Height = 20, Background = Brushes.Red, [Presence.ExitProperty] = exit,
            [!Presence.IsOriginProperty] = CompiledBinding.Create((Item item) => item.IsOrigin),
        });
        var window = Show(list, thread);

        // Bottom up, so that batch order rather than removal order decides between two marks.
        foreach (var item in all.Reverse())
        {
            items.Remove(item);
            item.IsOrigin = false;
        }
        Dispatcher.UIThread.RunJobs();

        var delays = Delays(window, thread);
        Assert.Equal(expected, all.Select(item => delays[item]));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void TheContentOfAHiddenHostLeavesFromTheElementMarkedAsItHid(AnimationThread thread)
    {
        var exit = (AnimationBuilder)new FadeExtension { Out = true, Stagger = 50, FromOrigin = true }.ProvideValue(null!);
        Border[] rows = [.. Five.Select(_ => new Border { Height = 20, [Presence.ExitProperty] = exit })];
        var host = new StackPanel { [Presence.ExitOnHideProperty] = true };
        host.Children.AddRange(rows);
        Show(host, thread);
        Presence.SetIsOrigin(rows[3], true);

        host.IsVisible = false;
        Presence.SetIsOrigin(rows[3], false);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal([150d, 100, 50, 0, 50], rows.Select(row => ExitOf(row, thread).Delay));
    }

    private sealed class Item(string name) : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public bool IsOrigin
        {
            get;
            set
            {
                field = value;
                PropertyChanged?.Invoke(this, new(nameof(IsOrigin)));
            }
        }

        public override string ToString() => name;
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void TwoListsClearedInOneJobStaggerIndependently(AnimationThread thread)
    {
        var first = new ObservableCollection<string>(["a", "b", "c"]);
        var second = new ObservableCollection<string>(["x", "y", "z"]);
        var exit = FadeOut(Presto.Stagger(50));
        var window = Show(new StackPanel { Children = { List(first, exit), List(second, exit) } }, thread);

        first.Clear();
        second.Clear();
        Dispatcher.UIThread.RunJobs();

        var delays = Delays(window, thread);
        Assert.Equal([0, 50, 100], new[] { delays["a"], delays["b"], delays["c"] });
        Assert.Equal([0, 50, 100], new[] { delays["x"], delays["y"], delays["z"] });
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ASingleRemovalPlaysAtIndexZeroOfOne(AnimationThread thread)
    {
        var items = new ObservableCollection<string>(Five);
        (object? Item, int Index, int Total)? seen = null;
        var window = Show(List(items, FadeOut(new FunctionValue((target, index, total) =>
        {
            seen = (((Image)target).DataContext, index, total);
            return 0;
        }))), thread);

        items.Remove("c");
        Dispatcher.UIThread.RunJobs();

        ExitOf(Assert.Single(GhostImages(window)), thread);
        Assert.Equal(("c", 0, 1), seen);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AnElementRemovedAndInsertedAgainInOneJobLeavesNoGhostAndTheOthersKeepTheirIndices(AnimationThread thread)
    {
        var seen = new Dictionary<object, (int Index, int Total)>();
        var exit = FadeOut(new FunctionValue((target, index, total) =>
        {
            seen[((Image)target).DataContext!] = (index, total);
            return 0;
        }));
        var panel = new StackPanel();
        foreach (var name in Five)
        {
            var row = new Border { Height = 20, Background = Brushes.Red, DataContext = name };
            Presence.SetExit(row, exit);
            panel.Children.Add(row);
        }
        var window = Show(panel, thread);
        var d = panel.Children[3];

        panel.Children.RemoveRange(1, 3);
        Assert.Equal(3, GhostImages(window).Count);
        panel.Children.Insert(1, d);
        Dispatcher.UIThread.RunJobs();

        Assert.All(GhostImages(window), ghost => ExitOf(ghost, thread));
        Assert.Equal(["b", "c"], GhostImages(window).Select(ghost => ghost.DataContext).Order());
        Assert.Equal((0, 2), seen["b"]);
        Assert.Equal((1, 2), seen["c"]);
        Assert.False(seen.ContainsKey("d"));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AGhostStandsInTheOverlayUntilTheJobStartsItsExitBeforeAnyLayoutPass(AnimationThread thread)
    {
        var items = new ObservableCollection<string>(Five);
        var window = Show(List(items, FadeOut(0)), thread);
        var laidOutUnstarted = false;
        window.LayoutUpdated += (_, _) => laidOutUnstarted |= GhostImages(window).Any(ghost => !Started(ghost));

        items.Remove("c");
        var ghost = Assert.Single(GhostImages(window));
        Assert.False(Started(ghost));
        Dispatcher.UIThread.RunJobs();

        ExitOf(ghost, thread);
        Assert.False(laidOutUnstarted);

        static bool Started(Image ghost) => FadeOf(ghost) is not null || Presto.GetAnimations(ghost).Count > 0;
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void UnderReduceAllAClearLeavesNoGhostInTheSameCall(AnimationThread thread)
    {
        var items = new ObservableCollection<string>(Five);
        var window = Show(List(items, FadeOut(Presto.Stagger(50))), thread);
        Presto.Defaults.ReduceAll = true;

        items.Clear();

        Assert.Empty(GhostImages(window));
    }
}
