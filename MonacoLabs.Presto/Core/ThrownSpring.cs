using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto.Core;

/// <summary>Throws copies of a spring at the speed of the tween they take over, so a value changes course without a stop.</summary>
internal static class ThrownSpring
{
    private const double VelocityStep = 1e-4;
    // A frame, in seconds.
    private const double FrameSpan = .016;
    // Slower than this, a tween would need its distance widened by more than the value moves in a frame.
    private const double LeastRate = .01;
    private static readonly Ease AtRest = static _ => 0;

    /// <summary>How fast the number of <paramref name="tween"/> is changing at its current time, in units per engine-time unit.</summary>
    public static double Velocity(Tween tween) => Velocity(tween, tween._ease, tween._toNumber - tween._fromNumber);

    /// <summary><see cref="Velocity(Tween)"/> in units per solver second, whatever unit the engine is in.</summary>
    public static double SolverVelocity(Tween tween) => Velocity(tween) * Constants.K * Globals.TimeScale;

    /// <summary>A copy of <paramref name="spring"/> that starts at <paramref name="velocity"/>, in progress per solver second.</summary>
    public static Spring Copy(Spring spring, double velocity) => new(spring.Mass, spring.Stiffness, spring.Damping, velocity);

    /// <summary><paramref name="from"/>, moved away from <paramref name="to"/> when it is too near for a spring to reach <paramref name="velocity"/>, in units per solver second.</summary>
    /// <remarks>A spring's velocity is relative to its distance and has a limit.</remarks>
    public static double Widen(double velocity, double from, double to)
    {
        var least = Math.Abs(velocity) / Spring.MaxSpringParamValue;
        return Math.Abs(from - to) < least ? to + Math.CopySign(least, from - to) : from;
    }

    /// <summary>
    /// A copy of <paramref name="spring"/> for each channel, which eases between the new ends at the speed the channel has in
    /// <paramref name="running"/>, null for one that does not move. Color RGB channels carry their velocity in the squared space the
    /// renderer blends them in.
    /// </summary>
    public static Spring?[] ThrowChannels(Tween running, double[] from, double[] to, Spring spring, bool atRest = false)
    {
        var springs = new Spring?[from.Length];
        for (var i = 0; i < springs.Length; i++)
            springs[i] = ThrowChannel(running, i, from, to, spring, atRest);
        return springs;
    }

    /// <summary>The ease of <paramref name="thrown"/> sampled over <paramref name="span"/> of solver time, or one that stays at 0 without a spring.</summary>
    public static Ease Over(Spring? thrown, double span) => thrown == null ? AtRest : t => t >= 1 ? 1 : thrown.Solve(t * span);

    /// <summary>
    /// Has <paramref name="next"/>, which starts where <paramref name="running"/> stood when it was canceled and eases with
    /// <paramref name="spring"/>, keep the speed of each channel. One of another shape starts from rest.
    /// </summary>
    public static void Carry(Tween running, Tween next, Spring spring)
    {
        if (next._valueType != running._valueType || next._numbers.Length != running._numbers.Length)
            return;
        // Over the spring's own span, so each channel stays in step with whatever else eases with it.
        next._channelEases = Array.ConvertAll(ThrowChannels(running, Channels(running), next._toNumbers, spring), thrown => Over(thrown, spring.SolverDuration));
    }

    /// <summary>
    /// How fast each channel of <paramref name="tween"/>, or its number, moves on screen, in units per solver second of engine time: with
    /// its modifier, and with the direction, rate and playback ease of its animation and the timelines around it.
    /// </summary>
    public static double[] ScreenVelocities(Tween tween)
    {
        var second = Constants.K * Globals.TimeScale;
        var duration = tween._updateDuration;
        var progress = tween._currentTime / duration;
        // A modifier can step, as rounding does, so one is measured over a frame each way.
        var step = tween._modifier == Tween.Identity ? VelocityStep : Math.Max(VelocityStep, FrameSpan * second / duration);
        var before = Math.Max(0, progress - step);
        var after = Math.Min(1, progress + step);
        var rate = Rate(tween.Parent) * second / ((after - before) * duration);
        var velocities = new double[IsScalar(tween._valueType) ? 1 : tween._toNumbers.Length];
        for (var i = 0; i < velocities.Length; i++)
            velocities[i] = (Written(tween, i, after) - Written(tween, i, before)) * rate;
        return velocities;
    }

