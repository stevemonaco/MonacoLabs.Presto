using Avalonia;

namespace MonacoLabs.Presto.Gestures;

/// <summary>
/// The smooth zoom and pan between two views of van Wijk and Nuij ("Smooth and efficient zooming and panning", 2003), at the
/// curvature ρ = √2 of <c>d3.interpolateZoom</c>, flattened where it would show more than a widest view.
/// </summary>
internal readonly struct ZoomPath
{
    private readonly ZoomView _from;
    private readonly ZoomView _to;
    // ρ² times the distance between the centers, 0 for a pure zoom; the path is an arc of a circle in (ρ² distance, width).
    private readonly double _reach;
    private readonly double _r0;
    private readonly double _r1;

    public ZoomPath(ZoomView from, ZoomView to, double maxWidth = double.PositiveInfinity)
    {
        (_from, _to) = (from, to);
        var distance = Point.Distance(to.Center, from.Center);
        var narrow = Math.Min(from.Width, to.Width);
        if (distance <= narrow * 1e-6)
        {
            Length = Math.Abs(Math.Log(to.Width / from.Width)) / Math.Sqrt(2);
            return;
        }
        var (r0, r1) = Ends(2 * distance);
        Length = (r1 - r0) / Math.Sqrt(2);
        maxWidth = Math.Max(maxWidth, Math.Max(from.Width, to.Width));
        var widest = Leg(from.Width) + Leg(to.Width);
        // Never 0, which divides by zero where both views are the widest; the path is then a straight pan.
        _reach = Math.Max(Math.Min(2 * distance, widest), narrow * 1e-6);
        (_r0, _r1) = Ends(_reach);

        double Leg(double width) => Math.Sqrt((maxWidth - width) * (maxWidth + width));
    }

    /// <summary>How far apart the views feel, 1 being about a zoom by 4; the unflattened path's length, so a cap does not hurry a trip.</summary>
    public double Length { get; }

    /// <summary>The view at <paramref name="progress"/>, moving at a constant apparent speed from 0 to 1.</summary>
    public ZoomView At(double progress)
    {
        if (progress <= 0)
            return _from;
        if (progress >= 1)
            return _to;
        if (_reach == 0)
            return new(_from.Center + (_to.Center - _from.Center) * progress, _from.Width * Math.Pow(_to.Width / _from.Width, progress));
        var x = (_r1 - _r0) * progress;
        var cosh = Math.Cosh(_r0 + x);
        return new(_from.Center + (_to.Center - _from.Center) * (_from.Width * Math.Sinh(x) / (cosh * _reach)), _from.Width * Math.Cosh(_r0) / cosh);
    }

    private (double R0, double R1) Ends(double reach)
    {
        var (w0, w1) = (_from.Width, _to.Width);
        var difference = (w1 - w0) * (w1 + w0);
        return (Math.Asinh((-difference - reach * reach) / (2 * w0 * reach)), Math.Asinh((reach * reach - difference) / (2 * w1 * reach)));
    }
}
