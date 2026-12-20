using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;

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
        if (panel is not null) list.ItemsPanel = panel;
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

        for (var i = items.Count - 1; i >= 0; i--) items.RemoveAt(i);
        Dispatcher.UIThread.RunJobs();

        var delays = Delays(window, thread);
        for (var i = 0; i < Five.Length; i++) Assert.Equal(50 * i, delays[Five[i]]);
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
        for (var i = 0; i < 9; i++) Assert.Equal(50 * Math.Sqrt(((i % 3) * (i % 3)) + ((i / 3) * (i / 3))), delays[$"{i}"], tolerance: 0.5);
    }

    /// <summary>Six 20x20 cells, three to a row, that leave with the stagger <paramref name="stagger"/> gives for them.</summary>
    private static (Window Window, Border[] Cells) ShowCells(AnimationThread thread, Func<Border[], Stagger> stagger)
    {
        Border[] cells = [.. Enumerable.Range(0, 6).Select(i => new Border { Width = 20, Height = 20, Background = Brushes.Red, DataContext = $"{i}", Child = new Border() })];
        var exit = FadeOut(stagger(cells));
        foreach (var cell in cells) Presence.SetExit(cell, exit);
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
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void GhostsScatterFromAnElementThatStays(AnimationThread thread)
    {
        var stays = new Border { Width = 20, Height = 20 };
        var (window, cells) = ShowCells(thread, _ => PrestoAvalonia.Stagger(50, new() { From = StaggerFrom.Target(stays) }));
        ((WrapPanel)window.Content!).Children.Add(stays);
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
