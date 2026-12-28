---
id: CORE-TIMELINE
title: Timeline
package: MonacoLabs.Presto
namespaces:
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto/Timeline.cs
  - MonacoLabs.Presto/TimelineLabel.cs
  - MonacoLabs.Presto/TimelineParams.cs
  - MonacoLabs.Presto/TimelinePosition.cs
  - MonacoLabs.Presto/TimerChildren.cs
  - MonacoLabs.Presto/Presto.cs
types:
  - Timeline
  - TimelineLabel
  - TimelineParams
  - TimelinePosition
  - TimerChildren
tests:
  - TimelinesTests
  - TimelinePositionTests
  - TimelineCallbacksTests
  - TimelineCompositionTests
  - ControlsTests
  - StaggerTests
  - IntrospectionTests
  - CallbacksTests
  - ImmediateRenderTests
  - TimelinePlayheadTests
  - AllocationTests
  - FunctionBasedValuesTests
upstream:
  - src/timeline/timeline.js
  - src/timeline/position.js
  - tests/suites/timelines.test.js
depends:
  - CORE-TIMER
  - CORE-ANIMATION
  - CORE-COMPOSITION
  - CORE-STAGGER
  - CORE-SCOPE
  - CORE-BUILDER
---

# Timeline

## Purpose

A `Timeline` is a timer (CORE-TIMER) whose children are animations and plain timers placed at positions on a shared playhead. Its duration starts at 0 and grows to fit its children. Children inherit the timeline's `Defaults`, and with composition on, each child starts from the values the earlier children leave behind. `Stagger` positions (CORE-STAGGER) add one child per target. Also specifies `Timer.Children` and `Presto.CreateTimeline`.

## Requirements

### Creation and duration

- **CORE-TIMELINE-001** — When `Presto.CreateTimeline` is called, the timeline shall start with a duration of 0, ignore `TimerParams.Duration`, initialize, and raise the engine's `TimerCreated`.
  - Tests: `CallbacksTests.OnCompleteOnTimeline`, `HostHookTests.TimerCreatedFiresOncePerRootAndPerTimelineChild`
- **CORE-TIMELINE-002** — When a child is added, the timeline's `IterationDuration` shall grow to the latest child end (offset plus delay plus duration), and its `Duration` shall be the iterations with their loop delays, or `Constants.MinValue` when that is 0.
  - Tests: `TimelinesTests.BasicTimePositions`, `TimelinesTests.DurationIsTheSumOfEveryChildEndTimeTimesTheIterationCount`, `TimelineCallbacksTests.CallCallbacksOnAZeroDurationTimeline`
- **CORE-TIMELINE-003** — When a child's loop count is raised, the timeline shall grow to fit it; when it is lowered, the timeline shall keep its duration.
  - Tests: `TimelinesTests.RaisingAChildLoopGrowsTheTimelineToFitIt`, `TimelinesTests.LoweringAChildLoopKeepsTheTimelineDuration`
- **CORE-TIMELINE-004** — A child shall start at its position plus its own delay.
  - Tests: `TimelinesTests.ChildrenPositionShouldBeAddedToTheirDelay`
- **CORE-TIMELINE-005** — A child shall never autoplay; the timeline's playhead drives it.
  - Tests: `TimelinesTests.AChildNeverAutoplaysWhateverItsAutoplaySays`
- **CORE-TIMELINE-006** — Each added child shall raise the engine's `TimerCreated`.
  - Tests: `HostHookTests.TimerCreatedFiresOncePerRootAndPerTimelineChild`

### Defaults

- **CORE-TIMELINE-007** — Children shall inherit `Defaults` merged over the engine's defaults, for their timer settings, tween settings and callbacks, while the timeline's own `Reversed`, `Loop` and other settings are not inherited.
  - Tests: `TimelinesTests.DefaultParametersAreInheritedByChildren`, `TimelinesTests.DurationIsTheSumOfEveryChildEndTimeTimesTheIterationCount`
- **CORE-TIMELINE-008** — While `PlaybackEase` is set, the timeline shall drive every child through its eased playhead.
  - Tests: `ParametersTests.PlaybackEaseOnTimeline`, `IntrospectionTests.TimelineChildOffsetAndPlaybackEaseMatchTheTimeline`
- **CORE-TIMELINE-009** — The timeline shall invoke `OnRender` after rendering its children each frame.
  - Tests: `CallbacksTests.OnRenderOnTimeline`

- **CORE-TIMELINE-055** — `TimelineParams.ImmediateRender` shall apply to every child that does not set its own, ahead of the timeline's `Defaults` (CORE-ANIMATION-068).
  - Tests: `ImmediateRenderTests.TheValueComesFromTheParamsThenTheTimelineThenItsDefaultsThenTheEngines`

### Positions

- **CORE-TIMELINE-010** — When no position is given, the child shall be placed at the timeline's current end, a `Constants.MinValue` end counting as 0.
  - Tests: `TimelinesTests.BasicTimePositions`
- **CORE-TIMELINE-011** — A number, or a string that parses as one, shall place the child at that absolute time.
  - Tests: `TimelinesTests.AbsoluteTimePositions`, `TimelinesTests.MixedTimePositionTypes`
- **CORE-TIMELINE-012** — `"+=N"`, `"-=N"` and `"*=N"` shall apply to the timeline's current end.
  - Tests: `TimelinesTests.RelativeTimePositions`
