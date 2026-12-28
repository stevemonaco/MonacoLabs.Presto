using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto.Core;

/// <summary>
/// The per-(target, property) sibling registries and the composition of a new tween
/// against the tweens already animating the same property.
/// </summary>
internal static class Composer
{
    public static TweenSiblings GetTweenSiblings(object target, string property, Engine engine) =>
        GetPropertySiblings(engine.ReplaceLookups.GetValue(target, static _ => []), property);

    public static TweenSiblings GetTweenSiblings(object target, string property, Additive additive)
    {
        additive.UnparkTarget(target);
        var lookups = additive.Lookups;
        if (!lookups.TryGetValue(target, out var targetLookup))
            lookups[target] = targetLookup = [];
        return GetPropertySiblings(targetLookup, property);
    }

    private static TweenSiblings GetPropertySiblings(Dictionary<string, TweenSiblings> targetLookup, string property)
    {
        if (!targetLookup.TryGetValue(property, out var siblings))
            targetLookup[property] = siblings = new();
        return siblings;
    }

    public static void OverrideTween(Tween tween)
    {
        tween._isOverlapped = true;
        tween._isOverridden = true;
        tween._changeDuration = Constants.MinValue;
        tween._currentTime = Constants.MinValue;
        tween.Parent.Unsettle();
    }

    /// <summary>
    /// The latest live sibling starting at or before <paramref name="absoluteStartTime"/>. A tween of <paramref name="taker"/> composed there
    /// overrides the siblings after it, a timeline's child only when one starts before or with the tween; without a taker none are.
    /// </summary>
    public static Tween? PreviousSibling(TweenSiblings siblings, double absoluteStartTime, Timer? taker)
    {
        Tween? previous = null;
        var sibling = siblings._head;
        while (sibling != null && sibling._absoluteStartTime <= absoluteStartTime)
        {
            // Overridden siblings are skipped so the chain resolves to the latest live value.
            if (!sibling._isOverridden)
                previous = sibling;
            sibling = sibling._nextRep;
            if (taker != null && sibling?._absoluteStartTime >= absoluteStartTime)
                break;
        }
        if (taker is { Parent: null })
            TakeOver(sibling, taker);
        else if (taker != null && sibling != siblings._head)
        {
            for (; sibling != null; sibling = sibling._nextRep)
                OverrideTween(sibling);
        }
        return previous;
    }

    /// <summary>
    /// The sibling that is moving the property now, or null. Judged by the playheads, since a seek, a loop, a direction and a rate all part
    /// them from the absolute times <see cref="PreviousSibling"/> compares.
    /// </summary>
    public static Tween? MovingSibling(TweenSiblings siblings)
    {
        for (var sibling = siblings._tail; sibling != null; sibling = sibling._prevRep)
        {
            var time = sibling.Parent._iterationTime - sibling._startTime;
            if (!sibling._isOverridden && sibling.Parent.Began && Animation.IsPlaying(sibling.Parent) && time >= 0 && time < sibling._changeDuration)
                return sibling;
        }
        return null;
    }

    /// <summary>
    /// Overrides the siblings that <paramref name="root"/> replaces at <paramref name="absoluteTime"/> and that would play on past it: a rate
    /// of its own, a pause or a seek leaves a playhead behind the absolute times <see cref="ComposeTween"/> cuts a sibling at.
    /// </summary>
    public static void TakeOverLate(TweenSiblings siblings, double absoluteTime, Timer root) => TakeOver(siblings._head, root, absoluteTime);

    private static bool IsLate(Tween tween, double absoluteTime)
    {
        var animation = tween.Parent;
        var root = animation;
        var backwards = animation.PlaysBackwards;
        var playsAgain = animation._currentIteration < animation.IterationCount - 1;
        while (root.Parent is { } parent)
        {
            root = parent;
            backwards ^= root.PlaysBackwards;
            playsAgain |= root._currentIteration < root.IterationCount - 1;
        }
        var cut = absoluteTime - tween._absoluteStartTime;
        if (cut <= 0 || animation._canceled || !Animation.IsPlaying(root))
            return false;
        if (playsAgain)
            return true;
        // A timeline playing backwards returns to the children it has completed.
        if (animation.Completed && !backwards)
            return false;
        var time = animation._iterationTime - tween._startTime;
        // A finished tween counts too, since it holds its end value until the playhead passes the takeover.
        return backwards ? time > 0 : Helpers.Round(cut - time, Globals.Precision) > 0;
    }

