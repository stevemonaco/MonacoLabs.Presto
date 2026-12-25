using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// Arrivals whose stagger depends on the whole batch: each stands at its start values until the layout pass that forms the
/// batch ends, and then plays with its place in it.
/// </summary>
public sealed class PresenceArrivalBatchTests : CompositorTestBase
{
    private static Stagger FromLast => Presto.Stagger(50, new() { From = StaggerFrom.Last });

    private static AnimationBuilder Fade(TweenValue delay) => Presto.Build().Opacity(from: 0, to: 1).Duration(100).Ease("linear").Delay(delay);

    private static Border Cell(int item, AnimationBuilder arrive) => new() { Width = 20, Height = 20, Background = Brushes.Red, Tag = item, [Presence.ArriveProperty] = arrive };

    private static Border[] Cells(int count, AnimationBuilder arrive) => [.. Enumerable.Range(0, count).Select(i => Cell(i, arrive))];

    /// <summary>A loaded panel of 20x20 cells, three to a row.</summary>
    private static WrapPanel Loaded(AnimationThread thread, params Border[] cells)
    {
        var panel = new WrapPanel { Width = 60, HorizontalAlignment = HorizontalAlignment.Left, [PrestoAvalonia.ThreadProperty] = thread };
        panel.Children.AddRange(cells);
        ShowWhite(panel);
        return panel;
    }

    /// <summary>The delay each of <paramref name="cells"/> arrives with, asserting its arrival is its only animation and plays on <paramref name="thread"/>.</summary>
    private static double[] Delays(IEnumerable<Border> cells, AnimationThread thread = AnimationThread.UIThread) =>
        [.. cells.Select(cell => Math.Round(ExitOf(cell, thread).Delay, 1))];

    // No frame may show a row at rest before it has come in, nor one that jumps.
    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void EveryFrameOfAnInitialLoadDrawsItsRowsComingInFromTheLast(AnimationThread thread)
    {
        const int count = 40;
        var arrive = Presto.Build().X(from: 100, to: 0).Duration(160).Ease("linear").Delay(Presto.Stagger(16, new() { From = StaggerFrom.Last }));
        var list = new ItemsControl
        {
            [PrestoAvalonia.ThreadProperty] = thread,
            ItemsSource = Enumerable.Range(0, count),
            ItemTemplate = new FuncDataTemplate<int>((_, _) =>
                new Border { Width = 50, Height = 4, Background = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Left, [Presence.ArriveProperty] = arrive }),
        };
        ShowWhite(list);

        var previous = Lefts();
        Assert.All(previous, left => Assert.InRange(left, 90, 100));
        for (var frame = 0; frame < 60; frame++)
        {
            Run(1);
            var lefts = Lefts();
            for (var i = 0; i < count; i++)
            {
                // A row moves 10 DIP a frame, and its first frame can cover two.
                Assert.True(previous[i] - lefts[i] is >= 0 and <= 21, $"Frame {frame} moves row {i} from {previous[i]} to {lefts[i]}.");
                Assert.True(i == 0 || lefts[i] <= lefts[i - 1], $"Frame {frame} draws row {i} behind row {i - 1}.");
            }
            previous = lefts;
        }
        Assert.All(previous, left => Assert.Equal(0, left));

        int[] Lefts() => [.. Enumerable.Range(0, count).Select(i => Array.FindIndex(Row(list, (4 * i) + 2), pixel => pixel != Colors.White))];
    }

