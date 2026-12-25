using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// <see cref="Animate.ItemLayoutProperty"/> (DECLARATIVE-LAYOUT-PLAN §5): every item container eases its layout moves,
/// a container realized or recycled lands in one frame, and scrolling a virtualizing list eases nothing.
/// </summary>
/// <remarks>As in <see cref="AnimateLayoutAttachedTests"/>, a held move is still drawn in its old slot the frame after layout moved it.</remarks>
public sealed class ItemLayoutTests : CompositorTestBase
{
    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    public void InsertingAnItemEasesTheContainersBelowAndTheNewOneDoesNotFly(int index)
    {
        var items = new ObservableCollection<string> { "a", "red", "c" };
        var list = Show(new ItemsControl { ItemsSource = items, ItemTemplate = Rows(), VerticalAlignment = VerticalAlignment.Top });
        var start = Top(list);

        items.Insert(index, "green");
        Tick();

        Assert.Equal(start, Top(list));
        // The row held in the new one's slot hides all but its extra width.
        var slot = SlotOf(Row(list, Brushes.Lime));
        Assert.Equal(new Rect(40, slot.Y, 20, slot.Height), Extent(list, Colors.Lime));
    }

    [AvaloniaFact]
    public void ClearingItRevertsEveryArmedContainer()
    {
        var items = new ObservableCollection<string> { "a", "red" };
        var list = Show(new ItemsControl { ItemsSource = items, ItemTemplate = Rows(), VerticalAlignment = VerticalAlignment.Top });
        items.Insert(0, "c");
        Tick();
        Assert.NotEqual(SlotOf(Row(list, Brushes.Red)), Box(list));

        Animate.SetItemLayout(list, null);
        Tick();

        Assert.Equal(SlotOf(Row(list, Brushes.Red)), Box(list));
        Assert.All(list.GetRealizedContainers(), container => Assert.Null(LayoutTransition.Live(container)));
    }

    [AvaloniaFact]
    public void ScrollingAVirtualizedListEasesNothing()
    {
        // Scrolling back up uneven rows after a jump makes the panel correct its estimates, repositioning realized rows.
        var items = new ObservableCollection<string>(Enumerable.Range(0, 80).Select(i => $"row{i}"));
        var list = Show(VirtualizedList(items, item => int.Parse(item[3..]) % 3 == 0 ? 90 : 10));

        for (var y = 2000; y >= 0; y -= 150)
        {
            list.Scroll!.Offset = new Vector(0, y);
            Tick();
            Assert.All(list.GetRealizedContainers(), container => Assert.True(LayoutTransition.Live(container) is { Completed: true }, $"a row eased at offset {y}"));
        }
    }

    [AvaloniaFact]
    public void ScrollingEasesNothingWhenTheContainersSetTheLayoutPropertyThemselves()
    {
        var items = new ObservableCollection<string>(Enumerable.Range(0, 80).Select(i => $"row{i}"));
        var list = VirtualizedList(items, item => int.Parse(item[3..]) % 3 == 0 ? 90 : 10);
        list.Styles.Add(new Style(x => x.OfType<ListBoxItem>()) { Setters = { new Setter(Animate.LayoutProperty, HeldMove) } });
        ShowInWindow(list);

        for (var y = 2000; y >= 0; y -= 150)
        {
            list.Scroll!.Offset = new Vector(0, y);
            Tick();
            Assert.All(list.GetRealizedContainers(), container => Assert.True(LayoutTransition.Live(container) is { Completed: true }, $"a row eased at offset {y}"));
        }
    }

    [AvaloniaFact]
    public void ARecycledContainerLandsAtItsNewIndexInOneFrame()
    {
        // Scrolling from ten short rows to tall ones leaves spare containers in the recycle pool.
        var items = new ObservableCollection<string>(Enumerable.Range(0, 50).Select(i => $"row{i}"));
        var list = Show(VirtualizedList(items, item => int.Parse(item[3..]) < 10 ? 10 : 50));
        var shortRows = list.GetRealizedContainers().ToList();
        for (var y = 50; y <= 200; y += 50)
        {
            list.Scroll!.Offset = new Vector(0, y);
            Tick();
        }
        Tick();

        items.Insert(13, "red");
        Tick();

        Assert.Contains(list.ContainerFromItem("red"), shortRows);
        Assert.Equal(SlotOf(Row(list, Brushes.Red)), Box(list));
    }

