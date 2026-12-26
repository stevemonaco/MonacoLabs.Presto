using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Rendering.SceneGraph;
using MonacoLabs.Presto.Rendering;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// Draws a bitmap through a filter layer that applies an <see cref="ImageEffect"/>, or, given a source holder, fills the destination
/// through the effect's source program with the bitmap through the rest of the chain as its <c>content</c>.
/// </summary>
internal sealed class ImageEffectDrawOperation : ICustomDrawOperation
{
    private readonly Bitmap _bitmap;
    private readonly Rect _source;
    private readonly ImageEffect _effect;
    private readonly IDisposable? _owner;
    private readonly SourceChild[]? _content;
    private readonly FilterLayer _layer;
    private int _disposed;

    public ImageEffectDrawOperation(Bitmap bitmap, Rect source, Rect destination, in ImageEffect effect, IDisposable? owner = null,
        SourceImage? image = null)
    {
        _bitmap = bitmap;
        _source = source;
        Bounds = destination;
        _effect = effect;
        _owner = owner;
        if (image is not null)
            _content = [new SourceChild("content", image, source, destination, (effect with { Shader = null }).ToFilterChain())];
        _layer = new FilterLayer(effect.ToFilterChain(), destination);
    }

    public Rect Bounds { get; }

    /// <summary>Whether <see cref="Render"/> has run, which it does synchronously inside an immediate context's <c>Custom</c>.</summary>
    public bool Rendered { get; private set; }

    public bool HitTest(Point p) => Bounds.Contains(p);

    public bool Equals(ICustomDrawOperation? other) =>
        other is ImageEffectDrawOperation o && o._bitmap == _bitmap && o._source == _source && o.Bounds == Bounds && o._effect.Equals(_effect);

    public void Render(ImmediateDrawingContext context)
    {
        Rendered = true;
        if (_content is not null)
            _layer.Draw(RenderBackends.For(context), context, _content);
        else
            _layer.Draw(RenderBackends.For(context), context, _bitmap, _source, Bounds);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        _layer.Dispose();
        _owner?.Dispose();
        _content?[0].Image.Dispose();
    }
}