    private static void TakeOver(Tween? sibling, Timer root, double? lateAt = null)
    {
        HashSet<Timer>? overridden = null;
        for (; sibling != null; sibling = sibling._nextRep)
        {
            if (sibling.Parent == root || sibling._isOverridden || (lateAt is { } time && !IsLate(sibling, time)))
                continue;
            OverrideTween(sibling);
            (overridden ??= []).Add(sibling.Parent);
        }
        if (overridden == null)
            return;
        // Apart from the walk, since a cancel unlinks siblings and runs user code.
        foreach (var animation in overridden)
            CancelOverlapped(animation);
    }

    /// <summary>
    /// Ends the wait of the property <paramref name="tween"/> animates, all its keyframes at once. A root animation's resolve their ends
    /// on the first reach and join their siblings here, so an earlier animation of the property plays on until this one starts.
    /// </summary>
    public static void StartProperty(Tween tween)
    {
        var first = tween;
        while (first._prev is { } previous && IsSameProperty(previous, tween))
            first = previous;
        for (Tween? each = first, prev = null; each is { _resolvesAtStart: true } && IsSameProperty(each, tween); prev = each, each = each._next)
        {
            Animation.ResolveAtStart(each, prev);
        }
        for (var each = first; each != null && IsSameProperty(each, tween); each = each._next)
        {
            var composes = !each.IsComposed && each._composition != Composition.Overlap;
            var isFirstStart = each._untouched;
            each._awaitsStart = false;
            each._untouched = false;
            if (!composes)
                continue;
            var siblings = GetTweenSiblings(each.Target, each.Property, each.Parent.OwnerEngine);
            // The time it was created would cut the earlier tween short of where it has already played to.
            each._absoluteUpdateStartTime = each._absoluteStartTime;
            // A restarted animation may be older than the siblings after it.
            if (isFirstStart)
            {
                if (each == first && each._composition == Composition.Replace && each.Parent.Parent == null)
                    TakeOverLate(siblings, each._absoluteUpdateStartTime, each.Parent);
                PreviousSibling(siblings, each._absoluteStartTime, each.Parent);
            }
            ComposeTween(each, siblings);
        }
    }

    private static bool IsSameProperty(Tween tween, Tween other) => tween.Target == other.Target && tween.Property == other.Property;

    public static void ComposeTween(Tween tween, TweenSiblings siblings)
    {
        if (tween._composition == Composition.Replace)
            ComposeReplacedTween(tween, siblings);
        else if (tween._composition is Composition.Additive or Composition.Offset)
            ComposeAdditiveTween(tween);
    }

    /// <summary>Has <paramref name="tween"/> wait for its property to be reached, a root animation's outside its sibling lists.</summary>
    public static void Await(Tween tween)
    {
        tween._awaitsStart = true;
        if (!tween.IsComposed)
            RemoveTweenSiblings(tween);
    }

    public static void RemoveTweenSiblings(Tween tween)
    {
        var composition = tween._composition;
        if (composition == Composition.Overlap)
            return;

        var engine = tween.Parent.OwnerEngine;
        if (engine.ReplaceLookups.TryGetValue(tween.Target, out var replaceProperties) &&
            replaceProperties.TryGetValue(tween.Property, out var replaceSiblings))
        {
            UnsettleSiblings(tween);
            TweenList.RemoveChild(replaceSiblings, tween, TweenLink.Replace);
        }

        if (composition is not (Composition.Additive or Composition.Offset))
            return;

        var additive = engine.Additive;
        if (AdditiveProperties(tween.Target, engine) is not { } additiveProperties || !additiveProperties.TryGetValue(tween.Property, out var additiveSiblings))
            return;

        // One already out of the group may have been given new ends since.
        if (tween._prevAdd != null)
        {
            if (composition == Composition.Offset && !IsReverting(tween.Parent))
                LeaveAmount(tween, additiveSiblings._head!);
            TweenList.RemoveChild(additiveSiblings, tween, TweenLink.Additive);
            tween._fromNumber = tween._ownFromNumber;
            tween._toNumber = tween._ownToNumber;
            tween._fromNumbers = tween._ownFromNumbers!;
            tween._toNumbers = tween._ownToNumbers!;
        }

        // A single remaining tween in an additive list is the lookup tween itself, so the whole entry goes with it.
        var lookupTween = additiveSiblings._head;
        if (lookupTween == null || lookupTween != additiveSiblings._tail)
            return;

        TweenList.RemoveChild(additiveSiblings, lookupTween, TweenLink.Additive);
        if (additive.Animation is { } additiveAnimation)
            TweenList.RemoveChild(additiveAnimation, lookupTween);

        foreach (var properties in additiveProperties.Values)
        {
            if (properties._head != null)
                return;
        }
        if (!additive.Lookups.Remove(tween.Target))
            additive.Parked.Remove(tween.Target);
    }

