using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using static PrestoGallery.Showcase.Cards.Ornament;

namespace PrestoGallery.Showcase.Cards;

/// <summary>The lumen moth itself, on a layer of its own so it can drift apart from the meadow behind it.</summary>
public sealed class MothFigure : Control
{
    private const double X = 115;
    private const double Y = 95;

    private static readonly Geometry Upper = At(Geometry.Parse("M4,-14 C18,-56 62,-84 94,-70 C107,-62 99,-36 86,-21 C70,-3 34,3 6,-2 Z"), X, Y);
    private static readonly Geometry Lower = At(Geometry.Parse("M5,0 C32,0 68,9 72,33 C74,51 58,57 49,70 C43,80 45,92 35,92 C26,90 30,74 25,60 C20,44 11,32 3,18 Z"), X, Y);

    /// <summary>The dusted lines of the wings, which take the metal foil.</summary>
    public static Geometry Dust { get; } = Merge(
    [
        .. Mirrored(Line(Upper, 1.6), X),
        .. Mirrored(Line(Lower, 1.6), X),
        .. Vein("M8,-14 C26,-40 54,-60 86,-64"),
        .. Vein("M9,-10 C34,-30 62,-42 94,-46"),
        .. Vein("M10,-7 C38,-18 62,-22 86,-24"),
        .. Vein("M9,5 C32,10 52,16 68,28"),
        .. Vein("M8,10 C26,24 40,40 46,66"),
        .. Vein("M7,14 C18,32 28,52 34,84"),
        .. Mirrored(Ring(X + 66, Y - 46, 11, 1.1), X),
        .. Mirrored(Ring(X + 46, Y + 33, 8, 1.1), X),
        .. Enumerable.Range(0, 7).SelectMany(i => Mirrored(Star(X + 40 + (i * 7.6), Y - 64 + (Math.Pow(i - 4, 2) * .7), 1.9, .7), X)),
        .. Mirrored(Line(At(Geometry.Parse("M2,-29 C6,-46 16,-58 30,-62"), X, Y), 1.2), X),
        .. Enumerable.Range(1, 8).SelectMany(i => Mirrored(Line(Barb(i / 8d), .7), X)),
    ]);

    private static readonly IBrush Halo = Pigment.Radial(("#90FFF3C4", 0), ("#40B8FFD9", .45), ("#0080D0FF", 1));
    private static readonly IBrush Iris = Pigment.Radial(("#FFFFF9DC", 0), ("#FFFFB75E", .55), ("#FFB2478C", 1));
    private static readonly IBrush Fur = Pigment.Vertical(0, 1, ("#FFFFFBE8", 0), ("#FFE9C98F", .6), ("#FF8E6FA8", 1));
    private static readonly IBrush UpperWing = Pigment.Vertical(1, 0, ("#F6FFF1BF", 0), ("#F09AE6CF", .5), ("#F0566BD0", 1));
    private static readonly IBrush LowerWing = Pigment.Vertical(0, 1, ("#F0FFE9A8", 0), ("#E88FE0C8", .45), ("#E84C6FC4", 1));
    private static readonly IBrush Night = Pigment.Solid("#FF1B1740");

    public MothFigure()
    {
        Width = X * 2;
        Height = 200;
        CacheMode = new BitmapCache();
    }

    public override void Render(DrawingContext context)
    {
        context.DrawEllipse(Halo, null, new Point(X, Y), 112, 100);
        foreach (var wing in Mirrored(Lower, X))
            context.DrawGeometry(LowerWing, null, wing);
        foreach (var wing in Mirrored(Upper, X))
            context.DrawGeometry(UpperWing, null, wing);
        foreach (var side in new[] { -1, 1 })
        {
            Spot(context, new Point(X + (66 * side), Y - 46), 11);
            Spot(context, new Point(X + (46 * side), Y + 33), 8);
        }

        context.DrawEllipse(Fur, null, new Point(X, Y + 14), 6, 25);
        var stripe = new Pen(Pigment.Solid("#5A7A4F8F"), .9);
        for (var i = 0; i < 5; i++)
            context.DrawGeometry(null, stripe, Path($"M{X - 5},{Y + 10 + (i * 5)} q5,2.4 10,0"));
        // The ruff is a star with many soft points.
        context.DrawGeometry(Fur, null, Star(X, Y - 12, 12.5, 9, 16));
        context.DrawEllipse(Fur, null, new Point(X, Y - 25), 6.4, 5.8);
        foreach (var side in new[] { -1, 1 })
        {
            context.DrawEllipse(Night, null, new Point(X + (3.1 * side), Y - 25.5), 2.1, 2.5);
            context.DrawEllipse(Brushes.White, null, new Point(X + (3.1 * side) - .6, Y - 26.4), .7, .7);
        }
    }

    private static void Spot(DrawingContext context, Point at, double radius)
    {
        context.DrawEllipse(Night, null, at, radius, radius);
        context.DrawEllipse(Iris, null, at, radius * .62, radius * .62);
        context.DrawEllipse(Brushes.White, null, at - new Vector(radius * .18, radius * .2), radius * .14, radius * .14);
    }

    private static IEnumerable<Geometry> Vein(string data) => Mirrored(Line(At(Geometry.Parse(data), X, Y), .7), X);

    private static Geometry Barb(double along)
    {
        var (x, y) = (2 + (28 * along * along) + (6 * along * (1 - along)), -29 - (33 * along) - (14 * along * (1 - along)));
        return At(Path($"M{x - 4},{y - 4.5} L{x},{y} L{x + 5},{y + 2.5}"), X, Y);
    }
}
