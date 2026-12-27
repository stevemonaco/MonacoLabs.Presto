using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto.Core;

internal static class Renderer
{
    public static bool Render(Timer tickable, double time, bool muteCallbacks, bool internalRender, TickMode tickMode)
    {
        var parent = tickable.Parent;
        (parent ?? tickable)._isSettled = false;
        var duration = tickable.Duration;
        var completed = tickable.Completed;
        var iterationDuration = tickable.IterationDuration;
        var iterationCount = tickable.IterationCount;
        var previousIteration = tickable._currentIteration;
        var loopDelay = tickable._loopDelay;
        var reversed = tickable._reversed;
        var alternate = tickable._alternate;
        var hasChildren = tickable._hasChildren;
        var tickableDelay = tickable._delay;
        var tickablePrevAbsoluteTime = tickable._currentTime;
        var tickableEndTime = tickableDelay + iterationDuration;
        var tickableAbsoluteTime = time - tickableDelay;
        var tickablePrevTime = Helpers.Clamp(tickablePrevAbsoluteTime, -tickableDelay, duration);
        var tickableCurrentTime = Helpers.Clamp(tickableAbsoluteTime, -tickableDelay, duration);
        var deltaTime = tickableAbsoluteTime - tickablePrevAbsoluteTime;
        var isCurrentTimeAboveZero = tickableCurrentTime > 0;
        var isCurrentTimeEqualOrAboveDuration = tickableCurrentTime >= duration;
        var isSetter = duration <= Constants.MinValue;
        var forcedTick = tickMode == TickMode.Force;

        var isOdd = false;
        var iterationElapsedTime = tickableAbsoluteTime;
        var hasRendered = false;
        var moves = tickable.MoveCount;

        if (iterationCount > 1)
        {
            // Counted at the end: a division there misses the last iteration when it has no length or the loop delay is negative.
            var currentIteration =
                isCurrentTimeEqualOrAboveDuration && !double.IsPositiveInfinity(iterationCount) ? iterationCount - 1 :
                isSetter ? 0 :
                tickable.IterationAt(tickableCurrentTime);
            tickable._currentIteration = (int)currentIteration;
            isOdd = tickable._currentIteration % 2 != 0;
            // Derived from the same truncation that gave currentIteration; `% period` can disagree with it under float drift at iteration boundaries.
            iterationElapsedTime = tickableCurrentTime - currentIteration * (iterationDuration + loopDelay);
            if (double.IsNaN(iterationElapsedTime))
                iterationElapsedTime = 0;
        }

        var isReversed = reversed ^ (alternate && isOdd);
        // A negative loop delay can leave Duration shorter than one iteration.
        var endTime = Math.Max(duration, Helpers.ClampInfinity(iterationDuration));
        var iterationTime = isCurrentTimeEqualOrAboveDuration ? isReversed ? 0 : endTime : isReversed ? iterationDuration - iterationElapsedTime : iterationElapsedTime;
        if (tickable._ease is { } playbackEase)
        {
            iterationTime = iterationDuration * playbackEase(iterationTime / iterationDuration);
            if (double.IsNaN(iterationTime))
                iterationTime = 0;
        }
        var isRunningBackwards = (parent != null ? parent.Backwards : tickableAbsoluteTime < tickablePrevAbsoluteTime) ? !isReversed : isReversed;

        tickable._currentTime = tickableAbsoluteTime;
        tickable._iterationTime = iterationTime;
        tickable.Backwards = isRunningBackwards;
        tickable._progressValue?.Assign(tickable.Progress);

        // What DeltaTime measures from: a child starting another pass comes from that pass's start, not from the end of the last one.
        var deltaStart = tickablePrevTime;
        if (isCurrentTimeAboveZero && !tickable.Began)
        {
            tickable.Began = true;
            tickable._lastTime = double.NaN;
            if (parent != null && (tickableCurrentTime < tickablePrevTime) != parent.Backwards)
                deltaStart = parent.Backwards ? duration : 0;
            if (!muteCallbacks && !(parent != null && (isRunningBackwards || !parent.Began)))
            {
                tickable.OnBegin?.Invoke(tickable);
                if (tickable.MoveCount != moves)
                    return hasRendered;
            }
        }
        else if (tickableAbsoluteTime <= 0)
        {
            tickable.Began = false;
        }

        // Timers with children fire onLoop from Tick instead, after their children have rendered.
        if (!muteCallbacks && !hasChildren && isCurrentTimeAboveZero && !isSetter && tickable._currentIteration != previousIteration)
        {
            tickable.OnLoop?.Invoke(tickable);
            if (tickable.MoveCount != moves)
                return hasRendered;
        }

        if (
            forcedTick ||
            tickMode == TickMode.Auto && (
                // Timeline children render from their offset instead of their delay so the gap left by a truncated sibling is covered on seek.
                time >= (parent != null && tickableDelay > 0 ? 0 : tickableDelay) && time <= tickableEndTime ||
                time <= tickableDelay && tickablePrevTime > tickableDelay ||
                time >= tickableEndTime && tickablePrevTime != duration
            ) ||
            iterationTime >= tickableEndTime && tickablePrevTime != duration ||
            iterationTime <= tickableDelay && tickablePrevTime > 0 && !isCurrentTimeEqualOrAboveDuration ||
            time <= tickablePrevTime && tickablePrevTime == duration && completed ||
            isCurrentTimeEqualOrAboveDuration && !completed && isSetter
        )
        {
            if (isCurrentTimeAboveZero)
            {
                tickable.ComputeDeltaTime(deltaStart);
                // Only a seek renders while the root is paused, and one that goes back is no movement.
                if (tickableCurrentTime < tickablePrevTime && (parent ?? tickable).Paused)
                    tickable._lastTime = double.NaN;
                if (!muteCallbacks)
                {
                    tickable.OnBeforeUpdate?.Invoke(tickable);
                    if (tickable.MoveCount != moves)
                        return hasRendered;
                }
            }

            if (!hasChildren)
            {
                // Time jumped by more than the tick threshold, so this tick is treated as manual and every tween re-renders.
                var forcedRender = forcedTick || (isRunningBackwards ? -deltaTime : deltaTime) >= Globals.TickThreshold;
                // Rounded to the precision of Tween._absoluteStartTime so equal-time boundary checks compare cleanly.
                var absoluteTime = Helpers.Round(tickable._offset + (parent?._offset ?? 0) + tickableDelay + iterationTime, 12);
                // A timeline child past its end clamps absoluteTime there; a later sibling created earlier has already written this frame, so must not be overwritten.
                var playheadTime = parent != null && isCurrentTimeEqualOrAboveDuration ? Helpers.Round(tickable._offset + parent._offset + time, 12) : absoluteTime;

                var tween = tickable._headTween;
                while (tween != null)
                {
                    if (tween._awaitsStart && !internalRender)
                    {
                        if (!HasReached(tickable, tween, iterationTime, isReversed))
                        {
                            tween = tween._next;
                            continue;
                        }
                        Composer.StartProperty(tween);
                    }

                    var tweenComposition = tween._composition;
                    var tweenCurrentTime = tween._currentTime;
                    var tweenChangeDuration = tween._changeDuration;
                    var tweenAbsEndTime = tween._absoluteStartTime + tweenChangeDuration;
                    var tweenNextRep = tween._nextRep;
                    var tweenPrevRep = tween._prevRep;
                    var tweenHasComposition = tweenComposition != Composition.Overlap;
                    // The previous sibling stops writing at its truncated end, so this tween takes over the hold from that point.
                    var tweenPrevRepEndTime = tweenPrevRep != null ? tweenPrevRep._absoluteStartTime + tweenPrevRep._changeDuration : 0;
                    var tweenPrevRepIsCrossParent = tweenPrevRep != null && tweenPrevRep.Parent != tween.Parent;
                    // Same parent keyframes take over at their own start, cross parent siblings at their update start, negative delay siblings at their own start.
                    var tweenNextRepTakeover =
                        tweenNextRep == null || tweenNextRep._isOverridden ? tweenAbsEndTime :
                        tweenNextRep.Parent == tween.Parent ? tweenAbsEndTime + tweenNextRep._delay :
                        tweenNextRep._absoluteStartTime < tweenNextRep._absoluteUpdateStartTime ? tweenNextRep._absoluteStartTime : tweenNextRep._absoluteUpdateStartTime;

                    if ((forcedRender || (
                            // Tail keyframes always re-evaluate the gate, so an earlier keyframe writing past its own range cannot leave the target stale after a backward seek.
                            (tweenCurrentTime != tweenChangeDuration || absoluteTime <= tweenNextRepTakeover ||
                                (tweenPrevRep != null && !tweenPrevRepIsCrossParent && (tweenNextRep == null || tweenNextRep.Parent != tween.Parent))) &&
                            // A cross parent tween re-renders its from value from the previous sibling's truncated end so the handoff gap holds,
                            // and a keyframe re-renders its from revert while the next keyframe time is stale.
                            (tweenCurrentTime != 0 || absoluteTime >= tween._absoluteStartTime ||
                                (tweenPrevRepIsCrossParent && !tween._hasFromValue && !tweenPrevRep!._isOverridden && absoluteTime >= tweenPrevRepEndTime) ||
                                (tweenNextRep != null && !tweenNextRep._isOverridden && tweenNextRep.Parent == tween.Parent && tweenNextRep._currentTime != 0 && iterationTime < tweenNextRep._startTime))
                        )) &&
                        // Non-first keyframes wait until the iteration reaches their own start, so the previous keyframe can handle the from-revert of a backward scrub.
                        (tweenPrevRep == null || tweenPrevRepIsCrossParent || iterationTime >= tween._startTime) &&
                        (!tweenHasComposition || (
                            !tween._isOverridden &&
                            (!tween._isOverlapped || absoluteTime <= tweenAbsEndTime) &&
                            // The next sibling owns the value past its takeover point, the previous one up to its truncated end; explicit from values wait for their own start.
                            (tweenNextRep == null || tweenNextRep._isOverridden || (tweenNextRep.Parent != tween.Parent && tweenNextRep.Id < tween.Id ? playheadTime : absoluteTime) <= tweenNextRepTakeover) &&
                            (tweenPrevRep == null || tweenPrevRep._isOverridden || (!tweenPrevRepIsCrossParent
                                ? absoluteTime >= tweenPrevRepEndTime + tween._delay
                                : absoluteTime >= tween._absoluteStartTime || (!tween._hasFromValue && absoluteTime >= tweenPrevRepEndTime)))
                        )))
                    {
                        tween._currentTime = Helpers.Clamp(iterationTime - tween._startTime, 0, tweenChangeDuration);
                        if (Write(tween, internalRender) && isCurrentTimeAboveZero)
                            hasRendered = true;
                    }
                    else if (tweenCurrentTime != 0 && tweenPrevRep != null && !tweenPrevRepIsCrossParent && iterationTime < tween._startTime)
                    {
                        // The playhead moved before this keyframe's start; the previous keyframe owns the from revert and writes it once.
                        tween._currentTime = 0;
                    }
                    else if (tweenCurrentTime != 0 && tweenPrevRepIsCrossParent && tween._hasFromValue && absoluteTime < tween._absoluteStartTime)
                    {
                        // The previous sibling's timer is past its end and will not render again, so its hold is written back here once.
                        tween._currentTime = 0;
                        if (!tweenPrevRep!._isOverridden && absoluteTime >= tweenPrevRepEndTime)
                        {
                            tweenPrevRep._currentTime = tweenPrevRep._changeDuration;
                            if (Write(tweenPrevRep, internalRender) && isCurrentTimeAboveZero)
                                hasRendered = true;
                        }
                    }

                    tween = tween._next;
                }

                if (!muteCallbacks && hasRendered)
                {
                    tickable._onRender?.Invoke(tickable);
                    if (tickable.MoveCount != moves)
                        return hasRendered;
                }
            }

            if (!muteCallbacks && isCurrentTimeAboveZero)
            {
                tickable.OnUpdate?.Invoke(tickable);
                if (tickable.MoveCount != moves)
                    return hasRendered;
            }
        }

        if (parent != null && isSetter)
        {
            // tickableAbsoluteTime > 0 rather than >= duration avoids floating point misses, see anime issue #1088.
            if (!muteCallbacks && (
                (parent.Began && !isRunningBackwards && tickableAbsoluteTime > 0 && !completed) ||
                (isRunningBackwards && tickableAbsoluteTime <= Constants.MinValue && completed)
            ))
            {
                // First, since the callback may move the timeline (Timeline.Call) and render this child elsewhere.
                tickable.Completed = !isRunningBackwards;
                tickable.OnComplete?.Invoke(tickable);
            }
        }
        else if (isCurrentTimeAboveZero && isCurrentTimeEqualOrAboveDuration)
        {
            if (double.IsPositiveInfinity(iterationCount))
            {
                tickable._startTime += tickable.Duration;
            }
            else
            {
                // Paused tells the engine loop to stop rendering this tickable and drop it from the list on the next tick.
                tickable.Paused = true;
                if (!completed && !hasChildren)
                {
                    tickable.Completed = true;
                    if (!muteCallbacks && !(parent != null && (isRunningBackwards || !parent.Began)))
                    {
                        tickable.OnComplete?.Invoke(tickable);
                        tickable.Resolve();
                    }
                }
            }
        }
        else
        {
            tickable.Completed = false;
        }

        return hasRendered;
    }

