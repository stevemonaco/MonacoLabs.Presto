using Avalonia;
using Avalonia.Media;
using MonacoLabs.Presto;

namespace PrestoGallery.Showcase.Cards;

/// <summary>The line-art vocabulary the foil cards are drawn from, all as filled outlines so a <c>Shine</c> can paint them.</summary>
internal static class Ornament
{
    /// <summary>A spade about 150 tall, centered on the origin.</summary>
    public const string Spade = "M0,-78 C10,-46 72,-18 72,26 C72,58 34,68 13,42 C14,60 22,72 38,80 L-38,80 C-22,72 -14,60 -13,42 C-34,68 -72,58 -72,26 C-72,-18 -10,-46 0,-78 Z";

    public static FontFamily Serif { get; } = new("avares://PrestoGallery/Assets/Fonts/PlayfairDisplay#Playfair Display");

    public static Geometry Line(Geometry geometry, double width) =>
        geometry.GetWidenedGeometry(new Pen(Brushes.Black, width, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round));

    public static Geometry Line(FormattableString data, double width) => Line(Path(data), width);

    public static Geometry Path(FormattableString data) => Geometry.Parse(FormattableString.Invariant(data));

    public static Geometry At(Geometry geometry, double x, double y, double scaleX = 1, double? scaleY = null, double turn = 0) =>
        Moved(geometry, Matrix.CreateScale(scaleX, scaleY ?? scaleX) * Matrix.CreateRotation(turn * Math.PI / 180) * Matrix.CreateTranslation(x, y));

    public static GeometryGroup Merge(params IEnumerable<Geometry> parts) => new() { FillRule = FillRule.NonZero, Children = [.. parts] };

    /// <summary><paramref name="geometry"/> and its mirror image across the vertical through <paramref name="x"/>.</summary>
    public static IEnumerable<Geometry> Mirrored(Geometry geometry, double x) => [geometry, Moved(geometry, new(-1, 0, 0, 1, 2 * x, 0))];

    /// <summary><paramref name="geometry"/> and its half turn about <paramref name="center"/>, as a playing card repeats its index.</summary>
    public static IEnumerable<Geometry> Twice(Geometry geometry, Point center) => [geometry, Moved(geometry, new(-1, 0, 0, -1, 2 * center.X, 2 * center.Y))];

    public static Geometry Circle(double x, double y, double radius) => new EllipseGeometry(new Rect(x - radius, y - radius, radius * 2, radius * 2));

    public static Geometry Ring(double x, double y, double radius, double width) => Line(Circle(x, y, radius), width);

    public static Geometry Frame(Size card, double inset, double radius, double width) =>
        Line(new RectangleGeometry(new Rect(card).Deflate(inset), radius, radius), width);

    public static Geometry Star(double x, double y, double outer, double inner, int points = 4, double turn = 0) =>
        Polygon(Enumerable.Range(0, points * 2).Select(i => Polar(x, y, i % 2 == 0 ? outer : inner, turn + (i * 180d / points))));

    /// <summary>A ring of engraved lines, each a wave around the circle a little out of step with the one before.</summary>
    public static Geometry Rosette(double x, double y, double radius, double wave, int lobes, int lines, double width) =>
        Merge(Enumerable.Range(0, lines).Select(line => Line(Polygon(Enumerable.Range(0, 240).Select(i =>
            Polar(x, y, radius + (wave * Math.Cos((lobes * i * 2 * Math.PI / 240) + (line * 2 * Math.PI / lines))), i * 1.5))), width)));

    /// <summary>Sun rays, a straight one and a flame in turn.</summary>
    public static Geometry Rays(double x, double y, double from, double to, int count) =>
        Merge(Enumerable.Range(0, count).Select(i => At(
            i % 2 == 0
                ? Path($"M-4.2,{-from} L0,{-to} L4.2,{-from} Z")
                : Path($"M-4,{-from} C-9,{-from - 10} 3,{-from - 14} -2,{-to + 8} C5,{-from - 18} -2,{-from - 12} 4,{-from} Z"),
            x, y, turn: i * 360d / count)));

    /// <summary>Text in the cards' serif, with its line box at the given corner, or centered on <paramref name="x"/>.</summary>
    public static Geometry Text(string text, double x, double y, double size, bool center = false)
    {
        var outline = PrestoAvalonia.TextOutline(text, new Typeface(Serif, weight: FontWeight.Bold), size);
        return At(outline, center ? x - outline.Bounds.Center.X : x, y);
    }

    public static Geometry Polygon(IEnumerable<Point> points)
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        var started = false;
        foreach (var point in points)
        {
            if (started)
                context.LineTo(point);
            else
                context.BeginFigure(point, true);
            started = true;
        }
        context.EndFigure(true);
        return geometry;
    }

    public static Point Polar(double x, double y, double radius, double degrees) =>
        new(x + (radius * Math.Sin(degrees * Math.PI / 180)), y - (radius * Math.Cos(degrees * Math.PI / 180)));

    public static Geometry Moved(Geometry geometry, Matrix matrix)
    {
        var moved = geometry.Clone();
        moved.Transform = new MatrixTransform((geometry.Transform?.Value ?? Matrix.Identity) * matrix);
        return moved;
    }
}
