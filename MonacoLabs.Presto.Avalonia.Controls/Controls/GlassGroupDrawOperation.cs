using System.Collections.Immutable;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using MonacoLabs.Presto.Rendering;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// Draws the panels of a <see cref="GlassGroup"/> as one shape where the backdrop can be read, otherwise each as the frosted panel it is
/// alone.
/// </summary>
internal sealed class GlassGroupDrawOperation(Rect bounds, ShaderProgram program, ImmutableArray<float> uniforms, double frost,
    ImmutableArray<(RoundedRect Shape, Matrix Place, double Opacity, double Frost, Color Tint)> panels) : ICustomDrawOperation
{
    public Rect Bounds => bounds;

    public bool HitTest(Point p) => false;

    public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);

    public void Render(ImmediateDrawingContext context)
    {
        var backend = RenderBackends.For(context);
        if (backend.Draws(program) && backend.Supports(RenderFeature.Backdrop))
        {
            backend.FillBackdrop(program, uniforms, bounds, frost, ShaderTileMode.Clamp);
            return;
        }
        using (context.PushClip(bounds))
        {
            foreach (var panel in panels)
            {
                using (context.PushPreTransform(panel.Place))
                using (context.PushOpacity(panel.Opacity, panel.Shape.Rect))
                    GlassDrawOperation.DrawFrosted(context, panel.Shape, panel.Frost, panel.Tint);
            }
        }
    }

    public void Dispose()
    {
    }
}
