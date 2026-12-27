using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace MonacoLabs.Presto.Tests;

public class ChildHostTests : BridgeTestBase
{
    [AvaloniaFact]
    public void AddingTwiceKeepsOneEntryInEachList()
    {
        var (parent, first, child) = (new Host(), new Border(), new Border());
        ChildHost.Add(parent, first);

        ChildHost.Add(parent, child);
        ChildHost.Add(parent, child);
        AssertChildren(parent, [first, child], [first, child]);

        parent.Visuals.Remove(child);
        ChildHost.Add(parent, child);
        AssertChildren(parent, [first, child], [first, child]);

        parent.Logicals.Remove(child);
        ChildHost.Add(parent, child);
        AssertChildren(parent, [first, child], [first, child]);
    }

    [AvaloniaFact]
    public void InsertPlacesTheChildAmongTheVisualsAndAppendsItToTheLogicals()
    {
        var (parent, first, child) = (new Host(), new Border(), new Border());
        ChildHost.Add(parent, first);

        ChildHost.Insert(parent, 0, child);
        ChildHost.Insert(parent, 0, child);

        AssertChildren(parent, [child, first], [first, child]);
    }

    [AvaloniaFact]
    public void RemoveTakesTheChildOutOfBothLists()
    {
        var (parent, first, child) = (new Host(), new Border(), new Border());
        ChildHost.Add(parent, first);
        ChildHost.Add(parent, child);
        parent.Visuals.Remove(child);

        ChildHost.Remove(parent, child);
        ChildHost.Remove(parent, child);

        AssertChildren(parent, [first], [first]);
        Assert.Null(child.Parent);
    }

    private static void AssertChildren(Host parent, Control[] visuals, Control[] logicals)
    {
        Assert.Equal(visuals, parent.GetVisualChildren());
        Assert.Equal(logicals, parent.GetLogicalChildren());
    }

    private sealed class Host : Control
    {
        public IList<Avalonia.Visual> Visuals => VisualChildren;

        public IList<ILogical> Logicals => LogicalChildren;
    }
}
