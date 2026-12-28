using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;

namespace MonacoLabs.Presto;

/// <summary>The flyouts, context menus and other popups now open, oldest first, as <see cref="Popover"/>'s class handlers report them.</summary>
internal static class OpenPopups
{
    internal static readonly List<WeakReference<AvaloniaObject>> Owners = [];

    internal static void Record(AvaloniaObject owner, bool open)
    {
        Owners.RemoveAll(entry => !entry.TryGetTarget(out var target) || target == owner);
        if (open)
            Owners.Add(new WeakReference<AvaloniaObject>(owner));
    }

    /// <summary>
    /// Closes the light-dismiss popups on <paramref name="overlay"/>'s window, newest first, except those it sits in, and
    /// calls <paramref name="closed"/> as each has closed, which is later for one that plays its Close.
    /// </summary>
    internal static void CloseFor(Visual overlay, Action closed)
    {
        var root = RootOf(overlay);
        foreach (var entry in Owners.ToArray().Reverse())
        {
            if (!entry.TryGetTarget(out var owner) || PopupOf(owner) is not { IsOpen: true, IsLightDismissEnabled: true } popup ||
                RootOf(popup.PlacementTarget ?? popup) != root || popup.IsLogicalAncestorOf(overlay))
            {
                continue;
            }

            popup.Closed += HandleClosed;
            Popover.Close(owner);

            void HandleClosed(object? sender, EventArgs e)
            {
                popup.Closed -= HandleClosed;
                closed();
            }
        }
    }

    private static Popup? PopupOf(AvaloniaObject owner) => owner switch
    {
        PopupFlyoutBase flyout => flyout.Popup,
        ContextMenu menu => menu.Parent as Popup,
        _ => owner as Popup,
    };

    // A popup opened from inside a native popup has that popup's root as its top level.
    internal static TopLevel? RootOf(Visual visual)
    {
        var root = TopLevel.GetTopLevel(visual);
        while (root is PopupRoot popup)
            root = popup.ParentTopLevel;
        return root;
    }
}
