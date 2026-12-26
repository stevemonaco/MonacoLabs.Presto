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

    /// <summary>The same run with an even number of alternating iterations played there and back as one, because a key frame instance ends on its last key frame whichever way it was going.</summary>
    public CompiledTrack Paired()
    {
        if (Direction != PlaybackDirection.Alternate || Forever || IterationCount % 2 != 0)
            return this;
        var last = Keys.Length - 1;
        var (keys, values, easings) = (new float[(2 * last) + 1], new double[(2 * last) + 1][], new Easing[(2 * last) + 1]);
        for (var i = 0; i <= last; i++)
        {
            (keys[i], values[i], easings[i]) = (Keys[i] / 2, Values[i], Easings[i]);
            (keys[^(i + 1)], values[^(i + 1)]) = (1 - (Keys[i] / 2), Values[i]);
            // The easing of a key frame eases the segment before it, so going back it belongs to the one after.
            if (i > 0)
                easings[^i] = Easings[i] is PrestoEasing ease ? new PrestoEasing(progress => 1 - ease.Ease(1 - progress)) : Easings[i];
        }
        return this with { Keys = keys, Values = values, Easings = easings, Duration = Duration * 2, IterationCount = IterationCount / 2, Direction = PlaybackDirection.Normal };
    }

    /// <summary>The same run drawing <paramref name="value"/> through its delay, which draws the first key frame; past it the second one at 0 starts the run.</summary>
    public CompiledTrack WaitingAt(double[] value) =>
        this with { Keys = [0, .. Keys], Values = [value, .. Values], Easings = [Easings[0], .. Easings] };

    /// <summary>The same run in three key frames when its values lie on one line, with an easing that reads the sampled ones, because every start of an animation copies its key frames.</summary>
    public CompiledTrack Straightened()
    {
        if (Keys.Length <= 3)
            return this;
        var origin = Values[0];
        var farthest = Values.MaxBy(value => Along(value, value))!;
        var length = Along(farthest, farthest);
        if (length == 0)
            return this;

        var positions = Array.ConvertAll(Values, value => Along(value, farthest) / length);
        for (var i = 0; i < positions.Length; i++)
        {
            for (var c = 0; c < origin.Length; c++)
            {
                if (Math.Abs(origin[c] + (positions[i] * (farthest[c] - origin[c])) - Values[i][c]) > 1e-6)
                    return this;
            }
        }

        var sampled = this;
        var curve = new PrestoEasing(progress =>
        {
            var (next, eased) = sampled.Find(progress);
            return positions[next - 1] + ((positions[next] - positions[next - 1]) * eased);
        });
        // Nothing but the end of the run reaches the second key frame at 1.
        return this with { Keys = [0, 1, 1], Values = [origin, farthest, Values[^1]], Easings = [Easings[0], curve, Easings[0]] };

        double Along(double[] value, double[] other)
        {
            var sum = 0d;
            for (var c = 0; c < origin.Length; c++)
                sum += (value[c] - origin[c]) * (other[c] - origin[c]);
            return sum;
        }
    }

    /// <summary>The key frame that ends the segment holding <paramref name="position"/> of the cycle, and the eased progress through the segment.</summary>
    public (int Next, double Progress) Find(double position)
    {
        var found = Array.BinarySearch(Keys, (float)position);
        var next = Math.Clamp(found < 0 ? ~found : found, 1, Keys.Length - 1);
        return (next, Easings[next].Ease(Math.Clamp((position - Keys[next - 1]) / (Keys[next] - Keys[next - 1]), 0, 1)));
    }
}

/// <summary>
/// What a track drives: a composition property of the visual, or, for <see cref="CompositorTrackKind.Brush"/>, the
/// <c>Member</c> property of the composition brush animating <c>Brush</c>, or of its gradient stop <c>Stop</c> (-1 for the brush itself).
/// </summary>
internal readonly record struct TrackAddress(CompositorTrackKind Kind, AvaloniaProperty? Brush = null, string? Member = null, int Stop = -1);
