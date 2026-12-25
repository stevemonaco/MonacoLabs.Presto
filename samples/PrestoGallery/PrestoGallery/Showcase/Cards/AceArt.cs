using Avalonia;
using Avalonia.Media;
using static PrestoGallery.Showcase.Cards.Ornament;

namespace PrestoGallery.Showcase.Cards;

/// <summary>An ace of spades in midnight enamel, engraved with a rosette and inked in gold.</summary>
public sealed class AceArt : CardArt
{
    private static readonly Point Center = new(130, 182);
    private static readonly Geometry Body = At(Geometry.Parse(Spade), 130, 182, 1.02);

    /// <summary>The engraved rings around the spade.</summary>
    public static Geometry Engraving { get; } = Merge(
        Rosette(130, 182, 96, 9, 18, 5, .7),
        Rosette(130, 182, 112, 5, 30, 3, .55));

    /// <summary>Everything printed in metal: frame, indices, corner fans and the spade's filigree.</summary>
    public static Geometry Ink { get; } = Merge(
    [
        Frame(Face, 9, 10, 1.7),
        Frame(Face, 13.5, 7, .6),
        .. Twice(Text("A", 20, 11, 34), Center),
        .. Twice(At(Geometry.Parse(Spade), 32.5, 68, .145), Center),
        .. Twice(Merge(Fan(246.5, 13.5)), Center),
        .. Twice(Sprig(), Center),
        Line(Body, 2.4),
        Line(At(Geometry.Parse(Spade), 130, 181, .9), .7),
        Star(130, 186, 17, 4.2, 8),
        Star(130, 186, 10, 4, 8, 22.5),
        Ring(130, 186, 22, .8),
        Ring(130, 186, 25, .5),
        .. Enumerable.Range(0, 24).Select(i => At(Circle(0, -28.6, i % 2 == 0 ? 1.15 : .7), 130, 186, turn: i * 15)),
        .. Mirrored(Line($"M130,150 C126,138 112,136 108,146 C105,154 114,159 117,152", 1.1), 130),
        .. Mirrored(Line($"M104,178 C88,170 76,180 78,194 C80,206 95,206 94,196 C93,190 86,190 86,195", 1.1), 130),
        .. Mirrored(Line($"M105,203 C98,214 84,216 76,208", .9), 130),
        .. Mirrored(Line($"M124,224 C123,238 117,249 106,256", .8), 130),
        .. Mirrored(Circle(81, 220, 1.5), 130),
        Star(130, 131, 6.5, 1.5),
        Star(130, 242, 6, 1.4),
        Line($"M130,110 L130,121", .9),
    ]);

    protected override void Draw(DrawingContext context, Rect face)
    {
        context.FillRectangle(Pigment.Vertical(0, 1, ("#0D1B33", 0), ("#071021", .55), ("#0A1830", 1)), face);
        Glow(context, Center, 190, ("#FF1D4B78", 0), ("#90153A61", .4), ("#000A1830", 1));
        context.DrawGeometry(Pigment.Solid("#22BFD8FF"), null, Engraving);
        context.DrawEllipse(null, new Pen(Pigment.Solid("#30BFD8FF"), .6), Center, 82, 82);
        // A soft shadow lifts the spade off the engraving.
        for (var i = 5; i > 0; i--)
            context.DrawGeometry(null, new Pen(Pigment.Solid("#1A000000"), i * 4), Body);
        context.DrawGeometry(Pigment.Vertical(0, 1, ("#164E63", 0), ("#0B2438", .5), ("#050D18", 1)), null, Body);
        using (context.PushGeometryClip(Body))
            Glow(context, new Point(130, 186), 70, ("#903BC7C4", 0), ("#201C6E86", .6), ("#00000000", 1));
    }

    // Quarter rings around a top right corner, crossed by spokes.
    private static IEnumerable<Geometry> Fan(double x, double y)
    {
        for (var i = 0; i < 6; i++)
        {
            var radius = 9 + (i * 6.5);
            yield return Line($"M{x - radius},{y} A{radius},{radius} 0 0 0 {x},{y + radius}", i % 2 == 0 ? 1 : .5);
        }
        for (var i = 1; i < 6; i++)
        {
            var (sin, cos) = Math.SinCos(i * Math.PI / 12);
            yield return Line($"M{x - (9 * cos)},{y + (9 * sin)} L{x - (41.5 * cos)},{y + (41.5 * sin)}", .5);
            yield return Circle(x - (46 * cos), y + (46 * sin), 1.1);
        }
    }

    private static GeometryGroup Sprig() => Merge(
    [
        .. Mirrored(Line($"M130,40 C120,28 104,28 98,36 C94,43 103,47 105,40", .9), 130),
        .. Mirrored(Line($"M122,33 C112,22 92,20 82,28", .6), 130),
        Star(130, 30, 7, 1.8),
        Circle(130, 45, 1.6),
        .. Mirrored(Circle(79, 29.5, 1.4), 130),
    ]);
}
