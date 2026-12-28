---
id: CORE-COMPOSITION
title: Composition and additive animation
package: MonacoLabs.Presto
namespaces:
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto/Composition.cs
  - MonacoLabs.Presto/Core/Composer.cs
  - MonacoLabs.Presto/Core/Additive.cs
  - MonacoLabs.Presto/Core/TweenList.cs
  - MonacoLabs.Presto/Core/TweenSiblings.cs
  - MonacoLabs.Presto/Core/TweenLink.cs
  - MonacoLabs.Presto/Core/ThrownSpring.cs
  - MonacoLabs.Presto/Core/Renderer.cs
  - MonacoLabs.Presto/Animation.cs
  - MonacoLabs.Presto/Timer.cs
  - MonacoLabs.Presto/Presto.cs
types:
  - Composition
tests:
  - CompositionTests
  - TweenListIntegrityTests
  - TweensTests
  - TimelineCompositionTests
  - UtilsTargetsTests
  - EnginesTests
  - AllocationTests
  - ImmediateRenderTests
  - PremultipliedColorTests
  - SpringMomentumTests
upstream:
  - src/animation/composition.js
  - src/animation/additive.js
  - tests/suites/tweens.test.js
  - tests/suites/timelines.test.js
depends:
  - CORE-ANIMATION
  - CORE-TIMER
  - CORE-ENGINE
  - CORE-TARGETS
  - CORE-SPRING
---

# Composition and additive animation

## Purpose

Composition decides what happens when a new tween animates a target property that other tweens already animate. `Replace`, the default, truncates or overrides the earlier tweens and cancels animations left with nothing to do; `Overlap` leaves them alone; `Additive` adds the new tween's motion on top through the engine's additive pass; `Offset` joins the same additive group with values that are amounts added to wherever the property is. This spec also covers the tween sibling lists composition walks, their integrity guarantees, and `Presto.Remove`, which takes targets out of composition. CORE-ANIMATION builds the tweens; CORE-TIMELINE adds the timeline-specific rules.

## Requirements

### Sibling registry

- **CORE-COMPOSITION-001** — Every tween whose composition is not `Overlap`, except one of a root animation still waiting under `ImmediateRender` false (CORE-COMPOSITION-046), shall be registered in its owner engine's replace sibling list for its target and canonical property, keyed weakly by target, so tweens on different engines never compose.
  - Tests: `CompositionTests.ReplacedTweensAreSortedByAbsoluteStartTime`, `EnginesTests.ReplaceTweensDoNotComposeAcrossEngines`
- **CORE-COMPOSITION-002** — The replace siblings shall be kept sorted by absolute start time, an inserted tween going before any overridden tail siblings.
  - Tests: `CompositionTests.ReplacedTweensAreSortedByAbsoluteStartTime`, `CompositionTests.OverriddenTweensAreSkippedWhenInsertingASibling`
- **CORE-COMPOSITION-003** — When a tween is built with a composition other than `Overlap`, every non-overridden registered sibling starting at or after its absolute start and following one that starts before or with it shall be overridden, and the new tween shall chain its implicit from value off the latest non-overridden sibling before it. When no sibling starts before the tween, the first one with the same start is that previous sibling, which this rule does not override. CORE-COMPOSITION-061 adds the siblings a root animation overrides, and its own keyframes are never among them.
  - Tests: `TimelineCompositionTests.CorrectTweenOverridingWhenAddingAnAnimationBeforeMultipleKeyframeStartTimeOnTheSameProperty`, `TimelineCompositionTests.AnImplicitFromChainsFromTheLatestLiveSiblingSkippingAnOverriddenMidChainKeyframe`, `TimelineCompositionTests.AChildAddedBeforeALaterOneLeavesItAlone`
- **CORE-COMPOSITION-061** — When a tween of a root animation first composes, as the animation is built or, under `ImmediateRender` false, at its first start, every non-overridden sibling of another animation starting after it shall be overridden, whether or not a sibling starts before or with it, and a root animation left with only overlapped tweens shall be canceled as CORE-COMPOSITION-008 describes, a timeline as CORE-COMPOSITION-010 does. Composing again (CORE-COMPOSITION-016) shall override no later sibling.
  - Tests: `CompositionTests.ANewRootAnimationOverridesADelayedOne`, `CompositionTests.ADelayedAnimationWithAnotherPropertyKeepsIt`, `CompositionTests.ANewRootAnimationCancelsATimelineOnlyOnceAllItsLaterChildrenAreOverridden`, `CompositionTests.AnAnimationNeverOverridesItsOwnKeyframes`, `CompositionTests.ARevivedAnimationLeavesANewerDelayedOneAlone`, `ImmediateRenderTests.TheFirstStartOverridesALaterAnimationAndARestartDoesNot`
- **CORE-COMPOSITION-004** — An overridden tween shall no longer render, and its `IsOverridden` and `IsOverlapped` shall read true.
  - Tests: `IntrospectionTests.IsOverriddenFlipsWhenANewerAnimationTakesTheProperty`, `CompositionTests.OverlappedSiblingIsOverriddenWhenTruncatedToNothing`

### Replace

- **CORE-COMPOSITION-005** — When a `Replace` tween starts before its previous sibling ends, the sibling shall be truncated to end where the new tween's update starts and marked overlapped.
  - Tests: `CompositionTests.OverlappedSiblingIsTruncatedToTheNewTweenStart`, `AnimationsTests.CanceledTweenShouldUpdate`
- **CORE-COMPOSITION-006** — When the truncation leaves the sibling shorter than `Constants.MinValue`, the sibling shall be overridden.
  - Tests: `CompositionTests.OverlappedSiblingIsOverriddenWhenTruncatedToNothing`
- **CORE-COMPOSITION-007** — When the previous sibling belongs to another animation instance (regardless of whether both share a `Timer.Id`) with more than one iteration still running at the new tween's start, that sibling and every earlier sibling of the same animation instance shall be overridden.
  - Tests: `CompositionTests.LoopedPreviousAnimationIsOverriddenWithItsKeyframeChain`, `CompositionTests.DistinctAnimationsWithSameIdOverrideLoopedSiblings`, `TweensTests.ProperlyOverrideLoopedTween`
- **CORE-COMPOSITION-008** — When every tween of the previous sibling's top-level animation is overlapped, that animation shall be canceled, which pauses it and fires `OnPause`.
  - Tests: `CompositionTests.PreviousAnimationIsCanceledOnlyOnceAllItsTweensAreOverlapped`, `CallbacksTests.OnPauseOnAnimationTweenOverride`
- **CORE-COMPOSITION-070** — When a `Replace` tween of a root animation first composes, every sibling of a playing animation whose playhead has yet to pass the takeover shall be overridden, and its animation canceled as CORE-COMPOSITION-008 and -010 describe, even where the absolute times say it has ended: one slowed by its own `Speed` or the engine's, paused for a while, seeked back, playing backwards, or with iterations to come, its own or its timeline's. The new tween shall start from the value the property has, and the older animation shall not write the property again.
  - Tests: `CompositionTests.AnAnimationBehindItsAbsoluteTimesGivesWayWhole`, `CompositionTests.ATimelinePlayingBackwardsGivesWayWithTheChildrenItHasCompleted`, `CompositionTests.ALoopingTimelineGivesAReplacedPropertyUpForTheIterationsToCome`, `CompositionTests.ALoopingTimelineIsCanceledOnceEveryChildIsReplaced`, `CompositionTests.AnAnimationBehindItsAbsoluteTimesPlaysOnUntilAWaitingOneStarts`
- **CORE-COMPOSITION-009** — While an animation still has a tween that is not overlapped, a newer animation shall not cancel it.
  - Tests: `TweensTests.DoNotPauseAnimationWithPartiallyOverriddenTweens`, `CompositionTests.PreviousAnimationIsCanceledOnlyOnceAllItsTweensAreOverlapped`