    // Judged by the way the root first plays: reversing a timer midway does not change it.
    private static bool HasReached(Timer tickable, Tween tween, double iterationTime, bool isReversed)
    {
        var parent = tickable.Parent;
        if (tickable._holding || parent?._holding == true)
            return false;
        if (parent != null && parent._currentIteration != FirstIteration(parent, IsFlipped(parent)))
            return true;
        var mirrored = IsFlipped(tickable) ^ (parent?._reverse == true);
        if (mirrored ? tickable._currentTime > tickable.Duration : tickable._currentTime < 0)
            return false;
        return tickable._currentIteration != FirstIteration(tickable, mirrored) ||
            (isReversed ^ mirrored ? iterationTime <= tween._startTime + tween._updateDuration : iterationTime >= tween._startTime);
    }

    private static bool IsFlipped(Timer timer) => timer._reversed != timer._reverse;

    // Flipping a finite timer mirrors its playhead across every iteration, an infinite one's only within the current one.
    private static double FirstIteration(Timer timer, bool mirrored) =>
        mirrored && !double.IsPositiveInfinity(timer.IterationCount) ? timer.IterationCount - 1 : 0;

    internal static bool Write(Tween tween, bool internalRender)
    {
        var tweenComposition = tween._composition;
        var tweenTime = tween._currentTime / tween._updateDuration;
        var tweenProgress = tween._ease(tweenTime);
        var tweenModifier = tween._modifier;
        var tweenValueType = tween._valueType;
        var tweenIsNumber = tweenValueType == ValueKind.Number;
        // Only the in-between frames of a string value are rounded; a number target consumes the raw lerp.
        var tweenPrecision = tweenIsNumber || tweenProgress == 0 || tweenProgress == 1 ? -1 : Globals.Precision;

        double number;
        if (tweenIsNumber || tweenValueType == ValueKind.Unit)
        {
            number = tweenModifier(Helpers.Round(Helpers.Lerp(tween._fromNumber, tween._toNumber, tweenProgress), tweenPrecision));
        }
        else if (tweenValueType == ValueKind.Color)
        {
            var ns = tween._numbers;
            var fn = tween._fromNumbers;
            var tn = tween._toNumbers;
            var channelEases = tween._channelEases;
            // RGB channels lerp in pseudo-linear space (square inputs, square-root result) to approximate gamma correct blending.
            // Additive deltas and offset amounts have no meaningful alpha to premultiply by, so they stay on straight alpha.
            var premultiplied = fn[3] != tn[3] && tweenComposition is not (Composition.Additive or Composition.Offset);
            ns[0] = tweenModifier(ColorLerp(fn[0], tn[0], fn[3], tn[3], premultiplied, channelEases == null ? tweenProgress : channelEases[0](tweenTime)));
            ns[1] = tweenModifier(ColorLerp(fn[1], tn[1], fn[3], tn[3], premultiplied, channelEases == null ? tweenProgress : channelEases[1](tweenTime)));
            ns[2] = tweenModifier(ColorLerp(fn[2], tn[2], fn[3], tn[3], premultiplied, channelEases == null ? tweenProgress : channelEases[2](tweenTime)));
            ns[3] = tweenModifier(Helpers.Lerp(fn[3], tn[3], channelEases == null ? tweenProgress : channelEases[3](tweenTime)));
            number = double.NaN;
        }
        else
        {
            tween.ComposeComplexNumbers(tweenProgress, tweenTime, tweenPrecision);
            number = double.NaN;
        }

        tween._number = number;

        if (!internalRender && tweenComposition is not (Composition.Additive or Composition.Offset))
        {
            tween.Accessor.SetValue(tween.Target, number, tween);
            return true;
        }
        if (internalRender)
            tween.HoldChainedValue(number);
        return false;
    }

