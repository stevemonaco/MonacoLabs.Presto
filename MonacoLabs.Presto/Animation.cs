using System.Runtime.CompilerServices;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto;

/// <summary>
/// A timer that drives tweens: the parameters are resolved into one <see cref="Tween"/>
/// per target and property, and the animation's own delay and duration are derived from the tweens that result.
/// </summary>
public sealed class Animation : Timer
{
    // Mutated in place and read back immediately, so building tweens allocates nothing extra.
    [ThreadStatic] private static DecomposedValue? s_fromValue;
    [ThreadStatic] private static DecomposedValue? s_toValue;
    [ThreadStatic] private static DecomposedValue? s_originalValue;

    private static int s_animationId;

    private static DecomposedValue ScratchFrom => s_fromValue ??= new();
    private static DecomposedValue ScratchTo => s_toValue ??= new();
    private static DecomposedValue ScratchOriginal => s_originalValue ??= new();

    internal Animation(
        object? targets,
        AnimationParams parameters,
        Timer? parent,
        double parentPosition,
        bool fastSet = false,
        int index = 0,
        IReadOnlyList<object>? allTargets = null)
        : base(parameters = parameters.Resolve(parent?.OwnerEngine ?? Engine.Current, parent?.ChildDefaults), parent, parentPosition)
    {
        var animationId = Interlocked.Increment(ref s_animationId);

        Targets = TargetParser.Parse(targets);

        var animDefaults = parent?.ChildDefaults ?? OwnerEngine.Defaults;
        var reduceAll = !fastSet && !parameters.IsReducedMotion && OwnerEngine.Defaults.ReduceAll;
        if (reduceAll)
            IterationCount = 1;
        _deferred = !fastSet && !(parameters.ImmediateRender ?? (parent as Timeline)?.ImmediateRender ?? animDefaults.ImmediateRender);
        var resolvesLater = _deferred && parent == null && !parameters.ResolvesAtCreation;

        var properties = parameters.Keyframes is { } keyframes
            // Keyframes fall back to the engine's default duration, not the parent timeline's.
            ? KeyframeExpander.Expand(keyframes, parameters, OwnerEngine.Defaults.Duration.AsDouble ?? 0)
            : (IReadOnlyList<KeyValuePair<string, TweenValue>>)parameters.Properties;

        var animSpring = fastSet ? null : (parameters.Ease ?? animDefaults.Ease).Raw as Spring;
        var animPlaybackEase = parameters.PlaybackEase ?? animDefaults.PlaybackEase;
        var playbackEase = animPlaybackEase is { } value ? value.Resolve(this, 0, 1, out _) : null;

        EaseValue tEasing;
        TweenValue tDuration;
        if (animSpring != null)
        {
            // Lets the spring's onComplete callback reach the animation it settles.
            if (parameters.TakesOver == null)
                animSpring.Parent = this;
            tEasing = animSpring.Ease;
            tDuration = animSpring.SettlingDuration;
        }
        else
        {
            tEasing = parameters.Ease ?? (playbackEase != null ? (EaseValue)Eases.None : animDefaults.Ease);
            tDuration = parameters.Duration ?? animDefaults.Duration;
        }

        var tDelay = parameters.Delay ?? animDefaults.Delay;
        var tModifier = parameters.Modifier ?? animDefaults.Modifier;
        var joinsLater = parameters.CreatedDetached || (_deferred && parent == null);
        // One that joins its siblings later takes over when its duration is long fixed, and one played reversed starts at its end.
        var preservesVelocity = (parameters.PreserveVelocity ?? animDefaults.PreserveVelocity) &&
            parent == null && !joinsLater && !fastSet && !reduceAll && !_reversed && playbackEase == null;
        // A large target count defaults to no composition, which skips the sibling bookkeeping entirely.
        var tComposition = parameters.Composition ?? (fastSet || Targets.Count >= Constants.K ? Composition.Overlap : animDefaults.Composition);
        var absoluteOffsetTime = _offset + (parent?._offset ?? 0);
        var groupTargets = allTargets ?? Targets;
        var total = groupTargets.Count;

        var iterationDuration = double.NaN;
        var iterationDelay = double.NaN;
        var shouldTriggerRender = false;

        for (var targetIndex = 0; targetIndex < Targets.Count; targetIndex++)
        {
            var target = Targets[targetIndex];
            var ti = index != 0 ? index : targetIndex;

            for (var propertyIndex = 0; propertyIndex < properties.Count; propertyIndex++)
            {
                var (declaredName, propertyValue) = properties[propertyIndex];
                // Keyed by the canonical name so the other spellings of this property compose against these tweens.
                var propertyName = Presto.Canonicalize(target, declaredName);
                var accessor = Presto.ResolveAccessor(target, propertyName);
                var codec = accessor.Codec;
                var frameValue = propertyValue;
                // Unlike upstream utils.set, a function resolving to a from/to pair or keyframes sets their last value.
                if (fastSet && ValueFunction(propertyValue, target, ti, groupTargets, null) is { } setFunction)
                {
                    frameValue = setFunction();
                    if (frameValue.Raw is TweenValue[] { Length: > 0 } items)
                        frameValue = items[^1];
                }
                var frames = NormalizeKeyframes(frameValue, fastSet);

                object? inlineValue = null;
                var hasInlineValue = false;
                TweenSiblings? siblings = null;
                Tween? prevTween = null;
                var firstTweenChangeStartTime = double.NaN;
                var lastTweenChangeEndTime = 0d;
                var propertyResolvesLater = resolvesLater;

                for (var tweenIndex = 0; tweenIndex < frames.Length; tweenIndex++)
                {
                    var frame = frames[tweenIndex];
                    var key = frame.Raw as TweenParams;

                    Func<TweenValue>? toFunc = null;
                    Func<TweenValue>? fromFunc = null;

                    var tweenComposition = key?.Composition ?? tComposition;
                    if (codec is DiscreteCodec && tweenComposition is Composition.Additive or Composition.Offset)
                        throw new ArgumentException($"'{declaredName}' is discrete, so it cannot be {tweenComposition}.", nameof(parameters));
                    if (siblings == null && tweenComposition != Composition.Overlap)
                    {
                        siblings = Composer.GetTweenSiblings(target, propertyName, OwnerEngine);
                        (parent as Timeline)?.PlaceSiblings(siblings, this);
                    }
                    // A timeline child chains off the tail sibling of the same timeline; anything else off its own previous keyframe.
                    var tailTween = siblings?._tail;
                    var chainedTween = parent != null && tailTween != null && tailTween.Parent.Parent == parent ? tailTween : prevTween;

                    var computedToValue = GetFunctionValue(key != null ? key.To : frame, target, ti, groupTargets, chainedTween, ref toFunc);
                    TweenValue? tweenToValue;
                    // Allows function based values to return an object syntax value.
                    if (computedToValue?.Raw is TweenParams { To: not null } computedKey)
                    {
                        key = computedKey;
                        tweenToValue = computedKey.To;
                    }
                    else
                    {
                        tweenToValue = computedToValue;
                    }

                    var physics = tweenToValue?.Raw is Inertia or Projectile ? tweenToValue.Value.Raw : null;
                    if (physics != null)
                    {
                        // Its duration is only known once the previous keyframe resolves.
                        if (propertyValue.IsArray)
                            throw new ArgumentException($"An {physics.GetType().Name} cannot be a keyframe or part of a from/to pair ('{declaredName}').", nameof(parameters));
                        tweenToValue = null;
                        toFunc = null;
                        propertyResolvesLater = false;
                    }

                    var tweenFromValue = GetFunctionValue(key?.From, target, ti, groupTargets, chainedTween, ref fromFunc);
                    Spring? keySpring = null;
                    var tweenEase = fastSet ? Eases.None : (key?.Ease ?? tEasing).Resolve(target, ti, total, out keySpring);

                    TweenValue tweenDurationValue;
                    if (key?.Duration is { } keyDuration)
                        tweenDurationValue = keyDuration;
                    // Keyframes split the animation duration between them.
                    else if (frames.Length > 1)
                        tweenDurationValue = JsNumber.ToNumber(GetFunctionValue(tDuration, target, ti, groupTargets, chainedTween)?.Raw, 0) / frames.Length;
                    else
                        tweenDurationValue = tDuration;

                    var tweenDuration = fastSet ? Constants.MinValue / frames.Length
                        : reduceAll && physics is not Projectile ? Constants.MinValue
                        : keySpring != null ? keySpring.SettlingDuration
                        : JsNumber.ToNumber(GetFunctionValue(tweenDurationValue, target, ti, groupTargets, chainedTween)?.Raw, 0);
                    if (tweenDuration is < 0 or double.NaN)
                        tweenDuration = 0;
                    // The animation delay only applies to the first keyframe.
                    var tweenDelay = reduceAll ? 0 : JsNumber.ToNumber(GetFunctionValue(key?.Delay ?? (tweenIndex == 0 ? tDelay : (TweenValue)0), target, ti, groupTargets, chainedTween)?.Raw, 0);
                    var tweenModifier = key?.Modifier ?? tModifier;
                    var tweenTextModifier = key?.TextModifier;

                    var hasFromValue = tweenFromValue != null;
                    var isFromToArray = tweenToValue?.IsArray == true;
                    // The update start in local time: the previous keyframe's end, or zero for the first one.
                    var tweenUpdateStartLocal = prevTween != null ? lastTweenChangeEndTime : 0;
                    var tweenStartTime = prevTween != null ? lastTweenChangeEndTime + tweenDelay : tweenDelay;
                    // Rounding minimizes the floating point errors of working in seconds.
                    var absoluteStartTime = Helpers.Round(absoluteOffsetTime + tweenStartTime, 12);
                    // Matches the rounding of prevSibling._absoluteEndTime so keyframes touching at a boundary compare cleanly.
                    var absoluteUpdateStartTime = Helpers.Round(absoluteOffsetTime + tweenUpdateStartLocal, 12);

                    if (hasFromValue || isFromToArray)
                        shouldTriggerRender = true;

                    var prevSibling = prevTween;

                    Ease[]? tweenChannelEases = null;
                    Ease? tweenRestEase = null;
                    var spring = keySpring ?? (key?.Ease == null ? animSpring : null);
                    // Only sampled, which must not complete the caller's spring.
                    if (parameters.TakesOver != null && spring != null)
                        tweenEase = spring.PureEase;
                    var takesOver = preservesVelocity && spring != null && prevTween == null && tweenComposition == Composition.Replace &&
                        tweenDelay == 0 && tweenDuration > 0 && physics == null && codec is not DiscreteCodec;
                    var moving = !takesOver ? null
                        : parameters.TakesOver is { } running ? running.GetValueOrDefault(propertyName)
                        : Composer.MovingSibling(siblings!);
                    // Before the composition below, which resets the tween it takes over.
                    var velocities = moving == null ? null : ThrownSpring.ScreenVelocities(moving);

                    // The previous keyframe of a property that joins its siblings later is not among them yet.
                    if (tweenComposition != Composition.Overlap && !(joinsLater && prevTween != null))
                    {
                        if (parent == null && !joinsLater && prevTween == null && tweenComposition == Composition.Replace)
                            Composer.TakeOverLate(siblings!, absoluteUpdateStartTime, this);
                        prevSibling = Composer.PreviousSibling(siblings!, absoluteStartTime, joinsLater ? null : this) ?? prevTween;
                    }

                    var fromEnd = isFromToArray ? GetFunctionValue(ArrayItem(tweenToValue!.Value, 0), target, ti, groupTargets, chainedTween, ref fromFunc) : tweenFromValue;
                    var toEnd = isFromToArray ? GetFunctionValue(ArrayItem(tweenToValue!.Value, 1), target, ti, groupTargets, chainedTween, ref toFunc) : tweenToValue;
                    // A tween whose previous sibling belongs to the same timeline continues from that sibling's end value.
                    var inheritsFromSibling = parent != null && prevSibling != null && prevSibling.Parent.Parent == parent;
                    ResolveEnds(fromEnd, toEnd, prevTween, prevSibling, inheritsFromSibling, tweenComposition == Composition.Offset, target, accessor, ref inlineValue, ref hasInlineValue);

                    if (physics != null)
                    {
                        if (ScratchFrom.Kind is ValueKind.Color or ValueKind.Complex)
                            throw new ArgumentException($"An {physics.GetType().Name} needs a single number property, not '{declaredName}'.", nameof(parameters));
                        var plan = physics is Inertia inertia
                            ? InertiaSolver.Resolve(ScratchFrom.Number, inertia.Velocity, inertia)
                            : ProjectileSolver.Resolve(ScratchFrom.Number, (Projectile)physics, tweenDuration);
                        ScratchTo.Number = plan.To;
                        tweenEase = plan.Ease;
                        tweenDuration = reduceAll ? Constants.MinValue : plan.Duration;
                        if (plan.Then is { } then)
                            frames = [frame, new TweenParams { To = then.To, Duration = then.Duration, Ease = then.Ease }];
                    }

                    if (velocities != null)
                    {
                        // A keyframe's share of the animation's spring, or a duration of its own, plays the spring faster or slower than it settles.
                        var pace = spring!.SettlingDuration / tweenDuration;
                        if (ThrownSpring.TakeOver(moving!, velocities, _speed * pace, ScratchFrom, ScratchTo, spring) is { } thrown)
                        {
                            (tweenEase, tweenChannelEases, tweenRestEase) = (thrown.Ease, thrown.ChannelEases, thrown.RestEase);
                            tweenDuration = thrown.SettlingDuration / pace;
                        }
                    }

                    // Rounding minimizes the floating point errors of working in seconds.
                    var tweenUpdateDuration = Helpers.Round(tweenDuration > 0 ? tweenDuration : Constants.MinValue, 12);
                    lastTweenChangeEndTime = Helpers.Round(tweenStartTime + tweenUpdateDuration, 12);

                    var tween = new Tween(this, propertyName, target, accessor)
                    {
                        _toFunc = toFunc,
                        _fromFunc = fromFunc,
                        _ease = tweenEase,
                        _channelEases = tweenChannelEases,
                        _restEase = tweenRestEase,
                        _fromNumbers = Helpers.CloneNumbers(ScratchFrom.Numbers),
                        _toNumbers = Helpers.CloneNumbers(ScratchTo.Numbers),
                        _strings = ScratchTo.Strings is { } strings ? (string[])strings.Clone() : [],
                        _fromNumber = ScratchFrom.Number,
                        _toNumber = ScratchTo.Number,
                        _numbers = Helpers.CloneNumbers(ScratchFrom.Numbers),
                        _number = ScratchFrom.Number,
                        _unit = ScratchTo.Unit,
                        _modifier = tweenModifier,
                        _textModifier = tweenTextModifier,
                        _startTime = tweenStartTime,
                        _delay = tweenDelay,
                        _updateDuration = tweenUpdateDuration,
                        _changeDuration = tweenUpdateDuration,
                        _absoluteStartTime = absoluteStartTime,
                        _absoluteUpdateStartTime = absoluteUpdateStartTime,
                        _absoluteEndTime = Helpers.Round(absoluteOffsetTime + lastTweenChangeEndTime, 12),
                        _hasFromValue = hasFromValue || isFromToArray,
                        _valueType = ScratchTo.Kind,
                        _composition = tweenComposition,
                        _inlineValue = inlineValue,
                        _hasInlineValue = hasInlineValue,
                        _awaitsStart = _deferred,
                        _untouched = _deferred || parameters.CreatedDetached,
                        _resolvesAtStart = propertyResolvesLater,
                        _rawFrom = propertyResolvesLater ? fromEnd : null,
                        _rawTo = propertyResolvesLater ? toEnd : null,
                        _discrete = codec is DiscreteCodec discrete ? key?.Discrete ?? discrete.Rule : null,
                        _fromObject = ScratchFrom.Discrete,
                        _toObject = ScratchTo.Discrete,
                    };
                    inlineValue = null;
                    hasInlineValue = false;

                    if (tween.IsComposed && !parameters.CreatedDetached)
                    {
                        Composer.ComposeTween(tween, siblings!);
                    }
                    else if (tweenComposition == Composition.Overlap && prevTween?._composition == Composition.Overlap)
                    {
                        // Linked outside the registry, so the keyframes of one property take turns while other animations are left alone.
                        tween._prevRep = prevTween;
                        prevTween._nextRep = tween;
                    }

                    tween.ChainedValue = ChainValue(tween);

                    if (double.IsNaN(firstTweenChangeStartTime))
                        firstTweenChangeStartTime = tween._startTime;

                    prevTween = tween;
                    TweenList.AddChild(this, tween);
                }

                if (double.IsNaN(iterationDelay) || firstTweenChangeStartTime < iterationDelay)
                    iterationDelay = firstTweenChangeStartTime;
                if (double.IsNaN(iterationDuration) || lastTweenChangeEndTime > iterationDuration)
                    iterationDuration = lastTweenChangeEndTime;
            }
        }

        if (!double.IsNaN(iterationDelay) && iterationDelay != 0)
        {
            for (var tween = _headTween; tween != null; tween = tween._next)
            {
                // A tween starting at the very beginning of the animation has its delay trimmed with the start time.
                if (tween._startTime - tween._delay == 0)
                    tween._delay -= iterationDelay;
                tween._startTime -= iterationDelay;
            }
            iterationDuration -= iterationDelay;
            // Float noise can leave a delayed zero-duration iteration under MinValue, so its tweens would never reach their end.
            if (iterationDuration < Constants.MinValue)
                iterationDuration = Constants.MinValue;
        }
        else
        {
            iterationDelay = 0;
        }

        // Keeps the duration and iteration count finite when no animatable property was provided.
        if (iterationDuration == 0 || double.IsNaN(iterationDuration))
        {
            iterationDuration = Constants.MinValue;
            IterationCount = 0;
        }

        var duration = Helpers.ClampInfinity(((iterationDuration + _loopDelay) * IterationCount) - _loopDelay);

        Id = parameters.Id ?? animationId.ToString();
        Duration = iterationDuration != Constants.MinValue && duration > 0 ? duration : Constants.MinValue;
        IterationDuration = iterationDuration;
        _onRender = parameters.OnRender ?? animDefaults.OnRender;
        _ease = playbackEase;
        _delay = iterationDelay;
        _canceled = parameters.CreatedDetached;

        if (!_autoplay && shouldTriggerRender && !_deferred)
            _onRender?.Invoke(this);
    }

