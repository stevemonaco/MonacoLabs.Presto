using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Rendering.SceneGraph;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Rendering;

namespace MonacoLabs.Presto.Controls;

/// <summary>Draws the light on a <see cref="Connector"/> from a snapshot taken on the UI thread, segment by segment where the renderer cannot vary a line's width.</summary>
internal sealed class ConnectorLightDrawOperation(ScenePoint[] points, SceneLine[] lines) : ICustomDrawOperation
{
    public Rect Bounds { get; } = BoundsOf(points);

    public bool HitTest(Point p) => false;

    public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);

    public void Render(ImmediateDrawingContext context)
    {
        var backend = RenderBackends.For(context);
        if (backend.Supports(RenderFeature.Blending))
            backend.Stroke(points, lines, Blend.Normal);
        else
            CompositorScene.StrokeSegments(context, points, lines, static (color, opacity) => new ImmutableSolidColorBrush(color, opacity));
    }

    public void Dispose()
    {
    }

    private static Rect BoundsOf(ScenePoint[] points)
    {
        var (low, high, width) = (points[0].Position, points[0].Position, 0d);
        foreach (var point in points)
        {
            low = new Point(Math.Min(low.X, point.Position.X), Math.Min(low.Y, point.Position.Y));
            high = new Point(Math.Max(high.X, point.Position.X), Math.Max(high.Y, point.Position.Y));
            width = Math.Max(width, point.Width);
        }
        return new Rect(low, high).Inflate(width + 1);
    }
}
