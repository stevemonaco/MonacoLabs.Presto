using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Compositor;
using Timer = MonacoLabs.Presto.Timer;

namespace PrestoGallery.Showcase.Pages;

/// <summary>
/// A cube with no 3D renderer under it: <see cref="CubeGeometry"/> projects it, and each face is a flat square drawn under
/// a perspective matrix, on the render thread. Everything that moves is a number on a <see cref="Rig"/> or a <see cref="Face"/>.
/// </summary>
public sealed class CubeScene : CompositorScene
{
    /// <summary>The turn the cube settles into, in degrees a second.</summary>
    public const double IdleSpin = 32;

    /// <summary>How far <see cref="Explode"/> lifts each face, as a share of the cube's side.</summary>
    public const double Apart = .36;

    internal const double MaxPitch = 78;

    private const double Stroke = 2.2;
    private const double HoverTilt = 2.5;
    private const double HoverRise = .035;
    private const double MaxSpin = 900;
    private const double StaleAfterMs = 90;
    private const int Levels = 32;

    private static readonly Rect Square = new(0, 0, CubeGeometry.FaceSize, CubeGeometry.FaceSize);
    private static readonly string[] Letters = ["P", "R", "E", "S", "T", "O"];

    private static readonly (Color From, Color To)[] Tints =
    [
        (Palette.Accent.Color, Palette.Violet.Color),
        (Palette.Aqua.Color, Palette.Accent.Color),
        (Palette.Violet.Color, Palette.Rose.Color),
        (Palette.Rose.Color, Palette.Coral.Color),
        (Palette.Amber.Color, Palette.Coral.Color),
        (Palette.AccentDim.Color, Palette.AccentDeep.Color),
    ];

    private readonly CubeGeometry _geometry = new();
    private readonly Rig _rig;
    private readonly Face[] _faces;
    private readonly double[] _lifts = new double[CubeGeometry.FaceCount];
    private readonly IReadOnlyList<Bitmap> _pictures;
    private readonly bool _reduced;

    private readonly SceneText _text = new(132);
    private readonly Point[] _letterOrigins;
    private readonly IImmutableBrush?[] _tintBrushes = new IImmutableBrush?[CubeGeometry.FaceCount * (Levels + 1)];
    private readonly IImmutableBrush?[] _glossBrushes = new IImmutableBrush?[Levels + 1];
    private readonly IImmutableBrush?[] _floorBrushes = new IImmutableBrush?[Levels + 1];
    private readonly Dictionary<(byte Alpha, int Width, bool Glow), ImmutablePen> _pens = [];

    private readonly VelocityTracker _yawVelocity = new();
    private readonly VelocityTracker _pitchVelocity = new();
    private double _dragYaw;
    private double _dragPitch;
    private double _turnedAt;

    private Timeline? _build;
    private Animation? _spin;
    private Animation? _coast;

    static CubeScene()
    {
        Presto.RegisterTarget<Rig>();
        Presto.RegisterTarget<Face>();
    }

    /// <summary>Creates the scene on the UI thread, showing <paramref name="look"/> with one picture for each face.</summary>
    /// <param name="reduced">Whether the cube starts built and still, and turns only when dragged.</param>
    public CubeScene(CubeLook look, IReadOnlyList<Bitmap> pictures, bool reduced)
    {
        Look = look;
        _pictures = pictures;
        _reduced = reduced;
        _rig = new Rig
        {
            Edge = look.Edge, Hidden = look.Hidden, Fill = look.Fill, Shade = look.Shade,
            Picture = look.Picture, Gloss = look.Gloss, Glow = look.Glow,
            Trace = reduced ? 1 : 0,
        };
        _faces = [.. Enumerable.Range(0, CubeGeometry.FaceCount).Select(_ => new Face { Opacity = reduced ? 1 : 0 })];
        _letterOrigins = [.. Letters.Select(letter => new Point((CubeGeometry.FaceSize - _text.Measure(letter)) / 2, (CubeGeometry.FaceSize - _text.Height) / 2))];
    }

    /// <summary>The look last shown.</summary>
    public CubeLook Look { get; private set; }

    /// <summary>Whether a drag holds the cube.</summary>
    public bool Held { get; private set; }

    internal Rig State => _rig;