    /// <summary>The targets this animation tweens, flattened out of the targets parameter with duplicates dropped.</summary>
    public IReadOnlyList<object> Targets { get; private set; }

    /// <inheritdoc cref="Timer.Stretch"/>
    public override Animation Stretch(double newDuration)
    {
        base.Stretch(newDuration);
        return this;
    }

    internal override void StretchBy(double timeScale, double newDuration)
    {
        // A top level offset, a timeline's included, stays put (Timer.Stretch), so the absolute times are rebuilt from the
        // scaled local ones as the constructor builds them; scaling them would scale that offset and its rounding noise too.
        var absoluteOffset = Parent == null ? _offset : (_offset * timeScale) + Parent._offset;
        for (var tween = _headTween; tween != null; tween = tween._next)
        {
            tween._updateDuration = Helpers.NormalizeTime(tween._updateDuration * timeScale);
            tween._changeDuration = Helpers.NormalizeTime(tween._changeDuration * timeScale);
            tween._currentTime *= timeScale;
            tween._delay *= timeScale;
            tween._startTime *= timeScale;
            tween._absoluteStartTime = Helpers.Round(absoluteOffset + tween._startTime, 12);
            tween._absoluteUpdateStartTime = Helpers.Round(absoluteOffset + tween._startTime - tween._delay, 12);
            tween._absoluteEndTime = Helpers.Round(absoluteOffset + Helpers.Round(tween._startTime + tween._updateDuration, 12), 12);
        }
        base.StretchBy(timeScale, newDuration);
    }

