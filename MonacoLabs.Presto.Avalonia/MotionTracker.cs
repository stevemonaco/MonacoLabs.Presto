using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Diagnostics;
using MonacoLabs.Presto.Effects;
using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Text;
using MonacoLabs.Presto.Transforms;
using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto;

/// <summary>
/// An element's motion states at run time: which hold, which one wins each property, and the animations that move each
/// property to its winner or back to rest. It acts only when a condition changes, never per frame.
/// </summary>
internal sealed class MotionTracker
{
    internal static readonly char[] Separators = [' ', ',', '\t', '\r', '\n'];

    // The channels that make up one composition property, which an animation can only take whole.
    private static readonly string[][] s_sharedChannels = [["X", "Y"], ["Scale", "ScaleX", "ScaleY"]];

    private readonly Control _control;
    private readonly List<Entry> _entries = [];
    private readonly List<Entry> _added = [];
    private readonly HashSet<string> _tokens = [];
    // The animation that last moved each property; a return to rest reverts the property only while it is still the driver.
    private readonly Dictionary<string, StateDriver> _drivers = [];
    private Dictionary<string, Entry> _winners = [];
    private Dictionary<string, Entry> _resolved = [];
    private Dictionary<Entry, List<string>>? _entering;
    private Dictionary<Entry, List<string>>? _leaving;
    private MotionStates? _states;
    private MotionStates? _localStates;
    private bool _subscribedToStates;
    private bool _listening;
    private bool _pressed;
    private bool _hoverable;
    private bool _hovered;
    private bool _followsVisibility;
    private TopLevel? _watched;
    private readonly Action _follow;
    private Engine? _engine;
    private bool _holdsLoop;
    private bool _compositor;
    private bool _switched;

    public MotionTracker(Control control)
    {
        PrestoAvalonia.EnsureInitialized();
        _control = control;
        _follow = HandleReducedMotionChanged;
        control.Classes.CollectionChanged += HandleClassesChanged;
        SubscribeLast();
        _subscribedToStates = control.IsAttachedToVisualTree();
        ResolveSource();
        ReadTokens();
        Rebuild();
    }

    public bool HasAdded => _added.Count > 0;

    /// <summary>Puts the tree handlers behind those of <see cref="Presence"/>, so states take over its arrival and its exit snapshots them.</summary>
    public void SubscribeLast()
    {
        _control.AttachedToVisualTree -= HandleAttached;
        _control.AttachedToVisualTree += HandleAttached;
        _control.DetachedFromVisualTree -= HandleDetached;
        _control.DetachedFromVisualTree += HandleDetached;
    }

    /// <summary>
    /// Moves states on the compositor to the UI thread if a new <see cref="StateLoan"/> asks for it, where they go on from where they are
    /// drawn, or with <paramref name="stand"/> stand still there.
    /// </summary>
    /// <returns>Whether they stand still.</returns>
    public bool Lend(bool stand)
    {
        if (!_compositor || !IsLent(_entries))
            return false;
        SwitchThread();
        if (stand)
            _switched = false;
        else if (_switched)
            Evaluate();
        return stand;
    }

    /// <summary>Returns the states to their own thread unless another <see cref="StateLoan"/> keeps them; <paramref name="replay"/> plays them on either way.</summary>
    public void TakeBack(bool replay = false)
    {
        if (_compositor || !_control.IsAttachedToVisualTree())
            return;
        _switched = replay;
        ChooseThread(_entries);
        if (_switched)
            Evaluate();
    }

    public void Release()
    {
        _control.Classes.CollectionChanged -= HandleClassesChanged;
        _control.AttachedToVisualTree -= HandleAttached;
        _control.DetachedFromVisualTree -= HandleDetached;
        SubscribeStates(false);
        Listen(false);
        ListenForHover(false);
        FollowVisibility(false);
        Stop();
        Source = null;
        StateLoan.ReturnLoops(_control);
    }

    /// <summary>Re-reads the sugar properties, <see cref="Motion.StatesProperty"/> and <see cref="Motion.LocalStatesProperty"/> into the ordered state list.</summary>
    public void Rebuild()
    {
        RebuildEntries();
        Evaluate();
    }

