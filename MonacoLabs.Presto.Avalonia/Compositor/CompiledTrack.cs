using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;

namespace MonacoLabs.Presto.Compositor;

/// <summary>
/// One composition property's key frames and timings, compiled out of a Presto <see cref="Animation"/>. It names no
/// composition type, so the compiler can be exercised without a window.
/// </summary>
/// <remarks>
/// <c>Keys</c> are positions in the cycle from 0 to 1, <c>Values</c> the channel values of each key frame — (x, y, 0) for a
/// translation, (x, y, 1) for a scale, one angle in radians, one opacity; for a brush channel (x, y, unit) for a point,
/// (scalar, unit) for a radius, one ARGB <see cref="Avalonia.Media.Color.ToUInt32"/> for a color, and one number for an
/// opacity, offset or angle in degrees — and <c>Easings</c> the easing of each key frame, which eases the segment ending
/// on it. <c>Duration</c> is one cycle: an iteration plus any loop delay, and the return iteration too when an
/// alternating loop has one.
/// </remarks>
internal readonly record struct CompiledTrack(
    TrackAddress Address,
    float[] Keys,
    double[][] Values,
    Easing[] Easings,
    TimeSpan Duration,
    TimeSpan Delay,
    int IterationCount,
    bool Forever,
    PlaybackDirection Direction)
{
    public CompositorTrackKind Kind => Address.Kind;
}

/// <summary>
/// What a track drives: a composition property of the visual, or, for <see cref="CompositorTrackKind.Brush"/>, the
/// <c>Member</c> property of the composition brush animating <c>Brush</c>, or of its gradient stop <c>Stop</c> (-1 for the brush itself).
/// </summary>
internal readonly record struct TrackAddress(CompositorTrackKind Kind, AvaloniaProperty? Brush = null, string? Member = null, int Stop = -1);
