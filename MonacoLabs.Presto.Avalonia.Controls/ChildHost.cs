using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.LogicalTree;

namespace MonacoLabs.Presto;

/// <summary>Makes a control the visual and logical child of another from outside it, once in each list.</summary>
/// <remarks>A template applied again clears the visual children only, so each list is checked on its own.</remarks>
internal static class ChildHost
{
    public static void Add(Control parent, Control child) => Insert(parent, VisualChildren(parent).Count, child);

    /// <summary>Inserts <paramref name="child"/> at <paramref name="index"/> of the visual children, and appends it to the logical ones.</summary>
    public static void Insert(Control parent, int index, Control child)
    {
        var visual = VisualChildren(parent);
        if (!visual.Contains(child))
            visual.Insert(index, child);
        var logical = LogicalChildren(parent);
        if (!logical.Contains(child))
            logical.Add(child);
    }

    public static void Remove(Control parent, Control child)
    {
        VisualChildren(parent).Remove(child);
        LogicalChildren(parent).Remove(child);
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_VisualChildren")]
    private static extern IAvaloniaList<Visual> VisualChildren(Visual visual);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_LogicalChildren")]
    private static extern IAvaloniaList<ILogical> LogicalChildren(StyledElement element);
}
