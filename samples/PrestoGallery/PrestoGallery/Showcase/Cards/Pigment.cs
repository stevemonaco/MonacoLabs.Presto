using Avalonia;
using Avalonia.Media;

namespace PrestoGallery.Showcase.Cards;

/// <summary>Brushes for the printed parts of the foil cards, from color strings.</summary>
internal static class Pigment
{
    public static SolidColorBrush Solid(string color) => new(Color.Parse(color));

    /// <summary>A vertical gradient from <paramref name="from"/> to <paramref name="to"/>, as shares of what it fills.</summary>
    public static LinearGradientBrush Vertical(double from, double to, params (string Color, double At)[] stops) => new()
    {
        StartPoint = new RelativePoint(.5, from, RelativeUnit.Relative),
        EndPoint = new RelativePoint(.5, to, RelativeUnit.Relative),
        GradientStops = Stops(stops),
    };

    public static RadialGradientBrush Radial(params (string Color, double At)[] stops) => new() { GradientStops = Stops(stops) };

    private static GradientStops Stops((string Color, double At)[] stops) => [.. stops.Select(s => new GradientStop(Color.Parse(s.Color), s.At))];
}