    internal void ShiftOffset(double delta)
    {
        _offset += delta;
        for (var tween = _headTween; tween != null; tween = tween._next)
        {
            tween._absoluteStartTime = Helpers.Round(tween._absoluteStartTime + delta, 12);
            tween._absoluteUpdateStartTime = Helpers.Round(tween._absoluteUpdateStartTime + delta, 12);
            tween._absoluteEndTime = Helpers.Round(tween._absoluteEndTime + delta, 12);
        }
    }

    /// <summary>
    /// Points every tween at the property of the same name on <paramref name="target"/>, composing it there and rendering where the
    /// playhead stands, so the animation goes on from the values it resolved without resolving any again.
    /// </summary>
    internal void Retarget(object target)
    {
        TweenList.ForEachChildren(this, Composer.RemoveTweenSiblings);
        Targets = [target];
        // Pauses, seeks and the rate part the playhead from the absolute times, which a tween that takes over is compared with.
        ShiftOffset(((OwnerEngine._lastTickTime - OwnerEngine._startTime) * Globals.TimeScale) - (_offset + _delay + _currentTime));
        for (var tween = _headTween; tween != null; tween = tween._next)
        {
            tween.Target = target;
            tween.Accessor = Presto.ResolveAccessor(target, tween.Property);
            tween._resolvesAtStart = false;
            if (tween.IsComposed)
                Composer.ComposeTween(tween, Composer.GetTweenSiblings(target, tween.Property, OwnerEngine));
        }
        Renderer.Tick(this, _currentTime + _delay, true, false, TickMode.Force);
        // A completed animation only holds its values, so it is composed for the render alone.
        if (_canceled)
            TweenList.ForEachChildren(this, Composer.RemoveTweenSiblings);
    }