    private void RebuildEntries()
    {
        foreach (var entry in _entries)
            entry.Active = false;
        _entries.Clear();
        AddSugar(":pointerover", Motion.GetHover(_control));
        AddSugar(":focus-visible", Motion.GetFocus(_control));
        AddSugar(":pressed", Motion.GetPress(_control));
        AddList(ref _states, Motion.GetStates(_control));
        AddList(ref _localStates, Motion.GetLocalStates(_control));
        _entries.AddRange(_added);
        ListenAsNeeded();
        try
        {
            ChooseThread(_entries);
        }
        catch
        {
            // No later change may play them on a thread that was not asked for.
            _entries.Clear();
            throw;
        }
    }

    private void ChooseThread(IReadOnlyList<Entry> entries)
    {
        var thread = PrestoAvalonia.GetThread(_control);
        var compositor = thread != AnimationThread.UIThread && !IsLent(entries);
        if (compositor && Unfit(entries) is var (builder, reason))
        {
            if (thread == AnimationThread.Compositor)
                throw new NotSupportedException($"The motion states of this {_control.GetType().Name} ask for the compositor, which has no counterpart for {reason}.");
            ThreadChoice.NoteFallback(_control, builder, "Motion", reason);
            compositor = false;
        }
        // A property of a removed state, such as a Width, may still have to return to rest on the UI thread.
        if (compositor && !_compositor)
            compositor = DriversFit();
        if (compositor != _compositor)
            SwitchThread();
    }

    private bool DriversFit() => _drivers.Keys.All(property => CompositorProperty.Resolve(property, _control) != null && Decodes(Rest(property)));

    private bool IsLent(IReadOnlyList<Entry> entries, IReadOnlyList<StateLoan>? except = null) =>
        StateLoan.On(_control).Except(except ?? []).Any(loan => loan.Stands || entries.Any(entry => entry.State.Motion is { } motion && loan.Combines(Moved(motion.Resolve()))));

    /// <summary>Whether a state moves or holds <paramref name="property"/>, given its canonical name, or returns it to rest.</summary>
    public bool Drives(string property) => _drivers.ContainsKey(property);

    /// <summary>Whether an animation of <paramref name="other"/> combines with what the states move or hold on the UI thread.</summary>
    public bool Moves(IEnumerable<string> other) => !_compositor && ThreadChoice.Combine(_control, other, _drivers.Keys);

    /// <summary>The same, for states that would not go back to the compositor once <paramref name="ending"/> are over.</summary>
    public bool Keeps(IEnumerable<string> other, IReadOnlyList<StateLoan> ending) =>
        Moves(other) && (PrestoAvalonia.GetThread(_control) == AnimationThread.UIThread || IsLent(_entries, ending) || Unfit(_entries) != null || !DriversFit());

    private void SwitchThread()
    {
        _compositor = !_compositor;
        if (_drivers.Count == 0)
            return;
        var stood = CompositorScratch.Seed(_control, _drivers.Keys);
        // A return to rest has no winner, and has to start again.
        foreach (var (property, driver) in _drivers)
            _winners.TryAdd(property, driver.Entry!);
        // On its way to rest, or the app's own, so it is left where the element has it.
        foreach (var channel in Untaken(_drivers.Keys))
            Presto.Set(stood, new AnimationParams { [channel] = TweenValue.Of(Presto.Get(_control, channel)) });
        string[] properties = [.. _drivers.Keys];
        if (stood.HandOver(_control, StopDrivers, onCompositor: _compositor) is { } stand)
        {
            var holding = new StateDriver(_control, null, stand as Animation, stand as CompositorAnimation);
            foreach (var property in properties)
                _drivers[property] = holding;
        }
        _switched = true;
    }

    private (AnimationBuilder Builder, string Reason)? Unfit(IReadOnlyList<Entry> entries)
    {
        var channels = new Dictionary<CompositorTrackKind, HashSet<string>>();
        foreach (var entry in entries)
        {
            if (entry.State.Motion is { } motion && Unfit(motion, channels) is { } reason)
                return (motion, reason);
            if (entry.State.Leave is { } leave && Unfit(leave, null) is { } timing)
                return (leave, timing);
        }
        return null;
    }

    private string? Unfit(AnimationBuilder builder, Dictionary<CompositorTrackKind, HashSet<string>>? channels)
    {
        var parameters = builder.ToParams();
        return Unfit(parameters with { WhenReduced = null }, channels)
            ?? (parameters.WhenReduced is { } reduced ? Unfit(parameters.Merge(reduced), channels) : null);
    }

