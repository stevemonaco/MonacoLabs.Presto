using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using MonacoLabs.Presto.Targets;

namespace MonacoLabs.Presto.DevTools;

/// <summary>Outlines the visuals the hovered and the selected rows animate, and the hovered host of render-thread work, from the window's <see cref="AdornerLayer"/> while there is anything to outline.</summary>
internal sealed class TargetHighlighter : Control
{
    private static readonly Pen s_hovered = new(Brushes.DeepSkyBlue, 2);
    private static readonly Pen s_selected = new(Brushes.Orange, 2, DashStyle.Dash);

    private readonly List<Visual> _visuals = [];
    private List<Rect> _outlines = [];
    private List<Rect> _previous = [];
    private int _hoveredCount;

    internal TargetHighlighter() => IsHitTestVisible = false;

    /// <summary>The outlined bounds in top-level coordinates, those of the hovered row or host first.</summary>
    internal IReadOnlyList<Rect> Outlines => _outlines;

    /// <summary>Re-measures the outlines; the overlay calls it once per frame, since animated targets move.</summary>
    /// <returns>True when the outlines have changed since the last call, so the highlighter repaints.</returns>
    internal bool Update(TopLevel? top, TickableRow? hovered, TickableRow? selected, Visual? hoveredHost = null)
    {
        var previousHovered = _hoveredCount;
        (_outlines, _previous) = (_previous, _outlines);
        _outlines.Clear();
        if (top != null)
        {
            Collect(hovered, top);
            if (hoveredHost != null)
                Add(hoveredHost, top);
            _hoveredCount = _outlines.Count;
            if (selected != hovered)
                Collect(selected, top);
            _visuals.Clear();
        }
        if (_outlines.Count > 0)
            Show(top!);
        else
            Hide();
        if (_hoveredCount == previousHovered && CollectionsMarshal.AsSpan(_outlines).SequenceEqual(CollectionsMarshal.AsSpan(_previous)))
            return false;
        InvalidateVisual();
        return true;
    }

    internal void Hide() => (Parent as AdornerLayer)?.Children.Remove(this);

    public override void Render(DrawingContext context)
    {
        if (TopLevel.GetTopLevel(this)?.TransformToVisual(this) is not { } toThis)
            return;
        using var _ = context.PushTransform(toThis);
        for (var i = 0; i < _outlines.Count; i++)
            context.DrawRectangle(null, i < _hoveredCount ? s_hovered : s_selected, _outlines[i]);
    }

    private void Show(TopLevel top)
    {
        if (Parent != null || AdornerLayer.GetAdornerLayer(top) is not { } layer)
            return;
        layer.Children.Add(this);
    }

    private void Collect(TickableRow? row, TopLevel top)
    {
        if (row?.Tween is { } tween)
        {
            Add(tween.Target, top);
        }
        else if (row?.Timer is { } timer)
        {
            foreach (var each in TickableRow.AllTweens(timer))
                Add(each.Target, top);
        }
    }

    private void Add(object target, TopLevel top)
    {
        if (TargetOwner.Find(target) is not { } visual || _visuals.Contains(visual) || visual.TransformToVisual(top) is not { } matrix)
            return;
        _visuals.Add(visual);
        _outlines.Add(new Rect(visual.Bounds.Size).TransformToAABB(matrix));
    }
}