    internal IReadOnlyList<Face> Faces => _faces;

    /// <inheritdoc/>
    protected override void OnAttached()
    {
        Presto.CreateTimer(new TimerParams { OnUpdate = Step });
        if (_reduced)
            return;
        Presto.Animate(_rig, new() { ["Hover"] = new double[] { -1, 1 }, Duration = 2600, Ease = Eases.InOutSine, Loop = true, Alternate = true });
        Build();
    }

    #region snippet CubeBuild
    /// <summary>Draws the edges on in three waves, fills the faces one after another and starts the turn; call it on the render thread.</summary>
    public void Build()
    {
        _build?.Cancel();
        foreach (var face in _faces)
            face.Opacity = 0;
        if (_reduced)
        {
            Presto.Animate(_faces, new() { ["Opacity"] = 1, Duration = 200, Ease = Eases.OutCubic });
            return;
        }
        _spin?.Cancel();
        _rig.Trace = 0;

        _build = Presto.CreateTimeline()
            .Add(_rig, new() { ["Trace"] = 1, Duration = 1300, Ease = Eases.InOutCubic })
            .Add(_faces, new()
            {
                ["Opacity"] = 1,
                ["Lift"] = new TweenParams[] { new() { To = .14, Duration = 170 }, new() { To = 0, Duration = 560, Ease = Eases.OutBack(2.2) } },
                Duration = 730,
                Delay = Presto.Stagger(80),
                Ease = Eases.OutQuad,
            }, "-=350");
        _spin = Presto.Animate(_rig, new() { ["Spin"] = new double[] { 0, IdleSpin }, Duration = 1800, Ease = Eases.InOutSine });
    }
    #endregion

    #region snippet CubeLook
    /// <summary>Fades the cube into <paramref name="look"/>; call it on the render thread.</summary>
    public void Show(CubeLook look)
    {
        Look = look;
        Presto.Animate(_rig, new()
        {
            ["Edge"] = look.Edge,
            ["Hidden"] = look.Hidden,
            ["Fill"] = look.Fill,
            ["Shade"] = look.Shade,
            ["Picture"] = look.Picture,
            ["Gloss"] = look.Gloss,
            ["Glow"] = look.Glow,
            Duration = _reduced ? 150 : 650,
            Ease = Eases.InOutCubic,
        });
    }

    /// <summary>Lifts the faces off the cube, or sets them back, one after another on a spring; call it on the render thread.</summary>
    public void Explode(bool apart) => Presto.Animate(_faces, _reduced
        ? new() { ["Lift"] = apart ? Apart : 0, Duration = 200, Ease = Eases.OutCubic }
        : new() { ["Lift"] = apart ? Apart : 0, Delay = Presto.Stagger(60), Ease = Eases.Spring(bounce: .45, duration: 900) });
    #endregion

    /// <summary>Moves the eye to <paramref name="distance"/> bounding radii from the cube; call it on the render thread.</summary>
    public void Dolly(double distance)
    {
        _rig.Distance = distance;
        Invalidate();
    }

    /// <summary>Stops the cube under the pointer; call it on the render thread.</summary>
    public void Grab()
    {
        Held = true;
        _spin?.Cancel();
        _coast?.Cancel();
        _rig.Spin = 0;
        (_dragYaw, _dragPitch) = (0, 0);
        _yawVelocity.Reset();
        _pitchVelocity.Reset();
        _yawVelocity.Add(0, Now);
        _pitchVelocity.Add(0, Now);
    }

    /// <summary>Turns the held cube so that its near side follows a pointer that moved by <paramref name="by"/> DIPs; call it on the render thread.</summary>
    public void Turn(Vector by)
    {
        if (!Held)
            return;
        var degrees = 180 / (Math.PI * Math.Max(1, CubeGeometry.RadiusFor(Size)));
        _dragYaw += by.X * degrees;
        _dragPitch -= by.Y * degrees;
        _rig.Yaw += by.X * degrees;
        _rig.Pitch = Math.Clamp(_rig.Pitch - (by.Y * degrees), -MaxPitch, MaxPitch);
        _yawVelocity.Add(_dragYaw, Now);
        _pitchVelocity.Add(_dragPitch, Now);
        _turnedAt = Now;
        Invalidate();
    }