    /// <summary>The part of an internal, muted <see cref="Tick"/> of <paramref name="timeline"/> that concerns <paramref name="child"/>.</summary>
    public static void RenderChildInternally(Timer timeline, Timer child, double time, TickMode tickMode)
    {
        var childTime = Helpers.Round((time - child._offset) * child._speed, 12);
        if (!timeline.Backwards || childTime <= child._delay + child.Duration)
            Render(child, childTime, true, true, child._fps < timeline._fps ? child.RequestTick(timeline.OwnerEngine.Now) : tickMode);
    }

    public static void Tick(Timer tickable, double time, bool muteCallbacks, bool internalRender, TickMode tickMode)
    {
        var previousIteration = tickable._currentIteration;
        var moves = tickable._moves;
        // A seek pauses the timer before it ticks, and only the engine ticks a playing one unmuted.
        var played = !muteCallbacks && !tickable.Paused;
        Render(tickable, time, muteCallbacks, internalRender, tickMode);
        if (tickable._hasChildren && tickable._moves == moves)
        {
            var isRunningBackwards = tickable.Backwards;
            var childrenTime = internalRender ? time : tickable._iterationTime;
            var childrenTickTime = tickable.OwnerEngine.Now;

            var childrenHaveRendered = false;
            var childrenHaveCompleted = true;

            // A timeline that looped forward must trigger the callbacks its children skipped.
            if (!internalRender && tickable._currentIteration != previousIteration && tickable.Duration > Constants.MinValue)
            {
                var iterationDuration = tickable.IterationDuration;
                // Last first and before any child renders the new iteration, as a seek back would reach them.
                if (!isRunningBackwards)
                    Helpers.ForEachChildren(tickable, static child => child._onPlayhead?.Invoke(double.NegativeInfinity, false), true);
                var child = tickable._head;
                tickable._nextChildIsPrev = false;
                while (child != null)
                {
                    tickable._nextChild = child._next;
                    if (!isRunningBackwards)
                    {
                        if (!child.Completed && !child.Backwards && child._currentTime < child.IterationDuration)
                        {
                            Render(child, iterationDuration, muteCallbacks, true, TickMode.Force);
                            if (tickable._moves != moves)
                                return;
                        }
                        child.Began = false;
                        child.Completed = false;
                    }
                    else
                    {
                        var childDuration = child.Duration;
                        var childStartTime = child._offset + child._delay;
                        var childEndTime = childStartTime + childDuration;
                        if (!muteCallbacks && childDuration <= Constants.MinValue && (childStartTime == 0 || childEndTime == iterationDuration))
                        {
                            child.OnComplete?.Invoke(child);
                            if (tickable._moves != moves)
                                return;
                        }
                    }
                    child = tickable._nextChild;
                }
                if (!muteCallbacks)
                {
                    tickable.OnLoop?.Invoke(tickable);
                    if (tickable._moves != moves)
                        return;
                }
            }

            var activeChild = isRunningBackwards ? tickable._tail : tickable._head;
            tickable._nextChildIsPrev = isRunningBackwards;
            while (activeChild != null)
            {
                tickable._nextChild = isRunningBackwards ? activeChild._prev : activeChild._next;
                // Rounding is needed when using seconds.
                var childTime = Helpers.Round((childrenTime - activeChild._offset) * activeChild._speed, 12);
                if (!internalRender)
                    activeChild._onPlayhead?.Invoke(childTime, played);
                // Past-end siblings are skipped on backward iteration so their end values do not overwrite the active sibling's write.
                if (!(isRunningBackwards && childTime > activeChild._delay + activeChild.Duration))
                {
                    var childTickMode = activeChild._fps < tickable._fps ? activeChild.RequestTick(childrenTickTime) : tickMode;
                    // Only Init and Reset force a timeline, and neither writes a deferred child.
                    var childInternalRender = internalRender || (activeChild._deferred && tickMode == TickMode.Force);
                    childrenHaveRendered |= Render(activeChild, childTime, muteCallbacks, childInternalRender, childTickMode);
                    if (tickable._moves != moves)
                        return;
                    if (!activeChild.Completed && childrenHaveCompleted)
                        childrenHaveCompleted = false;
                }
                activeChild = tickable._nextChild;
            }

            // Renders on a timeline are triggered by its children, so this follows the child loop.
            if (!muteCallbacks && childrenHaveRendered)
            {
                tickable._onRender?.Invoke(tickable);
                if (tickable._moves != moves)
                    return;
            }

            if ((childrenHaveCompleted || isRunningBackwards) && tickable._currentTime >= tickable.Duration)
            {
                tickable.Paused = true;
                if (!tickable.Completed)
                {
                    tickable.Completed = true;
                    if (!muteCallbacks)
                    {
                        tickable.OnComplete?.Invoke(tickable);
                        tickable.Resolve();
                    }
                }
            }
        }
    }

    /// <summary>
    /// A color channel at <paramref name="progress"/>, premultiplied by the channel's own alpha as CSS Color 4 does. A frame whose
    /// alpha eases to zero or below has nothing to divide by and falls back to the straight blend.
    /// </summary>
    internal static double ColorLerp(double from, double to, double fromAlpha, double toAlpha, bool premultiplied, double progress)
    {
        if (!premultiplied)
            return SquaredLerp(from, to, progress);
        if (progress == 0)
            return from;
        if (progress == 1)
            return to;
        var alpha = Helpers.Lerp(fromAlpha, toAlpha, progress);
        if (alpha <= 0)
            return SquaredLerp(from, to, progress);
        return Math.Sqrt(Math.Max(0, Helpers.Lerp(fromAlpha * from * from, toAlpha * to * to, progress) / alpha));
    }

    // An additive delta or sum keeps its sign. Between ends that are not negative, a sum an overshooting ease pushed below zero is clamped.
    private static double SquaredLerp(double from, double to, double progress)
    {
        var square = from * Math.Abs(from) * (1 - progress) + to * Math.Abs(to) * progress;
        return square < 0 && (from < 0 || to < 0) ? -Math.Sqrt(-square) : Math.Sqrt(Math.Max(0, square));
    }
}
