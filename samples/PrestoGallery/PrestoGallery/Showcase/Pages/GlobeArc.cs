using System.Numerics;

namespace PrestoGallery.Showcase.Pages;

/// <summary>A great-circle path between two points of the unit sphere that rises above it on the way.</summary>
internal readonly struct GlobeArc
{
    private readonly Vector3 _from;
    private readonly Vector3 _side;
    private readonly double _angle;
    private readonly double _height;

    /// <param name="heightScale">How high an arc halfway around the globe rises, in globe radii; a shorter one rises in proportion.</param>
    public GlobeArc(Vector3 from, Vector3 to, double heightScale)
    {
        var axis = Vector3.Cross(from, to);
        _angle = Math.Atan2(axis.Length(), Vector3.Dot(from, to));
        // The same or opposite points share no single great circle, so one is chosen.
        if (axis.Length() < 1e-5f)
            axis = Vector3.Cross(from, Math.Abs(from.Y) < .9f ? Vector3.UnitY : Vector3.UnitX);
        _from = from;
        _side = Vector3.Normalize(Vector3.Cross(axis, from));
        _height = heightScale * _angle / Math.PI;
    }

    /// <summary>The point <paramref name="t"/> of the way along, from 0 to 1, in globe radii from the center.</summary>
    public Vector3 At(double t)
    {
        var (sin, cos) = Math.SinCos(_angle * t);
        var distance = 1 + (_height * 4 * t * (1 - t));
        return (_from * (float)(cos * distance)) + (_side * (float)(sin * distance));
    }
}