- **CORE-COMPOSITION-010** — When the previous animation is a timeline child, its timeline shall be canceled only once every child of it is fully overlapped.
  - Tests: `TweensTests.ProperlyOverrideTimelineTweens`, `TweensTests.DoNotPauseTimelineWithPartiallyOverriddenTweens`, `CallbacksTests.OnPauseOnTimelineTweenOverride`
- **CORE-COMPOSITION-011** — When the new and previous tweens belong to children of the same timeline, composition shall not cancel either animation or the timeline.
  - Tests: `TweensTests.DoNotPauseTimelineWithPartiallyOverriddenTweens`, `TimelineCompositionTests.CorrectTweenCompositionWithMultipleTimelines`
- **CORE-COMPOSITION-012** — While replace siblings overlap, each shall write only within its own window: up to its truncated end, and a following sibling from its takeover point, so seeking forwards or backwards across siblings writes the value of the one active at that time.
  - Tests: `TimelineCompositionTests.BackwardSeekWritesTheActiveChildValueNotTheStaleToValueOfAnEarlierPastEndSibling`, `TimelineCompositionTests.SeekIntoTheGapBetweenATruncatedChildAndADelayedChildWritesTheHoldValue`, `TimelineCompositionTests.BackwardSeekBeforeANegativeDelaySiblingStartRestoresThePreviousChildEndValue`, `TimelineCompositionTests.BackwardSeekReEnteringAnEarlierChildRangeKeepsTheActiveChildValue`, `TimelineCompositionTests.APastEndChildWhoseDelayExceedsItsDurationMustNotOverwriteALaterSiblingOnAForwardSeek`
- **CORE-COMPOSITION-039** — When a timeline child past its end renders after a later replace sibling of another child created before it, it shall not write once the timeline's playhead is past that sibling's takeover point, so a forward jump lands on the same values whatever path led there.
  - Tests: `TimelineCompositionTests.AForwardJumpPastALaterAddedSetAtZeroEndsOnTheLaterFade`
- **CORE-COMPOSITION-038** — When the playhead moves back out of a tween with an explicit from value into the gap after a previous sibling of another child, that sibling's value at its truncated end shall be written once, so the gap shows the same value backwards as forwards.
  - Tests: `TimelineCompositionTests.BackwardSeekOutOfAnExplicitFromChildIntoTheGapWritesThePreviousChildHold`, `TimelineCompositionTests.PlayingBackwardOutOfAFadeIntoTheGapWritesALaterAddedSetAtZero`
- **CORE-COMPOSITION-013** — When looping or alternating timelines with replace siblings are rendered, each iteration shall start from the correct initial value and an earlier tween shall not render over a later one.
  - Tests: `TimelineCompositionTests.CorrectInitialTweenValueOnLoop`, `TimelineCompositionTests.PreviousTweenBeforeLastShouldNotRenderOnLoop`, `TimelineCompositionTests.AlternateDirectionTimelineChildrenShouldCorrectlyRenderOnSeekAfterTheAnimationEnd`, `TimelineCompositionTests.AlternateDirectionTimelineChildrenShouldCorrectlyRenderOnSeekMidway`, `TimelineCompositionTests.CorrectTweenPlaybackWithMultipleTimelines`
- **CORE-COMPOSITION-036** — When the new and previous tweens belong to children of the same timeline, the previous tween shall still be truncated or overridden as CORE-COMPOSITION-005 to -007 describe; only the cancel is skipped.
  - Tests: `TimelineCompositionTests.SeekIntoTheGapBetweenATruncatedChildAndADelayedChildWritesTheHoldValue`
- **CORE-COMPOSITION-037** — When CORE-COMPOSITION-007 overrides every tween of a looping animation, that animation shall be canceled as CORE-COMPOSITION-008 describes, so it stops without completing.
  - Tests: `TweensTests.ProperlyOverrideLoopedTween`

- **CORE-COMPOSITION-046** — While a root animation's `ImmediateRender` is false, its tweens shall be registered and composed as CORE-COMPOSITION-001 to -008, -020, -021, -028, -061 and -070 describe only when their property is reached (CORE-ANIMATION-067), so an earlier animation of that property, a looping one included, plays on until then; `Reset` shall take them out of their sibling lists until they are reached again.
  - Tests: `ImmediateRenderTests.AnEarlierAnimationKeepsPlayingUntilTheTweenStartsAndIsThenCanceled`, `ImmediateRenderTests.AnEarlierAnimationWithAnotherPropertyGivesUpOnlyTheSharedOneAndByDefaultAtCreation`, `ImmediateRenderTests.ALoopingAnimationKeepsLoopingUntilTheTweenStarts`, `ImmediateRenderTests.RestartingHoldsOffTheTakeoverUntilTheDelayEndsAgain`, `ImmediateRenderTests.ANewerAnimationDoesNotOverrideAWaitingOne`
- **CORE-COMPOSITION-047** — When a `Replace` animation with a delay is created while `ImmediateRender` is true, it shall truncate an earlier animation of the property at once, canceling a fully overlapped one, and the property shall hold its value through the delay.
  - Tests: `ImmediateRenderTests.ByDefaultAnEarlierAnimationIsCanceledWhenTheDelayedOneIsCreated`, `ImmediateRenderTests.AnEarlierAnimationWithAnotherPropertyGivesUpOnlyTheSharedOneAndByDefaultAtCreation`

### Momentum

- **CORE-COMPOSITION-062** — While `PreserveVelocity` is on (CORE-ANIMATION-080), a tween eased by a `Spring`, its own or its animation's, shall start at the speed its property has on screen when it composes by `Replace`, has no delay, is its property's first keyframe in a root animation, and takes over a tween that is moving: one whose animation has begun, has not ended and is not paused, nor is its root timeline, and whose playhead is inside that tween. The ease of the tween taken over shall not matter.
  - Tests: `SpringMomentumTests.ASpringStartsAtTheSpeedOfTheSpringItReplaces`, `SpringMomentumTests.ATweenThatIsNotASpringHandsItsSpeedOver`, `SpringMomentumTests.ATweensOwnSpringKeepsTheSpeed`, `SpringMomentumTests.ATimelinesChildHandsOverItsSpeedAtTheRateOfTheTimeline`
- **CORE-COMPOSITION-063** — A tween that fails any condition of CORE-COMPOSITION-062 shall start from rest, with the ease and duration it has while `PreserveVelocity` is off, and so shall one of an animation that is reversed, has a `PlaybackEase` or has `ImmediateRender` false.
  - Tests: `SpringMomentumTests.ADelayedSpringStartsFromRest`, `SpringMomentumTests.ASpringStartsFromRestWhenTheOldTweenDoesNotMove`, `SpringMomentumTests.OnlyAReplaceKeepsTheSpeed`, `SpringMomentumTests.ALaterKeyframeStartsWhereTheThrownSpringEndsAndFromRest`, `SpringMomentumTests.ATimelinesChildStartsFromRest`, `SpringMomentumTests.WithoutImmediateRenderASpringStartsFromRest`, `SpringMomentumTests.WithAPlaybackEaseOrReversedASpringStartsFromRest`, `SpringMomentumTests.AnEaseThatIsNotASpringIsLeftAlone`
- **CORE-COMPOSITION-064** — The speed shall be that of the value as written: with the `Modifier` of the tween taken over, and with the direction, playback rate and `PlaybackEase` of its animation and of the timeline around it. The new animation's own playback rate shall not change it, and a speed in another unit shall be converted as the from value is (CORE-ANIMATION-025).
  - Tests: `SpringMomentumTests.AnAnimationPlayingBackwardsHandsOverItsSpeedOnScreen`, `SpringMomentumTests.AnOddAlternatingIterationHandsOverItsBackwardSpeed`, `SpringMomentumTests.AnAnimationWithKeyframesHandsOverTheSpeedOfTheOneItPlays`, `SpringMomentumTests.ThePlaybackEaseOfTheOldAnimationCounts`, `SpringMomentumTests.TheModifierOfTheOldTweenCounts`, `SpringMomentumTests.AModifierThatRoundsHandsOverAboutTheUnroundedSpeed`, `SpringMomentumTests.TheNewAnimationsOwnRateDoesNotChangeTheSpeedOnScreen`, `SpringMomentumTests.ASpeedInAnotherUnitIsConvertedAsTheValueIs`, `SpringMomentumTests.SpeedIsKeptInSeconds`
