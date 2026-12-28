using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using MonacoLabs.Presto.Shapes;
using MonacoLabs.Presto.Text;
using MonacoLabs.Presto.Values;
using Path = Avalonia.Controls.Shapes.Path;

namespace MonacoLabs.Presto;

public static partial class PrestoAvalonia
{
    /// <summary>
    /// Puts <paramref name="shape"/> into the stroke dash state that reveals only the
    /// contour between <paramref name="start"/> and <paramref name="end"/> (both 0-1), and returns it ready to animate
    /// through its "Draw" property (<c>["Draw"] = "0 1"</c>).
    /// </summary>
    public static Shape CreateDrawable(Shape shape, double start = 0, double end = 0)
    {
        EnsureInitialized();
        DrawAccessor.Apply(shape, start, end);
        return shape;
    }

    /// <summary>
    /// The "X", "Y" and "Rotate" tweens that ride <paramref name="path"/>'s contour,
    /// with <paramref name="offset"/> (0-1) shifting where along it the animation starts — clamping at the two ends when it
    /// is 0, wrapping around otherwise — and <paramref name="autoRotate"/> degrees added to the tangent angle.
    /// </summary>
    /// <remarks>
    /// The values are points of the path's own geometry, with no coordinate conversion: the animated control has to sit in
    /// the same container as <paramref name="path"/>, at that container's origin.
    /// </remarks>
    public static (TweenParams X, TweenParams Y, TweenParams Rotate) CreateMotionPath(Shape path, double offset = 0, double autoRotate = 0)
    {
        EnsureInitialized();
        var geometry = path.RenderedGeometry ?? throw new ArgumentException($"{path.GetType()} has no geometry to follow.", nameof(path));
        var length = geometry.ContourLength;
        var distance = MotionPath.OffsetDistance(length, offset);
        return (
            new TweenParams { From = 0, To = length, Modifier = p => geometry.TryGetPointAtDistance(distance(p), out var point) ? point.X : 0 },
            new TweenParams { From = 0, To = length, Modifier = p => geometry.TryGetPointAtDistance(distance(p), out var point) ? point.Y : 0 },
            new TweenParams
            {
                From = 0,
                To = length,
                Modifier = p => geometry.TryGetPointAndTangentAtDistance(distance(p), out _, out var tangent)
                    ? Math.Atan2(tangent.Y, tangent.X) * 180 / Math.PI + autoRotate
                    : 0,
            });
    }

    /// <summary>
    /// The "X", "Y" and "Rotate" tweens that ride a <see cref="MotionPath"/> through <paramref name="points"/>, with the
    /// <paramref name="offset"/> and <paramref name="autoRotate"/> of <see cref="CreateMotionPath(Shape, double, double)"/>.
    /// </summary>
    /// <remarks>The animated control has to sit at the origin of the container the points are in.</remarks>
    public static (TweenParams X, TweenParams Y, TweenParams Rotate) CreateMotionPath(
        IReadOnlyList<Point> points, double curviness = 1, bool closed = false, double offset = 0, double autoRotate = 0)
    {
        EnsureInitialized();
        return MotionPath.Through(ToTuples(points), curviness, closed).Tweens(offset, autoRotate);
    }

    /// <summary>The geometry of the <see cref="MotionPath"/> through <paramref name="points"/>, for drawing its track.</summary>
    public static StreamGeometry MotionPathGeometry(IReadOnlyList<Point> points, double curviness = 1, bool closed = false)
    {
        var bezier = MotionPath.Through(ToTuples(points), curviness, closed).BezierPoints;
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        context.BeginFigure(new Point(bezier[0].X, bezier[0].Y), false);
        for (var i = 1; i < bezier.Count; i += 3)
        {
            context.CubicBezierTo(
                new Point(bezier[i].X, bezier[i].Y), new Point(bezier[i + 1].X, bezier[i + 1].Y), new Point(bezier[i + 2].X, bezier[i + 2].Y));
        }

        context.EndFigure(closed);
        return geometry;
    }

    private static (double X, double Y)[] ToTuples(IReadOnlyList<Point> points)
    {
        var tuples = new (double X, double Y)[points.Count];
        for (var i = 0; i < tuples.Length; i++)
            tuples[i] = (points[i].X, points[i].Y);
        return tuples;
    }

