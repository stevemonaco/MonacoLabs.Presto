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

    public void Dispose() => _filter?.Dispose();
}
