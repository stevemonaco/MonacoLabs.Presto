using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Media;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Text;
using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto.Compositor;

/// <summary>
/// Compiles <see cref="CompositorAnimationParams"/> into <see cref="CompiledTrack"/>s: a
/// normal Presto <see cref="Animation"/> runs over a scratch mirror of the control's transform, opacity and brushes, and sampling its
/// <see cref="Timer.Seek"/> gives keyframes, per-keyframe eases, modifiers and springs for free.
/// </summary>
internal static class CompositorCompiler
{
    // Enough linear segments that the sampled ease reads as its curve; anime.js's easingToLinear uses the same count.
    private const int SamplesPerIteration = 100;

    // A recompiled cycle covers every iteration that is left, so its sample count is bounded rather than per iteration.
    private const int MaxSamples = 1000;

    private static readonly Easing s_linear = new LinearEasing();

    // The default modifier is a cached static lambda, so a tween that inherited it is recognizable by reference.
    private static readonly Func<double, double> s_noModifier = new PrestoDefaults().Modifier;

    /// <summary>
    /// Compiles every visual of <paramref name="targets"/> in order, leaving the place of any other target empty. When nothing but the delay varies per target, targets
    /// seeded alike share one set of sampled tracks, each with its own delay, unless they animate a brush or keep the speed of what they take over.
    /// </summary>
    /// <exception cref="NotSupportedException">A property has no composition counterpart, or a brush cannot be decoded.</exception>
    public static (Animation Mirror, CompiledTrack[] Tracks)[] Compile(IReadOnlyList<object> targets, CompositorAnimationParams parameters)
    {
        var cache = targets.Count > 1 ? new TrackCache() : null;
        var compiled = new (Animation Mirror, CompiledTrack[] Tracks)[targets.Count];
        for (var i = 0; i < targets.Count; i++)
        {
            if (targets[i] is Visual)
                compiled[i] = Compile(i, targets, parameters, cache);
        }
        return compiled;
    }