    /// <summary>Whether a tween still writes <paramref name="property"/>, given its canonical name, which no other animation has taken over.</summary>
    internal bool Drives(string property)
    {
        if (_canceled)
            return false;
        for (var tween = _headTween; tween != null; tween = tween._next)
        {
            if (tween.Property == property && !tween._isOverlapped)
                return true;
        }
        return false;
    }

    /// <summary>Whether another animation that is playing writes a property this one animates.</summary>
    internal bool IsDrivenElsewhere()
    {
        for (var tween = _headTween; tween != null; tween = tween._next)
        {
            for (var other = Composer.GetTweenSiblings(tween.Target, tween.Property, OwnerEngine)._head; other != null; other = other._nextRep)
            {
                if (other.Parent != this && !other._isOverridden && IsPlaying(other.Parent))
                    return true;
            }
        }
        return false;
    }

    internal static bool IsPlaying(Timer timer)
    {
        if (timer._canceled || timer.Completed)
            return false;
        while (timer.Parent is { } parent)
            timer = parent;
        return !timer.Paused;
    }

    /// <summary>Has every single number tween read the value its property holds now, as something else may have moved it since.</summary>
    /// <returns>Whether any of them had moved.</returns>
    internal bool AdoptValues()
    {
        var moved = false;
        for (var tween = _headTween; tween != null; tween = tween._next)
        {
            if (tween._valueType is not (ValueKind.Number or ValueKind.Unit) || tween._discrete != null || tween._composition == Composition.Additive)
                continue;
            ValueParser.Decompose(tween.Accessor.GetValue(tween.Target), ScratchFrom, tween.Accessor.Codec);
            if (tween._unit is { } unit && ScratchFrom.Unit != unit)
                UnitConverter.Convert(ScratchFrom, unit);
            if (Helpers.Round(ScratchFrom.Number - tween._modifier(tween._number), OwnerEngine.Precision) == 0)
                continue;
            tween._number = ScratchFrom.Number;
            moved = true;
        }
        return moved;
    }