- **CORE-TIMELINE-013** — A string starting with `"<<"` shall resolve to the last added child's start (offset plus delay), and one starting with a single `"<"` to its end; with no child yet, either shall resolve to 0.
  - Tests: `TimelinesTests.PreviousAnimationEndPosition`, `TimelinesTests.PreviousAnimationStartPosition`
- **CORE-TIMELINE-014** — A relative operator after `"<"` or `"<<"` shall apply to that resolved time.
  - Tests: `TimelinesTests.PreviousOperatorWithRelativeValues`, `TimelinesTests.PreviousAnimationEndPositionWithRelativeValue`, `TimelinesTests.PreviousAnimationStartPositionWithRelativeValues`
- **CORE-TIMELINE-015** — A label name shall resolve to the label's time, and a relative operator after a label name to that time plus the operation.
  - Tests: `TimelineCallbacksTests.TimelineLabelsPositions`, `StaggerTests.StaggersTimelinePositionsStartingAtALabel`
- **CORE-TIMELINE-016** — When a position names a label the timeline does not have, string or `TimelineLabel`, with or without a relative operator or offset, adding the child shall throw `ArgumentException` naming the label; a bare operator (`"+=100"`) resolves against the timeline's current end.
  - Tests: `TimelinePositionTests.UnknownLabelsThrow`, `TimelinePositionTests.TypedPositionsResolveAsTheirStringTwins`
- **CORE-TIMELINE-017** — When a child's resolved duration (explicit, defaults or function) is 0 or `Constants.MinValue`, it shall be placed `Constants.MinValue` before its position, so its end value lands on the position.
  - Tests: `TimelinesTests.AddZeroDurationAnimation`, `TimelinesTests.AZeroDurationFromTheDefaultsOrAFunctionLandsOnThePosition`, `TimelineCallbacksTests.TimelineSet`
- **CORE-TIMELINE-044** — A `TimelineLabel` position shall resolve as its name does, and `label + n` / `label - n` as `"name+=n"` / `"name-=n"`.
  - Tests: `TimelinePositionTests.TypedPositionsResolveAsTheirStringTwins`
- **CORE-TIMELINE-045** — `TimelinePosition.End`, `PreviousEnd` and `PreviousStart` shall resolve as the default position, `"<"` and `"<<"`, and `+ n` / `- n` on them as that relative operator after the anchor.
  - Tests: `TimelinePositionTests.TypedPositionsResolveAsTheirStringTwins`
- **CORE-TIMELINE-046** — `+` and `-` applied to an absolute position shall shift it, applied to a string position shall add to the time the string resolves to, and applied again to a typed position shall fold into one offset.
  - Tests: `TimelinePositionTests.TypedPositionsResolveAsTheirStringTwins`

### Adding children

- **CORE-TIMELINE-018** — While `Composition` is true, adding a child shall first render the timeline at the child's position without callbacks, so the child's implicit from values are those the earlier children leave there. When nothing has rendered or changed the timeline since the previous child was added, only the children that share a target and property with the new one shall be rendered (see "Adding a child renders only what it can chain off").
  - Tests: `TimelinesTests.TimelineValues`, `TimelineCallbacksTests.TimelineMixSetAndAdd`, `FunctionBasedValuesTests.ChainedFunctionValuesOnTimelineChildrenReadThePreviousChildEndValue`, `TimelinesTests.AddingAChildRendersOnlyTheChildrenItCanChainOff`, `TimelinesTests.AfterAChildIsAlternatedAddingRendersEveryChild`
- **CORE-TIMELINE-019** — While `Composition` is false, adding a child shall neither render the timeline nor initialize the child.
  - Tests: `TimelinesTests.WithoutCompositionAddingAChildNeitherRendersTheTimelineNorInitializesTheChild`
- **CORE-TIMELINE-020** — `Add` with targets shall add an animation child; its targets may be timers or animations, whose properties such as `CurrentTime` it then animates.
  - Tests: `TimelinesTests.AddAnimationsAndTimersAsTargets`
- **CORE-TIMELINE-021** — `Add(TimerParams)` shall add a plain timer child.
  - Tests: `TimelinesTests.AddTimers`
- **CORE-TIMELINE-022** — The builder overloads of `Add` and `Set` shall add the child a snapshot of the builder's parameters describes.
  - Tests: `AnimationBuilderTests.TimelinesBuiltWithBuildersLayOutLikeTimelinesBuiltWithParams`, `AnimationBuilderTests.TimelinesBuiltWithLambdasLayOutLikeTimelinesBuiltWithBuilders`
- **CORE-TIMELINE-023** — When `Add` is given a `Stagger` position, the timeline shall add one child per parsed target, each at the time the stagger gives that target, all positioned against the timeline as it was before the group.
  - Tests: `StaggerTests.StaggersTimelinePositions`, `StaggerTests.StaggersTimelinePositionsWithANumericStart`
- **CORE-TIMELINE-024** — When a staggered group's parameters have an `Id`, child `i` shall be given `"{Id}-{i}"`.
  - Tests: `StaggerTests.StaggersTimelinePositions`
- **CORE-TIMELINE-025** — In a staggered group, function-based and staggered values shall see the whole group: the child's index and the group's target count.
  - Tests: `StaggerTests.StaggersATweenValueInATimeline`

