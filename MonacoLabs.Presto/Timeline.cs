using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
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
    private readonly Dictionary<string, double> _labels = [];
    // Iteration times in ascending order.
    private List<(double Time, Action<Timeline>? OnPause)>? _pausePoints;
    // Set while a child is added to a settled timeline: only the children it can chain off are rendered at its position, then rewound.
    private bool _isPlacing;
    // Set for good by a direction or child under which a render at an Add's position can leave a child where an earlier Add put it.
    private bool _rendersAll;
    private double _placingTime;
    private List<Timer>? _placed;

    internal Timeline(TimelineParams parameters) : base(parameters, null, 0)
    {
        var engineDefaults = OwnerEngine.Defaults;
        var playbackEase = parameters.PlaybackEase ?? engineDefaults.PlaybackEase;
        Duration = 0;
        IterationDuration = 0;
        Labels = _labels.AsReadOnly();
        _defaults = parameters.Defaults?.Merge(engineDefaults) ?? engineDefaults;
        Composition = parameters.Composition ?? true;
        ImmediateRender = parameters.ImmediateRender;
        _onRender = parameters.OnRender ?? engineDefaults.OnRender;
        _ease = playbackEase is { } ease ? ease.Resolve(this, 0, 1, out _) : null;
    }

    /// <summary>Named positions children can be added at, a live view of what <see cref="Label(string, TimelinePosition)"/> stored.</summary>
    /// <remarks>Labels are raw times on the timeline, so seeking to one lands on it only when no <see cref="TimelineParams.PlaybackEase"/> or <see cref="Timer.Reversed"/> reshapes the playhead.</remarks>
    public IReadOnlyDictionary<string, double> Labels { get; }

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
        var fitted = iterationDuration;
        var start = position.StartOffset(this);
        for (var i = 0; i < parsedTargets.Count; i++)
        {
            // Every child is positioned against the timeline as it was before the group, not against the child before it.
            Duration = duration;
            IterationDuration = iterationDuration;
            var childParameters = parameters.Id is { } id ? parameters with { Id = $"{id}-{i}" } : parameters;
            var staggered = position.Invoke(parsedTargets[i], i, parsedTargets, start);
            TimelinePosition offset = staggered.Raw is string text ? text : staggered.Raw as double? ?? 0;
            AddChild(new Animation(parsedTargets[i], childParameters, this, ChildPosition(offset, null), index: i, allTargets: parsedTargets), fitted);
            fitted = IterationDuration;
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
        Add(targets, parameters with { Duration = Constants.MinValue, Ease = Eases.None, Composition = MonacoLabs.Presto.Composition.Replace }, position);

    /// <summary>Like <see cref="Set(object?, AnimationParams, TimelinePosition)"/>, with a snapshot of <paramref name="builder"/>.</summary>
    public Timeline Set(object? targets, AnimationBuilder builder, TimelinePosition position = default) =>
        Set(targets, builder.ToParams(), position);

    /// <summary>Like <see cref="Set(object?, AnimationParams, TimelinePosition)"/>, with the fresh builder <paramref name="build"/> configures.</summary>
    public Timeline Set(object? targets, Action<AnimationBuilder> build, TimelinePosition position = default) =>
        Set(targets, Presto.Build(build), position);

    /// <summary>Invokes <paramref name="callback"/> when the playhead reaches <paramref name="position"/>, in either direction.</summary>
    public Timeline Call(Action<Timeline> callback, TimelinePosition position = default) =>
        Add(new TimerParams { Duration = 0, Delay = 0, OnComplete = _ => callback(this) }, position);

    /// <summary>
    /// Stops the timeline at <paramref name="position"/>, by default its end, whenever a frame it plays would carry the playhead
    /// across it, then invokes <paramref name="onPause"/>; seeks pass through, and the point the playhead rests on does not stop it.
    /// </summary>
    /// <remarks>The point is a time on the iteration, where the children are, so it holds when the timeline plays reversed or under a <see cref="Timer.PlaybackEase"/>.</remarks>
    /// <exception cref="ArgumentException"><paramref name="position"/> names a label the timeline does not have.</exception>
    public Timeline AddPause(TimelinePosition position = default, Action<Timeline>? onPause = null)
    {
        var time = ResolvePosition(position);
        var points = _pausePoints ??= [];
        var index = points.Count;
        while (index > 0 && points[index - 1].Time > time)
            index--;
        points.Insert(index, (time, onPause));
        _frameWork |= FrameWork.PausePoints;
        FitChildren();
        return this;
    }

    /// <summary>Names the time <paramref name="position"/> resolves to, so later children can be added at <paramref name="name"/>.</summary>
    public Timeline Label(string name, TimelinePosition position = default)
    {
        _labels[name] = ResolvePosition(position);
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

    /// <summary>Seeks to the time stored under <paramref name="label"/>'s name (see <see cref="Timer.Seek(double, bool)"/>).</summary>
    /// <exception cref="KeyNotFoundException">No label of that name is on the timeline.</exception>
    public Timeline Seek(TimelineLabel label, bool muteCallbacks = false)
    {
        Seek(Labels[label.Name], muteCallbacks);
        return this;
    }

    /// <summary>Pauses an existing timer or animation and drives its <see cref="Timer.CurrentTime"/> from the timeline instead.</summary>
    public Timeline Sync(Timer synced, TimelinePosition position = default) => Sync(synced, 0, synced.Duration, position);

    /// <summary>
    /// Pauses <paramref name="synced"/> and drives its <see cref="Timer.CurrentTime"/> from <paramref name="from"/> to <paramref name="to"/>,
    /// backwards when <paramref name="to"/> is below <paramref name="from"/>, over <paramref name="duration"/> (by default the distance).
    /// </summary>
    public Timeline Sync(Timer synced, double from, double to, TimelinePosition position = default, double? duration = null, EaseValue? ease = null)
    {
        synced.Pause();
        return Add(synced, new AnimationParams
        {
            ["CurrentTime"] = TweenValue.FromTo(from, to),
            Duration = duration ?? Math.Abs(to - from),
            Delay = 0,
            Ease = ease ?? "linear",
            PlaybackEase = "linear",
        }, position);
    }

    /// <summary>
    /// Pauses the timeline and returns a playing animation of its <see cref="Timer.CurrentTime"/> to the time <paramref name="time"/> resolves to,
    /// over <paramref name="duration"/> (by default the distance); a later call takes over from where this one is.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="time"/> names a label the timeline does not have.</exception>
    public Animation TweenTo(TimelinePosition time, double? duration = null, EaseValue? ease = null)
    {
        var to = ResolvePosition(time);
        Pause();
        using var current = OwnerEngine.MakeCurrent();
        return Presto.Animate(this, new AnimationParams
        {
            ["CurrentTime"] = to,
            Duration = duration ?? Math.Abs(to - CurrentTime),
            Delay = 0,
            Ease = ease ?? "linear",
            PlaybackEase = "linear",
            Composition = MonacoLabs.Presto.Composition.Replace,
        });
    }

    /// <summary>Seeks the timeline to the time <paramref name="from"/> resolves to, then plays it as <see cref="TweenTo"/> does.</summary>
    /// <exception cref="ArgumentException"><paramref name="from"/> or <paramref name="to"/> names a label the timeline does not have.</exception>
    public Animation TweenFromTo(TimelinePosition from, TimelinePosition to, double? duration = null, EaseValue? ease = null)
    {
        var start = ResolvePosition(from);
        var end = ResolvePosition(to);
        CurrentTime = start;
        return TweenTo(end, duration, ease);
    }

    /// <summary>Stops this timeline from animating <paramref name="targets"/>, or only their <paramref name="property"/> tweens when one is named.</summary>
    public Timeline Remove(object? targets, PropertyKey? property = null)
    {
        Presto.Remove(targets, this, property);
        return this;
    }

    /// <inheritdoc cref="Timer.Init()"/>
    public override Timeline Init()
    {
        base.Init();
        return this;
    }

    /// <inheritdoc cref="Timer.Stretch"/>
    public override Timeline Stretch(double newDuration)
    {
        base.Stretch(newDuration);
        return this;
    }

    internal override void StretchBy(double timeScale, double newDuration)
    {
        Helpers.ForEachChildren(this, child => child.StretchBy(timeScale, child.Duration * timeScale));
        foreach (var name in _labels.Keys)
            _labels[name] *= timeScale;
        foreach (ref var point in CollectionsMarshal.AsSpan(_pausePoints))
            point.Time *= timeScale;
        base.StretchBy(timeScale, newDuration);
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
        _frameWork &= ~(FrameWork.AtStart | FrameWork.StartPass);
        base.Revert();
        // Upstream passes the revert method to forEachChildren without calling it, so its children keep their animated values.
        Helpers.ForEachChildren(this, static child => child.Revert(), true);
        return this;
    }

    /// <summary>A frame the engine plays: the start pass, then a stop exactly on the first pause point the frame would cross.</summary>
    internal void PlayFrame(double time, TickMode tickMode)
    {
        LeaveStart();
        var index = FirstPausePoint(time - _delay, out var stop);
        if (index < 0)
        {
            Renderer.Tick(this, time, false, false, tickMode);
            return;
        }
        var moves = _moves;
        Renderer.Tick(this, stop + _delay, false, false, TickMode.Auto);
        if (_moves != moves)
            return;
        Pause();
        _pausePoints![index].OnPause?.Invoke(this);
    }

    /// <summary>The first render that is not internal since the last rewind: a timeline given children since then writes their starts first, as <see cref="Init()"/> does.</summary>
    internal void LeaveStart()
    {
        var startPass = (_frameWork & FrameWork.StartPass) != 0;
        _frameWork &= ~(FrameWork.AtStart | FrameWork.StartPass);
        if (!startPass)
            return;
        // Init's rewind, in the order its tick visits the children, made on the children alone so the timeline's playhead, state and hooks are untouched.
        var start = _reverse ? IterationDuration : 0;
        _holding = true;
        for (var child = _reverse ? _head : _tail; child != null; child = _reverse ? child._next : child._prev)
            RenderStart(child, start);
        _holding = false;
    }

    // A tween taking its property over from an outside animation awaits, which the holding timeline skips, so that value is left alone.
    private void RenderStart(Timer child, double time)
    {
        if (child._deferred)
            return;
        for (var tween = child._headTween; tween != null; tween = tween._next)
        {
            tween._awaitsStart = tween._prevRep is { _isOverridden: false } prev && prev.Parent.Parent != this;
        }
        Renderer.Render(child, Helpers.Round((time - child._offset) * child._speed, 12), true, false, TickMode.Force);
        for (var tween = child._headTween; tween != null; tween = tween._next)
            tween._awaitsStart = false;
        ResetTimerProperties(child);
    }

    // Points at 0 or at the end stop nothing beyond what the end does, so every iteration with a point to stop at holds one.
    private int FirstPausePoint(double to, out double stop)
    {
        stop = 0;
        var points = _pausePoints;
        var from = _currentTime;
        to = Math.Min(to, Duration);
        if (points == null || to <= from)
            return -1;
        // A delay or Alternate's mirrored seek can leave the playhead a rounding error short of the point it rests on.
        var resting = (Math.Abs(to) + _delay) * 1e-12;
        var iterationDuration = IterationDuration;
        var period = iterationDuration + _loopDelay;
        for (var iteration = IterationAt(period > 0 ? from : to); iteration < IterationCount && iteration * period < to; iteration++)
        {
            var start = iteration * period;
            // A negative loop delay cuts every iteration but the last one short.
            var isCut = period < iterationDuration && iteration < IterationCount - 1;
            var end = Math.Min(to, isCut ? Math.BitDecrement(start + period) : start + iterationDuration);
            var reversed = _reversed ^ (_alternate && iteration % 2 == 1);
            var found = -1;
            for (var i = 0; i < points.Count; i++)
            {
                var point = points[i].Time;
                if (point <= 0 || point >= iterationDuration)
                    continue;
                var time = _ease == null
                    ? start + (reversed ? iterationDuration - point : point)
                    : Bisect(Math.Max(from, start), end, start, reversed, point);
                if (time - from > resting && time <= end && (found < 0 || time < stop))
                {
                    found = i;
                    stop = time;
                }
            }
            if (found >= 0)
                return found;
        }
        return -1;
    }

    // The first time in (from, to] at which the eased iteration time reaches point, or NaN when it does not cross it there.
    private double Bisect(double from, double to, double start, bool reversed, double point)
    {
        if (to <= from)
            return double.NaN;
        var before = EasedIterationTime(from - start, reversed) - point;
        var after = EasedIterationTime(to - start, reversed) - point;
        var rising = before < 0;
        if (before == 0 || (rising ? after < 0 : after > 0))
            return double.NaN;
        while (true)
        {
            var middle = from + (to - from) / 2;
            if (middle <= from || middle >= to)
                return to;
            var value = EasedIterationTime(middle - start, reversed);
            if (rising ? value >= point : value <= point)
                to = middle;
            else
                from = middle;
        }
    }

    // The iteration time the renderer derives from the time elapsed in an iteration.
    private double EasedIterationTime(double elapsed, bool reversed)
    {
        var iterationDuration = IterationDuration;
        return iterationDuration * _ease!((reversed ? iterationDuration - elapsed : elapsed) / iterationDuration);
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
        if (childDuration is <= Constants.MinValue or double.NaN)
            time -= Constants.MinValue;
        // Left over from an Add whose function value threw.
        ForgetPlaced();
        _isPlacing = _isSettled && !_rendersAll;
        _placingTime = time;
        if (Composition && _isPlacing)
            Renderer.Render(this, time, true, true, TickMode.Auto);
        else if (Composition)
            Renderer.Tick(this, time, true, true, TickMode.Auto);
        return time;
    }

    /// <summary>Renders the children holding a tween in <paramref name="siblings"/> at the position <paramref name="added"/> is being built for.</summary>
    internal void PlaceSiblings(TweenSiblings siblings, Timer added)
    {
        if (!_isPlacing || !Composition)
            return;
        for (var sibling = siblings._head; sibling != null; sibling = sibling._nextRep)
        {
            var child = sibling.Parent;
            if (child.Parent != this || child == added || child._isPlaced)
                continue;
            child._isPlaced = true;
            (_placed ??= []).Add(child);
            Renderer.RenderChildInternally(this, child, _placingTime, TickMode.Auto);
        }
    }

    // What Init(true) does to a timeline whose other children already stand at the start.
    private void RewindPlaced(Timer added)
    {
        var backwards = added._prev?.Backwards;
        _iterationTime = IterationDuration;
        Renderer.Render(this, 0, true, true, TickMode.Force);
        if (backwards != Backwards)
        {
            for (var child = _head; child != null; child = child._next)
                child.Backwards = Backwards;
        }
        Rewind(added);
        if (_placed != null)
        {
            foreach (var child in _placed)
                Rewind(child);
        }
        ForgetPlaced();
        ResetTimerProperties(this);
        if (_autoplay)
            Resume();

        void Rewind(Timer child)
        {
            Renderer.RenderChildInternally(this, child, 0, TickMode.Force);
            ResetTimerProperties(child);
        }
    }

    /// <summary>Has every later <c>Add</c> render all the children, as a reversed or alternating child needs.</summary>
    internal void RenderAllOnAdd() => _rendersAll = true;

    private void ForgetPlaced()
    {
        if (_placed == null)
            return;
        foreach (var child in _placed)
            child._isPlaced = false;
        _placed.Clear();
    }

    private void AddChild(Timer child, double fitted = 0)
    {
        var isPlacing = _isPlacing;
        _isPlacing = false;
        // An animation's duration is only known once built (defaults, a function, ReduceAll), so it gets the setter shift here.
        if (child is Animation { Duration: <= Constants.MinValue } animation)
            animation.ShiftOffset(-Constants.MinValue);
        if (Composition)
            child.Init(true);
        Helpers.AddChild(this, child);
        _rendersAll |= _reversed || _alternate || child._reversed || child._alternate || child._offset + child._delay + child.Duration < 0;
        IterationDuration = Math.Max(IterationDuration, fitted);
        FitChild(child);
        if (isPlacing)
            UpdateDuration();
        else
            FitChildren();
        if (Composition && isPlacing)
            RewindPlaced(child);
        else if (Composition)
            Init(true);
        _isSettled = true;
        if ((_frameWork & FrameWork.AtStart) != 0)
            _frameWork |= FrameWork.StartPass;
        OwnerEngine.TimerCreated?.Invoke(child);
    }

    // The latest pause point, which the iteration may not end before.
    internal double PausePointsEnd => _pausePoints is [.., var last] ? last.Time : 0;

    internal void FitChildren()
    {
        if (PausePointsEnd > IterationDuration)
            IterationDuration = PausePointsEnd;
        for (var child = _head; child != null; child = child._next)
            FitChild(child);
        UpdateDuration();
    }

    private void FitChild(Timer child)
    {
        var end = child._offset + child._delay + child.Duration;
        if (end > IterationDuration)
            IterationDuration = end;
    }
}