    #region snippet CubeRelease
    /// <summary>Lets go: the throw becomes the cube's turn, which eases back to <see cref="IdleSpin"/>, and its tilt coasts to rest; call it on the render thread.</summary>
    public void Release()
    {
        if (!Held)
            return;
        Held = false;
        if (_reduced)
            return;
        var thrown = Now - _turnedAt < StaleAfterMs;
        var spin = thrown ? Math.Clamp(_yawVelocity.Velocity * 1000, -MaxSpin, MaxSpin) : 0;
        _spin = Presto.Animate(_rig, new() { ["Spin"] = new double[] { spin, spin < 0 ? -IdleSpin : IdleSpin }, Duration = 1800, Ease = Eases.OutCubic });
        if (!thrown)
            return;
        _coast = Presto.Animate(_rig, new() { ["Pitch"] = new Inertia(_pitchVelocity.Velocity) { Min = -MaxPitch, Max = MaxPitch, TimeConstant = 220 } });
    }
    #endregion

    /// <inheritdoc/>
    protected override void OnRender(ImmediateDrawingContext context, Size size)
    {
        for (var i = 0; i < _faces.Length; i++)
            _lifts[i] = _faces[i].Lift;
        var radius = CubeGeometry.RadiusFor(size);
        _geometry.Update(size, _rig.Yaw, _rig.Pitch + (_rig.Hover * HoverTilt), _rig.Distance, _rig.Hover * radius * HoverRise, _lifts);

        // The pool of light stays on the floor and tightens as the cube rises off it.
        var center = _geometry.Center;
        var floor = new Point(size.Width / 2, (size.Height * CubeGeometry.Middle) + (radius * 1.14));
        var pool = Math.Min(1, _rig.Trace * 1.5) * ((.55 * _rig.Glow) + (.3 * _rig.Fill)) * (1 - (.12 * _rig.Hover));
        var spread = radius * (1.3 - (.07 * _rig.Hover));
        if (pool > 0)
            context.DrawEllipse(Floor(pool), null, floor, spread, spread * .16);

        // The farthest face first: for one convex solid that order is exact, so nothing needs a depth buffer.
        foreach (var face in _geometry.Order)
        {
            Fill(context, face);
            Outline(context, face, glow: false);
        }

        if (_rig.Glow <= 0 || _rig.Edge <= 0)
            return;
        using (context.PushClip(new Rect(center.X - (radius * 2), center.Y - (radius * 2), radius * 4, radius * 4)))
        using (PushBlend(context, Blend.Add))
        {
            foreach (var face in _geometry.Order)
                Outline(context, face, glow: true);
        }
    }

    #region snippet CubeFace
    private void Fill(ImmediateDrawingContext context, int face)
    {
        var opacity = _rig.Fill * _faces[face].Opacity;
        if (opacity < .004)
            return;
        // One matrix carries the flat square onto the face, so a gradient, a letter and a bitmap all foreshorten with it.
        using var onFace = context.PushPreTransform(_geometry.Matrix(face));
        if (_rig.Picture < 1)
            context.FillRectangle(Tint(face, opacity), Square);
        if (_rig.Picture > 0)
        {
            using var faded = context.PushOpacity(opacity * _rig.Picture, Square);
            context.DrawBitmap(_pictures[face], Square);
        }
        context.FillRectangle(Brush(Colors.Black, opacity * _rig.Shade * (1 - _geometry.Lit(face))), Square);
        if (_rig.Picture < 1)
            _text.Draw(context, Letters[face], _letterOrigins[face], Brush(Colors.White, .9 * opacity * (1 - _rig.Picture)));
        var sheen = _rig.Gloss * (.25 + (.75 * _geometry.Gleam(face))) * Math.Min(1, opacity * 3);
        if (_geometry.Facing(face) && sheen > .004)
            context.FillRectangle(Gloss(sheen), Square);
    }
    #endregion