    private static Dictionary<string, TweenSiblings>? AdditiveProperties(object target, Engine engine)
    {
        var additive = engine.Additive;
        return additive.Lookups.TryGetValue(target, out var properties) || additive.Parked.TryGetValue(target, out properties) ? properties : null;
    }

    private static Tween? LookupTween(Tween tween) =>
        AdditiveProperties(tween.Target, tween.Parent.OwnerEngine) is { } properties && properties.TryGetValue(tween.Property, out var siblings) ? siblings._head : null;

    /// <summary>
    /// Where the property of an additive <paramref name="tween"/> stands without what other tweens add: its group's base plus the
    /// tween's own delta, or the target's value while the property has no group.
    /// </summary>
    public static DecomposedValue Standing(Tween tween)
    {
        var value = LookupTween(tween) is { } lookupTween
            ? ValueOf(lookupTween, lookupTween._fromNumber, lookupTween._fromNumbers, lookupTween._toObject)
            : ReadTarget(tween);
        if (tween._prevAdd != null)
        {
            value.Number += tween._number;
            for (var i = 0; i < tween._numbers.Length; i++)
                value.Numbers![i] += tween._numbers[i];
        }
        else if (tween._unit is { } unit && value.Unit != unit)
        {
            UnitConverter.Convert(value, unit);
        }
        return value;
    }

    /// <summary>The number of <see cref="Standing"/>, without allocating while the tween is in its group.</summary>
    public static double StandingNumber(Tween tween) =>
        tween._prevAdd != null ? LookupTween(tween)!._fromNumber + tween._number : Standing(tween).Number;

    /// <summary>
    /// Takes an <see cref="Composition.Additive"/> tween out of its group for a retarget: its delta joins the base, it starts where the
    /// property stands, and the revive in <see cref="Timer.Reset()"/> composes it again. One that was in no group ends there too.
    /// </summary>
    public static void TakeOut(Tween tween)
    {
        if (tween._composition != Composition.Additive)
            return;
        var value = Standing(tween);
        if (tween._prevAdd == null)
        {
            Assign(tween, value);
            tween._toNumber = value.Number;
            tween._toNumbers = Helpers.CloneNumbers(value.Numbers);
            tween._resolvesAtStart = false;
        }
        else
        {
            KeepDelta(tween);
            RemoveTweenSiblings(tween);
            tween._fromNumber = value.Number;
            tween._fromNumbers = value.Numbers!;
        }
        tween.Parent._canceled = true;
    }

    /// <summary>Moves what an additive <paramref name="tween"/> in a group still adds into the group's base, which leaves the sum as it is.</summary>
    public static void KeepDelta(Tween tween)
    {
        if (tween._prevAdd == null)
            return;
        AddAmount(LookupTween(tween)!, tween._number, tween._numbers, 1);
        tween._number = 0;
        Array.Clear(tween._numbers);
    }

    /// <summary>Strips <paramref name="targets"/> from every animation on <paramref name="engine"/> and from the paused and unplayed ones their sibling lists name.</summary>
    public static void RemoveTargets(IReadOnlyList<object> targets, Engine engine, string? property)
    {
        // Collected before anything is removed, since a cancel unlinks siblings and runs user code.
        var idleRoots = new HashSet<Timer>();
        foreach (var target in targets)
        {
            var name = string.IsNullOrEmpty(property) ? null : Presto.Canonicalize(target, property);
            if (engine.ReplaceLookups.TryGetValue(target, out var replaceProperties))
                CollectIdleRoots(replaceProperties, name, idleRoots);
            if (AdditiveProperties(target, engine) is { } additiveProperties)
                CollectIdleRoots(additiveProperties, name, idleRoots);
        }
        RemoveTargetsFromRenderable(targets, engine, property);
        foreach (var root in idleRoots)
            RemoveTargetsFromRenderable(targets, root, property);
    }

