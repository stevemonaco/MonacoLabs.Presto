using System.Runtime.CompilerServices;
using Avalonia.Automation.Peers;
using Avalonia.Controls;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// An overlay's automation peer, in the tree only while <paramref name="shown"/> returns true, with
/// <paramref name="panel"/> as its one child.
/// </summary>
internal sealed class OverlayPeer(Control owner, Control panel, Func<bool> shown, Func<AutomationControlType> role) : ControlAutomationPeer(owner)
{
    private bool _wasShown = shown();

    /// <summary>
    /// Tells a client that has met <paramref name="overlay"/> that it entered or left the tree; call it before focus moves
    /// into the content.
    /// </summary>
    internal static void Refresh(Control overlay)
    {
        if (FromElement(overlay) is OverlayPeer peer)
            peer.Refresh();
    }

    protected override AutomationControlType GetAutomationControlTypeCore() => role();

    protected override bool IsControlElementOverrideCore() => shown() && base.IsControlElementOverrideCore();

    protected override bool IsContentElementOverrideCore() => shown() && base.IsContentElementOverrideCore();

    // Not filtered by visibility: the panel stays visible for its exits, and can show only at the next layout.
    protected override IReadOnlyList<AutomationPeer>? GetChildrenCore() => shown() ? [GetOrCreate(panel)] : null;

    private void Refresh()
    {
        if (shown() == _wasShown)
            return;
        _wasShown = !_wasShown;
        InvalidateChildren();
        // Read at once, which parents the panel: a client told of the focus walks up from it and may read no children first.
        GetChildren();
        // The overlay stays its parent's child, so the parent has to say that its control view changed.
        if (GetParent() is ControlAutomationPeer parent)
            InvalidateChildren(parent);
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "InvalidateChildren")]
    internal static extern void InvalidateChildren(ControlAutomationPeer peer);
}
