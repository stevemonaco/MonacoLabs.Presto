using Avalonia;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto;

/// <summary>Starts particle effects in a <see cref="CompositorCanvas"/> of the app's own.</summary>
public static class CompositorCanvasExtensions
{
    /// <summary>Starts particles at <paramref name="origin"/>, in canvas coordinates, in the canvas's <see cref="ParticleScene"/>.</summary>
    /// <inheritdoc cref="Emit(CompositorCanvas, IReadOnlyList{ValueTuple{EmitterParams, Point}})" path="/*[not(self::summary)]"/>
    public static ParticleEffect Emit(this CompositorCanvas canvas, EmitterParams parameters, Point origin) => canvas.Emit([(parameters, origin)]);

    /// <summary>Starts each emitter at its origin, in canvas coordinates, in the canvas's <see cref="ParticleScene"/>, as one effect.</summary>
    /// <remarks>
    /// Call it on the UI thread. A canvas with no scene is given a new <see cref="ParticleScene"/>, and one outside the visual
    /// tree starts the particles when it attaches. Reduced motion does not affect them.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The canvas's <see cref="CompositorCanvas.Scene"/> is not a <see cref="ParticleScene"/>.</exception>
    public static ParticleEffect Emit(this CompositorCanvas canvas, IReadOnlyList<(EmitterParams Params, Point Origin)> emitters)
    {
        canvas.Scene ??= new ParticleScene();
        if (canvas.Scene is not ParticleScene) throw new InvalidOperationException("Particles can only be emitted into a CompositorCanvas whose Scene is a ParticleScene.");
        return emitters.Count == 0 ? new ParticleEffect() : new ParticleEffect(canvas, emitters);
    }
}
