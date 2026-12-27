# Composition fixes

## Why

A code review of 0.7.0 found animations that end up at the wrong value without any error. Each bug below was reproduced with a probe against the current build, and each fix was tried on a copy of the sources. With all of them in, the core and bridge suites failed only one test, which asserts the wrong color sum (task 2), besides those that need the repository around them.

- **An `Offset` shake does nothing.** `Composition.Offset` with `Eases.Wiggle` never moves the property, and with `Additive` it jumps to the to value and stays there. Any ease that ends at 0 does the same (`SlowMo` in yoyo mode).
- **An additive color can go the wrong way.** `rgba(10,200,10,1)` animated additively to `rgba(200,10,10,1)` passes through a red channel of 358.
- **An `Additive` animatable goes to the wrong place.** At 50, `Set("X", 100)` ends at 150. Set to 300 on its way from 150 to 200, it ends at 500. If a shake is still playing when it arrives, it drops back to where it started.
- **A delayed animation survives a newer one.** A tooltip shown with `Delay = 500` and hidden 100 ms later shows anyway, 400 ms after it was hidden.
- **`Presto.Remove` leaves things broken.** An animation it emptied never completes once restarted, and a looping timeline plays extra loops and stops short of its end value.

## What

**Fixes**
1. The base of an additive group is written as it is. The first tween's ease and modifier act on that tween alone, and its spring raises `OnComplete` once, when it settles, instead of on every frame from the first.
2. A color channel in an `Additive` or `Offset` tween keeps the sign of its delta, so a rising channel rises.
3. An animatable property with `Composition.Additive` goes to the value it is set to, from where it stands, however often and whenever it is set. Other additive tweens stay on top of it. `Get`, `GetChannels` and `ValueOf` read the property's value rather than the tween's delta.
4. An idle `Additive` animatable leaves its property alone, as a `Replace` one does. Today it holds the property at its starting value and overwrites any other animation of it.
5. A new root animation takes the property from every animation of it that starts later, whether or not one starts earlier. A root animation left with nothing to do is canceled.
6. An animation emptied by an engine-wide `Remove` plays out and completes when it is restarted. A looping timeline keeps its rhythm and loop count when `Remove` takes children out of it.

**What does not change**
- The order in which children are added to a timeline: one added at an earlier position still leaves the later ones alone.
- `ImmediateRender` false: a waiting animation is still not overridden by a newer one (CORE-COMPOSITION-046).
- A paused additive animation on a live target stays in the additive pass (the decision "Additive entries are parked by the detach tracker, not on every pause").
- `Remove` still leaves a timeline's `Duration` as it was (CORE-TIMELINE-034).

## Decisions

**The lookup tween has no ease, channel eases or modifier.**
- It gets `Eases.None`, no channel eases and the identity modifier when it is made. It keeps the first tween's `TextModifier`.
- Reason: the lookup writes a finished sum. It is a clone of the first tween, so it eased that sum again at progress 1, which gives the base when the ease ends at 0, and ran the modifier a second time.
- Reason for keeping the `TextModifier`: the lookup is the only tween that writes, so it is the one that formats the string.
- Rejected: clearing the `TextModifier` too, which would write a bare number to a formatted text property.

**An additive tween's `Modifier` acts on what the tween adds.**
- For an `Offset` that is its amount, for an `Additive` its remaining delta. The sum is not modified.
- Reason: a group has several tweens and one sum, so a modifier on the sum would depend on which tween came first, as it does today.
- Consequence: `Math.Round` on an amount no longer snaps a base that is itself fractional, and a clamp on an `Additive` tween clamps its delta. Both go in the spec's edge cases.
- Rejected: applying an `Additive` tween's modifier to its to value plus its delta. It matches `Replace` for a lone tween, but the property jumps when the tween leaves a group that lives on.

**Color deltas blend on signed squares.**
- `SquaredLerp` squares a channel with its sign and takes the signed root.
- Reason: squaring a negative delta loses its sign, so the channel was added where it should have been taken away. Positive ends blend exactly as before.
- Rejected: a linear blend for deltas, which changes every additive color animation that works today.

**An additive animatable recomposes on every retarget.**
- `Set` and `Fling` first find where the property stands: the group's base plus the tween's own delta, or the target's value when the group is gone. They then add the delta to the base, take the tween out of the group, and leave it canceled with its from at that value, so `Reset` composes it again as it does any revived animation.
- Reason: a retarget wrote plain values onto a tween that composition had already turned into a delta. Going through the existing revive leaves one place that makes deltas.
- The property is created canceled, like a `Replace` one. This replaces the sentence in "An idle animatable owns nothing" that has an `Additive` property compose at creation. Its reason, that retargets are sums over that base, is the bug.
- Rejected: throwing for `Additive` as for `Offset`. An additive animatable is the only way to layer a shake on something that follows a value.

**`Get` reads the base plus the animatable's own delta.**
- Reason: it is where the animatable has moved the property, without a shake another animation adds, so a follower chained off it does not shake as well.
- Rejected: the composed sum, which changes with whatever else is playing.

**A new root animation overrides every later sibling.**
- Reason: "Unset composition replaces" says the latest call wins, and CORE-COMPOSITION-003 already overrides later siblings when one happens to start before the new tween. Without one, the delayed animation fired later from the from value it read at creation, jumping there first.
- Code that creates the later step of a sequence first, as two separate `Animate` calls on one property, loses that step. A timeline expresses such a sequence in any order.
- A timeline's child keeps today's rule, because children may be added in any order.
- Rejected: overriding in timelines too; leaving it to the caller to cancel the delayed animation.

