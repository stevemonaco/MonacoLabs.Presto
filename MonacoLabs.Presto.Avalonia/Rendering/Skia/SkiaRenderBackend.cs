using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Platform;
using Avalonia.Skia;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Shaders;
using SkiaSharp;

namespace MonacoLabs.Presto.Rendering.Skia;

/// <summary>
/// Draws through the Skia canvas a context leases, holding the lease only to push, to pop a layer or to fill, so Avalonia's opacity,
/// clip and transform still apply to what is drawn into a layer. Without a context it only reads outlines.
/// </summary>
internal sealed class SkiaRenderBackend(ISkiaSharpApiLeaseFeature? skia, ImmediateDrawingContext? context) : IRenderBackend
{
    private static readonly SkiaRenderBackend s_withoutContext = new(null, null);

    // Per thread, since a backend lives for one render and the paint and shaders outlive it.
    [ThreadStatic] private static SKPaint? s_fillPaint;
    [ThreadStatic] private static Dictionary<(uint Color, double Falloff), SKShader>? s_glows;
    [ThreadStatic] private static Dictionary<ShaderProgram, (ImmutableArray<float> Uniforms, SKShader Shader, SKRuntimeEffectUniforms Values)>? s_programs;

    private ISkiaSharpApiLeaseFeature Skia => skia ?? throw new NotSupportedException();

    /// <summary>A backend over <paramref name="context"/>'s canvas, or null when it offers no SkiaSharp lease onto it; one that is not Avalonia.Skia's draws on a surface of its own.</summary>
    public static SkiaRenderBackend? TryCreate(ImmediateDrawingContext context) =>
        AvaloniaSkia.DrawsWithSkiaSharp && context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is { } skia && AvaloniaSkia.Made(skia)
            ? new SkiaRenderBackend(skia, context)
            : null;

    /// <summary>The backend without a context, or null when SkiaSharp cannot read <paramref name="geometry"/>.</summary>
    public static SkiaRenderBackend? TryCreate(Geometry geometry) => SkiaOutlineReader.CanRead(geometry) ? s_withoutContext : null;

    /// <summary>Whether the platform renders through Skia and its native library loads, so every context it draws into draws programs.</summary>
    public static bool PlatformDrawsShaders() => AvaloniaSkia.IsPlatform && AvaloniaSkia.DrawsWithSkiaSharp && SkiaShaderCompiler.LibraryLoads;

    /// <summary>Whether <paramref name="program"/> compiled when it was built.</summary>
    public static bool HasCompiled(ShaderProgram program) => SkiaShaderCompiler.EffectOf(program) != null;

    public bool Supports(RenderFeature feature) => feature switch
    {
        RenderFeature.Outlines => true,
        RenderFeature.Shaders => skia != null && SkiaShaderCompiler.LibraryLoads,
        RenderFeature.Gpu => skia != null && LeasesGpu(skia),
        RenderFeature.Backdrop => context != null && NeutralRenderBackend.PlatformImpl(context) is IDrawingContextImplWithBackdropSupport impl && IsBackdropSamplingSafe(impl),
        _ => skia != null,
    };

    public bool Draws(ShaderProgram program) => Supports(RenderFeature.Shaders) && HasCompiled(program);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_IsBackdropSamplingSafe")]
    private static extern bool IsBackdropSamplingSafe(IDrawingContextImplWithBackdropSupport impl);

    private static bool LeasesGpu(ISkiaSharpApiLeaseFeature skia)
    {
        using var lease = skia.Lease();
        return lease.GrContext != null;
    }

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

    // An empty shader, which draws nothing, stands in for a program that does not build with these children.
    public IDisposable Compile(FilterElement.Program program, IReadOnlyList<SourceChild> children, Rect bounds) =>
        SkiaFilterCompiler.Compile(program, children, bounds.ToSKRect()) ?? SKShader.CreateEmpty();

    public void FillSource(Rect bounds, IDisposable source)
    {
        using var lease = Skia.Lease();
        var paint = ShaderPaint(Blend.Normal, lease.CurrentOpacity, (SKShader)source);
        lease.SkCanvas.DrawRect(bounds.ToSKRect(), paint);
        paint.Shader = null;
    }

