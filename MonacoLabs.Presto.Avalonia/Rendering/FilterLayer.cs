using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace MonacoLabs.Presto.Rendering;

/// <summary>
/// The filtered layer of one draw operation: a chain over <paramref name="bounds"/>, compiled by the first draw that can use it,
/// kept for later draws and released with the operation.
/// </summary>
internal sealed class FilterLayer(FilterChain chain, Rect bounds) : IDisposable
{
    private IDisposable? _filter;

    /// <summary>Draws <paramref name="bitmap"/> through the chain, or plainly when <paramref name="backend"/> does not support filter layers.</summary>
    public void Draw(IRenderBackend backend, ImmediateDrawingContext context, Bitmap bitmap, Rect source, Rect destination)
    {
        if (!backend.Supports(RenderFeature.FilterLayers))
        {
            context.DrawBitmap(bitmap, source, destination);
            return;
        }
        backend.PushFilterLayer(bounds, _filter ??= backend.Compile(chain, bounds));
        context.DrawBitmap(bitmap, source, destination);
        backend.Pop();
    }

    /// <summary>
    /// Fills the bounds through the chain's last element, a source program, with <paramref name="children"/> bound by name, each through its
    /// own chain; or, when <paramref name="backend"/> does not support filter layers, draws each child's bitmap plainly.
    /// </summary>
    public void Draw(IRenderBackend backend, ImmediateDrawingContext context, IReadOnlyList<SourceChild> children)
    {
        if (!backend.Supports(RenderFeature.FilterLayers))
        {
            foreach (var child in children)
                context.DrawBitmap(child.Image.Bitmap, child.Source, child.Destination);
            return;
        }
        backend.FillSource(bounds, _filter ??= backend.Compile((FilterElement.Program)chain.Elements[^1], children, bounds));
    }

    public void Dispose() => _filter?.Dispose();
}
