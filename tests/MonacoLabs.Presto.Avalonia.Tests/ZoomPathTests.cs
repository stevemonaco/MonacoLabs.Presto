using Avalonia;
using MonacoLabs.Presto.Gestures;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="ZoomPath"/>, the zoom-and-pan path of van Wijk and Nuij, against its properties and <c>d3.interpolateZoom</c>'s formula.</summary>
public sealed class ZoomPathTests
{
    private static readonly ZoomView s_near = new(new Point(100, 50), 200);

    private static ZoomView View(double x, double y, double width) => new(new Point(x, y), width);

    private static double Widest(ZoomPath path) => Enumerable.Range(0, 101).Max(i => path.At(i / 100d).Width);

    private static void AssertClose(ZoomView expected, ZoomView actual, double tolerance = 1e-6)
    {
        Assert.Equal(expected.Center.X, actual.Center.X, tolerance);
        Assert.Equal(expected.Center.Y, actual.Center.Y, tolerance);
        Assert.Equal(expected.Width, actual.Width, tolerance);
    }

    [Theory]
    [InlineData(100, 50, 200)]
    [InlineData(100, 50, 20)]
    [InlineData(5000, -3000, 200)]
    [InlineData(5000, -3000, 1000)]
    [InlineData(100.001, 50, 200)]
    public void BothEndsAreExactAndMetWithoutAJump(double x, double y, double width)
    {
        var to = View(x, y, width);
        foreach (var limit in new[] { double.PositiveInfinity, 1000 })
        {
            var path = new ZoomPath(s_near, to, limit);

            Assert.Equal(s_near, path.At(0));
            Assert.Equal(to, path.At(1));
            AssertClose(s_near, path.At(1e-9), 1e-3);
            AssertClose(to, path.At(1 - 1e-9), 1e-3);
        }
    }

    [Fact]
    public void ItFollowsTheFormulaOfD3InterpolateZoom()
    {
        var path = new ZoomPath(View(0, 0, 100), View(300, 400, 50));
        const double w0 = 100, w1 = 50, d = 500;
        var rho = Math.Sqrt(2);
        var b0 = (w1 * w1 - w0 * w0 + 4 * d * d) / (2 * w0 * 2 * d);
        var b1 = (w1 * w1 - w0 * w0 - 4 * d * d) / (2 * w1 * 2 * d);
        var r0 = Math.Log(Math.Sqrt(b0 * b0 + 1) - b0);
        var length = (Math.Log(Math.Sqrt(b1 * b1 + 1) - b1) - r0) / rho;

        Assert.Equal(length, path.Length, 1e-9);
        foreach (var t in new[] { .1, .5, .8 })
        {
            var u = w0 / (2 * d) * (Math.Cosh(r0) * Math.Tanh(rho * t * length + r0) - Math.Sinh(r0));
            AssertClose(View(300 * u, 400 * u, w0 * Math.Cosh(r0) / Math.Cosh(rho * t * length + r0)), path.At(t));
        }
    }

    [Fact]
    public void WithoutAMoveItZoomsInPlaceByEqualFactors()
    {
        var path = new ZoomPath(s_near, s_near with { Width = 50 });

        Assert.Equal(Math.Log(4) / Math.Sqrt(2), path.Length, 1e-9);
        AssertClose(s_near with { Width = 100 }, path.At(.5));
    }

    [Fact]
    public void BetweenEqualViewsItStandsStill()
    {
        var path = new ZoomPath(s_near, s_near);

        Assert.Equal(0, path.Length);
        Assert.Equal(s_near, path.At(.5));
    }

    [Theory]
    [InlineData(double.PositiveInfinity)]
    [InlineData(400)]
    public void ThereAndBackAreTheSamePath(double limit)
    {
        var far = View(3000, 800, 90);
        var there = new ZoomPath(s_near, far, limit);
        var back = new ZoomPath(far, s_near, limit);

        Assert.Equal(there.Length, back.Length, 1e-9);
        for (var t = 0d; t <= 1; t += .125)
            AssertClose(there.At(t), back.At(1 - t));
    }

    [Fact]
    public void ALongTripPullsBackAndAShortOneBarely()
    {
        Assert.InRange(Widest(new(s_near, View(120, 50, 200))), 200, 202);
        Assert.True(Widest(new(s_near, View(4100, 50, 200))) > 3000);
    }

    [Fact]
    public void ALimitFlattensThePullBackWithoutChangingTheLength()
    {
        var to = View(4100, 50, 200);

        var path = new ZoomPath(s_near, to, 500);

        Assert.Equal(500, Widest(path), 1);
        Assert.Equal(new ZoomPath(s_near, to).Length, path.Length);
    }

    [Fact]
    public void WhereBothViewsAreAtTheLimitItPansStraight()
    {
        var path = new ZoomPath(s_near, View(4100, 50, 200), 200);

        AssertClose(View(1100, 50, 200), path.At(.25), 1e-3);
    }

    [Fact]
    public void AViewBeyondTheLimitIsStillTheStart()
    {
        var path = new ZoomPath(s_near with { Width = 600 }, View(4100, 50, 200), 500);

        Assert.Equal(600, Widest(path), 1);
        AssertClose(s_near with { Width = 600 }, path.At(1e-9), 1e-3);
    }
}