    /// <summary>
    /// Builds the mirror animation for the target at <paramref name="index"/> of <paramref name="targets"/> — the position
    /// function values and staggers resolve against — and samples it. The mirror is paused: it writes only to its own scratch
    /// object, and the caller starts it alongside the composition animations it drives. With a <paramref name="cache"/>, a
    /// compile agreeing with an earlier one of the same <paramref name="builder"/> in everything but the delay shares its tracks.
    /// </summary>
    /// <exception cref="NotSupportedException">A property has no composition counterpart, or a brush cannot be decoded.</exception>
    public static (Animation Mirror, CompiledTrack[] Tracks) Compile(
        int index,
        IReadOnlyList<object> targets,
        CompositorAnimationParams parameters,
        TrackCache? cache = null,
        AnimationBuilder? builder = null)
    {
        var visual = (Visual)targets[index];
        var defaults = Engine.Current.Defaults;
        // The mirror renders at once without a delay, whatever ImmediateRender says, so the core would not see that it is false.
        var keepsSpeed = (parameters.PreserveVelocity ?? defaults.PreserveVelocity) && (parameters.ImmediateRender ?? defaults.ImmediateRender);
        var takesOver = new Dictionary<string, Tween>();
        var mirrorParams = MirrorParams(index, targets, parameters) with
        {
            OnBegin = parameters.OnBegin,
            HostLifetime = parameters.HostLifetime,
            TakesOver = takesOver,
        };

        var scratch = CompositorScratch.Seed(visual);
        var channels = new List<TrackAddress>();
        var brushes = new List<CompositorScratch.BrushSlot>();
        foreach (var (name, value) in parameters.Properties)
        {
            var property = CompositorProperty.Parse(name, visual);
            var to = Resolve(value, visual, index, targets);
            mirrorParams.Properties[property.Channel] = to;
            if (keepsSpeed && CompositorScratch.Moving(visual, property) is { } tween)
                takesOver[property.Channel] = tween;
            if (property.Brush is { } brush)
            {
                var slot = scratch.AddBrush(visual, brush);
                // The core would reject an undecodable brush naming its type; the compositor names the property instead. A from-to never reads the drawn start.
                if (!Decodes(to.Raw, slot.Codec) || (!Decodes(slot.Value, slot.Codec) && to.Raw is not (TweenParams { From: not null, To: not null } or TweenValue[] and [{ IsParams: false }, ..])))
                    throw CompositorProperty.Unsupported(name);
                if (!brushes.Contains(slot))
                    brushes.Add(slot);
            }
            else if (!channels.Contains(new(property.Kind)))
            {
                channels.Add(new(property.Kind));
            }
        }

        var seed = scratch.Key;
        var mirror = Presto.Animate(scratch, mirrorParams);
        var wait = Hold(mirror);
        foreach (var slot in brushes)
            AddBrushChannels(channels, mirror, slot);
        // Targets that start alike may still move at different speeds.
        if (cache == null || brushes.Count > 0 || takesOver.Count > 0 || !IsUniform(parameters))
            return Sampled(Build(mirror, Reading(scratch), channels));
        var key = new TrackKey(
            builder,
            seed,
            mirrorParams.Duration?.Raw,
            // A property with a delay of its own does not move with the top-level one, so that delay shapes the cycle.
            parameters.Properties.Values.Any(DelaysItself) ? mirrorParams.Delay?.Raw : null,
            (parameters.Ease ?? defaults.Ease).Raw,
            defaults.PlaybackEase?.Raw,
            defaults.Modifier,
            mirror.IterationDuration,
            mirror.IterationCount,
            mirror._loopDelay,
            mirror._alternate,
            mirror._reversed,
            mirror._deferred,
            WallClock(mirror));
        if (!cache.TryGetValue(key, out var cached) || !SameValues(cached.Properties, parameters.Properties))
        {
            var built = Build(mirror, Reading(scratch), channels);
            cache[key] = (parameters.Properties, built);
            return Sampled(built);
        }

        var delay = TimeSpan.FromMilliseconds(mirror._delay * WallClock(mirror));
        var tracks = Array.ConvertAll(cached.Tracks, track => track with { Delay = delay });
        // Leave the mirror where sampling would have, so it reads the same before it starts.
        SeekSample(mirror, mirror.IterationDuration);
        return Sampled(tracks);

        (Animation, CompiledTrack[]) Sampled(CompiledTrack[] tracks)
        {
            wait?.Invoke();
            return (mirror, tracks);
        }
    }

    /// <summary>
    /// Whether the compositor cannot leave the properties of a visual, or of <paramref name="glyphs"/>, alone until their delay ends, as
    /// <see cref="AnimationParams.ImmediateRender"/> false asks.
    /// </summary>
    public static bool CannotWait(bool? immediateRender, TweenValue? delay, OrderedDictionary<string, TweenValue> properties, bool glyphs) =>
        !(immediateRender ?? Engine.Current.Defaults.ImmediateRender)
        && (properties.Values.Any(DelaysItself) || (IsDelayed(delay) && (glyphs || properties.Keys.Any(CompositorProperty.NamesBrush))));

    private static bool IsDelayed(TweenValue? delay) => (delay ?? Engine.Current.Defaults.Delay) is not { AsDouble: 0 };

    /// <summary>
    /// Remembers which tweens of <paramref name="mirror"/> its playhead has not reached. A seek past them reaches them, so the returned
    /// action, run back at the same position, has them wait again; null when none waits.
    /// </summary>
    public static Action? Hold(Timer mirror)
    {
        if (!mirror._deferred)
            return null;
        var waiting = new List<Tween>();
        for (var tween = mirror._headTween; tween != null; tween = tween._next)
        {
            if (tween._awaitsStart)
                waiting.Add(tween);
        }
        if (waiting is not [{ Target: CompositorScratch scratch }, ..])
            return null;
        var stood = scratch.Key;
        return () =>
        {
            scratch.Key = stood;
            foreach (var tween in waiting)
                Composer.Await(tween);
        };
    }