    private static void CollectIdleRoots(Dictionary<string, TweenSiblings> properties, string? property, HashSet<Timer> idleRoots)
    {
        foreach (var (name, siblings) in properties)
        {
            if (property != null && name != property)
                continue;
            for (var tween = siblings._tail; tween != null; tween = tween._prevRep ?? tween._prevAdd)
            {
                if (Timer.RootOf(tween.Parent) is { _running: false, _canceled: false } root)
                    idleRoots.Add(root);
            }
        }
    }

    /// <summary>
    /// Strips <paramref name="targets"/> from every animation under <paramref name="parent"/>, canceling the animations left
    /// with no tweens and the parent itself when nothing is left.
    /// </summary>
    public static void RemoveTargetsFromRenderable(IReadOnlyList<object> targets, Clock parent, string? property)
    {
        var parentTimer = parent as Timer;
        var removeMatches = false;
        if (parent._hasChildren)
        {
            var iterationDuration = 0d;
            Helpers.ForEachChildren(parent, child =>
            {
                if (!child._hasChildren)
                {
                    removeMatches = RemoveTargetsFromAnimation(targets, child, property);
                    if (removeMatches && child._headTween == null)
                    {
                        child.Cancel();
                        Helpers.RemoveChild(parent, child);
                        child._running = false;
                    }
                    else
                    {
                        var childEnd = child._offset + child._delay + child.Duration;
                        if (childEnd > iterationDuration)
                            iterationDuration = childEnd;
                    }
                }
                if (child._head != null)
                    RemoveTargetsFromRenderable(targets, child, property);
                else
                    child._hasChildren = false;
            }, true);
            if (parentTimer != null)
            {
                // Keeps the surviving last child completing the parent at the right time in render(); a shorter loop would repeat more often.
                if (parentTimer.IterationCount <= 1)
                    parentTimer.IterationDuration = Math.Max(iterationDuration, (parentTimer as Timeline)?.PausePointsEnd ?? 0);
                parentTimer.Unsettle();
            }
        }
        else if (parentTimer != null)
        {
            removeMatches = RemoveTargetsFromAnimation(targets, parentTimer, property);
        }
        if (!removeMatches || parent._head != null || parentTimer?._headTween != null)
            return;
        parent._hasChildren = false;
        // The engine is a valid parent and has nothing to cancel.
        parentTimer?.Cancel();
    }

    // Upstream also re-flags the previous transform tween so it keeps rendering the transform string; that belongs to the bridge.
    private static bool RemoveTargetsFromAnimation(IReadOnlyList<object> targets, Timer animation, string? property)
    {
        var matched = false;
        TweenList.ForEachChildren(animation, tween =>
        {
            if (!Contains(targets, tween.Target))
                return;
            if (!string.IsNullOrEmpty(property) && Presto.Canonicalize(tween.Target, property) != tween.Property)
                return;
            TweenList.RemoveChild(animation, tween);
            RemoveTweenSiblings(tween);
            matched = true;
        }, true);
        return matched;
    }

    private static bool Contains(IReadOnlyList<object> targets, object target)
    {
        for (var i = 0; i < targets.Count; i++)
        {
            if (ReferenceEquals(targets[i], target))
                return true;
        }
        return false;
    }

    // What a tween renders depends on the siblings next to it, which may belong to timelines.
    private static void UnsettleSiblings(Tween tween)
    {
        tween._prevRep?.Parent.Unsettle();
        tween._nextRep?.Parent.Unsettle();
    }