    // The channels the states checked so far move of each composition property; null for a Leave, which only times.
    private string? Unfit(AnimationParams form, Dictionary<CompositorTrackKind, HashSet<string>>? channels)
    {
        form = form.Resolve(Engine.Current);
        form = form with { Properties = new(Expand(form)), Keyframes = null, Composition = null, HostLifetime = null };
        var reason = PrestoAvalonia.FallbackReason(_control, form);
        if (reason != null || channels == null)
            return reason;
        foreach (var (name, value) in form.Properties)
        {
            // A composition brush draws one kind for the whole run, which keyframes reached from any other state's brush may not.
            if (CompositorProperty.Find(name) == null && (IsKeyframed(value) || !Decodes(Rest(Presto.Canonicalize(_control, name)))))
                return name;
        }
        foreach (var moved in form.Properties.Keys.Select(CompositorProperty.Find).OfType<CompositorProperty>().GroupBy(property => property.Kind, property => property.Channel))
        {
            if (channels.TryAdd(moved.Key, [.. moved]) || channels[moved.Key].SetEquals(moved))
                continue;
            return $"states that move different parts of {moved.Key} ({string.Join(", ", channels[moved.Key].Union(moved))})";
        }
        return null;
    }

    private static bool Decodes(TweenValue brush) => CompositorCompiler.Decodes(brush.Raw, Presto.Codecs[typeof(IBrush)]);

    private static IEnumerable<string> Untaken(ICollection<string> properties) =>
        s_sharedChannels.Where(channels => channels.Any(properties.Contains)).SelectMany(channels => channels.Except(properties));

    private void AddList(ref MotionStates? field, MotionStates? list)
    {
        if (list != null)
        {
            foreach (var state in list)
                _entries.Add(Create(state));
        }

        if (list == field)
            return;
        if (_subscribedToStates && field != null)
            field.CollectionChanged -= HandleStatesChanged;
        if (_subscribedToStates && list != null)
            list.CollectionChanged += HandleStatesChanged;
        field = list;
    }

    private void SubscribeStates(bool subscribe)
    {
        if (subscribe == _subscribedToStates)
            return;
        _subscribedToStates = subscribe;
        if (subscribe)
        {
            if (_states != null)
                _states.CollectionChanged += HandleStatesChanged;
            if (_localStates != null)
                _localStates.CollectionChanged += HandleStatesChanged;
        }
        else
        {
            if (_states != null)
                _states.CollectionChanged -= HandleStatesChanged;
            if (_localStates != null)
                _localStates.CollectionChanged -= HandleStatesChanged;
        }
    }

    /// <summary>The ancestor whose <c>Motion.State</c> this element follows, if any.</summary>
    public Control? Source { get; private set; }

    /// <summary>Re-reads the tokens and plans the move to the states that now hold, returning whether <see cref="Play"/> has anything to play.</summary>
    public bool Prepare()
    {
        ReadTokens();
        return Plan();
    }

    /// <summary>Adds <paramref name="state"/> after every declared state, so it wins the properties it shares with them.</summary>
    public Entry Add(MotionState state)
    {
        var entry = Create(state);
        ChooseThread([.. _entries, entry]);
        _added.Add(entry);
        _entries.Add(entry);
        ListenAsNeeded();
        Evaluate();
        return entry;
    }

    public void Remove(Entry entry)
    {
        if (!_added.Remove(entry))
            return;
        _entries.Remove(entry);
        entry.Active = false;
        ListenAsNeeded();
        Evaluate();
    }

    private void ListenAsNeeded()
    {
        var pressable = false;
        var hoverable = false;
        var loops = false;
        foreach (var entry in _entries)
        {
            pressable |= entry.Condition.Pressed;
            hoverable |= entry.Condition.Hovered;
            loops |= entry.Loops;
        }
        Listen(pressable);
        ListenForHover(hoverable);
        FollowVisibility(loops);
    }

    private void FollowVisibility(bool follow)
    {
        if (follow == _followsVisibility)
            return;
        _followsVisibility = follow;
        if (follow)
            MonacoLabs.Presto.Animate.AddVisibilityHandler(_control, HandleVisibilityChanged);
        else
            MonacoLabs.Presto.Animate.RemoveVisibilityHandler(_control, HandleVisibilityChanged);
    }

    private void ListenForHover(bool listen)
    {
        if (listen == _hoverable)
            return;
        _hoverable = listen;
        if (listen)
        {
            _control.PointerEntered += HandlePointerEntered;
            _control.PointerExited += HandlePointerExited;
        }
        else
        {
            _control.PointerEntered -= HandlePointerEntered;
            _control.PointerExited -= HandlePointerExited;
            Watch(null);
        }
        _hovered = listen && _control.IsPointerOver;
    }