    /// <summary>Builds the paused animation of <paramref name="scratch"/>, a copy of the glyph, word or line at <paramref name="index"/>, that the tracks of every piece starting alike are sampled from.</summary>
    /// <exception cref="NotSupportedException">A brush cannot be decoded.</exception>
    public static Animation GlyphMirror(GlyphPiece scratch, int index, IReadOnlyList<object> targets, CompositorAnimationParams parameters, double delay)
    {
        // It never plays, so nothing has to pause or revert it.
        var mirrorParams = MirrorParams(index, targets, parameters) with { Delay = delay, HostLifetime = ThreadChoice.Own };
        foreach (var (name, value) in parameters.Properties)
        {
            var to = Resolve(value, targets[index], index, targets);
            if (CompositorProperty.KindOf(name) == CompositorTrackKind.Foreground && !Decodes(to.Raw, Presto.Codecs[typeof(IBrush)]))
                throw CompositorProperty.Unsupported(name);
            mirrorParams.Properties[name] = to;
        }
        var mirror = Presto.Animate(scratch, mirrorParams);
        mirror._released = true;
        return mirror;
    }

    public static double DelayOf(int index, IReadOnlyList<object> targets, CompositorAnimationParams parameters) =>
        JsNumber.ToNumber(Resolve(parameters.Delay ?? Engine.Current.Defaults.Delay, targets[index], index, targets).Raw, 0);

    /// <summary>Whether pieces that start alike play the same tracks, each after its own delay.</summary>
    public static bool DifferOnlyInDelay(CompositorAnimationParams parameters) =>
        IsUniform(parameters) && !(IsPerTarget(parameters.Delay ?? Engine.Current.Defaults.Delay) && parameters.Properties.Values.Any(DelaysItself));

    private static AnimationParams MirrorParams(int index, IReadOnlyList<object> targets, CompositorAnimationParams parameters)
    {
        var defaults = Engine.Current.Defaults;
        var target = targets[index];
        if (CannotWait(parameters.ImmediateRender, parameters.Delay, parameters.Properties, target is GlyphPiece))
            throw new NotSupportedException($"{nameof(parameters.ImmediateRender)} has no counterpart on the compositor.");
        return new AnimationParams
        {
            Ease = ResolveEase(parameters.Ease ?? defaults.Ease, target, index, targets.Count),
            Duration = Resolve(parameters.Duration ?? defaults.Duration, target, index, targets),
            Delay = Resolve(parameters.Delay ?? defaults.Delay, target, index, targets),
            Loop = parameters.Loop,
            LoopDelay = parameters.LoopDelay,
            Alternate = parameters.Alternate,
            Reversed = parameters.Reversed,
            PlaybackRate = parameters.PlaybackRate,
            Autoplay = false,
            // Without a delay there is nothing to hold back, and a brush could not be.
            ImmediateRender = !IsDelayed(parameters.Delay) || (parameters.ImmediateRender ?? defaults.ImmediateRender),
            ResolvesAtCreation = true,
            PreserveVelocity = true,
            // Set even when empty, so that the core only samples the caller's springs.
            TakesOver = ReadOnlyDictionary<string, Tween>.Empty,
            IsReducedMotion = parameters.IsReducedMotion,
        };
    }

    // Only the top-level delay may vary: the mirror trims it into _delay, which Build reads for the track delay alone.
    private static bool IsUniform(CompositorAnimationParams parameters)
    {
        var defaults = Engine.Current.Defaults;
        if (IsPerTarget(parameters.Duration ?? defaults.Duration) || IsPerTarget(parameters.Ease ?? defaults.Ease))
            return false;
        foreach (var (_, value) in parameters.Properties)
        {
            if (IsPerTarget(value))
                return false;
        }
        return true;
    }

    private static bool IsPerTarget(TweenValue? value) => Contains(value, static raw => raw is FunctionValue or ChainedFunctionValue or Stagger);

    /// <summary>Whether <paramref name="matches"/> holds for <paramref name="value"/> or any value or setting in its keyframes and from/to.</summary>
    internal static bool Contains(TweenValue? value, Func<object?, bool> matches)
    {
        switch (value?.Raw)
        {
            case TweenValue[] frames:
                foreach (var frame in frames)
                {
                    if (Contains(frame, matches))
                        return true;
                }
                return false;
            case TweenParams key:
                return Contains(key.From, matches) || Contains(key.To, matches) || Contains(key.Duration, matches) || Contains(key.Delay, matches) || matches(key.Ease?.Raw);
            case var raw:
                return matches(raw);
        }
    }

