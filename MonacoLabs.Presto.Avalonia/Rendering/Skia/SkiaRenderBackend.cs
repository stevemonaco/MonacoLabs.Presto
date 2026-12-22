using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Skia;
using MonacoLabs.Presto.Compositor;
using SkiaSharp;

namespace MonacoLabs.Presto.Rendering.Skia;

/// <summary>
/// Draws through the Skia canvas a context leases, holding the lease only to push, to pop a layer or to fill, so Avalonia's opacity,
/// clip and transform still apply to what is drawn into a layer. Without a context it only reads outlines.
/// </summary>
internal sealed class SkiaRenderBackend(ISkiaSharpApiLeaseFeature? skia) : IRenderBackend
{
    private static readonly SkiaRenderBackend s_withoutContext = new(null);

    // Per thread, since a backend lives for one render and the paint and shaders outlive it.
    [ThreadStatic] private static SKPaint? s_fillPaint;
    [ThreadStatic] private static Dictionary<(uint Color, double Falloff), SKShader>? s_glows;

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
        using var paint = new SKPaint { BlendMode = ModeOf(blend) };
        using var lease = Skia.Lease();
        lease.SkCanvas.SaveLayer(paint);
    }

    public void Pop()
    {
        using var lease = Skia.Lease();
        lease.SkCanvas.Restore();
    }

    public void Fill(ReadOnlySpan<RoundedFill> fills, Blend blend)
    {
        var paint = s_fillPaint ??= new SKPaint { IsAntialias = true };
        paint.BlendMode = ModeOf(blend);
        using var lease = Skia.Lease();
        var canvas = lease.SkCanvas;
        foreach (ref readonly var fill in fills)
        {
            canvas.Save();
            canvas.Concat(fill.Transform.ToSKMatrix());
            var alpha = Math.Clamp(fill.Color.A * fill.Opacity * lease.CurrentOpacity, 0, 255);
            paint.Color = fill.Color.ToSKColor().WithAlpha((byte)Math.Round(alpha));
            if (fill.Falloff > 0)
            {
                paint.Shader = Glow(fill.Color, fill.Falloff);
                canvas.Translate((float)fill.Box.Center.X, (float)fill.Box.Center.Y);
                canvas.Scale((float)fill.Box.Width / 2, (float)fill.Box.Height / 2);
                canvas.DrawCircle(0, 0, 1, paint);
                paint.Shader = null;
            }
            else
            {
                canvas.DrawRoundRect(fill.Box.ToSKRect(), (float)fill.Radius, (float)fill.Radius, paint);
            }
            canvas.Restore();
        }
    }

    public OutlineSegment[] ReadOutline(TextLayout layout, int start, int length) => SkiaOutlineReader.Read(layout, start, length);

    public OutlineSegment[]? ReadOutline(Geometry geometry) => SkiaOutlineReader.Read(geometry);

    internal static int CachedGlowCount => s_glows?.Count ?? 0;

    /// <summary>The falloff over a circle of radius 1 at the origin, opaque in the center: the paint's alpha applies on top.</summary>
    internal static SKShader Glow(Color color, double falloff)
    {
        var opaque = color.ToSKColor().WithAlpha(255);
        var key = ((uint)opaque, falloff);
        var glows = s_glows ??= [];
        if (glows.TryGetValue(key, out var shader)) return shader;
        if (glows.Count >= CompositorScene.BrushCacheLimit)
        {
            foreach (var glow in glows.Values) glow.Dispose();
            glows.Clear();
        }
        return glows[key] = SKShader.CreateRadialGradient(default, 1, [opaque, opaque.WithAlpha(0)], [(float)(1 - falloff), 1], SKShaderTileMode.Clamp);
    }

    private static SKBlendMode ModeOf(Blend blend) => blend switch
    {
        Blend.Add => SKBlendMode.Plus,
        Blend.Screen => SKBlendMode.Screen,
        Blend.Multiply => SKBlendMode.Multiply,
        _ => SKBlendMode.SrcOver,
    };
}