    [AvaloniaTheory]
    [InlineData("center", AnimationThread.UIThread, new[] { 125d, 75, 25, 25, 75, 125 })]
    [InlineData("last", AnimationThread.UIThread, new[] { 250d, 200, 150, 100, 50, 0 })]
    [InlineData("last", AnimationThread.PreferCompositor, new[] { 250d, 200, 150, 100, 50, 0 })]
    [InlineData("range", AnimationThread.UIThread, new[] { 0d, 100, 200, 300, 400, 500 })]
    [InlineData("grid", AnimationThread.UIThread, new[] { 0d, 50, 100, 50, 70.5, 112 })]
    [InlineData("auto grid", AnimationThread.UIThread, new[] { 0d, 50, 100, 50, 70.5, 112 })]
    [InlineData("auto grid", AnimationThread.PreferCompositor, new[] { 0d, 50, 100, 50, 70.5, 112 })]
    [InlineData("point", AnimationThread.UIThread, new[] { 112d, 70.5, 50, 100, 50, 0 })]
    public void AnInitialLoadStaggersOverTheWholeBatch(string kind, AnimationThread thread, double[] expected)
    {
        var stagger = kind switch
        {
            "center" => Presto.Stagger(50, new() { From = StaggerFrom.Center }),
            "last" => FromLast,
            "range" => Presto.Stagger(new[] { 0, 500 }),
            "grid" => Presto.Stagger(50, new() { Grid = [3, 2] }),
            "auto grid" => PrestoAvalonia.Stagger(50),
            _ => PrestoAvalonia.Stagger(50, new() { From = StaggerFrom.Point(50, 30) }),
        };
        // Each starts somewhere else, so cells measured there and not where they rest would have other distances.
        var cells = Cells(6, Fade(stagger).X(from: new FunctionValue((target, _, _) => 40 * (int)((Border)target).Tag!), to: 0));

        Loaded(thread, cells);

        Assert.Equal(expected, Delays(cells, thread));
        Assert.Equal([0d, 40, 80, 120, 160, 200], cells.Select(XOf));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AnOriginThatAttachesLaterInThePassIsMeasuredWhereItIsLaidOut(AnimationThread thread)
    {
        var origin = new Border { Width = 20, Height = 20 };
        var arrive = Fade(PrestoAvalonia.Stagger(50, new() { From = StaggerFrom.Target(origin) }));
        var cells = Cells(6, arrive);

        var panel = Loaded(thread);
        // It wraps below the cells, in the first column.
        panel.Children.AddRange([.. cells, origin]);
        Tick();

        Assert.Equal([100d, 112, 141.5, 50, 70.5, 112], Delays(cells, thread));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, new int[0], new[] { 0d, 50, 100, 150 })]
    [InlineData(AnimationThread.UIThread, new[] { 1 }, new[] { 50d, 0, 50, 100 })]
    [InlineData(AnimationThread.UIThread, new[] { 1, 2 }, new[] { 100d, 50, 0, 50 })]
    [InlineData(AnimationThread.PreferCompositor, new[] { 2 }, new[] { 100d, 50, 0, 50 })]
    public void ABatchSpreadsFromTheLastElementMarkedAsItArrivedOrFromTheFirst(AnimationThread thread, int[] origins, double[] expected)
    {
        var cells = Cells(4, (AnimationBuilder)new FadeExtension { Stagger = 50, FromOrigin = true }.ProvideValue(null!));
        var panel = Loaded(thread);
        foreach (var origin in origins)
            Presence.SetIsOrigin(cells[origin], true);

        panel.Children.AddRange(cells);
        foreach (var origin in origins)
            Presence.SetIsOrigin(cells[origin], false);
        Tick();

        Assert.Equal(expected, Delays(cells, thread));
    }

