using System.Collections.ObjectModel;
using System.Linq.Expressions;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Diagnostics;

namespace MonacoLabs.Presto.DevTools;

/// <summary>
/// The tree of registered roots, their timeline children and their tweens, flattened into a virtualizing list. Rows are
/// kept per timer or tween and updated in place, and recently ended roots follow the live ones, dimmed.
/// </summary>
internal sealed class TickableList : DockPanel
{
    private const string Columns = "3*,2*,3*,70,72,60";

    private static readonly FuncValueConverter<bool, double> s_dimmed = new(ended => ended ? 0.45 : 1);

    private readonly Dictionary<object, TickableRow> _rows = new(ReferenceEqualityComparer.Instance);
    private readonly List<TickableRow> _visible = [];
    private readonly ObservableCollection<TickableRow> _items = [];
    private TickableRow? _selected;
    private bool _syncing;
    private int _generation;

    internal TickableList(TopLevel inspected)
    {
        Pick = new PickMode(inspected);
        StateFilter.ItemsSource = new[] { "All states" }.Concat(Enum.GetNames<TickableState>().Select(n => n.ToLowerInvariant())).ToArray();
        StateFilter.SelectedIndex = 0;
        Filters = new WrapPanel { ItemSpacing = 6, LineSpacing = 4, Children = { Search, StateFilter, HideInternal, CaptureTraces, Pick } };
        var header = Header();
        SetDock(header, Dock.Top);
        Children.Add(header);
        RenderThread = new RenderThreadList(inspected);
        SetDock(RenderThread, Dock.Bottom);
        Children.Add(RenderThread);

        CaptureTraces.IsCheckedChanged += (_, _) => PrestoDiagnostics.CaptureCreationTrace = CaptureTraces.IsChecked == true;

        Rows.ItemsSource = _items;
        Rows.ItemTemplate = new FuncDataTemplate<TickableRow>((_, _) => RowView());
        Rows.Styles.Add(new Style(x => x.OfType<ListBoxItem>())
        {
            Setters = { new Setter(TemplatedControl.PaddingProperty, new Thickness(4, 1)), new Setter(MinHeightProperty, 0d) },
        });
        Rows.SelectionChanged += (_, _) =>
        {
            if (!_syncing)
                _selected = Rows.SelectedItem as TickableRow;
        };
        Rows.PointerMoved += (_, e) => HoveredRow = (e.Source as StyledElement)?.DataContext as TickableRow;
        Rows.PointerExited += (_, _) => HoveredRow = null;
        Rows.DoubleTapped += (_, e) =>
        {
            if ((e.Source as StyledElement)?.DataContext is TickableRow { IsExpandable: true } row && (e.Source as Visual)?.FindAncestorOfType<ToggleButton>(includeSelf: true) == null)
                row.IsExpanded = !row.IsExpanded;
        };
        Children.Add(new Panel { Children = { Rows, Empty } });
    }

    /// <summary>The search and filter controls, which the panel places beside its page buttons.</summary>
    internal WrapPanel Filters { get; }

    /// <summary>Says why the list is empty, while it is.</summary>
    internal TextBlock Empty { get; } = DevToolsUi.Hint();

    internal ComboBox StateFilter { get; } = DevToolsUi.Box(new ComboBox { MinWidth = 104 });

    internal ToggleButton HideInternal { get; } = DevToolsUi.Flat(new ToggleButton { Content = "Hide internal", IsChecked = true }, "Hide the roots Presto's bridge made for itself");

    /// <summary>Sets <see cref="PrestoDiagnostics.CaptureCreationTrace"/>, so roots created from then on record where they were created.</summary>
    internal ToggleButton CaptureTraces { get; } = DevToolsUi.Flat(
        new ToggleButton { Content = "Traces", IsChecked = PrestoDiagnostics.CaptureCreationTrace }, "Record where each new root is created");

    internal TextBox Search { get; } = DevToolsUi.Box(new TextBox { PlaceholderText = "Search id, target, property", Width = 170, VerticalContentAlignment = VerticalAlignment.Center });

    internal PickMode Pick { get; }

    internal ListBox Rows { get; } = new();

    internal RenderThreadList RenderThread { get; }

    internal TickableRow? HoveredRow { get; private set; }

    internal TickableRow? SelectedRow => _selected;

    internal IReadOnlyList<TickableRow> Items => _items;

    /// <summary>The selected timer, or the timer that owns the selected tween.</summary>
    internal Timer? SelectedTimer => _selected?.Timer ?? _selected?.Tween?.Parent;

    internal Tween? SelectedTween => _selected?.Tween;

    /// <summary>Polls the registry and every shown row; the overlay calls it once per frame.</summary>
    internal void Refresh()
    {
        var diagnostics = Presto.Engine.Diagnostics;
        _generation++;
        _visible.Clear();
        foreach (var root in diagnostics.Roots)
        {
            if (!HasEnded(root))
                AddRoot(root, ended: false);
        }
        var ended = diagnostics.RecentlyEnded;
        for (var i = ended.Count - 1; i >= 0; i--)
        {
            if (HasEnded(ended[i]))
                AddRoot(ended[i], ended: true);
        }
        foreach (var (key, row) in _rows)
        {
            if (row.Generation != _generation)
                _rows.Remove(key);
        }
        RenderThread.Refresh();
        Sync();
    }

    private static bool HasEnded(Timer root) => root.Completed || root.Canceled;