**An animation emptied by an override is canceled.**
- When the override leaves every tween of a root animation overlapped, it is canceled as CORE-COMPOSITION-008 does, which fires `OnPause` and not `OnComplete`.
- Reason: otherwise a tooltip that never showed still reports that it completed.

**A looping timeline keeps its `IterationDuration` through `Remove`.**
- Reason: "`Timeline.Remove` keeps `Duration`" was decided for a timeline that plays once. With loops, a shorter iteration inside the same duration means more iterations: a 4 × 500 ms timeline cut to 200 ms wrapped nine times and stopped at 81 of 100.
- Rejected: shrinking `Duration` as well, which moves the playhead of a running loop into another iteration.

## Spec changes

**CORE-COMPOSITION** (`composition.md`)
- Add: "The additive pass shall write a group's sum as it is: the ease and `Modifier` of an additive tween shall apply to that tween's own delta or amount only, and the first tween's `TextModifier` shall format the sum."
- Add: "When a tween of a root animation is composed, every non-overridden sibling starting after it shall be overridden, whether or not a sibling starts before or with it, and a root animation left with only overlapped tweens shall be canceled as CORE-COMPOSITION-008 describes."
- Change 003: limit "following one that starts before or with it" to the tweens of a timeline's children.
- Change 025: "An `Additive` or `Offset` color tween shall interpolate with straight alpha, each channel keeping the sign of its delta."
- Change the edge case "A tween inserted before every registered sibling overrides none of them": it holds for a timeline's children only.
- Decisions: add the lookup, modifier, signed color and later-sibling decisions above.

**CORE-ANIMATABLE** (`animatable.md`)
- Change 064 and 065: they cover `Additive` as well as `Replace` properties.
- Change 012: "`Get` shall return the first tween's current number passed through the property's modifier or, for an `Additive` property, the group's base plus the tween's own delta, and the target's value while the property is idle and in no group." `GetChannels` reads the same way.
- Change 016: `ValueOf` is assigned on every tick of the property's animation, an `Additive` one included.
- Add: "When an `Additive` property is retargeted, it shall ease from where it stands to the new value, other additive tweens of the property staying on top, whether it is idle, mid-flight or completed."
- Decisions: rewrite "An idle animatable owns nothing"; add the recompose and `Get` decisions.

**CORE-PRESTO** (`presto.md`)
- Add: "When an animation emptied by `Remove` is restarted, it shall play its duration and complete."
- Change 031: a timeline that repeats keeps its `IterationDuration`.

**CORE-TIMELINE** (`timeline.md`)
- Change 034 and the decision "`Timeline.Remove` keeps `Duration`": while its `IterationCount` is above 1, a timeline keeps both durations.

## Tasks

Tasks 1, 4 and 5 all edit `Composer.cs`, and task 3 calls into it, so they run in this order. Task 2 is independent.

1. **Lookup tween** (`Core/Composer.cs`, `ComposeAdditiveTween`).
   - `CompositionTests.AnOffsetWithAnEaseThatEndsAtZeroMovesAndReturns`: `Wiggle` and yoyo `SlowMo`, for `Offset` and `Additive`.
   - `CompositionTests.AnAdditiveTweensModifierAppliesOnceToItsOwnDelta`, for both modes.
   - `CompositionTests.AnAdditiveSpringCompletesOnceWhenItSettles`.
   - `CompositionTests.ATextModifierFormatsTheAdditiveSum`.
2. **Signed color deltas** (`Core/Renderer.cs`, `SquaredLerp`).
   - `PremultipliedColorTests.ARisingAdditiveChannelStaysBetweenItsEnds`, `PremultipliedColorTests.ANegativeOffsetAmountDarkens`, and an `Offset` that goes up and returns to 0.
   - Fix the `Straight` helper those tests use: `AdditiveColorTweensKeepTheStraightBlend` expects a positive number from a negative delta.
   - Check `Animatable.ThrowChannel`, which measures a color channel's velocity on unsigned squares, and give it the same sign rule.
3. **Additive animatable** (`Animatable.cs`, with a helper in `Core/Composer.cs`).
   - `AnimatablesTests.AnAdditivePropertyEasesToEachValueItIsSetTo`: from a start other than 0; idle, mid-flight and after completing; numbers, colors, `Fling` and `PreserveVelocity`.
   - `AnimatablesTests.AnAdditivePropertyKeepsAnOffsetOnTop`: the offset outlives the retarget, which rests at its value.
   - `AnimatablesTests.AnIdleAdditiveAnimatableLeavesItsPropertyAlone`.
   - `AnimatablesTests.GetAndValueOfReadAnAdditivePropertysValue`.
4. **Later siblings** (`Core/Composer.cs`, `PreviousSibling`; `Animation.cs`).
   - `CompositionTests.ANewRootAnimationOverridesADelayedOne`: with and without an earlier sibling, and with delayed keyframes. The delayed animation is canceled and never fires `OnComplete`.
   - `CompositionTests.ADelayedAnimationWithAnotherPropertyKeepsIt`.
   - `TimelineCompositionTests.AChildAddedBeforeALaterOneLeavesItAlone`.
   - Take the next sibling before canceling, as `Cancel` unlinks the current one.
5. **Remove** (`Core/Composer.cs`, `RemoveTargetsFromRenderable`).
   - Clear `_running` where the child is unlinked. `UtilsTargetsTests.AnAnimationEmptiedByRemoveCompletesWhenRestarted`.
   - `UtilsTargetsTests.ALoopingTimelineKeepsItsLoopsAfterRemove`: the loop count, the duration and the final value.
6. **Changelog and samples.**
   - CHANGELOG entries. Name the takeover of delayed animations as a behavior change.
   - On Desktop, watch Lantern lake, the Title sequence and the Interruption page, which use `Offset` and `Additive`.

## Open questions

None.