- **CORE-TIMELINE-052** — Adding a child shall write nothing to its targets; `Init`, `Reset` and `Restart` shall write the children's start values, those not yet reached included, `Init` rendering them at their end first.
  - Tests: `ImmediateRenderTests.ATimelineWritesAtInitResetAndRestartRatherThanWhenAChildIsAdded`
- **CORE-TIMELINE-053** — `Init`, `Reset` and `Restart` shall write nothing for a child whose `ImmediateRender` is false, whatever its frame rate, and go on writing its siblings.
  - Tests: `ImmediateRenderTests.ATimelinesRewindsSkipOnlyTheChildrenThatAreNotImmediate`, `ImmediateRenderTests.AThrottledChildIsNotWrittenByARewindEither`
- **CORE-TIMELINE-054** — A child whose `ImmediateRender` is false, `Set` and `Sync` children included, shall first write when the timeline's playhead reaches its position plus its delay (CORE-ANIMATION-067); in a reversed timeline, its end. From the timeline's second iteration on it shall render as usual.
  - Tests: `ImmediateRenderTests.TimelineChildrenWaitForTheirPositionAndDelay`, `ImmediateRenderTests.SetChildrenWriteWhenThePlayheadReachesThem`, `ImmediateRenderTests.ASyncedTimerIsNotDrivenBeforeItsPosition`, `ImmediateRenderTests.AReversedTimelineReachesItsLastChildFirst`, `ImmediateRenderTests.ALoopingTimelineWritesStartValuesFromItsSecondIteration`, `ImmediateRenderTests.ReversingMidwayStartsNothingThePlayheadHasNotReached`
- **CORE-TIMELINE-056** — When children were added before the timeline's playhead moved since it was created or last rewound by `Init`, `Reset` or `Restart`, its first render that is not internal (a played frame, or a seek of any kind) shall first write every child's start values as those rewinds do (CORE-TIMELINE-052, -053), muted, leaving a property an outside animation holds alone until the child takes it over. It shall keep its playhead, start time and paused state.
  - Tests: `ImmediateRenderTests.AnAutoplayingTimelineDrawsEveryChildsStartBeforeItsFirstFrame`, `ImmediateRenderTests.TheFirstSeekOfAFreshTimelineDrawsEveryChildsStartFirst`, `ImmediateRenderTests.AChildThatIsNotImmediateIsLeftOutOfTheStartPass`, `ImmediateRenderTests.TheStartPassLeavesAnOutsideAnimationAloneUntilItsTakeover`
- **CORE-TIMELINE-057** — A child added after the timeline's playhead has moved shall write nothing until the playhead reaches it.
  - Tests: `ImmediateRenderTests.AChildAddedAfterThePlayheadMovedWaitsForIt`
- **CORE-TIMELINE-058** — The start pass shall fire no callback of the timeline or its children, except those the seek of a synced timer moved before it was synced crosses (see Edge cases), and a `Set` or `Call` it passes shall fire once when the playhead later crosses it.
  - Tests: `ImmediateRenderTests.TheStartPassFiresNothingAndACallStillFiresOnce`, `ImmediateRenderTests.TheStartPassSeeksATimerMovedBeforeItWasSyncedWithItsCallbacks`

### Set, Call, Label, Sync

- **CORE-TIMELINE-026** — `Set` shall add a child with a `Constants.MinValue` duration, whatever the ease of its parameters or the timeline's defaults, and `Replace` composition, without modifying the parameters it is given.
  - Tests: `TimelineCallbacksTests.TimelineSet`, `TimelineCallbacksTests.TimelineSetIgnoresASpring`, `TimelineCallbacksTests.SetDoesNotMutateTheParametersItIsGiven`
- **CORE-TIMELINE-027** — The values a `Set` child writes shall be written again every time the playhead crosses its position, loops included.
  - Tests: `TimelineCallbacksTests.TimelineMixSetAndAdd`, `TimelineCallbacksTests.SetValuesUpdateOnLoop`
- **CORE-TIMELINE-028** — `Call` shall invoke its callback with the timeline each time the playhead crosses its position, forwards or backwards.
  - Tests: `TimelineCallbacksTests.CallCallbacks`, `TimelineCallbacksTests.CallCallbacksMultipleTimesViaSeek`, `TimelineCallbacksTests.CallCallbacksWithAlternateLoops`, `TimelineCallbacksTests.MixedCallAndAdd`
- **CORE-TIMELINE-029** — A seek that does not cross a `Call`'s position, including repeated seeks to one time, shall not invoke it.
  - Tests: `TimelineCallbacksTests.SeekDoesNotRefireACallItDoesNotCross`, `TimelineCallbacksTests.RepeatedSeekToTheSamePositionDoesNotRefireACall`, `TimelineCallbacksTests.SeekDirectionReversalPastACallInTheMiddleOfATimelineDoesNotRefireIt`
- **CORE-TIMELINE-030** — `Call`s at fractional or coinciding positions, and on a timeline whose duration is 0, shall each fire once per crossing.
  - Tests: `TimelineCallbacksTests.CallWithOddFloatingPointValuesA`, `TimelineCallbacksTests.CallWithOddFloatingPointValuesB`, `TimelineCallbacksTests.CallCallbacksOnAZeroDurationTimeline`