    private static void ComposeReplacedTween(Tween tween, TweenSiblings siblings)
    {
        var tweenAbsStartTime = tween._absoluteStartTime;
        TweenList.AddChild(siblings, tween, TweenLink.Replace, AddTweenSortMethod);
        UnsettleSiblings(tween);

        var prevSibling = tween._prevRep;
        if (prevSibling == null)
            return;

        var prevParent = prevSibling.Parent;
        var prevAbsEndTime = prevSibling._absoluteEndTime;

        // A looped previous animation renders its remaining iterations over the new tween, so its whole keyframe chain goes.
        if (tween.Parent != prevParent &&
            prevParent.IterationCount > 1 &&
            prevAbsEndTime + (prevParent.Duration - prevParent.IterationDuration) > tweenAbsStartTime)
        {
            OverrideTween(prevSibling);
            var prevPrevSibling = prevSibling._prevRep;
            while (prevPrevSibling != null && prevPrevSibling.Parent == prevParent)
            {
                OverrideTween(prevPrevSibling);
                prevPrevSibling = prevPrevSibling._prevRep;
            }
        }

        // The precision-matched update start, not _absoluteStartTime - _delay, so keyframes touching at a boundary don't read as overlapping.
        var absoluteUpdateStartTime = tween._absoluteUpdateStartTime;
        if (prevAbsEndTime > absoluteUpdateStartTime)
        {
            var prevChangeStartTime = prevSibling._startTime;
            var prevTimelineOffset = prevAbsEndTime - (prevChangeStartTime + prevSibling._updateDuration);
            // Rounding minimizes the floating point errors of working in seconds.
            var updatedPrevChangeDuration = Helpers.Round(absoluteUpdateStartTime - prevTimelineOffset - prevChangeStartTime, 12);
            prevSibling._changeDuration = updatedPrevChangeDuration;
            prevSibling._currentTime = updatedPrevChangeDuration;
            prevSibling._isOverlapped = true;
            if (updatedPrevChangeDuration < Constants.MinValue)
                OverrideTween(prevSibling);
        }

        // A timeline cannot replace itself, so tweens sharing a parent timeline never cancel each other.
        var tweenParentTimeline = tween.Parent.Parent;
        if (tweenParentTimeline != null && tweenParentTimeline == prevParent.Parent)
            return;
        CancelOverlapped(prevParent);
    }

    private static void CancelOverlapped(Timer animation)
    {
        if (!AllTweensOverlapped(animation))
            return;

        var timeline = animation.Parent;
        if (timeline == null)
        {
            animation.Cancel();
            return;
        }

        // A loop rather than ForEachChildren: its closure would be allocated on every call, since the capture is method-wide.
        for (var child = timeline._head; child != null; child = child._next)
        {
            if (child != animation && !AllTweensOverlapped(child))
                return;
        }
        timeline.Cancel();
    }

    private static void ComposeAdditiveTween(Tween tween)
    {
        var additive = tween.Parent.OwnerEngine.Additive;
        var additiveSiblings = GetTweenSiblings(tween.Target, tween.Property, additive);
        var additiveAnimation = additive.GetOrCreate();
        var lookupTween = additiveSiblings._head;
        var previous = tween._composition == Composition.Offset && additiveSiblings._tail is { _composition: Composition.Offset } tail && tail.Parent == tween.Parent ? tail : null;

        if (lookupTween == null)
        {
            lookupTween = tween.Clone();
            lookupTween._composition = Composition.Replace;
            // It writes a finished sum, which the first tween's ease and modifier must not change again.
            lookupTween._ease = Eases.None;
            lookupTween._channelEases = null;
            lookupTween._modifier = Tween.Identity;
            lookupTween._updateDuration = Constants.MinValue;
            lookupTween._startTime = 0;
            lookupTween._numbers = Helpers.CloneNumbers(tween._fromNumbers);
            lookupTween._number = 0;
            lookupTween._prev = null;
            lookupTween._next = null;
            lookupTween._awaitsStart = false;
            TweenList.AddChild(additiveSiblings, lookupTween, TweenLink.Additive);
            TweenList.AddChild(additiveAnimation, lookupTween);
            if (tween._composition == Composition.Offset)
            {
                Assign(lookupTween, ReadTarget(lookupTween));
                Reshape(tween, lookupTween, previous);
            }
        }
        else
        {
            Reshape(tween, lookupTween, previous);
            if (tween._leftIn == lookupTween)
                AddAmount(lookupTween, tween._leftNumber, tween._leftNumbers, -1);
        }
        tween._leftIn = null;

        tween._ownFromNumber = tween._fromNumber;
        tween._ownToNumber = tween._toNumber;
        tween._ownFromNumbers = Helpers.CloneNumbers(tween._fromNumbers);
        tween._ownToNumbers = Helpers.CloneNumbers(tween._toNumbers);

        if (tween._composition == Composition.Offset)
        {
            // The keyframe before it stays in the sum at its end, so a later one adds only its change over that amount.
            if (previous != null)
            {
                tween._fromNumber -= previous._ownToNumber;
                tween._toNumber -= previous._ownToNumber;
                var previousTo = previous._ownToNumbers!;
                for (var i = 0; i < tween._toNumbers.Length && i < previousTo.Length; i++)
                {
                    tween._fromNumbers[i] -= previousTo[i];
                    tween._toNumbers[i] -= previousTo[i];
                }
            }
            tween._number = tween._fromNumber;
            tween._numbers = Helpers.CloneNumbers(tween._fromNumbers);
            TweenList.AddChild(additiveSiblings, tween, TweenLink.Additive);
            return;
        }

        // The lookup tween holds the composed value the additive tweens add their deltas to.
        var toNumber = tween._toNumber;
        tween._fromNumber = lookupTween._fromNumber - toNumber;
        tween._toNumber = 0;
        // Upstream starts at 0, so a keyframe that has not rendered since its timer was revived would drop its delta from the sum.
        tween._number = tween._fromNumber;
        lookupTween._fromNumber = toNumber;

        if (tween._toNumbers.Length > 0)
        {
            var toNumbers = Helpers.CloneNumbers(tween._toNumbers);
            for (var i = 0; i < toNumbers.Length; i++)
            {
                tween._fromNumbers[i] = lookupTween._fromNumbers[i] - toNumbers[i];
                tween._toNumbers[i] = 0;
            }
            lookupTween._fromNumbers = toNumbers;
            // The lookup tween is a clone, so without its own sum buffer Additive.Update would write into the first additive tween's to values.
            lookupTween._toNumbers = new double[toNumbers.Length];
        }
        tween._numbers = Helpers.CloneNumbers(tween._fromNumbers);

        TweenList.AddChild(additiveSiblings, tween, TweenLink.Additive);
    }

