using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Rendering.SceneGraph;
using MonacoLabs.Presto.Rendering;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// Draws a snapshot of a <see cref="Distort"/>'s child through a filter layer over the whole control that applies, in this order,
/// the turbulence, the goo, the glitch and a shader program; a source program instead fills the control with the distorted snapshot
/// as its <c>content</c>.
/// </summary>
internal sealed class DistortDrawOperation : ICustomDrawOperation
{
    // The classic SVG goo matrix: alpha × 19 − 9 keeps what the blur left above about half opacity, with a hard edge.
    private const float GooGain = 19, GooOffset = -9;
    private const int GlitchBands = 8;

    private readonly Bitmap _bitmap;
    private readonly Rect _destination;
    private readonly (double Turbulence, double Scale, double Phase, double Goo, double Glitch) _effect;
    private readonly FilterElement.Program? _shader;
    private readonly IDisposable _owner;
    private readonly SourceChild[]? _content;
    private readonly FilterLayer _layer;
    private int _disposed;

    public DistortDrawOperation(Bitmap bitmap, Rect destination, Rect bounds,
        (double Turbulence, double Scale, double Phase, double Goo, double Glitch) effect, FilterElement.Program? shader, IDisposable owner,
        SourceImage source)
    {
        _bitmap = bitmap;
        _destination = destination;
        Bounds = bounds;
        _effect = effect;
        _shader = shader;
        _owner = owner;
        // Not retained: the owner, the snapshot, keeps it.
        if (shader?.Value.IsSource == true)
            _content = [new SourceChild("content", source, new Rect(bitmap.Size), destination, CreateChain(effect))];
        _layer = new FilterLayer(CreateChain(effect, shader), bounds);
    }

    public Rect Bounds { get; }

    /// <summary>Whether <see cref="Render"/> has run, which it does synchronously inside an immediate context's <c>Custom</c>.</summary>
    public bool Rendered { get; private set; }

    public bool HitTest(Point p) => Bounds.Contains(p);

    public bool Equals(ICustomDrawOperation? other) =>
        other is DistortDrawOperation o && o._bitmap == _bitmap && o._destination == _destination && o.Bounds == Bounds && o._effect == _effect
        && Equals(o._shader, _shader);

    public void Render(ImmediateDrawingContext context)
    {
        Rendered = true;
        if (_content is not null)
            _layer.Draw(RenderBackends.For(context), context, _content);
        else
            _layer.Draw(RenderBackends.For(context), context, _bitmap, new Rect(_bitmap.Size), _destination);
    }

    internal static FilterChain CreateChain((double Turbulence, double Scale, double Phase, double Goo, double Glitch) effect,
        FilterElement.Program? shader = null)
    {
        var elements = new List<FilterElement>();
        if (effect.Turbulence != 0)
            elements.Add(new FilterElement.Displace((float)effect.Turbulence, effect.Scale, 0, (float)(effect.Phase * effect.Scale)));
        if (effect.Goo > 0)
        {
            elements.Add(new FilterElement.Blur((float)effect.Goo));
            var threshold = ColorMatrix.Identity;
            (threshold[18], threshold[19]) = (GooGain, GooOffset);
            elements.Add(new FilterElement.Matrix(threshold));
        }
        if (effect.Glitch != 0)
        {
            elements.Add(GlitchShift(effect.Glitch));
            elements.Add(new FilterElement.ChannelOffset((float)effect.Glitch));
        }
        if (shader is not null)
            elements.Add(shader);
        return new FilterChain(elements);
    }

    // Bands of seeded heights shift by up to the strength either way.
    private static FilterElement.BandShift GlitchShift(double strength)
    {
        var random = new Random(strength.GetHashCode());
        Span<float> cuts = stackalloc float[GlitchBands + 1];
        for (var i = 1; i < GlitchBands; i++)
            cuts[i] = random.NextSingle();
        cuts[GlitchBands] = 1;
        cuts.Sort();

        var bands = new (float Top, float Bottom, float Offset)[GlitchBands];
        for (var i = 0; i < GlitchBands; i++)
            bands[i] = (cuts[i], cuts[i + 1], (float)(strength * (2 * random.NextDouble() - 1)));
        return new FilterElement.BandShift(bands);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        _layer.Dispose();
        _owner.Dispose();
    }
}