- **CORE-TIMELINE-031** — `Label` shall store the time its position resolves to under its name, replacing any earlier label of that name; without a position, the timeline's current end.
  - Tests: `TimelineCallbacksTests.TimelineLabelsPositions`
- **CORE-TIMELINE-065** — `Labels` shall be a live read-only view of the stored labels, the same instance on every read, that cannot be cast to a dictionary that writes.
  - Tests: `TimelinesTests.LabelsAreAReadOnlyView`
- **CORE-TIMELINE-047** — `Label(name, out label, position)` shall store the label as `Label(name, position)` does and give a `TimelineLabel` with that name.
  - Tests: `TimelinesTests.LabelWithAnOutHandleStoresTheSameTimeAsLabel`
- **CORE-TIMELINE-048** — `Label(label, position)` shall store the label under `label.Name` as `Label(name, position)` does.
  - Tests: `TimelinesTests.LabelWithADeclaredHandleStoresUnderItsName`
- **CORE-TIMELINE-049** — `Seek(label, muteCallbacks)` shall seek the timeline to the time stored under `label.Name` and return the timeline; when no label of that name exists, it shall throw `KeyNotFoundException`.
  - Tests: `TimelinesTests.SeekToALabelMatchesSeekToItsTime`, `TimelinesTests.SeekToAnUnknownLabelThrows`
- **CORE-TIMELINE-032** — `Sync` shall pause the synced timer and add a linear child that drives its `CurrentTime` from 0 to its duration over that duration.
  - Tests: `TimelineCallbacksTests.NestedTimelines`, `TimelinePlayheadTests.TheDefaultSyncIsTheSpanFromZeroToTheDuration`
- **CORE-TIMELINE-059** — `Sync(synced, from, to, position, duration, ease)` shall pause `synced` and add a child that drives its `CurrentTime` from `from` to `to` over `duration`, by default `|to − from|`, with `ease`, by default linear. Two spans of one timer shall hand over at the later span's start.
  - Tests: `TimelinePlayheadTests.ASpanWithToBelowFromPlaysTheTimerBackwards`, `TimelinePlayheadTests.ASpanTakesItsOwnDurationAndEase`, `TimelinePlayheadTests.TwoSpansOfOneTimerHandOverAtTheLaterOnesStart`, `TimelinePlayheadTests.TheDefaultSyncIsTheSpanFromZeroToTheDuration`

### Playing to a time

- **CORE-TIMELINE-060** — `TweenTo(time, duration, ease)` shall pause the timeline and return a playing animation of its `CurrentTime`, from where it is to `time`, resolved as a child position (an unknown label throwing as in CORE-TIMELINE-016). The duration shall default to the distance and the ease to linear. A later `TweenTo` shall take over from where an earlier one is. The `Call`s it crosses shall fire, as on any unmuted seek.
  - Tests: `TimelinePlayheadTests.TweenToPausesTheTimelineAndLandsWhereASeekToTheLabelLands`, `TimelinePlayheadTests.TweenToTakesTheDistanceAsItsDuration`, `TimelinePlayheadTests.ALaterTweenToTakesOverFromWhereTheEarlierOneIs`, `TimelinePlayheadTests.TweenToFiresTheCallsItCrosses`, `TimelinePlayheadTests.TweenToAnUnknownLabelThrows`
- **CORE-TIMELINE-061** — `TweenFromTo(from, to, duration, ease)` shall seek to `from` at once and then play as `TweenTo(to)` does.
  - Tests: `TimelinePlayheadTests.TweenFromToSeeksToItsStartAtOnce`

### Pause points

- **CORE-TIMELINE-062** — When a frame the engine plays would carry the playhead across a pause point in its direction of travel, the timeline shall render at the time that puts the point's iteration time on the playhead, pause, and then invoke `onPause` with the timeline: in every iteration of a looping timeline, whichever way reversal and alternation run it, and under a `PlaybackEase`.
  - Tests: `TimelinePlayheadTests.APlayedFrameStopsExactlyOnAPausePoint`, `TimelinePlayheadTests.PlayingBackwardsStopsOnThePointToo`, `TimelinePlayheadTests.ALoopingTimelineStopsInEveryIteration`, `TimelinePlayheadTests.UnderAPlaybackEaseAPointStopsWhereItsChildrenAre`, `TimelinePlayheadTests.UnderANegativeLoopDelayAPointStopsOnlyInTheIterationsThatReachIt`, `TimelinePlayheadTests.ACallbackThatMovesThePlayheadOnThePointsTickIsNotPaused`
- **CORE-TIMELINE-063** — A pause point the playhead rests on shall not stop it, so `Resume`, `Play` and `Reverse` move on. Seeks, scrubs, `TweenTo` and a parent's sync shall pass through pause points.
  - Tests: `TimelinePlayheadTests.ResumingLeavesThePointItRestsOn`, `TimelinePlayheadTests.SeeksScrubsAndTweenToPassThroughPausePoints`
- **CORE-TIMELINE-064** — `AddPause` shall resolve its position as `Call` does, at the end by default, and extend `IterationDuration` to a point past the end.
  - Tests: `TimelinePlayheadTests.APointPastTheEndExtendsTheTimeline`

### Controls

