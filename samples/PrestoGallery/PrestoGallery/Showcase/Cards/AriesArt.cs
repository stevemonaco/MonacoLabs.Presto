using Avalonia;
using Avalonia.Media;
using static PrestoGallery.Showcase.Cards.Ornament;

namespace PrestoGallery.Showcase.Cards;

/// <summary>The Ram's sky: a zodiac ring in smoldering red over a bank of flame. <see cref="RamFigure"/> stands before it.</summary>
public sealed class AriesArt : CardArt
{
    private static readonly Point Center = new(130, 172);

    /// <summary>Everything in copper: frame, zodiac ring, the glyph, the constellation and the lettering.</summary>
    public static Geometry Ink { get; } = Merge(
    [
        Frame(Face, 8, 11, 1.6),
        Frame(Face, 12.5, 7, .5),
        .. Mirrored(Merge(Star(27, 27, 8, 1.9), Line($"M39,20 C50,18 60,22 66,30 M20,39 C18,50 22,60 30,66", .8), Circle(67, 31.5, 1.3), Circle(31.5, 67, 1.3)), 130),
        Line($"M130,63 C130,41 124,28 114,28 C105,28 102,38 108,44 M130,63 C130,41 136,28 146,28 C155,28 158,38 152,44", 3),
        Ring(130, 172, 108, 1.4),
        Ring(130, 172, 92, .8),
        Ring(130, 172, 89, .4),
        .. Enumerable.Range(0, 72).Select(i => At(Line($"M0,-92.5 L0,{(i % 6 == 0 ? -107.5 : -96)}", i % 6 == 0 ? .9 : .5), 130, 172, turn: i * 5)),
        // The Ram's own house, at the top of the ring, is the one that burns.
        .. Enumerable.Range(0, 12).Select(i => i == 0
            ? At(Star(0, -100, 6.4, 2.4, 6), 130, 172, turn: 15)
            : At(i % 3 == 0 ? Star(0, -100, 4.2, 1.2) : Circle(0, -100, 1.5), 130, 172, turn: (i * 30) + 15)),
        Line($"M86,106 L131,92 L158,99 L167,108", .6),
        Star(86, 106, 4.2, 1),
        Star(131, 92, 6.4, 1.5),
        Star(158, 99, 5.2, 1.3),
        Star(167, 108, 3.6, .9),
        Text("ARIES", 130, 297, 32, center: true),
        Text("the first fire", 130, 333, 11, center: true),
        .. Mirrored(Line($"M50,342 L88,342", .7), 130),
        .. Mirrored(Star(46, 342, 3.6, 1), 130),
    ]);

    /// <summary>The ring's engraving and the tongues of flame, which take the colored foil.</summary>
    public static Geometry Embers { get; } = Merge(
    [
        Rosette(130, 172, 100, 6, 24, 5, .6),
        .. Flames(17, 292, 34, 24, 236).Select(flame => Line(flame.Tip, 1.1)),
    ]);

    protected override void Draw(DrawingContext context, Rect face)
    {
        context.FillRectangle(Pigment.Vertical(0, 1, ("#1C0710", 0), ("#4A0F1A", .38), ("#7E1D1B", .66), ("#2A0A0E", 1)), face);
        Sky(context, 88, 120, new Rect(0, 0, 260, 150));
        Glow(context, Center, 165, ("#E0FF9A3D", 0), ("#A0D9431F", .34), ("#407E1220", .66), ("#002A0610", 1));
        context.DrawEllipse(Pigment.Solid("#30200408"), null, Center, 89, 89);

        foreach (var flame in Flames(5, 280, 62))
            context.DrawGeometry(Pigment.Vertical(0, 1, ("#00FF7A2A", 0), ("#A0D8401C", .45), ("#FF6A1414", 1)), null, flame.Body);
        foreach (var flame in Flames(17, 292, 34))
            context.DrawGeometry(Pigment.Vertical(0, 1, ("#40FFD070", 0), ("#D0F0702A", .4), ("#FF8A1C18", 1)), null, flame.Body);
        context.FillRectangle(Pigment.Vertical(0, 1, ("#00180508", 0), ("#E0180508", .3), ("#F8120306", 1)), new Rect(0, 280, 260, 84));

        var random = new Random(61);
        for (var i = 0; i < 46; i++)
        {
            var at = new Point(16 + (random.NextDouble() * 228), 150 + (random.NextDouble() * 140));
            Glow(context, at, 1.4 + (random.NextDouble() * 2.6), ("#FFFFF0C0", .1), ("#90FF9A3C", .4), ("#00FF5A20", 1));
        }
    }

    private static IEnumerable<(Geometry Body, Geometry Tip)> Flames(int seed, double foot, double height, double from = 0, double to = 260)
    {
        var random = new Random(seed);
        for (var x = 2d; x < 262; x += 15 + (random.NextDouble() * 9))
        {
            var (tall, sway) = (height * (.6 + (random.NextDouble() * .7)), (random.NextDouble() - .5) * 12);
            if (x < from || x > to)
                continue;
            var (low, mid) = (foot - (tall * .3), foot - (tall * .48));
            yield return (
                Path($"M{x - 11},{foot + 24} C{x - 15},{low} {x - 3 + sway},{mid} {x + sway},{foot - tall} C{x + 4 + sway},{mid} {x + 16},{low} {x + 11},{foot + 24} Z"),
                Path($"M{x - 8},{low} C{x - 7},{mid} {x - 2 + sway},{foot - (tall * .62)} {x + sway},{foot - tall} C{x + 3 + sway},{foot - (tall * .62)} {x + 9},{mid} {x + 8},{low}"));
        }
    }
}
