using Avalonia.Controls;
using MonacoLabs.Presto.Platform;

namespace MonacoLabs.Presto.DevTools;

/// <summary>Shows the panel in a window of its own, which closes with the window it inspects.</summary>
/// <remarks>It has no owner: an owned window stays above its owner, and would cover what it inspects.</remarks>
internal sealed class DevToolsWindow : Window, IDevToolsHost, IToolWindow
{
    private readonly Window _inspected;
    private readonly Action _closed;
    private bool _released;

    internal DevToolsWindow(DevToolsPanel panel, Window inspected, Action closed)
    {
        _inspected = inspected;
        _closed = closed;
        Title = string.IsNullOrEmpty(inspected.Title) ? "Presto DevTools" : $"Presto DevTools · {inspected.Title}";
        Icon = inspected.Icon;
        Width = 1000;
        Height = 560;
        MinWidth = 360;
        MinHeight = 200;
        RequestedThemeVariant = inspected.ActualThemeVariant;
        Content = panel;
        panel.Host = this;
        inspected.Closed += InspectedClosed;
    }

    public DevToolsMode Mode => DevToolsMode.Window;

    internal Window Inspected => _inspected;

    protected override Type StyleKeyOverride => typeof(Window);

    public void Release()
    {
        if (_released)
            return;
        _released = true;
        _inspected.Closed -= InspectedClosed;
        Content = null;
        Close();
    }

    public void Collapse(bool collapsed)
    {
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (_released)
            return;
        _released = true;
        _inspected.Closed -= InspectedClosed;
        _closed();
    }

    private void InspectedClosed(object? sender, EventArgs e) => Close();
}