    /// <summary>
    /// Throws <paramref name="spring"/> between the ends of a tween that plays it at <paramref name="rate"/>, so the value goes on at the
    /// <paramref name="velocities"/> <paramref name="running"/> had, moving <paramref name="from"/> where it is too near for that. Null
    /// when nothing moved, the two have different shapes or the rate is too low. <c>RestEase</c> is the spring unthrown, over the same span.
    /// </summary>
    public static (Ease Ease, Ease[]? ChannelEases, Ease RestEase, double SettlingDuration)? TakeOver(
        Tween running, double[] velocities, double rate, DecomposedValue from, DecomposedValue to, Spring spring)
    {
        if (rate < LeastRate || Array.TrueForAll(velocities, static velocity => velocity == 0))
            return null;
        if (IsScalar(to.Kind) && IsScalar(running._valueType))
        {
            var velocity = new DecomposedValue { Kind = running._valueType, Number = velocities[0] / rate, Unit = running._unit };
            if (to.Unit is { } unit)
                UnitConverter.Convert(velocity, unit);
            from.Number = Widen(velocity.Number, from.Number, to.Number);
            var thrown = Copy(spring, velocity.Number / (to.Number - from.Number));
            return (thrown.PureEase, null, Over(spring, thrown.SolverDuration), thrown.SettlingDuration);
        }
        if (to.Kind != running._valueType || to.Numbers!.Length != velocities.Length)
            return null;

        from.Numbers = Helpers.CloneNumbers(from.Numbers);
        var springs = new Spring?[velocities.Length];
        var span = 0d;
        var settling = 0d;
        // Last first, as the color channels read the alpha after them.
        for (var i = springs.Length - 1; i >= 0; i--)
        {
            springs[i] = TakeOverChannel(velocities[i] / rate, i, from.Numbers, to.Numbers, to.Kind == ValueKind.Color, spring);
            span = Math.Max(span, springs[i]?.SolverDuration ?? 0);
            settling = Math.Max(settling, springs[i]?.SettlingDuration ?? 0);
        }
        var rest = Over(spring, span);
        return (rest, Array.ConvertAll(springs, thrown => Over(thrown, span)), rest, settling);
    }

    /// <summary>The channels of <paramref name="tween"/> as it writes them.</summary>
    public static double[] Channels(Tween tween) => Array.ConvertAll(tween._numbers, n => tween._modifier(n));

    private static Spring? ThrowChannel(Tween tween, int i, double[] from, double[] to, Spring spring, bool atRest)
    {
        var isColor = tween._valueType == ValueKind.Color;
        var squared = isColor && i < 3;
        var additive = tween._composition == Composition.Additive;
        var distance = squared ? SquaredTravel(from[i], to[i], from[3], to[3], additive ? 0 : from[3], from[i]) : to[i] - from[i];
        if (distance == 0)
            return null;
        if (atRest)
            return Copy(spring, 0);
        var (oldFromAlpha, oldToAlpha) = isColor ? (tween._fromNumbers[3], tween._toNumbers[3]) : (0, 0);
        var ease = tween._channelEases?[i] ?? tween._ease;
        var (oldFrom, oldTo) = (tween._fromNumbers[i], tween._toNumbers[i]);
        var oldAlpha = !squared || additive ? 0 : Helpers.Lerp(oldFromAlpha, oldToAlpha, Pure(ease)(tween._currentTime / tween._updateDuration));
        var current = tween._modifier(tween._numbers[i]);
        var traveled = squared ? SquaredTravel(oldFrom, oldTo, oldFromAlpha, oldToAlpha, oldAlpha, current) : oldTo - oldFrom;
        var velocity = Velocity(tween, ease, traveled) * Constants.K * Globals.TimeScale;
        // A square changes in proportion to its root, and a retarget starts an additive channel from another delta than it stood at.
        // A root is infinitely steep at 0, so a delta counts as at least what it would grow to in a frame.
        if (squared && velocity != 0 && from[i] != current)
            velocity *= Math.Abs(from[i]) / Math.Max(Math.Abs(current), Math.Sqrt(Math.Abs(velocity) * FrameSpan));
        return Copy(spring, velocity / distance);
    }