    private static bool IsPerTarget(EaseValue? ease) => ease?.Raw is FunctionValue;

    // Only a property's first frame inherits the top-level delay.
    private static bool DelaysItself(TweenValue value) => value.Raw switch
    {
        TweenParams key => key.Delay != null,
        TweenValue[] and [var first, ..] => DelaysItself(first),
        _ => false,
    };

    private static bool SameValues(OrderedDictionary<string, TweenValue> a, OrderedDictionary<string, TweenValue> b)
    {
        if (a.Count != b.Count)
            return false;
        for (var i = 0; i < a.Count; i++)
        {
            if (a.GetAt(i).Key != b.GetAt(i).Key || !Equals(a.GetAt(i).Value.Raw, b.GetAt(i).Value.Raw))
                return false;
        }
        return true;
    }

    /// <summary>Whether every brush <paramref name="value"/> gives, through its keyframes and from/to, is one <paramref name="codec"/> decodes; a value that is not a brush passes.</summary>
    internal static bool Decodes(object? value, IValueCodec codec)
    {
        switch (value)
        {
            case TweenValue[] frames:
                foreach (var frame in frames)
                {
                    if (!Decodes(frame.Raw, codec))
                        return false;
                }
                return true;
            case TweenParams key:
                return Decodes(key.From?.Raw, codec) && Decodes(key.To?.Raw, codec);
            case IBrush brush:
                return codec.TryDecode(brush, new DecomposedValue());
            default:
                return true;
        }
    }

    /// <summary>
    /// Adds the channels of the composition brush <paramref name="slot"/> draws: its kind and stop count are fixed for the
    /// run, so every tween of the property has to draw the same kind with the same reconciled stops.
    /// </summary>
    private static void AddBrushChannels(List<TrackAddress> channels, Animation mirror, CompositorScratch.BrushSlot slot)
    {
        int? kind = null;
        var stops = 0;
        for (var tween = mirror._headTween; tween != null; tween = tween._next)
        {
            if (tween.Accessor != slot)
                continue;
            var drawn = BrushCodec.DrawnKind(tween);
            var count = BrushCodec.StopCount(tween);
            if (drawn == null || (kind != null && (drawn != kind || count != stops)))
                throw CompositorProperty.Unsupported(slot.Property.Name);
            (kind, stops) = (drawn, count);
        }

        string[] members = kind switch
        {
            BrushCodec.Solid => ["Color"],
            BrushCodec.Linear => ["Opacity", "StartPoint", "EndPoint"],
            BrushCodec.Radial => ["Opacity", "Center", "GradientOrigin", "RadiusX", "RadiusY"],
            BrushCodec.Conic => ["Opacity", "Angle", "Center"],
            _ => [],
        };
        foreach (var member in members)
            channels.Add(new(CompositorTrackKind.Brush, slot.Property, member));
        for (var stop = 0; stop < stops; stop++)
        {
            channels.Add(new(CompositorTrackKind.Brush, slot.Property, "Color", stop));
            channels.Add(new(CompositorTrackKind.Brush, slot.Property, "Offset", stop));
        }
    }

