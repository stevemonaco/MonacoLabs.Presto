using Avalonia.Media;
using MonacoLabs.Presto.Rendering.Skia;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Rendering;

/// <summary>The one place that selects a render backend.</summary>
internal static class RenderBackends
{
    /// <summary>The backend that draws into <paramref name="context"/>: Skia when it offers its canvas, otherwise the neutral one.</summary>
    public static IRenderBackend For(ImmediateDrawingContext context) =>
        (IRenderBackend?)SkiaRenderBackend.TryCreate(context) ?? new NeutralRenderBackend(context);

    /// <summary>
    /// The backend whose blend applies to each bitmap drawn into <paramref name="context"/> on its own, where the one from
    /// <see cref="For(ImmediateDrawingContext)"/> may blend them as one layer.
    /// </summary>
    public static IRenderBackend ForBitmaps(ImmediateDrawingContext context) => new NeutralRenderBackend(context);

    /// <summary>Whether the platform's backend draws shader programs into the contexts it makes; false before the platform is set up.</summary>
    public static bool PlatformDrawsShaders()
    {
        try
        {
            return SkiaRenderBackend.PlatformDrawsShaders();
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Whether the platform's backend draws <paramref name="program"/> into the contexts it makes; false before the platform is set up.</summary>
    public static bool PlatformDraws(ShaderProgram program) => PlatformDrawsShaders() && SkiaRenderBackend.HasCompiled(program);

    /// <summary>The backend of the platform that built <paramref name="geometry"/>, for reading outlines without a drawing context.</summary>
    public static IRenderBackend For(Geometry geometry) =>
        (IRenderBackend?)SkiaRenderBackend.TryCreate(geometry) ?? NeutralRenderBackend.WithoutContext;
}
