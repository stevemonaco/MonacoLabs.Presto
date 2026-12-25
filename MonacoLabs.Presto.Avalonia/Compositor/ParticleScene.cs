using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using MonacoLabs.Presto.Rendering;
using Kind = MonacoLabs.Presto.Compositor.ParticleShape.ShapeKind;
using Timer = MonacoLabs.Presto.Timer;

namespace MonacoLabs.Presto.Compositor;

/// <summary>
/// Emitted particles simulated by <see cref="ParticleSystem"/>s, and <see cref="ParticleFormation"/>s of particles held on
/// points, drawn on the render thread; each system or formation is dropped once its last particle dies.
/// </summary>
/// <remarks>
/// Particle positions are in canvas coordinates. Like a plain timer, the scene is the app's own drawing, so reduced motion
/// does not affect it; emitted particles cannot be sought or reversed.
/// </remarks>
public sealed class ParticleScene : CompositorScene
{
    // How many ms of travel a streak trails behind its particle.
    private const double StreakTime = 24;

    private readonly List<(ParticleSystem System, Action? Finished)> _systems = [];
    private readonly List<(ParticleFormation Formation, Action? Finished)> _formations = [];
    private readonly List<(ProjectileFlight Flight, Action Finished)> _flights = [];
    private readonly List<RoundedFill> _fills = [];
    private Timer? _timer;
    private bool _woke;

    /// <summary>The most particles alive across every system at once; further spawns are dropped.</summary>
    public int MaxLive { get; init; } = OperatingSystem.IsBrowser() || OperatingSystem.IsAndroid() || OperatingSystem.IsIOS() ? 1000 : 4000;

    /// <summary>The particles alive across every system and formation; read it on the render thread.</summary>
    public int Live
    {
        get
        {
            var live = 0;
            foreach (var (system, _) in _systems)
                live += system.Live;
            foreach (var (formation, _) in _formations)
                live += formation.Count;
            return live;
        }
    }

    /// <summary>
    /// Whether the renderer can draw a <see cref="ParticleShape.Blend"/> other than <see cref="Blend.Normal"/>; where it cannot,
    /// such particles draw as normal. True until a blended system has drawn and found otherwise; read it on the render thread.
    /// </summary>
    public bool SupportsBlending { get; private set; } = true;

    internal int SystemCount => _systems.Count;

    private bool IsEmpty => _systems.Count == 0 && _formations.Count == 0 && _flights.Count == 0;

    /// <summary>Starts a system emitting from <paramref name="origin"/>; call on the render thread, from a scene callback or <see cref="CompositorCanvas.Invoke{TScene}"/>.</summary>
    public ParticleSystem Add(EmitterParams parameters, Point origin) => Add(parameters, origin, null);

    /// <summary>As <see cref="Add(EmitterParams, Point)"/>, on the render thread too; <paramref name="finished"/> runs on the UI thread once the system is dropped.</summary>
    public ParticleSystem Add(EmitterParams parameters, Point origin, Action? finished) => Add(parameters, origin, finished, 0);

    /// <summary>As <see cref="Add(EmitterParams, Point, Action?)"/>, with the path's clock starting <paramref name="ahead"/> ms past its offset.</summary>
    internal ParticleSystem Add(EmitterParams parameters, Point origin, Action? finished, double ahead)
    {
        var system = new ParticleSystem(parameters, origin.X, origin.Y);
        Start(system, 0, finished, ahead);
        Wake();
        return system;
    }

    /// <summary>
    /// Places one particle of <paramref name="color"/>, a square <paramref name="size"/> DIPs wide, on each of
    /// <paramref name="points"/> in canvas coordinates, as far as <see cref="MaxLive"/> allows (beyond that, points are taken
    /// evenly across the list); each then springs back to its point when pushed.
    /// Call on the render thread, as <see cref="Add(EmitterParams, Point)"/>.
    /// </summary>
    public ParticleFormation AddFormation(IReadOnlyList<Point> points, Color color, double size = 3) => AddFormation(points, null, color, size, null, null);

    /// <inheritdoc/>
    protected override void OnAttached() =>
        _timer = Presto.CreateTimer(new TimerParams { Autoplay = !IsEmpty, OnUpdate = Step });