- **CORE-COMPOSITION-065** — Each channel of a color or complex value shall keep its own speed.
  - Tests: `SpringMomentumTests.EachChannelOfAComplexValueKeepsItsSpeed`, `SpringMomentumTests.EachChannelOfAColorKeepsItsSpeed`, `SpringMomentumTests.AColorFadingToNothingStillLandsOnItsEnd`
- **CORE-COMPOSITION-066** — When the value or a channel is too near its end for the spring to reach the speed, its start shall be moved away from the end by a ten-thousandth of the speed per second, so a retarget to the current value still moves.
  - Tests: `SpringMomentumTests.ARetargetToTheCurrentValueStillMoves`, `SpringMomentumTests.AChannelAlreadyAtItsEndStillMoves`
- **CORE-COMPOSITION-067** — A tween that keeps its speed shall last as long as the thrown spring settles, the longest channel's one, and the animation's duration, `Then` and later keyframes shall follow from it. Where the tween would play its spring faster or slower than it settles (its share of an animation's spring split between keyframes, or a `Duration` of its own), the thrown spring shall play at the same pace.
  - Tests: `SpringMomentumTests.TheDurationIsThatOfTheThrownSpringAndThenCompletesWithIt`, `SpringMomentumTests.ALaterKeyframeStartsWhereTheThrownSpringEndsAndFromRest`, `SpringMomentumTests.AKeyframesShareOfTheAnimationsSpringKeepsTheSpeed`
- **CORE-COMPOSITION-068** — Neither a thrown spring nor reading the speed of the tween it takes over shall raise a spring's `OnComplete`.
  - Tests: `SpringMomentumTests.TheOriginalSpringsOnCompleteIsNotRaisedByTheCopy`, `SpringMomentumTests.ASpringThatIsTakenOverDoesNotRaiseItsOnCompleteWhenItsSpeedIsRead`
- **CORE-COMPOSITION-069** — When a host names the moving tween each property takes over, for a target that has no siblings of its own, the speed shall come from that tween whether or not its animation is paused, and the animation shall neither complete the caller's springs nor become their `Parent`.
  - Tests: `SpringMomentumTests.AnAnimationOfAnotherTargetTakesOverTheTweenItIsGiven`, `SpringMomentumTests.AnAnimationThatIsGivenTheTweensItTakesOverLeavesTheCallersSpringAlone`

### Lifecycle of siblings

- **CORE-COMPOSITION-014** — Pausing an animation shall leave its tweens in their sibling lists.
  - Tests: `TweensTests.DoNotRemoveTweenSiblingsOnAnimationPause`
- **CORE-COMPOSITION-015** — When an animation completes and the engine releases it, or it is canceled, completed or reverted, its tweens shall leave their sibling lists.
  - Tests: `TweensTests.RemoveTweenSiblingsOnAnimationComplete`, `CompositionTests.CancelRemovesTweenSiblingsAndSeekReAddsThem`
- **CORE-COMPOSITION-016** — When a canceled animation is reset, restarted, seeked or, short of its end, resumed, its tweens shall be composed into their sibling lists again.
  - Tests: `TweensTests.ReAddTweenSiblingsOnRestartAfterAnimationCompletes`, `CompositionTests.CancelRemovesTweenSiblingsAndSeekReAddsThem`, `CompositionTests.AResumedAnimationGivesWayToANewerReplace`
- **CORE-COMPOSITION-017** — When an already canceled animation is canceled, completed or reverted again, composition shall be left alone.
  - Tests: `TweenListIntegrityTests.CancelingAnAdditiveAnimationTwiceKeepsTheListsIntactForTheNextOne`, `TweenListIntegrityTests.CancelingACompletedAdditiveAnimationKeepsTheListsIntact`

### Overlap

- **CORE-COMPOSITION-018** — A `Overlap` tween shall not be registered, override nothing, never be overridden, and never cancel another animation, so tweens on the same property each write in turn.
  - Tests: `TweensTests.DoNotOverrideTweensWithCompositionOverlap`
- **CORE-COMPOSITION-019** — `Presto.Set` and animations of 1000 targets or more shall default to `Overlap` when `Composition` is unset.
  - Tests: `CompositionTests.SetAndAnimationsOfAThousandTargetsDefaultToOverlap`
- **CORE-COMPOSITION-045** — The `Overlap` keyframes of one property shall take turns as `Replace` ones do: a later keyframe writes only from its own start, and the one before it holds its end value until then, forwards and backwards.
  - Tests: `CompositionTests.AKeyframeWaitsForItsOwnStartHoweverManyTargetsThereAre`, `CompositionTests.SeekingBackIntoTheGapBeforeADelayedOverlapKeyframeHoldsTheEarlierOne`

### Additive

- **CORE-COMPOSITION-020** — When the first `Additive` tween on a target property is built, the owner engine's additive state shall create one lookup tween for it, owned by the engine's additive animation, which is never scheduled on the engine.
  - Tests: `CompositionTests.AdditiveTweensShareOneLookupTweenPerProperty`
- **CORE-COMPOSITION-021** — Each `Additive` tween shall run from the lookup's previous base minus its own to value, to 0, and make its to value the lookup's new base.
  - Tests: `CompositionTests.AdditiveTweensShareOneLookupTweenPerProperty`
- **CORE-COMPOSITION-022** — On every engine update, after the timers have ticked, the additive pass shall write each lookup's base plus the current deltas of all its additive tweens, channel by channel for color and complex values.
  - Tests: `CompositionTests.AdditiveUpdateSumsTheAdditiveTweensIntoTheLookupTween`, `TweensTests.ProperlySumTweensWithCompositionAdditive`, `CompositionTests.AdditiveColorAndComplexSumsAreTheBasePlusTheDeltasOnEveryFrame`
- **CORE-COMPOSITION-048** — While every `Additive` or `Offset` tween of a property waits for its start under `ImmediateRender` false, the additive pass shall not write that property.
  - Tests: `ImmediateRenderTests.AnAdditiveTweenWritesNothingUntilItStarts`, `ImmediateRenderTests.AWaitingAdditiveTweenLeavesTheOneBeforeItRunning`, `ImmediateRenderTests.AWaitingOffsetTakesItsBaseWhenItStarts`
- **CORE-COMPOSITION-023** — An `Additive` or `Offset` tween shall never write its target directly; only the additive pass does.
  - Tests: `TweensTests.ProperlySumTweensWithCompositionAdditive`, `CompositionTests.AnOffsetAddsItsAmountWithoutMovingTheBase`
- **CORE-COMPOSITION-040** — When a timer is seeked, other than an internal render, the additive pass shall run right after the seek renders, so a paused timer shows its additive values at the new time.
  - Tests: `CompositionTests.SeekingAPausedAdditiveAnimationWritesTheSumWithoutAnEngineUpdate`
- **CORE-COMPOSITION-041** — When an `Additive` tween leaves its sibling list, it shall take back its own from and to values, so composing it again (CORE-COMPOSITION-016) applies CORE-COMPOSITION-021 to them rather than to its delta; and each composition shall start its current delta at its from value, so a keyframe that has not rendered since is summed where it starts.
  - Tests: `CompositionTests.SeekingACanceledAdditiveAnimationRecomposesItFromItsOwnValues`, `CompositionTests.SeekingACanceledAdditiveColorAnimationSumsTheKeyframeThatHasNotRenderedAtItsFrom`
- **CORE-COMPOSITION-024** — While a additive tween on a property is live, the additive pass shall overwrite a `Replace` tween's write to that property in the same frame.
  - Tests: `CompositionTests.TheAdditivePassOverwritesAReplaceTweenWritingTheSameFrame`
- **CORE-COMPOSITION-025** — An `Additive` or `Offset` color tween shall interpolate with straight alpha, each channel keeping the sign of its delta.
  - Tests: `PremultipliedColorTests.AdditiveColorTweensKeepTheStraightBlend`, `PremultipliedColorTests.OffsetColorTweensKeepTheStraightBlend`, `PremultipliedColorTests.ARisingAdditiveChannelStaysBetweenItsEnds`, `PremultipliedColorTests.ANegativeOffsetAmountDarkens`, `PremultipliedColorTests.AColorOffsetThatReturnsToZeroEndsExactlyOnTheBase`, `PremultipliedColorTests.ACarriedAdditiveChannelKeepsItsSpeedAcrossZero`
- **CORE-COMPOSITION-060** — The additive pass shall write a group's sum as it is: the ease and `Modifier` of an additive tween shall apply to that tween's own delta or amount only, and the first tween's `TextModifier` shall format the sum.
  - Tests: `CompositionTests.AnOffsetWithAnEaseThatEndsAtZeroMovesAndReturns`, `CompositionTests.AnAdditiveTweensModifierAppliesOnceToItsOwnDelta`, `CompositionTests.AnAdditiveSpringCompletesOnceWhenItSettles`, `CompositionTests.ATextModifierFormatsTheAdditiveSum`
- **CORE-COMPOSITION-026** — When the last additive tween of a property leaves, its lookup tween shall leave the sibling list and the additive animation, and the target's entry shall go once none of its properties has additive tweens.
  - Tests: `CompositionTests.RemoveTweenSiblingsDropsTheLookupTweenWithTheLastAdditiveTween`, `TweenListIntegrityTests.RemovingATargetAfterRepeatedCancelsEmptiesTheLists`
- **CORE-COMPOSITION-027** — Additive state shall be per engine, so additive tweens on one engine are neither summed nor written by another.
  - Tests: `EnginesTests.AdditiveTweensAreInvisibleToAnotherEngine`
- **CORE-COMPOSITION-028** — A `Additive` tween shall still override the replace siblings that CORE-COMPOSITION-003 and -061 describe.
  - Tests: `CompositionTests.AnAdditiveTweenOverridesTheReplaceSiblingsAtOrAfterItsStart`, `CompositionTests.ANewRootAnimationOverridesADelayedOne`
- **CORE-COMPOSITION-042** — Parking a root shall move the additive entry of each target it animates additively, when every additive tween of that entry belongs to a paused root, out of the rendered lookups into a table held weakly by target, and unlink its lookup tweens from the additive animation, so the additive pass neither writes nor holds the target; unparking the root, or composing a new additive tween on the target, shall restore the entry and relink its lookup tweens; removing a tween from a parked entry shall remove it in place, as CORE-COMPOSITION-026 and -041 describe, and drop the emptied entry.
  - Tests: `CompositionTests.ParkingAPausedAdditiveAnimationTakesItsTargetsOutOfTheRenderedLookups`, `CompositionTests.UnparkingRestoresTheEntryAndResumeContinuesFromTheSameProgress`, `CompositionTests.ComposingAnAdditiveTweenOnAParkedTargetUnparksItAndSums`, `CompositionTests.CancelingOrRevertingAParkedAnimationRemovesItsTweensInPlace`, `CompositionTests.AnEntryWithATweenOfAPlayingRootIsNotParked`, `CompositionTests.AParkedTargetIsCollectableOnceNothingHoldsItsAnimation`
- **CORE-COMPOSITION-043** — When a timer that completed while its additive entries were parked detaches its tweens, it shall first unpark them and run the additive pass, so the target shows the final composed value.
  - Tests: `CompositionTests.ATimerCompletedWhileParkedWritesItsFinalSumAsItsTweensDetach`
- **CORE-COMPOSITION-044** — Ticking active `Additive` and `Offset` number, color and complex tweens through the engine update, the additive pass included, shall allocate 0 bytes per tick.
  - Tests: `AllocationTests.AdditiveNumberColorAndComplexTweensTickWithoutAllocating`, `AllocationTests.OffsetNumberColorAndComplexTweensTickWithoutAllocating`, `AllocationTests.AnOffsetReshapedByItsCodecTicksWithoutAllocating`
- **CORE-COMPOSITION-029** — When a discrete property is given `Additive` or `Offset`, the animation constructor shall throw `ArgumentException`.
  - Tests: `DiscreteValuesTests.AdditiveThrows`, `DiscreteValuesTests.OffsetThrows`

### Offset

- **CORE-COMPOSITION-049** — An `Offset` tween shall join its property's additive group as an `Additive` tween does, with CORE-COMPOSITION-020, -022, -024, -026, -027, -040 and -042 to -044 applying to it. It shall add its current amount to the sum and leave the base unchanged.
  - Tests: `CompositionTests.AnOffsetAddsItsAmountWithoutMovingTheBase`, `CompositionTests.ParkingAPausedOffsetAnimationTakesItsTargetOutOfTheRenderedLookups`
- **CORE-COMPOSITION-050** — An `Offset` tween's implicit from shall be the amount 0, with zero channels for color and complex values. Its later keyframes shall start from the previous keyframe's amount, and a relative from value shall apply to that amount, or to 0.
  - Tests: `CompositionTests.AnOffsetKeyframeHopLandsWhereItStarted`, `CompositionTests.OffsetColorAndComplexAmountsAddChannelByChannel`
- **CORE-COMPOSITION-051** — An `Offset` tween that creates its property's group shall set the base to the property's value when it composes, the lookup taking that value's kind, unit, strings and discrete value with its channels.
  - Tests: `CompositionTests.AnOffsetAloneTakesThePropertysValueAsItsBase`, `ImmediateRenderTests.AWaitingOffsetTakesItsBaseWhenItStarts`, `CompositionTests.AReshapedOffsetAddsItsAmountToEverySlotAndKeepsTheBasesMode`
- **CORE-COMPOSITION-052** — When an `Additive` tween composes while an `Offset` tween is live, the offset's current amount shall stay in the sum.
  - Tests: `CompositionTests.ARetargetDuringAnOffsetEndsWithTheAmountOnTop`, `CompositionTests.ARetargetDuringAReshapedOffsetEndsWithTheAmountOnTop`
- **CORE-COMPOSITION-053** — When an `Offset` tween leaves its group other than by `Revert`, its current amount shall first be added to the group's base, so the property stays where it stands; the group then goes as CORE-COMPOSITION-026 describes.
  - Tests: `CompositionTests.ACompletedOffsetLeavesItsAmountInTheBase`, `CompositionTests.ACanceledOffsetStaysWhereItStands`, `CompositionTests.RevertingAnOffsetLeavesNoAmount`, `TweenListIntegrityTests.CancelingAnOffsetAnimationTwiceKeepsTheListsIntact`, `CompositionTests.CompletingSeekingBackAndCancelingAReshapedOffsetKeepItsAmountOnce`
- **CORE-COMPOSITION-054** — When an `Offset` tween composes again (CORE-COMPOSITION-016), it shall first subtract the amount it left from the base of the group it left it in, while that group still exists.
  - Tests: `CompositionTests.SeekingACompletedOffsetBackDoesNotCountItTwice`, `CompositionTests.CompletingSeekingBackAndCancelingAReshapedOffsetKeepItsAmountOnce`
- **CORE-COMPOSITION-055** — An `Offset` tween shall override the replace siblings that an `Additive` one does (CORE-COMPOSITION-028).
  - Tests: `CompositionTests.AnOffsetOverridesTheReplaceSiblingsAtOrAfterItsStart`, `CompositionTests.ANewRootAnimationOverridesADelayedOne`

### Shapes

- **CORE-COMPOSITION-056** — When an `Additive` or `Offset` tween composes into a group (CORE-COMPOSITION-016 and -054 included) and its codec reshapes additive values (CORE-TARGETS-062), its ends shall be put in the base's shape through the codec, as amounts for an `Offset` and as values for an `Additive`, while they are as the animation built them or in the shape of another base; the tween shall then take the base's kind, strings and unit.
  - Tests: `CompositionTests.AReshapedOffsetAddsItsAmountToEverySlotAndKeepsTheBasesMode`, `CompositionTests.AnAdditiveTweenSumsIntoAGroupADifferentlyShapedOffsetCreated`
- **CORE-COMPOSITION-057** — When an `Offset` tween without an explicit from first composes as CORE-COMPOSITION-056 describes, its from shall be the amount 0 put in the base's shape by the codec or, for a later keyframe, the previous keyframe's own amount, rather than the from it was built with.
  - Tests: `CompositionTests.AReshapedOffsetAddsItsAmountToEverySlotAndKeepsTheBasesMode`, `CompositionTests.AReshapedOffsetKeyframeEndingAtZeroReturnsExactlyToTheBase`
- **CORE-COMPOSITION-058** — When the codec gives the base new channels while a tween composes, the tween's other end, the amount it left there (CORE-COMPOSITION-054), and every live sibling's ends, current channels and own ends shall be put in the new shape through the codec, and the lookup shall take the new base's channels, kind, strings, unit and discrete value with a sum buffer of its size, so the group keeps one shape.
  - Tests: `CompositionTests.AnAmountWithMoreSlotsGrowsTheBaseAndTheLiveSiblingsFollow`, `CompositionTests.SeekingBackAnOffsetWhoseBaseGrewSinceItLeftTakesItsAmountFromEverySlotOnce`
- **CORE-COMPOSITION-059** — When a composing tween's channel count still differs from its base's, its ends shall be padded with zeros or cut to the base's count and take the base's strings, so the additive pass never sums mismatched channels.
  - Tests: `CompositionTests.WithoutTheReshapeHookAnAmountAddsToTheBasesFirstChannelsAndIsCutToItsLength`

### List integrity

- **CORE-COMPOSITION-030** — When a tween that is not linked into a list is removed from it, the removal shall be a no-op, leaving the list's head and tail untouched.
  - Tests: `TweenListIntegrityTests.CancelingAnAdditiveAnimationTwiceKeepsTheListsIntactForTheNextOne`, `TweenListIntegrityTests.RemovingATargetAfterRepeatedCancelsEmptiesTheLists`
- **CORE-COMPOSITION-031** — In Debug builds, a walk of a tween list, and a sorted insert into one, shall throw `InvalidOperationException` when the list has a cycle or its head and tail disagree with its links; Release builds shall not check.
  - Tests: `TweenListIntegrityTests.CancelingAnAdditiveAnimationTwiceKeepsTheListsIntactForTheNextOne`
- **CORE-COMPOSITION-032** — Building and canceling a additive animation shall cost time linear in its tween count, Debug builds included.
  - Tests: `TweenListIntegrityTests.AnimatingAdditivelyAndCancelingTwentyThousandTargetsStaysFast`

### Remove

- **CORE-COMPOSITION-033** — When `Presto.Remove` takes a tween out of an animation, the tween shall also leave its sibling list, so later compositions on that target and property no longer see it. The rest of `Remove` is specified in CORE-PRESTO (028–037).
  - Tests: `UtilsTargetsTests.RemoveTarget`, `UtilsTargetsTests.RemoveTargetsFromMultipleAnimationsAtOnce`

### Defaults

- **CORE-COMPOSITION-034** — When `Composition` is set neither on the tween, keyframe or animation nor in `Presto.Defaults`, the tween shall compose with `Replace` (outside the CORE-COMPOSITION-019 cases). Which level wins when several are set is CORE-COMPOSITION-035.
  - Tests: `AnimationsTests.CanceledTweenShouldUpdate`
- **CORE-COMPOSITION-035** — The animation shall give each tween the first composition set among: the property's own `TweenParams.Composition` (a duration-based `Keyframe`'s `Composition` applies to the tweens it produces; a percentage-based keyframe's is ignored), the animation's `Composition`, `Overlap` in the CORE-COMPOSITION-019 cases, then the inherited defaults' `Composition` (a timeline's child defaults, else `Presto.Defaults`).
  - Tests: `TweensTests.ProperlyAssignSpecificTweenProperties`