    private static DecomposedValue ReadTarget(Tween tween)
    {
        var value = new DecomposedValue();
        ValueParser.Decompose(tween.Accessor.GetValue(tween.Target), value, tween.Accessor.Codec);
        return value;
    }

    // The value becomes the from, with to and current channels of its size.
    private static void Assign(Tween tween, DecomposedValue value)
    {
        tween._valueType = value.Kind;
        tween._fromNumber = value.Number;
        tween._fromNumbers = Helpers.CloneNumbers(value.Numbers);
        tween._strings = value.Strings ?? [];
        tween._unit = value.Unit;
        tween._fromObject = tween._toObject = value.Discrete;
        tween._toNumbers = new double[tween._fromNumbers.Length];
        tween._numbers = new double[tween._fromNumbers.Length];
    }

    // Through the codec while the ends are as built (no own ends yet) or shaped for another base, then padded or truncated to the base's channels.
    private static void Reshape(Tween tween, Tween lookupTween, Tween? previous)
    {
        if (tween.Accessor.Codec is IAdditiveValueCodec codec &&
            (tween._ownFromNumbers == null || tween._valueType != lookupTween._valueType || tween._toNumbers.Length != lookupTween._fromNumbers.Length))
        {
            Reshape(codec, tween, lookupTween, previous);
        }
        var length = lookupTween._fromNumbers.Length;
        if (tween._fromNumbers.Length == length && tween._toNumbers.Length == length)
            return;
        tween._fromNumbers = Fit(tween._fromNumbers, length);
        tween._toNumbers = Fit(tween._toNumbers, length);
        tween._strings = lookupTween._strings;
    }