    /// <summary>
    /// The from/to pair that morphs the target's <see cref="Geometry"/> <c>Data</c> property
    /// (<see cref="Path.Data"/>, <see cref="PathIcon.Data"/>) into <paramref name="destination"/>, by resampling both
    /// contours at <paramref name="precision"/> points per unit of the longer one and interpolating the two point by point.
    /// When either geometry has several figures, its contours are paired outer with outer and hole with hole and each pair is
    /// morphed as a closed figure, filled even-odd.
    /// </summary>
    /// <remarks>
    /// The morph chains off the tween it follows, so one added to a timeline, or a later keyframe, starts from the shape the
    /// previous one ended on rather than from the target's own data. Both geometries are read in their own coordinates, so the
    /// path must not stretch its data. A <c>Polyline</c>'s or <c>Polygon</c>'s <c>Points</c> is a list of points rather than
    /// a <see cref="Geometry"/> and cannot be morphed; use a <see cref="Path"/>.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="precision"/> is zero or negative. anime.js reads that as its raw-attribute morph, which needs the
    /// source path string an Avalonia <see cref="Geometry"/> does not carry.
    /// </exception>
    public static ChainedFunctionValue MorphTo(Geometry destination, double precision = GeometryCodec.DefaultPrecision)
    {
        EnsureInitialized();
        if (precision <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(precision),
                precision,
                "MorphTo resamples both contours, so it needs a positive precision. Upstream's precision: 0 morphs the raw points attribute instead, which has no Avalonia equivalent.");
        }

        return (target, _, _, previous) =>
        {
            // Upstream writes prevTween._value back to the element before sampling it; here that value parses into the geometry to sample.
            var source = previous?.ChainedValue is string data ? Geometry.Parse(data) : Presto.Get(target, "Data") as Geometry;
            if (source == null)
                throw new ArgumentException($"Can't morph a {target.GetType()}. MorphTo animates a Geometry Data property.", nameof(target));
            if (ContourMorph.Of(source, destination, precision) is { } contours)
                return TweenValue.FromTo(contours.From, contours.To);
            var points = GeometryCodec.PointCount(Math.Max(source.ContourLength, destination.ContourLength), precision);
            return TweenValue.FromTo(GeometryCodec.Sample(source, points), GeometryCodec.Sample(destination, points));
        };
    }

    /// <summary>
    /// The number of points <see cref="MorphTo"/> resamples both <paramref name="from"/> and <paramref name="to"/> at: when
    /// either has several figures, the total over its contour pairs.
    /// </summary>
    public static int MorphPointCount(Geometry from, Geometry to, double precision = GeometryCodec.DefaultPrecision) =>
        ContourMorph.Of(from, to, precision)?.Points ?? GeometryCodec.PointCount(Math.Max(from.ContourLength, to.ContourLength), precision);

    /// <summary>
    /// Takes <paramref name="textBlock"/>'s text apart into the per-line, per-word and
    /// per-character controls <paramref name="parameters"/> asks for, and keeps them in step with the block's width.
    /// </summary>
    public static TextSplitter SplitText(TextBlock textBlock, SplitTextParams? parameters = null)
    {
        EnsureInitialized();
        return new TextSplitter(textBlock, parameters ?? new SplitTextParams());
    }

    /// <summary>
    /// The outline of <paramref name="block"/>'s character at <paramref name="index"/> (counting the characters a character
    /// split makes pieces of), in the coordinates of that character's piece, with the font's nonzero fill rule.
    /// </summary>
    /// <remarks>
    /// Empty for a character with no outline, such as an emoji or a glyph of another color or bitmap font, and when the
    /// renderer cannot read outlines. The outline is unhinted, so it differs slightly from the block's own rendering at small sizes.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not the index of one of the block's characters.</exception>
    public static Geometry GlyphOutline(TextBlock block, int index)
    {
        EnsureInitialized();
        var text = TextSplitter.Of(block)?.Text ?? block.Text ?? "";
        var grapheme = TextSplitter.CharsOf(text).ElementAtOrDefault(index) ?? throw new ArgumentOutOfRangeException(nameof(index), index, "The block has no character at that index.");
        return GlyphOutlines.Geometry(GlyphOutlines.Path(grapheme, block));
    }

    /// <summary>
    /// The outline of <paramref name="text"/> shaped with <paramref name="typeface"/> at <paramref name="fontSize"/> and with <paramref name="fontFeatures"/>, with its
    /// origin at the top left of the first line box and the font's nonzero fill rule; empty where a character has no outline.
    /// </summary>
    public static Geometry TextOutline(string text, Typeface typeface, double fontSize, FontFeatureCollection? fontFeatures = null)
    {
        EnsureInitialized();
        return GlyphOutlines.Geometry(text, typeface, fontSize, fontFeatures: fontFeatures);
    }
}