## Invariants

- Each tween is in at most one replace list and at most one additive list, and every list is acyclic with its head's previous and its tail's next link null.
- A lookup tween is the head of its additive list, and a list holding only its lookup tween does not exist.
- A canceled timer's tweens are in no sibling list.
- A target's additive entry is either in the rendered lookups, with its lookup tweens in the additive animation, or parked, with them in no timer, never both.

## Edge cases

- A tween of a timeline's child inserted before every registered sibling overrides none of them; the later siblings keep rendering in their own windows.
- A timer driven by `Timeline.Sync` is paused and moved by seeks, so CORE-COMPOSITION-070 does not reach it: its animations write a replaced property again when a later iteration of the outer timeline drives them.
- A plain timer or `Call` child has no tweens, so it counts as fully overlapped when composition decides whether to cancel its timeline.
- A timeline child whose `ImmediateRender` is false is composed when it is added, so a fully overlapped animation outside the timeline is canceled there and the property is frozen until the child starts (`ImmediateRenderTests.ATimelineChildCancelsAFullyOverlappedAnimationWhenItIsAdded`).
- A waiting root tween keeps the absolute times it was created with, so one restarted after a newer animation of the property was created does not cancel that one; both write, as with `ImmediateRender` true. One first played that late takes the property over (CORE-COMPOSITION-061).
- A waiting additive timeline child counts in the sum as soon as another additive tween of the property writes, so an explicit from value of its own can show early.
- Restarting a canceled `Additive` animation recomposes it against the current base, so its from value can differ from its first run.
- `Presto.Set` with `Offset` adds the amount at once and leaves it in the value: the set completes as it is created, so its amount joins the base (CORE-COMPOSITION-053).
- A revived offset whose group has gone finds its amount already part of the property's value, which the new group takes as its base (CORE-COMPOSITION-051), so seeking an offset that played alone back counts its amount twice.
- A canceled `Additive` tween drops its delta from a group that lives on, but a canceled `Offset` keeps its amount (CORE-COMPOSITION-053).
- An explicit from value on a later `Offset` keyframe counts in the sum from creation, as the gap from the previous keyframe's end, since each keyframe adds only its change over the one before it.
- A timer completing while parked unparks the whole entry of each of its targets (CORE-COMPOSITION-043), so the remaining tweens of another paused root on that target are rendered and held strongly again until that root's next park.
- `Math.Round` as the `Modifier` of an `Offset` rounds the amount, so a fractional base stays fractional, and a clamp on an `Additive` tween clamps its remaining delta, not the property (CORE-COMPOSITION-060).
- Deltas that take a color channel below 0 are written that way, so a string property can hold a negative `rgba` channel, which the parser reads back (CORE-COLORS-003).
- A replay (`Restart`, a loop iteration, a seek to 0) of a tween that kept its speed plays the thrown spring again, as ends and durations are resolved once (`SpringMomentumTests.ARestartReplaysTheThrownSpring`). A `Refresh` that gives it new ends drops the thrown springs and plays the spring from rest over the thrown one's duration (`SpringMomentumTests.ARefreshDropsTheThrownChannelsAndLandsOnTheNewEnd`, `SpringMomentumTests.ARefreshToAFarEndStartsFromRest`).
- An animation replaced in the frame it was created in has not begun, so the next one starts from rest even when the first had kept a speed.
- No speed is kept from an `Overlap` tween, which is in no sibling list, from an `Additive` or `Offset` group, or between values of different kinds or channel counts.
- An animation played slower than a hundredth of its spring's pace starts from rest, since the start would have to move further than the value does in a frame (`SpringMomentumTests.ANewAnimationAlmostStoppedStartsFromRestWithoutAJump`).
- The red, green and blue of a color that fades to a zero alpha keep no speed: the premultiplied blend holds them still (CORE-COLORS).
- A tween revived after its group's base changed shape passes its ends, and the amount it left, through the codec in the shape it last had (CORE-COMPOSITION-056, -058).