    /// <summary>Takes the values the properties hold now as the ones <see cref="Revert"/> restores, for the tweens that have written nothing.</summary>
    internal void CaptureOriginals()
    {
        for (var tween = _headTween; tween != null; tween = tween._next)
        {
            if (!tween._untouched)
                continue;
            tween._untouched = false;
            ReadOriginalValue(tween.Target, tween.Accessor, ref tween._inlineValue, ref tween._hasInlineValue);
        }
    }

    /// <summary>Drops the tweens whose property another animation has taken over, so <see cref="Revert"/> leaves it alone.</summary>
    internal void DropOverlapped() => TweenList.ForEachChildren(this, tween =>
    {
        if (!tween._isOverlapped)
            return;
        Composer.RemoveTweenSiblings(tween);
        TweenList.RemoveChild(this, tween);
    });

    /// <summary>Re-evaluates the function based from and to values of every tween against the targets' current state.</summary>
    public Animation Refresh()
    {
        Unsettle();
        for (var tween = _headTween; tween != null; tween = tween._next)
        {
            var toFunc = tween._toFunc;
            var fromFunc = tween._fromFunc;
            if (toFunc == null && fromFunc == null)
                continue;

            var codec = tween.Accessor.Codec;
            var from = fromFunc?.Invoke();
            var to = toFunc?.Invoke();
            // As at creation, a function can return a whole tween or a from/to pair instead of an end.
            if (to?.Raw is TweenParams { To: { } keyTo } key)
            {
                from ??= key.From;
                to = keyTo;
                tween._modifier = key.Modifier ?? tween._modifier;
                tween._textModifier = key.TextModifier;
            }
            if (to is { IsArray: true } pair)
            {
                from = fromFunc != null ? from : ArrayItem(pair, 0);
                to = ArrayItem(pair, 1);
            }
            ValueParser.Decompose(from != null ? from.Value.Raw : tween.Accessor.GetValue(tween.Target), ScratchFrom, codec);
            if (to != null)
                ValueParser.Decompose(to.Value.Raw, ScratchTo, codec);
            else
                ValueParser.DecomposeTween(tween, ScratchTo);
            // A unitless end keeps the tween's unit, and the from value is in it before a relative end applies (anime issue #1025).
            if (ScratchFrom.Kind is ValueKind.Number or ValueKind.Unit && (ScratchTo.Unit ?? tween._unit) is { } unit && ScratchFrom.Unit != unit)
                UnitConverter.Convert(ScratchFrom, unit);
            Reconcile(ScratchFrom, ScratchTo, codec);

            tween.SettleChainedValue();
            tween._fromNumbers = Helpers.CloneNumbers(ScratchFrom.Numbers);
            tween._fromNumber = ScratchFrom.Number;
            tween._fromObject = ScratchFrom.Discrete;
            tween._toNumbers = Helpers.CloneNumbers(ScratchTo.Numbers);
            tween._toNumber = ScratchTo.Number;
            tween._toObject = ScratchTo.Discrete;
            tween._strings = ScratchTo.Strings is { } strings ? (string[])strings.Clone() : [];
            tween._valueType = ScratchTo.Kind;
            tween._unit = ScratchTo.Unit;
            // A thrown spring's velocity is relative to the old distance, and a channel that stood still has an ease that never moves it.
            tween._ease = tween._restEase ?? tween._ease;
            tween._channelEases = null;
            if (tween._numbers.Length != tween._toNumbers.Length)
                tween._numbers = Helpers.CloneNumbers(ScratchFrom.Numbers);
            // The scramble that follows starts from, and may settle on, the text this one now ends with.
            if (tween is { _textModifier: { } textModifier, _nextRep: not null })
                tween.ChainedValue = textModifier(tween._toNumber);
        }
        // Forces setter animations to render the refreshed values once.
        if (Duration == Constants.MinValue && Parent == null)
        {
            Restart();
            // Not a move: the render whose callback refreshed goes on.
            _moves--;
        }
        else if (Duration == Constants.MinValue && _currentTime >= Duration)
        {
            WriteHeldValues();
        }
        return this;
    }

