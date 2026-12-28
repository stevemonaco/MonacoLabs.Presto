namespace MonacoLabs.Presto;

/// <summary>
/// Parameters for animations: property tweens through the indexer (<c>["X"] = 100</c>) mixed with timer settings and the
/// tween defaults every property inherits. <see cref="Duration"/> and <see cref="Delay"/> hide the <see cref="TimerParams"/>
/// members because they also accept a <see cref="FunctionValue"/>; the base members stay <c>null</c>, so the timer
/// constructor starts from its infinite/zero defaults and the animation then overrides them with the tween-derived values.
/// </summary>
public record AnimationParams : TimerParams
{
    /// <summary>The value every target animates <paramref name="property"/> to.</summary>
    public TweenValue this[PropertyKey property]
    {
        get => Properties[property.Unwrap()];
        init => Properties[property.Unwrap()] = value;
    }

    /// <summary>A <c>with</c> copy shares this dictionary; every consumer only reads it.</summary>
    internal OrderedDictionary<string, TweenValue> Properties { get; init; } = new();

    /// <summary>How long each property takes, in milliseconds, or a <see cref="FunctionValue"/> giving each target its own; a negative or NaN one counts as 0.</summary>
    public new TweenValue? Duration { get; init; }

    /// <summary>How long each property waits before it starts, in milliseconds, or a <see cref="FunctionValue"/> or <see cref="Stagger"/> giving each target its own.</summary>
    public new TweenValue? Delay { get; init; }

    /// <summary>The ease applied to every property's own progress; a <see cref="Spring"/> also decides the duration.</summary>
    public EaseValue? Ease { get; init; }

    /// <summary>An ease applied to the animation's playhead instead of to each property, so the whole animation including its delays is eased at once.</summary>
    public EaseValue? PlaybackEase { get; init; }

    /// <summary>Maps every interpolated number just before it is written, for rounding, clamping or wrapping.</summary>
    public Func<double, double>? Modifier { get; init; }

    /// <summary>How these tweens meet tweens already running on the same target properties.</summary>
    public Composition? Composition { get; init; }

    /// <summary>
    /// Whether creating, resetting or restarting the animation writes its start values at once, through its delay; <c>true</c> by default.
    /// When false, each property is left alone until the playhead reaches its tween.
    /// </summary>
    public bool? ImmediateRender { get; init; }

    /// <summary>
    /// Whether a <see cref="Spring"/> that replaces a tween still moving the same property starts at the speed the value has, instead of
    /// from rest; <c>false</c> by default. The carried speed also changes how long the spring takes to settle.
    /// </summary>
    /// <remarks>Only the first keyframe of an animation that starts at once keeps the speed; a delayed one and a timeline's child start from rest.</remarks>
    public bool? PreserveVelocity { get; init; }

    /// <summary>Animates the properties through a sequence of frames rather than straight to a single value.</summary>
    public Keyframes? Keyframes { get; init; }

    /// <summary>Called after the tweens have been written each frame, once per animation rather than once per target.</summary>
    public Action<Timer>? OnRender { get; init; }

    /// <summary>
    /// The form played while the owner engine's <see cref="PrestoDefaults.ReducedMotion"/> is set, as <see cref="AnimationBuilder.WhenReduced"/>
    /// gives a builder: its properties and keyframes replace these, and the settings and callbacks it sets override these.
    /// </summary>
    /// <remarks>
    /// A <see cref="WhenReduced"/> inside this one is ignored, and <see cref="PrestoDefaults.ReduceAll"/> leaves the reduced form alone.
    /// <see cref="AnimationBuilder.ToParams"/> puts a builder's reduced form here.
    /// </remarks>
    public AnimationParams? WhenReduced { get; init; }

    /// <summary>Set on params built from a <see cref="AnimationBuilder.WhenReduced"/> alternative, which <see cref="PrestoDefaults.ReduceAll"/> leaves alone.</summary>
    internal bool IsReducedMotion { get; init; }

    /// <summary>Resolves every tween's ends at creation even while <see cref="ImmediateRender"/> is false, as the compositor's mirror needs.</summary>
    internal bool ResolvesAtCreation { get; init; }

    /// <summary>Creates the animation canceled, its tweens in no sibling list until it is first reset, restarted or seeked.</summary>
    internal bool CreatedDetached { get; init; }

    /// <summary>
    /// The moving tween each property takes over from, by canonical name, for a target of its own that has no siblings to find it among,
    /// as the compositor's mirror has. One that is paused, waiting or done is left out. Such an animation is only sampled, so its springs do not complete.
    /// </summary>
    internal IReadOnlyDictionary<string, Tween>? TakesOver { get; init; }

    /// <summary>What a host replays the animation for when it changes, opaque to the core.</summary>
    internal object? ReplayOn { get; init; }

    /// <summary>
    /// The params to play on <paramref name="engine"/>: these, or merged with <see cref="WhenReduced"/> while its defaults ask for
    /// reduced motion, with deferred color keyframes expanded against <paramref name="defaults"/> (the engine's when null).
    /// </summary>
    internal AnimationParams Resolve(Engine engine, PrestoDefaults? defaults = null)
    {
        var p = WhenReduced is not { } r || !engine.Defaults.ReducedMotion ? this : Merge(r);
        OrderedDictionary<string, TweenValue>? expanded = null;
        foreach (var (name, value) in p.Properties)
        {
            if (value.Raw is TweenValue[] frames && TweenKeyframesBuilder.Expand(frames, defaults ?? engine.Defaults) is var colors && colors != frames)
                (expanded ??= new(p.Properties))[name] = colors;
        }
        return expanded == null ? p : p with { Properties = expanded };
    }

    /// <summary>These params with the reduced form <paramref name="r"/> laid over them.</summary>
    internal AnimationParams Merge(AnimationParams r) =>
        this with
        {
            Properties = r.Properties,
            Keyframes = r.Keyframes,
            Duration = r.Duration ?? Duration,
            Delay = r.Delay ?? Delay,
            Ease = r.Ease ?? Ease,
            PlaybackEase = r.PlaybackEase ?? PlaybackEase,
            Modifier = r.Modifier ?? Modifier,
            Composition = r.Composition ?? Composition,
            ImmediateRender = r.ImmediateRender ?? ImmediateRender,
            PreserveVelocity = r.PreserveVelocity ?? PreserveVelocity,
            OnRender = r.OnRender ?? OnRender,
            Id = r.Id ?? Id,
            LoopDelay = r.LoopDelay ?? LoopDelay,
            Reversed = r.Reversed ?? Reversed,
            Alternate = r.Alternate ?? Alternate,
            Loop = r.Loop ?? Loop,
            Autoplay = r.Autoplay ?? Autoplay,
            FrameRate = r.FrameRate ?? FrameRate,
            PlaybackRate = r.PlaybackRate ?? PlaybackRate,
            Priority = r.Priority != TimerParams.DefaultPriority ? r.Priority : Priority,
            OnBegin = r.OnBegin ?? OnBegin,
            OnBeforeUpdate = r.OnBeforeUpdate ?? OnBeforeUpdate,
            OnUpdate = r.OnUpdate ?? OnUpdate,
            OnLoop = r.OnLoop ?? OnLoop,
            OnPause = r.OnPause ?? OnPause,
            OnComplete = r.OnComplete ?? OnComplete,
            HostLifetime = r.HostLifetime ?? HostLifetime,
            WhenReduced = null,
            IsReducedMotion = true,
        };
}
