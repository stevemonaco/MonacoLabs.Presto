namespace MonacoLabs.Presto;

/// <summary>The validated stops of a <see cref="ParticleCurve"/> or <see cref="ParticleGradient"/>, equal to another track by their values.</summary>
internal sealed class ParticleTrack<T>
{
    private readonly Ease[] _eases;

    public ParticleTrack(ReadOnlySpan<ParticleStop<T>> stops)
    {
        if (stops.IsEmpty)
            throw new ArgumentException("At least one stop is needed.", nameof(stops));
        Stops = stops.ToArray();
        _eases = new Ease[stops.Length];
        var previous = 0.0;
        for (var i = 0; i < stops.Length; i++)
        {
            var age = stops[i].Age;
            if (!(age >= previous && age <= 1))
                throw new ArgumentException($"Stop {i} is at age {age}; ages must run from 0 to 1 without decreasing.", nameof(stops));
            previous = age;
            _eases[i] = stops[i].Ease.Resolve(this, 0, 1, out _);
        }
    }

    public ParticleStop<T>[] Stops { get; }

    /// <summary>Finds the values either side of <paramref name="age"/>, the same one twice outside the stops, and returns the eased progress between them.</summary>
    public double Locate(double age, out T from, out T to)
    {
        var last = Stops.Length - 1;
        var next = 0;
        while (next <= last && age >= Stops[next].Age)
            next++;
        // The last stop's exact age ends its segment, eased, unless that segment is a step.
        if (next > last && last > 0 && age == Stops[last].Age && Stops[last - 1].Age < age)
            next = last;
        ref readonly var a = ref Stops[Math.Max(next - 1, 0)];
        ref readonly var b = ref Stops[Math.Min(next, last)];
        from = a.Value;
        to = b.Value;
        return next == 0 || next > last ? 0 : _eases[next]((age - a.Age) / (b.Age - a.Age));
    }

    public override bool Equals(object? obj) => obj is ParticleTrack<T> other && Stops.AsSpan().SequenceEqual(other.Stops);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var stop in Stops)
            hash.Add(stop);
        return hash.ToHashCode();
    }
}
