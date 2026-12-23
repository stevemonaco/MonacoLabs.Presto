using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Rendering;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// Draws a <see cref="Shine"/> from a snapshot taken on the UI thread: its program where shaders are supported, otherwise its
/// gradient band, either one combined by its blend where blending is supported and with plain alpha where not.
/// </summary>
internal sealed class ShineDrawOperation(IImmutableBrush band, Geometry? data, RoundedRect shape, Blend blend,
    ShaderProgram? program, ImmutableArray<float> uniforms) : ICustomDrawOperation
{
    public Rect Bounds => shape.Rect;

    public bool HitTest(Point p) => false;

    public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);

    public void Render(ImmediateDrawingContext context)
    {
        var backend = RenderBackends.For(context);
        if (program is { IsCompiled: true } && backend.Supports(RenderFeature.Shaders))
        {
            using (context.PushOpacity(band.Opacity, shape.Rect))
            {
                if (data is null) backend.FillProgram(program, uniforms, shape, blend);
                else backend.FillProgram(program, uniforms, data, blend);
            }
            return;
        }
        var blends = blend != Blend.Normal && backend.Supports(RenderFeature.Blending);
        if (blends) backend.PushBlend(blend);
        var impl = PlatformImpl(context);
        if (data is null) DrawRectangle(impl, band, null, shape, default);
        else if (GeometryImpl(data) is { } geometry) DrawGeometry(impl, band, null, geometry);
        if (blends) backend.Pop();
    }

    public void Dispose()
    {
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_PlatformImpl")]
    private static extern IDrawingContextImpl PlatformImpl(ImmediateDrawingContext context);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "DrawRectangle")]
    private static extern void DrawRectangle(IDrawingContextImpl impl, IBrush? brush, IPen? pen, RoundedRect rect, BoxShadows boxShadows);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "DrawGeometry")]
    private static extern void DrawGeometry(IDrawingContextImpl impl, IBrush? brush, IPen? pen, IGeometryImpl geometry);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_PlatformImpl")]
    private static extern IGeometryImpl? GeometryImpl(Geometry geometry);
}