    private static bool IsScalar(ValueKind kind) => kind is ValueKind.Number or ValueKind.Unit;

    private static double Velocity(Tween tween, Ease ease, double distance) =>
        Slope(ease, tween._currentTime / tween._updateDuration) / tween._updateDuration * distance;

    private static double Slope(Ease ease, double progress)
    {
        ease = Pure(ease);
        var before = Math.Max(0, progress - VelocityStep);
        var after = Math.Min(1, progress + VelocityStep);
        return (ease(after) - ease(before)) / (after - before);
    }

    // How fast the tweens of a timer play in engine time, negative while they play backwards.
    private static double Rate(Timer timer)
    {
        var rate = timer._speed * (timer.Parent is { } parent ? Rate(parent) : 1);
        var isReversed = timer._reversed ^ (timer._alternate && timer._currentIteration % 2 != 0);
        if (timer._ease is { } playbackEase)
        {
            var elapsed = timer._currentTime - timer._currentIteration * (timer.IterationDuration + timer._loopDelay);
            var progress = elapsed / timer.IterationDuration;
            rate *= Slope(playbackEase, isReversed ? 1 - progress : progress);
        }
        return isReversed ? -rate : rate;
    }

    // What the renderer writes for a channel, or for the number of a tween without any, before it rounds.
    private static double Written(Tween tween, int i, double progress)
    {
        progress = Pure(tween._channelEases?[i] ?? tween._ease)(progress);
        var (from, to) = (tween._fromNumbers, tween._toNumbers);
        return tween._modifier(tween._valueType switch
        {
            ValueKind.Color when i < 3 => Renderer.ColorLerp(from[i], to[i], from[3], to[3], from[3] != to[3], progress),
            ValueKind.Color or ValueKind.Complex => Helpers.Lerp(from[i], to[i], progress),
            _ => Helpers.Lerp(tween._fromNumber, tween._toNumber, progress),
        });
    }

    private static Spring? TakeOverChannel(double velocity, int i, double[] from, double[] to, bool isColor, Spring spring)
    {
        if (velocity == 0 && from[i] == to[i])
            return null;
        if (!isColor || i == 3)
        {
            from[i] = Widen(velocity, from[i], to[i]);
            return Copy(spring, velocity / (to[i] - from[i]));
        }
        // The renderer blends squares, whose speed the premultiplied blend scales by the ratio of the alphas; toward no alpha they stand still.
        var (fromAlpha, toAlpha) = (from[3], to[3]);
        velocity *= 2 * from[i] * (fromAlpha == toAlpha ? 1 : toAlpha == 0 ? 0 : fromAlpha / toAlpha);
        if (velocity == 0)
            return Copy(spring, 0);
        var end = to[i] * to[i];
        var start = Widen(velocity, from[i] * from[i], end);
        // Widened below 0, a square goes to the other side of the end instead.
        if (start < 0)
            start = 2 * end - start;
        from[i] = Math.Sqrt(start);
        return Copy(spring, velocity / (end - start));
    }

    // The slope of the renderer's premultiplied blend at current, or of its straight one when the alphas match or alpha leaves
    // nothing to divide by.
    private static double SquaredTravel(double from, double to, double fromAlpha, double toAlpha, double alpha, double current) =>
        fromAlpha == toAlpha || alpha <= 0
            ? to * Math.Abs(to) - from * Math.Abs(from)
            : (toAlpha * to * to - fromAlpha * from * from - current * current * (toAlpha - fromAlpha)) / alpha;

    // A spring's own ease raises its OnComplete when sampled past its duration; its pure twin does not.
    private static Ease Pure(Ease ease) => ease.Target is Spring spring && ease == spring.Ease ? spring.PureEase : ease;
}