- **CORE-TIMELINE-033** — `Remove`, given a `PropertyKey` or null for every property, shall remove the targets' tweens from this timeline's children only (CORE-COMPOSITION), without notifying the adapters.
  - Tests: `TimelineCallbacksTests.RemoveNestedAnimations`, `UtilsTargetsTests.RemoveTargetsFromTimeline`
- **CORE-TIMELINE-034** — When `Remove` unlinks children, the timeline's `Duration` shall stay as it was, and its `IterationDuration` shall shrink to the survivors and pause points, or stay too while its `IterationCount` is above 1.
  - Tests: `TimelineCallbacksTests.RemoveNestedAnimations`, `TimelinePlayheadTests.APointPastTheEndExtendsTheTimeline`, `UtilsTargetsTests.ALoopingTimelineKeepsItsLoopsAfterRemove`
- **CORE-TIMELINE-035** — `Stretch` shall stretch every child by the same factor and scale every label and pause point. It shall scale the offset of every child, a child of `Constants.MinValue` duration included, by that factor, even when the child's stretched duration rounds to its current one. On a timeline whose `Duration` is 0, one nothing was added to, it shall do nothing, labels included.
  - Tests: `ControlsTests.StretchATimeline`, `ControlsTests.StretchingAnEmptyTimelineDoesNothing`, `ControlsTests.StretchATimelineScalesKeyframeDelaysOfAnimationChildren`, `TimelinePlayheadTests.StretchScalesPausePoints`, `ControlsTests.StretchATimelineInSmallStepsScalesASetterChildsOffset`
- **CORE-TIMELINE-036** — `Refresh` shall refresh every animation child (CORE-ANIMATION).
  - Tests: `ControlsTests.RefreshATimeline`
- **CORE-TIMELINE-037** — `Revert` shall revert the timeline and then every child, last first, so each target gets its original values back.
  - Tests: `ControlsTests.RevertATimeline`
- **CORE-TIMELINE-038** — Canceling, completing or resetting the timeline shall apply to every child.
  - Tests: `ControlsTests.CancelATimeline`, `ControlsTests.CompleteATimeline`, `ControlsTests.ResettingATimelineShouldSetItsValuesBackToTheirInitialStates`
- **CORE-TIMELINE-039** — `Children` shall enumerate the children in the order they were added, without allocating, and be empty on a timer that is not a timeline.
  - Tests: `IntrospectionTests.ChildrenAndTweensEnumerateInOrderWithoutAllocating`
- **CORE-TIMELINE-040** — When a child's callback removes a later child's targets mid-tick, the remaining children shall keep rendering that frame.
  - Tests: `TimelinesTests.RemovingTheNextChildsTargetFromAChildCallbackKeepsTheRestRendering`

### Internal hooks

- **CORE-TIMELINE-050** — On every render that is not internal, muted or not, the timeline shall tell a child that has the playhead hook the child's time and whether the engine played the timeline there rather than a seek, reset or revert; when it enters an iteration that plays forwards, it shall first tell each such child, last first and before any child renders, a time of negative infinity.
  - Tests: `TimelineCallbacksTests.ThePlayheadHookHearsMutedSeeksAndTellsAPlayedTickFromOne`, `TimelineCallbacksTests.ANewIterationReachesThePlayheadHooksLastFirstAndBeforeAnyChildRenders`
- **CORE-TIMELINE-051** — When `Pause`, `Resume` or `Cancel` acts on a timer, it shall call its state hook, with `Canceled` already set for a cancel; when the timer ends by itself, it shall call the hook only for the engine's cancel, with `Completed` set.
  - Tests: `TimelineCallbacksTests.TheStateHookHearsPauseResumeAndCancelButNoPauseAtTheEnd`

### Defaults

- **CORE-TIMELINE-041** — When `Composition` is not set, the timeline shall compose children against its state (true).
  - Tests: `TimelinesTests.TimelineValues`
- **CORE-TIMELINE-042** — When `PlaybackEase` is not set, the timeline shall use the engine defaults' `PlaybackEase`.
  - Tests: `TimelinesTests.PlaybackEaseDefaultsToTheEngineDefaults`
- **CORE-TIMELINE-043** — When `OnRender` is not set, the timeline shall use the engine defaults' `OnRender`.
  - Tests: `TimelinesTests.OnRenderDefaultsToTheEngineDefaults`

## Invariants

- `IterationDuration` is at least the end of every child added since the last `Remove`, and at least every pause point.
- `Labels` hold raw times on the timeline: seeking to one lands on it only when no `PlaybackEase` or `Reversed` reshapes the playhead.
- Children are linked in insertion order, not in time order.

## Edge cases

- Any string starting with `"<"` reads as a previous-child position, whatever follows the angle brackets.
- A child placed earlier than existing children still extends nothing; one placed past the end extends the timeline.
- A `Stagger` used as a group position caches its start offset on first use, so reusing it on another timeline or group keeps the first offset (CORE-STAGGER).
- A synced timer keeps its own `ImmediateRender`: the timeline's decides only when the timer is first driven.
- The start pass seeks a synced timer to its start through `CurrentTime`, unmuted: a synced timeline still waiting for its own pass makes it then, and a timer moved before it was synced fires what that seek crosses.
- A child with `ImmediateRender` false resolves its from values when it is added, unlike a root animation, which resolves them when its property is reached (CORE-ANIMATION).
- `TweenTo` on a looping timeline lands in the first iteration, as `Seek(label)` does.
- A pause point at 0 or at the end stops nothing beyond what the end does.
- An iteration a negative `LoopDelay` cuts short does not stop at a pause point past the cut.
- A callback that moves the playhead on the frame that reaches a pause point leaves the timeline playing, without that point's `onPause` (CORE-CALLBACKS-046).
- A crossing inside one frame that returns before the frame ends, under a non-monotone `PlaybackEase`, is not seen.
- A synced timeline's pause points do not stop it or its parent: only the engine's played frames check them.
- `Refresh` reaches animation children only; a synced timer is driven through an animation child, so it is covered.