    /// <inheritdoc/>
    protected override void OnRender(ImmediateDrawingContext context, Size size)
    {
        IRenderBackend? backend = null;
        foreach (var (system, _) in _systems)
        {
            var shape = system.Params.Shape as ParticleShape ?? ParticleShape.Circle;
            if (shape.Blend != Blend.Normal)
            {
                backend ??= RenderBackends.For(context);
                SupportsBlending = backend.Supports(RenderFeature.Blending);
                if (SupportsBlending)
                {
                    DrawBlended(context, backend, system, shape);
                    continue;
                }
            }
            DrawParticles(context, system, shape);
        }
        foreach (var (formation, _) in _formations)
        {
            var side = formation.Size;
            foreach (ref readonly var dot in formation.Dots)
            {
                context.FillRectangle(Brush(formation.Color, dot.Opacity), new Rect(dot.X - side / 2, dot.Y - side / 2, side, side));
            }
        }
    }

    /// <summary>
    /// A formation whose particles start on <paramref name="starts"/>, when given, fading in; once every particle rests on its
    /// point, they fade out and <paramref name="settled"/> runs on the UI thread. <paramref name="finished"/> runs there once the formation is dropped.
    /// </summary>
    internal ParticleFormation AddFormation(IReadOnlyList<Point> points, IReadOnlyList<Point>? starts, Color color, double size, Action? settled, Action? finished)
    {
        var formation = new ParticleFormation(this, points, starts, color, size, settled);
        _formations.Add((formation, finished));
        Wake();
        return formation;
    }

    /// <summary>Launches a projectile, at once unless it has a delay; <paramref name="finished"/> runs on the UI thread once nothing of it is left.</summary>
    internal void Launch(ProjectileFlight flight, Action finished)
    {
        flight.Step(this, 0);
        _flights.Add((flight, finished));
        Wake();
    }

    /// <summary>Starts <paramref name="system"/> as if <paramref name="late"/> ms ago, its path's clock <paramref name="ahead"/> ms past its offset.</summary>
    internal void Start(ParticleSystem system, double late, Action? finished = null, double ahead = 0)
    {
        system.SpawnBudget = MaxLive - Live;
        system.Start(ahead);
        system.Step(late);
        _systems.Add((system, finished));
    }

    private void Wake()
    {
        if (_timer is not { Paused: true } timer)
            return;
        _woke = true;
        timer.Resume();
    }

    private void Step(Timer timer)
    {
        // The engine slept while the scene was empty, so its delta on the first frame after a wake spans the whole idle gap.
        var dt = _woke ? 0 : Engine.DeltaTime;
        _woke = false;
        var live = Live;
        for (var i = 0; i < _systems.Count; i++)
        {
            var (system, finished) = _systems[i];
            if (system.Paused)
                continue;
            var before = system.Live;
            system.SpawnBudget = MaxLive - live;
            system.Step(dt);
            live += system.Live - before;
            if (!system.IsFinished)
                continue;
            _systems.RemoveAt(i--);
            if (finished is not null)
                PostToUI(finished);
        }
        for (var i = 0; i < _formations.Count; i++)
        {
            var (formation, finished) = _formations[i];
            if (formation.Step(dt) is { } settled)
                PostToUI(settled);
            if (formation.Count > 0)
                continue;
            _formations.RemoveAt(i--);
            if (finished is not null)
                PostToUI(finished);
        }
        for (var i = 0; i < _flights.Count; i++)
        {
            var (flight, finished) = _flights[i];
            if (flight.Paused || !flight.Step(this, dt))
                continue;
            _flights.RemoveAt(i--);
            PostToUI(finished);
        }
        Invalidate();
        if (IsEmpty)
            timer.Pause();
    }

