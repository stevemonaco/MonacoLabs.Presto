namespace MonacoLabs.Presto;

/// <summary>A value over a particle's life: from one value at birth to another at death, or <see cref="Through"/> several stops.</summary>
public sealed record ParticleCurve
{
    private readonly ParticleTrack<double> _track;

    /// <summary>Creates a curve; the ease is resolved once here, and a <see cref="Spring"/>'s settling duration is ignored.</summary>
    public ParticleCurve(double from, double to, EaseValue ease = default) : this([new(0, from), new(1, to, ease)])
    {
    }

    private ParticleCurve(ReadOnlySpan<ParticleStop<double>> stops) => _track = new(stops);

    /// <summary>
    /// Creates a curve through stops of non-decreasing age, as in <c>Through((0, 2), (0.25, 9, "outQuad"), (1, 3))</c>. It
    /// holds the first value before the first stop and the last value after the last; two stops at one age make a step.
    /// </summary>
    /// <exception cref="ArgumentException">There are no stops, or an age is outside 0-1 or below the one before it.</exception>
    public static ParticleCurve Through(params ReadOnlySpan<ParticleStop<double>> stops) => new(stops);

    /// <summary>The stops the curve runs through.</summary>
    public IReadOnlyList<ParticleStop<double>> Stops => _track.Stops;

    /// <summary>The first stop's value.</summary>
    public double From => _track.Stops[0].Value;

    /// <summary>The last stop's value.</summary>
    public double To => _track.Stops[^1].Value;

    /// <summary>The ease into the last stop; linear when unset.</summary>
    public EaseValue Ease
    {
        get => _track.Stops[^1].Ease;
        init => _track = new([.. _track.Stops[..^1], _track.Stops[^1] with { Ease = value }]);
    }

    /// <summary>The value at <paramref name="age"/>, from 0 at birth to 1 at death.</summary>
    public double At(double age)
    {
        var progress = _track.Locate(age, out var from, out var to);
        return from + (to - from) * progress;
    }
}