    private void Listen(bool listen)
    {
        if (listen == _listening)
            return;
        _listening = listen;
        _pressed = false;
        const RoutingStrategies routes = RoutingStrategies.Tunnel | RoutingStrategies.Bubble;
        if (listen)
        {
            _control.AddHandler(InputElement.PointerPressedEvent, HandlePointerPressed, routes, handledEventsToo: true);
            _control.AddHandler(InputElement.PointerReleasedEvent, HandlePointerReleased, routes, handledEventsToo: true);
            // A touch that becomes a scroll loses capture to the scroller, ending the press.
            _control.AddHandler(InputElement.PointerCaptureLostEvent, HandlePointerCaptureLost, handledEventsToo: true);
        }
        else
        {
            _control.RemoveHandler(InputElement.PointerPressedEvent, HandlePointerPressed);
            _control.RemoveHandler(InputElement.PointerReleasedEvent, HandlePointerReleased);
            _control.RemoveHandler(InputElement.PointerCaptureLostEvent, HandlePointerCaptureLost);
        }
    }

    private void AddSugar(string when, AnimationBuilder? motion)
    {
        if (motion != null)
            _entries.Add(Create(new MotionState { When = when, Motion = motion }));
    }

    private Entry Create(MotionState state)
    {
        var condition = MotionCondition.Parse(state.When);
        state.Validate();
        var (properties, form) = Read(state);
        var loop = Engine.Current.Defaults.Loop;
        var parameters = state.Motion?.ToParams();
        return new Entry(state, condition, properties, Engine.Current.Defaults.ReducedMotion)
        {
            Form = form,
            Loops = parameters != null && ((parameters.Loop ?? loop).IsInfinite || parameters.WhenReduced is { } reduced && (reduced.Loop ?? loop).IsInfinite),
        };
    }

    private (Dictionary<string, KeyValuePair<string, TweenValue>> Properties, ReducedMotionFollowers.Form Form) Read(MotionState state)
    {
        var properties = new Dictionary<string, KeyValuePair<string, TweenValue>>();
        if (state.Motion == null)
            return (properties, default);
        var parameters = state.Motion.Resolve();
        foreach (var pair in Expand(parameters))
        {
            var property = Presto.Canonicalize(_control, pair.Key);
            // Throws now, from the setter, for a property with no rest, rather than later from an input handler.
            Rest(property);
            properties[property] = pair;
        }
        return (properties, ReducedMotionFollowers.Form.Of(parameters));
    }

    private void ReadTokens()
    {
        _tokens.Clear();
        if (Motion.GetState(Source ?? _control)?.ToString() is { } text)
            _tokens.UnionWith(text.Split(Separators, StringSplitOptions.RemoveEmptyEntries));
    }

    public void ResolveSource()
    {
        Source = null;
        if (!_control.IsAttachedToVisualTree() || _control.IsSet(Motion.StateProperty))
            return;
        foreach (var ancestor in _control.GetVisualAncestors())
        {
            if (ancestor is not Control control || !control.IsSet(Motion.StateProperty))
                continue;
            Source = control;
            return;
        }
    }

    private void Resolve(Dictionary<string, Entry> winners, List<Entry>? reread = null)
    {
        var reduced = Engine.Current.Defaults.ReducedMotion;
        _holdsLoop = false;
        foreach (var entry in _entries)
        {
            // Re-read here so toggling reduced motion takes effect at the next transition; a replay re-reads only what it replays.
            if (entry.Reduced != reduced && (reread == null || reread.Contains(entry)))
                ((entry.Properties, entry.Form), entry.Reduced) = (Read(entry.State), reduced);
            entry.WasActive = entry.Active;
            entry.Active = entry.Condition.Matches(_control.Classes, _tokens, _pressed, _hovered);
            if (!entry.Active)
                continue;
            _holdsLoop |= entry.Loops;
            foreach (var property in entry.Properties.Keys)
                winners[property] = entry;
        }
        Follow(_holdsLoop || _drivers.Count > 0);
    }

    private void Evaluate()
    {
        if (Plan())
            Play(0);
    }

