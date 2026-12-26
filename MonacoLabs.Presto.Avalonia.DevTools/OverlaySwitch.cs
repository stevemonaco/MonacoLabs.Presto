using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Rendering;

namespace MonacoLabs.Presto.DevTools;

/// <summary>Turns Avalonia's diagnostic overlays on the inspected top level on and off, with a drop-down that chooses which.</summary>
internal sealed class OverlaySwitch : StackPanel
{
    private static readonly (RendererDebugOverlays Overlay, string Name, string Tip)[] s_choices =
    [
        (RendererDebugOverlays.Fps, "FPS", "Frames rendered per second"),
        (RendererDebugOverlays.DirtyRects, "Dirty rects", "Tints each area as it is repainted"),
        (RendererDebugOverlays.LayoutTimeGraph, "Layout graph", "How long each layout pass took"),
        (RendererDebugOverlays.RenderTimeGraph, "Render graph", "How long each frame took to render"),
    ];

    private readonly RendererDiagnostics _diagnostics;
    private RendererDebugOverlays _last = RendererDebugOverlays.Fps;
    private RendererDebugOverlays _before;
    private RendererDebugOverlays? _set;

    internal OverlaySwitch(TopLevel inspected)
    {
        _diagnostics = inspected.RendererDiagnostics;
        Orientation = Orientation.Horizontal;
        Toggle.Click += (_, _) => Set(_diagnostics.DebugOverlays == RendererDebugOverlays.None ? _last : RendererDebugOverlays.None);
        Choices = new ToggleButton[s_choices.Length];
        var menu = new StackPanel { Spacing = 2 };
        for (var i = 0; i < s_choices.Length; i++)
        {
            var (overlay, name, tip) = s_choices[i];
            var choice = Choices[i] = DevToolsUi.Flat(new ToggleButton { Content = name, HorizontalAlignment = HorizontalAlignment.Stretch }, tip);
            choice.Click += (_, _) => Set(_diagnostics.DebugOverlays ^ overlay);
            menu.Children.Add(choice);
        }
        More.Width = 18;
        More.Flyout = new Flyout { Content = menu, Placement = PlacementMode.BottomEdgeAlignedLeft };
        Children.Add(Toggle);
        Children.Add(More);
        Refresh();
    }

    internal ToggleButton Toggle { get; } = DevToolsUi.Icon(new ToggleButton(), DevToolsUi.OverlaysIcon, "Overlays",
        "Show Avalonia's diagnostic overlays on the app, or hide them.\nDocked in the app's window, DevTools' own repaints count too; open it in its own window for clean readings.");

    internal Button More { get; } = DevToolsUi.Icon(new Button(), DevToolsUi.CollapseIcon, "Choose overlays");

    /// <summary>The drop-down's toggles: frame rate, dirty rects, layout graph and render graph.</summary>
    internal ToggleButton[] Choices { get; }

    /// <summary>Shows the overlays now on, whoever switched them.</summary>
    internal void Refresh()
    {
        var shown = _diagnostics.DebugOverlays;
        if (shown != RendererDebugOverlays.None)
            _last = shown;
        Toggle.IsChecked = shown != RendererDebugOverlays.None;
        for (var i = 0; i < Choices.Length; i++)
            Choices[i].IsChecked = shown.HasFlag(s_choices[i].Overlay);
    }

    /// <summary>Puts back the overlays shown before the switch changed them, unless something else has changed them since.</summary>
    internal void Restore()
    {
        if (_set == _diagnostics.DebugOverlays)
            _diagnostics.DebugOverlays = _before;
    }

    private void Set(RendererDebugOverlays overlays)
    {
        if (_set != _diagnostics.DebugOverlays)
            _before = _diagnostics.DebugOverlays;
        _set = overlays;
        _diagnostics.DebugOverlays = overlays;
        Refresh();
    }
}
