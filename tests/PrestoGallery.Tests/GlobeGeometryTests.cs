using System.Numerics;
using Avalonia;
using Avalonia.Headless.XUnit;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class GlobeGeometryTests
{
    private static readonly Point Center = new(400, 300);

    [Theory]
    [InlineData(1000)]
    [InlineData(2000)]
    public void TheSpiralIsEvenAndRunsFromPoleToPole(int count)
    {
        var points = GlobeGeometry.Spiral(count);

        Assert.Equal(count, points.Length);
        Assert.All(points, point => Assert.Equal(1, point.Length(), 1e-5));
        Assert.All(points.Zip(points.Skip(1)), pair => Assert.True(pair.First.Y > pair.Second.Y, "the spiral turned back north"));
        Assert.InRange(points[0].Y, .99, 1);
        Assert.InRange(points[^1].Y, -1, -.99);

        // A perfect hexagonal packing would put every neighbor 3.8 / √count away.
        for (var i = 0; i < count; i++)
        {
            var nearest = points.Where((_, k) => k != i).Min(other => Vector3.Distance(points[i], other));
            Assert.InRange(nearest * Math.Sqrt(count), 2.6, 3.8);
        }
    }

    [AvaloniaTheory]
    [InlineData(-10, -52, true)] // Central Brazil
    [InlineData(23, 10, true)] // The Sahara
    [InlineData(-25, 134, true)] // Central Australia
    [InlineData(62, 100, true)] // Siberia
    [InlineData(-89, 45, true)] // Antarctica
    [InlineData(0, -150, false)] // The Pacific
    [InlineData(30, -45, false)] // The Atlantic
    [InlineData(-30, 80, false)] // The Indian Ocean
    [InlineData(42, 51, false)] // The Caspian Sea, a hole in Asia
    [InlineData(89, 0, false)] // The Arctic Ocean
    public void TheMaskKnowsLandFromSea(double latitude, double longitude, bool land) =>
        Assert.Equal(land, LandMask.World.IsLand(latitude, longitude));

    [AvaloniaFact]
    public void TheMaskMeetsItselfAtThe180thMeridianAndStopsAtThePoles()
    {
        var mask = LandMask.World;
        for (var latitude = -90; latitude <= 90; latitude++)
        {
            Assert.Equal(mask.IsLand(latitude, -180), mask.IsLand(latitude, 180));
            Assert.Equal(mask.IsLand(latitude, -170), mask.IsLand(latitude, 190));
            Assert.Equal(mask.IsLand(latitude, 170), mask.IsLand(latitude, -190));
        }
        foreach (var longitude in new[] { 179.9, -179.9 })
        {
            Assert.True(mask.IsLand(67.5, longitude), "Chukotka is cut at the meridian");
            Assert.False(mask.IsLand(30, longitude), "the Pacific has land at the meridian");
        }
        Assert.True(mask.IsLand(-95, 0));
        Assert.False(mask.IsLand(95, 0));
    }

    [AvaloniaTheory]
    [InlineData(12000)]
    [InlineData(6000)]
    public void AboutTwentyNinePercentOfTheDotsAreLand(int count) =>
        Assert.InRange(GlobeGeometry.LandDots(LandMask.World, count).Length / (double)count, .25, .33);

    [Fact]
    public void APlaceBecomesAPointAndComesBack()
    {
        for (var latitude = -85; latitude <= 85; latitude += 17)
        {
            for (var longitude = -175; longitude <= 175; longitude += 25)
            {
                var point = GlobeGeometry.ToPoint(latitude, longitude);
                Assert.Equal(1, point.Length(), 1e-5);
                var place = GlobeGeometry.ToPlace(point);
                Assert.Equal(latitude, place.Latitude, .001);
                Assert.Equal(longitude, place.Longitude, .001);
            }
        }
        Assert.Equal(90, GlobeGeometry.ToPlace(GlobeGeometry.ToPoint(90, 0)).Latitude, .001);
        Assert.Equal(-90, GlobeGeometry.ToPlace(GlobeGeometry.ToPoint(-90, 0)).Latitude, .001);
    }

    [Fact]
    public void AnArcLeavesTheGlobeAndLandsAndRisesHigherOverALongerWay()
    {
        var paris = GlobeGeometry.ToPoint(49, 2);
        var (rome, tokyo) = (GlobeGeometry.ToPoint(42, 12), GlobeGeometry.ToPoint(36, 140));

        Assert.True(Peak(paris, tokyo, .5) > Peak(paris, rome, .5) + .1, "the longer arc is no higher");
        Assert.True(Peak(paris, tokyo, .5) > Peak(paris, tokyo, .2) + .1, "the height scale does nothing");

        static double Peak(Vector3 from, Vector3 to, double heightScale)
        {
            var arc = new GlobeArc(from, to, heightScale);
            Near(from, arc.At(0));
            Near(to, arc.At(1));
            for (var i = 1; i < 48; i++)
                Assert.True(arc.At(i / 48d).Length() > 1, $"the arc is inside the globe at {i}/48");
            return arc.At(.5).Length() - 1;
        }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(35, -120)]
    [InlineData(90, 0)]
    [InlineData(-90, 0)]
    public void AnArcBetweenOppositePointsIsOneSmoothPath(double latitude, double longitude)
    {
        var from = GlobeGeometry.ToPoint(latitude, longitude);
        var arc = new GlobeArc(from, -from, .5);

        Near(from, arc.At(0));
        Near(-from, arc.At(1));
        for (var i = 1; i <= 100; i++)
            Assert.InRange(Vector3.Distance(arc.At((i - 1) / 100d), arc.At(i / 100d)), .01, .06);
    }

    [Fact]
    public void AnArcFromAPlaceToItselfStaysThere()
    {
        foreach (var place in new[] { GlobeGeometry.ToPoint(52, 13), Vector3.UnitY, Vector3.UnitZ })
        {
            var arc = new GlobeArc(place, place, .5);
            for (var i = 0; i <= 10; i++)
                Near(place, arc.At(i / 10d));
        }
    }

    [Fact]
    public void AnArcAcrossThe180thMeridianTakesTheShortWay()
    {
        var arc = new GlobeArc(GlobeGeometry.ToPoint(0, 170), GlobeGeometry.ToPoint(0, -170), .5);

        for (var i = 0; i <= 20; i++)
            Assert.InRange(Math.Abs(GlobeGeometry.ToPlace(arc.At(i / 20d)).Longitude), 169.99, 180);
    }

    [Fact]
    public void TheGlobeFacesLatitudeAndLongitudeZeroWithNorthUpAndEastRight()
    {
        var globe = Globe(Quaternion.Identity);

        AssertAt(Center, 1, GlobeGeometry.ToPoint(0, 0));
        AssertAt(new(400, 100), 0, GlobeGeometry.ToPoint(90, 0));
        AssertAt(new(600, 300), 0, GlobeGeometry.ToPoint(0, 90));

        globe = Globe(Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.PI / 2));
        AssertAt(Center, 1, GlobeGeometry.ToPoint(0, 90));

        void AssertAt(Point expected, double expectedDepth, Vector3 point)
        {
            var position = globe.Project(point, out var depth);
            Assert.Equal(expected.X, position.X, .01);
            Assert.Equal(expected.Y, position.Y, .01);
            Assert.Equal(expectedDepth, depth, 1e-5);
        }
    }

    [Fact]
    public void TheGlobeHidesOnlyWhatIsBehindItsDisc()
    {
        var globe = Globe(Quaternion.Identity);

        Assert.True(IsHidden(new(.5f, 0, -.9f)), "a point behind the disc shows");
        Assert.False(IsHidden(new(1.1f, 0, -.3f)), "a point past the limb is hidden");
        Assert.False(IsHidden(new(.5f, 0, .9f)), "a point in front is hidden");

        bool IsHidden(Vector3 point) => globe.Hidden(globe.Project(point, out var depth), depth);
    }

    [Fact]
    public void ASegmentIsCutWhereTheGlobeStartsToHideIt()
    {
        var globe = Globe(Quaternion.Identity);

        Assert.Equal(.5, Cut(new(1.2f, 0, -.5f), new(.8f, 0, -.7f)), 1e-4); // At the edge of the disc
        Assert.Equal(.25, Cut(new(.9f, 0, .1f), new(.8f, 0, -.3f)), 1e-4); // At the center plane
        Assert.Equal(.75, Cut(new(1.3f, 0, .1f), new(.9f, 0, -.3f)), 1e-4); // Past the plane first, then the edge

        double Cut(Vector3 visible, Vector3 hidden)
        {
            var (from, to) = (globe.Project(visible, out var fromDepth), globe.Project(hidden, out var toDepth));
            Assert.False(globe.Hidden(from, fromDepth));
            Assert.True(globe.Hidden(to, toDepth));
            return globe.Crossing(from, fromDepth, to, toDepth);
        }
    }

    private static GlobeGeometry Globe(Quaternion orientation)
    {
        var globe = new GlobeGeometry();
        globe.Update(orientation, Center, radius: 100, zoom: 2);
        return globe;
    }

    private static void Near(Vector3 expected, Vector3 actual) => Assert.InRange(Vector3.Distance(expected, actual), 0, 1e-4);
}