    /// <summary>
    /// Groups every property whose winner changed: one animation per entering state for the properties it takes, and one per
    /// leaving state, on its own timing, for the properties it hands to the next winner or to rest.
    /// </summary>
    private bool Plan(List<Entry>? reread = null)
    {
        if (!_control.IsAttachedToVisualTree())
            return false;
        Resolve(_resolved, reread);
        foreach (var (property, winner) in _resolved)
        {
            var previous = _winners.GetValueOrDefault(property);
            if (previous == winner && !_switched)
                continue;
            if (previous is { Active: false } && winner.WasActive && !Resumes(winner, property))
                Group(ref _leaving, previous, property);
            else
                Group(ref _entering, winner, property);
        }
        foreach (var (property, previous) in _winners)
        {
            if (!_resolved.ContainsKey(property))
                Group(ref _leaving, previous, property);
        }
        (_winners, _resolved) = (_resolved, _winners);
        _resolved.Clear();
        _switched = false;
        return _entering != null || _leaving != null;
    }

    /// <summary>Plays what <see cref="Plan"/> grouped, <paramref name="delay"/> later, and returns when the last of it ends.</summary>
    public double Play(double delay)
    {
        var end = 0d;
        // Leaving first: a state taking Y over on the compositor also brings a returning X to rest.
        if (_leaving != null)
        {
            foreach (var (entry, properties) in _leaving)
                end = Math.Max(end, Leave(entry, properties, delay)?.End ?? 0);
        }

        if (_entering != null)
        {
            foreach (var (entry, properties) in _entering)
                end = Math.Max(end, Enter(entry, properties, delay).End);
        }

        _entering = _leaving = null;
        return end;
    }

    private static void Group(ref Dictionary<Entry, List<string>>? groups, Entry entry, string property)
    {
        groups ??= [];
        if (!groups.TryGetValue(entry, out var properties))
            groups[entry] = properties = [];
        properties.Add(property);
    }

    private StateDriver Enter(Entry entry, List<string> properties, double delay)
    {
        var chosen = new OrderedDictionary<string, TweenValue>();
        foreach (var property in properties)
        {
            var (name, value) = entry.Properties[property];
            // A drawn brush that cannot be tweened from, with no caller here to catch the throw, gives way to the state's at once.
            if (!Decodes(TweenValue.Of(Drawn(property))))
                value = TweenValue.FromTo(Target(entry, property), Target(entry, property));
            chosen[name] = value;
        }
        var parameters = entry.State.Motion!.Resolve();
        entry.Form = ReducedMotionFollowers.Form.Of(parameters);
        return Animate(parameters with
        {
            Properties = chosen,
            Keyframes = null,
            Delay = Delayed(parameters.Delay, delay),
            PreserveVelocity = parameters.PreserveVelocity ?? true,
        }, properties, entry);
    }

    private StateDriver? Leave(Entry entry, List<string> properties, double delay)
    {
        var timing = (entry.State.Leave ?? entry.State.Motion!).Resolve();
        var values = new OrderedDictionary<string, TweenValue>();
        List<string>? resting = null;
        foreach (var property in properties)
        {
            TweenValue to;
            if (_winners.TryGetValue(property, out var next))
            {
                to = Target(next, property);
            }
            else
            {
                to = Rest(property);
                // The base can have become a brush that cannot be tweened to, with no caller here to catch the throw.
                if (!Decodes(to))
                {
                    if (_drivers.GetValueOrDefault(property) is { } holding)
                        Settle(holding, [property]);
                    continue;
                }
                // A geometry tweened plainly is one resampled polyline, losing all but its first figure until the return settles.
                if (to.Raw is Geometry geometry)
                    to = PrestoAvalonia.MorphTo(geometry);
                (resting ??= []).Add(property);
            }
            values[property] = Timing(timing, property) is { } tween
                ? new TweenParams { To = to, Duration = tween.Duration, Delay = tween.Delay is { } own ? Delayed(own, delay) : null, Ease = tween.Ease }
                : to;
        }
        if (values.Count == 0)
            return null;
        var driver = Animate(new AnimationParams
        {
            Duration = timing.Duration, Delay = Delayed(timing.Delay, delay), Ease = timing.Ease, PreserveVelocity = timing.PreserveVelocity ?? true, Properties = values,
        }, properties, entry);
        if (resting != null)
            driver.WhenCompleted(() => Settle(driver, resting));
        return driver;
    }

    private TweenValue? Delayed(TweenValue? delay, double extra) =>
        extra == 0 ? delay : JsNumber.ToNumber(Animation.GetFunctionValue(delay ?? Presto.Defaults.Delay, _control, 0, [_control], null)?.Raw, 0) + extra;