    /// <summary>
    /// Re-samples <paramref name="mirror"/> from where its playhead stands, so that starting
    /// the composition animations again carries on instead of jumping back to the beginning: a finite animation compiles
    /// into the single cycle it has left, an infinite one into one full period from the current phase, which rotates the
    /// cycle rather than restarting it.
    /// </summary>
    /// <remarks>
    /// The mirror has to be paused, since sampling seeks it; it is left where it was found. Everything the mirror knows is
    /// in the samples — the remaining iterations, the loop delays, the direction — so the track is one linear cycle
    /// playing forwards, and the exact single segment compile of <see cref="Compile(int, IReadOnlyList{object}, CompositorAnimationParams, TrackCache, AnimationBuilder)"/> does not apply: half of an ease
    /// is not an ease.
    /// </remarks>
    public static CompiledTrack[] CompileFrom(Animation mirror, CompiledTrack[] tracks)
    {
        if (mirror._headTween is not { } head)
            return [];

        var kinds = new TrackAddress[tracks.Length];
        for (var k = 0; k < tracks.Length; k++)
            kinds[k] = tracks[k].Address;

        var forever = double.IsPositiveInfinity(mirror.IterationCount);
        // Reversing one in its delay puts the playhead past the end, which reaches no waiting tween where the end itself would.
        var position = Math.Max(mirror._currentTime, mirror.CurrentTime);
        var wait = Hold(mirror);
        var start = Math.Max(position, 0);
        var span = forever
            ? (mirror._alternate ? 2 : 1) * (mirror.IterationDuration + mirror._loopDelay)
            : Math.Max(mirror.Duration - start, 0);
        var compiled = Sample(mirror, Reading((CompositorScratch)head.Target), kinds, start, span, Math.Max(-position, 0), forever);
        mirror.Seek(position, muteCallbacks: true);
        wait?.Invoke();
        return compiled;
    }

    // One linear cycle playing forwards over [start, start + span] of the mirror's own time, delay in mirror ms.
    private static CompiledTrack[] Sample(
        Animation mirror,
        Func<TrackAddress, double[]> read,
        IReadOnlyList<TrackAddress> kinds,
        double start,
        double span,
        double delay,
        bool forever)
    {
        var iteration = mirror.IterationDuration;
        var segments = iteration > 0 ? (int)Math.Clamp(Math.Ceiling(span / iteration * SamplesPerIteration), 1, MaxSamples) : 1;

        var keys = new float[segments + 1];
        var easings = new Easing[segments + 1];
        var values = new double[kinds.Count][][];
        for (var k = 0; k < kinds.Count; k++)
            values[k] = new double[IsConstantColor(mirror, kinds[k]) ? 1 : segments + 1][];
        for (var s = 0; s <= segments; s++)
        {
            keys[s] = (float)s / segments;
            easings[s] = s_linear;
            mirror.Seek(start + (span * s / segments), muteCallbacks: true);
            for (var k = 0; k < kinds.Count; k++)
            {
                if (s < values[k].Length)
                    values[k][s] = read(kinds[k]);
            }
        }

        var timeScale = WallClock(mirror);
        var compiled = new CompiledTrack[kinds.Count];
        for (var k = 0; k < kinds.Count; k++)
        {
            var constant = values[k].Length == 1;
            compiled[k] = new CompiledTrack(
                kinds[k],
                constant ? [0] : keys,
                values[k],
                constant ? [s_linear] : easings,
                TimeSpan.FromMilliseconds(span * timeScale),
                TimeSpan.FromMilliseconds(delay * timeScale),
                1,
                forever,
                PlaybackDirection.Normal);
        }
        return compiled;
    }

    /// <summary>
    /// The one segment a layout transition plays: <paramref name="from"/> to
    /// <paramref name="to"/> over <paramref name="mirror"/>'s iteration, after its delay. <paramref name="eases"/> gives
    /// each channel its ease, the last one covering the rest. A shared ease is compiled exactly rather than sampled, since
    /// a FLIP move is a single two-value tween; channels eased differently, which is what makes an arc, are sampled.
    /// </summary>
    public static CompiledTrack Segment(CompositorTrackKind kind, double[] from, double[] to, Animation mirror, Ease[] eases)
    {
        var timeScale = WallClock(mirror);
        var duration = TimeSpan.FromMilliseconds(mirror.IterationDuration * timeScale);
        var delay = TimeSpan.FromMilliseconds(mirror._delay * timeScale);
        if (eases.All(ease => ease == eases[0]))
            return new(new(kind), [0, 1], [from, to], [s_linear, new PrestoEasing(eases[0])], duration, delay, 1, false, PlaybackDirection.Normal);

        var keys = new float[SamplesPerIteration + 1];
        var values = new double[SamplesPerIteration + 1][];
        var easings = new Easing[SamplesPerIteration + 1];
        for (var s = 0; s <= SamplesPerIteration; s++)
        {
            var progress = (double)s / SamplesPerIteration;
            keys[s] = (float)progress;
            easings[s] = s_linear;
            values[s] = new double[from.Length];
            for (var c = 0; c < from.Length; c++)
                values[s][c] = from[c] + ((to[c] - from[c]) * eases[Math.Min(c, eases.Length - 1)](progress));
        }
        return new(new(kind), keys, values, easings, duration, delay, 1, false, PlaybackDirection.Normal);
    }

