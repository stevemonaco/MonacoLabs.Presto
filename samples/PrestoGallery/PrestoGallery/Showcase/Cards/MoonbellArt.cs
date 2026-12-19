using Avalonia;
using Avalonia.Media;
using static PrestoGallery.Showcase.Cards.Ornament;

namespace PrestoGallery.Showcase.Cards;

/// <summary>A full moon over lily of the valley, in the flower's ivory and greens; <see cref="MorphoFigure"/> flies across it.</summary>
public sealed class MoonbellArt : CardArt
{
    private const string Bell = "M-1.2,0 C-6,1 -8,6 -7.4,10.5 C-7.2,12.6 -9,13.6 -9.8,14.8 C-7,15.4 -5.4,13.8 -4,14.8 C-2.6,16 -1.2,14.6 0,15.4 C1.2,14.6 2.6,16 4,14.8 C5.4,13.8 7,15.4 9.8,14.8 C9,13.6 7.2,12.6 7.4,10.5 C8,6 6,1 1.2,0 Z";

    private static readonly Point Moon = new(130, 122);

    // Each spray arches out of the leaves, its bells growing from the tip back to the stem's foot.
    private static readonly Spray[] Sprays =
    [
        new(new(112, 316), new(100, 262), new(72, 222), new(27, 226), 6),
        new(new(148, 316), new(158, 258), new(190, 216), new(234, 224), 6),
        new(new(128, 318), new(120, 284), new(106, 262), new(84, 262), 3),
        new(new(136, 318), new(144, 280), new(160, 258), new(184, 262), 3),
    ];

    private static readonly Geometry[] Leaves =
    [
        Geometry.Parse("M126,330 C84,318 38,292 20,246 C64,252 112,284 134,330 Z"),
        Geometry.Parse("M134,330 C176,318 222,292 240,246 C196,252 148,284 126,330 Z"),
        Geometry.Parse("M110,332 C76,330 34,320 14,296 C50,290 96,304 122,332 Z"),
        Geometry.Parse("M150,332 C184,330 226,320 246,296 C210,290 164,304 138,332 Z"),
    ];

    /// <summary>Everything in pearl: frame, title, stems, and the rims of the bells and the moon.</summary>
    public static Geometry Ink { get; } = Merge(
    [
        Frame(Face, 8, 11, 1.6),
        Frame(Face, 12, 8, .5),
        .. Mirrored(Corner(), 130),
        Ring(130, 122, 76, 1.2),
        .. Sprays.Select(spray => Line(spray.Stem, 1)),
        .. Sprays.SelectMany(spray => spray.Bells()).SelectMany(bell => new[] { Line(bell.Stalk, .7), Line(At(Geometry.Parse(Bell), bell.Place.X, bell.Place.Y, bell.Size, turn: bell.Lean), .55) }),
        Text("Moonbell Morpho", 130, 327, 16, center: true),
        .. Mirrored(Star(44, 338, 4, 1.1), 130),
    ]);

    /// <summary>The engraved halo of the moon, which takes the colored foil.</summary>
    public static Geometry Halo { get; } = Merge(
    [
        Rosette(130, 122, 85, 6, 24, 6, .7),
        Rosette(130, 122, 98, 4, 36, 3, .55),
        .. Enumerable.Range(0, 24).Select(i => At(Star(0, -108, i % 2 == 0 ? 3.4 : 2, .7), 130, 122, turn: i * 15)),
    ]);

    protected override void Draw(DrawingContext context, Rect face)
    {
        context.FillRectangle(Pigment.Vertical(0, 1, ("#0C1F3A", 0), ("#163F57", .34), ("#2F6F69", .6), ("#1B4A40", .78), ("#0A241F", 1)), face);
        Sky(context, 41, 130, new Rect(0, 0, 260, 220), at => Point.Distance(at, Moon) > 80);
        Glow(context, Moon, 150, ("#A0F4F6DF", .5), ("#50BFE6D8", .64), ("#006FB7B0", 1));
        Glow(context, Moon, 75, ("#FFFFFEF4", 0), ("#FFF8F6E2", .62), ("#FFDDE6D6", 1));
        Seas(context);

        for (var i = Leaves.Length - 1; i >= 0; i--)
        {
            context.DrawGeometry(Pigment.Vertical(0, 1, i < 2 ? [("#8CC98A", 0), ("#3F8C5C", .5), ("#17493A", 1)] : [("#4F9B6C", 0), ("#1E5C46", .6), ("#0D3229", 1)]), null, Leaves[i]);
        }
        Veins(context);

        foreach (var spray in Sprays)
        {
            context.DrawGeometry(null, new Pen(Pigment.Solid("#A9D88F"), 2.2, lineCap: PenLineCap.Round), spray.Stem);
            foreach (var bell in spray.Bells())
            {
                context.DrawGeometry(null, new Pen(Pigment.Solid("#A9D88F"), 1.2), bell.Stalk);
                using var placed = context.PushTransform(Matrix.CreateScale(bell.Size, bell.Size) * Matrix.CreateRotation(bell.Lean * Math.PI / 180) * Matrix.CreateTranslation(bell.Place.X, bell.Place.Y));
                context.DrawGeometry(Pigment.Vertical(0, 1, ("#E3F0CF", 0), ("#FFFFFF", .42), ("#F3F5E4", .8), ("#CFE3CF", 1)), null, Geometry.Parse(Bell));
                context.DrawGeometry(null, new Pen(Pigment.Solid("#50779C80"), .7), Geometry.Parse("M-2.6,3 C-4.4,6 -4.2,9 -3.8,12 M2.8,3 C4.4,6 4.2,9 3.8,12"));
            }
        }
        context.FillRectangle(Pigment.Vertical(0, 1, ("#000A241F", 0), ("#E0081D1A", .45), ("#F0061613", 1)), new Rect(0, 308, 260, 56));
    }

