using System.Collections.Immutable;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Platform;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Rendering;

/// <summary>
/// Draws into one drawing context, or reads from the platform, what Avalonia's own API cannot express. Chosen by
/// <see cref="RenderBackends"/>; a caller asks <see cref="Supports"/> first and takes its own fallback when the answer is no.
/// </summary>
internal interface IRenderBackend
{
    /// <summary>Whether this backend has <paramref name="feature"/>; the members behind an unsupported one throw <see cref="NotSupportedException"/>.</summary>
    bool Supports(RenderFeature feature);

    /// <summary>
    /// Whether this backend draws <paramref name="program"/> into its context, as it has <see cref="RenderFeature.Shaders"/> and compiled the
    /// program. It does not look at the program's children: a host draws only a program whose children it binds.
    /// </summary>
    bool Draws(ShaderProgram program);

    /// <summary>Compiles <paramref name="chain"/> over <paramref name="bounds"/> into a filter <see cref="PushFilterLayer"/> takes, which the caller keeps and disposes.</summary>
    IDisposable Compile(FilterChain chain, Rect bounds);

    /// <summary>Starts a layer over <paramref name="bounds"/> that <see cref="Pop"/> draws through the compiled <paramref name="filter"/>; the context stays usable in between.</summary>
    void PushFilterLayer(Rect bounds, IDisposable filter);

    /// <summary>
    /// Compiles <paramref name="program"/>, a shader program, over <paramref name="bounds"/> with each of <paramref name="children"/> bound
    /// under its name, drawn through its own chain, into what <see cref="FillSource"/> takes, which the caller keeps and disposes.
    /// Needs <see cref="RenderFeature.FilterLayers"/>.
    /// </summary>
    IDisposable Compile(FilterElement.Program program, IReadOnlyList<SourceChild> children, Rect bounds);

    /// <summary>Fills <paramref name="bounds"/> through a <paramref name="source"/> program compiled with its children, at the context's opacity.</summary>
    void FillSource(Rect bounds, IDisposable source);

    /// <summary>
    /// Draws what follows, until <see cref="Pop"/>, with <paramref name="blend"/>: anything with <see cref="RenderFeature.Blending"/>,
    /// only bitmaps on the backend from <see cref="RenderBackends.ForBitmaps"/>.
    /// </summary>
    void PushBlend(Blend blend);

    /// <summary>
    /// Draws a small layer through each of <paramref name="chains"/> into a scratch surface on the context's GPU (raster without one)
    /// that is then dropped, so their first-use work is paid without drawing into the context; needs <see cref="RenderFeature.FilterLayers"/>.
    /// </summary>
    void WarmUp(IReadOnlyList<FilterChain> chains);

    /// <summary>Ends the last filter layer or blend pushed.</summary>
    void Pop();

    /// <summary>
    /// Draws <paramref name="fills"/> in order, each with <paramref name="blend"/> over what is under it, the ones before it
    /// included; needs <see cref="RenderFeature.Blending"/>.
    /// </summary>
    void Fill(ReadOnlySpan<RoundedFill> fills, Blend blend);

    /// <summary>
    /// Draws <paramref name="lines"/> through their ranges of <paramref name="points"/> in order, at the context's opacity, each with
    /// <paramref name="blend"/> over what is under it, the ones before it included; needs <see cref="RenderFeature.Blending"/>.
    /// </summary>
    void Stroke(ReadOnlySpan<ScenePoint> points, ReadOnlySpan<SceneLine> lines, Blend blend);

    /// <summary>
    /// Fills <paramref name="shape"/> through <paramref name="program"/> with <paramref name="uniforms"/>, laid out as
    /// <see cref="ShaderEffect.Snapshot"/> is, its <c>p</c> in DIPs from the shape's top left, with <paramref name="blend"/> over
    /// what is under it; a program the backend did not compile draws nothing. Needs <see cref="RenderFeature.Shaders"/>.
    /// </summary>
    void FillProgram(ShaderProgram program, ImmutableArray<float> uniforms, RoundedRect shape, Blend blend);

    /// <inheritdoc cref="FillProgram(ShaderProgram, ImmutableArray{float}, RoundedRect, Blend)"/>
    /// <remarks>The top left is that of <paramref name="shape"/>'s bounds. It takes the platform's geometry because a <see cref="Geometry"/> belongs to the UI thread.</remarks>
    void FillProgram(ShaderProgram program, ImmutableArray<float> uniforms, IGeometryImpl shape, Blend blend);

    /// <summary>
    /// Fills <paramref name="shape"/> as <see cref="FillProgram(ShaderProgram, ImmutableArray{float}, RoundedRect, Blend)"/> does, with what is
    /// already drawn within its bounds bound as the program's child <c>content</c>, sampled at the same <c>p</c> and past the bounds by
    /// <paramref name="tileMode"/>, after a blur of <paramref name="blur"/> DIPs as Avalonia's <c>BlurEffect</c> of that radius does.
    /// Needs <see cref="RenderFeature.Backdrop"/>.
    /// </summary>
    void FillBackdrop(ShaderProgram program, ImmutableArray<float> uniforms, RoundedRect shape, double blur, ShaderTileMode tileMode);

    /// <summary>
    /// The outline of the glyphs <paramref name="layout"/> shaped for the text from <paramref name="start"/>, in the layout's
    /// coordinates. Missing glyphs and glyphs of color or bitmap fonts add nothing.
    /// </summary>
    OutlineSegment[] ReadOutline(TextLayout layout, int start, int length);

    /// <summary>The figures <paramref name="geometry"/> is filled with, or null when it has none to read.</summary>
    OutlineSegment[]? ReadOutline(Geometry geometry);
}