    // Wall-clock ms per mirror ms, the scale Timer.ResetTime rebases on; the engine's own rate already carries the time unit.
    internal static double WallClock(Timer mirror) => 1 / (mirror._speed * mirror.OwnerEngine._speed);

    /// <summary>Compiles the tracks of <paramref name="kinds"/> over the whole run of <paramref name="mirror"/>, <paramref name="read"/> giving their values where it stands.</summary>
    public static CompiledTrack[] Build(Animation mirror, Func<TrackAddress, double[]> read, List<TrackAddress> kinds)
    {
        var iteration = mirror.IterationDuration;
        var loops = mirror.IterationCount > 1;
        var loopDelay = loops ? mirror._loopDelay : 0;
        // A KeyFrameAnimation has no loop delay, so an alternating one forever becomes a cycle holding both iterations.
        var expanded = loopDelay > 0 && mirror._alternate;
        var forever = double.IsPositiveInfinity(mirror.IterationCount);
        if (expanded && !forever)
        {
            // Half a cycle cannot be played, so a finite count is unrolled to end exactly where the mirror ends.
            var unrolled = Sample(mirror, read, kinds, 0, mirror.Duration, mirror._delay, false);
            SeekSample(mirror, iteration);
            return unrolled;
        }
        var cycle = expanded ? 2 * (iteration + loopDelay) : iteration + loopDelay;

        var exact = new Tween?[kinds.Count];
        var constant = new bool[kinds.Count];
        var anySampled = false;
        for (var k = 0; k < kinds.Count; k++)
        {
            exact[k] = expanded ? null : ExactTween(mirror, kinds[k]);
            constant[k] = IsConstantColor(mirror, kinds[k]);
            anySampled |= exact[k] == null && !constant[k];
        }

        var segments = anySampled ? SamplesPerIteration : 1;
        var samples = new double[segments + 1][][];
        // In the order they play: a key frame instance ends on its last frame in any direction, so a reversed run plays mirrored frames forwards.
        for (var s = 0; s <= segments; s++)
        {
            SeekSample(mirror, iteration * s / segments);
            samples[s] = new double[kinds.Count][];
            for (var k = 0; k < kinds.Count; k++)
            {
                // An exact track keeps only its ends, and a constant one its start.
                if (s == 0 || (!constant[k] && (exact[k] == null || s == segments)))
                    samples[s][k] = read(kinds[k]);
            }
        }

        var timeScale = WallClock(mirror);
        var duration = TimeSpan.FromMilliseconds(cycle * timeScale);
        var delay = TimeSpan.FromMilliseconds(mirror._delay * timeScale);
        var iterations = forever ? 1 : (int)mirror.IterationCount;
        var direction = mirror._alternate && !expanded ? PlaybackDirection.Alternate : PlaybackDirection.Normal;

        var tracks = new CompiledTrack[kinds.Count];
        for (var k = 0; k < kinds.Count; k++)
        {
            if (constant[k])
            {
                tracks[k] = new CompiledTrack(kinds[k], [0], [samples[0][k]], [s_linear], duration, delay, iterations, forever, PlaybackDirection.Normal);
                continue;
            }

            var keys = new List<float>();
            var values = new List<double[]>();
            var easings = new List<Easing>();

            void Add(double time, double[] value, Easing easing)
            {
                keys.Add((float)(time / cycle));
                values.Add(value);
                easings.Add(easing);
            }

            if (exact[k] is { } tween)
            {
                Add(0, samples[0][k], s_linear);
                var ease = tween._ease;
                Add(iteration, samples[segments][k], new PrestoEasing(mirror._reversed ? p => 1 - ease(1 - p) : ease));
            }
            else
            {
                for (var s = 0; s <= segments; s++)
                    Add(iteration * s / segments, samples[s][k], s_linear);
            }

            if (loopDelay > 0)
                Add(iteration + loopDelay, values[^1], s_linear);
            if (expanded)
            {
                for (var s = segments - 1; s >= 0; s--)
                    Add(cycle - loopDelay - (iteration * s / segments), samples[s][k], s_linear);
                Add(cycle, samples[0][k], s_linear);
            }

            tracks[k] = new CompiledTrack(
                kinds[k],
                [.. keys],
                [.. values],
                [.. easings],
                duration,
                delay,
                iterations,
                forever,
                direction).Paired();
        }
        return tracks;
    }

