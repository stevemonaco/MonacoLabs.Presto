using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;

namespace MonacoLabs.Presto.DevTools;

/// <summary>
/// A root's timing drawn on one axis of <see cref="Timer.CurrentTime"/>: its delay, each iteration and loop delay, a timeline's
/// labels and child spans as a Gantt, the selection's span and the playhead. Pressing and dragging scrubs through the owner.
/// </summary>
/// <remarks>An infinitely looping root shows only its current iteration.</remarks>
internal sealed class ScrubTrack : Control
{
    private const double BarHeight = 10;
    private const double GanttRow = 14;
    private const double GanttGap = 2;
    private const double LabelHeight = 12;

    private static readonly IBrush s_delay = new SolidColorBrush(Colors.Gray, 0.35);
    private static readonly IBrush s_iteration = new SolidColorBrush(Colors.SteelBlue, 0.8);
    private static readonly IBrush s_child = new SolidColorBrush(Colors.SteelBlue, 0.55);
    private static readonly Pen s_highlight = new(Brushes.Gold, 1.5);
    private static readonly Pen s_playhead = new(Brushes.OrangeRed, 2);
    private static readonly Pen s_label = new(new SolidColorBrush(Colors.Gray, 0.8));

    private readonly RootInspector _owner;
    private Timer? _root;
    private IBrush? _labelBrush;
    private int _drawn;
    private int _children = -1;
    private Timer? _scrubbed;
    private (double Start, double End) _scrubWindow;

    static ScrubTrack() => AffectsRender<ScrubTrack>(TextElement.ForegroundProperty);

    internal ScrubTrack(RootInspector owner)
    {
        _owner = owner;
        Cursor = new Cursor(StandardCursorType.SizeWestEast);
    }

    /// <summary>The selected child's or tween's span, in time from the start of the root's iteration.</summary>
    internal (double Start, double End)? Highlight { get; private set; }

    /// <summary>The label texts drawn so far, by label name, kept until the root or the foreground changes.</summary>
    internal Dictionary<string, FormattedText> LabelTexts { get; } = [];

    /// <summary>The text on each child's bar, kept until the root, the foreground or the child's tweens change.</summary>
    internal Dictionary<Timer, (int Shape, FormattedText Text)> BarTexts { get; } = [];

    /// <summary>Where <paramref name="timer"/>'s iteration starts in its root's iteration time.</summary>
    internal static double Origin(Timer timer) => timer.Parent is { } parent ? Origin(parent) + timer.Offset + timer.Delay : 0;

    /// <returns>True when what the track draws has changed since the last call, so it repaints.</returns>
    internal bool Update(Timer root, (double Start, double End)? highlight)
    {
        if (root != _root)
        {
            Clear();
            _root = root;
        }
        Highlight = highlight;
        var children = 0;
        foreach (var _ in root.Children)
            children++;
        if (children != _children)
        {
            _children = children;
            InvalidateMeasure();
        }
        var drawn = Drawn(root);
        if (drawn == _drawn)
            return false;
        _drawn = drawn;
        InvalidateVisual();
        return true;
    }

