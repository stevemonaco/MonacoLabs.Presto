using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Diagnostics;
using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto;

/// <summary>
/// One paused animation per property, retargeted imperatively: <c>Set("X", 100)</c>
/// aims the property's tween at a new value from wherever it currently is and resumes it, so a stream of values — a cursor
/// position, a scroll offset — is followed with that property's own duration and ease.
/// </summary>
/// <remarks>C# has no per-property methods, so anime.js's <c>animatable.x(100)</c> is <c>Set("X", 100)</c> and <c>animatable.x()</c> is <c>Get("X")</c>.</remarks>
public sealed class Animatable : IRevertible, IReleasable
{
    private readonly List<object> _targets = [];
    private const double VelocityStep = 1e-4;
    // A frame, in seconds. A root is infinitely steep at 0, so a delta counts as at least what it would grow to in this time.
    private const double RootSpan = .016;

    private readonly Dictionary<string, Animation> _animations = [];
    private readonly Dictionary<string, MotionValue> _values = [];
    // The properties that keep their momentum, each with the spring it was declared with, if any.
    private readonly Dictionary<string, Spring?> _momentum = [];
    // The eases and duration a flung property returns to on its next Set.
    private readonly Dictionary<string, (List<Ease> Eases, double Duration)> _flung = [];
    private static readonly Inertia DefaultInertia = new();
    private static readonly Ease AtRest = static _ => 0;
    private readonly Animation _callbacks;
    private readonly PrestoDefaults _defaults;
    private bool _released;

    internal Animatable(object? targets, AnimatableParams parameters)
    {
        foreach (var (property, settings) in parameters.Properties)
        {
            if (settings.Composition == Composition.Offset)
                throw new ArgumentException($"'{property}' cannot be an Offset: an animatable property is retargeted to where it should be.", nameof(parameters));
        }
        var engine = Engine.Current;
        _defaults = engine.Defaults;
        engine.CurrentScope?.Register(this);
        if (engine.Diagnostics.Enabled)
            engine.Diagnostics.Register(this);

        using (PrestoDiagnostics.Origin(PrestoDiagnostics.CurrentOrigin ?? "Animatable"))
        {
            _callbacks = Presto.Animate(new CallbacksTarget(), new AnimationParams
            {
                ["V"] = 1,
                // Never ends first: HandlePause completes it once every property animation has stopped.
                Duration = Constants.MaxValue,
                Autoplay = false,
                OnBegin = Wrap(parameters.OnBegin),
                OnUpdate = Wrap(parameters.OnUpdate),
                OnComplete = Wrap(parameters.OnComplete),
                IsReducedMotion = true,
            });

            foreach (var (property, settings) in parameters.Properties)
            {
                var animation = Presto.Animate(targets, new AnimationParams
                {
                    // The relative zero starts and ends the tween on the target's current value, which is what carries its unit over.
                    // A discrete value has no relative form and no unit, so it starts and ends there with no to value at all.
                    [property] = new TweenParams
                    {
                        To = IsDiscrete(targets, property) ? (TweenValue?)null : "+=0" + settings.Unit,
                        Duration = settings.Duration,
                        Ease = settings.Ease,
                        Modifier = settings.Modifier,
                        Composition = settings.Composition,
                    },
                    Duration = parameters.Duration,
                    Ease = parameters.Ease,
                    Modifier = parameters.Modifier,
                    Composition = Composition.Replace,
                    PlaybackRate = parameters.PlaybackRate,
                    FrameRate = parameters.FrameRate,
                    Autoplay = false,
                    // Or an idle animatable would stop whatever animates the property.
                    CreatedDetached = settings.Composition != Composition.Overlap,
                    OnBegin = HandleBegin,
                    OnComplete = HandleComplete,
                    OnPause = HandlePause,
                    // ReduceAll is honored per retarget in Replay, so the declared durations survive the flag clearing.
                    IsReducedMotion = true,
                });
                if (_targets.Count == 0)
                    _targets.AddRange(animation.Targets);
                _animations[Key(property)] = animation;
                if (settings.PreserveVelocity ?? parameters.PreserveVelocity ?? false)
                {
                    _momentum[Key(property)] = (settings.Ease ?? parameters.Ease)?.Raw as Spring;
                }
            }
        }
    }