    private StateDriver Animate(AnimationParams parameters, ICollection<string> properties, Entry? entry)
    {
        using var origin = PrestoDiagnostics.Origin("Motion");
        StateDriver driver;
        parameters = parameters with { Composition = _compositor ? null : Composition.Replace, HostLifetime = ThreadChoice.Own };
        if (_compositor)
        {
            StandInLayoutMove(properties);
            BringUntakenToRest(parameters, properties);
            driver = new(_control, entry, null, PrestoAvalonia.RunOnCompositor(_control, parameters));
        }
        else
        {
            MakeWay(properties);
            driver = new(_control, entry, Presto.Animate(_control, parameters), null);
        }
        foreach (var property in properties)
            _drivers[property] = driver;
        if (_followsVisibility)
            driver.FollowVisibility(_control.IsEffectivelyVisible);
        Follow(true);
        return driver;
    }

    private void MakeWay(ICollection<string> properties)
    {
        ThreadChoice.JoinUIThread(_control, properties);
        // Replacement only trims a tween that has begun; one still waiting out its delay, such as a staggered arrival's, would start later over the state.
        foreach (var property in properties)
        {
            foreach (var animation in Presto.GetAnimations(_control, property))
            {
                if (!animation.Began)
                    Presto.Remove(_control, animation, property);
            }
        }
    }

    // Only a compositor animation has a mirror to start from, so one stands where the layout move has the element.
    private void StandInLayoutMove(ICollection<string> properties)
    {
        if (!properties.Contains("X") && !properties.Contains("Y"))
            return;
        if (CompositorRegistry.Holder(_control, CompositorTrackKind.Translation) is not LayoutTransition { Completed: false } move)
            return;
        var (x, y) = move.Offset;
        PrestoAvalonia.RunOnCompositor(_control, new AnimationParams { ["X"] = TweenValue.FromTo(x, x), ["Y"] = TweenValue.FromTo(y, y), Duration = 0, HostLifetime = ThreadChoice.Own });
    }

    // A composition property is taken over whole, so the X of an arrival would freeze when a state moves Y.
    private void BringUntakenToRest(AnimationParams parameters, ICollection<string> properties)
    {
        var drawn = CompositorScratch.Seed(_control);
        foreach (var channel in Untaken(properties))
        {
            _drivers.Remove(channel);
            var rest = Rest(channel);
            if (Equals(Presto.Get(drawn, channel), rest.Raw))
                continue;
            // A loop would carry the channel back and forth with it, and a spring would swing it on at its old speed.
            parameters.Properties[channel] = parameters.Loop is { Value: not 0 } ? new TweenParams { From = rest, To = rest, Ease = Eases.None } : rest;
        }
    }

    // Registered only while driven or holding a loop, so the engine never roots an idle tracker.
    private void Follow(bool follow)
    {
        if (follow == (_engine != null))
            return;
        if (follow)
        {
            _engine = ReducedMotionFollowers.Add(_follow);
            return;
        }
        ReducedMotionFollowers.Remove(_engine!, _follow);
        _engine = null;
    }

    private void HandleReducedMotionChanged()
    {
        List<Entry>? replays = null;
        foreach (var entry in _entries)
        {
            if (entry is { Active: true, State.Motion: { } motion } && entry.Form.Replays(ReducedMotionFollowers.Form.Of(motion.Resolve())))
                (replays ??= []).Add(entry);
        }
        if (replays == null)
            return;
        Plan(replays);
        foreach (var (property, winner) in _winners)
        {
            if (replays.Contains(winner) && _entering?.GetValueOrDefault(winner)?.Contains(property) != true)
                Group(ref _entering, winner, property);
        }
        Play(0);
    }

    /// <summary>Drops the animation-priority values a finished return to rest left, uncovering the equal values beneath.</summary>
    private void Settle(StateDriver driver, List<string> properties)
    {
        foreach (var property in properties)
        {
            if (_drivers.GetValueOrDefault(property) != driver)
                continue;
            _drivers.Remove(property);
            driver.Release(property);
        }
        if (_drivers.Count == 0 && !_holdsLoop)
            Follow(false);
        StateLoan.ReturnLoops(_control);
    }

    private void Stop()
    {
        StopDrivers();
        _winners.Clear();
        Follow(false);
    }

    private void StopDrivers()
    {
        foreach (var (property, driver) in _drivers)
            driver.Stop(property);
        _drivers.Clear();
    }

