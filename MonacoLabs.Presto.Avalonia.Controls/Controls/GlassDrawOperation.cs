using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using MonacoLabs.Presto.Rendering;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// Draws a <see cref="Glass"/> from a snapshot taken on the UI thread: its program over the backdrop where that can be read, otherwise
/// a frosted panel.
/// </summary>
internal sealed class GlassDrawOperation(RoundedRect shape, ShaderProgram program, ImmutableArray<float> uniforms, ShaderTileMode tileMode,
    double frost, Color tint) : ICustomDrawOperation
{
    public Rect Bounds => shape.Rect;

    public bool HitTest(Point p) => shape.ContainsExclusive(p);

    public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);

    public void Render(ImmediateDrawingContext context)
    {
        var backend = RenderBackends.For(context);
        if (backend.Draws(program) && backend.Supports(RenderFeature.Backdrop))
        {
            backend.FillBackdrop(program, uniforms, shape, frost, tileMode);
            return;
        }
        DrawFrosted(context, shape, frost, tint);
    }

    /// <summary>Draws the panel a glass falls back to: <paramref name="tint"/> over a blur of what is under it, where that draws.</summary>
    public static void DrawFrosted(ImmediateDrawingContext context, RoundedRect shape, double frost, Color tint)
    {
        using (context.PushClip(shape))
        {
            if (frost > 0 && NeutralRenderBackend.PlatformImpl(context) is IDrawingContextImplWithBackdropSupport impl && SupportsBackdrop(impl))
                DrawVolatileBackdropEffect(impl, shape.Rect, new ImmutableBlurEffect(frost));
            context.FillRectangle(new ImmutableSolidColorBrush(tint), shape.Rect);
        }
    }

    public void Dispose()
    {
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_SupportsBackdrop")]
    private static extern bool SupportsBackdrop(IDrawingContextImplWithBackdropSupport impl);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "DrawVolatileBackdropEffect")]
    private static extern void DrawVolatileBackdropEffect(IDrawingContextImplWithBackdropSupport impl, Rect bounds, IEffect effect);
}
