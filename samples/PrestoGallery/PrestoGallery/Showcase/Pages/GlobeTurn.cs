using System.Numerics;
using Vector = Avalonia.Vector;

namespace PrestoGallery.Showcase.Pages;

/// <summary>
/// How the globe of <see cref="GlobeGeometry"/> is turned. A turn is a vector in the plane of the screen: its direction is the
/// axis, with y up, and its length the angle in radians.
/// </summary>
internal static class GlobeTurn
{
    private const double Rim = .9;
    private const double NarrowestRing = .5;

    #region snippet GlobeTurn
    /// <summary>The orientation that faces a place given in degrees, with north up.</summary>
    public static Quaternion Facing(double latitude, double longitude) =>
        Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(latitude * Math.PI / 180))
        * Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(-longitude * Math.PI / 180));

    /// <summary>The turn that carries the point under a pointer along with it; positions are in globe radii from the center, y down.</summary>
    public static Vector Drag(Vector from, Vector to)
    {
        if (from == to)
            return default;
        var along = (to - from).Normalize();
        var axis = new Vector(along.Y, along.X);
        // The point rides a ring about the axis, which is smaller the farther out along the axis it is.
        var aside = (from.X * axis.X) - (from.Y * axis.Y);
        var ring = Math.Max(NarrowestRing, Math.Sqrt(Math.Max(0, 1 - (aside * aside))));
        return axis * (AngleAt(Vector.Dot(to, along) / ring) - AngleAt(Vector.Dot(from, along) / ring));
    }

    public static Quaternion Apply(Quaternion orientation, Vector turn)
    {
        var angle = turn.Length;
        if (angle == 0)
            return orientation;
        var axis = new Vector3((float)(turn.X / angle), (float)(turn.Y / angle), 0);
        return Quaternion.Normalize(Quaternion.CreateFromAxisAngle(axis, (float)angle) * orientation);
    }

    // Near the limb a pixel is a large angle, and past it there is no point to follow, so from there on a radius is a radian.
    private static double AngleAt(double share) => Math.Abs(share) <= Rim
        ? Math.Asin(share)
        : Math.CopySign(Math.Asin(Rim) + Math.Abs(share) - Rim, share);
    #endregion
}
