using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using MonacoLabs.Presto.Text;
using static PrestoGallery.Showcase.Cards.Ornament;

namespace PrestoGallery.Showcase.Scenes;

/// <summary>The inner walls of <see cref="ThroughTheLetters.Word"/>, cut through a thick sheet and drawn in perspective for the viewer of <see cref="WindowCamera"/>.</summary>
internal sealed class CutOut : Control
{
    /// <summary>The thickness of the sheet.</summary>
    public const double Thickness = 60;

    /// <summary>The horizontal shift of the scene behind the walls, from −1 to 1.</summary>
    public static readonly StyledProperty<double> ShiftXProperty = AvaloniaProperty.Register<CutOut, double>(nameof(ShiftX));

    /// <summary>The vertical shift of the scene behind the walls, from −1 to 1.</summary>
    public static readonly StyledProperty<double> ShiftYProperty = AvaloniaProperty.Register<CutOut, double>(nameof(ShiftY));

    // Wide enough to part the paper from the pale sky along the edges that show no wall.
    private const double Bevel = 3;

    private const double RearShade = .55;

    // Keeps the lit edge at 4.5:1 or more against the sheet, which the lit wall tone alone is not.
    private const double EdgeShade = .8;

    private static readonly Color s_lit = Color.Parse("#D25A36"), s_dark = Color.Parse("#240B09");
    private static readonly Vector s_light = Vector.Normalize(new(-.8, -.6));
    private static readonly Face[] s_faces = [.. Faces(ThroughTheLetters.Word)];

    static CutOut() => AffectsRender<CutOut>(ShiftXProperty, ShiftYProperty);

    public double ShiftX { get => GetValue(ShiftXProperty); set => SetValue(ShiftXProperty, value); }

    public double ShiftY { get => GetValue(ShiftYProperty); set => SetValue(ShiftYProperty, value); }

    public override void Render(DrawingContext context)
    {
        var viewer = new Rect(Bounds.Size).Center - (WindowCamera.Reach * new Vector(ShiftX, ShiftY));
        var scale = WindowCamera.Scale(Thickness);
        foreach (var face in s_faces)
        {
            if (Vector.Dot(viewer - face.From, face.Normal) <= 0)
                continue;
            var front = face.From + ((face.To - face.From) / 2);
            var fill = new ImmutableLinearGradientBrush(face.Fill, 1, null, null, GradientSpreadMethod.Pad,
                new RelativePoint(front, RelativeUnit.Absolute), new RelativePoint(Rear(front), RelativeUnit.Absolute));
            context.DrawGeometry(fill, null, Polygon([face.From, face.To, Rear(face.To), Rear(face.From)]));
        }
        foreach (var face in s_faces)
            context.DrawLine(face.Edge, face.From, face.To);

        Point Rear(Point front) => viewer + ((front - viewer) * scale);
    }

    // A run of the outline ends where its direction has turned by more than a curve may without a visible facet.
    internal static IEnumerable<Face> Faces(Geometry cut)
    {
        // Empty where the renderer cannot read outlines, which GlyphPoints.Sample throws for.
        if (cut.Bounds.Width == 0)
            yield break;
        const double step = .5;
        var points = GlyphPoints.Sample(cut, step, GlyphSampling.Edge);
        for (int first = 0, next; first < points.Count; first = next)
        {
            // The jump to the next contour is longer than a step.
            for (next = first + 1; next < points.Count && Point.Distance(points[next - 1], points[next]) < 2 * step; next++)
                ;
            for (var start = first; start < next;)
            {
                var along = Direction(start);
                var end = start + 1;
                while (end < next && Vector.Dot(along, Direction(end)) > .998)
                    end++;
                // Contours run clockwise around the opening and the other way around a counter, so it is always on the right.
                var normal = new Vector(-along.Y, along.X);
                // On a curve the next face overlaps this one, so that no land shows through the seam.
                var overlap = Vector.Dot(along, Direction(end)) > .95 ? 4 : 0;
                var tone = Tone(normal);
                yield return new Face(points[start], At(end) + (along * overlap), normal,
                    new ImmutablePen(new ImmutableSolidColorBrush(Shade(tone, EdgeShade)), 2 * Bevel, lineCap: PenLineCap.Round),
                    [new ImmutableGradientStop(0, tone), new ImmutableGradientStop(1, Shade(tone, RearShade))]);
                start = end;
            }

            Point At(int i) => points[i < next ? i : i - next + first];
            Vector Direction(int i) => Vector.Normalize(At(i + 1) - At(i));
        }
    }

    private static Color Tone(Vector normal)
    {
        var light = (1 + Vector.Dot(normal, s_light)) / 2;
        return Color.FromRgb(Mix(s_dark.R, s_lit.R), Mix(s_dark.G, s_lit.G), Mix(s_dark.B, s_lit.B));

        byte Mix(byte dark, byte lit) => (byte)(dark + ((lit - dark) * light));
    }

    private static Color Shade(Color tone, double share) =>
        Color.FromRgb((byte)(tone.R * share), (byte)(tone.G * share), (byte)(tone.B * share));

    internal sealed record Face(Point From, Point To, Vector Normal, ImmutablePen Edge, ImmutableGradientStop[] Fill);
}
