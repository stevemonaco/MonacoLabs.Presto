using System.Runtime.InteropServices;
using Avalonia;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// The line between two rectangles, flattened into points with the length up to each, so a position or a slice is taken by
/// distance along it. One instance is kept and rebuilt in place.
/// </summary>
internal sealed class ConnectorGeometry
{
    /// <summary>How far an elbow runs straight out of a side it cannot turn at once from.</summary>
    internal const double Stub = 20;

    internal const double CornerRadius = 12;

    private readonly List<Point> _points = [];
    private readonly List<double> _lengths = [];
    private readonly List<Point> _corners = [];
    private (Rect From, Rect To, ConnectorSide FromSide, ConnectorSide ToSide, ConnectorShape Shape, double Curvature)? _built;

    /// <summary>The polyline from one end to the other, without repeated points: a single point when the ends coincide, none before the first <see cref="Update"/>.</summary>
    public ReadOnlySpan<Point> Points => CollectionsMarshal.AsSpan(_points);

    public double Length => _lengths.Count == 0 ? 0 : _lengths[^1];

    /// <summary>Rebuilds the line unless nothing changed, and returns whether it did.</summary>
    /// <remarks>The curvature is how far a curve runs out of each side, as a fraction of the distance between the ends.</remarks>
    public bool Update(Rect from, Rect to, ConnectorSide fromSide, ConnectorSide toSide, ConnectorShape shape, double curvature)
    {
        var inputs = (from, to, fromSide, toSide, shape, curvature);
        if (_built == inputs)
            return false;
        _built = inputs;
        _points.Clear();
        _lengths.Clear();

        var facing = Facing(from, to);
        var leaving = fromSide == ConnectorSide.Auto ? facing : Outward(fromSide);
        var arriving = toSide == ConnectorSide.Auto ? -facing : Outward(toSide);
        var start = Anchor(from, leaving);
        var end = Anchor(to, arriving);
        switch (shape)
        {
            case ConnectorShape.Curve:
                Curve(start, leaving, end, arriving, double.IsFinite(curvature) ? curvature : 0);
                break;
            case ConnectorShape.Elbow:
                Route(start, leaving, end, arriving);
                Round();
                break;
            default:
                Add(start);
                Add(end);
                break;
        }
        return true;
    }

    /// <summary>The point <paramref name="distance"/> along the line, clamped to its ends.</summary>
    public Point At(double distance)
    {
        if (_points.Count < 2)
            return _points.Count == 0 ? default : _points[0];
        distance = Math.Clamp(distance, 0, Length);
        var next = Math.Clamp(After(distance), 1, _points.Count - 1);
        var from = _points[next - 1];
        var run = _lengths[next] - _lengths[next - 1];
        var direction = (_points[next] - from) / run;
        return from + (direction * (distance - _lengths[next - 1]));
    }

    /// <summary>Replaces <paramref name="into"/> with the part of the line between two distances along it, in either order, or with nothing when that part is empty.</summary>
    public void Slice(double start, double end, List<Point> into)
    {
        into.Clear();
        var low = Math.Clamp(Math.Min(start, end), 0, Length);
        var high = Math.Clamp(Math.Max(start, end), 0, Length);
        if (low >= high)
            return;
        into.Add(At(low));
        for (var i = After(low); _lengths[i] < high; i++)
            into.Add(_points[i]);
        into.Add(At(high));
    }

    // The first point further along than the distance, or one past the last.
    private int After(double distance)
    {
        var index = _lengths.BinarySearch(distance);
        return index < 0 ? ~index : index + 1;
    }

    // Both ends take the axis on which the rectangles are further apart, so they always leave towards each other.
    private static Vector Facing(Rect from, Rect to)
    {
        var apart = to.Center - from.Center;
        var gapX = Math.Abs(apart.X) - ((from.Width + to.Width) / 2);
        var gapY = Math.Abs(apart.Y) - ((from.Height + to.Height) / 2);
        return gapX >= gapY ? new Vector(apart.X < 0 ? -1 : 1, 0) : new Vector(0, apart.Y < 0 ? -1 : 1);
    }