    private void AddRoot(Timer root, bool ended)
    {
        var row = Row(root, 0);
        row.Update(null, ended);
        if (HideInternal.IsChecked == true && root.Origin != null)
            return;
        if (StateFilter.SelectedIndex > 0 && row.State != (TickableState)(StateFilter.SelectedIndex - 1))
            return;
        if (Search.Text is { Length: > 0 } search && !row.Matches(search))
            return;
        if (Pick.Picked != null && !Pick.Matches(root))
            return;
        _visible.Add(row);
        if (row.IsExpanded)
            AddChildren(row, root, 1, ended);
    }

    private void AddChildren(TickableRow parent, Timer timer, int depth, bool ended)
    {
        foreach (var child in timer.Children)
        {
            var row = Row(child, depth);
            row.Update(parent.State, ended);
            _visible.Add(row);
            if (row.IsExpanded)
                AddChildren(row, child, depth + 1, ended);
        }
        foreach (var tween in timer.Tweens)
        {
            var row = Row(tween, depth);
            row.Update(parent.State, ended);
            _visible.Add(row);
        }
    }

    private TickableRow Row(object source, int depth)
    {
        ref var row = ref CollectionsMarshal.GetValueRefOrAddDefault(_rows, source, out _);
        row ??= source is Timer timer ? new TickableRow(timer, depth) : new TickableRow((Tween)source, depth);
        row.Generation = _generation;
        return row;
    }

    private void Sync()
    {
        _syncing = true;
        for (var i = 0; i < _visible.Count; i++)
        {
            var row = _visible[i];
            if (i < _items.Count && _items[i] == row)
                continue;
            var at = _items.IndexOf(row);
            if (at >= 0)
                _items.Move(at, i);
            else
                _items.Insert(i, row);
        }
        while (_items.Count > _visible.Count)
            _items.RemoveAt(_items.Count - 1);
        if (_selected != null && Rows.SelectedItem != _selected && _items.Contains(_selected))
            Rows.SelectedItem = _selected;
        _syncing = false;
        Empty.IsVisible = _items.Count == 0;
        if (Empty.IsVisible)
        {
            Empty.Text = _rows.Count > 0 ? "Nothing matches the filters."
                : RenderThread.IsVisible ? "Nothing is animating on the UI thread."
                : "Nothing is animating.";
        }
    }

    private static Grid Header()
    {
        var header = DevToolsUi.Titles(
            Columns,
            ("Name", "The Id given to it, or its kind and number"),
            ("Target", "What it animates"),
            ("Properties", "The properties it changes, or a single tween's values"),
            ("State", "pending: not started yet\ndelay: waiting out its delay\nrunning\npaused: by the app or from here\ndetached: paused because its control left the window\ncompleted or canceled: ended, shown dimmed for a while"),
            ("Progress", "Through its whole run, or through the current loop when it loops forever"),
            ("Loop", "The current loop of how many"));
        header.Margin = new Thickness(4, 0, 4, 2);
        // Past the expander and the glyph, over the names.
        header.Children[0].Margin = new Thickness(42, 0, 8, 0);
        return header;
    }

    private static Control RowView()
    {
        var expand = DevToolsUi.Expander();
        expand.Bind(ToggleButton.IsCheckedProperty, CompiledBinding.Create((TickableRow r) => r.IsExpanded, mode: BindingMode.TwoWay));
        expand.Bind(IsVisibleProperty, CompiledBinding.Create((TickableRow r) => r.IsExpandable));
        var glyph = Text(r => r.Glyph, 0.7);
        glyph.Width = 14;
        glyph.Margin = default;
        glyph.TextAlignment = TextAlignment.Center;
        var head = new StackPanel
        {
            ClipToBounds = true,
            Background = Brushes.Transparent,
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            [!MarginProperty] = CompiledBinding.Create((TickableRow r) => r.Indent),
            [!ToolTip.TipProperty] = CompiledBinding.Create((TickableRow r) => r.Hint),
            Children =
            {
                new Panel { Width = 18, Children = { expand } },
                glyph,
                Text(r => r.Label, 1),
                Chip(r => r.Origin, Colors.SteelBlue),
            },
        };
        var progress = DevToolsUi.Meter();
        progress.Bind(RangeBase.ValueProperty, CompiledBinding.Create((TickableRow r) => r.Progress));
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions(Columns),
            [!OpacityProperty] = CompiledBinding.Create((TickableRow r) => r.IsEnded, converter: s_dimmed),
            Children = { head, Text(r => r.Target, 1), Text(r => r.Detail, 0.8), Text(r => r.StateText, 0.8), progress, Text(r => r.Iteration, 0.7) },
        };
        for (var i = 0; i < grid.Children.Count; i++)
            Grid.SetColumn(grid.Children[i], i);
        progress.Margin = new Thickness(0, 0, 8, 0);
        return grid;
    }

    private static Border Chip(Expression<Func<TickableRow, string?>> path, Color color) => new()
    {
        CornerRadius = new CornerRadius(3), Padding = new Thickness(4, 0), Background = new SolidColorBrush(color, 0.35),
        [!IsVisibleProperty] = CompiledBinding.Create(path, converter: ObjectConverters.IsNotNull),
        Child = Text(path, 1),
    };

    private static TextBlock Text(Expression<Func<TickableRow, string?>> path, double opacity)
    {
        var text = DevToolsUi.Cell(opacity);
        text.Bind(TextBlock.TextProperty, CompiledBinding.Create(path));
        return text;
    }
}