    /// <summary>Where <paramref name="entry"/> holds <paramref name="property"/>: its value, or its last keyframe's.</summary>
    private static TweenValue Target(Entry entry, string property) => Final(entry.Properties[property].Value);

    private static bool Resumes(Entry entry, string property) =>
        IsKeyframed(entry.Properties[property].Value) || entry.State.Motion!.Resolve().Loop is { Value: not 0 };

    private static bool IsKeyframed(TweenValue value) => value.Raw is TweenValue[] { Length: > 2 } or TweenValue[] and [{ IsParams: true }, ..];

    private static TweenValue Final(TweenValue value)
    {
        if (value.Raw is TweenValue[] frames)
        {
            for (var i = frames.Length - 1; i >= 0; i--)
            {
                if (frames[i].Raw is not TweenParams { To: null })
                    return Final(frames[i]);
            }
        }
        return value.Raw is TweenParams { To: { } to } ? Final(to) : value;
    }

    /// <summary>A transform, effect, reveal or warp shorthand's identity, or a property's value beneath the animations, read now so a local value or style set meanwhile is honored.</summary>
    internal static TweenValue Rest(Control control, string property)
    {
        if (TransformShorthands.Parse(property) is { } shorthand)
            return RenderTransformComposer.Identity(shorthand);
        if (EffectShorthands.Parse(property) is { } effect)
            return TweenValue.Of(EffectComposer.Identity(effect));
        if (EffectShorthands.ParseClip(property) is { } clip)
            return TweenValue.Of(ClipComposer.Identity(clip));
        if (EffectShorthands.ParseMask(property) is { } mask)
            return TweenValue.Of(MaskComposer.Identity(mask));
        if (property is EffectShorthands.BackdropBlur or EffectShorthands.Scrim)
            return TweenValue.Of(0d);
        if (control is TextBlock && WarpComposer.Parse(property) is { } warp)
            return TweenValue.Of(WarpComposer.Identity(control, warp));
        var avaloniaProperty = AvaloniaObjectTargetAdapter.ResolveProperty(control.GetType(), property)
            ?? throw new NotSupportedException($"{property} has no rest value for a motion state to return to.");
        var value = control.GetBaseValue(avaloniaProperty);
        return TweenValue.Of(value == AvaloniaProperty.UnsetValue ? (avaloniaProperty.GetMetadata(control) as IStyledPropertyMetadata)?.DefaultValue : value);
    }

    private TweenValue Rest(string property) => Rest(_control, property);

    private IBrush? Drawn(string property) =>
        AvaloniaObjectTargetAdapter.ResolveProperty(_control.GetType(), property) is { PropertyType: var type } brush && type == typeof(IBrush)
            ? CompositorScratch.StartOf(_control, brush)
            : null;

    private TweenParams? Timing(AnimationParams timing, string property)
    {
        foreach (var (name, value) in timing.Properties)
        {
            if (value.Raw is TweenParams tween && Presto.Canonicalize(_control, name) == property)
                return tween;
        }
        return null;
    }

    /// <summary>The names of the properties <paramref name="parameters"/> move, in keyframes too.</summary>
    internal static string[] Moved(AnimationParams parameters) => [.. Expand(parameters).Select(pair => pair.Key)];

    internal static IReadOnlyList<KeyValuePair<string, TweenValue>> Expand(AnimationParams parameters) =>
        parameters.Keyframes is { } keyframes
            ? KeyframeExpander.Expand(keyframes, parameters, Presto.Defaults.Duration.AsDouble ?? 0)
            : parameters.Properties;

    private void HandleClassesChanged(object? sender, NotifyCollectionChangedEventArgs e) => Evaluate();

    private void HandleVisibilityChanged(object? sender, EventArgs e)
    {
        foreach (var driver in _drivers.Values)
            driver.FollowVisibility(_control.IsEffectivelyVisible);
    }

    private void HandleStatesChanged(object? sender, NotifyCollectionChangedEventArgs e) => Rebuild();

