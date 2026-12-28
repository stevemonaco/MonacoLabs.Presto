using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.DevTools;

/// <summary>
/// The scenes and Lottie views the inspected window has on render-thread engines, counted in one line that opens a read-only
/// list of them. Hidden while there are none.
/// </summary>
internal sealed class RenderThreadList : DockPanel
{
    private readonly TopLevel _inspected;
    private List<RenderThreadWork.Entry> _shown = [];
    private int _version = -1;

    internal RenderThreadList(TopLevel inspected)
    {
        _inspected = inspected;
        IsVisible = false;
        Margin = new Thickness(4, 4, 4, 2);
        Line.TextWrapping = TextWrapping.Wrap;
        Toggle = DevToolsUi.Expander(Line);
        SetDock(Toggle, Dock.Top);
        var entries = new ScrollViewer { Content = Entries, MaxHeight = 80, IsVisible = false };
        Toggle.IsCheckedChanged += (_, _) => entries.IsVisible = Toggle.IsChecked == true;
        Children.Add(Toggle);
        Children.Add(entries);
    }

    internal ToggleButton Toggle { get; }

    internal TextBlock Line { get; } = DevToolsUi.Cell();

    /// <summary>One row per entry, in the order of the list.</summary>
    internal StackPanel Entries { get; } = new() { Margin = new Thickness(18, 0, 0, 0) };

    /// <summary>The host of the entry under the pointer.</summary>
    internal Control? HoveredHost
    {
        get
        {
            for (var i = 0; i < _shown.Count; i++)
            {
                if (Entries.Children[i].IsPointerOver && _shown[i].Host.TryGetTarget(out var host))
                    return host;
            }
            return null;
        }
    }

    /// <summary>Polls the list of render-thread work; the overlay calls it once per frame.</summary>
    internal void Refresh()
    {
        var version = RenderThreadWork.Version;
        if (version == _version)
            return;
        _version = version;
        var listed = RenderThreadWork.Entries.FindAll(entry => entry.Host.TryGetTarget(out var host) && OpenPopups.RootOf(host) == _inspected);
        if (listed.SequenceEqual(_shown))
            return;
        _shown = listed;
        Entries.Children.Clear();
        foreach (var entry in listed)
            Entries.Children.Add(Row(entry));
        IsVisible = listed.Count > 0;
        var scenes = listed.Count(entry => entry.Kind == RenderThreadWork.Kind.Scene);
        string[] counts = [.. Count(scenes, "scene"), .. Count(listed.Count - scenes, "Lottie")];
        Line.Text = $"On the render thread, not affected by freeze or speed: {string.Join(", ", counts)}";
    }

    private static string[] Count(int count, string noun) => count switch
    {
        0 => [],
        1 => [$"1 {noun}"],
        _ => [$"{count} {noun}s"],
    };

    private static Grid Row(RenderThreadWork.Entry entry)
    {
        var name = DevToolsUi.Cell();
        name.Text = entry.Name;
        var host = DevToolsUi.Cell(0.8);
        host.Text = entry.Host.TryGetTarget(out var control) ? TickableRow.Summarize(control) : null;
        Grid.SetColumn(host, 1);
        return new Grid { Background = Brushes.Transparent, ColumnDefinitions = new ColumnDefinitions("2*,3*"), Children = { name, host } };
    }
}