## Threading and lifetime

- All composition runs on the owner engine's thread; there are no locks.
- Each engine keeps its replace lists in a `ConditionalWeakTable` keyed by target, so composition never keeps a target alive. The additive lookups hold their targets strongly until the last additive tween leaves or the entry is parked (CORE-COMPOSITION-042); a parked entry is held weakly by target, and its tweens are reachable only through their paused roots.

## Reduced motion

- Not affected: composition applies the same way to collapsed tweens; a `ReduceAll` tween still overrides and is overridden.

## Allocation

- Replace composition allocates nothing per frame, and neither do additive number, color and complex tweens or the additive pass (CORE-COMPOSITION-044): each lookup tween sums color and complex channels into a buffer it owns. What the target's accessor allocates to take the written value, such as the string of a string-typed property, is its own.
- Composing an additive color or complex tween allocates its lookup tween's sum buffer, and an `Offset` tween that creates its group also allocates what reading and decomposing the property's value costs. An `Offset` color or complex tween leaving its group copies its amount's channels.
- Reshaping allocates only when a tween composes: the reshaped or fitted channels and, when the codec changes the base's shape, a new base, sum buffer and channels for every live sibling. Ticking a reshaped group allocates nothing (CORE-COMPOSITION-044).
- Registering the first tween on a target property allocates its sibling list.
- Keeping a speed allocates when the animation is created: the speeds, a thrown spring and an ease per channel. Reading it needs no history, and a tick of the thrown spring allocates nothing (`AllocationTests.ASpringThatKeptTheSpeedItTookOverTicksWithoutAllocating`).

