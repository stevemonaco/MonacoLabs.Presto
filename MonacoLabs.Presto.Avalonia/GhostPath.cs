using Avalonia;
using Avalonia.VisualTree;

namespace MonacoLabs.Presto;

/// <summary>
/// The way from where an element left up to its ghost's layer: where each visual on it stands follows layout, and keeps the render
/// transforms of the moment the exit started, as a ghost is drawn outside whatever slides afterwards.
/// </summary>
internal sealed class GhostPath
{
    private readonly Visual _layer;
    private readonly List<(Visual Visual, Matrix Transform)> _steps = [];

    public GhostPath(Visual anchor, Visual layer)
    {
        _layer = layer;
        for (var visual = anchor; visual != layer && visual.GetVisualParent() is { } parent; visual = parent)
        {
            var toParent = visual.TransformToVisual(parent) ?? Matrix.Identity;
            _steps.Add((visual, toParent * Matrix.CreateTranslation(-visual.Bounds.Position)));
        }
    }

    /// <summary>The top left corner of <paramref name="visual"/> in the layer, or null once it has left it.</summary>
    public Point? OriginOf(Visual visual)
    {
        var start = _steps.FindIndex(step => step.Visual == visual);
        if (start < 0 || !_layer.IsVisualAncestorOf(visual))
            return visual.TranslatePoint(default, _layer);
        var at = default(Point);
        for (var i = start; i < _steps.Count; i++)
            at = _steps[i].Transform.Transform(at) + _steps[i].Visual.Bounds.Position;
        return at;
    }
}
