using Avalonia;
using Avalonia.VisualTree;

namespace MonacoLabs.Presto;

/// <summary>
/// The way from where an element left up to its ghost's layer: where each visual on it stands follows layout, its mirroring
/// included, and keeps the render transforms of the moment the exit started, as a ghost is drawn outside whatever slides afterwards.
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
            _steps.Add((visual, Mirror(visual) * toParent * Matrix.CreateTranslation(-visual.Bounds.Position)));
        }
    }

    /// <summary>The transform from <paramref name="visual"/> to the layer, or null once it has left it.</summary>
    public Matrix? ToLayer(Visual visual)
    {
        var start = _steps.FindIndex(step => step.Visual == visual);
        if (start < 0 || !_layer.IsVisualAncestorOf(visual))
            return visual.TransformToVisual(_layer);
        var toLayer = Matrix.Identity;
        for (var i = start; i < _steps.Count; i++)
            toLayer *= Mirror(_steps[i].Visual) * _steps[i].Transform * Matrix.CreateTranslation(_steps[i].Visual.Bounds.Position);
        return toLayer;
    }

    private static Matrix Mirror(Visual visual) => OverlayLayers.Mirror(visual.HasMirrorTransform, visual.Bounds.Width);
}