    private void WriteHeldValues()
    {
        var playhead = Helpers.Round(_offset + Parent!._offset + _delay + _currentTime, 12);
        for (var tween = _headTween; tween != null; tween = tween._next)
        {
            var isTakenOver = tween._nextRep is { _isOverridden: false } next && playhead >= next._absoluteStartTime;
            if (!tween._isOverridden && !isTakenOver)
                Renderer.Write(tween, false);
        }
        OwnerEngine.Additive.Update();
    }

    /// <summary>
    /// Cancels the animation and writes every animated property back to the value it held before the animation ran, except
    /// one <see cref="AnimationParams.ImmediateRender"/> kept it from writing at all.
    /// </summary>
    public override Animation Revert()
    {
        base.Revert();
        for (var tween = _headTween; tween != null; tween = tween._next)
        {
            if (tween is { _hasInlineValue: true, _untouched: false })
                tween.Accessor.Revert(tween.Target, tween._inlineValue);
        }
        return this;
    }

    /// <inheritdoc cref="Timer.Then"/>
    public async Task<Animation> Then(Action<Animation>? callback = null)
    {
        await base.Then(callback == null ? null : _ => callback(this));
        return this;
    }

    /// <inheritdoc cref="Timer.ThenOrCancel"/>
    public new async Task<Animation> ThenOrCancel(CancellationToken cancellationToken = default)
    {
        await base.ThenOrCancel(cancellationToken);
        return this;
    }

    /// <inheritdoc cref="Timer.GetAwaiter"/>
    public new TaskAwaiter<Animation> GetAwaiter() => Then().GetAwaiter();

    // [x,y] -> one from/to frame; [x,y,z] -> [[x,y], z]
    private static TweenValue[] NormalizeKeyframes(TweenValue propertyValue, bool fastSet)
    {
        if (fastSet && propertyValue.Raw is TweenParams { To: { } to })
            propertyValue = to;
        if (propertyValue.Raw is not TweenValue[] items)
            return fastSet ? [new TweenParams { To = TweenValue.FromTo(propertyValue, propertyValue) }] : [propertyValue];
        if (Array.Exists(items, static item => item.Raw is Inertia or Projectile))
            throw new ArgumentException("An Inertia or Projectile cannot be a keyframe or part of a from/to pair.");
        if (items.Length < 2 || items[0].IsParams)
            return items;
        if (items.Length == 2)
            return [new TweenParams { To = propertyValue }];
        var frames = new TweenValue[items.Length - 1];
        frames[0] = TweenValue.FromTo(items[0], items[1]);
        for (var i = 2; i < items.Length; i++)
            frames[i - 1] = items[i];
        return frames;
    }

    private static TweenValue? ArrayItem(TweenValue value, int index)
    {
        var items = (TweenValue[])value.Raw!;
        return index < items.Length ? items[index] : (TweenValue?)null;
    }

    internal static TweenValue? GetFunctionValue(TweenValue? value, object target, int index, IReadOnlyList<object> targets, Tween? chained) =>
        ValueFunction(value, target, index, targets, chained) is { } function ? function() : value;

    private static TweenValue? GetFunctionValue(TweenValue? value, object target, int index, IReadOnlyList<object> targets, Tween? chained, ref Func<TweenValue>? store)
    {
        if (ValueFunction(value, target, index, targets, chained) is not { } function)
            return value;
        store = function;
        return function();
    }

