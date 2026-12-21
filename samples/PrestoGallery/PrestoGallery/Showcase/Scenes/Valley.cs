using Avalonia;
using Avalonia.Media;
using static PrestoGallery.Showcase.Cards.Ornament;

namespace PrestoGallery.Showcase.Scenes;

/// <summary>Ridges and the firs on them, drawn from fixed seeds for a scene of 1040 by 520.</summary>
internal static class Valley
{
    private const double Right = 1040, Floor = 520;
    private const int Steps = 128;

    internal static Geometry Land(double[] ridge, double width = Right, double floor = Floor) =>
        Polygon([new(0, floor), .. ridge.Select((y, i) => new Point(i * width / (ridge.Length - 1), y)), new(width, floor)]);

    // Midpoint displacement: each halving adds a bump `roughness` times as high as the last.
    internal static double[] Ridge(int seed, double level, double height, double roughness)
    {
        var random = new Random(seed);
        var line = new double[Steps + 1];
        line[0] = line[Steps] = level;
        for (var step = Steps; step > 1; step /= 2, height *= roughness)
        {
            for (var i = step / 2; i < Steps; i += step)
                line[i] = ((line[i - (step / 2)] + line[i + (step / 2)]) / 2) + ((random.NextDouble() - .5) * height);
        }
        return line;
    }

    internal static Geometry Firs(double[] ground, double from = 4, double width = Right)
    {
        var random = new Random(3);
        var fir = Geometry.Parse("M0,-1 L.1,-.66 L.06,-.66 L.17,-.34 L.1,-.34 L.24,0 L-.24,0 L-.1,-.34 L-.17,-.34 L-.06,-.66 L-.1,-.66 Z");
        var firs = new List<Geometry>();
        for (var x = from; x < width; x += 9 + (random.NextDouble() * 22))
        {
            var tall = 34 + (random.NextDouble() * 58);
            firs.Add(At(fir, x, ground[(int)(x * (ground.Length - 1) / width)] + 6, tall));
        }
        return Merge(firs);
    }
}