    /// <summary>The canonical name of <paramref name="property"/>, so a property declared by one spelling is read and set by any.</summary>
    private string Key(string property) => _targets.Count == 0 ? property : Presto.Canonicalize(_targets[0], property);

    /// <summary>The targets every property animation shares, empty once <see cref="Revert"/> has run.</summary>
    public IReadOnlyList<object> Targets => _targets;

    /// <summary>The paused animation behind each property, keyed by the property's canonical name.</summary>
    public IReadOnlyDictionary<string, Animation> Animations => _animations;

    /// <summary>The property's current value, or 0 once <see cref="Revert"/> has run.</summary>
    /// <remarks>For an <see cref="Composition.Additive"/> property, without what other animations add to it.</remarks>
    public double Get(PropertyKey property) =>
        _animations.TryGetValue(Key(property.Unwrap()), out var animation) && animation._headTween is { } tween ? Current(tween) : 0;

    private static double Current(Tween tween) =>
        tween._composition == Composition.Additive ? Composer.StandingNumber(tween) : tween._modifier(tween._number);

    /// <summary>Has an idle property read its target's value again, which something else may have moved; true when it had.</summary>
    internal bool Adopt(string property) =>
        _animations.TryGetValue(Key(property), out var animation) && animation.Paused && animation.AdoptValues();

    /// <summary>Whether an animation that is not this animatable's is playing on the property.</summary>
    internal bool IsDrivenElsewhere(string property) => _animations.TryGetValue(Key(property), out var animation) && animation.IsDrivenElsewhere();

    /// <summary>The channels of a color or complex property, empty for a scalar one.</summary>
    public double[] GetChannels(PropertyKey property) =>
        _animations.TryGetValue(Key(property.Unwrap()), out var animation) && animation._headTween is { } tween
            ? tween._composition == Composition.Additive ? Composer.Standing(tween).Numbers ?? [] : tween._numbers
            : [];

    /// <summary>The property's <see cref="MotionValue"/>, mirroring <see cref="Get"/> and updated whenever its animation renders; every call returns the same one.</summary>
    public MotionValue ValueOf(PropertyKey property)
    {
        var key = Key(property.Unwrap());
        if (_values.TryGetValue(key, out var cached))
            return cached;
        _animations.TryGetValue(key, out var animation);
        var value = new MotionValue(animation?.OwnerEngine ?? Engine.Current, [], Get(key));
        // An additive tween never writes its target, which is what raises the render callback.
        if (animation?._headTween is { _composition: Composition.Additive })
            animation.OnUpdate += _ => value.Assign(Get(key));
        else if (animation != null)
            animation._onRender += _ => value.Assign(Get(key));
        _values[key] = value;
        return value;
    }

    /// <summary>Animates the property from where it is now to <paramref name="to"/>; a no-op after <see cref="Revert"/>.</summary>
    /// <returns>This animatable, so calls chain.</returns>
    public Animatable Set(PropertyKey property, double to, double? duration = null, EaseValue? ease = null)
    {
        var key = Key(property.Unwrap());
        if (!_animations.TryGetValue(key, out var animation))
            return this;
        _flung.Remove(key, out var flung);
        if (_momentum.TryGetValue(key, out var declared) && (ease is { } given ? given.Raw as Spring : declared) is { } spring)
        {
            return CarryMomentum(animation, spring, to, duration);
        }
        var index = 0;
        for (var tween = animation._headTween; tween != null; tween = tween._next)
        {
            // Both ends at the new value, so a discrete property snaps to it.
            if (tween.Accessor.Codec is DiscreteCodec discrete)
                tween._fromObject = tween._toObject = discrete.Coerce(to);
            var from = Current(tween);
            Composer.TakeOut(tween);
            tween._fromNumber = from;
            tween._toNumber = to;
            if (ease is { } easeValue)
                tween._ease = easeValue.Resolve(tween.Target, 0, 1, out _);
            else if (flung.Eases is { } eases)
                tween._ease = eases[index++];
            tween._channelEases = null;
            tween._currentTime = 0;
        }
        return Replay(animation, duration ?? (flung.Eases != null ? flung.Duration : null));
    }

