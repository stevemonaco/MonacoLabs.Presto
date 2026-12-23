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
        if (!lookups.TryGetValue(target, out var targetLookup)) lookups[target] = targetLookup = [];
        return GetPropertySiblings(targetLookup, property);
    }

    private static TweenSiblings GetPropertySiblings(Dictionary<string, TweenSiblings> targetLookup, string property)
    {
        if (!targetLookup.TryGetValue(property, out var siblings)) targetLookup[property] = siblings = new();
        return siblings;
    }

    public static void OverrideTween(Tween tween)
    {
        tween._isOverlapped = true;
        tween._isOverridden = true;
        tween._changeDuration = Constants.MinValue;
        tween._currentTime = Constants.MinValue;
    }

    /// <summary>
    /// The latest live sibling starting at or before <paramref name="absoluteStartTime"/>; <paramref name="overrideLater"/> overrides
    /// the siblings starting after it, as a tween composed there replaces them.
    /// </summary>
    public static Tween? PreviousSibling(TweenSiblings siblings, double absoluteStartTime, bool overrideLater)
    {
        Tween? previous = null;
        var sibling = siblings._head;
        while (sibling != null && sibling._absoluteStartTime <= absoluteStartTime)
        {
            // Overridden siblings are skipped so the chain resolves to the latest live value.
            if (!sibling._isOverridden) previous = sibling;
            sibling = sibling._nextRep;
            if (!overrideLater || sibling == null || sibling._absoluteStartTime < absoluteStartTime) continue;
            for (; sibling != null; sibling = sibling._nextRep) OverrideTween(sibling);
        }
        return previous;
    }

    /// <summary>
    /// Ends the wait of the property <paramref name="tween"/> animates, all its keyframes at once. A root animation's resolve their ends
    /// on the first reach and join their siblings here, so an earlier animation of the property plays on until this one starts.
    /// </summary>
    public static void StartProperty(Tween tween)
    {
        var first = tween;
        while (first._prev is { } previous && IsSameProperty(previous, tween)) first = previous;
        for (Tween? each = first, prev = null; each is { _resolvesAtStart: true } && IsSameProperty(each, tween); prev = each, each = each._next)
        {
            Animation.ResolveAtStart(each, prev);
        }
        for (var each = first; each != null && IsSameProperty(each, tween); each = each._next)
        {
            var composes = !each.IsComposed && each._composition != Composition.Overlap;
            each._awaitsStart = false;
            each._untouched = false;
            if (!composes) continue;
            var siblings = GetTweenSiblings(each.Target, each.Property, each.Parent.OwnerEngine);
            // The time it was created would cut the earlier tween short of where it has already played to.
            each._absoluteUpdateStartTime = each._absoluteStartTime;
            PreviousSibling(siblings, each._absoluteStartTime, overrideLater: true);
            ComposeTween(each, siblings);
        }
    }

    private static bool IsSameProperty(Tween tween, Tween other) => tween.Target == other.Target && tween.Property == other.Property;

    public static void ComposeTween(Tween tween, TweenSiblings siblings)
    {
        if (tween._composition == Composition.Replace) ComposeReplacedTween(tween, siblings);
        else if (tween._composition is Composition.Additive or Composition.Offset) ComposeAdditiveTween(tween);
    }

    /// <summary>Has <paramref name="tween"/> wait for its property to be reached, a root animation's outside its sibling lists.</summary>
    public static void Await(Tween tween)
    {
        tween._awaitsStart = true;
        if (!tween.IsComposed) RemoveTweenSiblings(tween);
    }

    public static void RemoveTweenSiblings(Tween tween)
    {
        var composition = tween._composition;
        if (composition == Composition.Overlap) return;

        var engine = tween.Parent.OwnerEngine;
        if (engine.ReplaceLookups.TryGetValue(tween.Target, out var replaceProperties) &&
            replaceProperties.TryGetValue(tween.Property, out var replaceSiblings))
        {
            TweenList.RemoveChild(replaceSiblings, tween, TweenLink.Replace);
        }

        if (composition is not (Composition.Additive or Composition.Offset)) return;

        var additive = engine.Additive;
        if ((!additive.Lookups.TryGetValue(tween.Target, out var additiveProperties) && !additive.Parked.TryGetValue(tween.Target, out additiveProperties)) ||
            !additiveProperties.TryGetValue(tween.Property, out var additiveSiblings)) return;

        if (composition == Composition.Offset && tween._prevAdd != null && !IsReverting(tween.Parent)) LeaveAmount(tween, additiveSiblings._head!);
        TweenList.RemoveChild(additiveSiblings, tween, TweenLink.Additive);
        if (tween._ownFromNumbers is { } ownFromNumbers)
        {
            tween._fromNumber = tween._ownFromNumber;
            tween._toNumber = tween._ownToNumber;
            tween._fromNumbers = ownFromNumbers;
            tween._toNumbers = tween._ownToNumbers!;
        }

        // A single remaining tween in an additive list is the lookup tween itself, so the whole entry goes with it.
        var lookupTween = additiveSiblings._head;
        if (lookupTween == null || lookupTween != additiveSiblings._tail) return;

        TweenList.RemoveChild(additiveSiblings, lookupTween, TweenLink.Additive);
        if (additive.Animation is { } additiveAnimation) TweenList.RemoveChild(additiveAnimation, lookupTween);

        foreach (var properties in additiveProperties.Values)
        {
            if (properties._head != null) return;
        }
        if (!additive.Lookups.Remove(tween.Target)) additive.Parked.Remove(tween.Target);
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
                    }
                    else
                    {
                        var childEnd = child._offset + child._delay + child.Duration;
                        if (childEnd > iterationDuration) iterationDuration = childEnd;
                    }
                }
                if (child._head != null) RemoveTargetsFromRenderable(targets, child, property);
                else child._hasChildren = false;
            }, true);
            // Keeps the surviving last child completing the parent at the right time in render().
            if (parentTimer != null) parentTimer.IterationDuration = Math.Max(iterationDuration, (parentTimer as Timeline)?.PausePointsEnd ?? 0);
        }
        else if (parentTimer != null)
        {
            removeMatches = RemoveTargetsFromAnimation(targets, parentTimer, property);
        }
        if (!removeMatches || parent._head != null || parentTimer?._headTween != null) return;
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
            if (!Contains(targets, tween.Target)) return;
            if (!string.IsNullOrEmpty(property) && Presto.Canonicalize(tween.Target, property) != tween.Property) return;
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
            if (ReferenceEquals(targets[i], target)) return true;
        }
        return false;
    }

    private static void ComposeReplacedTween(Tween tween, TweenSiblings siblings)
    {
        var tweenAbsStartTime = tween._absoluteStartTime;
        TweenList.AddChild(siblings, tween, TweenLink.Replace, AddTweenSortMethod);

        var prevSibling = tween._prevRep;
        if (prevSibling == null) return;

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
            if (updatedPrevChangeDuration < Constants.MinValue) OverrideTween(prevSibling);
        }

        // A timeline cannot replace itself, so tweens sharing a parent timeline never cancel each other.
        var tweenParentTimeline = tween.Parent.Parent;
        if (tweenParentTimeline != null && tweenParentTimeline == prevParent.Parent) return;
        if (!AllTweensOverlapped(prevParent)) return;

        var prevParentTimeline = prevParent.Parent;
        if (prevParentTimeline == null)
        {
            prevParent.Cancel();
            return;
        }

        // A loop rather than ForEachChildren: its closure would be allocated on every call, since the capture is method-wide.
        for (var child = prevParentTimeline._head; child != null; child = child._next)
        {
            if (child != prevParent && !AllTweensOverlapped(child)) return;
        }
        prevParentTimeline.Cancel();
    }

    private static void ComposeAdditiveTween(Tween tween)
    {
        var additive = tween.Parent.OwnerEngine.Additive;
        var additiveSiblings = GetTweenSiblings(tween.Target, tween.Property, additive);
        var additiveAnimation = additive.GetOrCreate();
        var lookupTween = additiveSiblings._head;

        if (lookupTween == null)
        {
            lookupTween = tween.Clone();
            lookupTween._composition = Composition.Replace;
            lookupTween._updateDuration = Constants.MinValue;
            lookupTween._startTime = 0;
            lookupTween._numbers = Helpers.CloneNumbers(tween._fromNumbers);
            lookupTween._number = 0;
            lookupTween._prev = null;
            lookupTween._next = null;
            lookupTween._awaitsStart = false;
            TweenList.AddChild(additiveSiblings, lookupTween, TweenLink.Additive);
            TweenList.AddChild(additiveAnimation, lookupTween);
            if (tween._composition == Composition.Offset) TakeBase(lookupTween);
        }
        else if (tween._leftIn == lookupTween)
        {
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
            if (additiveSiblings._tail is { _composition: Composition.Offset } previous && previous.Parent == tween.Parent)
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

    private static void TakeBase(Tween lookupTween)
    {
        var value = new DecomposedValue();
        ValueParser.Decompose(lookupTween.Accessor.GetValue(lookupTween.Target), value, lookupTween.Accessor.Codec);
        lookupTween._fromNumber = value.Number;
        lookupTween._fromNumbers = Helpers.CloneNumbers(value.Numbers);
        lookupTween._toNumbers = new double[lookupTween._fromNumbers.Length];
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
        for (var i = 0; i < baseNumbers.Length && i < numbers.Length; i++) baseNumbers[i] += sign * numbers[i];
    }

    private static bool IsReverting(Timer? timer)
    {
        for (; timer != null; timer = timer.Parent)
        {
            if (timer._reverting) return true;
        }
        return false;
    }

    private static bool AddTweenSortMethod(Tween prev, Tween child) =>
        prev._isOverridden || prev._absoluteStartTime > child._absoluteStartTime;

    private static bool AllTweensOverlapped(Timer animation)
    {
        for (var tween = animation._headTween; tween != null; tween = tween._next)
        {
            if (!tween._isOverlapped) return false;
        }
        return true;
    }
}
