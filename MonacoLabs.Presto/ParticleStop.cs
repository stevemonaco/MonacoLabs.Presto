namespace MonacoLabs.Presto;

/// <summary>
/// A point of a <see cref="ParticleCurve"/> or <see cref="ParticleGradient"/>: the value at an age from 0 (birth) to 1
/// (death) and the ease into it from the stop before, linear when unset. Converts from an <c>(age, value)</c> or
/// <c>(age, value, ease)</c> tuple.
/// </summary>
public readonly record struct ParticleStop<T>(double Age, T Value, EaseValue Ease = default)
{
    /// <summary>A stop eased into linearly.</summary>
    public static implicit operator ParticleStop<T>((double Age, T Value) stop) => new(stop.Age, stop.Value);

    /// <summary>A stop with an ease into it.</summary>
    public static implicit operator ParticleStop<T>((double Age, T Value, EaseValue Ease) stop) => new(stop.Age, stop.Value, stop.Ease);
}