    /// <summary>Coasts the property from where it is now at <paramref name="velocity"/> units per engine-time unit, decaying as <paramref name="settings"/> describes.</summary>
    /// <remarks>The inertia replaces the property's ease and duration until the next <see cref="Set(PropertyKey, double, double?, EaseValue?)"/>.</remarks>
    /// <exception cref="NotSupportedException">The property is a color or complex one.</exception>
    public Animatable Fling(PropertyKey property, double velocity, Inertia? settings = null) => Coast(property.Unwrap(), velocity, settings);

    /// <summary>Coasts the property from its current velocity, or from rest when it is not moving, decaying as <paramref name="settings"/> describes.</summary>
    /// <remarks>The inertia replaces the property's ease and duration until the next <see cref="Set(PropertyKey, double, double?, EaseValue?)"/>.</remarks>
    /// <exception cref="NotSupportedException">The property is a color or complex one.</exception>
    public Animatable Fling(PropertyKey property, Inertia? settings = null) => Coast(property.Unwrap(), null, settings);

    private Animatable Coast(string property, double? velocity, Inertia? settings)
    {
        var key = Key(property);
        if (!_animations.TryGetValue(key, out var animation))
            return this;
        for (var tween = animation._headTween; tween != null; tween = tween._next)
        {
            if (tween._valueType is ValueKind.Color or ValueKind.Complex)
                throw new NotSupportedException($"'{key}' is a color or complex property; Fling coasts single numbers only.");
        }
        settings ??= DefaultInertia;
        var eases = _flung.ContainsKey(key) ? null : new List<Ease>();
        var span = 0d;
        for (var tween = animation._headTween; tween != null; tween = tween._next)
        {
            var from = Current(tween);
            var plan = InertiaSolver.Resolve(from, velocity ?? (animation.Paused ? 0 : Velocity(tween, tween._ease, tween._toNumber - tween._fromNumber)), settings);
            var (ease, length) = (plan.Ease, plan.Duration);
            // Released on a bound moving outward: out to the peak and back, as one tween from the bound to the peak.
            if (plan.Then is { } back)
            {
                var (outward, split) = (plan.Ease, plan.Duration / (plan.Duration + back.Duration));
                ease = u => u < split ? outward(u / split) : 1 - back.Ease((u - split) / (1 - split));
                length += back.Duration;
            }
            eases?.Add(tween._ease);
            span = Math.Max(span, length);
            // Captures span itself, so every tween samples over the longest plan once the loop has seen them all.
            tween._ease = u => ease(Math.Min(1, u * span / length));
            tween._channelEases = null;
            Composer.TakeOut(tween);
            tween._fromNumber = from;
            tween._toNumber = plan.To;
            tween._currentTime = 0;
        }
        if (eases != null)
            _flung.Add(key, (eases, animation.Duration));
        return Replay(animation, span);
    }

