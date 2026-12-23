namespace MonacoLabs.Presto;

/// <summary>A path a <see cref="ParticleSystem"/> moves its origin along while it steps, set as <see cref="EmitterParams.Along"/>.</summary>
/// <param name="Path">The path, in the same coordinates as the system's origin.</param>
/// <param name="Duration">Milliseconds from one end to the other, per lap; after the last lap the origin stays at the end.</param>
/// <param name="Ease">Shapes the progress along the path's length, on each lap; linear when unset.</param>
/// <param name="AlignAngle">Measures <see cref="EmitterParams.Angle"/> from the path's heading, so 180 points backwards, and turns <see cref="EmitterParams.Attached"/> particles with it.</param>
public sealed record EmitterPath(MotionPath Path, double Duration, EaseValue Ease = default, bool AlignAngle = false)
{
    /// <summary>Laps run after the first, as a timer's <c>Loop</c> counts them; <c>true</c> laps forever. On an open path the origin jumps back to the start at each lap's end.</summary>
    public LoopCount Loop { get; init; }

    /// <summary>Milliseconds into the path (or its first lap) its clock starts at; finite and not negative.</summary>
    public double Offset { get; init; }
}