## Threading and lifetime

- The timeline and its children share the timeline's engine and thread. Children are not scheduled on the engine; the timeline ticks them.
- A child holds its parent; revert and cancel cascade to children.

## Reduced motion

- A timeline has no reduced form of its own: each child picks its own `WhenReduced`, and `ReduceAll` collapses each animation child and places every child, `Call` and label at 0 (`ReducedMotionTests.ATimelineChildPicksItsOwnReducedForm`, `ReducedMotionTests.ReduceAllCollapsesTimelineChildren`, `ReducedMotionTests.ReduceAllCollapsesTimelinePositions`). Plain timers keep their durations.
- `TweenTo` lands at once, as every reduced animation does (`TimelinePlayheadTests.UnderReduceAllTweenToLandsAtOnce`).
- Under `ReduceAll`, pause points sit at 0 with every position and never stop a timeline.

## Allocation

- Adding a child allocates the child, however many came before it (`AllocationTests.AddingATimelineChildAllocatesTheSameHoweverManyCameBefore`): the internal renders that place it hold each earlier tween's numbers, and only a value read to chain off is composed. A discrete, `Additive` or `Offset` tween, or one with a `TextModifier`, composes on every internal render. Ticking a timeline, loop boundaries included, allocates nothing beyond its children's rendering (`AllocationTests.TimelineTicksWithoutAllocatingAcrossItsLoopBoundary`); `Children` enumerates without allocating.
- Adding pause points allocates. Ticking a timeline with pause points, stops included, and the start pass allocate nothing (`AllocationTests.StoppingAtPausePointsAndTheStartPassAllocateNothing`).

## Provenance

- An unknown label throws, where upstream places a bare one at the timeline's end and one before an operator at NaN (see "Unknown labels throw").
- `Set` copies its params, where upstream writes `duration` and `composition` into the caller's object (see "`Set` never mutates its params").
- `Set` copies its parameters instead of mutating them, because parameters are immutable init-only records.
- `Revert` reverts its children; upstream passes the method without calling it, so its children keep their animated values.
- `Sync` accepts Presto timers only, not WAAPI animations, which the core has no counterpart for.
- The zero-duration shift reads the resolved duration, where upstream reads only a numeric `duration` parameter, so a zero through the defaults or a function also lands on its position (see "A zero-duration animation is shifted once built").
- Child lists survive a callback unlinking a sibling: upstream's loop can drop every remaining child when a callback unlinks the cached next one (see CORE-ENGINE).
- The start pass replaces upstream's manual `.init()`, which an autoplaying timeline needs there to show its children's starts (see "A timeline writes its children's starts before its first frame, without being asked").
- `TweenTo`, `TweenFromTo` and `AddPause` come from GSAP's `tweenTo`, `tweenFromTo` and `addPause`, not anime.js.
- `Sync` spans extend upstream's `sync`, which drives the synced timer from 0 to its duration only (see "`Sync` takes a span, not a direction flag").
- `Stretch` moves every child, where upstream's skips a child whose stretched duration rounds to its current one (see "A timeline stretches each child by its own factor, whatever the child's duration rounds to").

## Decisions