## Provenance

- `Composition` is one value per call, where upstream resolves it per target (see "`Composition` is a plain enum, not a function value").
- Removing a tween from a list it is not in is a no-op, and a repeat cancel leaves composition alone, because upstream's double removal corrupts its lists (see "Sibling removal is idempotent").
- Debug builds check list integrity before walks and sorted inserts, so a corrupted list throws instead of hanging the thread (see "Debug integrity checks run only before walks and sorted inserts").
- Replace lists and additive state are per engine, where upstream has one global lookup table, because composition compares start times on one engine's clock and a cancel must stay on that engine's thread (see CORE-THREADING).
- Child lists survive a callback unlinking a sibling mid-loop, because upstream's loop could empty the engine's list for good (see CORE-ENGINE).
- `Remove` does not re-flag a previous transform tween, which upstream does; transform composition belongs to the bridge.
- Moving back out of an explicit-from tween into the gap after a sibling of another child writes that sibling's hold, where upstream leaves the tween's last frame in place (see "A backward exit from an explicit from hands the value back").
- A child past its end yields to a later sibling created before it by the timeline's playhead, where upstream gates on the child's clamped time and lets a later-added `.set` at 0 overwrite a later fade on a forward jump (see "A forward jump does not depend on the path").
- A seek runs the additive pass itself, where upstream runs it only in the engine update, which a paused timer has left (see "A seek shows additive values").
- An additive tween recomposes from its own values and starts its delta at its from value, where upstream recomposes from the delta and starts it at 0 (see "A revived additive tween recomposes from its own values").
- Parking additive entries has no upstream counterpart; upstream's lookups are one global strong map, so a paused animation holds its targets for good (see "Additive entries are parked by the detach tracker, not on every pause").
- Looped-sibling composition identifies animations by instance reference rather than `Id`, and additive composition links the lookup tween into its additive sibling list with the additive link pair rather than the parent link pair (see "Reference equality for `Composer` animation identity").
- An additive tick leaves `Tween.ChainedValue` (upstream `_value`) alone and the pass sums into a reused buffer, where upstream composes the value and clones the channel array every frame (see "An additive tick does not compose `Tween.ChainedValue`").
- `Offset` has no upstream counterpart; upstream's additive mode (`blend`, here `Additive`) only blends toward a value, and the nearest relative is WAAPI's `composite: 'add'` (see "A delta is a composition mode, `Offset`").
- Additive color tweens keep straight alpha while other color tweens are premultiplied; the premultiplied-alpha decision exempts `Additive` without a recorded reason (see CORE-COLORS, "Colors interpolate with premultiplied alpha").
- The lookup tween drops the first tween's ease and modifier, where upstream's clone applies both to the sum again (see "The lookup tween has no ease, channel eases or modifier").
- Keeping the speed of a replaced tween has no upstream counterpart; upstream's springs always start from rest (see "The speed comes from the old tween, not from measuring the value").
- An additive color channel keeps the sign of its delta, which upstream's squares lose (see "Color deltas blend on signed squares").

## Decisions

