using System.Runtime.CompilerServices;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Targets;

namespace MonacoLabs.Presto;

/// <summary>
/// A timer whose children are other timers and animations: its duration starts at 0 and
/// grows as children are added at the positions <see cref="TimelinePosition"/> resolves.
/// </summary>
public sealed class Timeline : Timer
{
    private readonly PrestoDefaults _defaults;

    internal Timeline(TimelineParams parameters) : base(parameters, null, 0)
    {
        var engineDefaults = OwnerEngine.Defaults;
        var playbackEase = parameters.PlaybackEase ?? engineDefaults.PlaybackEase;
        Duration = 0;
        IterationDuration = 0;
        Labels = new();
        _defaults = parameters.Defaults?.Merge(engineDefaults) ?? engineDefaults;
        Composition = parameters.Composition ?? true;
        ImmediateRender = parameters.ImmediateRender;
        _onRender = parameters.OnRender ?? engineDefaults.OnRender;
        _ease = playbackEase is { } ease ? ease.Resolve(this, 0, 1, out _) : null;
    }

    /// <summary>Named positions children can be added at.</summary>
    /// <remarks>Labels are raw times on the timeline, so seeking to one lands on it only when no <see cref="TimelineParams.PlaybackEase"/> or <see cref="Timer.Reversed"/> reshapes the playhead.</remarks>
    public Dictionary<string, double> Labels { get; }

    /// <inheritdoc cref="TimelineParams.Composition"/>
    public bool Composition { get; }

    internal bool? ImmediateRender { get; }

    internal override PrestoDefaults ChildDefaults => _defaults;

    /// <summary>Adds an animation of <paramref name="targets"/> at <paramref name="position"/>, which defaults to the end of the timeline.</summary>
    [OverloadResolutionPriority(1)]
    public Timeline Add(object? targets, AnimationParams parameters, TimelinePosition position = default)
    {
        _hasChildren = true;
        AddChild(new Animation(targets, parameters, this, ChildPosition(position, null)));
        return this;
    }

    /// <summary>Adds one child per target, each at the position <paramref name="position"/> staggers that target to.</summary>
    [OverloadResolutionPriority(1)]
    public Timeline Add(object? targets, AnimationParams parameters, Stagger position)
    {
        _hasChildren = true;
        var parsedTargets = TargetParser.Parse(targets);
        var duration = Duration;
        var iterationDuration = IterationDuration;
        var start = position.StartOffset(this);
        for (var i = 0; i < parsedTargets.Count; i++)
        {
            // Every child is positioned against the timeline as it was before the group, not against the child before it.
            Duration = duration;
            IterationDuration = iterationDuration;
            var childParameters = parameters.Id is { } id ? parameters with { Id = $"{id}-{i}" } : parameters;
            var staggered = position.Invoke(parsedTargets[i], i, parsedTargets, start);
            TimelinePosition offset = staggered.Raw is string text ? text : staggered.Raw as double? ?? 0;
            AddChild(new Animation(parsedTargets[i], childParameters, this, ChildPosition(offset, null), index: i, allTargets: parsedTargets));
        }
        return this;
    }

    /// <summary>Adds an animation of <paramref name="targets"/> built from a snapshot of <paramref name="builder"/>.</summary>
    public Timeline Add(object? targets, AnimationBuilder builder, TimelinePosition position = default) =>
        Add(targets, builder.ToParams(), position);

    /// <summary>Adds one child per target built from a snapshot of <paramref name="builder"/>, each at its staggered position.</summary>
    public Timeline Add(object? targets, AnimationBuilder builder, Stagger position) => Add(targets, builder.ToParams(), position);

    /// <summary>Adds an animation of <paramref name="targets"/> built from the fresh builder <paramref name="build"/> configures.</summary>
    public Timeline Add(object? targets, Action<AnimationBuilder> build, TimelinePosition position = default) =>
        Add(targets, Presto.Build(build), position);

    /// <summary>Adds one child per target built from the fresh builder <paramref name="build"/> configures, each at its staggered position.</summary>
    public Timeline Add(object? targets, Action<AnimationBuilder> build, Stagger position) => Add(targets, Presto.Build(build), position);

    /// <summary>
    /// Adds a plain timer at <paramref name="position"/>. The parameters must be written as <c>new TimerParams { … }</c>,
    /// since a bare <c>new() { … }</c> is ambiguous with the targets overload.
    /// </summary>
    public Timeline Add(TimerParams parameters, TimelinePosition position = default)
    {
        _hasChildren = true;
        AddChild(new Timer(parameters, this, ChildPosition(position, parameters.Duration)));
        return this;
    }

    /// <summary>Adds an animation that writes its values instantly at <paramref name="position"/>, replacing whatever the earlier children left there.</summary>
    [OverloadResolutionPriority(1)]
    public Timeline Set(object? targets, AnimationParams parameters, TimelinePosition position = default) =>
        Add(targets, parameters with { Duration = Constants.MinValue, Composition = MonacoLabs.Presto.Composition.Replace }, position);

    /// <summary>Like <see cref="Set(object?, AnimationParams, TimelinePosition)"/>, with a snapshot of <paramref name="builder"/>.</summary>
    public Timeline Set(object? targets, AnimationBuilder builder, TimelinePosition position = default) =>
        Set(targets, builder.ToParams(), position);

