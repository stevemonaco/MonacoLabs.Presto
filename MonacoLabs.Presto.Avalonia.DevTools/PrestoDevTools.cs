using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MonacoLabs.Presto.Diagnostics;

namespace MonacoLabs.Presto.DevTools;

/// <summary>Shows the Presto DevTools overlay, an inspector of what <see cref="Presto.Engine"/> runs, over a window.</summary>
/// <remarks>While any overlay is open the engine's diagnostics are enabled; closing the last one disables them, thaws and undilates the engine and restores <see cref="PrestoDiagnostics.CaptureCreationTrace"/>. Closing one restores the root speeds set from its inspector.</remarks>
public static class PrestoDevTools
{
    private static readonly ConditionalWeakTable<TopLevel, EventHandler<KeyEventArgs>> s_attached = new();
    private static readonly ConditionalWeakTable<TopLevel, DevToolsOverlay> s_open = new();
    private static int s_openCount;
    private static bool s_captureTraces;

    /// <summary>Toggles the overlay on <paramref name="top"/> whenever <paramref name="gesture"/> is pressed; the default is Ctrl+Shift+F12, since F12 belongs to Avalonia DevTools.</summary>
    public static void Attach(TopLevel top, KeyGesture? gesture = null)
    {
        if (s_attached.TryGetValue(top, out _))
            return;
        gesture ??= new KeyGesture(Key.F12, KeyModifiers.Control | KeyModifiers.Shift);
        EventHandler<KeyEventArgs> handler = (_, e) =>
        {
            if (!gesture.Matches(e))
                return;
            Toggle(top);
            e.Handled = true;
        };
        top.AddHandler(InputElement.KeyDownEvent, handler, RoutingStrategies.Tunnel);
        s_attached.Add(top, handler);
    }

    /// <summary>Closes the overlay on <paramref name="top"/> and stops listening for its gesture.</summary>
    public static void Detach(TopLevel top)
    {
        Close(top);
        if (!s_attached.TryGetValue(top, out var handler))
            return;
        top.RemoveHandler(InputElement.KeyDownEvent, handler);
        s_attached.Remove(top);
    }

    /// <summary>Calls <see cref="Attach"/> on every <see cref="TopLevel"/> as it loads.</summary>
    public static AppBuilder UsePrestoDevTools(this AppBuilder builder, KeyGesture? gesture = null) =>
        builder.AfterSetup(_ => Control.LoadedEvent.AddClassHandler<TopLevel>((top, _) => Attach(top, gesture)));

    internal static bool IsOpen(TopLevel top) => s_open.TryGetValue(top, out _);

    /// <summary>Shows the overlay in <paramref name="top"/>'s <see cref="OverlayLayer"/>.</summary>
    public static void Open(TopLevel top)
    {
        if (IsOpen(top) || OverlayLayer.GetOverlayLayer(top) is not { } layer)
            return;
        var overlay = new DevToolsOverlay(() => Close(top), () => Close(top, detaching: true));
        layer.Children.Add(overlay);
        s_open.Add(top, overlay);
        if (s_openCount++ > 0)
            return;
        Presto.Engine.Diagnostics.Enabled = true;
        s_captureTraces = PrestoDiagnostics.CaptureCreationTrace;
    }

    /// <summary>Removes the overlay from <paramref name="top"/>.</summary>
    public static void Close(TopLevel top) => Close(top, detaching: false);

    private static void Close(TopLevel top, bool detaching)
    {
        if (!s_open.TryGetValue(top, out var overlay))
            return;
        s_open.Remove(top);
        // Removing a visual from inside its own detach runs the detach a second time, so that removal waits for the dispatcher.
        if (detaching)
            Dispatcher.UIThread.Post(() => Remove(overlay));
        else
            Remove(overlay);
        overlay.Inspector.RestoreSpeeds();
        if (--s_openCount > 0)
            return;
        var engine = Presto.Engine;
        engine.Diagnostics.Enabled = false;
        engine.Thaw();
        engine.TimeDilation = 1;
        PrestoDiagnostics.CaptureCreationTrace = s_captureTraces;
    }

    private static void Remove(DevToolsOverlay overlay) => (overlay.Parent as Panel)?.Children.Remove(overlay);

    /// <summary>Opens the overlay on <paramref name="top"/> when it is closed, and closes it otherwise.</summary>
    public static void Toggle(TopLevel top)
    {
        if (IsOpen(top))
            Close(top);
        else
            Open(top);
    }
}
