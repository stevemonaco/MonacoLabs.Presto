using System.Numerics;
using Avalonia;

namespace PrestoGallery.Showcase.Pages;

/// <summary>
/// A cube turned and projected by hand: for each of its six faces, the perspective matrix that lays a flat square on it,
/// its four corners on screen, whether it faces the viewer and how the light falls on it.
/// </summary>
internal sealed class CubeGeometry
{
    public const int FaceCount = 6;

    /// <summary>The side of the square every face is drawn in, before its <see cref="Matrix"/>.</summary>
    public const double FaceSize = 200;

    /// <summary>The share of the canvas's shorter side the cube's bounding sphere covers, as projected.</summary>
    public const double Fit = .31;

    /// <summary>How far down the canvas the cube's center rests, as a share of its height.</summary>
    public const double Middle = .44;

    /// <summary>What turns the front face onto each face: front, right, back, left, top, bottom.</summary>
    private static readonly Matrix4x4[] Turns =
    [
        Matrix4x4.Identity,
        Matrix4x4.CreateRotationY(MathF.PI / 2),
        Matrix4x4.CreateRotationY(MathF.PI),
        Matrix4x4.CreateRotationY(-MathF.PI / 2),
        Matrix4x4.CreateRotationX(MathF.PI / 2),
        Matrix4x4.CreateRotationZ(MathF.PI) * Matrix4x4.CreateRotationX(-MathF.PI / 2),
    ];

    private static readonly Vector3[] Square = [new(0, 0, 0), new((float)FaceSize, 0, 0), new((float)FaceSize, (float)FaceSize, 0), new(0, (float)FaceSize, 0)];

    private const double Ambient = .3;

    private static readonly Vector3 Light = Vector3.Normalize(new(-.45f, -.65f, .6f));
    private static readonly Vector3 Half = Vector3.Normalize(Light + Vector3.UnitZ);

    private static readonly int[] Waves = new int[FaceCount * 4];
    private static readonly bool[] Forward = new bool[FaceCount * 4];

    private readonly Point[] _corners = new Point[FaceCount * 4];
    private readonly double[] _edgeDepths = new double[FaceCount * 4];
    private readonly Matrix[] _matrices = new Matrix[FaceCount];
    private readonly bool[] _facing = new bool[FaceCount];
    private readonly double[] _light = new double[FaceCount];
    private readonly double[] _gleam = new double[FaceCount];
    private readonly double[] _depths = new double[FaceCount];
    private readonly int[] _order = [0, 1, 2, 3, 4, 5];

    static CubeGeometry()
    {
        // Steps along the cube's edges from the front top left corner: the corner an edge is traced from, and in which of three waves.
        for (var face = 0; face < FaceCount; face++)
        {
            var onto = Matrix4x4.CreateTranslation((float)-FaceSize / 2, (float)-FaceSize / 2, (float)FaceSize / 2) * Turns[face];
            for (var k = 0; k < 4; k++)
            {
                var (from, to) = (Steps(Vector3.Transform(Square[k], onto)), Steps(Vector3.Transform(Square[(k + 1) % 4], onto)));
                Waves[(face * 4) + k] = Math.Min(from, to);
                Forward[(face * 4) + k] = from < to;
            }
        }

        static int Steps(Vector3 corner) => (corner.X > 0 ? 1 : 0) + (corner.Y > 0 ? 1 : 0) + (corner.Z < 0 ? 1 : 0);
    }

    /// <summary>The cube's center on screen.</summary>
    public Point Center { get; private set; }

    /// <summary>The radius of the cube's bounding sphere on screen, whatever the eye's distance.</summary>
    public double Radius { get; private set; }

    /// <summary>The faces from the farthest to the nearest, which is the order to paint them in.</summary>
    public ReadOnlySpan<int> Order => _order;

    /// <summary>The radius of the bounding sphere on a canvas of <paramref name="size"/>.</summary>
    public static double RadiusFor(Size size) => Math.Min(size.Width, size.Height) * Fit;

    /// <summary>The wave, 0 to 2, in which <paramref name="face"/>'s edge <paramref name="k"/> is traced.</summary>
    public static int Wave(int face, int k) => Waves[(face * 4) + k];

    /// <summary>Whether that edge is traced from corner <paramref name="k"/> to the next, or the other way.</summary>
    public static bool TracedForward(int face, int k) => Forward[(face * 4) + k];

    /// <summary>The matrix that lays the <see cref="FaceSize"/> square on <paramref name="face"/> as seen.</summary>
    public Matrix Matrix(int face) => _matrices[face];

