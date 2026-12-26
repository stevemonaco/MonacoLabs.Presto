using SeedKey = (double X, double Y, double Rotate, double Scale, double ScaleX, double ScaleY, double Opacity, double Scrim);

namespace MonacoLabs.Presto.Compositor;

/// <summary>The tracks the targets of one compositor animation, or the members of one <see cref="Presence"/> batch, share, with the property values they were compiled from.</summary>
internal sealed class TrackCache : Dictionary<TrackKey, (OrderedDictionary<string, TweenValue> Properties, CompiledTrack[] Tracks)>;

/// <summary>
/// What compiled tracks depend on besides the property values: the builder played, where the target starts, and the timing
/// with the delay left out, except as <c>Delay</c> when a property has one of its own.
/// </summary>
internal readonly record struct TrackKey(
    AnimationBuilder? Builder,
    SeedKey Seed,
    object? Duration,
    object? Delay,
    object? Ease,
    object? PlaybackEase,
    Func<double, double> Modifier,
    double IterationDuration,
    double IterationCount,
    double LoopDelay,
    bool Alternate,
    bool Reversed,
    bool Waits,
    double WallClock);