    [AvaloniaFact]
    public void AStaggerInAValueOrAKeyframeSeesTheWholeBatchToo()
    {
        var percent = Presto.Stagger(new[] { .1, .3 });
        var values = Cells(3, Presto.Build().Opacity(from: percent, to: 1));
        var settings = Cells(3, Presto.Build().Opacity(from: 0, to: 1, delay: FromLast));
        var frames = Cells(3, Presto.Build().Keyframes(keyframes => keyframes.Frame(frame => frame.Property("Opacity", .5).Delay(FromLast)).Frame(frame => frame.Property("Opacity", 1))));

        Loaded(AnimationThread.UIThread, [.. values, .. settings, .. frames]);

        // One panel is one batch, whatever its nine cells play.
        Assert.Equal([.1, .125, .15], values.Select(cell => Math.Round(cell.Opacity, 3)));
        Assert.Equal([250d, 200, 150], Delays(settings));
        Assert.Equal([100d, 50, 0], Delays(frames));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ItemsAddedLaterFormABatchOfTheirOwn(AnimationThread thread)
    {
        var arrive = Fade(FromLast);
        var items = new ObservableCollection<int>([0, 1]);
        var cells = new Dictionary<int, Border>();
        var list = new ItemsControl
        {
            [PrestoAvalonia.ThreadProperty] = thread,
            ItemsSource = items,
            ItemTemplate = new FuncDataTemplate<int>((item, _) => cells[item] = Cell(item, arrive)),
        };
        ShowWhite(list);
        Run(20);

        for (var i = 2; i < 5; i++)
            items.Add(i);
        Tick();

        Assert.Equal([100d, 50, 0], Delays([cells[2], cells[3], cells[4]], thread));
        Assert.Equal([1d, 1], [OpacityOf(cells[0]), OpacityOf(cells[1])]);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AMemberThatLeavesBeforeThePassEndsLeavesTheOthersInOrderAndOneThatReturnsKeepsItsPlace(AnimationThread thread)
    {
        var panel = Loaded(thread);
        var cells = Cells(4, Fade(FromLast));
        panel.Children.AddRange(cells);

        panel.Children.Remove(cells[1]);
        panel.Children.Remove(cells[0]);
        panel.Children.Add(cells[0]);
        Tick();

        Assert.Equal([100d, 50, 0], Delays([cells[0], cells[2], cells[3]], thread));
        Assert.Empty(PlayingOn(cells[1]));
        Assert.Equal(1, cells[1].Opacity);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void APanelTakenOutBeforeThePassEndsLeavesNothingAndPutBackStartsOver(AnimationThread thread)
    {
        var cells = Cells(3, Fade(FromLast));
        var panel = new StackPanel();
        panel.Children.AddRange(cells);
        var host = new Border { [PrestoAvalonia.ThreadProperty] = thread };
        ShowWhite(host);

        host.Child = panel;
        host.Child = null;
        Assert.False(Presence.HasPendingBatch(panel));
        Assert.All(cells, cell => Assert.Empty(PlayingOn(cell)));
        host.Child = panel;
        Tick();

        Assert.Equal([100d, 50, 0], Delays(cells, thread));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AMemberStandsAtItsStartUntilThePassEndsAndItsCallbacksRunOnce(AnimationThread thread)
    {
        var panel = Loaded(thread);
        var (began, completed) = (0, 0);
        var cells = Cells(3, Fade(FromLast).OnBegin(_ => began++).OnComplete(_ => completed++));
        panel.Children.AddRange(cells);

        Assert.Equal([0d, 0, 0], cells.Select(OpacityOf));
        if (thread == AnimationThread.UIThread)
        {
            // The engine ticks before a frame lays out.
            Frames.Advance(Frame);
            Assert.Equal([0d, 0, 0], cells.Select(OpacityOf));
        }
        Assert.Equal(0, began);
        Tick();
        Run(30);

        Assert.Equal((3, 3), (began, completed));
        Assert.Equal([1d, 1, 1], cells.Select(OpacityOf));
    }

    [AvaloniaFact]
    public void EveryOtherCallbackRunsForTheAnimationThatPlaysAlone()
    {
        var panel = Loaded(AnimationThread.UIThread);
        var calls = new List<string>();
        var cell = Cell(0, Fade(FromLast).Loop(1)
            .OnBegin(_ => calls.Add("begin")).OnLoop(_ => calls.Add("loop")).OnPause(_ => calls.Add("pause")).OnRender(_ => calls.Add("render")));
        panel.Children.Add(cell);

        Tick();
        Assert.Empty(calls);

        Run(20);
        Assert.Equal(["begin", "loop"], calls.Where(call => call != "render"));
        Assert.Contains("render", calls);
    }

    [AvaloniaFact]
    public void AFunctionValueAloneStillSeesTheArrivalsSoFar()
    {
        var seen = new List<(int Index, int Total)>();
        var panel = Loaded(AnimationThread.UIThread);

        panel.Children.AddRange(Cells(3, Fade(new FunctionValue((_, index, total) =>
        {
            seen.Add((index, total));
            return 0;
        }))));
        Tick();

        Assert.Equal([(0, 1), (1, 2), (2, 3)], seen);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void RowsAWaitHeldBackStaggerAsOneBatchWhenReleased(AnimationThread thread)
    {
        var gone = new Border { Width = 20, Height = 20, Background = Brushes.Blue, [Presence.ExitProperty] = Presto.Build().Opacity(to: 0).Duration(100) };
        var panel = new StackPanel { Children = { gone }, [PrestoAvalonia.ThreadProperty] = thread, [Presence.ModeProperty] = PresenceMode.Wait };
        ShowWhite(panel);
        var cells = Cells(3, Fade(FromLast));

        panel.Children.Remove(gone);
        panel.Children.AddRange(cells);
        Run(2);
        Assert.All(cells, cell => Assert.Empty(PlayingOn(cell)));
        RunUntil(() => Ghosts(panel).Count == 0);

        Assert.Equal([100d, 50, 0], Delays(cells, thread));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ShowingAnEnterOnShowHostStaggersItsContentAsOneBatch(AnimationThread thread)
    {
        var cells = Cells(3, Fade(FromLast));
        var host = new StackPanel { IsVisible = false, [PrestoAvalonia.ThreadProperty] = thread, [Presence.EnterOnShowProperty] = true };
        host.Children.AddRange(cells);
        ShowWhite(host);

        host.IsVisible = true;
        Tick();

        Assert.Equal([100d, 50, 0], Delays(cells, thread));
    }

    [AvaloniaFact]
    public void ElementsScrolledIntoViewInOneFrameStaggerAsOneBatch()
    {
        var cells = Cells(3, Fade(FromLast));
        foreach (var cell in cells)
            (cell[Presence.RevealProperty], cell[Presence.ArriveProperty]) = (cell[Presence.ArriveProperty], null);
        var panel = new StackPanel();
        panel.Children.AddRange(cells);
        Show(new ScrollViewer { Content = panel });

        RunUntil(() => Presto.GetAnimations(cells[0]).Count > 0);

        Assert.Equal([100d, 50, 0], Delays(cells));
    }

    [AvaloniaFact]
    public void RowsAVirtualizingListRevealsInOnePassStaggerAsOneBatch()
    {
        var reveal = Fade(FromLast);
        var rows = new List<Border>();
        var list = VirtualizedList(new(Enumerable.Range(0, 100).Select(i => $"row{i}")), decorate: row =>
        {
            Presence.SetReveal(row, reveal);
            rows.Add(row);
        });
        ShowWhite(list);

        list.Scroll!.Offset = new Vector(0, 60);
        Tick();

        var delays = Delays(rows.Where(row => Presto.GetAnimations(row).Count > 0).OrderBy(row => SlotOf(row).Y));
        Assert.True(delays.Length > 1);
        Assert.Equal(Enumerable.Range(0, delays.Length).Reverse().Select(i => 50d * i), delays);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ChangingTheBuilderWhileTheyArriveReplaysThemAsOneBatch(AnimationThread thread)
    {
        var cells = Cells(3, Fade(FromLast));
        Loaded(thread, cells);
        Run(2);

        foreach (var cell in cells)
            Presence.SetArrive(cell, Fade(Presto.Stagger(80, new() { From = StaggerFrom.Last })));
        Tick();

        Assert.Equal([160d, 80, 0], Delays(cells, thread));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AnArrivalRemovedBeforeThePassEndsStaysRemoved(AnimationThread thread)
    {
        var panel = Loaded(thread);
        var cells = Cells(2, Fade(FromLast).X(from: 40, to: 0));
        panel.Children.AddRange(cells);

        Presto.Remove(cells[0]);
        Tick();

        Assert.Empty(PlayingOn(cells[0]));
        Assert.NotEmpty(PlayingOn(cells[1]));
        Presto.Remove(cells[1]);
        Assert.Empty(PlayingOn(cells[1]));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void TheScopeTheyArrivedInRevertsThemBeforeAndAfterThePassEnds(AnimationThread thread)
    {
        var panel = Loaded(thread);
        foreach (var resolved in new[] { false, true })
        {
            var cells = Cells(2, Fade(FromLast));
            var scope = new Scope();
            scope.Execute(_ => panel.Children.AddRange(cells));
            if (resolved)
                Tick();
            scope.Revert();
            Tick();

            Assert.All(cells, cell => Assert.Empty(PlayingOn(cell)));
            Assert.Equal([1d, 1], cells.Select(OpacityOf));
        }
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AStateThatHoldsAsTheyArriveKeepsItsPropertiesFromThem(AnimationThread thread)
    {
        var panel = Loaded(thread);
        var cells = Cells(2, Fade(FromLast).Scale(from: .5, to: 1));
        Motion.SetStates(cells[0], [new MotionState { When = ".on", Motion = Presto.Build().Scale(1.5).Duration(100) }]);
        cells[0].Classes.Add("on");

        panel.Children.AddRange(cells);
        Tick();

        Assert.Equal((1.5, .5), (MirrorOf(cells[0]).Scale, MirrorOf(cells[1]).Scale));
        Run(20);
        Assert.Equal((1.5, 1), (MirrorOf(cells[0]).Scale, OpacityOf(cells[0])));
        cells[0].Classes.Remove("on");
        Run(20);
        Assert.Equal((1d, 1d), (MirrorOf(cells[0]).Scale, MirrorOf(cells[1]).Scale));
    }

    [AvaloniaFact]
    public void EveryAnimationOfABatchCarriesThePresenceOrigin()
    {
        Presto.Engine.Diagnostics.Enabled = true;
        var cells = Cells(2, Fade(FromLast));

        Loaded(AnimationThread.UIThread, cells);

        Assert.All(cells, cell => Assert.Equal("Presence", Assert.Single(Presto.GetAnimations(cell)).Origin));
    }

    [AvaloniaFact]
    public void UnderReducedMotionTheReducedFormStaggersOverTheBatch()
    {
        Presto.Defaults.ReducedMotion = true;
        var cells = Cells(3, Fade(FromLast).X(from: 40, to: 0).WhenReduced(reduced => reduced.Opacity(from: 0, to: 1)));

        Loaded(AnimationThread.UIThread, cells);

        Assert.Equal([100d, 50, 0], Delays(cells));
        Assert.Equal([0d, 0, 0], cells.Select(X));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void UnderReduceAllEveryMemberLandsOnItsOwnEndValueInThatPass(AnimationThread thread)
    {
        Presto.Defaults.ReduceAll = true;
        var completed = 0;
        var cells = Cells(3, Presto.Build().Opacity(from: 0, to: Presto.Stagger(new[] { .5, 1 })).Duration(100).OnComplete(_ => completed++));

        Loaded(thread, cells);
        Run(1);

        Assert.Equal([.5, .75, 1], cells.Select(OpacityOf));
        Assert.Equal(3, completed);
    }
}