    /// <summary>Corner <paramref name="k"/> of <paramref name="face"/> on screen, clockwise from the face's top left.</summary>
    public Point Corner(int face, int k) => _corners[(face * 4) + (k & 3)];

    /// <summary>How near the middle of the edge from corner <paramref name="k"/> is: 0 at the back of the bounding sphere, 1 at its front.</summary>
    public double EdgeDepth(int face, int k) => _edgeDepths[(face * 4) + k];

    /// <summary>Whether <paramref name="face"/> shows its outer side.</summary>
    public bool Facing(int face) => _facing[face];

    /// <summary>The light on the side of <paramref name="face"/> that shows, from the ambient share up to 1.</summary>
    public double Lit(int face) => _light[face];

    /// <summary>The highlight on the side of <paramref name="face"/> that shows, 0 to 1.</summary>
    public double Gleam(int face) => _gleam[face];

    #region snippet CubeProject
    /// <summary>
    /// Turns the cube by the angles, in degrees, <paramref name="rise"/> DIPs above its rest, and projects it from
    /// <paramref name="distance"/> bounding radii away; each lift pushes a face out by that share of the side.
    /// </summary>
    public void Update(Size size, double yaw, double pitch, double distance, double rise, ReadOnlySpan<double> lifts)
    {
        Center = new(size.Width / 2, (size.Height * Middle) - rise);
        Radius = RadiusFor(size);
        // The sphere is kept the same size on screen, so a closer eye changes the perspective and not the scale.
        var radius = Radius * Math.Sqrt((distance * distance) - 1) / distance;
        var half = (float)(radius / Math.Sqrt(3));

        var rotation = Matrix4x4.CreateRotationY(Radians(yaw)) * Matrix4x4.CreateRotationX(Radians(pitch));
        var projection = Matrix4x4.Identity;
        projection.M34 = (float)(-1 / (distance * radius));
        projection *= Matrix4x4.CreateTranslation((float)Center.X, (float)Center.Y, 0);

        for (var face = 0; face < FaceCount; face++)
        {
            var scale = 2 * half / (float)FaceSize;
            var turned = Matrix4x4.CreateScale(scale, scale, 1)
                * Matrix4x4.CreateTranslation(-half, -half, half * (1 + (2 * (float)lifts[face])))
                * Turns[face] * rotation;
            var seen = turned * projection;
            // A flat square has no z, so the 4×4 loses its z row and column and is the 3×3 Avalonia draws under.
            _matrices[face] = new Matrix(seen.M11, seen.M12, seen.M14, seen.M21, seen.M22, seen.M24, seen.M41, seen.M42, seen.M44);
            for (var k = 0; k < 4; k++)
            {
                var corner = Vector4.Transform(new Vector4(Square[k], 1), seen);
                _corners[(face * 4) + k] = new(corner.X / corner.W, corner.Y / corner.W);
            }
            Shade(face, turned, radius);
        }
        Sort();
    }
    #endregion

    private void Shade(int face, Matrix4x4 turned, double radius)
    {
        for (var k = 0; k < 4; k++)
        {
            var middle = Vector3.Transform((Square[k] + Square[(k + 1) % 4]) / 2, turned);
            _edgeDepths[(face * 4) + k] = Math.Clamp(.5 + (middle.Z / (2 * radius)), 0, 1);
        }
        _depths[face] = Vector3.Transform(new Vector3((float)FaceSize / 2, (float)FaceSize / 2, 0), turned).Z;

        // The winding of the projected corners is right under perspective, where the sign of the normal's z is not.
        var (a, b, c) = (Corner(face, 0), Corner(face, 1), Corner(face, 2));
        _facing[face] = ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X)) > 0;

        var normal = Vector3.Normalize(Vector3.TransformNormal(Vector3.UnitZ, turned));
        if (!_facing[face])
            normal = -normal;
        _light[face] = (_facing[face] ? 1 : .6) * (Ambient + ((1 - Ambient) * Math.Max(0, Vector3.Dot(normal, Light))));
        _gleam[face] = _facing[face] ? Math.Pow(Math.Max(0, Vector3.Dot(normal, Half)), 10) : 0;
    }

    private void Sort()
    {
        for (var i = 1; i < FaceCount; i++)
        {
            var face = _order[i];
            var at = i;
            for (; at > 0 && _depths[_order[at - 1]] > _depths[face]; at--)
                _order[at] = _order[at - 1];
            _order[at] = face;
        }
    }

    private static float Radians(double degrees) => (float)(degrees * Math.PI / 180);
}
