using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace MonacoLabs.Presto.Controls;

/// <summary>Asks the most recently opened overlay to dismiss on Escape or the platform's back request, ahead of the app's top-level handlers.</summary>
internal static class Dismissal
{
    internal static readonly IBrush Scrim = new ImmutableSolidColorBrush(Color.FromArgb(0x52, 0, 0, 0));

    private static readonly ConditionalWeakTable<TopLevel, List<Overlay>> s_open = new();

    // Class handlers run before every instance handler on the top level, whenever that one subscribed.
    static Dismissal()
    {
        InputElement.KeyDownEvent.AddClassHandler<TopLevel>((root, e) =>
        {
            if (e.Key == Key.Escape)
                Request(root, e, DismissReason.Escape);
        });
        TopLevel.BackRequestedEvent.AddClassHandler<TopLevel>((root, e) => Request(root, e, DismissReason.Back));
    }

    /// <summary>The adorner and overlay layers an overlay's content sits under.</summary>
    internal static VisualLayerManager CreateLayers()
    {
        var layers = new VisualLayerManager { EnableOverlayLayer = true };
        // Avalonia's overlay layer desires all the space it is offered, which throws in a host that measures with infinity.
        var overlay = OverlayLayer.GetOverlayLayer(layers)!;
        overlay.MaxWidth = overlay.MaxHeight = short.MaxValue;
        return layers;
    }

    /// <summary>
    /// Makes <paramref name="owner"/> dismissible, calling <paramref name="request"/> while it is the newest open overlay on its
    /// top level; while <paramref name="dismissible"/> returns false, the events pass it by, left to whatever it presents in.
    /// </summary>
    internal static void Attach(Control owner, StyledProperty<bool> isOpen, Action<DismissReason> request, Func<bool>? dismissible = null)
    {
        var overlay = new Overlay(owner, isOpen, request, dismissible);
        owner.AttachedToVisualTree += (_, _) => overlay.Track();
        owner.DetachedFromVisualTree += (_, _) => overlay.Untrack();
        owner.PropertyChanged += (_, e) =>
        {
            if (e.Property == isOpen)
                overlay.Track();
        };
        overlay.Track();
    }

    /// <summary>Whether <paramref name="owner"/> lets the user dismiss it, raising <paramref name="dismissing"/> unless <paramref name="canDismiss"/> already refuses.</summary>
    internal static bool Allows(Control owner, bool canDismiss, EventHandler<DismissingEventArgs>? dismissing, DismissReason reason)
    {
        if (!canDismiss)
            return false;
        var args = new DismissingEventArgs(reason);
        dismissing?.Invoke(owner, args);
        return !args.Cancel;
    }

    private static void Request(TopLevel root, RoutedEventArgs e, DismissReason reason)
    {
        if (!s_open.TryGetValue(root, out var open) || open.Count == 0 || !open[^1].Dismissible)
            return;
        e.Handled = true;
        open[^1].Request(reason);
    }

    private sealed class Overlay(Control owner, StyledProperty<bool> isOpen, Action<DismissReason> request, Func<bool>? dismissible)
    {
        private TopLevel? _root;

        public bool Dismissible => dismissible?.Invoke() ?? true;

        public void Untrack()
        {
            if (_root != null && s_open.TryGetValue(_root, out var previous))
                previous.Remove(this);
            _root = null;
        }

        // Re-adding moves a reopened overlay to the end, so the list stays in opening order.
        public void Track()
        {
            Untrack();
            _root = TopLevel.GetTopLevel(owner);
            if (_root != null && owner.GetValue(isOpen))
                s_open.GetOrCreateValue(_root).Add(this);
        }

        public void Request(DismissReason reason) => request(reason);
    }
}
