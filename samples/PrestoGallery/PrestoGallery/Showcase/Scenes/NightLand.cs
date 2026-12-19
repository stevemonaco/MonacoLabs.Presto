using Avalonia;
using Avalonia.Media;
using MonacoLabs.Presto;
using static PrestoGallery.Showcase.Cards.Ornament;

namespace PrestoGallery.Showcase.Scenes;

/// <summary>The shapes of <see cref="NightCrossing"/>, drawn from fixed seeds at 1040 by 520.</summary>
public static class NightLand
{
    public static Geometry Stars { get; } = Scatter(11, 150);

    public static Geometry Maria { get; } = Merge(Circle(858, 92, 13), Circle(868, 108, 10), Circle(850, 106, 7), Circle(888, 84, 6), Circle(892, 114, 5));

    public static Geometry Range { get; } = Valley.Land(Valley.Ridge(41, 236, 210, .56));

    public static Geometry Hills { get; } = Valley.Land(Valley.Ridge(32, 276, 200, .54));

    public static Geometry Moor { get; } = Valley.Land(Valley.Ridge(26, 328, 110, .5));

    public static Geometry Knoll { get; } = Wooded(Valley.Ridge(23, 408, 90, .45));

    public static Geometry Grass { get; } = Blades(9);

    private static Geometry Wooded(double[] ridge) => Merge(Valley.Land(ridge), Valley.Firs(ridge, from: 770));

    private static Geometry Scatter(int seed, int count)
    {
        var random = Utils.CreateSeededRandom(seed);
        // Cubed, so that most stars are small.
        return Merge(Enumerable.Range(0, count).Select(_ => Circle(random(0, 1040, 1), random(0, 330, 1), .6 + (1.3 * Math.Pow(random(0, 1, 3), 3)))));
    }

    private static Geometry Blades(int seed)
    {
        var random = Utils.CreateSeededRandom(seed);
        var grass = new StreamGeometry();
        using var context = grass.Open();
        context.SetFillRule(FillRule.NonZero);
        for (var x = -20d; x < 1060; x += random(2, 6, 1))
        {
            var (tall, lean, half) = (random(36, 112) * (1 + (.35 * Math.Sin(x / 70))), random(-8, 46), random(.8, 2, 1));
            var tip = new Point(x + lean, 500 - tall);
            context.BeginFigure(new Point(x - half, 520), true);
            context.QuadraticBezierTo(new Point(x - half, 500 - (tall * .5)), tip);
            context.QuadraticBezierTo(new Point(x + half, 500 - (tall * .5)), new Point(x + half, 520));
            context.EndFigure(true);
        }
        return grass;
    }
}
