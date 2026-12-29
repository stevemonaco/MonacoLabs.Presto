using System.Buffers;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Skia;
using MonacoLabs.Presto.Compositor;
using SkiaSharp;

namespace MonacoLabs.Presto.Rendering.Skia;

/// <summary>
/// Draws lines as one triangle strip whose outer vertices fade to transparent over a device pixel, since Skia does not antialias vertices.
/// </summary>
internal static class SkiaStroke
{
    // A turn above this is rounded rather than mitered, in steps no larger than it.
    private const double ArcStep = Math.PI / 8;

    [ThreadStatic] private static List<Section>? s_sections;
    [ThreadStatic] private static List<SKPoint>? s_positions;
    [ThreadStatic] private static List<SKColor>? s_colors;

    // A cut across a line: the core has the color, and the edges are transparent.
    private readonly record struct Section(SKPoint LeftEdge, SKPoint LeftCore, SKPoint RightCore, SKPoint RightEdge, SKColor Color);

    public static void Draw(SKCanvas canvas, ReadOnlySpan<ScenePoint> points, ReadOnlySpan<SceneLine> lines, double opacity, SKPaint paint)
    {
        var matrix = canvas.TotalMatrix;
        var scale = Math.Sqrt(Math.Abs(((double)matrix.ScaleX * matrix.ScaleY) - ((double)matrix.SkewX * matrix.SkewY)));
        if (scale == 0)
            return;
        var sections = s_sections ??= [];
        var positions = s_positions ??= [];
        var colors = s_colors ??= [];
        positions.Clear();
        colors.Clear();
        foreach (ref readonly var line in lines)
        {
            sections.Clear();
            AddSections(sections, points.Slice(line.Start, line.Count), line.Color, opacity, 0.5 / scale);
            AddStrip(CollectionsMarshal.AsSpan(sections), positions, colors);
        }
        if (positions.Count == 0)
            return;

        // SkiaSharp takes whole arrays only, so what is left of the pooled ones repeats the last vertex, which draws nothing.
        var count = positions.Count;
        var pooledPositions = ArrayPool<SKPoint>.Shared.Rent(count);
        var pooledColors = ArrayPool<SKColor>.Shared.Rent(count);
        positions.CopyTo(pooledPositions);
        colors.CopyTo(pooledColors);
        pooledPositions.AsSpan(count).Fill(positions[^1]);
        pooledColors.AsSpan(count).Fill(colors[^1]);
        using (var vertices = SKVertices.CreateCopy(SKVertexMode.TriangleStrip, pooledPositions, pooledColors))
            canvas.DrawVertices(vertices, SKBlendMode.Dst, paint);
        ArrayPool<SKPoint>.Shared.Return(pooledPositions);
        ArrayPool<SKColor>.Shared.Return(pooledColors);
    }

    private static void AddSections(List<Section> sections, ReadOnlySpan<ScenePoint> points, Color color, double opacity, double halfPixel)
    {
        var (angle, length) = (0d, 0d);
        for (int i = 0, next; i < points.Length; i = next)
        {
            var point = points[i];
            next = i + 1;
            while (next < points.Length && points[next].Position == point.Position)
                next++;
            var (first, last) = (i == 0, next == points.Length);
            if (first && last)
                return;

            var (from, before) = (angle, length);
            if (!last)
            {
                Vector ahead = points[next].Position - point.Position;
                (angle, length) = (Math.Atan2(ahead.Y, ahead.X), ahead.Length);
            }

            var across = Across(angle);
            var along = new Vector(across.Y, -across.X);
            var inset = Math.Min(halfPixel, length / 2);
            if (first)
            {
                Add(point with { Position = point.Position - (along * halfPixel), Opacity = 0 }, across, across);
                Add(point with { Position = point.Position + (along * inset) }, across, across);
            }
            else if (last)
            {
                Add(point with { Position = point.Position - (along * inset) }, across, across);
                Add(point with { Position = point.Position + (along * halfPixel), Opacity = 0 }, across, across);
                return;
            }
            else
            {
                var turn = Math.IEEERemainder(angle - from, Math.Tau);
                var steps = (int)(Math.Abs(turn) / ArcStep);
                var miter = 1 / Math.Cos(turn / 2);
                var middle = Across(from + (turn / 2));
                var reach = Math.Min(before, length) / Edge(point.Width);
                var inner = middle * Math.Min(miter, Math.Sqrt(1 + (reach * reach)));
                for (var step = 0; step <= steps; step++)
                {
                    var outer = steps == 0 ? middle * miter : Across(from + (turn * step / steps));
                    var (left, right) = turn > 0 ? (inner, outer) : (outer, inner);
                    Add(point, left, right);
                }
            }

            // Only the part thinner than a pixel fades for its width, so the line is cut where that part starts.
            var (width, change) = (point.Width, points[next].Width - point.Width);
            var thin = ((2 * halfPixel) - width) / change;
            if (thin is > 0 and < 1)
                Add(new(point.Position + (along * length * thin), 2 * halfPixel, point.Opacity + ((points[next].Opacity - point.Opacity) * thin)), across, across);
        }

        double Edge(double width) => Math.Max(width / 2, halfPixel) + halfPixel;

        void Add(ScenePoint cut, Vector left, Vector right)
        {
            // Below a pixel the line keeps that width and fades instead.
            var half = Math.Max(cut.Width, 0) / 2;
            var core = Math.Max(half - halfPixel, 0);
            var edge = Edge(cut.Width);
            var alpha = color.A * Math.Clamp(cut.Opacity, 0, 1) * opacity * Math.Min(half / halfPixel, 1);
            sections.Add(new(
                (cut.Position + (left * edge)).ToSKPoint(), (cut.Position + (left * core)).ToSKPoint(),
                (cut.Position - (right * core)).ToSKPoint(), (cut.Position - (right * edge)).ToSKPoint(),
                color.ToSKColor().WithAlpha((byte)Math.Round(alpha))));
        }

        static Vector Across(double angle) => new(-Math.Sin(angle), Math.Cos(angle));
    }

    private static void AddStrip(ReadOnlySpan<Section> sections, List<SKPoint> positions, List<SKColor> colors)
    {
        if (sections.IsEmpty)
            return;
        if (positions.Count > 0)
        {
            Add(positions[^1], default);
            Add(sections[0].LeftEdge, default);
        }
        foreach (ref readonly var section in sections)
        {
            Add(section.LeftEdge, section.Color.WithAlpha(0));
            Add(section.LeftCore, section.Color);
        }
        for (var i = sections.Length - 1; i >= 0; i--)
        {
            Add(sections[i].LeftCore, sections[i].Color);
            Add(sections[i].RightCore, sections[i].Color);
        }
        foreach (ref readonly var section in sections)
        {
            Add(section.RightCore, section.Color);
            Add(section.RightEdge, section.Color.WithAlpha(0));
        }

        void Add(SKPoint position, SKColor color)
        {
            positions.Add(position);
            colors.Add(color);
        }
    }
}