    private static Func<TweenValue>? ValueFunction(TweenValue? value, object target, int index, IReadOnlyList<object> targets, Tween? chained) =>
        value?.Raw is FunctionValue or ChainedFunctionValue or Stagger ? BindFunction(value, target, index, targets, chained) : null;

    // Apart from ValueFunction because the captured parameters allocate on entry, even when no lambda is made.
    private static Func<TweenValue>? BindFunction(TweenValue? value, object target, int index, IReadOnlyList<object> targets, Tween? chained) => value?.Raw switch
    {
        FunctionValue function => () => function(target, index, targets.Count).Coerce(),
        ChainedFunctionValue function => () => function(target, index, targets.Count, chained).Coerce(),
        Stagger stagger => () => stagger.Invoke(target, index, targets, stagger.StartOffset(null)).Coerce(),
        _ => null,
    };

    /// <summary>
    /// Resolves <paramref name="tween"/>'s ends again from its raw ones, against its target and the replace siblings as they stand, once
    /// its property is first reached; <paramref name="prevTween"/> is its previous keyframe, already resolved.
    /// </summary>
    internal static void ResolveAtStart(Tween tween, Tween? prevTween)
    {
        var prevSibling = prevTween ?? (tween._composition == Composition.Overlap ? null
            : Composer.PreviousSibling(Composer.GetTweenSiblings(tween.Target, tween.Property, tween.Parent.OwnerEngine), tween._absoluteStartTime, taker: null));
        object? inlineValue = null;
        var hasInlineValue = false;
        ResolveEnds(tween._rawFrom, tween._rawTo, prevTween, prevSibling, false, tween._composition == Composition.Offset, tween.Target, tween.Accessor, ref inlineValue, ref hasInlineValue);

        tween._fromNumbers = Refill(tween._fromNumbers, ScratchFrom.Numbers);
        tween._toNumbers = Refill(tween._toNumbers, ScratchTo.Numbers);
        tween._numbers = Refill(tween._numbers, ScratchFrom.Numbers);
        tween._strings = Refill(tween._strings, ScratchTo.Strings);
        tween._fromNumber = ScratchFrom.Number;
        tween._toNumber = ScratchTo.Number;
        tween._number = ScratchFrom.Number;
        tween._unit = ScratchTo.Unit;
        tween._valueType = ScratchTo.Kind;
        tween._fromObject = ScratchFrom.Discrete;
        tween._toObject = ScratchTo.Discrete;
        // A tween still untouched has no original handed over from an earlier animation (Scope) to keep.
        if (tween._untouched)
        {
            tween._inlineValue = inlineValue;
            tween._hasInlineValue = hasInlineValue;
        }
        tween.ChainedValue = ChainValue(tween);
        tween._resolvesAtStart = false;
    }

    private static void ResolveEnds(
        TweenValue? from,
        TweenValue? to,
        Tween? prevTween,
        Tween? prevSibling,
        bool inheritsFromSibling,
        bool offset,
        object target,
        IPropertyAccessor accessor,
        ref object? inlineValue,
        ref bool hasInlineValue)
    {
        var codec = accessor.Codec;
        // An offset's ends are amounts, chained off its own keyframes alone; the original is still read for Revert.
        if (offset)
        {
            prevSibling = prevTween;
            inheritsFromSibling = false;
            if (prevTween == null)
                ReadOriginalValue(target, accessor, ref inlineValue, ref hasInlineValue);
        }
        if (from != null && to != null)
        {
            ValueParser.Decompose(from.Value.Raw, ScratchFrom, codec);
            ValueParser.Decompose(to.Value.Raw, ScratchTo, codec);
            var originalValue = ReadOriginalValue(target, accessor, ref inlineValue, ref hasInlineValue);
            if (ScratchFrom.Kind == ValueKind.Number)
            {
                if (prevSibling != null)
                {
                    if (prevSibling._valueType == ValueKind.Unit)
                    {
                        ScratchFrom.Kind = ValueKind.Unit;
                        ScratchFrom.Unit = prevSibling._unit;
                    }
                }
                else
                {
                    ValueParser.Decompose(originalValue, ScratchOriginal, codec);
                    if (ScratchOriginal.Kind == ValueKind.Unit)
                    {
                        ScratchFrom.Kind = ValueKind.Unit;
                        ScratchFrom.Unit = ScratchOriginal.Unit;
                    }
                }
            }
        }
        else
        {
            if (to != null)
                ValueParser.Decompose(to.Value.Raw, ScratchTo, codec);
            else if (prevTween != null)
                DecomposeChained(prevTween, ScratchTo);
            else
                ValueParser.Decompose(offset ? null : inheritsFromSibling ? prevSibling!.ChainedValue : ReadOriginalValue(target, accessor, ref inlineValue, ref hasInlineValue), ScratchTo, codec);

            if (from != null)
                ValueParser.Decompose(from.Value.Raw, ScratchFrom, codec);
            else if (prevTween != null)
                DecomposeChained(prevTween, ScratchFrom);
            else
                ValueParser.Decompose(offset ? null : inheritsFromSibling ? prevSibling!.ChainedValue : ReadOriginalValue(target, accessor, ref inlineValue, ref hasInlineValue), ScratchFrom, codec);
        }

        if (ScratchFrom.Operator != '\0')
        {
            double relativeTo;
            if (prevSibling != null)
            {
                relativeTo = offset && prevSibling._ownToNumbers != null ? prevSibling._ownToNumber : prevSibling._toNumber;
            }
            else if (offset)
            {
                relativeTo = 0;
            }
            else
            {
                ValueParser.Decompose(ReadOriginalValue(target, accessor, ref inlineValue, ref hasInlineValue), ScratchOriginal, codec);
                relativeTo = ScratchOriginal.Number;
            }
            ScratchFrom.Number = ValueParser.GetRelativeValue(relativeTo, ScratchFrom.Number, ScratchFrom.Operator);
        }

        Reconcile(ScratchFrom, ScratchTo, codec);
    }

