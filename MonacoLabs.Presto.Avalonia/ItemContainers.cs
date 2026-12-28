using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace MonacoLabs.Presto;

/// <summary>Finds the list and the item container an element belongs to.</summary>
internal static class ItemContainers
{
    /// <summary>
    /// The list whose item <paramref name="parent"/> hosts as content: <paramref name="parent"/> is a list's items panel, an
    /// item container, or part of one's template, such as a <see cref="ListBoxItem"/>'s presenter. Null for anything else.
    /// </summary>
    public static ItemsControl? OwnerOfItem(Visual? parent) =>
        // Found through the panel: a container being recycled has already lost the logical parent ItemsControlFromItemContainer reads.
        (parent is Panel { IsItemsHost: true } ? parent : ItemContainerOf(parent)?.GetVisualParent())?.FindAncestorOfType<ItemsControl>();

    /// <summary>The item container <paramref name="parent"/> is, or is part of the template of; null for anything else.</summary>
    public static Control? ItemContainerOf(Visual? parent)
    {
        if (parent is not Control host)
            return null;
        var container = IsItemContainer(host) ? host : host.TemplatedParent as Control;
        return container is not null && IsItemContainer(container) ? container : null;
    }

    /// <summary>The item container <paramref name="element"/> left with when it, or the container itself, was cut from <paramref name="cutFrom"/>; null for anything else.</summary>
    public static Control? ContainerLeftWith(Control element, Visual? cutFrom) =>
        cutFrom is Panel { IsItemsHost: true } ? element.GetSelfAndVisualAncestors().Last() as Control : ItemContainerOf(cutFrom);

    private static bool IsItemContainer(Control control) => control.GetVisualParent() is Panel { IsItemsHost: true };
}
