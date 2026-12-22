namespace MonacoLabs.Presto.Rendering;

/// <summary>One stage of a <see cref="FilterChain"/>. Lengths are in DIPs at any render scaling, angles in degrees.</summary>
internal abstract record FilterElement
{
    /// <summary>Maps every pixel's color through <paramref name="Value"/>.</summary>
    public sealed record Matrix(ColorMatrix Value) : FilterElement;

    /// <summary>
    /// Displaces pixels by up to <paramref name="Amount"/> through seeded fractal noise of feature size <paramref name="Scale"/>,
    /// moved <paramref name="Shift"/> along x, with the edges extended and the result cropped to the bounds.
    /// </summary>
    public sealed record Displace(float Amount, double Scale, int Seed, float Shift) : FilterElement;

    /// <summary>Draws blocks <paramref name="Size"/> wide from the bounds' top left, each one nearest-sampled pixel, with the edges extended.</summary>
    public sealed record Pixelate(float Size) : FilterElement;

    /// <summary>
    /// Hides pixels where seeded fractal noise of feature size <paramref name="Scale"/> is below a threshold that <paramref name="Amount"/>
    /// moves from all kept (0) to all gone (1), with an edge <paramref name="Softness"/> wide.
    /// </summary>
    public sealed record Dissolve(double Amount, double Scale, double Softness, int Seed) : FilterElement;

    /// <summary>
    /// Hides what is ahead of a linear edge at <paramref name="Angle"/> (0 sweeps left to right) that has passed <paramref name="Shown"/>
    /// of the bounds, fading over <paramref name="Feather"/> of the sweep.
    /// </summary>
    public sealed record Wipe(double Shown, double Angle, double Feather) : FilterElement;

    /// <summary>Blurs by <paramref name="Radius"/> as Avalonia's <c>BlurEffect</c> of that radius does.</summary>
    public sealed record Blur(float Radius) : FilterElement;

    /// <summary>Shifts horizontal bands along x, each from <c>Top</c> to <c>Bottom</c> as fractions of the bounds' height.</summary>
    public sealed record BandShift(IReadOnlyList<(float Top, float Bottom, float Offset)> Bands) : FilterElement;

    /// <summary>Moves red <paramref name="Shift"/> left and blue as far right of green, and adds the three back together.</summary>
    public sealed record ChannelOffset(float Shift) : FilterElement;
}
