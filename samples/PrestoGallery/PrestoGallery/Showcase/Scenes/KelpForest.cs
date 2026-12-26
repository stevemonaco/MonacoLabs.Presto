using Avalonia;
using Avalonia.Media;
using MonacoLabs.Presto;
using static PrestoGallery.Showcase.Cards.Ornament;

namespace PrestoGallery.Showcase.Scenes;

/// <summary>
/// The shapes of <see cref="TheDive"/>, drawn from fixed seeds. Each stands where its layer rests with the diver halfway
/// down, so the surface lies above the 1040 by 520 frame and the sea floor below it.
/// </summary>
public static class KelpForest
{
    private static readonly Geometry s_fish = Geometry.Parse("M1,0 C.5,-.42 -.3,-.4 -.8,-.07 L-1.25,-.38 L-1.1,0 L-1.25,.38 L-.8,.07 C-.3,.4 .5,.42 1,0 Z");
    private static readonly Geometry s_blade = Geometry.Parse("M0,0 C-.12,-.3 -.02,-.64 .04,-1 C.22,-.5 .2,-.2 0,0 Z");
    // Drawn out rather than mirrored, which would wind it the other way and cut holes where two blades cross.
    private static readonly Geometry s_leftBlade = Geometry.Parse("M0,0 C-.2,-.2 -.22,-.5 -.04,-1 C.02,-.64 .12,-.3 0,0 Z");

    /// <summary>Light falling from the sun, which stands above the frame's top left.</summary>
    public static Geometry Shafts { get; } = Merge(
        new (double From, double To)[] { (-17, -13), (-9, -7.5), (-3, 2), (5, 6), (10, 15), (19, 21), (25, 31), (35, 37), (41, 46) }
            .Select(shaft => Polygon([new(240, -420), Polar(240, -420, 1300, 180 - shaft.To), Polar(240, -420, 1300, 180 - shaft.From)])));

    public static Geometry FarShoal { get; } = Shoal(5, 46, 660, 150, 170, 44, 7);

    public static Geometry MiddleShoal { get; } = Shoal(8, 34, 780, 160, 150, 62, -13);

    public static Geometry NearShoal { get; } = Shoal(23, 8, 770, 345, 150, 66, 30);

    public static Geometry FarKelp { get; } = Merge(
        new (double X, double Top)[] { (40, 170), (118, 250), (205, 120), (330, 290), (560, 230), (742, 190), (810, 280), (905, 130), (1002, 220) }
            .SelectMany((stalk, i) => Stalk(i, stalk.X, stalk.Top, 640, 46))
            .Append(At(Valley.Land(Valley.Ridge(12, 414, 90, .5)), 0, 180)));

    public static Geometry Kelp { get; } = Merge([.. Stalk(3, 96, 130, 1010, 92), .. Stalk(6, 196, 330, 1010, 74), .. Stalk(9, 944, 40, 1010, 92), .. Stalk(14, 862, 420, 1010, 70),
        At(Valley.Land([.. Valley.Ridge(31, 470, 40, .5).Select((y, i) => y + (52 * Math.Sin(i * Math.PI / 128)))]), 0, 450)]);

    public static Geometry NearKelp { get; } = Merge([.. Stalk(2, 40, 150, 1180, 190), .. Stalk(5, 1010, 330, 1180, 200)]);

    /// <summary>The waterline, a little rough, with the sky above it.</summary>
    public static Geometry Sky { get; } = Polygon([new(-10, -480), .. Enumerable.Range(-1, 107).Select(i => new Point(i * 10, Swell(i * 10))), new(1050, -480)]);

    public static Geometry Boat { get; } = Merge(
        Path($"M588,-172 L722,-176 C718,-150 700,-136 676,-134 L620,-134 C602,-138 592,-152 588,-172 Z"),
        Line($"M648,-172 L648,-276", 4),
        Path($"M654,-272 C690,-246 700,-212 702,-186 L654,-184 Z"));

    /// <summary>From the bow down to the anchor, hanging a little slack.</summary>
    public static Geometry Rope { get; } = Line($"M604,-160 C590,60 655,330 679,662", 2.5);

    public static Geometry Anchor { get; } = At(Merge(Ring(0, -54, 8, 5), Line($"M0,-44 L0,36", 8), Line($"M-22,-32 L22,-32", 6), Line($"M-36,10 C-32,34 -14,40 0,40 C14,40 32,34 36,10", 8),
        Polygon([new(-46, 16), new(-38, -6), new(-24, 14)]), Polygon([new(24, 14), new(38, -6), new(46, 16)])), 664, 722, turn: 17);

    public static Geometry Bed { get; } = At(Valley.Land(Valley.Ridge(19, 462, 34, .5)), 0, 300);

    /// <summary>The diver, swimming to the right around the origin.</summary>
    public static Geometry Suit { get; } = Merge(Line($"M-6,0 L34,-2", 19), Circle(54, -3, 9), Line($"M-8,-2 C-24,0 -34,2 -54,-6", 9), Line($"M-8,4 C-22,12 -34,16 -52,14", 9), Line($"M32,3 C38,14 48,18 64,16", 7));

    public static Geometry Gear { get; } = Merge(Line($"M2,-14 L26,-15", 10), Polygon([new(-54, -10), new(-88, -24), new(-92, -10), new(-56, -2)]), Polygon([new(-52, 10), new(-86, 12), new(-86, 26), new(-54, 18)]),
        Line($"M59,-6 L61,0", 6), Line($"M66,16 L73,16", 8));

    public static Geometry Beam { get; } = Polygon([new(76, 12), new(390, -80), new(390, 112), new(76, 20)]);

    private static double Swell(double x) => -150 + (5 * Math.Sin(x / 38)) + (3 * Math.Sin((x / 17) + 1));

    // A negative size makes the fish swim to the left.
    private static Geometry Shoal(int seed, int count, double x, double y, double radiusX, double radiusY, double size)
    {
        var random = Utils.CreateSeededRandom(seed);
        return Merge(Enumerable.Range(0, count).Select(i =>
        {
            // The golden angle spreads them evenly, with no two in one place.
            var (angle, reach) = (i * 2.39996, Math.Sqrt((i + .5) / count));
            var length = size * random(.75, 1.15, 2);
            return At(s_fish, x + (radiusX * reach * Math.Cos(angle)) + random(-6, 6), y + (radiusY * reach * Math.Sin(angle)) + random(-6, 6), length, Math.Abs(length), random(-9, 9));
        }));
    }

    private static IEnumerable<Geometry> Stalk(int seed, double x, double top, double bottom, double blade)
    {
        var random = Utils.CreateSeededRandom(seed);
        var stem = new StreamGeometry();
        using (var context = stem.Open())
        {
            context.BeginFigure(On(top), false);
            for (var y = top; y < bottom; y += 10)
                context.LineTo(On(y));
            context.EndFigure(false);
        }
        yield return Line(stem, blade * .07);
        var side = 1;
        for (var y = top; y < bottom; y += blade * .3, side = -side)
        {
            var length = blade * Math.Min(1, .35 + ((y - top) / (blade * 3))) * random(.8, 1.15, 2);
            yield return At(side > 0 ? s_blade : s_leftBlade, On(y).X, y, length, turn: side * random(38, 72));
        }

        Point On(double y) => new(x + (blade * .24 * Math.Sin((y / (blade * 1.7)) + seed)), y);
    }
}
