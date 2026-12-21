using Avalonia.Media;
using MonacoLabs.Presto.Rendering.Skia;

namespace MonacoLabs.Presto.Rendering;

/// <summary>The one place that selects a render backend.</summary>
internal static class RenderBackends
{
    /// <summary>The backend that draws into <paramref name="context"/>: Skia when it offers its canvas, otherwise the neutral one.</summary>
    public static IRenderBackend For(ImmediateDrawingContext context) =>
        (IRenderBackend?)SkiaRenderBackend.TryCreate(context) ?? new NeutralRenderBackend(context);

    /// <summary>The backend of the platform that built <paramref name="geometry"/>, for reading outlines without a drawing context.</summary>
    public static IRenderBackend For(Geometry geometry) =>
        (IRenderBackend?)SkiaRenderBackend.TryCreate(geometry) ?? NeutralRenderBackend.WithoutContext;
}
