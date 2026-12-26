using Avalonia;
using MonacoLabs.Presto.Controls;

namespace MonacoLabs.Presto.Tests;

public sealed class ConnectorGeometryTests
{
    private static readonly Rect s_left = new(0, 0, 100, 60);
    private static readonly Rect s_right = new(300, 200, 100, 60);

    public static MatrixTheoryData<ConnectorSide, ConnectorSide> Sides() => new(Enum.GetValues<ConnectorSide>(), Enum.GetValues<ConnectorSide>());

    public static MatrixTheoryData<ConnectorSide, ConnectorSide, ConnectorShape> SidesAndShapes() =>
        new(Enum.GetValues<ConnectorSide>(), Enum.GetValues<ConnectorSide>(), Enum.GetValues<ConnectorShape>());

    [Theory]
    [MemberData(nameof(SidesAndShapes))]
    public void EveryShapeRunsFromTheMiddleOfOneSideToTheMiddleOfTheOther(ConnectorSide from, ConnectorSide to, ConnectorShape shape)
    {
        var line = Build(s_left, s_right, from, to, shape);

        Assert.Equal(Middle(s_left, from == ConnectorSide.Auto ? ConnectorSide.Right : from), line.Points[0]);
        Assert.Equal(Middle(s_right, to == ConnectorSide.Auto ? ConnectorSide.Left : to), line.Points[^1]);
        AssertSound(line);
    }

    [Theory]
    [MemberData(nameof(SidesAndShapes))]
    public void NoArrangementOfTheEndsYieldsNaNOrThrows(ConnectorSide from, ConnectorSide to, ConnectorShape shape)
    {
        Rect[] ends = [s_left, s_right, new(50, 30, 100, 60), new(20, 10, 60, 40), new(110, 0, 100, 60), new(0, 70, 100, 60), new(50, 30, 0, 0), new(1e-200, 0, 100, 60)];
        var line = new ConnectorGeometry();

        foreach (var first in ends)
        {
            foreach (var second in ends)
            {
                foreach (var bend in (double[])[0, .5, -1, 1e6, double.NaN, double.PositiveInfinity])
                {
                    line.Update(first, second, from, to, shape, bend);
                    AssertSound(line);
                }
            }
        }
    }

    [Theory]
    [InlineData(300, 0, ConnectorSide.Right, ConnectorSide.Left)]
    [InlineData(-300, 0, ConnectorSide.Left, ConnectorSide.Right)]
    [InlineData(0, 300, ConnectorSide.Bottom, ConnectorSide.Top)]
    [InlineData(0, -300, ConnectorSide.Top, ConnectorSide.Bottom)]
    [InlineData(80, 100, ConnectorSide.Bottom, ConnectorSide.Top)]
    [InlineData(0, 0, ConnectorSide.Bottom, ConnectorSide.Top)]
    public void AnAutoSideFacesTheOtherControlAcrossTheWiderGap(double x, double y, ConnectorSide from, ConnectorSide to)
    {
        var other = s_left.Translate(new Vector(x, y));

        var line = Build(s_left, other, ConnectorSide.Auto, ConnectorSide.Auto, ConnectorShape.Straight);

        Assert.Equal(Middle(s_left, from), line.Points[0]);
        Assert.Equal(Middle(other, to), line.Points[^1]);
    }

    [Fact]
    public void ACurveLeavesAndArrivesSquareToItsSidesAndFlattensWithItsCurvature()
    {
        var line = Build(s_left, s_right, ConnectorSide.Right, ConnectorSide.Top, ConnectorShape.Curve);

        var (leaving, arriving) = Directions(line);
        Assert.InRange(leaving.X, .99, 1);
        Assert.InRange(arriving.Y, .99, 1);

        line.Update(s_left, s_right, ConnectorSide.Right, ConnectorSide.Top, ConnectorShape.Curve, 0);
        Assert.Equal(Point.Distance(line.Points[0], line.Points[^1]), line.Length, 6);
    }

    [Theory]
    [MemberData(nameof(Sides))]
    public void AnElbowRunsAlongTheAxesBetweenRoundedCorners(ConnectorSide from, ConnectorSide to)
    {
        var line = Build(s_left, s_right, from, to, ConnectorShape.Elbow);

        var (leaving, arriving) = Directions(line);
        AssertAlong(Outward(from == ConnectorSide.Auto ? ConnectorSide.Right : from), leaving);
        AssertAlong(-Outward(to == ConnectorSide.Auto ? ConnectorSide.Left : to), arriving);
        for (var i = 1; i < line.Points.Length; i++)
        {
            Vector run = line.Points[i] - line.Points[i - 1];
            Assert.True(run.X == 0 || run.Y == 0 || run.Length < ConnectorGeometry.CornerRadius / 2, $"a run of {run} is neither straight nor part of a corner");
        }
    }

    [Fact]
    public void AnElbowRunsTwentyDipsOutOfASideThatFacesAway()
    {
        var points = Build(s_left, s_right, ConnectorSide.Left, ConnectorSide.Right, ConnectorShape.Elbow).Points.ToArray();

        Assert.Equal(-20, points.Min(point => point.X), 9);
        Assert.Equal(420, points.Max(point => point.X), 9);
    }