    private static void SeekSample(Animation mirror, double time)
    {
        var iteration = mirror.IterationDuration;
        // A looping mirror renders the start of the next iteration at the boundary rather than the end of this one.
        mirror.Seek(mirror.IterationCount > 1 && time >= iteration ? Math.BitDecrement(iteration) : time, muteCallbacks: true);
    }

    private static Tween? ExactTween(Animation mirror, TrackAddress address)
    {
        // The composition color interpolator lerps straight-alpha sRGB bytes, which Presto's color interpolation does not.
        if (address.Member == "Color" || address.Kind is CompositorTrackKind.Orientation or CompositorTrackKind.Foreground)
            return null;
        Tween? only = null;
        for (var tween = mirror._headTween; tween != null; tween = tween._next)
        {
            var feeds = address.Brush is { } brush
                ? (tween.Accessor as CompositorScratch.BrushSlot)?.Property == brush
                : CompositorProperty.KindOf(tween.Property) == address.Kind;
            if (!feeds)
                continue;
            if (only != null)
                return null;
            only = tween;
        }
        return only != null
            && only._startTime == 0
            && only._changeDuration == mirror.IterationDuration
            && only._textModifier == null
            && only._channelEases == null
            && ReferenceEquals(only._modifier, s_noModifier)
            && mirror._ease == null
            && RunsFromStartToEnd(only._ease)
            && (address is not ({ Kind: CompositorTrackKind.Opacity or CompositorTrackKind.Scrim } or { Member: "Opacity" }) || StaysInRange(only._ease))
                ? only
                : null;
    }

    // Judged by the ends of every tween, since a color may leave and come back between two samples; a modifier may change even a constant.
    private static bool IsConstantColor(Animation mirror, TrackAddress address)
    {
        if (address.Member != "Color")
            return false;
        ReadOnlySpan<double> color = default;
        for (var tween = mirror._headTween; tween != null; tween = tween._next)
        {
            if ((tween.Accessor as CompositorScratch.BrushSlot)?.Property != address.Brush)
                continue;
            if (color.IsEmpty)
                color = ColorChannels(tween._fromNumbers, address);
            if (!ReferenceEquals(tween._modifier, s_noModifier)
                || !color.SequenceEqual(ColorChannels(tween._fromNumbers, address))
                || !color.SequenceEqual(ColorChannels(tween._toNumbers, address)))
            {
                return false;
            }
        }
        return true;
    }

    // The two key frames hold the values at the ends of the run, so an ease that stops elsewhere, as a wiggle does, has nothing to ease between.
    private static bool RunsFromStartToEnd(Ease ease) => Math.Abs(ease(0)) < 1e-6 && Math.Abs(ease(1) - 1) < 1e-6;

    // Opacity and scrim samples are clamped, but an exact track eases on the server, where an overshoot would get past the clamp.
    private static bool StaysInRange(Ease ease)
    {
        for (var s = 0; s <= SamplesPerIteration; s++)
        {
            if (ease((double)s / SamplesPerIteration) is < 0 or > 1)
                return false;
        }
        return true;
    }

    private static Func<TrackAddress, double[]> Reading(CompositorScratch scratch) => address => Read(scratch, address);

