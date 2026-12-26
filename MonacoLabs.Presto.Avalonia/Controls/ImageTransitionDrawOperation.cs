using Avalonia;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using MonacoLabs.Presto.Rendering;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// Fills the bounds through a transition program with its <c>from</c> and <c>to</c> children, each retaining its owner until disposed, or,
/// where the backend has no shaders or the program is uncompiled, draws <c>from</c> and then <c>to</c> at opacity <c>progress</c>, a crossfade.
/// </summary>
internal sealed class ImageTransitionDrawOperation : ICustomDrawOperation
{
    private readonly FilterElement.Program _program;
    private readonly (SourceChild Child, IDisposable? Owner)? _from, _to;
    private readonly SourceChild[] _children;
    private readonly FilterLayer _layer;
    private readonly FilterLayer? _fromCrossfade, _toCrossfade;
    private readonly double _progress;
    private int _disposed;

    public ImageTransitionDrawOperation(Rect bounds, FilterElement.Program program, (SourceChild Child, IDisposable? Owner)? from,
        (SourceChild Child, IDisposable? Owner)? to, double progress)
    {
        Bounds = bounds;
        _program = program;
        (_from, _to) = (from, to);
        _progress = progress;
        _layer = new FilterLayer(new FilterChain([program]), bounds);
        _children = (from, to) switch
        {
            ({ } f, { } t) => [f.Child, t.Child],
            ({ } f, null) => [f.Child],
            (null, { } t) => [t.Child],
            _ => [],
        };
        _fromCrossfade = CrossfadeOf(from);
        _toCrossfade = CrossfadeOf(to);
    }

    public Rect Bounds { get; }

    /// <summary>Whether <see cref="Render"/> has run, which it does synchronously inside an immediate context's <c>Custom</c>.</summary>
    public bool Rendered { get; private set; }

    public bool HitTest(Point p) => Bounds.Contains(p);

    public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);

    public void Render(ImmediateDrawingContext context)
    {
        Rendered = true;
        var backend = RenderBackends.For(context);
        if (backend.Supports(RenderFeature.Shaders) && _program.Value.IsCompiled)
        {
            _layer.Draw(backend, context, _children);
            return;
        }
        if (_from is { Child: var from })
            _fromCrossfade!.Draw(backend, context, from.Image.Bitmap, from.Source, from.Destination);
        if (_to is { Child: var to })
        {
            using (context.PushOpacity(_progress, Bounds))
                _toCrossfade!.Draw(backend, context, to.Image.Bitmap, to.Source, to.Destination);
        }
    }

    private static FilterLayer? CrossfadeOf((SourceChild Child, IDisposable? Owner)? side) =>
        side is { Child: var child } ? new FilterLayer(child.Chain, child.Destination) : null;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        _layer.Dispose();
        Release(_from, _fromCrossfade);
        Release(_to, _toCrossfade);
    }

    private static void Release((SourceChild Child, IDisposable? Owner)? side, FilterLayer? crossfade)
    {
        if (side is not { } s)
            return;
        crossfade!.Dispose();
        s.Child.Image.Dispose();
        s.Owner?.Dispose();
    }
}