    /// <summary>Lets go of the root and the texts drawn for it; a scrub in progress goes on.</summary>
    internal void Clear()
    {
        _root = null;
        _drawn = 0;
        _children = -1;
        LabelTexts.Clear();
        BarTexts.Clear();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        return new Size(0, BarHeight + (Math.Max(_children, 0) * GanttRow) + LabelHeight + 4);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_root is not { } root || !_owner.BeginScrub())
            return;
        _scrubbed = root;
        _scrubWindow = ScrubWindow(root);
        e.Pointer.Capture(this);
        _owner.ScrubTo(TimeAt(e.GetPosition(this).X));
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_scrubbed is not null)
            _owner.ScrubTo(TimeAt(e.GetPosition(this).X));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (_scrubbed is null)
            return;
        _scrubbed = null;
        _owner.EndScrub();
    }

    public override void Render(DrawingContext context)
    {
        if (_root is not { } root || Bounds.Width <= 0)
            return;
        var (start, end) = Window(root);
        var scale = Bounds.Width / Math.Max(end - start, 1e-6);
        var height = Bounds.Height;
        double X(double time) => (Math.Clamp(time, start, end) - start) * scale;
        void Span(IBrush brush, double from, double to, double top, double size) =>
            context.FillRectangle(brush, new Rect(X(from), top, Math.Max(X(to) - X(from), 1), size));

        Span(s_delay, -root.Delay, 0, 0, BarHeight);
        var cycle = root.IterationDuration + root.LoopDelay;
        if (cycle > 0)
        {
            for (var i = Math.Max(0, Math.Floor(start / cycle)); i < root.IterationCount && i * cycle < end; i++)
            {
                var iteration = i * cycle;
                Span(s_iteration, iteration, iteration + root.IterationDuration, 0, BarHeight);
                if (root.LoopDelay > 0)
                    Span(s_delay, iteration + root.IterationDuration, iteration + cycle, 0, BarHeight);
            }
        }

        var origin = root.CurrentIteration * cycle;
        var foreground = TextElement.GetForeground(this);
        if (foreground != _labelBrush)
        {
            _labelBrush = foreground;
            LabelTexts.Clear();
            BarTexts.Clear();
        }
        var top = BarHeight + GanttGap;
        foreach (var child in root.Children)
        {
            Span(s_child, origin + child.Offset, origin + child.Offset + ((child.Delay + child.Duration) / child.Speed), top, GanttRow - GanttGap);
            var text = BarText(child, foreground);
            // Starts on its bar, or ends at the track's edge where the bar is too near it.
            context.DrawText(text, new Point(Math.Max(0, Math.Min(X(origin + child.Offset) + 4, Bounds.Width - text.Width - 2)), top + ((GanttRow - GanttGap - text.Height) / 2)));
            top += GanttRow;
        }
        if (root is Timeline { Labels.Count: > 0 } timeline)
        {
            foreach (var (name, time) in timeline.Labels)
            {
                var x = X(origin + time);
                context.DrawLine(s_label, new Point(x, 0), new Point(x, height));
                if (!LabelTexts.TryGetValue(name, out var text))
                {
                    LabelTexts[name] = text = Format(name, 9, foreground);
                }
                context.DrawText(text, new Point(x + 2, height - LabelHeight));
            }
        }
        if (Highlight is var (from, to))
            context.DrawRectangle(null, s_highlight, new Rect(X(origin + from), 0, Math.Max(X(origin + to) - X(origin + from), 1), height));
        var playhead = X(root.CurrentTime);
        context.DrawLine(s_playhead, new Point(playhead, 0), new Point(playhead, height));
    }

    private FormattedText BarText(Timer child, IBrush? foreground)
    {
        var shape = TickableRow.Shape(child);
        if (!BarTexts.TryGetValue(child, out var bar) || bar.Shape != shape)
            BarTexts[child] = bar = (shape, Format(TickableRow.Summary(child), 10, foreground));
        return bar.Text;
    }

    private static FormattedText Format(string text, double size, IBrush? foreground) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, size, foreground);

    private int Drawn(Timer root)
    {
        var hash = new HashCode();
        hash.Add(root);
        hash.Add(root.CurrentTime);
        hash.Add(root.CurrentIteration);
        hash.Add(root.Delay);
        hash.Add(root.Duration);
        hash.Add(root.IterationDuration);
        hash.Add(root.LoopDelay);
        hash.Add(root.IterationCount);
        foreach (var child in root.Children)
        {
            hash.Add(child.Offset);
            hash.Add(child.Delay);
            hash.Add(child.Duration);
            hash.Add(child.Speed);
        }
        if (root is Timeline timeline)
        {
            foreach (var (name, time) in timeline.Labels)
            {
                hash.Add(name);
                hash.Add(time);
            }
        }
        hash.Add(Highlight);
        return hash.ToHashCode();
    }

    private static (double Start, double End) Window(Timer root)
    {
        if (!double.IsPositiveInfinity(root.IterationCount))
            return (-root.Delay, root.Duration);
        var iteration = root.CurrentIteration * (root.IterationDuration + root.LoopDelay);
        return (root.CurrentIteration == 0 ? -root.Delay : iteration, iteration + root.IterationDuration);
    }

    // An infinite loop's iteration ends where the next begins, so the end itself would show the next iteration's first frame.
    private static (double Start, double End) ScrubWindow(Timer root)
    {
        var (start, end) = Window(root);
        return (start, double.IsPositiveInfinity(root.IterationCount) ? Math.BitDecrement(end) : end);
    }

    private double TimeAt(double x)
    {
        var (start, end) = _scrubWindow;
        if (Bounds.Width <= 0)
            return start;
        return start + (Math.Clamp(x / Bounds.Width, 0, 1) * (end - start));
    }
}