    private static void Reshape(IAdditiveValueCodec codec, Tween tween, Tween lookupTween, Tween? previous)
    {
        var amounts = tween._composition == Composition.Offset;
        var groupBase = ValueOf(lookupTween, lookupTween._fromNumber, lookupTween._fromNumbers, lookupTween._toObject);
        var baseNumbers = groupBase.Numbers;
        var to = ValueOf(tween, tween._toNumber, tween._toNumbers, tween._toObject);
        codec.Reshape(groupBase, to, amounts);

        DecomposedValue from;
        // Built against the to value, a fresh offset's implicit from is rebuilt here: the amount 0, or the previous keyframe's own amount.
        if (amounts && tween._ownFromNumbers == null && !tween._hasFromValue)
        {
            from = previous == null ? new DecomposedValue() : ValueOf(lookupTween, previous._ownToNumber, previous._ownToNumbers!, null);
            if (previous == null || groupBase.Numbers != baseNumbers)
                codec.Reshape(groupBase, from, true);
        }
        else
        {
            from = ValueOf(tween, tween._fromNumber, tween._fromNumbers, tween._fromObject);
            codec.Reshape(groupBase, from, amounts);
        }

        if (tween._leftIn == lookupTween)
        {
            var left = ValueOf(tween, tween._leftNumber, tween._leftNumbers, null);
            codec.Reshape(groupBase, left, true);
            tween._leftNumbers = left.Numbers ?? [];
        }
        if (groupBase.Numbers != baseNumbers)
            Follow(codec, lookupTween, groupBase);

        tween._fromNumber = from.Number;
        tween._toNumber = to.Number;
        tween._fromNumbers = from.Numbers ?? [];
        tween._toNumbers = to.Numbers ?? [];
        tween._fromObject = from.Discrete;
        tween._toObject = to.Discrete;
        tween._valueType = groupBase.Kind;
        tween._strings = groupBase.Strings ?? [];
        tween._unit = groupBase.Unit;
    }

    // The live siblings' channels are still in the lookup's shape, which changes last.
    private static void Follow(IAdditiveValueCodec codec, Tween lookupTween, DecomposedValue groupBase)
    {
        for (var sibling = lookupTween._nextAdd; sibling != null; sibling = sibling._nextAdd)
        {
            var amounts = sibling._composition == Composition.Offset;
            sibling._fromNumbers = Follow(codec, lookupTween, groupBase, sibling._fromNumbers, true);
            sibling._toNumbers = Follow(codec, lookupTween, groupBase, sibling._toNumbers, true);
            sibling._numbers = Follow(codec, lookupTween, groupBase, sibling._numbers, true);
            sibling._ownFromNumbers = Follow(codec, lookupTween, groupBase, sibling._ownFromNumbers!, amounts);
            sibling._ownToNumbers = Follow(codec, lookupTween, groupBase, sibling._ownToNumbers!, amounts);
            sibling._valueType = groupBase.Kind;
            sibling._strings = groupBase.Strings ?? [];
            sibling._unit = groupBase.Unit;
        }
        Assign(lookupTween, groupBase);
    }

    private static double[] Follow(IAdditiveValueCodec codec, Tween lookupTween, DecomposedValue groupBase, double[] numbers, bool amount)
    {
        var value = ValueOf(lookupTween, 0, numbers, null);
        codec.Reshape(groupBase, value, amount);
        return Fit(value.Numbers ?? [], groupBase.Numbers!.Length);
    }

    private static DecomposedValue ValueOf(Tween shapeOf, double number, double[] numbers, object? discrete) => new()
    {
        Kind = shapeOf._valueType,
        Number = number,
        Unit = shapeOf._unit,
        Numbers = Helpers.CloneNumbers(numbers),
        Strings = shapeOf._strings,
        Discrete = discrete,
    };

    private static double[] Fit(double[] numbers, int length)
    {
        if (numbers.Length == length)
            return numbers;
        var fitted = new double[length];
        Array.Copy(numbers, fitted, Math.Min(numbers.Length, length));
        return fitted;
    }

    private static void LeaveAmount(Tween tween, Tween lookupTween)
    {
        tween._leftNumber = tween._number;
        tween._leftNumbers = Helpers.CloneNumbers(tween._numbers);
        tween._leftIn = lookupTween;
        AddAmount(lookupTween, tween._number, tween._numbers, 1);
    }

    private static void AddAmount(Tween lookupTween, double number, double[] numbers, int sign)
    {
        lookupTween._fromNumber += sign * number;
        var baseNumbers = lookupTween._fromNumbers;
        for (var i = 0; i < baseNumbers.Length && i < numbers.Length; i++)
            baseNumbers[i] += sign * numbers[i];
    }

    private static bool IsReverting(Timer? timer)
    {
        for (; timer != null; timer = timer.Parent)
        {
            if (timer._reverting)
                return true;
        }
        return false;
    }

    private static bool AddTweenSortMethod(Tween prev, Tween child) =>
        prev._isOverridden || prev._absoluteStartTime > child._absoluteStartTime;

    private static bool AllTweensOverlapped(Timer animation)
    {
        for (var tween = animation._headTween; tween != null; tween = tween._next)
        {
            if (!tween._isOverlapped)
                return false;
        }
        return true;
    }
}
