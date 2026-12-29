using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using static PrestoGallery.Showcase.Cards.Ornament;

namespace PrestoGallery.Showcase.Cards;

/// <summary>The ram's head and horns, on a layer of their own in front of the zodiac ring.</summary>
public sealed class RamFigure : Control
{
    private const int Steps = 90;
    private const int Ridges = 20;

    private static readonly Point Coil = new(181, 174);
    private static readonly Geometry Horn = Polygon([.. Enumerable.Range(0, Steps + 1).Select(i => Edge(i / (double)Steps, 1)), .. Enumerable.Range(0, Steps + 1).Reverse().Select(i => Edge(i / (double)Steps, -1))]);
    private static readonly Geometry HalfFace = Geometry.Parse("M130,146 C142,145 152,151 154,163 C156,177 150,192 147,206 C145,218 147,230 142,239 C139,245 134,247 130,247 Z");
    private static readonly Geometry Ear = Geometry.Parse("M152,172 C162,168 178,174 187,187 C174,194 158,190 151,181 Z");

    // The fleece: forehead tuft, cheeks and the ruff under the chin, each a small coil.
    private static readonly (double X, double Y, double Size)[] Fleece =
    [
        (130, 142, 10), (144, 146, 8.5), (155, 154, 7),
        (158, 204, 7.5), (170, 216, 8), (157, 220, 9.5), (168, 234, 9.5), (155, 239, 10.5), (143, 252, 10.5), (130, 259, 11),
    ];

    /// <summary>The copper lines: horn edges and ridges, the face and every coil of fleece.</summary>
    public static Geometry Ink { get; } = Merge(
    [
        .. Mirrored(Merge(
        [
            Line(Horn, 1.5),
            .. Enumerable.Range(1, Ridges).Select(i => Ridge(Math.Pow(i / (Ridges + 1d), .86))),
            Line(Ear, .9),
            Line($"M158,180 C166,178 174,181 180,186", .6),
            Line($"M130,146 C142,145 152,151 154,163 C156,177 150,192 147,206 C145,218 147,230 142,239 C139,245 134,247 130,247", 1.1),
            Line($"M134,176 C138,172 146,171 150,174 C147,180 139,181 134,176 Z", .9),
            Line($"M133,166 C140,162 148,162 153,166", 1.2),
            Line($"M137,190 C135,204 136,216 139,226", .6),
            Line($"M132,229 C136,226 141,227 142,231 C139,235 134,234 132,229 Z", .8),
            Line($"M130,236 C134,241 138,241 142,238", .8),
            .. Fleece.Select(curl => Line(Curl(curl.X, curl.Y, curl.Size), .9)),
        ]), 130),
        Star(130, 187, 8, 1.9),
        Line($"M130,152 L130,176 M130,198 L130,222", .6),
        Circle(130, 226, 1.1),
    ]);

    public RamFigure()
    {
        Width = CardArt.Face.Width;
        Height = CardArt.Face.Height;
        CacheMode = new BitmapCache();
    }

    public override void Render(DrawingContext context)
    {
        var (wool, eye) = (Pigment.Radial(("#FFFFF0D8", 0), ("#FFE2B48C", .6), ("#FF97533C", 1)), Pigment.Solid("#FFFFC25A"));
        using (context.PushTransform(Matrix.CreateTranslation(0, 5)))
        {
            foreach (var horn in Mirrored(Horn, 130))
                context.DrawGeometry(null, new Pen(Pigment.Solid("#50120206"), 8), horn);
        }
        foreach (var ear in Mirrored(Ear, 130))
            context.DrawGeometry(Pigment.Vertical(0, 1, ("#FFB8694A", 0), ("#FF5E2420", 1)), null, ear);
        foreach (var horn in Mirrored(Horn, 130))
            context.DrawGeometry(Pigment.Vertical(0, 1, ("#FFF0C389", 0), ("#FFB4693A", .45), ("#FF5A2418", 1)), null, horn);
        for (var i = 3; i < Fleece.Length; i++)
            Puff(context, wool, Fleece[i]);
        foreach (var side in Mirrored(HalfFace, 130))
            context.DrawGeometry(Pigment.Vertical(0, 1, ("#FF8C4434", 0), ("#FF5A2320", .5), ("#FF2E0F12", 1)), null, side);
        for (var i = 2; i >= 0; i--)
            Puff(context, wool, Fleece[i]);
        foreach (var lid in Mirrored(Geometry.Parse("M134,176 C138,172 146,171 150,174 C147,180 139,181 134,176 Z"), 130))
            context.DrawGeometry(eye, null, lid);
        foreach (var side in new[] { -1, 1 })
            context.FillRectangle(Pigment.Solid("#FF1A0608"), new Rect(130 + (12.5 * side) - 3, 174.8, 6, 1.9));
    }

    private static void Puff(DrawingContext context, IBrush wool, (double X, double Y, double Size) curl)
    {
        context.DrawEllipse(wool, null, new Point(curl.X, curl.Y), curl.Size, curl.Size);
        if (curl.X != 130)
            context.DrawEllipse(wool, null, new Point(260 - curl.X, curl.Y), curl.Size, curl.Size);
    }

    private static Geometry Curl(double x, double y, double size) =>
        At(Geometry.Parse("M9.4,-2 C9,5 4,9.4 -1,9.4 C-6.6,9.4 -9.4,5 -9.4,0 C-9.4,-5.4 -5,-8 -.6,-7.6 C4.4,-7.2 6.4,-3 5.4,1 C4.6,4.4 .8,5.6 -2,4 C-4.4,2.4 -3.8,-1.4 -1,-1.8"), x, y, size / 10);

    // The horn leaves the brow, sweeps up and out, then coils down past the cheek, thinning to a point.
    private static (Point At, Vector Out, double Half) Spine(double along)
    {
        var angle = (-153 + (along * 560)) * Math.PI / 180;
        var radius = (46 * Math.Pow(1 - along, .72)) + (3 * along);
        var outward = new Vector(Math.Cos(angle), Math.Sin(angle));
        return (Coil + (outward * radius), outward, (12.5 * Math.Pow(1 - along, .8)) + .6);
    }

    private static Point Edge(double along, int side)
    {
        var (at, outward, half) = Spine(along);
        return at + (outward * half * side);
    }

    private static Geometry Ridge(double along)
    {
        var (from, to) = (Edge(along, -1), Edge(along, 1));
        var bow = Spine(Math.Min(along + .022, 1)).At;
        return Line($"M{from.X},{from.Y} Q{bow.X},{bow.Y} {to.X},{to.Y}", .75);
    }
}