- **Child loops survive a callback unlinking a sibling.** See CORE-ENGINE.
- **Params are init-only records with a key indexer.** See CORE-ANIMATION.
- **Labels are handles, positions stay one type.** `TimelineLabel` is its own type with a `Name` and an implicit conversion to `TimelinePosition`; arithmetic yields a `TimelinePosition`. Reason: a handle reads as a label at call sites, can be stored and seeked to and passed as a stagger start (`Start = label.Name`), while `Add` keeps one position parameter type. Rejected: making a label a bare `TimelinePosition` (loses the name); a `CallerArgumentExpression`-named label (unreliable on `out var`).
- **`Labels` is a read-only view.** Only `Label` adds a label and only `Stretch` moves one. Reason: a dictionary an app could write to made its type and its lack of checks a promise, and `Label` already places a label, relative positions included. The view wraps the dictionary, since a dictionary typed as an interface can be cast back.
- **The `out` overload places and names a label in one call.** `Label(name, out label, position)` keeps the fluent chain unbroken; the declared-first `Label(TimelineLabel, position)` serves labels stored as fields. There is no implicit `string` → `TimelineLabel` conversion. Reason: it would make `Label("x", 0)` ambiguous between the two overloads.
- **Typed positions resolve exactly as their string twins.** `label + n` is `"label+=n"`, `PreviousEnd - n` is `"<-=n"`, `End + n` is `"+=n"`, and a typed label not on the timeline throws like an unknown string label (CORE-TIMELINE-016). Successive `+`/`-` fold into one offset. Reason: one resolution rule; the `out` overload makes an unplaced label rare.
- **`+`/`-` on a string position add to its resolved time.** `(TimelinePosition)"L" + 10` resolves the string as before, then adds the folded offset, so it equals `"L+=10"`. Reason: one rule for every anchor (resolve, then add the offset), and the string parse path stays untouched. Rejected: rewriting the string (allocates, and has no meaning for `"*=2"`).
- **Unknown labels throw.** A position naming a label the timeline does not have throws `ArgumentException` when the child is added, in every form. Reason: a mistyped label otherwise placed the child at the end silently (or at NaN upstream, before an operator), a mistake that showed only as a mistimed sequence. Rejected: upstream's end fallback, kept earlier for the operator form too.
- **`TimelineParams.ImmediateRender` wins over the timeline's `Defaults`.** Reason: it is the more specific of the two, and a plain member reads as the timeline's own setting. It is read beside the defaults, not merged into them. Reason: merging would copy the engine's defaults, which a timeline without `Defaults` reads live (CORE-SCOPE-010).
- **`Set` never mutates its params.** `Timeline.Set` adds a copy with the setter's duration and `Replace` composition. Reason: upstream's `.set()` writes both into the caller's object, so reusing it for a later `.add()` quietly made that a setter too. Rejected: upstream's mutation.
- **`Seek(TimelineLabel)` seeks to the label's raw time and throws for an unknown label.** It is `Seek(Labels[label.Name], muteCallbacks)` returning the timeline, and a label not on the timeline throws `KeyNotFoundException`, as the `Labels` lookup it replaces does. Reason: seeking to a section is what labels are kept for, and a seek has no upstream end-fallback to stay consistent with; silently seeking to the end would hide the mistake. Rejected: `TimeOf(TimelinePosition)` (resolving relative anchors like `PreviousEnd` at seek time has no clear meaning once children are added); seeking to the end for an unknown label.
- **Unset timeline parameters compose and inherit.** Without `Composition` a timeline composes its children, and without `PlaybackEase` or `OnRender` it takes the engine defaults' (CORE-TIMELINE-041 to 043). Reason: overlapping children that animate one property then hand it over in order, as separate animations would; the ease and render callback fall back to the defaults like every other timer parameter.
- **`Timeline.Remove` keeps `Duration`.** `Remove` shrinks `IterationDuration` to the surviving children but leaves `Duration` as it was, so the timeline still runs to its old end (CORE-TIMELINE-034). Reason: kept from upstream and pinned by the ported `TimelineCallbacksTests.RemoveNestedAnimations`; changing it rewrites a ported timing test, which belongs in a timing change of its own. A timeline that repeats keeps its `IterationDuration` as well. Reason: a shorter iteration inside the same duration means more iterations, so a 4 × 500 ms timeline cut to 200 ms wrapped nine times and stopped at 81 of 100. Rejected: shrinking `Duration` too, which for a running loop moves the playhead into another iteration.
- **A zero-duration animation is shifted once built.** An animation whose resolved duration is zero (explicit, from the defaults, a function, or collapsed by `ReduceAll`) is shifted by `Constants.MinValue` once built; a plain timer is shifted before. Reason: a function's value is per target and only the built child knows it, and calling it early would run user code twice.
- **`ReduceAll` collapses timeline positions.** See CORE-REDUCED.
- **What a timeline plays but cannot seek reaches it through two internal hooks.** One on the child hears every render, the other on the timeline hears pause, resume and cancel (CORE-TIMELINE-050, -051). Reason: `Call` is silent in a muted seek and cannot tell a seek from play, `Pause` and `Resume` reach no child, and a natural end cancels the children, so their cancel does not mean the user canceled. The hooks are internal because their one user is the particle effects of the UI package. Rejected: a public child type or callbacks, which would be API for one caller; a tween that writes the child's time, which is not written again once past its end, so completing a running effect would go unnoticed.
- **A timeline writes its children's starts before its first frame, without being asked.** Reason: `ImmediateRender` defaults to true so that from values and staggered entrances never flash the state before them (CORE-ANIMATION), and a timeline child broke that promise unless the caller knew to call `Init()`; three samples needed a seek to the end and back. Rejected: upstream's manual `.init()` alone, kept as the synchronous form but not the only one; writing at each `Add`, quadratic in the children, with a later child's start overwriting an earlier one's until the end; a new `TimelineParams` flag, since `ImmediateRender` already says it.
- **The pass waits for the first played frame or seek.** It runs before the timeline's first render that is not internal since it was created or rewound, and never after the playhead has moved (CORE-TIMELINE-056, -057). The engine finds it through one field per running root, which later per-frame timeline work shares. Reason: a chain has no end the library can see, so the first render is the earliest point every child is known, and rewinding a timeline that has moved would re-fire its `Call`s on the next frame. Rejected: running it for children added to a playing timeline.
- **Adding a child renders only what it can chain off.** A new child reads earlier ones only through the tweens of its own target and property, so the others stay at the start the previous add left them at; any render or change of the timeline or a child has the next add render and rewind them all. A reversed or alternating timeline, or one holding a reversed or alternating child or one that ends before the timeline starts, always renders them all, because there a child can keep the value an earlier add left. Reason: rendering every child at every add made building quadratic in the children. A value read from a sibling that the render at the new child's position does not write, such as one that starts later or a looping child's keyframe not reached in that iteration, is a leftover, and no longer depends on where unrelated children were added, and a seeded `ScrambleText` draws its in-between characters in another order. Rejected: deferring the rewind to the first read, since every public member of the timeline and its children would have to trigger it.
- **The pass is `Init`'s, so `ImmediateRender` decides each child.** It writes what the rewind of `Init`, `Reset` and `Restart` writes, skipping a child whose `ImmediateRender` is false (CORE-TIMELINE-053), so that child is untouched until the playhead reaches it, as upstream's autoplaying timeline without `.init()` leaves it (CORE-ANIMATION-067). It renders the children alone, muted, without `Init`'s render at the end first, and a tween that takes its property over from an outside animation sits it out. Reason: one rule for every rewind; ticking the timeline would move its playhead and reach the children's playhead hooks, the render at the end would drive a synced timer through its whole span, firing its callbacks and starting its effects, and the outside animation still owns the property until the takeover (CORE-COMPOSITION). Rejected: calling `Init` from the first frame, which rewinds the playhead and resets the paused state.
- **`Sync` takes a span, not a direction flag.** `Sync(synced, from, to, …)` drives any section of the synced timer, either way, at a pace of its own, and `Sync(synced, position)` is its 0-to-duration case. Reason: one overload covers backwards, a section and a pace. Rejected: `reversed: true`, which covers only playing the whole timer back; tweening `"CurrentTime"` by name, which is a string and does not pause the timer.
- **Spans and `TweenTo` default to the distance as their duration, without `Speed`.** Reason: upstream's `sync` gives the child the synced timer's duration whatever its playback rate, and one rule serves every drive of a playhead. Rejected: dividing by the driven timer's `Speed`, which would change `Sync`'s default.
- **`TweenTo` returns an animation of `CurrentTime` (GSAP's `tweenTo`), rather than playing the timeline to a one-shot stop.** It is a root animation on the timeline's engine, created as `Presto.Animate` creates one, with `Replace` composition. Reason: an ease and a duration of its own, `Then()`, cancel and scope revert come for free, and `Replace` makes a second call take over smoothly. Rejected: `PlayTo(label)`, which plays only at the timeline's own pace and would be a second spelling of a linear `TweenTo`.
- **`TweenTo` takes a `TimelinePosition` and lands where `Seek` does.** Reason: one resolution rule with children and labels (CORE-TIMELINE-016, -044), and `End` comes free; it lands on the raw time, as `Seek(label)` does. Rejected: label-only overloads.
- **Pause points stop played frames exactly, at the iteration time of their children.** Without a `PlaybackEase` the stop's time is closed-form per iteration, reversal and alternation flipping it; with one it is found by bisection inside the frame, allocation-free. Reason: a step-through must hold on the frame a seek there shows, whichever way it plays; GSAP's `addPause` renders at the pause too. Rejected: `Call(t => t.Pause())`, which overshoots by up to a frame, so children just past the point begin; raw-time points like labels, which stop at the mirror image when played reversed.
- **Seeks pass through pause points.** Only the frames the engine plays check them. Reason: a scrub, a `TweenTo` or a parent's sync would stick at every point, and GSAP's pauses stop playback, not time set by hand. Rejected: pausing on any crossing.
- **The point the playhead rests on does not stop it.** The frame's span starts after the playhead, and a stop within a relative 1e-12 of it counts as where the playhead rests, so the rounding of a delay or of `Alternate`'s mirrored seek cannot stop it again where it stands. Reason: `Resume`, `Play` and `Reverse` from a pause must move, decided by position so it holds however long the pause lasts and whatever seeks happen in it. Rejected: a skip flag that the next frame clears.
- **Pause points are not children.** A sorted list on the timeline, allocated by the first `AddPause`, holds each point's time and `onPause`; `FitChildren` and `Remove`'s shrink count them, `Stretch` scales them. Reason: a child is crossed by seeks and has callbacks of its own, while a point needs neither, only its time and `onPause`. Rejected: a zero-duration child marked as a pause, GSAP's representation.
- **Stretching an empty timeline does nothing.** Reason: no factor takes a duration of 0 to another, and dividing by it made the iteration duration NaN, which spread to the clock and to every value of the children added later; upstream has the same arithmetic. Rejected: throwing, since the timeline may be filled later; remembering the duration for the children to come, which `Add` would have to rescale one by one.
- **A timeline stretches each child by its own factor, whatever the child's duration rounds to.** It runs the body of `Stretch` on every child with the timeline's factor, skipping the early return that a stretch to the child's current duration takes. Reason: a setter's 1e-11 duration rounds back to itself under any factor below 1.5, so the small steps of a dragged duration slider left setters at their old offsets while the rest of the timeline stretched around them; upstream has the same early return. Rejected: dropping the early return from `Stretch` itself, which would make a stretch to the current duration move a timeline child.
- **No typed `*=`.** Multiplication stays string-only. Reason: rarely used, and it composes poorly with folded offsets (`(label + 100) * 2` has no string twin).

## Non-goals

- No XAML authoring of timelines: multi-step sequences usually need code-side targets and state that markup cannot see.
- No nesting of a `Timeline` as a direct child; a timeline is synced in through `Sync`.

## Open items

None.
