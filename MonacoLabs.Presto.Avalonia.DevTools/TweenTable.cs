using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace MonacoLabs.Presto.DevTools;

/// <summary>The tweens of the selected timer and its children, one row each, with live values, ease and composition.</summary>
internal sealed class TweenTable : StackPanel
{
    private const string Columns = "2*,2*,2*,2*,60,40,90,60,Auto";

    private Timer? _timer;
    private int _shape = -1;

    internal static Grid Header() => DevToolsUi.Titles(
        Columns,
        ("Property", "The property this tween changes"),
        ("From", "Its value at the start"),
        ("Now", "Its value in the current frame"),
        ("To", "Its value at the end"),
        ("Ease", "The curve the value follows, with a dot at the current progress"),
        ("", ""),
        ("When", "When it plays, from the start of the selected root's loop"),
        ("Overlap", "What it does to an earlier animation of the same property (Composition)"));

    internal IEnumerable<Row> Rows => Children.OfType<Row>();

    /// <summary>The root of a live, non-ended root other than <paramref name="tween"/>'s that animates the same property of the same target with a newer tween.</summary>
    internal static Timer? NewerOwner(Tween tween)
    {
        var root = RootInspector.RootOf(tween.Parent);
        foreach (var other in root.Engine.Diagnostics.Roots)
        {
            if (other != root && !other.Completed && !other.Canceled && Takes(other, tween))
                return other;
        }
        return null;
    }

    internal void Refresh(Timer timer, Tween? selected)
    {
        var shape = TickableRow.Shape(timer);
        if (timer != _timer || shape != _shape)
        {
            _timer = timer;
            _shape = shape;
            Children.Clear();
            foreach (var tween in TickableRow.AllTweens(timer))
                Children.Add(new Row(tween));
        }
        var (top, bottom) = Parent is ScrollViewer scroll ? (scroll.Offset.Y, scroll.Offset.Y + scroll.Viewport.Height) : (0, double.PositiveInfinity);
        foreach (var control in Children)
            ((Row)control).Update(selected, control.Bounds.Bottom >= top && control.Bounds.Top <= bottom);
    }

    internal void Clear()
    {
        _timer = null;
        Children.Clear();
    }

    private static bool Takes(Timer timer, Tween tween) =>
        TickableRow.AllTweens(timer).Any(other => other.Id > tween.Id && other.Target == tween.Target && other.Property == tween.Property);

    internal sealed class Row : Grid
    {
        private static readonly IBrush s_selected = new SolidColorBrush(Colors.SteelBlue, 0.25);

        private int? _valuesStamp;

        internal Row(Tween tween)
        {
            Tween = tween;
            ColumnDefinitions = new ColumnDefinitions(Columns);
            EaseName.Text = Eases.TryGetName(tween.Ease, out var name) ? name : "custom";
            Thumbnail.Ease = tween.Ease;
            var start = ScrubTrack.Origin(tween.Parent) + tween.StartTime;
            var span = DevToolsUi.Cell(0.7);
            span.Text = $"{start:0}–{start + tween.Duration:0} ms";
            var composition = DevToolsUi.Cell(0.7);
            composition.Text = tween.Composition.ToString().ToLowerInvariant();
            var property = DevToolsUi.Cell();
            property.Text = tween.Property;
            Children.AddRange([property, From, Now, To, EaseName, Thumbnail, span, composition, Marker]);
            for (var i = 0; i < Children.Count; i++)
                SetColumn(Children[i], i);
        }

        internal Tween Tween { get; }

        internal TextBlock From { get; } = DevToolsUi.Cell(0.8);

        internal TextBlock Now { get; } = DevToolsUi.Cell();

        internal TextBlock To { get; } = DevToolsUi.Cell(0.8);

        internal TextBlock EaseName { get; } = DevToolsUi.Cell(0.8);

        internal EaseThumbnail Thumbnail { get; } = new() { Width = 32, Height = 16, Margin = new Thickness(0, 1, 8, 1) };

        internal TextBlock Marker { get; } = new() { FontSize = 12, Foreground = Brushes.OrangeRed, IsVisible = false, VerticalAlignment = VerticalAlignment.Center };

        internal void Update(Tween? selected, bool inView)
        {
            Background = Tween == selected ? s_selected : null;
            if (inView && TickableRow.ValuesMoved(Tween, ref _valuesStamp))
            {
                From.Text = TickableRow.Display(Tween.GetFrom());
                Now.Text = TickableRow.Display(Tween.GetCurrent());
                To.Text = TickableRow.Display(Tween.GetTo());
            }
            Thumbnail.Progress = TickableRow.ProgressOf(Tween);
            if (Marker.IsVisible == Tween.IsOverridden)
                return;
            Marker.IsVisible = Tween.IsOverridden;
            if (Marker.IsVisible)
                Marker.Text = $"overridden by #{NewerOwner(Tween)?.Id ?? "?"}";
        }
    }
}