    private void Outline(ImmediateDrawingContext context, int face, bool glow)
    {
        var strength = _rig.Edge * (_geometry.Facing(face) ? 1 : _rig.Hidden) * (glow ? .3 * _rig.Glow : 1);
        if (strength < .004)
            return;
        for (var k = 0; k < 4; k++)
        {
            var traced = Math.Clamp((_rig.Trace * 3) - CubeGeometry.Wave(face, k), 0, 1);
            if (traced <= 0)
                continue;
            var (from, to) = CubeGeometry.TracedForward(face, k)
                ? (_geometry.Corner(face, k), _geometry.Corner(face, k + 1))
                : (_geometry.Corner(face, k + 1), _geometry.Corner(face, k));
            var near = _geometry.EdgeDepth(face, k);
            // Two faces draw every edge, so each draws the opacity that makes the pair the one asked for.
            var alpha = 1 - Math.Sqrt(1 - Math.Min(1, strength * (.45 + (.55 * near))));
            var width = Stroke * (.7 + (.6 * near)) * (glow ? 5 : 1);
            context.DrawLine(Pen(alpha, width, glow), from, from + ((to - from) * traced));
        }
    }

    private void Step(Timer timer)
    {
        if (_rig.Spin != 0)
            _rig.Yaw = (_rig.Yaw + (_rig.Spin * timer.DeltaTime / 1000)) % 360;
    }

    private IImmutableBrush Tint(int face, double opacity)
    {
        var level = Level(opacity);
        return _tintBrushes[(face * (Levels + 1)) + level] ??= new ImmutableLinearGradientBrush(
            [new(0, Tints[face].From), new(1, Tints[face].To)], level / (double)Levels,
            startPoint: RelativePoint.TopLeft, endPoint: RelativePoint.BottomRight);
    }

    private IImmutableBrush Gloss(double strength)
    {
        var level = Level(strength);
        return _glossBrushes[level] ??= new ImmutableLinearGradientBrush(
            [new(0, Color.FromArgb(150, 255, 255, 255)), new(.6, Color.FromArgb(0, 255, 255, 255))], level / (double)Levels,
            startPoint: RelativePoint.TopLeft, endPoint: RelativePoint.BottomRight);
    }

    private IImmutableBrush Floor(double strength)
    {
        var level = Level(strength);
        var glow = Palette.Accent.Color;
        return _floorBrushes[level] ??= new ImmutableRadialGradientBrush(
            [new(0, Color.FromArgb(150, glow.R, glow.G, glow.B)), new(1, Color.FromArgb(0, glow.R, glow.G, glow.B))], level / (double)Levels,
            radiusX: RelativeScalar.Middle, radiusY: RelativeScalar.Middle);
    }

    private ImmutablePen Pen(double alpha, double width, bool glow)
    {
        var key = ((byte)Math.Round(Math.Clamp(alpha, 0, 1) * 255), (int)Math.Round(width * 4), glow);
        if (_pens.TryGetValue(key, out var pen))
            return pen;
        var color = glow ? Palette.Accent.Color : Palette.AccentPale.Color;
        return _pens[key] = new ImmutablePen(new ImmutableSolidColorBrush(color, key.Item1 / 255d), key.Item2 / 4d, lineCap: PenLineCap.Round);
    }

    private static int Level(double value) => (int)Math.Round(Math.Clamp(value, 0, 1) * Levels);

    /// <summary>The cube as a whole: where it faces, how fast it turns, how much of it is drawn and the numbers of its <see cref="CubeLook"/>.</summary>
    internal sealed class Rig
    {
        public double Yaw { get; set; } = -34;

        public double Pitch { get; set; } = -24;

        /// <summary>The eye's distance in bounding radii; below 2 the near corner bulges, above 8 the cube is all but flat.</summary>
        public double Distance { get; set; } = 3.4;

        /// <summary>The turn about the vertical axis, in degrees a second.</summary>
        public double Spin { get; set; }

        /// <summary>Where the cube is in its float, from -1 at the bottom to 1 at the top.</summary>
        public double Hover { get; set; }

        /// <summary>How much of the edges is drawn, 0 to 1, in three waves from the front top left corner.</summary>
        public double Trace { get; set; } = 1;

        public double Edge { get; set; }

        public double Hidden { get; set; }

        public double Fill { get; set; }

        public double Shade { get; set; }

        public double Picture { get; set; }

        public double Gloss { get; set; }

        public double Glow { get; set; }
    }

    /// <summary>One face: how far it stands off the cube, as a share of the side, and how much of its fill shows.</summary>
    internal sealed class Face
    {
        public double Lift { get; set; }

        public double Opacity { get; set; } = 1;
    }
}
