using Avalonia.Animation;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.Composition.Animations;

namespace MonacoLabs.Presto.Compositor;

/// <summary>A compiled track that glyphs, words or lines play together: as a key frame animation started on each one's visual, or read by the glyphs' handlers on the render thread.</summary>
/// <param name="track">The whole run. Each piece plays it from its own delay, negative for one that is under way.</param>
/// <param name="brushes">The sampled brushes the values of a <see cref="CompositorTrackKind.Foreground"/> track point into.</param>
internal sealed class SharedTrack(CompiledTrack track, IReadOnlyList<IImmutableBrush?> brushes)
{
    private readonly CompiledTrack _track = track;
    private readonly string _property = track.Kind.ToString();
    private readonly TimeSpan _cycle = track.Duration < CompositorTracks.MinimumDuration ? CompositorTracks.MinimumDuration : track.Duration;
    private KeyFrameAnimation? _animation;

    public CompositorTrackKind Kind => _track.Kind;

    public IReadOnlyList<IImmutableBrush?> Brushes => brushes;

    public void Start(CompositionVisual visual, TimeSpan delay)
    {
        if (_animation?.Compositor != visual.Compositor)
            _animation = CompositorTracks.Build(visual, _track.Straightened());
        // Starting copies the animation, so the next piece can set a delay of its own.
        _animation.DelayTime = delay;
        visual.StartAnimation(_property, _animation);
    }

    public bool EndsBy(TimeSpan elapsed) => !_track.Forever && elapsed / _cycle >= _track.IterationCount;

    /// <summary>The key frames around <paramref name="elapsed"/> and the eased progress between them, as a <see cref="KeyFrameAnimation"/> finds them.</summary>
    public (double[] From, double[] To, double Progress) At(TimeSpan elapsed)
    {
        var values = _track.Values;
        if (elapsed <= TimeSpan.Zero)
            return (values[0], values[0], 0);
        if (EndsBy(elapsed))
            return (values[^1], values[^1], 0);

        var cycles = elapsed / _cycle;
        var position = cycles % 1;
        if (_track.Direction == PlaybackDirection.Alternate && (long)cycles % 2 != 0)
            position = 1 - position;

        var (next, progress) = _track.Find(position);
        return (values[next - 1], values[next], progress);
    }
}
