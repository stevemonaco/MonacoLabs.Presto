using Avalonia;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto;

/// <summary>Starts particle effects in a <see cref="CompositorCanvas"/> of the app's own.</summary>
public static class CompositorCanvasExtensions
{
    /// <summary>Starts particles at <paramref name="origin"/>, in canvas coordinates, in the canvas's <see cref="ParticleScene"/>.</summary>
    /// <inheritdoc cref="Emit(CompositorCanvas, IReadOnlyList{ValueTuple{EmitterParams, Point}}, ParticleEffect?)" path="/*[not(self::summary)]"/>
    public static ParticleEffect Emit(this CompositorCanvas canvas, EmitterParams parameters, Point origin, ParticleEffect? inStepWith = null) =>
        canvas.Emit([(parameters, origin)], inStepWith);

    /// <summary>Starts each emitter at its origin, in canvas coordinates, in the canvas's <see cref="ParticleScene"/>, as one effect.</summary>
    /// <remarks>
    /// Call it on the UI thread. A canvas with no scene is given a new <see cref="ParticleScene"/>, and one outside the visual
    /// tree starts the particles when it attaches. Reduced motion does not affect them.
    /// Given <c>inStepWith</c>, an effect of this canvas, each emitter riding <see cref="EmitterParams.Along"/> starts its path's
    /// clock at the <see cref="ParticleSystem.PathTime"/> of that effect's first emitter on a path, read on the render thread as it
    /// starts, plus its own <see cref="EmitterPath.Offset"/>; given a complete effect or one with no emitter on a path, at the offset.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The canvas's <see cref="CompositorCanvas.Scene"/> is not a <see cref="ParticleScene"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="inStepWith"/> is an effect of another canvas.</exception>
    public static ParticleEffect Emit(this CompositorCanvas canvas, IReadOnlyList<(EmitterParams Params, Point Origin)> emitters, ParticleEffect? inStepWith = null)
    {
        if (inStepWith?.Canvas is { } other && other != canvas)
            throw new ArgumentException("An effect can only be emitted in step with one of the same canvas.", nameof(inStepWith));
        EnsureParticleScene(canvas);
        return emitters.Count == 0 ? new ParticleEffect() : new ParticleEffect(canvas, emitters, inStepWith: inStepWith);
    }

    /// <summary>Launches <paramref name="projectile"/> in the canvas's <see cref="ParticleScene"/>, as an effect that completes once its head, trail and impact are gone.</summary>
    /// <inheritdoc cref="Launch(CompositorCanvas, IEnumerable{ProjectileParams}, Action{ProjectileParams}?)" path="/*[not(self::summary)]"/>
    public static ParticleEffect Launch(this CompositorCanvas canvas, ProjectileParams projectile, Action<ProjectileParams>? arrived = null) =>
        canvas.Launch([projectile], arrived);

    /// <summary>Launches each projectile in the canvas's <see cref="ParticleScene"/>, as one effect that completes once every head, trail and impact is gone.</summary>
    /// <remarks>
    /// Call it on the UI thread; the canvas and reduced motion are treated as by <see cref="Emit(CompositorCanvas, EmitterParams, Point, ParticleEffect?)"/>.
    /// <paramref name="arrived"/> runs on the UI thread as each head lands, with its projectile. <see cref="ParticleEffect.Stop"/>
    /// drops the projectiles still in their delay and ends the trails, while the heads already flying go on to land.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The canvas's <see cref="CompositorCanvas.Scene"/> is not a <see cref="ParticleScene"/>.</exception>
    /// <exception cref="ArgumentException">
    /// A projectile has neither a path nor both end points, a duration or delay out of range, a trail that sets
    /// <see cref="EmitterParams.Along"/> or <see cref="EmitterParams.Attached"/>, or an impact that emits forever.
    /// </exception>
    public static ParticleEffect Launch(this CompositorCanvas canvas, IEnumerable<ProjectileParams> projectiles, Action<ProjectileParams>? arrived = null)
    {
        EnsureParticleScene(canvas);
        ProjectileFlight[] flights = [.. projectiles.Select(projectile => new ProjectileFlight(projectile))];
        return flights.Length == 0 ? new ParticleEffect() : new ParticleEffect(canvas, flights, arrived);
    }

    private static void EnsureParticleScene(CompositorCanvas canvas)
    {
        canvas.Scene ??= new ParticleScene();
        if (canvas.Scene is not ParticleScene)
            throw new InvalidOperationException("Particles can only be emitted into a CompositorCanvas whose Scene is a ParticleScene.");
    }
}
