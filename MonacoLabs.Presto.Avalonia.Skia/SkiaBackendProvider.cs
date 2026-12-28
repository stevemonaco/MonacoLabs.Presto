using Avalonia.Media;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Rendering.Skia;

internal sealed class SkiaBackendProvider : IRenderBackendProvider
{
    /// <summary>Called by name from <see cref="RenderBackends"/>, whose assembly does not reference this one.</summary>
    public static IRenderBackendProvider Create() => new SkiaBackendProvider();

    public IRenderBackend? TryCreate(ImmediateDrawingContext context) => SkiaRenderBackend.TryCreate(context);

    public IRenderBackend? TryCreate(Geometry geometry) => SkiaRenderBackend.TryCreate(geometry);

    public bool PlatformDrawsShaders() => AvaloniaSkia.IsPlatform && AvaloniaSkia.DrawsWithSkiaSharp && SkiaShaderCompiler.LibraryLoads;

    public bool HasCompiled(ShaderProgram program) => SkiaShaderCompiler.EffectOf(program) != null;

    public void Compile(ShaderProgram program, string sksl) => SkiaShaderCompiler.Compile(program, sksl);
}
