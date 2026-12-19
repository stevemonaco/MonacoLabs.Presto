using Avalonia;
using Avalonia.Media;
using static PrestoGallery.Showcase.Cards.Ornament;

namespace PrestoGallery.Showcase.Cards;

/// <summary>An invented arcana: a black sun over still water, gilded rays and the moon's phases above it.</summary>
public sealed class EclipseArt : CardArt
{
    private const string Arch = "M22,318 L22,118 C22,62 70,24 130,24 C190,24 238,62 238,118 L238,318 Z";
    private const string Ridge = "M22,256 L30,252 L64,236 L82,246 L104,230 L122,243 L130,239 L138,243 L158,229 L176,246 L198,234 L230,252 L238,256";

    private static readonly Point Sun = new(130, 158);

    private static readonly Point[] Constellation =
        [new(38, 112), new(54, 96), new(50, 128), new(70, 120), new(206, 100), new(222, 118), new(210, 138), new(190, 124)];

    /// <summary>Everything gilded: the arch, the rays, the phases, the water lines and the lettering.</summary>
    public static Geometry Ink { get; } = Merge(
    [
        Frame(Face, 8, 11, 1.5),
        Line(Geometry.Parse(Arch), 1.5),
        Line($"M26.5,313.5 L26.5,119 C26.5,66 73,28.5 130,28.5 C187,28.5 233.5,66 233.5,119 L233.5,313.5 Z", .6),
        Rays(130, 158, 52, 84, 32),
        Ring(130, 158, 47.5, 2.2),
        Ring(130, 158, 43.5, .5),
        .. Phases(),
        .. Mirrored(Star(25, 25, 8, 2), 130),
        .. Mirrored(Line($"M37,21 C46,18 54,20 60,26 M21,37 C18,46 19,55 24,62", .9), 130),
        .. Constellation.Select((star, i) => Star(star.X, star.Y, i % 3 == 0 ? 4.2 : 3, .9)),
        Line($"M38,112 L54,96 L70,120 L50,128 Z M206,100 L222,118 L210,138 L190,124 Z", .35),
        .. Enumerable.Range(0, 7).SelectMany(i => Mirrored(Ripple(i), 130)),
        Line(Geometry.Parse(Ridge), .9),
        Text("THE ECLIPSE", 130, 321, 17, center: true),
        .. Mirrored(Star(46, 334, 4.5, 1.2), 130),
    ]);

    /// <summary>The corona, engraved between the rays, and the sky's larger stars, which take the colored foil.</summary>
    public static Geometry Corona { get; } = Merge(
    [
        Rosette(130, 158, 68, 14, 16, 8, .9),
        Rosette(130, 158, 92, 4, 40, 3, .6),
        .. Enumerable.Range(0, 16).Select(i => Star(130 + (Math.Sin(i * 2.4) * (84 + (i % 4 * 5))), 146 - (Math.Cos(i * 2.4) * (84 + (i % 3 * 6))), 3.6, .9)),
    ]);

    protected override void Draw(DrawingContext context, Rect face)
    {
        context.FillRectangle(Pigment.Vertical(0, 1, ("#1B0F26", 0), ("#120A1C", 1)), face);
        using (context.PushGeometryClip(Geometry.Parse(Arch)))
        {
            context.FillRectangle(Pigment.Vertical(0, 1, ("#0B0718", 0), ("#2A1240", .4), ("#7A2E4B", .62), ("#D9733F", .708), ("#1A0D2C", .71), ("#0A0614", 1)), face);
            Sky(context, 22, 170, new Rect(22, 24, 216, 190));
            Glow(context, Sun, 120, ("#FFFFE2A8", .36), ("#B0F59A4A", .5), ("#40B23A5C", .74), ("#00301040", 1));
            context.DrawGeometry(Pigment.Vertical(0, 1, ("#3A1838", 0), ("#140A22", 1)), null, Geometry.Parse(Ridge + " L238,262 L22,262 Z"));
            // The sun's reflection, broken by the water.
            for (var i = 0; i < 9; i++)
            {
                var width = 38 - (i * 2.8);
                context.FillRectangle(new SolidColorBrush(Color.FromArgb((byte)(130 - (i * 12)), 0xFF, 0xB8, 0x6A)), new Rect(130 - (width / 2) + (i % 2 == 0 ? 2 : -2), 265 + (i * 5.2), width, 1.5));
            }
        }
        Glow(context, Sun, 47, ("#FF1C1226", 0), ("#FF0C0714", .8), ("#FF050309", 1));
        context.DrawGeometry(null, new Pen(Pigment.Solid("#38FFFFFF"), 1.2), Geometry.Parse("M98,134 A41,41 0 0 1 144,119"));
    }

    private static IEnumerable<Geometry> Phases()
    {
        for (var i = -3; i <= 3; i++)
        {
            var (x, y) = (130 + (i * 21.5), 47 + (i * i * 2.8));
            if (i == 0)
            {
                yield return Circle(x, y, 7);
                continue;
            }
            yield return Ring(x, y, 5.6, .7);
            // The nearer the middle, the fuller the moon.
            var bulge = (2 - Math.Abs(i)) * 3.6;
            yield return At(Path($"M0,-5.4 A5.4,5.4 0 0 1 0,5.4 C{-bulge},3.2 {-bulge},-3.2 0,-5.4 Z"), x, y, i < 0 ? 1 : -1, 1);
        }
    }

    private static Geometry Ripple(int row)
    {
        var (y, inner, length) = (266 + (row * 6.6), 28 - (row * 2.4), 70 - (row * 5));
        return Line($"M{130 - inner - length},{y} q{length / 8d},-2.2 {length / 4d},0 t{length / 4d},0 t{length / 4d},0 t{length / 4d},0", .6);
    }
}