    /// <inheritdoc cref="Set(PropertyKey, double, double?, EaseValue?)"/>
    /// <remarks>The channel form, for the color and complex properties <see cref="GetChannels"/> reads.</remarks>
    public Animatable Set(PropertyKey property, IReadOnlyList<double> to, double? duration = null, EaseValue? ease = null)
    {
        var key = Key(property.Unwrap());
        if (!_animations.TryGetValue(key, out var animation))
            return this;
        _flung.Remove(key, out var flung);
        if (_momentum.TryGetValue(key, out var declared) && (ease is { } given ? given.Raw as Spring : declared) is { } spring)
        {
            return CarryChannelMomentum(animation, spring, to, duration);
        }
        var index = 0;
        for (var tween = animation._headTween; tween != null; tween = tween._next)
        {
            var from = CurrentChannels(tween);
            Composer.TakeOut(tween);
            for (var i = 0; i < to.Count && i < tween._numbers.Length; i++)
            {
                tween._fromNumbers[i] = from[i];
                tween._toNumbers[i] = to[i];
            }
            if (ease is { } easeValue)
                tween._ease = easeValue.Resolve(tween.Target, 0, 1, out _);
            else if (flung.Eases is { } eases)
                tween._ease = eases[index++];
            tween._channelEases = null;
            tween._currentTime = 0;
        }
        return Replay(animation, duration ?? (flung.Eases != null ? flung.Duration : null));
    }

    /// <summary>Reverts every property to the value it held before the animatable ran and leaves <see cref="Set(PropertyKey, double, double?, EaseValue?)"/> a no-op.</summary>
    public Animatable Revert()
    {
        foreach (var animation in _animations.Values)
        {
            // A scope reverts the property animations first, and a second revert would write the property again.
            if (!((IReleasable)animation).IsReleased)
                animation.Revert();
        }
        _animations.Clear();
        _values.Clear();
        _targets.Clear();
        _callbacks.Revert();
        _released = true;
        return this;
    }

    void IRevertible.Revert() => Revert();

    bool IReleasable.IsReleased => _released;

    private Animatable Replay(Animation animation, double? duration)
    {
        if (duration is { } newDuration)
            animation.Stretch(newDuration);
        animation.Reset(true);
        if (!_defaults.ReduceAll)
        {
            animation.Resume();
            return this;
        }
        animation.Seek(animation.Duration);
        // The engine may never have played it, so nothing else would take it out of its group, which goes on writing the property.
        if (animation is { Completed: true, _headTween._composition: Composition.Additive })
            animation.Cancel();
        return this;
    }

    /// <summary>
    /// Retargets every tween of <paramref name="animation"/> with a copy of <paramref name="spring"/> that starts at the tween's
    /// current velocity. Each copy settles in its own time, so all of them are sampled over the longest one's solver span.
    /// </summary>
    private Animatable CarryMomentum(Animation animation, Spring spring, double to, double? duration)
    {
        var springs = new List<Spring>();
        var span = 0d;
        var settling = 0d;
        for (var tween = animation._headTween; tween != null; tween = tween._next)
        {
            var from = Current(tween);
            var distance = to - from;
            // The solver's velocity is progress per solver second, which is its unit of time scaled back to the engine's.
            var velocity = animation.Paused || distance == 0 ? 0 : Velocity(tween, tween._ease, tween._toNumber - tween._fromNumber) * Constants.K * Globals.TimeScale / distance;
            var thrown = new Spring(spring.Mass, spring.Stiffness, spring.Damping, velocity);
            springs.Add(thrown);
            span = Math.Max(span, thrown.SolverDuration);
            settling = Math.Max(settling, thrown.SettlingDuration);
            Composer.TakeOut(tween);
            tween._fromNumber = from;
            tween._toNumber = to;
            tween._currentTime = 0;
        }

        var index = 0;
        for (var tween = animation._headTween; tween != null; tween = tween._next)
        {
            var thrown = springs[index++];
            tween._ease = t => t >= 1 ? 1 : thrown.Solve(t * span);
            tween._channelEases = null;
        }
        return Replay(animation, duration ?? settling);
    }

