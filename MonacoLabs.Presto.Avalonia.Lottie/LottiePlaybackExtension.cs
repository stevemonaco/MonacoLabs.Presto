using Avalonia.Markup.Xaml;

namespace MonacoLabs.Presto.Lottie;

/// <summary><c>{presto:LottiePlayback}</c>: a <see cref="LottiePlayback"/> for <see cref="LottieView.Playback"/>.</summary>
public sealed class LottiePlaybackExtension : MarkupExtension
{
    /// <inheritdoc cref="LottiePlayback.Segment"/>
    public string? Segment { get; set; }

    /// <inheritdoc cref="LottiePlayback.Loop"/>
    public bool Loop { get; set; } = true;

    /// <inheritdoc cref="LottiePlayback.Reverse"/>
    public bool Reverse { get; set; }

    /// <summary>The playback speed, 1 being the composition's frame rate.</summary>
    public double Speed { get; set; } = 1;

    /// <inheritdoc cref="LottiePlayback.Thread"/>
    public AnimationThread Thread { get; set; } = AnimationThread.PreferCompositor;

    /// <inheritdoc/>
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new LottiePlayback { Segment = Segment, Loop = Loop, Reverse = Reverse, Speed = Speed, Thread = Thread };
}
