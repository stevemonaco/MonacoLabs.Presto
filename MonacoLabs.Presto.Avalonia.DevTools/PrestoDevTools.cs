using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MonacoLabs.Presto.Diagnostics;

namespace MonacoLabs.Presto.DevTools;

/// <summary>Shows Presto DevTools, an inspector of what <see cref="Presto.Engine"/> runs, over a window or in one of its own.</summary>
/// <remarks>While DevTools is open for any top level the engine's diagnostics are enabled; closing the last one disables them unless they were on before, thaws and undilates the engine and restores <see cref="PrestoDiagnostics.CaptureCreationTrace"/>. Closing one restores the root speeds set from its inspector and the diagnostic overlays switched from its bar.</remarks>
public static class PrestoDevTools
{
    private static readonly ConditionalWeakTable<TopLevel, EventHandler<KeyEventArgs>> s_attached = new();
    private static readonly ConditionalWeakTable<TopLevel, DevToolsPanel> s_open = new();
    private static int s_openCount;
    private static bool s_captureTraces;
    private static bool s_recorded;

    /// <summary>Where <see cref="Open"/> and <see cref="Toggle"/> show DevTools next, <see cref="DevToolsMode.Floating"/> by default. The panel's own switch button changes it too.</summary>
    public static DevToolsMode Mode { get; set; }

    /// <summary>Toggles DevTools for <paramref name="top"/> whenever <paramref name="gesture"/> is pressed; the default is Ctrl+Shift+F12, since F12 belongs to Avalonia DevTools.</summary>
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

    /// <summary>Closes DevTools for <paramref name="top"/> and stops listening for its gesture.</summary>
    public static void Detach(TopLevel top)
    {
        Close(top);
        if (!s_attached.TryGetValue(top, out var handler))
            return;
        top.RemoveHandler(InputElement.KeyDownEvent, handler);
        s_attached.Remove(top);
    }

    /// <summary>Calls <see cref="Attach"/> on every <see cref="TopLevel"/> as it loads, and enables the engine's diagnostics from the start, so DevTools also lists what was made before it opened.</summary>
    public static AppBuilder UsePrestoDevTools(this AppBuilder builder, KeyGesture? gesture = null) =>
        builder.AfterSetup(_ =>
        {
            Presto.Engine.Diagnostics.Enabled = true;
            Control.LoadedEvent.AddClassHandler<TopLevel>((top, _) => Attach(top, gesture));
        });

    internal static bool IsOpen(TopLevel top) => PanelOf(top) != null;

    internal static DevToolsPanel? PanelOf(TopLevel top) => s_open.TryGetValue(InspectedBy(top), out var panel) ? panel : null;

    /// <summary>Shows DevTools for <paramref name="top"/>, where <see cref="Mode"/> says.</summary>
    public static void Open(TopLevel top)
    {
        top = InspectedBy(top);
        if (IsOpen(top))
            return;
        var panel = new DevToolsPanel(top, () => Close(top), mode => Move(top, mode));
        if (!Show(panel, Mode))
            return;
        s_open.Add(top, panel);
        if (s_openCount++ > 0)
            return;
        s_recorded = Presto.Engine.Diagnostics.Enabled;
        Presto.Engine.Diagnostics.Enabled = true;
        s_captureTraces = PrestoDiagnostics.CaptureCreationTrace;
    }

    // The gesture is attached to every top level, popups and the DevTools window included, where it acts on the window inspected.
    private static TopLevel InspectedBy(TopLevel top)
    {
        var root = OpenPopups.RootOf(top)!;
        return root is DevToolsWindow window ? window.Inspected : root;
    }

    private static bool Show(DevToolsPanel panel, DevToolsMode mode)
    {
        var top = panel.Inspected;
        if (mode == DevToolsMode.Window && top is Window inspected)
        {
            new DevToolsWindow(panel, inspected, () => Close(top)).Show();
            return true;
        }
        if (OverlayLayer.GetOverlayLayer(top) is not { } layer)
            return false;
        layer.Children.Add(new DevToolsOverlay(panel, () => Close(top, detaching: true)));
        return true;
    }

    private static void Move(TopLevel top, DevToolsMode mode)
    {
        if (PanelOf(top) is not { } panel)
            return;
        Mode = mode;
        panel.Host!.Release();
        if (!Show(panel, mode))
            Close(top);
    }

    /// <summary>Closes DevTools for <paramref name="top"/>.</summary>
    public static void Close(TopLevel top) => Close(top, detaching: false);

    private static void Close(TopLevel top, bool detaching)
    {
        top = InspectedBy(top);
        if (!s_open.TryGetValue(top, out var panel))
            return;
        s_open.Remove(top);
        // Removing a visual from inside its own detach runs the detach a second time, so that removal waits for the dispatcher.
        if (detaching)
            Dispatcher.UIThread.Post(panel.Host!.Release);
        else
            panel.Host!.Release();
        panel.Inspector.RestoreSpeeds();
        panel.Transport.Overlays.Restore();
        if (--s_openCount > 0)
            return;
        var engine = Presto.Engine;
        engine.Diagnostics.Enabled = s_recorded;
        engine.Thaw();
        engine.TimeDilation = 1;
        PrestoDiagnostics.CaptureCreationTrace = s_captureTraces;
    }

    /// <summary>Opens DevTools for <paramref name="top"/> when it is closed, and closes it otherwise.</summary>
    public static void Toggle(TopLevel top)
    {
        if (IsOpen(top))
            Close(top);
        else
            Open(top);
    }
}