    /// <summary>
    /// The channel form of <see cref="CarryMomentum"/>: each channel of each tween gets its own thrown spring. Color RGB
    /// channels carry their velocity in the squared space the renderer blends them in; a channel that does not move stays at rest.
    /// </summary>
    private Animatable CarryChannelMomentum(Animation animation, Spring spring, IReadOnlyList<double> to, double? duration)
    {
        var span = 0d;
        var settling = 0d;
        for (var tween = animation._headTween; tween != null; tween = tween._next)
        {
            var isAdditive = tween._composition == Composition.Additive;
            var from = CurrentChannels(tween);
            var eases = new Ease[from.Length];
            var ends = new double[from.Length];
            for (var i = 0; i < eases.Length; i++)
                ends[i] = i < to.Count ? to[i] : from[i];
            // What an additive tween eases is its distance from the new ends, down to 0.
            var (start, end) = isAdditive ? (from.Zip(ends, static (a, b) => a - b).ToArray(), new double[from.Length]) : (from, ends);
            for (var i = 0; i < eases.Length; i++)
            {
                var thrown = ThrowChannel(tween, i, start, end, spring, atRest: animation.Paused);
                if (thrown != null)
                {
                    span = Math.Max(span, thrown.SolverDuration);
                    settling = Math.Max(settling, thrown.SettlingDuration);
                }
                eases[i] = thrown == null ? AtRest : t => t >= 1 ? 1 : thrown.Solve(t * span);
            }
            Composer.TakeOut(tween);
            from.CopyTo(tween._fromNumbers, 0);
            ends.CopyTo(tween._toNumbers, 0);
            tween._currentTime = 0;
            // The tween's own ease only decides when the renderer rounds, and is what a later Set without an ease plays.
            tween._ease = t => t >= 1 ? 1 : spring.Solve(t * span);
            tween._channelEases = eases;
        }
        return Replay(animation, duration ?? (settling > 0 ? settling : spring.SettlingDuration));
    }

    /// <summary>
    /// Has <paramref name="next"/>, which starts where <paramref name="running"/> stood when it was canceled and eases with
    /// <paramref name="spring"/>, keep the speed of each channel. One of another shape starts from rest.
    /// </summary>
    internal static void Carry(Tween running, Tween next, Spring spring)
    {
        if (next._valueType != running._valueType || next._numbers.Length != running._numbers.Length)
            return;
        var eases = new Ease[next._numbers.Length];
        var from = ModifiedChannels(running);
        for (var i = 0; i < eases.Length; i++)
        {
            var thrown = ThrowChannel(running, i, from, next._toNumbers, spring, atRest: false);
            // Over the spring's own span, so the channel stays in step with whatever else eases with it.
            eases[i] = thrown == null ? AtRest : t => t >= 1 ? 1 : thrown.Solve(t * spring.SolverDuration);
        }
        next._channelEases = eases;
    }

    private static double[] CurrentChannels(Tween tween) =>
        tween._composition == Composition.Additive ? Composer.Standing(tween).Numbers ?? [] : ModifiedChannels(tween);

    private static double[] ModifiedChannels(Tween tween) => Array.ConvertAll(tween._numbers, n => tween._modifier(n));