    [AvaloniaFact]
    public void RemovingARowEasesTheRowsBelowWhileItsExitPlays()
    {
        var items = new ObservableCollection<string>(Enumerable.Range(0, 50).Select(i => i == 3 ? "red" : $"row{i}"));
        var exit = Presto.Build().Opacity(to: 0).Duration(Held).Ease(Eases.None);
        var list = Show(VirtualizedList(items, decorate: row => Presence.SetExit(row, exit)));
        var start = Top(list);

        items.RemoveAt(1);
        Tick();

        Assert.Single(OverlayLayer.GetOverlayLayer(list)!.Children.OfType<Canvas>());
        Assert.Equal(start, Top(list));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, true)]
    [InlineData(AnimationThread.UIThread, false)]
    [InlineData(AnimationThread.PreferCompositor, true)]
    [InlineData(AnimationThread.PreferCompositor, false)]
    public void FilteringWhileAnItemPutBackStillEntersAndItsNeighborsEaseEndsEveryRowInItsSlotWithNoGhost(AnimationThread thread, bool keepsIt)
    {
        ObservableCollection<string> items = ["a", "red", "c", "d", "e", "f", "g", "h"];
        var view = new FilteredView<string>(items);
        var list = VirtualizedList([], decorate: row =>
        {
            Presence.SetEnter(row, Presto.Build().X(from: 60).Opacity(from: 0).Duration(300).Ease("linear"));
            Presence.SetExit(row, Presto.Build().Opacity(to: 0).Duration(200).Ease("linear"));
        });
        list.ItemsSource = view;
        PrestoAvalonia.SetThread(list, thread);
        Animate.SetItemLayout(list, Presto.Build().Duration(300).Ease("linear"));
        ShowInWindow(list);

        items.Remove("red");
        Run(6);
        items.Insert(1, "red");
        Run(6);
        Assert.InRange(OpacityOf(Row(list, Brushes.Red)), .1, .9);
        Assert.True(LayoutTransition.Live(list.ContainerFromItem("c")!) is { Completed: false });
        view.Filter = item => item is not ("a" or "d") && (keepsIt || item != "red");
        Run(2);
        Assert.NotEmpty(GhostImages(list));
        Run(60);

        Assert.Empty(GhostImages(list));
        string[] expected = keepsIt ? ["red", "c", "e", "f", "g"] : ["c", "e", "f", "g", "h"];
        Assert.Equal(expected, list.GetRealizedContainers().OrderBy(container => container.Bounds.Y).Select(container => container.DataContext));
        Assert.All(list.GetRealizedContainers(), container =>
        {
            Assert.Equal(SlotOf(container), LayoutTransition.MeasureDrawn(container));
            var row = ((ListBoxItem)container).Presenter!.Child!;
            Assert.Equal((1, 0), (OpacityOf(row), XOf(row)));
        });
        var height = RowHeight * (keepsIt ? 4 : 5);
        Assert.Equal(new Rect(0, RowHeight * 5 - height, 40, height), Extent(list, Colors.Blue));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ArmingAContainerThroughBothItsOwnLayoutAndItsListsItemLayoutThrows(bool itemLayoutFirst)
    {
        var items = new ObservableCollection<string> { "a", "red" };
        var list = new ItemsControl { ItemsSource = items, ItemTemplate = Rows(), VerticalAlignment = VerticalAlignment.Top };
        if (itemLayoutFirst)
            Show(list);
        else
            ShowInWindow(list);
        var container = list.ContainerFromIndex(0)!;

        if (itemLayoutFirst)
        {
            Assert.Throws<InvalidOperationException>(() => Animate.SetLayout(container, HeldMove));
        }
        else
        {
            Animate.SetLayout(container, HeldMove);
            Assert.Throws<InvalidOperationException>(() => Animate.SetItemLayout(list, HeldMove));
        }
    }

    [AvaloniaFact]
    public void AClearedContainerIsRevertedAndReleased()
    {
        var items = new ObservableCollection<string> { "a", "red", "c" };
        var list = Show(new ItemsControl { ItemsSource = items, ItemTemplate = Rows(), VerticalAlignment = VerticalAlignment.Top });
        var container = list.ContainerFromItem("red")!;
        Assert.NotNull(Animate.ItemArmOf(container));

        items.Remove("red");
        Tick();

        Assert.Null(Animate.ItemArmOf(container));
        Assert.Null(LayoutTransition.Live(container));
    }

    [AvaloniaFact]
    public void ABuilderALayoutTransitionCannotHonorThrowsWhenSetOnAnEmptyList() =>
        Assert.Throws<NotSupportedException>(() => Animate.SetItemLayout(new ItemsControl(), Presto.Build().X(10)));

    [AvaloniaFact]
    public void ChangingTheListsLayoutModeRearmsEveryContainer()
    {
        var items = new ObservableCollection<string> { "a", "red" };
        var list = Show(new ItemsControl { ItemsSource = items, ItemTemplate = Rows(), VerticalAlignment = VerticalAlignment.Top });
        var red = Row(list, Brushes.Red);
        red.Height = 30;
        Tick();
        Assert.Equal(30, Box(list).Height);

        Animate.SetLayoutMode(list, LayoutAnimateMode.PositionAndSize);
        red.Height = 40;
        Tick();

        Assert.Equal(40, red.Bounds.Height);
        Assert.Equal(30, Box(list).Height);
    }

    [AvaloniaTheory]
    [InlineData(20, 20, 5, new[] { 1 })]
    [InlineData(20, 20, 5, new[] { 1, 2 })]
    [InlineData(20, 20, 5, new[] { 0 })]
    [InlineData(10, 30, 6, new[] { 1 })]
    [InlineData(10, 30, 6, new[] { 1, 2 })]
    public void RowsRealizedByARemovalEaseInWithTheirNeighbors(double even, double odd, int red, int[] removed)
    {
        var items = Items(50);
        items[red] = "red";
        var list = ShowLinear(VirtualizedList(items, item => int.Parse(item[3..]) % 2 == 0 ? even : odd));
        var before = Realized(list);
        Assert.DoesNotContain("red", before);
        var gap = removed.Sum(index => list.ContainerFromIndex(index)!.Bounds.Height);

        foreach (var index in removed.Reverse())
            items.RemoveAt(index);
        Tick();

        Assert.Equal(gap, OffsetOf(list, "red"));
        AssertInStep(list, from: removed[0]);
        for (var sample = 0; sample < 5; sample++)
        {
            Run(4);
            AssertInStep(list, from: removed[0]);
        }
        Assert.InRange(OffsetOf(list, "red"), .1, gap / 2);
        Assert.Equal(SlotOf(list.ContainerFromItem("red")!).Y + OffsetOf(list, "red"), Top(list), 1d);
        Run(20);
        Assert.All(Realized(list), item => Assert.Equal(0, OffsetOf(list, item)));
    }

    [AvaloniaFact]
    public void RowsRealizedByRapidRemovalsStayInStep()
    {
        var items = Items(50);
        var list = ShowLinear(VirtualizedList(items));

        for (var removal = 0; removal < 4; removal++)
        {
            var before = Realized(list);
            items.RemoveAt(1);
            Tick();
            Assert.NotEmpty(Realized(list).Except(before));
            AssertInStep(list, from: 1);
            Run(5);
            AssertInStep(list, from: 1);
        }
        Assert.True(OffsetOf(list, items[4]) > RowHeight);
    }

    [AvaloniaFact]
    public void RemovingAtTheEndOfTheListBringsTheRowsRealizedAtTheTopInWithTheirNeighbors()
    {
        var items = Items(50);
        var list = ShowLinear(VirtualizedList(items));
        list.Scroll!.Offset = new Vector(0, 900);
        Tick();
        var before = Realized(list);

        items.RemoveAt(45);
        Tick();

        Assert.Equal(880, list.Scroll.Offset.Y);
        Assert.Contains("row44", Realized(list).Except(before));
        Assert.Equal(RowHeight, OffsetOf(list, "row44"));
        AssertInStep(list, from: 44);
        Run(8);
        AssertInStep(list, from: 44);
    }

    [AvaloniaFact]
    public void ARecycledContainerRealizedByARemovalStartsFromItsNewPlace()
    {
        var items = Items(50);
        var list = ShowLinear(VirtualizedList(items));
        var container = list.ContainerFromIndex(1)!;

        items.RemoveAt(1);
        Tick();

        Assert.Same(container, list.ContainerFromItem("row5"));
        Assert.Equal(RowHeight, OffsetOf(list, "row5"));
    }

    [AvaloniaFact]
    public void AWheelScrollEasesNoRowItRealizes()
    {
        var list = ShowLinear(VirtualizedList(Items(50)));
        var before = Realized(list);

        WindowOf(list).MouseWheel(new Point(20, 50), new Vector(0, -1));
        Tick();

        Assert.NotEmpty(Realized(list).Except(before));
        Assert.All(Realized(list), item => Assert.Equal(0, OffsetOf(list, item)));
    }

    [AvaloniaFact]
    public void RowsRealizedByARemovalThatLeavesNoNeighborOnlyRecord()
    {
        var items = Items(50);
        var list = ShowLinear(VirtualizedList(items));
        var before = Realized(list);

        for (var i = 0; i < before.Length; i++)
            items.RemoveAt(0);
        Tick();

        Assert.Empty(Realized(list).Intersect(before));
        Assert.All(Realized(list), item => Assert.Equal(0, OffsetOf(list, item)));
    }

    [AvaloniaFact]
    public void RowsRealizedBelowANeighborThatStaysOnlyRecord()
    {
        var items = Items(50);
        var list = ShowLinear(VirtualizedList(items));

        items.RemoveAt(4);
        Tick();

        Assert.Equal(0, OffsetOf(list, "row5"));
    }

    [AvaloniaFact]
    public void AnAddedRowDoesNotFlyInWithTheRowsARemovalRealizes()
    {
        var items = Items(50);
        var list = ShowLinear(VirtualizedList(items));

        items.RemoveAt(1);
        items.RemoveAt(1);
        items.Insert(3, "green");
        Tick();

        Assert.Equal(0, OffsetOf(list, "green"));
        Assert.Equal(2 * RowHeight, OffsetOf(list, "row5"));
    }

    [AvaloniaFact]
    public void UnderReducedMotionARowRealizedByARemovalStandsInItsSlotAtOnce()
    {
        Presto.Defaults.ReducedMotion = true;
        var items = Items(50);
        items[5] = "red";
        var list = VirtualizedList(items);
        Animate.SetItemLayout(list, Recipes.Reflow());
        ShowInWindow(list);

        items.RemoveAt(1);
        Tick();

        Assert.Equal(SlotOf(Row(list, Brushes.Red)), Box(list));
    }

    private static ObservableCollection<string> Items(int count) => new(Enumerable.Range(0, count).Select(i => $"row{i}"));

    private static ListBox ShowLinear(ListBox list)
    {
        Animate.SetItemLayout(list, Presto.Build().Duration(400).Ease("linear"));
        ShowInWindow(list);
        Assert.Equal(0, ((VirtualizingStackPanel)list.ItemsPanelRoot!).CacheLength);
        return list;
    }

    private static string[] Realized(ListBox list) =>
        [.. list.GetRealizedContainers().OrderBy(list.IndexFromContainer).Select(container => (string)list.ItemFromContainer(container)!)];

    private static double OffsetOf(ListBox list, string item) => LayoutTransition.Live(list.ContainerFromItem(item)!)!.Offset.Y;

    /// <summary>Asserts that the realized rows of <paramref name="list"/> from index <paramref name="from"/> on are drawn one right below the other.</summary>
    private static void AssertInStep(ListBox list, int from)
    {
        var drawn = list.GetRealizedContainers().Where(container => list.IndexFromContainer(container) >= from)
            .OrderBy(list.IndexFromContainer).Select(container => LayoutTransition.MeasureDrawn(container)!.Value).ToList();
        for (var i = 1; i < drawn.Count; i++)
            Assert.Equal(drawn[i - 1].Bottom, drawn[i].Top, 6);
    }

    private static T Show<T>(T list) where T : ItemsControl
    {
        Animate.SetItemLayout(list, HeldMove);
        return ShowInWindow(list);
    }
}