    private static Vector Outward(ConnectorSide side) => side switch
    {
        ConnectorSide.Left => new Vector(-1, 0),
        ConnectorSide.Top => new Vector(0, -1),
        ConnectorSide.Right => new Vector(1, 0),
        _ => new Vector(0, 1),
    };

    private static Point Anchor(Rect rect, Vector outward) =>
        rect.Center + new Vector(outward.X * rect.Width / 2, outward.Y * rect.Height / 2);

    private void Curve(Point start, Vector leaving, Point end, Vector arriving, double curvature)
    {
        var reach = curvature * Point.Distance(start, end);
        var out1 = start + (leaving * reach);
        var out2 = end + (arriving * reach);
        var hull = Point.Distance(start, out1) + Point.Distance(out1, out2) + Point.Distance(out2, end);
        var steps = (int)Math.Clamp(Math.Ceiling(hull / 8), 1, 256);
        Add(start);
        for (var i = 1; i < steps; i++)
        {
            var t = i / (double)steps;
            var u = 1 - t;
            Add((start * (u * u * u)) + (out1 * (3 * u * u * t)) + (out2 * (3 * u * t * t)) + (end * (t * t * t)));
        }
        Add(end);
    }

    private void Route(Point start, Vector leaving, Point end, Vector arriving)
    {
        _corners.Clear();
        _corners.Add(start);
        var across = leaving.X != 0;
        var beyondStart = start + (leaving * Stub);
        var beyondEnd = end + (arriving * Stub);
        if (Vector.Dot(leaving, arriving) == 0)
        {
            var corner = Cross(start, end, across);
            if (Vector.Dot(corner - start, leaving) >= 0 && Vector.Dot(corner - end, arriving) >= 0)
            {
                _corners.Add(corner);
            }
            else
            {
                _corners.Add(beyondStart);
                _corners.Add(Cross(beyondEnd, beyondStart, across));
                _corners.Add(beyondEnd);
            }
        }
        else
        {
            var ahead = Vector.Dot(end - start, leaving);
            if (leaving == arriving || ahead >= 0)
            {
                var turn = start + (leaving * (leaving == arriving ? Math.Max(ahead, 0) + Stub : ahead / 2));
                _corners.Add(turn);
                _corners.Add(Cross(end, turn, across));
            }
            else
            {
                var middle = start + ((end - start) / 2);
                _corners.Add(beyondStart);
                _corners.Add(Cross(middle, beyondStart, across));
                _corners.Add(Cross(middle, beyondEnd, across));
                _corners.Add(beyondEnd);
            }
        }
        _corners.Add(end);
    }

    // The point on the row of one and in the column of the other; swapped for a line that starts out vertically.
    private static Point Cross(Point row, Point column, bool across) => across ? new Point(column.X, row.Y) : new Point(row.X, column.Y);

    private void Round()
    {
        for (var i = _corners.Count - 1; i > 0; i--)
        {
            if (Point.Distance(_corners[i], _corners[i - 1]) == 0)
                _corners.RemoveAt(i);
        }
        Add(_corners[0]);
        for (var i = 1; i < _corners.Count - 1; i++)
        {
            var corner = _corners[i];
            Vector before = corner - _corners[i - 1];
            Vector after = _corners[i + 1] - corner;
            var into = before / before.Length;
            var onward = after / after.Length;
            var fitted = Vector.Dot(into, onward) == 0 ? Math.Min(CornerRadius, Math.Min(before.Length, after.Length) / 2) : 0;
            var steps = (int)Math.Min(Math.Ceiling(2 * Math.Sqrt(fitted)), 64);
            var center = corner + ((onward - into) * fitted);
            for (var step = 0; step <= steps; step++)
            {
                var (sin, cos) = steps == 0 ? (0, 0) : Math.SinCos(step * Math.PI / 2 / steps);
                Add(center + (((into * sin) - (onward * cos)) * fitted));
            }
        }
        Add(_corners[^1]);
    }

    private void Add(Point point)
    {
        if (_points.Count == 0)
        {
            _lengths.Add(0);
        }
        else
        {
            var length = Length + Point.Distance(_points[^1], point);
            // A step too small to lengthen the line would leave a run of no length to divide by.
            if (length <= Length)
                return;
            _lengths.Add(length);
        }
        _points.Add(point);
    }
}
