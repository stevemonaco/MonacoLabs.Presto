using System.Numerics;
using Avalonia;
using Vector = Avalonia.Vector;

namespace PrestoGallery.Showcase.Pages;

/// <summary>
/// A globe turned and projected by hand. Points are in globe radii from its center: y is north, and at the identity
/// orientation latitude 0, longitude 0 faces the viewer along z, with east to the right along x.
/// </summary>
internal sealed class GlobeGeometry
{
    private static readonly double GoldenAngle = Math.PI * (3 - Math.Sqrt(5));

    private Quaternion _orientation = Quaternion.Identity;

    /// <summary>The globe's center on screen.</summary>
    public Point Center { get; private set; }

    /// <summary>The radius of the globe's disc on screen, zoom included.</summary>
    public double Radius { get; private set; }

    /// <summary><paramref name="count"/> points spread evenly over the sphere in a sunflower spiral, from the north pole to the south.</summary>
    public static Vector3[] Spiral(int count)
    {
        var points = new Vector3[count];
        for (var i = 0; i < count; i++)
        {
            var y = 1 - (((2 * i) + 1) / (double)count);
            var ring = Math.Sqrt(1 - (y * y));
            var (sin, cos) = Math.SinCos(i * GoldenAngle);
            points[i] = new((float)(ring * sin), (float)y, (float)(ring * cos));
        }
        return points;
    }

    /// <summary>The points of a <see cref="Spiral"/> of <paramref name="count"/> that are on land, in its order.</summary>
    public static Vector3[] LandDots(LandMask mask, int count) => Array.FindAll(Spiral(count), point =>
    {
        var (latitude, longitude) = ToPlace(point);
        return mask.IsLand(latitude, longitude);
    });

    /// <summary>The point of the unit sphere at a place given in degrees.</summary>
    public static Vector3 ToPoint(double latitude, double longitude)
    {
        var (sinLatitude, cosLatitude) = Math.SinCos(latitude * Math.PI / 180);
        var (sinLongitude, cosLongitude) = Math.SinCos(longitude * Math.PI / 180);
        return new((float)(cosLatitude * sinLongitude), (float)sinLatitude, (float)(cosLatitude * cosLongitude));
    }

    /// <summary>The place under a point, in degrees.</summary>
    public static (double Latitude, double Longitude) ToPlace(Vector3 point) =>
        (Math.Atan2(point.Y, Math.Sqrt((point.X * point.X) + (point.Z * point.Z))) * 180 / Math.PI, Math.Atan2(point.X, point.Z) * 180 / Math.PI);

    /// <summary>Sets how the globe is turned and where it is drawn, for the calls that follow.</summary>
    public void Update(Quaternion orientation, Point center, double radius, double zoom)
    {
        _orientation = orientation;
        Center = center;
        Radius = radius * zoom;
    }

    /// <summary>Where a point is on screen; its depth is in globe radii, positive in front of the globe's center.</summary>
    public Point Project(Vector3 point, out double depth)
    {
        var turned = Vector3.Transform(point, _orientation);
        depth = turned.Z;
        return new(Center.X + (turned.X * Radius), Center.Y - (turned.Y * Radius));
    }

    /// <summary>Whether the globe hides a projected point on or above its surface.</summary>
    public bool Hidden(Point position, double depth)
    {
        Vector offset = position - Center;
        return depth < 0 && offset.SquaredLength < Radius * Radius;
    }

    /// <summary>How far along the segment from a visible point to a hidden one the globe starts to hide it, from 0 to 1.</summary>
    public double Crossing(Point visible, double visibleDepth, Point hidden, double hiddenDepth)
    {
        var behind = visibleDepth > 0 ? visibleDepth / (visibleDepth - hiddenDepth) : 0;

        Vector offset = visible - Center;
        Vector along = hidden - visible;
        var outside = offset.SquaredLength - (Radius * Radius);
        if (outside <= 0)
            return behind;
        var half = Vector.Dot(offset, along);
        var root = Math.Sqrt(Math.Max(0, (half * half) - (along.SquaredLength * outside)));
        return Math.Clamp(Math.Max(behind, (-half - root) / along.SquaredLength), 0, 1);
    }
}
