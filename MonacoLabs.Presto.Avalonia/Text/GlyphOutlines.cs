using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using MonacoLabs.Presto.Rendering;

namespace MonacoLabs.Presto.Text;

/// <summary>Shapes text and reads its outline through the render backend.</summary>
internal static class GlyphOutlines
{
    /// <summary>
    /// The outline of <paramref name="text"/> shaped as a <see cref="TextLayout"/> shapes it, with its origin at the top left
    /// of the first line box. Missing glyphs and glyphs of color or bitmap fonts add nothing.
    /// </summary>
    internal static OutlineSegment[] Path(string text, Typeface typeface, double fontSize, double letterSpacing = 0, FontFeatureCollection? fontFeatures = null,
        FlowDirection flowDirection = FlowDirection.LeftToRight)
    {
        using var layout = new TextLayout(text, typeface, fontSize, null, letterSpacing: letterSpacing, fontFeatures: fontFeatures, flowDirection: flowDirection);
        return Path(layout, 0, text.Length);
    }

    /// <summary>
    /// The outline of the glyphs <paramref name="layout"/> shaped for the text from <paramref name="start"/>, in the layout's
    /// coordinates; empty when the backend cannot read outlines.
    /// </summary>
    internal static OutlineSegment[] Path(TextLayout layout, int start, int length)
    {
        // Text has no geometry to select a backend by, so an empty one asks which platform builds them.
        var backend = RenderBackends.For(new StreamGeometry());
        return backend.Supports(RenderFeature.Outlines) ? backend.ReadOutline(layout, start, length) : [];
    }

    /// <summary><see cref="Path(string, Typeface, double, double, FontFeatureCollection, FlowDirection)"/> in <paramref name="block"/>'s font, size, letter spacing and font features.</summary>
    internal static OutlineSegment[] Path(string text, TextBlock block) =>
        Path(text, new Typeface(block.FontFamily, block.FontStyle, block.FontWeight, block.FontStretch, block.FontVariations), block.FontSize, block.LetterSpacing, block.FontFeatures);

    /// <summary><see cref="Path(string, Typeface, double, double, FontFeatureCollection, FlowDirection)"/> as a geometry with the font's nonzero fill rule, curves kept.</summary>
    internal static Geometry Geometry(string text, Typeface typeface, double fontSize, double letterSpacing = 0, FontFeatureCollection? fontFeatures = null) =>
        Geometry(Path(text, typeface, fontSize, letterSpacing, fontFeatures));

    internal static Geometry Geometry(OutlineSegment[] outline)
    {
        var geometry = new StreamGeometry();
        if (outline.Length == 0)
            return geometry;
        using var context = geometry.Open();
        context.SetFillRule(FillRule.NonZero);
        var (open, start, last) = (false, Vector2.Zero, Vector2.Zero);
        foreach (var (verb, p, weight) in outline)
        {
            switch (verb)
            {
                case OutlineVerb.Move:
                    if (open)
                        context.EndFigure(false);
                    context.BeginFigure(At(p[0]), true);
                    (open, start) = (true, p[0]);
                    break;
                case OutlineVerb.Line:
                    context.LineTo(At(p[1]));
                    break;
                case OutlineVerb.Quad:
                    context.QuadraticBezierTo(At(p[1]), At(p[2]));
                    break;
                case OutlineVerb.Conic:
                    AddConic(context, p, weight);
                    break;
                case OutlineVerb.Cubic:
                    context.CubicBezierTo(At(p[1]), At(p[2]), At(p[3]));
                    break;
                case OutlineVerb.Close:
                    // The closing edge is a line of its own, as in SVG path data written from the outline.
                    if (last != start)
                        context.LineTo(At(start));
                    context.EndFigure(true);
                    open = false;
                    break;
            }
            if (p.Length > 0)
                last = p[^1];
        }
        if (open)
            context.EndFigure(false);
        return geometry;
    }

    // Avalonia draws no conics: halves it, up to 32 pieces, until each is within 1/1024 DIP of a quadratic. A halving quarters the error.
    private static void AddConic(StreamGeometryContext context, Vector2[] p, float weight)
    {
        var error = ((p[0] - 2 * p[1] + p[2]) * ((weight - 1) / (4 * (1 + weight)))).Length();
        var halvings = 0;
        for (; halvings < 5 && error > 1 / 1024f; halvings++)
            error /= 4;
        Split(p[0], p[1], p[2], weight, halvings);

        void Split(Vector2 from, Vector2 control, Vector2 to, float w, int left)
        {
            if (left == 0)
            {
                context.QuadraticBezierTo(At(control), At(to));
                return;
            }
            var (first, second) = ((from + w * control) / (1 + w), (w * control + to) / (1 + w));
            var (middle, half) = ((first + second) / 2, MathF.Sqrt((1 + w) / 2));
            Split(from, first, middle, half, left - 1);
            Split(middle, second, to, half, left - 1);
        }
    }

    private static Point At(Vector2 point) => new(point.X, point.Y);
}
