namespace MonacoLabs.Presto.Diagnostics;

/// <summary>What one <see cref="Engine.Update"/> did, recorded while <see cref="EngineDiagnostics.Enabled"/> is set.</summary>
public readonly record struct FrameStats
{
    internal FrameStats(double engineTime, double delta, TimeSpan updateDuration, int rootsTicked, int tweensRendered, int valuesStepped, int sinksFlushed)
    {
        EngineTime = engineTime;
        Delta = delta;
        UpdateDuration = updateDuration;
        RootsTicked = rootsTicked;
        TweensRendered = tweensRendered;
        ValuesStepped = valuesStepped;
        SinksFlushed = sinksFlushed;
    }

    /// <summary>The engine time of the update.</summary>
    public double EngineTime { get; init; }

    /// <summary>The engine's <see cref="Core.Clock.DeltaTime"/>.</summary>
    public double Delta { get; init; }

    /// <summary>Real time spent in the update.</summary>
    public TimeSpan UpdateDuration { get; init; }

    /// <summary>The root timers on the engine after the update.</summary>
    public int RootsTicked { get; init; }

    /// <summary>The tweens owned by the ticked roots, an upper bound on those that wrote a value.</summary>
    public int TweensRendered { get; init; }

    /// <summary>The moving <see cref="MotionValue"/>s that were stepped.</summary>
    public int ValuesStepped { get; init; }

    /// <summary>The motion value sinks flushed, such as the properties bound to a value.</summary>
    public int SinksFlushed { get; init; }
}