    private static void DecomposeChained(Tween prevTween, DecomposedValue into)
    {
        ValueParser.DecomposeTween(prevTween, into);
        // A composed offset keyframe holds only its change over the one before, so chain its own amount.
        if (prevTween is not { _composition: Composition.Offset, _ownToNumbers: { } ownToNumbers })
            return;
        into.Number = prevTween._ownToNumber;
        into.Numbers = Helpers.CloneNumbers(ownToNumbers);
    }

    private static object? ReadOriginalValue(object target, IPropertyAccessor accessor, ref object? inlineValue, ref bool hasInlineValue)
    {
        // Deviation from upstream, which skips nil and empty originals: any read original, null included, is restored by Revert.
        hasInlineValue = true;
        return inlineValue = accessor.GetValue(target);
    }

    private static object? ChainValue(Tween tween)
    {
        if (tween._discrete != null)
            return tween._toObject;
        if (tween._textModifier != null)
            return tween._textModifier(tween._toNumber);
        switch (tween._valueType)
        {
            case ValueKind.Complex:
                for (var i = 0; i < tween._numbers.Length; i++)
                    tween._numbers[i] = tween._modifier(tween._toNumbers[i]);
                return tween.ComposeComplexString();
            case ValueKind.Unit:
                return JsNumber.Format(tween._modifier(tween._toNumber)) + tween._unit;
            case ValueKind.Color:
                return PrestoColor.FormatRgba(ScratchTo.Numbers!);
            default:
                return tween._modifier(tween._toNumber);
        }
    }

    private static T[] Refill<T>(T[] into, T[]? from)
    {
        if (from is null or { Length: 0 })
            return [];
        if (into.Length != from.Length)
            return (T[])from.Clone();
        Array.Copy(from, into, from.Length);
        return into;
    }

    private static void Reconcile(DecomposedValue from, DecomposedValue to, IValueCodec? codec)
    {
        if (to.Operator != '\0')
            to.Number = ValueParser.GetRelativeValue(from.Number, to.Number, to.Operator);
        if (codec is DiscreteCodec)
            (from.Number, to.Number) = (0, 1);
        if (codec is IReconcilingValueCodec reconciling)
            reconciling.Reconcile(from, to);
        if (from.Kind != to.Kind)
            Homogenize(from, to);
        if (from.Unit != to.Unit)
            UnitConverter.Convert(to.Unit != null ? from : to, to.Unit ?? from.Unit!);
        if (to.Numbers != null && from.Numbers != null && to.Numbers.Length != from.Numbers.Length)
            PadShorterValue(from, to);
    }

    private static void Homogenize(DecomposedValue from, DecomposedValue to)
    {
        if (from.Kind == ValueKind.Complex || to.Kind == ValueKind.Complex)
        {
            var complex = from.Kind == ValueKind.Complex ? from : to;
            var notComplex = from.Kind == ValueKind.Complex ? to : from;
            var numbers = new double[complex.Numbers!.Length];
            Array.Fill(numbers, notComplex.Number);
            notComplex.Kind = ValueKind.Complex;
            notComplex.Strings = (string[])complex.Strings!.Clone();
            notComplex.Numbers = numbers;
        }
        else if (from.Kind == ValueKind.Unit || to.Kind == ValueKind.Unit)
        {
            var notUnit = from.Kind == ValueKind.Unit ? to : from;
            notUnit.Unit = (from.Kind == ValueKind.Unit ? from : to).Unit;
            notUnit.Kind = ValueKind.Unit;
        }
        else if (from.Kind == ValueKind.Color || to.Kind == ValueKind.Color)
        {
            var color = from.Kind == ValueKind.Color ? from : to;
            var notColor = from.Kind == ValueKind.Color ? to : from;
            notColor.Kind = ValueKind.Color;
            notColor.Numbers = new double[color.Numbers!.Length];
        }
    }

    private static void PadShorterValue(DecomposedValue from, DecomposedValue to)
    {
        var longest = from.Numbers!.Length > to.Numbers!.Length ? from : to;
        var shortest = longest == from ? to : from;
        var numbers = new double[longest.Numbers!.Length];
        Array.Copy(shortest.Numbers!, numbers, shortest.Numbers!.Length);
        shortest.Numbers = numbers;
        shortest.Strings = longest.Strings is { } strings ? (string[])strings.Clone() : null;
    }
}
