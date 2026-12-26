using System.Numerics;
using Avalonia;
using PrestoGallery.Showcase.Pages;
using Vector = Avalonia.Vector;

namespace PrestoGallery.Tests;

public sealed class GlobeTurnTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(51.5, -.1)]
    [InlineData(-36.9, 174.8)]
    [InlineData(-33.5, -70.7)]
    public void FacingAPlacePutsItInFrontWithNorthUp(double latitude, double longitude)
    {
        var facing = GlobeTurn.Facing(latitude, longitude);

        Near(Vector3.UnitZ, Vector3.Transform(GlobeGeometry.ToPoint(latitude, longitude), facing));
        var north = Vector3.Transform(Vector3.UnitY, facing);
        Assert.Equal(0, north.X, 5);
        Assert.True(north.Y > 0, "north is down");
    }

    [Fact]
    public void AFlightAcrossTheDateLineTakesTheShortWayWhateverTheSignsOfItsEnds()
    {
        var (from, to) = (GlobeTurn.Facing(0, 170), GlobeTurn.Facing(0, -170));
        var overTheLine = GlobeGeometry.ToPoint(0, 180);

        foreach (var end in new[] { to, -to })
        {
            Near(Vector3.UnitZ, Vector3.Transform(overTheLine, Quaternion.Slerp(from, end, .5f)));
            Near(Vector3.UnitZ, Vector3.Transform(GlobeGeometry.ToPoint(0, -170), Quaternion.Slerp(from, end, 1)));
        }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(90, 0)]
    [InlineData(-90, 40)]
    public void ADragCarriesThePointUnderThePointerAlongAtTheEquatorAndAtAPole(double latitude, double longitude)
    {
        var geometry = new GlobeGeometry();
        var orientation = GlobeTurn.Facing(latitude, longitude);
        var at = new Vector(-.4, .1);
        var held = Vector3.Transform(OnGlobe(at), Quaternion.Inverse(orientation));

        foreach (var by in new Vector[] { new(.2, 0), new(.15, -.3), new(.1, .5), new(-.3, -.3) })
        {
            orientation = GlobeTurn.Apply(orientation, GlobeTurn.Drag(at, at + by));
            at += by;
            geometry.Update(orientation, default, 1, 1);
            var shown = geometry.Project(held, out var depth);
            Assert.Equal(at.X, shown.X, 4);
            Assert.Equal(at.Y, shown.Y, 4);
            Assert.True(depth > 0);
        }
    }

    [Fact]
    public void ADragPastTheLimbKeepsTurningAtARadianARadius() =>
        Assert.Equal(new Vector(0, .5), GlobeTurn.Drag(new Vector(1.2, 0), new Vector(1.7, 0)), (a, b) => (a - b).Length < 1e-6);

    private static Vector3 OnGlobe(Vector at) => new((float)at.X, (float)-at.Y, (float)Math.Sqrt(1 - at.SquaredLength));

    private static void Near(Vector3 expected, Vector3 actual) => Assert.True(Vector3.Distance(expected, actual) < 1e-4, $"{actual} is not {expected}");
}
