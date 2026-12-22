namespace MonacoLabs.Presto;

/// <summary>A path a <see cref="ParticleSystem"/> moves its origin along while it steps, set as <see cref="EmitterParams.Along"/>.</summary>
/// <param name="Path">The path, in the same coordinates as the system's origin.</param>
/// <param name="Duration">Milliseconds from one end to the other; the origin then stays at the end.</param>
/// <param name="Ease">Shapes the progress along the path's length; linear when unset.</param>
/// <param name="AlignAngle">Measures <see cref="EmitterParams.Angle"/> from the path's heading, so 180 points backwards, and turns <see cref="EmitterParams.Attached"/> particles with it.</param>
public sealed record EmitterPath(MotionPath Path, double Duration, EaseValue Ease = default, bool AlignAngle = false);