    [Fact]
    public void ACornerRoundsNoFurtherThanHalfTheRunBesideIt()
    {
        var to = new Rect(140, 10, 100, 60);

        var line = Build(s_left, to, ConnectorSide.Auto, ConnectorSide.Auto, ConnectorShape.Elbow);

        // The two corners share a run of 10, so each takes 5 of it.
        Assert.Equal(20 + 20 + 10 - (4 * 5) + (2 * Math.PI / 2 * 5), line.Length, 0);
        AssertSound(line);
    }

    [Theory]
    [InlineData(ConnectorShape.Straight)]
    [InlineData(ConnectorShape.Curve)]
    [InlineData(ConnectorShape.Elbow)]
    public void EqualDistancesLieEvenlyAlongTheLineWhateverItsBends(ConnectorShape shape)
    {
        var line = Build(s_left, s_right, ConnectorSide.Top, ConnectorSide.Bottom, shape);
        var step = line.Length / 400;

        for (var i = 1; i <= 400; i++)
            Assert.InRange(Point.Distance(line.At((i - 1) * step), line.At(i * step)), step * .75, step + 1e-6);
        Assert.Equal(line.Points[0], line.At(-10));
        Assert.True(Point.Distance(line.Points[^1], line.At(line.Length + 10)) < 1e-6);
    }

    [Theory]
    [InlineData(ConnectorShape.Straight)]
    [InlineData(ConnectorShape.Curve)]
    [InlineData(ConnectorShape.Elbow)]
    public void ASliceIsThePartOfTheLineBetweenTwoDistances(ConnectorShape shape)
    {
        var line = Build(s_left, s_right, ConnectorSide.Auto, ConnectorSide.Auto, shape);
        List<Point> slice = [default];

        line.Slice(line.Length * .7, line.Length * .2, slice);

        Assert.Equal(line.At(line.Length * .2), slice[0]);
        Assert.Equal(line.At(line.Length * .7), slice[^1]);
        Assert.Equal(line.Length * .5, slice.Zip(slice.Skip(1), Point.Distance).Sum(), 6);

        line.Slice(-5, line.Length + 5, slice);
        Assert.Equal(line.Length, slice.Zip(slice.Skip(1), Point.Distance).Sum(), 6);

        line.Slice(30, 30, slice);
        Assert.Empty(slice);
    }

    [Fact]
    public void ALineIsRebuiltOnlyWhenSomethingChangedAndAllocatesNothingOnceWarm()
    {
        var line = Build(s_left, s_right, ConnectorSide.Auto, ConnectorSide.Auto, ConnectorShape.Curve);
        List<Point> slice = [];
        Assert.False(line.Update(s_left, s_right, ConnectorSide.Auto, ConnectorSide.Auto, ConnectorShape.Curve, .5));
        line.Update(s_left, s_right.Inflate(1), ConnectorSide.Auto, ConnectorSide.Auto, ConnectorShape.Curve, .5);
        line.Slice(0, line.Length, slice);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            line.Update(s_left, s_right.Translate(new Vector(i % 2, 0)), ConnectorSide.Auto, ConnectorSide.Auto, ConnectorShape.Curve, .5);
            line.Slice(10, 60, slice);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static ConnectorGeometry Build(Rect from, Rect to, ConnectorSide fromSide, ConnectorSide toSide, ConnectorShape shape)
    {
        var line = new ConnectorGeometry();
        Assert.True(line.Update(from, to, fromSide, toSide, shape, .5));
        return line;
    }

    private static void AssertSound(ConnectorGeometry line)
    {
        Assert.False(line.Points.IsEmpty);
        Assert.True(double.IsFinite(line.Length));
        foreach (var point in line.Points)
            Assert.True(double.IsFinite(point.X) && double.IsFinite(point.Y));
        List<Point> slice = [];
        for (var i = 0; i <= 4; i++)
        {
            var point = line.At(line.Length * i / 4);
            Assert.True(double.IsFinite(point.X) && double.IsFinite(point.Y));
            line.Slice(0, line.Length * i / 4, slice);
        }
    }

    private static (Vector Leaving, Vector Arriving) Directions(ConnectorGeometry line)
    {
        Vector first = line.Points[1] - line.Points[0];
        Vector last = line.Points[^1] - line.Points[^2];
        return (first / first.Length, last / last.Length);
    }

    private static void AssertAlong(Vector expected, Vector actual) => Assert.Equal(1, Vector.Dot(expected, actual), 9);

    private static Vector Outward(ConnectorSide side) => side switch
    {
        ConnectorSide.Left => new(-1, 0),
        ConnectorSide.Top => new(0, -1),
        ConnectorSide.Right => new(1, 0),
        _ => new(0, 1),
    };

    private static Point Middle(Rect rect, ConnectorSide side) => side switch
    {
        ConnectorSide.Left => new(rect.Left, rect.Center.Y),
        ConnectorSide.Top => new(rect.Center.X, rect.Top),
        ConnectorSide.Right => new(rect.Right, rect.Center.Y),
        _ => new(rect.Center.X, rect.Bottom),
    };
}