    // Not submitted: the window's own end of frame submits what the flush recorded, pipelines included.
    public void WarmUp(IReadOnlyList<FilterChain> chains)
    {
        const int size = 16;
        var bounds = SKRect.Create(size, size);
        var info = new SKImageInfo(size, size);
        using var lease = Skia.Lease();
        using var surface = Scratch(lease, info);
        var canvas = surface.Canvas;
        using var paint = new SKPaint { Color = SKColors.White };
        foreach (var chain in chains)
        {
            using var filter = SkiaFilterCompiler.Compile(chain, bounds);
            using var layer = new SKPaint { ImageFilter = filter };
            canvas.SaveLayer(bounds, layer);
            canvas.DrawRect(bounds, paint);
            canvas.Restore();
        }
        surface.Flush(submit: false);
    }

    private static SKSurface Scratch(ISkiaSharpApiLease lease, SKImageInfo info) =>
        (lease.GrContext is { } gpu ? SKSurface.Create(gpu, false, info) : null) ?? SKSurface.Create(info);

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
        var paint = FillPaint(blend);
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

    public void Stroke(ReadOnlySpan<ScenePoint> points, ReadOnlySpan<SceneLine> lines, Blend blend)
    {
        var paint = FillPaint(blend);
        paint.Color = SKColors.Black;
        using var lease = Skia.Lease();
        SkiaStroke.Draw(lease.SkCanvas, points, lines, lease.CurrentOpacity, paint);
    }

    public void FillProgram(ShaderProgram program, ImmutableArray<float> uniforms, RoundedRect shape, Blend blend)
    {
        if (ProgramShader(program, uniforms) is not { } shader)
            return;
        using var lease = Skia.Lease();
        DrawShape(lease.SkCanvas, shape, ShaderPaint(blend, lease.CurrentOpacity, shader));
    }

    // Drawn at the origin of a translated canvas, so the shader needs no local matrix of its own.
    private static void DrawShape(SKCanvas canvas, RoundedRect shape, SKPaint paint)
    {
        var (x, y) = ((float)shape.Rect.X, (float)shape.Rect.Y);
        canvas.Save();
        canvas.Translate(x, y);
        if (shape.IsRounded)
        {
            using var rounded = shape.ToSKRoundRect();
            rounded.Offset(-x, -y);
            canvas.DrawRoundRect(rounded, paint);
        }
        else
        {
            canvas.DrawRect(SKRect.Create((float)shape.Rect.Width, (float)shape.Rect.Height), paint);
        }
        canvas.Restore();
        paint.Shader = null;
    }

    public void FillProgram(ShaderProgram program, ImmutableArray<float> uniforms, IGeometryImpl shape, Blend blend)
    {
        if (ProgramShader(program, uniforms) is not { } shader || SkiaOutlineReader.PathOf(shape) is not { } path)
            return;
        var bounds = Bounds(shape);
        using var placed = shader.WithLocalMatrix(SKMatrix.CreateTranslation((float)bounds.X, (float)bounds.Y));
        using var lease = Skia.Lease();
        var paint = ShaderPaint(blend, lease.CurrentOpacity, placed);
        lease.SkCanvas.DrawPath(path, paint);
        paint.Shader = null;
    }

    public void FillBackdrop(ShaderProgram program, ImmutableArray<float> uniforms, RoundedRect shape, double blur, ShaderTileMode tileMode)
    {
        if (!Supports(RenderFeature.Backdrop))
            throw new NotSupportedException();
        if (!program.IsSource || SkiaShaderCompiler.EffectOf(program) is not { } effect)
            return;
        using var lease = Skia.Lease();
        using var content = Backdrop(lease, shape.Rect, blur, SkiaFilterCompiler.ModeOf(tileMode));
        if (content is null)
            return;
        using var values = SkiaShaderCompiler.Write(new SKRuntimeEffectUniforms(effect), program, uniforms);
        using var children = new SKRuntimeEffectChildren(effect);
        children.Add("content", content);
        using var shader = effect.ToShader(values, children);
        DrawShape(lease.SkCanvas, shape, ShaderPaint(Blend.Normal, lease.CurrentOpacity, shader));
    }

    // In DIPs from the bounds' top left; null when none of it is on the surface.
    private static SKShader? Backdrop(ISkiaSharpApiLease lease, Rect bounds, double blur, SKShaderTileMode mode)
    {
        var toDevice = lease.SkCanvas.TotalMatrix.PreConcat(SKMatrix.CreateTranslation((float)bounds.X, (float)bounds.Y));
        if (!toDevice.TryInvert(out var toLocal))
            return null;
        var device = SKRectI.Ceiling(toDevice.MapRect(SKRect.Create((float)bounds.Width, (float)bounds.Height)), true);
        // The snapshot starts at the surface's edge when the region starts before it.
        device.Left = Math.Max(device.Left, 0);
        device.Top = Math.Max(device.Top, 0);
        using var drawn = lease.SkSurface!.Snapshot(device);
        if (drawn is null)
            return null;
        using var blurred = blur > 0 ? Blur(lease, drawn, SkiaFilterCompiler.Sigma((float)blur) * ScaleOf(toDevice)) : null;
        return (blurred ?? drawn).ToShader(mode, mode, new SKSamplingOptions(SKFilterMode.Linear),
            toLocal.PreConcat(SKMatrix.CreateTranslation(device.Left, device.Top)));
    }

