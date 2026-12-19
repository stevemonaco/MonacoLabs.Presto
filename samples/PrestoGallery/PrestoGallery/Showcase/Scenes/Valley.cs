using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PrestoGallery.Showcase.Cards;
using static PrestoGallery.Showcase.Cards.Ornament;

namespace PrestoGallery.Showcase.Scenes;

/// <summary>A wooded valley at sunrise, its ridges paling into the mist, drawn from fixed seeds at 1040 by 520.</summary>
public sealed class Valley : Control
{
    private const double Right = 1040, Floor = 520;
    private const int Steps = 128;

    // Built once: Avalonia calls Render again for every frame in which a parallax moves the control.
    private readonly (IBrush Fill, Geometry Shape)[] _layers = Paint();

    public override void Render(DrawingContext context)
    {
        foreach (var (fill, shape) in _layers) context.DrawGeometry(fill, null, shape);
    }

    private static (IBrush Fill, Geometry Shape)[] Paint()
    {
        const double sunX = 640, sunY = 214;
        var near = Ridge(52, 406, 70, .42);
        return
        [
            (Pigment.Vertical(0, 1, ("#2E7F86", .12), ("#86B7A6", .3), ("#F0BE86", .44), ("#F3A66B", .6)), new RectangleGeometry(new Rect(0, 0, Right, Floor))),
            (Pigment.Radial(("#E6FFE3B0", 0), ("#70FBC98C", .35), ("#00F3A66B", 1)), Circle(sunX, sunY, 230)),
            (Pigment.Solid("#FFF3D6"), Circle(sunX, sunY, 46)),
            Hills(Ridge(2436, 262, 240, .54), "#94BBA6", "#E6C596"),
            Hills(Ridge(115, 292, 200, .5), "#4C908A", "#A9C6A4"),
            Hills(Ridge(7, 350, 120, .46), "#23686D", "#5A998F"),
            Hills(near, "#0F4047", "#0A2A30"),
            (Pigment.Solid("#0F4047"), Firs(near)),
        ];
    }

    private static (IBrush Fill, Geometry Shape) Hills(double[] ridge, string crest, string foot) =>
        (Pigment.Vertical(0, 1, (crest, 0), (foot, .7)), Land(ridge));

    internal static Geometry Land(double[] ridge) =>
        Polygon([new(0, Floor), .. ridge.Select((y, i) => new Point(i * Right / Steps, y)), new(Right, Floor)]);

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

    internal static Geometry Firs(double[] ground, double from = 4)
    {
        var random = new Random(3);
        var fir = Geometry.Parse("M0,-1 L.1,-.66 L.06,-.66 L.17,-.34 L.1,-.34 L.24,0 L-.24,0 L-.1,-.34 L-.17,-.34 L-.06,-.66 L-.1,-.66 Z");
        var firs = new List<Geometry>();
        for (var x = from; x < Right; x += 9 + (random.NextDouble() * 22))
        {
            var tall = 34 + (random.NextDouble() * 58);
            firs.Add(At(fir, x, ground[(int)(x * Steps / Right)] + 6, tall));
        }
        return Merge(firs);
    }
}
