namespace MonacoLabs.Presto.Lottie;

/// <summary>What a <see cref="LottieView"/> plays by itself while it is attached with a composition, set on <see cref="LottieView.Playback"/>.</summary>
public sealed record LottiePlayback
{
    /// <summary>The marker to play, ignoring case, or the whole composition when null.</summary>
    public string? Segment { get; init; }

    /// <summary>Whether it repeats forever.</summary>
    public bool Loop { get; init; } = true;

    /// <summary>Whether it plays the segment from its end to its start.</summary>
    public bool Reverse { get; init; }

    /// <summary>The playback speed, 1 being the composition's frame rate.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not above 0.</exception>
    public double Speed
    {
        get;
        init
        {
            LottieView.ThrowIfNotPositive(value);
            field = value;
        }
    } = 1;

    /// <summary>The thread to play on: <see cref="AnimationThread.UIThread"/> tweens <see cref="LottieView.Frame"/>, and the other two both mean the render thread.</summary>
    public AnimationThread Thread { get; init; } = AnimationThread.PreferCompositor;
}