    private static float ScaleOf(in SKMatrix matrix) => MathF.Sqrt(MathF.Abs(matrix.ScaleX * matrix.ScaleY - matrix.SkewX * matrix.SkewY));

    private static SKImage Blur(ISkiaSharpApiLease lease, SKImage image, float sigma)
    {
        using var surface = Scratch(lease, new SKImageInfo(image.Width, image.Height));
        using var filter = SKImageFilter.CreateBlur(sigma, sigma, SKShaderTileMode.Mirror, null, SKRect.Create(image.Width, image.Height));
        using var paint = new SKPaint { ImageFilter = filter };
        surface.Canvas.DrawImage(image, 0, 0, paint);
        return surface.Snapshot();
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Bounds")]
    private static extern Rect Bounds(IGeometryImpl geometry);

    public OutlineSegment[] ReadOutline(TextLayout layout, int start, int length) => SkiaOutlineReader.Read(layout, start, length);

    public OutlineSegment[]? ReadOutline(Geometry geometry) => SkiaOutlineReader.Read(geometry);

    internal static int CachedGlowCount => s_glows?.Count ?? 0;

    /// <summary>The falloff over a circle of radius 1 at the origin, opaque in the center: the paint's alpha applies on top.</summary>
    internal static SKShader Glow(Color color, double falloff)
    {
        var opaque = color.ToSKColor().WithAlpha(255);
        var key = ((uint)opaque, falloff);
        var glows = s_glows ??= [];
        if (glows.TryGetValue(key, out var shader))
            return shader;
        if (glows.Count >= CompositorScene.BrushCacheLimit)
        {
            foreach (var glow in glows.Values)
                glow.Dispose();
            glows.Clear();
        }
        return glows[key] = SKShader.CreateRadialGradient(default, 1, [opaque, opaque.WithAlpha(0)], [(float)(1 - falloff), 1], SKShaderTileMode.Clamp);
    }

    /// <summary>
    /// The shader <paramref name="program"/> builds with <paramref name="uniforms"/>, or null when it did not compile or declares children. The last one built
    /// per program is reused while the uniforms are the same array. A new one is built from a uniform buffer kept per program,
    /// which SkiaSharp copies into each shader it builds.
    /// </summary>
    internal static SKShader? ProgramShader(ShaderProgram program, ImmutableArray<float> uniforms)
    {
        if (program.Children.Count > 0 || SkiaShaderCompiler.EffectOf(program) is not { } effect)
            return null;
        var built = s_programs ??= [];
        if (built.TryGetValue(program, out var last) && last.Uniforms == uniforms)
            return last.Shader;
        if (last.Shader != null)
        {
            last.Shader.Dispose();
        }
        else if (built.Count >= CompositorScene.BrushCacheLimit)
        {
            foreach (var entry in built.Values)
            {
                entry.Shader.Dispose();
                entry.Values.Dispose();
            }
            built.Clear();
        }
        var values = SkiaShaderCompiler.Write(last.Values ?? new SKRuntimeEffectUniforms(effect), program, uniforms);
        var shader = effect.ToShader(values);
        built[program] = (uniforms, shader, values);
        return shader;
    }

    private static SKPaint FillPaint(Blend blend)
    {
        var paint = s_fillPaint ??= new SKPaint { IsAntialias = true };
        paint.BlendMode = ModeOf(blend);
        return paint;
    }

    private static SKPaint ShaderPaint(Blend blend, double opacity, SKShader shader)
    {
        var paint = FillPaint(blend);
        paint.Color = SKColors.Black.WithAlpha((byte)Math.Round(Math.Clamp(opacity, 0, 1) * 255));
        paint.Shader = shader;
        return paint;
    }

    private static SKBlendMode ModeOf(Blend blend) => blend switch
    {
        Blend.Add => SKBlendMode.Plus,
        Blend.Screen => SKBlendMode.Screen,
        Blend.Multiply => SKBlendMode.Multiply,
        _ => SKBlendMode.SrcOver,
    };
}