    private static Spring? ThrowChannel(Tween tween, int i, double[] from, double[] to, Spring spring, bool atRest)
    {
        var isColor = tween._valueType == ValueKind.Color;
        var squared = isColor && i < 3;
        var additive = tween._composition == Composition.Additive;
        var distance = squared ? SquaredTravel(from[i], to[i], from[3], to[3], additive ? 0 : from[3], from[i]) : to[i] - from[i];
        if (distance == 0)
            return null;
        if (atRest)
            return new Spring(spring.Mass, spring.Stiffness, spring.Damping);
        var (oldFromAlpha, oldToAlpha) = isColor ? (tween._fromNumbers[3], tween._toNumbers[3]) : (0, 0);
        var ease = tween._channelEases?[i] ?? tween._ease;
        var (oldFrom, oldTo) = (tween._fromNumbers[i], tween._toNumbers[i]);
        var oldAlpha = !squared || additive ? 0 : Helpers.Lerp(oldFromAlpha, oldToAlpha, Pure(ease)(tween._currentTime / tween._updateDuration));
        var current = tween._modifier(tween._numbers[i]);
        var traveled = squared ? SquaredTravel(oldFrom, oldTo, oldFromAlpha, oldToAlpha, oldAlpha, current) : oldTo - oldFrom;
        var velocity = Velocity(tween, ease, traveled) * Constants.K * Globals.TimeScale;
        // A square changes in proportion to its root, and a retarget starts an additive channel from another delta than it stood at.
        if (squared && velocity != 0 && from[i] != current)
            velocity *= Math.Abs(from[i]) / Math.Max(Math.Abs(current), Math.Sqrt(Math.Abs(velocity) * RootSpan));
        return new Spring(spring.Mass, spring.Stiffness, spring.Damping, velocity / distance);
    }

    /// <summary>How fast a value eased by <paramref name="ease"/> over <paramref name="distance"/> is changing at <paramref name="tween"/>'s current time, in units per engine-time unit.</summary>
    internal static double Velocity(Tween tween, Ease ease, double distance)
    {
        ease = Pure(ease);
        var duration = tween._updateDuration;
        var progress = tween._currentTime / duration;
        var before = Math.Max(0, progress - VelocityStep);
        var after = Math.Min(1, progress + VelocityStep);
        return (ease(after) - ease(before)) / ((after - before) * duration) * distance;
    }

    /// <summary>
    /// How far a color channel's square moves per unit of progress at <paramref name="current"/>, where the channel's alpha is
    /// <paramref name="alpha"/>: the slope of the renderer's premultiplied blend, or its straight one when the alphas match or
    /// <paramref name="alpha"/> leaves nothing to divide by.
    /// </summary>
    private static double SquaredTravel(double from, double to, double fromAlpha, double toAlpha, double alpha, double current) =>
        fromAlpha == toAlpha || alpha <= 0
            ? to * Math.Abs(to) - from * Math.Abs(from)
            : (toAlpha * to * to - fromAlpha * from * from - current * current * (toAlpha - fromAlpha)) / alpha;

    // A spring's own ease raises its OnComplete when sampled past its duration; its pure twin does not.
    private static Ease Pure(Ease ease) => ease.Target is Spring spring && ease == spring.Ease ? spring.PureEase : ease;

    private static bool IsDiscrete(object? targets, string property) =>
        TargetParser.Parse(targets) is [var first, ..] && Presto.ResolveAccessor(first, Presto.Canonicalize(first, property)).Codec is DiscreteCodec;

    private Action<Timer>? Wrap(Action<Animatable>? callback) => callback == null ? null : _ => callback(this);

    private void HandleBegin(Timer _)
    {
        if (_callbacks.Completed)
            _callbacks.Reset();
        _callbacks.Play();
    }

    private void HandleComplete(Timer animation)
    {
        // An ease can end short of 1, and a tween leaving its group drops what it still adds.
        for (var tween = animation._headTween; tween != null; tween = tween._next)
            Composer.KeepDelta(tween);
        HandlePause(animation);
    }

    private void HandlePause(Timer _)
    {
        if (_callbacks.Completed)
            return;
        foreach (var propertyAnimation in _animations.Values)
        {
            if (!propertyAnimation.Paused)
                return;
        }
        _callbacks.Complete();
    }

    private sealed class CallbacksTarget : IMemberTarget
    {
        private static readonly Dictionary<string, IPropertyAccessor> s_members = new()
        {
            [nameof(V)] = ObjectTargetAdapter.MemberAccessor.Of<CallbacksTarget, double>(target => target.V, (target, value) => target.V = value),
        };

        public double V { get; set; }

        IReadOnlyDictionary<string, IPropertyAccessor> IMemberTarget.Members => s_members;
    }
}