    internal static double[] Read(CompositorScratch scratch, TrackAddress address) => address.Kind switch
    {
        CompositorTrackKind.Translation => [scratch.X, scratch.Y, 0],
        // The uniform scale multiplies the per axis ones, as RenderTransformComposer does on the UI thread.
        CompositorTrackKind.Scale => [scratch.Scale * scratch.ScaleX, scratch.Scale * scratch.ScaleY, 1],
        CompositorTrackKind.RotationAngle => [scratch.Rotate * Math.PI / 180],
        CompositorTrackKind.Brush => ReadBrush(scratch.Brush(address.Brush!).Rendered!, address),
        CompositorTrackKind.Scrim => [Math.Clamp(scratch.Scrim, 0, 1)],
        _ => [Math.Clamp(scratch.Opacity, 0, 1)],
    };

    // From the tween's numbers rather than the encoded brush, so a gradient eased to a solid ends as the gradient it draws.
    private static double[] ReadBrush(Tween tween, TrackAddress address)
    {
        var numbers = tween._numbers;
        return address.Member switch
        {
            "Color" => [PrestoColor.FromChannels(ColorChannels(numbers, address)).ToAvalonia().ToUInt32()],
            "Offset" => [numbers[BrushCodec.Stops + (address.Stop * BrushCodec.StopSize)]],
            "Opacity" => [Math.Clamp(numbers[BrushCodec.Opacity], 0, 1)],
            "StartPoint" or "Center" => Relative(tween, BrushCodec.Geometry, 0, true),
            "EndPoint" or "GradientOrigin" => Relative(tween, BrushCodec.Geometry + 2, 1, true),
            "RadiusX" => Relative(tween, BrushCodec.Geometry + 4, 2, false),
            "RadiusY" => Relative(tween, BrushCodec.Geometry + 5, 3, false),
            _ => [numbers[BrushCodec.Geometry + 2]],
        };
    }

    private static ReadOnlySpan<double> ColorChannels(double[] numbers, TrackAddress address) =>
        numbers.AsSpan(address.Stop < 0 ? 0 : BrushCodec.Stops + (address.Stop * BrushCodec.StopSize) + 1, 4);

    // Units are discrete, so they come from the end value.
    private static double[] Relative(Tween tween, int at, int unitBit, bool point)
    {
        var unit = (double)BrushCodec.Unit((int)tween._toNumbers[BrushCodec.Units], unitBit);
        return point ? [tween._numbers[at], tween._numbers[at + 1], unit] : [tween._numbers[at], unit];
    }

    private static TweenValue? Resolve(TweenValue? value, object target, int index, IReadOnlyList<object> targets)
    {
        if (value is not { } present)
            return null;
        return Resolve(present, target, index, targets);
    }

    private static TweenValue Resolve(TweenValue value, object target, int index, IReadOnlyList<object> targets)
    {
        switch (value.Raw)
        {
            case FunctionValue or ChainedFunctionValue or Stagger:
                return Resolve(Animation.GetFunctionValue(value, target, index, targets, null)!.Value, target, index, targets);
            case TweenValue[] frames:
                return Array.ConvertAll(frames, frame => Resolve(frame, target, index, targets));
            case TweenParams key:
                return new TweenParams
                {
                    From = Resolve(key.From, target, index, targets),
                    To = Resolve(key.To, target, index, targets),
                    Duration = Resolve(key.Duration, target, index, targets),
                    Delay = Resolve(key.Delay, target, index, targets),
                    Ease = key.Ease is { } ease ? (EaseValue?)ResolveEase(ease, target, index, targets.Count) : null,
                    Modifier = key.Modifier,
                    TextModifier = key.TextModifier,
                };
            default:
                return value;
        }
    }

    private static EaseValue ResolveEase(EaseValue value, object target, int index, int total)
    {
        var ease = value.Resolve(target, index, total, out var spring);
        return spring != null ? (EaseValue)spring : ease;
    }

    /// <summary>
    /// Resolves <paramref name="value"/> for one target the way the core does, narrowed as upstream's
    /// <c>parseWAAPIEasing</c> is: a spring contributes its pure solver, never the <see cref="Ease"/> that mutates it as it
    /// is sampled, and its <see cref="Spring.SettlingDuration"/> becomes the duration the caller must apply.
    /// </summary>
    internal static Ease Pure(EaseValue value, object target, int index, int total, out Spring? spring)
    {
        var ease = value.Resolve(target, index, total, out spring);
        return spring?.PureEase ?? ease;
    }
}
