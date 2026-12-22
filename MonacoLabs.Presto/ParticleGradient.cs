using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto;

/// <summary>A color over a particle's life through stops, mixed channel by channel with straight alpha.</summary>
public sealed record ParticleGradient
{
    private readonly ParticleTrack<PrestoColor> _track;

    /// <summary>Creates a ramp through stops of non-decreasing age, which clamp and step as those of <see cref="ParticleCurve.Through"/> do.</summary>
    /// <exception cref="ArgumentException">There are no stops, or an age is outside 0-1 or below the one before it.</exception>
    public ParticleGradient(params ReadOnlySpan<ParticleStop<PrestoColor>> stops) => _track = new(stops);

    /// <summary>The color at <paramref name="age"/>, from 0 at birth to 1 at death.</summary>
    public PrestoColor At(double age)
    {
        var progress = _track.Locate(age, out var from, out var to);
        return PrestoColor.MixStraight(from, to, progress);
    }
}
