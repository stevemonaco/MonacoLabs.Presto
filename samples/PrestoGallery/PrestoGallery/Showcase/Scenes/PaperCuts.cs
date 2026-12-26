using Avalonia;
using Avalonia.Media;
using MonacoLabs.Presto;
using static PrestoGallery.Showcase.Cards.Ornament;

namespace PrestoGallery.Showcase.Scenes;

/// <summary>The sheets of <see cref="ShadowBox"/>, drawn from fixed seeds at 840 by 400: a cave mouth cut out of each, smaller the farther back, with land across its foot.</summary>
public static class PaperCuts
{
    private const double Right = 840, Floor = 400;

    private static readonly Geometry s_leaf = Geometry.Parse("M0,0 C.3,-.22 .3,-.66 0,-1 C-.3,-.66 -.3,-.22 0,0 Z");

    /// <summary>The frame, larger than its window, so that only the shadow of its edge shows inside.</summary>
    public static Geometry Mat { get; } = Less(new RectangleGeometry(new Rect(-60, -60, Right + 120, Floor + 120)), new RectangleGeometry(new Rect(0, 0, Right, Floor)));

    public static Geometry Fern { get; } = Cut(Mouth(3, 420, 388, 198), Land(318, 336, 354, 364, 366, 358, 340, 316),
        Sprig(90, 396, 250, 9, 26), Sprig(10, 350, 210, 9, 46), Sprig(190, 397, 150, 8, 12), Sprig(752, 396, 270, 9, -24), Sprig(832, 340, 200, 9, -50), Sprig(650, 397, 140, 8, -10));

    public static Geometry Thicket { get; } = Cut(Mouth(8, 424, 326, 170), Land(264, 280, 306, 330, 336, 324, 298, 270),
        Sprig(262, 352, 92, 6, 16), Sprig(306, 356, 70, 6, -8), Sprig(590, 352, 96, 6, -16), Sprig(548, 356, 66, 6, 8));

    public static Geometry Ridge { get; } = Cut(Mouth(12, 430, 264, 142), Land(214, 232, 262, 292, 300, 284, 252, 232),
        Tree(226, 264, 60), Tree(252, 274, 82), Tree(281, 282, 54), Tree(612, 284, 66), Tree(640, 278, 88), Tree(664, 270, 56));

    public static Geometry Vale { get; } = Cut(Mouth(21, 436, 206, 114), Land(236, 240, 252, 262, 238, 206, 214, 236),
        Tree(470, 248, 34), Tree(486, 244, 46), Tree(501, 240, 30));

    public static Geometry Moon { get; } = Circle(546, 178, 48);

    private static Geometry Cut(Geometry mouth, params Geometry[] added) =>
        added.Aggregate(Less(new RectangleGeometry(new Rect(0, 0, Right, Floor)), mouth), Joined);

    private static Geometry Less(Geometry whole, Geometry hole) => new CombinedGeometry(GeometryCombineMode.Exclude, whole, hole);

    private static Geometry Joined(Geometry one, Geometry other) => new CombinedGeometry(GeometryCombineMode.Union, one, other);

    private static Geometry Mouth(int seed, double x, double radiusX, double radiusY)
    {
        const int count = 14;
        var random = Utils.CreateSeededRandom(seed);
        return Curve([.. Enumerable.Range(0, count).Select(i =>
        {
            var (angle, reach) = (i * 2 * Math.PI / count, random(.93, 1.07, 2));
            // Between an ellipse and a rectangle, so the mouth fills its sheet.
            return (x + (radiusX * reach * Squared(Math.Cos(angle))), 232 + (radiusY * reach * Squared(Math.Sin(angle))));
        })], closed: true);

        static double Squared(double part) => Math.Sign(part) * Math.Pow(Math.Abs(part), .7);
    }

    private static Geometry Land(params double[] heights) =>
        Curve([.. heights.Select((y, i) => (i * Right / (heights.Length - 1), y))], closed: false);

    private static Geometry Curve((double X, double Y)[] points, bool closed)
    {
        var (shape, bezier) = (new StreamGeometry(), MotionPath.Through(points, closed: closed).BezierPoints);
        using var context = shape.Open();
        context.BeginFigure(At(0), true);
        for (var i = 1; i < bezier.Count; i += 3)
            context.CubicBezierTo(At(i), At(i + 1), At(i + 2));
        if (!closed)
        {
            context.LineTo(new Point(points[^1].X, Floor));
            context.LineTo(new Point(points[0].X, Floor));
        }
        context.EndFigure(true);
        return shape;

        Point At(int i) => new(bezier[i].X, bezier[i].Y);
    }

    private static Geometry Tree(double x, double y, double tall) =>
        Joined(At(s_leaf, x, y - (tall * .14), tall * .95, tall), new RectangleGeometry(new Rect(x - 1.5, y - (tall * .3), 3, tall * .5)));

    private static Geometry Sprig(double x, double y, double length, int pairs, double turn)
    {
        var bend = turn * .35;
        var sprig = Joined(Line($"M0,0 Q0,{-length / 2} {bend},{-length}", 3), At(s_leaf, bend, -length, length * .16, turn: 8 * Math.Sign(turn)));
        for (var i = 1; i <= pairs; i++)
        {
            var along = i / (pairs + 1d);
            var size = length * .3 * (1 - (.55 * along));
            foreach (var side in (int[])[-1, 1])
                sprig = Joined(sprig, At(s_leaf, bend * along * along, -length * along, size * .8, size, side * (58 - (22 * along))));
        }
        return At(sprig, x, y, turn: turn);
    }
}