- **`Composition` is a plain enum, not a function value.** It is set per animation, keyframe, tween or animatable property, never per target. Reason: upstream resolves it per target through `getFunctionValue`, but nothing needs targets of one call to compose differently, two `Animate` calls (or two timeline `Add`s) express it, and a `CompositionValue` union across five parameter types and the builder costs more than it gives. Rejected: a function-based `CompositionValue`.
- **`Overlap` keyframes know each other, but nothing else.** The keyframes one animation declares for a property are linked to each other without entering the sibling lists (CORE-COMPOSITION-045), so `Overlap` still overrides no other animation and needs no registry. Reason: upstream leaves them unlinked, so every keyframe writes on a forced render and the last one's from value wins; a staggered keyframe animation of 1000 targets or more, which defaults to `Overlap`, drew every waiting target there. Rejected: dropping the 1000-target default, which costs large groups the sibling bookkeeping and leaves a chosen `Overlap` wrong.
- **A waiting root animation composes when it starts, and resolves its ends then (CORE-ANIMATION).** With `ImmediateRender` false its tweens join their sibling lists at their property's start (CORE-COMPOSITION-046). Reason: composing at creation stops the earlier animation there and freezes the property through the delay, which defeats a move queued behind one still running; staying out of the lists needs no exception in the takeover rules. Timeline children still compose when added (CORE-ANIMATION "Timeline children, physics tweens and retargeted animations resolve at creation, and timeline children compose when added"). Rejected: composing at creation and postponing only the cancel, which still overrides a looping animation at once.
- **A delayed `Replace` under `ImmediateRender` true takes over when it is created.** Its from value is read then, so the earlier animation stops there, the property holds that value through the delay, and the start is continuous (CORE-COMPOSITION-047); `ImmediateRender` false moves both the takeover and the read to the start, so one flag decides when an animation takes the property and when it reads it. Reason: under true the from value is read at creation, so if the earlier animation played on, the new one would jump back to that value when its delay ended. Upstream composes at creation too (`ImmediateRenderTests.ByDefaultAnEarlierAnimationIsCanceledWhenTheDelayedOneIsCreated`). Rejected: truncating at the delay's end under true as well, which would bring back the jump that `ImmediateRender` false avoids.
- **Sibling removal is idempotent.** Removing a tween that is not in a list is a no-op, and a repeat cancel, complete, revert or engine detach leaves composition alone; `Reset` and `Seek` recompose and clear the flag. Reason: upstream's `removeChild` assumes membership, and a double removal (Draggable canceling its overshoot animations on every grab) orphaned additive tweens, spliced one animation's list into another and hung the UI thread in a reverse walk; upstream 4.5.0 has the same shape.
- **Debug integrity checks run only before walks and sorted inserts.** Debug builds check a tween list for cycles and inconsistent head and tail with a bounded, allocation-free tortoise-and-hare, and throw instead of hanging; Release builds compile the check out. Reason: checking on every add and remove made a 20 000-tween `Additive` build quadratic (6.5 s in Debug).
- **A forward jump does not depend on the path.** A timeline child past its end gates its next replace sibling's takeover on the timeline's playhead, not its own clamped end time, when that sibling's tween was created first and so has already rendered this frame. Reason: anime.js 4.5.0 renders children in insertion order and clamps a past-end child's time to its end, so a `.Set` at 0 added after a fade at 1000 rendered last on a jump from 0 to the end and left opacity 0, while seeking through 1500 first left 1 (the Title sequence cards ended hidden); limited to siblings created first because a sibling rendering after the child overwrites its end anyway, and skipping that end would change what the child's `OnComplete` sees. Rejected: upstream parity; gating on the playhead for every past-end child; rendering a jump's children in start-time order.
- **A backward exit from an explicit from hands the value back.** Leaving an explicit-from tween backwards into the gap after a sibling of another child writes that sibling's value at its truncated end, once. Reason: upstream's gate keeps an explicit from from writing before its own start, and the sibling's timer is past its end so it never renders again, which left the tween's last frame on the target (the Title sequence cards played in reverse held at 0.4–4% opacity until time 0); the forward pass shows the sibling's hold in that gap, so the backward pass now matches it.
- **A seek shows additive values.** `Seek` runs the engine's additive pass after it renders (CORE-COMPOSITION-040). Reason: a paused timer leaves the engine, so upstream's only additive pass, in the engine update, never ran for it; a paused, scrubbed timeline with additive children (the Title sequence dot ripple) showed the values of the last frame it played. Rejected: waking the engine for a frame after each seek, which shows the seek one frame late.
- **A revived additive tween recomposes from its own values.** An `Additive` tween keeps its own from and to when composing turns them into a delta, takes them back when it leaves its list, and starts its delta at its from value instead of 0 (CORE-COMPOSITION-041). Reason: the engine cancels a timeline once it completes, and a seek back revives and recomposes it; upstream composes the delta again, so the recreated lookup took a delta as its base, and its keyframes that had not rendered since added nothing, which left the Title sequence dots at Scale −1.2 to 0 through the ripple after one play. Rejected: keeping additive tweens in their lists across the engine's cancel, which CORE-COMPOSITION-015 and the idempotent removal rely on.
- **Additive entries are parked by the detach tracker, not on every pause.** The core parks an entry only when every one of its additive tweens belongs to a paused root (CORE-COMPOSITION-042), and only the bridge's detach tracker asks it to. Reason: for a user-paused animation on an attached control the lookup tween goes on rendering the composed value, as upstream does, and dropping it could change what is drawn; a detached control draws nothing, so only the tracker's pause is safe to park on. Rejected: a `ConditionalWeakTable` for all of the lookups (the additive pass would enumerate it, allocating each frame, and the lookup tweens linked into the additive animation would still hold the target); reverting additive animations on detach (loses progress, which is what `Pause` exists to keep). A timer that completes while parked (a user `Resume` or `Complete` while detached) unparks and runs the additive pass as its tweens detach (CORE-COMPOSITION-043). Reason: the pass skips parked entries and the detach drops the emptied entry, so the target, once reattached, kept the value it had when parked. Rejected: rendering only on a completion while parked inside the renderer (the hot path, and `Complete` reaches the detach anyway).
- **An additive tick does not compose `Tween.ChainedValue`.** The renderer sets it only on an internal render, where upstream also does on every tick of an additive tween (CORE-COMPOSITION-044). Reason: composing boxed a number or built an `rgba(…)` or complex string per additive tween per frame, and the value is read only when an animation is built, to chain a timeline child off its replace sibling (additive tweens are not in the replace list) or a function value and `TextScrambler` off the previous keyframe, which then see an additive keyframe's last internal render, as they do for any other tween. Rejected: removing the value (breaks timeline sibling chaining).
- **An internal render holds a tween's numbers and composes the chained value when it is read.** Reason: adding a timeline child renders every earlier child internally, so composing there boxed a number or built a color string per earlier child per add, and almost none were read. A tween with a `TextModifier` still composes at the render, because the modifier is user code that may keep state (`TextScrambler` does), and so does an `Additive` or `Offset` one, whose kind and strings a codec can reshape before the read. `Refresh` settles a held value before it changes the tween's kind (`FunctionBasedValuesTests.AChainedValueKeepsItsInternalRenderThroughLaterRendersAndARefreshToAnotherKind`).
- **Property keys are canonicalized, not keyed on accessors.** See CORE-TARGETS.
- **Defaults, scope and composition state are per engine; a few statics are process-wide and documented, not locked.** See CORE-THREADING.
- **Discrete values reject relative values, `Additive` and `Offset`.** See CORE-TARGETS.
- **Colors interpolate with premultiplied alpha.** See CORE-COLORS.
- **The lookup tween has no ease, channel eases or modifier.** It gets `Eases.None`, no channel eases and the identity modifier when it is made, and keeps the first tween's `TextModifier` (CORE-COMPOSITION-060). Reason: it writes a finished sum, but as a clone of the first tween it eased that sum again at progress 1, which gives the base when the ease ends at 0 (an `Offset` with `Eases.Wiggle` never moved), raised a spring's `OnComplete` every frame, and ran the modifier a second time. The `TextModifier` stays because the lookup is the only tween that writes, so it is the one that formats the string. Rejected: clearing the `TextModifier` too, which would write a bare number to a formatted text property.
- **An additive tween's `Modifier` acts on what the tween adds.** For an `Offset` that is its amount, for an `Additive` its remaining delta; the sum is not modified (CORE-COMPOSITION-060). Reason: a group has several tweens and one sum, so a modifier on the sum would depend on which tween came first. Rejected: applying an `Additive` tween's modifier to its to value plus its delta, which matches `Replace` for a lone tween, but the property jumps when the tween leaves a group that lives on.
- **Color deltas blend on signed squares.** A straight color blend squares each channel with its sign and takes the signed root, and an `Animatable` measures a channel's velocity the same way (CORE-COMPOSITION-025). Reason: squaring a negative delta loses its sign, so a rising channel was added where it should have been taken away (`rgba(10,200,10,1)` to `rgba(200,10,10,1)` passed through a red of 358). Ends that are not negative blend exactly as before, the clamp of CORE-COLORS-014 included. Rejected: a linear blend for deltas, which changes every additive color animation that works today.
- **A delta is a composition mode, `Offset`, not a spelling of `To`.** Its values are amounts added to the property, its implicit from is 0, and it never sets the group's base. Reason: `Composition` already decides how a tween meets the property's other tweens, and what an additive value means is part of that; a mode covers every value kind, keyframes, and the bridge's typed builder methods, which take numbers and structs, not strings. The name says the values are offsets from wherever the property is. Rejected: `"+="` under `Additive` as the delta (numbers and units only, no typed values, `*=` means nothing as a delta, and keyframes would chain amounts with operators); `TweenParams.By` (under `Replace` it repeats `"+="`, and under `Additive` one parameter would have two meanings); reading an `Additive` tween's `To` relative to the base, which changes every existing additive animation; the names `Delta` (jargon in an enum users read), `Layer` (says nothing about the values) and WAAPI's `Add`, which would sit beside `Additive`.
- **An offset's amount joins the base when its tween leaves.** Completing, canceling or removing an `Offset` tween adds its current amount to the base, and a revived one takes it back out while its group lives (CORE-COMPOSITION-053, -054). Reason: the engine releases a completed animation and its tweens leave the group (CORE-COMPOSITION-015), so an amount kept only in the tween would vanish and the property jump back; a cancel keeps it as a canceled `Replace` tween stays where it stands, and a revived offset takes it back so a scrub does not count it twice, as "A revived additive tween recomposes from its own values" does. After that the amount is part of the base, so a later `Additive` tween blends from it to its own `To`. `Revert` leaves none, and is told apart by a flag `Timer.Revert` raises around its cancel. Each later keyframe of an offset adds only its change over the previous keyframe's amount, which stays in the sum at its end, so the keyframes' amounts sum to the current one, and the chain reads each keyframe's own amount. Rejected: a separate offset sum that `Additive` tweens never overwrite, which lasts only while the group lives, so whether an amount survived a later retarget would depend on whether some unrelated tween was still live; requiring offsets to end at 0, which rules out a nudge or a held lift.
- **Offsets layer on the additive group, not on a `Replace` tween beneath.** An offset overrides the replace siblings at or after its start, as `Additive` does (CORE-COMPOSITION-055), and an `Additive` tween composed while it plays leaves its amount on top (CORE-COMPOSITION-052). Reason: the additive pass writes the property itself (CORE-COMPOSITION-024) and knows only its group's base, not what a `Replace` tween wrote that frame; reading the target back would feed the pass's own last write into the sum. To layer on a moving property, move that property additively. Rejected: following a `Replace` tween beneath.
- **Additive values take the base's shape when they compose.** An additive group has one shape, its base's: a tween's ends are reshaped onto it as the tween composes, by the codec when it can (CORE-COMPOSITION-056 to -058) and otherwise by padding or cutting channels (-059), and a codec that gives the base a richer shape takes the whole group with it. The codec's build-time `Reconcile` still runs on an offset's ends, and composing rebuilds an implicit from rather than reshaping the one built against the to value (-057). Only ends as built or shaped for another base reach the codec, so it never has to tell an amount already in the base's shape from a value. An `Additive` tween's `To` is reshaped onto the base before it becomes the base (CORE-COMPOSITION-021), and an amount joins the base already in its shape (-053), so neither changes the base's shape. Reason: the lookup was a clone of the first tween to compose, so a color amount over a gradient base kept the amount's kind and channel count and the pass added its four channels to the gradient's header, and an amount reconciled only against its implicit 0 also took the gradient's own geometry and stop offsets, which the sum then doubled. Rejected: reshaping in the additive pass (allocates and costs time every frame); deferring an offset's build-time `Reconcile` to compose (the tween would carry ends of two shapes until then, and existing reconciling codecs would change); handing the codec every end on every composition (an amount in a gradient's shape has zero offsets and geometry, so it cannot describe itself).
- **The modes are `Replace`, `Overlap`, `Additive` and `Offset`.** Reason: `None` read as "no animation" rather than "tweens overlap without composing", and `Additive` is the standard term for summed animation. Rejected: keeping the upstream names `none` and `blend`.
- **Reference equality for `Composer` animation identity.** `ComposeReplacedTween` compares `tween.Parent != prevParent` and `prevPrevSibling.Parent == prevParent` by object reference rather than comparing `Timer.Id` (CORE-COMPOSITION-007). Reason: `Timer.Id` is a user-assignable string that two distinct animations may share; comparing by `Id` prevented a newer animation from overriding a looped sibling given the same `Id`. Rejected: upstream's `id` string comparison.
- **Unset composition replaces.** With no `Composition` set anywhere, a tween composes with `Replace` (CORE-COMPOSITION-034). Reason: a new animation of a property then takes it over from the running one, so the latest call wins without the caller canceling anything; `Overlap` and `Additive` are opt-ins for effects that want both.
- **A new root animation overrides every later sibling.** A tween of a root animation overrides the siblings starting after it even when none starts before or with it (CORE-COMPOSITION-061). Reason: "Unset composition replaces" says the latest call wins, and later siblings were already overridden when one happened to start before the new tween; without one, a delayed animation fired later from the from value it read at creation, jumping there first (a tooltip shown with a delay and hidden before it ended still showed). Code that creates the later step of a sequence first, as two `Animate` calls on one property, loses that step; a timeline expresses such a sequence in any order, so its children keep the narrower rule (CORE-COMPOSITION-003). A revived animation overrides none, as the later ones may be newer than it. Rejected: overriding in timelines too; leaving it to the caller to cancel the delayed animation.
- **An animation emptied by an override is canceled.** When a root animation overrides every tween another one has left, that one is canceled, which fires `OnPause` and never `OnComplete` (CORE-COMPOSITION-061). Reason: otherwise a tooltip that never showed still reports that it completed.
- **The speed comes from the old tween, not from measuring the value.** The ease of the tween that is moving the property is differentiated at its playhead, before the takeover resets that tween, and scaled by its modifier and by the rate and direction it plays at (CORE-COMPOSITION-064). That tween is found by its animation's playhead, not its absolute times, which a seek, a loop, a reversal and a playback rate all part from it. A modifier is measured over a frame each way, because one that rounds is flat or endlessly steep at a point. Reason: it is exact, needs no history, and costs a property that nothing interrupts nothing. Rejected: a `VelocityTracker` per property.
- **The spring is copied and thrown, per channel.** Each number or channel gets a copy of the spring with the initial velocity that gives its speed, a color's red, green and blue in the squared space they blend in, and all copies of a tween are sampled over the longest one's span (CORE-COMPOSITION-065, -067). Reason: colors, points and thicknesses then keep momentum too, and the caller's spring, which other animations may share, is left as it was. Accepted: the copies do not raise the spring's `OnComplete`, as in CORE-ANIMATABLE. Rejected: one velocity for all channels, which cannot turn a point that moves another way than its new end lies.
- **A distance near zero is widened to fit the speed.** Reason: a spring's velocity is relative to its distance and limited, so a retarget to where the value stands would otherwise stop dead; the start moves by a ten-thousandth of the speed per second, a tenth of a pixel at 1000 pixels a second. An animation so slow that the start would have to jump visibly starts from rest instead. Rejected: starting from rest at any short distance.
- **Timeline children are left out.** They hand their speed over but never keep one. Reason: their durations are fixed when the timeline is built, before anything is interrupted. Rejected: throwing them at their start, which would move every child after them.
- **A takeover also asks the playheads.** Truncation compares absolute times, which hold only for an animation that has played at the engine's normal speed since it was created. One behind them was taken for finished and left playing under the new animation, and came back when that one ended first or was canceled (a card kept a motion state's scale after a thread change in slow motion). So a root animation that replaces also overrides what would still write by its playhead (CORE-COMPOSITION-070); one that is on time is truncated as before. Reason: only the playhead knows about a rate, a pause or a seek. Rejected: moving a timer's absolute times whenever its rate, pause or position changes, which touches the ported timing model and every sibling list it is in; asking only the playheads, which changes where ported animations are cut.
- **A looping timeline gives up a replaced child for good.** The child is overridden for the iterations to come, also when it had finished before the takeover, and the timeline's other children loop on. Reason: a looping animation gives way whole (CORE-COMPOSITION-007), while a timeline moved the property back to the child's value an iteration later. Rejected: letting the child take the property back on its next iteration, which leaves the property to whichever plays last.
- **What cannot start at the speed starts from rest.** An animation with `ImmediateRender` false takes over on its first frame, when its duration is already fixed; one with a `PlaybackEase` eases its playhead away from the start, so no spring velocity gives the value a speed there; a reversed one starts at its spring's end (CORE-COMPOSITION-063). Reason: a rest start is what each had before, and it stays predictable. Rejected: throwing a waiting animation at creation, at a speed that is out of date when it starts; throwing it at its start over the duration it already has, which cuts the spring off before it settles.

## Non-goals

- No per-frame weighting between additive tweens; deltas are summed.
- Discrete values cannot be `Additive` or `Offset`.

## Open items

- None.
