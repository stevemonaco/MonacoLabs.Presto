using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Skia;
using SkiaSharp;

namespace MonacoLabs.Presto.Rendering.Skia;

/// <summary>
/// Draws through the Skia canvas a context leases, holding the lease only to push and only to pop a layer so Avalonia's opacity,
/// clip and transform still apply to what is drawn into it. Without a context it only reads outlines.
/// </summary>
internal sealed class SkiaRenderBackend(ISkiaSharpApiLeaseFeature? skia) : IRenderBackend
{
    private static readonly SkiaRenderBackend s_withoutContext = new(null);

    private ISkiaSharpApiLeaseFeature Skia => skia ?? throw new NotSupportedException();

    /// <summary>A backend over <paramref name="context"/>'s canvas, or null when it offers no lease.</summary>
    public static SkiaRenderBackend? TryCreate(ImmediateDrawingContext context) =>
        context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is { } skia ? new SkiaRenderBackend(skia) : null;

    /// <summary>The backend without a context, or null when Skia did not build <paramref name="geometry"/>.</summary>
    public static SkiaRenderBackend? TryCreate(Geometry geometry) => SkiaOutlineReader.CanRead(geometry) ? s_withoutContext : null;

    public bool Supports(RenderFeature feature) => feature == RenderFeature.Outlines || skia != null;

    // The paint holds its own native reference to the filter.
    public IDisposable Compile(FilterChain chain, Rect bounds)
    {
        using var filter = SkiaFilterCompiler.Compile(chain, bounds.ToSKRect());
        return new SKPaint { ImageFilter = filter };
    }

    public void PushFilterLayer(Rect bounds, IDisposable filter)
    {
        using var lease = Skia.Lease();
        lease.SkCanvas.SaveLayer(bounds.ToSKRect(), (SKPaint)filter);
    }

    public void PushBlend(Blend blend)
    {
        using var paint = new SKPaint
        {
            BlendMode = blend switch
            {
                Blend.Add => SKBlendMode.Plus,
                Blend.Screen => SKBlendMode.Screen,
                Blend.Multiply => SKBlendMode.Multiply,
                _ => SKBlendMode.SrcOver,
            },
        };
        using var lease = Skia.Lease();
        lease.SkCanvas.SaveLayer(paint);
    }

    public void Pop()
    {
        using var lease = Skia.Lease();
        lease.SkCanvas.Restore();
    }

    public OutlineSegment[] ReadOutline(TextLayout layout, int start, int length) => SkiaOutlineReader.Read(layout, start, length);

    public OutlineSegment[]? ReadOutline(Geometry geometry) => SkiaOutlineReader.Read(geometry);
}
