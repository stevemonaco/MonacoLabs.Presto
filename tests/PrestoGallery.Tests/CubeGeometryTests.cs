using Avalonia;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class CubeGeometryTests
{
    private static readonly Size Canvas = new(800, 600);

    // Clear of the views in which the eye lies in a face's plane, where a face is seen edge on.
    private static readonly (double Yaw, double Pitch)[] Views =
    [
        .. new double[] { 25, 65, 115, 155, 205, 245, 295, 335 }.SelectMany(yaw => new double[] { -60, -30, 30, 60 }.Select(pitch => (yaw, pitch))),
    ];

    [Fact]
    public void EachFaceMatrixLandsTheSquareOnTheFacesProjectedCorners()
    {
        Point[] square = [new(0, 0), new(CubeGeometry.FaceSize, 0), new(CubeGeometry.FaceSize, CubeGeometry.FaceSize), new(0, CubeGeometry.FaceSize)];
        foreach (var (yaw, pitch) in Views)
        {
            var cube = Turned(yaw, pitch, lift: .2);
            for (var face = 0; face < CubeGeometry.FaceCount; face++)
            {
                for (var k = 0; k < 4; k++)
                {
                    var landed = cube.Matrix(face).Transform(square[k]);
                    Assert.Equal(cube.Corner(face, k).X, landed.X, .01);
                    Assert.Equal(cube.Corner(face, k).Y, landed.Y, .01);
                }
            }
        }
    }

    [Fact]
    public void ThreeFacesShowTheirOuterSideAndTheyArePaintedLast()
    {
        foreach (var (yaw, pitch) in Views)
        {
            var cube = Turned(yaw, pitch);
            var order = cube.Order.ToArray();
            Assert.Equal<int>([0, 1, 2, 3, 4, 5], [.. order.Order()]);
            Assert.All(order[..3], face => Assert.False(cube.Facing(face), $"face {face} is painted early and faces the viewer at {yaw}, {pitch}"));
            Assert.All(order[3..], face => Assert.True(cube.Facing(face), $"face {face} is painted late and is turned away at {yaw}, {pitch}"));
        }
    }

    [Fact]
    public void TheCubeStaysInsideOneSphereOnScreenHoweverCloseTheEye()
    {
        foreach (var distance in new[] { 1.5, 2.5, 3.4, 6, 12 })
        {
            foreach (var (yaw, pitch) in Views)
            {
                var cube = Turned(yaw, pitch, distance);
                Assert.Equal(CubeGeometry.RadiusFor(Canvas), cube.Radius);
                for (var face = 0; face < CubeGeometry.FaceCount; face++)
                {
                    for (var k = 0; k < 4; k++)
                    {
                        Vector fromCenter = cube.Corner(face, k) - cube.Center;
                        Assert.InRange(fromCenter.Length, 0, cube.Radius + .01);
                    }
                }
            }
        }
    }

    [Fact]
    public void ACloserEyeMakesTheNearFaceLargerAndTheFarFaceSmaller()
    {
        var (far, near) = (Turned(0, 0, 12), Turned(0, 0, 1.6));

        Assert.True(Width(near, 0) > Width(far, 0) * 1.1, "the front face did not grow as the eye came closer");
        Assert.True(Width(near, 2) < Width(far, 2) * .8, "the back face did not shrink as the eye came closer");

        static double Width(CubeGeometry cube, int face) => Math.Abs(cube.Corner(face, 1).X - cube.Corner(face, 0).X);
    }

    [Fact]
    public void TheEdgesAreTracedInThreeWavesOutFromTheFrontTopLeftCorner()
    {
        var cube = Turned(0, 0);
        var waves = new int[3];
        for (var face = 0; face < CubeGeometry.FaceCount; face++)
        {
            for (var k = 0; k < 4; k++)
            {
                var wave = CubeGeometry.Wave(face, k);
                waves[wave]++;
                if (wave > 0)
                    continue;
                var start = CubeGeometry.TracedForward(face, k) ? cube.Corner(face, k) : cube.Corner(face, k + 1);
                Assert.Equal(cube.Corner(0, 0).X, start.X, .01);
                Assert.Equal(cube.Corner(0, 0).Y, start.Y, .01);
            }
        }

        // Each of the twelve edges belongs to two faces.
        Assert.Equal<int>([6, 12, 6], waves);
    }

    [Fact]
    public void ALiftMovesAFaceOutAlongItsOwnNormal()
    {
        var (closed, apart) = (Turned(0, 0), Turned(0, 0, lift: .5));

        Assert.True(apart.Corner(1, 0).X > closed.Corner(1, 0).X + 20, "the right face did not move right");
        Assert.True(apart.Corner(3, 0).X < closed.Corner(3, 0).X - 20, "the left face did not move left");
        Assert.True(apart.Corner(4, 0).Y < closed.Corner(4, 0).Y - 20, "the top face did not move up");
        Assert.True(apart.Corner(5, 0).Y > closed.Corner(5, 0).Y + 20, "the bottom face did not move down");
        Vector middle = ((apart.Corner(0, 0) + apart.Corner(0, 2)) / 2) - apart.Center;
        Assert.InRange(middle.Length, 0, .01);
    }

    [Fact]
    public void AFaceTurnedToTheLightIsBrighterThanOneTurnedFromIt()
    {
        var cube = Turned(-35, -30);

        Assert.True(cube.Facing(4), "the top face is turned away");
        Assert.True(cube.Lit(4) > cube.Lit(0), "the top face is no brighter than the front under a light from above");
        Assert.All(Enumerable.Range(0, CubeGeometry.FaceCount), face => Assert.InRange(cube.Lit(face), .1, 1));
    }

    private static CubeGeometry Turned(double yaw, double pitch, double distance = 3.4, double lift = 0)
    {
        var cube = new CubeGeometry();
        cube.Update(Canvas, yaw, pitch, distance, 0, [lift, lift, lift, lift, lift, lift]);
        return cube;
    }
}