    private void DrawBlended(ImmediateDrawingContext context, IRenderBackend backend, ParticleSystem system, ParticleShape shape)
    {
        switch (shape.Kind)
        {
            case Kind.Bitmap:
                using (new PushedBlend(RenderBackends.ForBitmaps(context), shape.Blend))
                    DrawParticles(context, system, shape);
                break;
            case Kind.Glyph:
                DrawParticles(context, system, shape, backend);
                break;
            default:
                var mixed = IsMixed(system.Params);
                var flutter = system.Params.Flutter != 0;
                _fills.Clear();
                foreach (ref readonly var particle in system.Particles)
                {
                    var (box, radius) = Outline(shape, particle);
                    _fills.Add(new(Placement(shape.Kind, particle, flutter), box, radius, ColorOf(particle, mixed), particle.Opacity, shape.Falloff));
                }
                backend.Fill(CollectionsMarshal.AsSpan(_fills), shape.Blend);
                break;
        }
    }

    private void DrawParticles(ImmediateDrawingContext context, ParticleSystem system, ParticleShape shape, IRenderBackend? layers = null)
    {
        var mixed = IsMixed(system.Params);
        var flutter = system.Params.Flutter != 0;
        foreach (ref readonly var particle in system.Particles)
        {
            var brush = Brush(ColorOf(particle, mixed), particle.Opacity, shape.Falloff);
            using (context.PushPreTransform(Placement(shape.Kind, particle, flutter)))
            {
                if (layers is null)
                {
                    Draw(context, shape, particle, brush);
                    continue;
                }
                // The clip bounds the layer, which would otherwise be as large as the scene.
                using (context.PushClip(new Rect(default(Size)).Inflate(ParticleShape.GlyphFontSize)))
                using (new PushedBlend(layers, shape.Blend))
                    Draw(context, shape, particle, brush);
            }
        }
    }

    private static Matrix Placement(Kind kind, in ParticleState particle, bool flutter)
    {
        var translation = Matrix.CreateTranslation(particle.X, particle.Y);
        if (kind == Kind.Streak)
            return Matrix.CreateRotation(Math.Atan2(particle.VelocityY, particle.VelocityX)) * translation;
        var scale = kind == Kind.Glyph ? particle.Size / ParticleShape.GlyphFontSize : 1;
        var scaleX = flutter ? scale * Math.Cos(particle.FlutterPhase) : scale;
        return Matrix.CreateScale(scaleX, scale) * Matrix.CreateRotation(Utils.DegToRad(particle.Rotation)) * translation;
    }

    private static void Draw(ImmediateDrawingContext context, ParticleShape shape, in ParticleState particle, IImmutableBrush brush)
    {
        switch (shape.Kind)
        {
            case Kind.Circle:
                context.DrawEllipse(brush, null, default, particle.Size / 2, particle.Size / 2);
                break;
            case Kind.Glyph:
                var text = shape.Text!;
                text.Draw(context, shape.Character, new Point(-text.Measure(shape.Character) / 2, -text.Height / 2), brush);
                break;
            case Kind.Bitmap:
                shape.DrawImage(context, particle.Size, particle.Opacity);
                break;
            default:
                var (box, radius) = Outline(shape, particle);
                context.FillRectangle(brush, box, (float)radius);
                break;
        }
    }

    private static (Rect Box, double Radius) Outline(ParticleShape shape, in ParticleState particle)
    {
        var size = particle.Size;
        if (shape.Kind == Kind.Streak)
        {
            var speed = Math.Sqrt((particle.VelocityX * particle.VelocityX) + (particle.VelocityY * particle.VelocityY));
            var length = Math.Max(size, speed * StreakTime);
            return (new Rect(-length, -size / 2, length, size), size / 2);
        }
        return (new Rect(-size / 2, -size / 2, size, size), shape.Kind == Kind.Circle ? size / 2 : shape.Radius);
    }

    private static bool IsMixed(EmitterParams parameters) => parameters is { ColorOverLife: not null } or { ColorMix: not null, EndColor: not null };

    private static Color ColorOf(in ParticleState particle, bool mixed) => mixed ? Quantize(particle.Color.ToAvalonia()) : particle.Color.ToAvalonia();

    // A color mixed or ramped over life takes a new value every frame, so it is coarsened to 4 bits per channel to reuse its brushes.
    private static Color Quantize(Color color) => Color.FromArgb(Quantize(color.A), Quantize(color.R), Quantize(color.G), Quantize(color.B));

    private static byte Quantize(byte channel) => (byte)((channel + 8) / 17 * 17);
}
