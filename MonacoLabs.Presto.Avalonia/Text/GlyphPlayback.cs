using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Rendering.Composition.Transport;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Text;

/// <summary>A track as one piece plays it: from the commit of <paramref name="Start"/>, which the key frame animations started with it are timed from, after <paramref name="Delay"/>.</summary>
internal readonly record struct PlayedTrack(SharedTrack Track, CompositionBatch Start, TimeSpan Delay)
{
    public (double[] From, double[] To, double Progress) At(TimeSpan now) => Track.At(ElapsedAt(now));

    public bool EndsBy(TimeSpan now) => Track.EndsBy(ElapsedAt(now));

    private TimeSpan ElapsedAt(TimeSpan now) => now - CommittedAt(Start) - Delay;

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_CommittedAt")]
    private static extern TimeSpan CommittedAt(CompositionBatch batch);
}

/// <summary>How a glyph is drawn while a skew or foreground of it, its word or its line plays, read on the render thread.</summary>
/// <param name="Skews">The skews of the glyph, its word and its line, in that order.</param>
/// <param name="Brush">The foreground when <paramref name="Foreground"/> is null.</param>
/// <param name="Foreground">The track the foreground plays.</param>
internal sealed record GlyphPlayback(GlyphPlayback.PieceSkew[] Skews, IImmutableBrush? Brush, PlayedTrack? Foreground)
{
    /// <summary>A skew about <paramref name="Center"/>, in degrees, or the track it plays.</summary>
    public readonly record struct PieceSkew(Point Center, double X, double Y, PlayedTrack? Track = null)
    {
        public Matrix Matrix =>
            Avalonia.Matrix.CreateTranslation(-Center) * Avalonia.Matrix.CreateSkew(Avalonia.Matrix.ToRadians(X), Avalonia.Matrix.ToRadians(Y)) * Avalonia.Matrix.CreateTranslation(Center);

        public PieceSkew At(TimeSpan now)
        {
            if (Track is not { } played)
                return this;
            var (from, to, progress) = played.At(now);
            return new(Center, from[0] + ((to[0] - from[0]) * progress), from[1] + ((to[1] - from[1]) * progress));
        }
    }

    public Matrix SkewAt(TimeSpan now)
    {
        var skew = Matrix.Identity;
        foreach (var piece in Skews)
            skew *= piece.At(now).Matrix;
        return skew;
    }

    public IImmutableBrush? BrushAt(TimeSpan now)
    {
        if (Foreground is not { } played)
            return Brush;
        var (from, to, progress) = played.At(now);
        return Between(played.Track.Brushes[(int)from[0]], played.Track.Brushes[(int)to[0]], progress);
    }

    public bool EndsBy(TimeSpan now)
    {
        foreach (var piece in Skews)
        {
            if (piece.Track?.EndsBy(now) == false)
                return false;
        }
        return Foreground?.EndsBy(now) != false;
    }

    // Neighboring samples are near enough for a plain blend to stay on the codec's colors.
    private static IImmutableBrush? Between(IImmutableBrush? from, IImmutableBrush? to, double progress)
    {
        if (progress == 0 || ReferenceEquals(from, to))
            return from;
        switch (from, to)
        {
            case (ISolidColorBrush a, ISolidColorBrush b):
                return new ImmutableSolidColorBrush(Blend(a.Color, b.Color), Mix(a.Opacity, b.Opacity));
            case (ImmutableGradientBrush a, ImmutableGradientBrush b) when a.GradientStops.Count == b.GradientStops.Count:
                ImmutableGradientStop[] stops =
                    [.. a.GradientStops.Zip(b.GradientStops, (x, y) => new ImmutableGradientStop(Mix(x.Offset, y.Offset), Blend(x.Color, y.Color)))];
                var (opacity, transform, relative) = (Mix(a.Opacity, b.Opacity), (ImmutableTransform?)b.Transform, (ImmutableTransform?)b.RelativeTransform);
                switch (a, b)
                {
                    case (ILinearGradientBrush x, ILinearGradientBrush y):
                        return new ImmutableLinearGradientBrush(
                            stops, opacity, transform, b.TransformOrigin, b.SpreadMethod, Move(x.StartPoint, y.StartPoint), Move(x.EndPoint, y.EndPoint), relative);
                    case (IRadialGradientBrush x, IRadialGradientBrush y):
                        return new ImmutableRadialGradientBrush(
                            stops, opacity, transform, b.TransformOrigin, b.SpreadMethod, Move(x.Center, y.Center), Move(x.GradientOrigin, y.GradientOrigin),
                            new RelativeScalar(Mix(x.RadiusX.Scalar, y.RadiusX.Scalar), y.RadiusX.Unit), new RelativeScalar(Mix(x.RadiusY.Scalar, y.RadiusY.Scalar), y.RadiusY.Unit),
                            relative);
                    case (IConicGradientBrush x, IConicGradientBrush y):
                        return new ImmutableConicGradientBrush(
                            stops, opacity, transform, b.TransformOrigin, b.SpreadMethod, Move(x.Center, y.Center), Mix(x.Angle, y.Angle), relative);
                }
                break;
        }
        return progress < 1 ? from : to;

        double Mix(double a, double b) => a + ((b - a) * progress);
        RelativePoint Move(RelativePoint a, RelativePoint b) => new(a.Point + ((b.Point - a.Point) * progress), b.Unit);
        Color Blend(Color a, Color b) => new(Channel(a.A, b.A), Channel(a.R, b.R), Channel(a.G, b.G), Channel(a.B, b.B));
        byte Channel(byte a, byte b) => (byte)Math.Round(Mix(a, b));
    }
}
