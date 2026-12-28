using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;
using Avalonia.Platform;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Rendering;

/// <summary>The backend for a context or platform that offers nothing beyond Avalonia's own API.</summary>
internal sealed class NeutralRenderBackend(ImmediateDrawingContext? context) : IRenderBackend
{
    public static readonly NeutralRenderBackend WithoutContext = new(null);

    private IDrawingContextImpl Impl => PlatformImpl(context ?? throw new NotSupportedException());

    public bool Supports(RenderFeature feature) => false;

    public bool Draws(ShaderProgram program) => false;

    public IDisposable Compile(FilterChain chain, Rect bounds) => throw new NotSupportedException();

    public void PushFilterLayer(Rect bounds, IDisposable filter) => throw new NotSupportedException();

    public IDisposable Compile(FilterElement.Program program, IReadOnlyList<SourceChild> children, Rect bounds) => throw new NotSupportedException();

    public void FillSource(Rect bounds, IDisposable source) => throw new NotSupportedException();

    public void WarmUp(IReadOnlyList<FilterChain> chains) => throw new NotSupportedException();

    public void PushBlend(Blend blend) => PushRenderOptions(Impl, new RenderOptions
    {
        BitmapBlendingMode = blend switch
        {
            Blend.Add => BitmapBlendingMode.Plus,
            Blend.Screen => BitmapBlendingMode.Screen,
            Blend.Multiply => BitmapBlendingMode.Multiply,
            _ => BitmapBlendingMode.SourceOver,
        },
    });

    public void Pop() => PopRenderOptions(Impl);

    public void Fill(ReadOnlySpan<RoundedFill> fills, Blend blend) => throw new NotSupportedException();

    public void Stroke(ReadOnlySpan<ScenePoint> points, ReadOnlySpan<SceneLine> lines, Blend blend) => throw new NotSupportedException();

    public void FillProgram(ShaderProgram program, ImmutableArray<float> uniforms, RoundedRect shape, Blend blend) => throw new NotSupportedException();

    public void FillProgram(ShaderProgram program, ImmutableArray<float> uniforms, IGeometryImpl shape, Blend blend) => throw new NotSupportedException();

    public void FillBackdrop(ShaderProgram program, ImmutableArray<float> uniforms, RoundedRect shape, double blur, ShaderTileMode tileMode) => throw new NotSupportedException();

    public OutlineSegment[] ReadOutline(TextLayout layout, int start, int length) => throw new NotSupportedException();

    public OutlineSegment[]? ReadOutline(Geometry geometry) => throw new NotSupportedException();

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_PlatformImpl")]
    internal static extern IDrawingContextImpl PlatformImpl(ImmediateDrawingContext context);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "PushRenderOptions")]
    private static extern void PushRenderOptions(IDrawingContextImpl impl, RenderOptions options);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "PopRenderOptions")]
    private static extern void PopRenderOptions(IDrawingContextImpl impl);
}
