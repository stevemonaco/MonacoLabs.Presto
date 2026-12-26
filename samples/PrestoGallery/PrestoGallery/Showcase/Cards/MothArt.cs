using Avalonia;
using Avalonia.Media;
using static PrestoGallery.Showcase.Cards.Ornament;

namespace PrestoGallery.Showcase.Cards;

/// <summary>The dusk meadow the lumen moth's card is printed on; <see cref="MothFigure"/> floats over it.</summary>
public sealed class MothArt : CardArt
{
    /// <summary>The card's metal lines: frame, rules and the lanterns on them.</summary>
    public static Geometry Ink { get; } = Merge(
    [
        Frame(Face, 7, 12, 1.8),
        Line($"M18,49 L112,49 M148,49 L242,49", .7),
        Star(130, 49, 6, 1.6),
        .. Mirrored(Star(117, 49, 3, .9), 130),
        Line($"M18,262 L242,262", .7),
        .. Mirrored(Circle(18, 262, 1.8), 130),
    ]);

    protected override void Draw(DrawingContext context, Rect face)
    {
        context.FillRectangle(Pigment.Vertical(0, 1, ("#0A1038", 0), ("#1F2A78", .3), ("#3F6FA8", .52), ("#8ED1B8", .68), ("#173B4A", .72), ("#081420", 1)), face);
        Sky(context, 17, 210, new Rect(0, 0, 260, 190), at => Point.Distance(at, new Point(212, 84)) > 22);
        Aurora(context, "M-10,120 C50,70 90,150 150,92 S250,96 280,50", "#5078F5C8", 30);
        Aurora(context, "M-10,150 C60,112 110,176 170,126 S260,120 280,92", "#408FA8FF", 22);
        Glow(context, new Point(212, 84), 52, ("#B0F4FBFF", .3), ("#4096D8FF", .5), ("#0096D8FF", 1));
        Glow(context, new Point(212, 84), 16, ("#FFFFFFFF", 0), ("#FFDDEBFF", 1));
        foreach (var (x, y, r) in new[] { (207d, 80d, 3d), (217d, 88d, 4.2), (213d, 75d, 1.8), (205d, 91d, 2.2) })
            context.DrawEllipse(Pigment.Solid("#389AB6E8"), null, new Point(x, y), r, r);

        context.DrawGeometry(Pigment.Solid("#2E6C7E"), null, Geometry.Parse("M-5,236 C40,196 84,214 128,206 S220,186 265,214 L265,300 L-5,300 Z"));
        Firs(context, 5, 224, 15, "#1F5263");
        context.DrawGeometry(Pigment.Solid("#164050"), null, Geometry.Parse("M-5,252 C50,226 100,246 150,232 S232,226 265,240 L265,320 L-5,320 Z"));
        Firs(context, 9, 244, 22, "#0E2E3D");
        context.DrawGeometry(Pigment.Solid("#0A2130"), null, Geometry.Parse("M-5,264 C70,248 150,262 265,250 L265,364 L-5,364 Z"));
        Reeds(context);

        // The lower third is printed darker for the text.
        context.FillRectangle(Pigment.Vertical(0, 1, ("#00081420", 0), ("#E0081420", .14), ("#F2060E18", 1)), new Rect(0, 246, 260, 118));
    }

    private static void Aurora(DrawingContext context, string path, string color, double width)
    {
        var (line, tint) = (Geometry.Parse(path), Color.Parse(color));
        var brush = new SolidColorBrush(Color.FromArgb((byte)(tint.A / 3), tint.R, tint.G, tint.B));
        for (var i = 4; i > 0; i--)
            context.DrawGeometry(null, new Pen(brush, width * i / 4, lineCap: PenLineCap.Round), line);
    }

    private static void Firs(DrawingContext context, int seed, double ground, double height, string color)
    {
        var (random, brush) = (new Random(seed), Pigment.Solid(color));
        for (var x = -4d; x < 264; x += 7 + (random.NextDouble() * 9))
        {
            var (tall, foot) = (height * (.6 + (random.NextDouble() * .7)), ground + (random.NextDouble() * 8) + (6 * Math.Sin(x / 40)));
            for (var tier = 0; tier < 3; tier++)
            {
                var (top, half) = (foot - tall + (tier * tall * .26), tall * (.13 + (tier * .07)));
                context.DrawGeometry(brush, null, Polygon([new(x, top), new(x + half, top + (tall * .42)), new(x - half, top + (tall * .42))]));
            }
            context.FillRectangle(brush, new Rect(x - 1, foot - 4, 2, 12));
        }
    }

    private static void Reeds(DrawingContext context)
    {
        var (random, pen) = (new Random(3), new Pen(Pigment.Solid("#113A4A"), 1.1));
        for (var i = 0; i < 46; i++)
        {
            var (x, lean, tall) = (random.NextDouble() * 260, (random.NextDouble() - .5) * 14, 12 + (random.NextDouble() * 20));
            context.DrawGeometry(null, pen, Path($"M{x},272 Q{x},{272 - (tall / 2)} {x + lean},{272 - tall}"));
            if (i % 5 == 0)
                Glow(context, new Point(x + lean, 272 - tall), 5, ("#FFF6FFC9", .1), ("#70C8FF9E", .35), ("#0080FFB0", 1));
        }
    }
}