    private void HandlePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(_control).Properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed)
            Press(true);
    }

    private void HandlePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton == MouseButton.Left)
            Press(false);
    }

    private void HandlePointerCaptureLost(object? sender, PointerCaptureLostEventArgs e) => Press(false);

    private void Press(bool pressed)
    {
        // Tunnel and bubble both deliver each press.
        if (pressed == _pressed)
            return;
        _pressed = pressed;
        Evaluate();
    }

    private void HandlePointerEntered(object? sender, PointerEventArgs e)
    {
        Watch(null);
        Hover(true);
    }

    /// <remarks>
    /// A state that moves the element (a hover lift) can slide it out from under a pointer resting on its edge, so hover
    /// lasts while the pointer stays in the element's layout slot, watched from the top level until it leaves.
    /// </remarks>
    private void HandlePointerExited(object? sender, PointerEventArgs e)
    {
        if (InSlot(e))
            Watch(TopLevel.GetTopLevel(_control));
        else
            Hover(false);
    }

    private void HandleWatchedMoved(object? sender, PointerEventArgs e)
    {
        if (_control.IsPointerOver || InSlot(e))
            return;
        Watch(null);
        Hover(false);
    }

    private void HandleWatchedExited(object? sender, PointerEventArgs e)
    {
        Watch(null);
        Hover(false);
    }

    private bool InSlot(PointerEventArgs e) =>
        _control.GetVisualParent() is { } parent && _control.Bounds.Contains(e.GetPosition(parent));

    private void Watch(TopLevel? topLevel)
    {
        if (topLevel == _watched)
            return;
        if (_watched != null)
        {
            _watched.RemoveHandler(InputElement.PointerMovedEvent, HandleWatchedMoved);
            _watched.PointerExited -= HandleWatchedExited;
        }
        _watched = topLevel;
        if (topLevel == null)
            return;
        topLevel.AddHandler(InputElement.PointerMovedEvent, HandleWatchedMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
        topLevel.PointerExited += HandleWatchedExited;
    }

    private void Hover(bool hovered)
    {
        if (hovered == _hovered)
            return;
        _hovered = hovered;
        Evaluate();
    }

    /// <summary>
    /// Applies the states that hold instantly, so a recycled or re-shown element arrives as it was rather than replaying
    /// them; a looping state then plays on from there.
    /// </summary>
    private void HandleAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        RebuildEntries();
        SubscribeStates(true);
        _hovered = _hoverable && _control.IsPointerOver;
        ResolveSource();
        ReadTokens();
        Resolve(_winners);
        if (_winners.Count == 0)
            return;
        var values = new OrderedDictionary<string, TweenValue>();
        Dictionary<Entry, List<string>>? looping = null;
        foreach (var (property, entry) in _winners)
        {
            var target = Target(entry, property);
            // A track lasts at least 1 ms, so it needs the value at both ends.
            values[property] = _compositor ? TweenValue.FromTo(target, target) : target;
            var parameters = entry.State.Motion!.Resolve();
            entry.Form = ReducedMotionFollowers.Form.Of(parameters);
            if (parameters.Loop is { Value: not 0 })
                Group(ref looping, entry, property);
        }
        if (_compositor)
        {
            Animate(new AnimationParams { Properties = values, Duration = 0, Delay = 0 }, _winners.Keys, null);
        }
        else
        {
            MakeWay(_winners.Keys);
            var set = new StateDriver(_control, null, Presto.Set(_control, new AnimationParams { Properties = values, HostLifetime = ThreadChoice.Own }), null);
            foreach (var property in _winners.Keys)
                _drivers[property] = set;
            Follow(true);
        }
        if (looping != null)
        {
            foreach (var (entry, properties) in looping)
                Enter(entry, properties, 0);
        }
    }

    private void HandleDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        SubscribeStates(false);
        Watch(null);
        Stop();
        Source = null;
    }

    /// <summary>One state in the tracker's order, with the properties it moves keyed by canonical name.</summary>
    internal sealed class Entry(MotionState state, MotionCondition condition, Dictionary<string, KeyValuePair<string, TweenValue>> properties, bool reduced)
    {
        public MotionState State { get; } = state;

        public MotionCondition Condition { get; } = condition;

        /// <summary>Canonical name to the name and value as the state wrote them.</summary>
        public Dictionary<string, KeyValuePair<string, TweenValue>> Properties { get; set; } = properties;

        /// <summary>Whether <see cref="Properties"/> were read from the <see cref="AnimationBuilder.WhenReduced"/> form.</summary>
        public bool Reduced { get; set; } = reduced;

        /// <summary>The form this state last read, played or arrived in, which a flag change compares against.</summary>
        public ReducedMotionFollowers.Form Form { get; set; }

        /// <summary>Whether either form loops forever, so a held state follows a flag change even with nothing playing, and the tracker its element's visibility.</summary>
        public bool Loops { get; init; }

        public bool Active { get; set; }

        public bool WasActive { get; set; }
    }
}
