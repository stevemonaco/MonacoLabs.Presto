using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Rendering;

/// <summary>
/// Draws into one drawing context, or reads from the platform, what Avalonia's own API cannot express. Chosen by
/// <see cref="RenderBackends"/>; a caller asks <see cref="Supports"/> first and takes its own fallback when the answer is no.
/// </summary>
internal interface IRenderBackend
{
    /// <summary>Whether this backend has <paramref name="feature"/>; the members behind an unsupported one throw <see cref="NotSupportedException"/>.</summary>
    bool Supports(RenderFeature feature);

    /// <summary>Compiles <paramref name="chain"/> over <paramref name="bounds"/> into a filter <see cref="PushFilterLayer"/> takes, which the caller keeps and disposes.</summary>
    IDisposable Compile(FilterChain chain, Rect bounds);

    /// <summary>Starts a layer over <paramref name="bounds"/> that <see cref="Pop"/> draws through the compiled <paramref name="filter"/>; the context stays usable in between.</summary>
    void PushFilterLayer(Rect bounds, IDisposable filter);

    /// <summary>
    /// Draws what follows, until <see cref="Pop"/>, with <paramref name="blend"/>: anything with <see cref="RenderFeature.Blending"/>,
    /// only bitmaps on the backend from <see cref="RenderBackends.ForBitmaps"/>.
    /// </summary>
    void PushBlend(Blend blend);

    /// <summary>Ends the last filter layer or blend pushed.</summary>
    void Pop();

    /// <summary>
    /// Draws <paramref name="fills"/> in order, each with <paramref name="blend"/> over what is under it, the ones before it
    /// included; needs <see cref="RenderFeature.Blending"/>.
    /// </summary>
    void Fill(ReadOnlySpan<RoundedFill> fills, Blend blend);

    /// <summary>
    /// The outline of the glyphs <paramref name="layout"/> shaped for the text from <paramref name="start"/>, in the layout's
    /// coordinates. Missing glyphs and glyphs of color or bitmap fonts add nothing.
    /// </summary>
    OutlineSegment[] ReadOutline(TextLayout layout, int start, int length);

    /// <summary>The figures <paramref name="geometry"/> is filled with, or null when it has none to read.</summary>
    OutlineSegment[]? ReadOutline(Geometry geometry);
}
