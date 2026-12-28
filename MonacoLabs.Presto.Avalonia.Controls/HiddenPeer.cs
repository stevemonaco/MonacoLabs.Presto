using System.Runtime.CompilerServices;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Controls;

namespace MonacoLabs.Presto;

/// <summary>
/// Stands in for the automation peer of a control that is still visible, for its motion or because it is only clipped, but
/// is out of the automation tree with all its content.
/// </summary>
/// <remarks>A focused element in the content still finds its way up to the window through it.</remarks>
internal sealed class HiddenPeer : NoneAutomationPeer
{
    private static readonly ConditionalWeakTable<Control, HiddenPeer> s_peers = new();

    private readonly AutomationPeer _own;

    private HiddenPeer(Control owner) : base(owner) => _own = CreatePeerForElement(owner);

    /// <summary>Takes <paramref name="control"/> out of the automation tree, or puts it back with the peer it had.</summary>
    public static void Set(Control control, bool hidden)
    {
        if (FromElement(control) is HiddenPeer == hidden)
            return;
        var stand = s_peers.GetValue(control, static owner => new HiddenPeer(owner));
        PeerOf(control) = hidden ? stand : stand._own;
        if (control.GetVisualParent() is not Control parent || FromElement(parent) is not ControlAutomationPeer above)
            return;
        OverlayPeer.InvalidateChildren(above);
        // Read at once, as a peer gets its parent only then; the stand-in's last, since this read orphans the peer it hides.
        above.GetChildren();
        if (!hidden)
            return;
        stand.InvalidateChildren();
        stand.GetChildren();
    }

    protected override IReadOnlyList<AutomationPeer> GetChildrenCore() => [_own];

    // Parents the content's peers for a walk up, but offers none to a walk down.
    protected override IReadOnlyList<AutomationPeer> GetOrCreateChildrenCore()
    {
        base.GetOrCreateChildrenCore();
        _own.GetChildren();
        return [];
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_automationPeer")]
    private static extern ref AutomationPeer? PeerOf(Control control);
}
