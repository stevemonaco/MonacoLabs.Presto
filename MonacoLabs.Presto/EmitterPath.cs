namespace MonacoLabs.Presto;

/// <summary>A path a <see cref="ParticleSystem"/> moves its origin along while it steps, set as <see cref="EmitterParams.Along"/>.</summary>
public sealed record EmitterPath
{
    /// <summary>The path, in the same coordinates as the system's origin.</summary>
    public required MotionPath Path { get; init; }

    /// <summary>Milliseconds from one end to the other, per lap; after the last lap the origin stays at the end.</summary>
    public required double Duration { get; init; }

    /// <summary>Shapes the progress along the path's length, on each lap; linear when unset.</summary>
    public EaseValue Ease { get; init; }

    /// <summary>Measures <see cref="EmitterParams.Angle"/> from the path's heading, so 180 points backwards, and turns <see cref="EmitterParams.Attached"/> particles with it.</summary>
    public bool AlignAngle { get; init; }

    /// <summary>Laps run after the first, as a timer's <c>Loop</c> counts them; <c>true</c> laps forever. On an open path the origin jumps back to the start at each lap's end.</summary>
    public LoopCount Loop { get; init; }

    /// <summary>Milliseconds into the path (or its first lap) its clock starts at; finite and not negative.</summary>
    public double Offset { get; init; }
}