    private static void Seas(DrawingContext context)
    {
        using var clip = context.PushGeometryClip(Circle(130, 122, 75));
        foreach (var (x, y, rx, ry, shade) in new[]
        {
            (104d, 92d, 25d, 18d, "#5C9FB5A8"), (134d, 80d, 20d, 13d, "#5493AEA2"), (160d, 100d, 17d, 20d, "#549AB09E"),
            (92d, 124d, 16d, 25d, "#4C93AEA2"), (148d, 146d, 24d, 14d, "#509FB5A8"), (116d, 164d, 14d, 9d, "#4893AEA2"),
        })
        {
            context.DrawEllipse(Pigment.Radial((shade, 0), (shade, .55), ("#00A9BDB0", 1)), null, new Point(x, y), rx * 1.25, ry * 1.25);
        }
        // A young crater with its rays, low on the disc.
        Glow(context, new Point(140, 178), 17, ("#B0FFFFFF", 0), ("#40FFFFFF", .4), ("#00FFFFFF", 1));

    }

    private static void Veins(DrawingContext context)
    {
        using var clip = context.PushGeometryClip(Merge(Leaves[0], Leaves[1]));
        var pen = new Pen(Pigment.Solid("#48DDF5C4"), .6);
        for (var i = 0; i < 5; i++)
        {
            var spread = i * 6;
            context.DrawGeometry(null, pen, Path($"M130,328 C{98 - spread},{300 + spread} {58 - spread},{276 + spread} {24 + (i * 2)},{248 + (i * 3)}"));
            context.DrawGeometry(null, pen, Path($"M130,328 C{162 + spread},{300 + spread} {202 + spread},{276 + spread} {236 - (i * 2)},{248 + (i * 3)}"));
        }
    }

    // A sprig of three leaves and a bud, curling out of the top left corner.
    private static GeometryGroup Corner() => Merge(
    [
        Line($"M19,58 C19,34 34,19 58,19", .8),
        .. new[] { (24d, 40d, -58d), (31d, 30d, -45d), (41d, 23d, -30d) }.Select(leaf => At(Geometry.Parse("M0,0 C4,-4 5,-9 0,-14 C-5,-9 -4,-4 0,0 Z"), leaf.Item1, leaf.Item2, .62, turn: leaf.Item3 + 100)),
        Circle(60, 19, 1.5),
        Circle(19, 60, 1.5),
    ]);

    /// <summary>One flowering stem: a cubic from its foot to its tip with bells hanging along its outer part.</summary>
    private sealed record Spray(Point Foot, Point Rise, Point Arch, Point Tip, int Count)
    {
        public Geometry Stem { get; } = Path($"M{Foot.X},{Foot.Y} C{Rise.X},{Rise.Y} {Arch.X},{Arch.Y} {Tip.X},{Tip.Y}");

        public IEnumerable<(Geometry Stalk, Point Place, double Size, double Lean)> Bells()
        {
            var side = Math.Sign(Tip.X - Foot.X);
            for (var i = 0; i < Count; i++)
            {
                var along = 1 - (i * .7 / Math.Max(Count - 1, 1));
                var (at, size) = (PointAt(along), .62 + (i * .5 / Count));
                var place = at + new Vector(side * (2 + (i * .8)), 5 + (i * .9));
                yield return (Path($"M{at.X},{at.Y} Q{place.X},{at.Y + 1} {place.X},{place.Y}"), place, size, -side * (4 + (i * 1.5)));
            }
        }

        private Point PointAt(double t)
        {
            var u = 1 - t;
            return (Foot * (u * u * u)) + (Vector)(Rise * (3 * u * u * t)) + (Vector)(Arch * (3 * u * t * t)) + (Vector)(Tip * (t * t * t));
        }
    }
}