    /// <summary>Like <see cref="Set(object?, AnimationParams, TimelinePosition)"/>, with the fresh builder <paramref name="build"/> configures.</summary>
    public Timeline Set(object? targets, Action<AnimationBuilder> build, TimelinePosition position = default) =>
        Set(targets, Presto.Build(build), position);

    /// <summary>Invokes <paramref name="callback"/> when the playhead reaches <paramref name="position"/>, in either direction.</summary>
    public Timeline Call(Action<Timeline> callback, TimelinePosition position = default) =>
        Add(new TimerParams { Duration = 0, Delay = 0, OnComplete = _ => callback(this) }, position);

    /// <summary>Names the time <paramref name="position"/> resolves to, so later children can be added at <paramref name="name"/>.</summary>
    public Timeline Label(string name, TimelinePosition position = default)
    {
        Labels[name] = ResolvePosition(position);
        return this;
    }

    /// <summary>Like <see cref="Label(string, TimelinePosition)"/>, handing back a <paramref name="label"/> handle to position children and seek with.</summary>
    public Timeline Label(string name, out TimelineLabel label, TimelinePosition position = default)
    {
        label = new TimelineLabel(name);
        return Label(name, position);
    }

    /// <summary>Like <see cref="Label(string, TimelinePosition)"/>, for a handle declared earlier.</summary>
    public Timeline Label(TimelineLabel label, TimelinePosition position = default) => Label(label.Name, position);

    /// <summary>Seeks to the time stored under <paramref name="label"/>'s name (see <see cref="Timer.Seek(double, bool, bool)"/>).</summary>
    /// <exception cref="KeyNotFoundException">No label of that name is on the timeline.</exception>
    public Timeline Seek(TimelineLabel label, bool muteCallbacks = false)
    {
        Seek(Labels[label.Name], muteCallbacks);
        return this;
    }

    /// <summary>Pauses an existing timer or animation and drives its <see cref="Timer.CurrentTime"/> from the timeline instead.</summary>
    public Timeline Sync(Timer synced, TimelinePosition position = default)
    {
        synced.Pause();
        var duration = synced.Duration;
        return Add(synced, new AnimationParams
        {
            ["CurrentTime"] = TweenValue.FromTo(0, duration),
            Duration = duration,
            Delay = 0,
            Ease = "linear",
            PlaybackEase = "linear",
        }, position);
    }

    /// <summary>Stops this timeline from animating <paramref name="targets"/>, or only their <paramref name="property"/> tweens when one is named.</summary>
    public Timeline Remove(object? targets, PropertyKey? property = null)
    {
        Presto.Remove(targets, this, property);
        return this;
    }

    /// <inheritdoc cref="Timer.Init"/>
    public override Timeline Init(bool internalRender = false)
    {
        base.Init(internalRender);
        return this;
    }

    /// <inheritdoc cref="Timer.Stretch"/>
    public override Timeline Stretch(double newDuration)
    {
        var currentDuration = Duration;
        if (currentDuration == Helpers.NormalizeTime(newDuration)) return this;
        var timeScale = newDuration / currentDuration;
        Helpers.ForEachChildren(this, child => child.Stretch(child.Duration * timeScale));
        foreach (var name in Labels.Keys) Labels[name] *= timeScale;
        base.Stretch(newDuration);
        return this;
    }

    /// <summary>Re-evaluates the function based values of every child animation against the targets' current state.</summary>
    public Timeline Refresh()
    {
        Helpers.ForEachChildren(this, static child => (child as Animation)?.Refresh());
        return this;
    }

    /// <inheritdoc cref="Timer.Revert"/>
    public override Timeline Revert()
    {
        base.Revert();
        // Upstream passes the revert method to forEachChildren without calling it, so its children keep their animated values.
        Helpers.ForEachChildren(this, static child => child.Revert(), true);
        return this;
    }

    // Parsed even under ReduceAll, so an unknown label still throws.
    private double ResolvePosition(TimelinePosition position)
    {
        var time = position.Parse(this);
        return OwnerEngine.Defaults.ReduceAll ? 0 : time;
    }

    // Renders the timeline at the resolved time so the child starts from the values its siblings leave behind.
    private double ChildPosition(TimelinePosition position, double? childDuration)
    {
        var time = ResolvePosition(position);
        // A setter or 0 duration child starts one minValue early so its end value lands on the requested position.
        if (childDuration <= Constants.MinValue) time -= Constants.MinValue;
        if (Composition) Renderer.Tick(this, time, true, true, TickMode.Auto);
        return time;
    }

    private void AddChild(Timer child)
    {
        // An animation's duration is only known once built (defaults, a function, ReduceAll), so it gets the setter shift here.
        if (child is Animation { Duration: <= Constants.MinValue } animation) animation.ShiftOffset(-Constants.MinValue);
        if (Composition) child.Init(true);
        Helpers.AddChild(this, child);
        FitChildren();
        if (Composition) Init(true);
        OwnerEngine.TimerCreated?.Invoke(child);
    }

    internal void FitChildren()
    {
        for (var sibling = _head; sibling != null; sibling = sibling._next)
        {
            var siblingEnd = sibling._offset + sibling._delay + sibling.Duration;
            if (siblingEnd > IterationDuration) IterationDuration = siblingEnd;
        }
        UpdateDuration();
    }
}
