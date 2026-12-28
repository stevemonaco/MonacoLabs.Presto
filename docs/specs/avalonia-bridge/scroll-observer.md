---
id: BRIDGE-SCROLLOBSERVER
title: Scroll observer
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto.Events
sources:
  - MonacoLabs.Presto.Avalonia/Events/ScrollObserver.cs
  - MonacoLabs.Presto.Avalonia/Events/ScrollObserverParams.cs
  - MonacoLabs.Presto.Avalonia/Events/ScrollContainer.cs
  - MonacoLabs.Presto.Avalonia/Events/ScrollThreshold.cs
  - MonacoLabs.Presto.Avalonia/Events/ScrollSync.cs
  - MonacoLabs.Presto.Avalonia/Events/ScrollSnap.cs
  - MonacoLabs.Presto.Avalonia/Events/ScrollWriter.cs
  - MonacoLabs.Presto.Avalonia/Gestures/PressWatcher.cs
  - MonacoLabs.Presto.Avalonia/PrestoAvalonia.Scroll.cs
types:
  - ScrollObserver
  - ScrollObserverParams
  - ScrollContainer
  - ScrollSnap
  - ScrollSync
  - ScrollThreshold
tests:
  - ScrollObserverTests
  - ScrollPinTests
  - ScrollSnapTests
  - PressWatcherTests
  - ScrollSpikeTests
  - MotionValueSourceTests
  - ScrollStoryPageTests
  - ScopePruningTests
  - ParallaxScrollTests
upstream:
  - src/events/scroll.js
  - tests/suites/scroll.test.js
depends:
  - BRIDGE-INIT
  - BRIDGE-TRANSFORMS
  - BRIDGE-SCROLL
  - CORE-TIMER
  - CORE-ANIMATION
  - CORE-TIMELINE
  - CORE-UTILS
  - CORE-SCOPE
  - CORE-MOTIONVALUE
  - CORE-EASEPARSER
---

# Scroll observer

## Purpose

Initially ported from anime.js `onScroll`: a `ScrollObserver` watches a control crossing enter and leave thresholds of its `ScrollViewer`, reports the crossings through callbacks and drives a `Link`ed timer, animation or timeline by playback methods or by seeking it to the scroll progress. On top of that it adds GSAP ScrollTrigger's pin (with spacing) and snap. The observers of one scroller share a `ScrollContainer`, which `Scroll.Speed` parallax, `Parallax` scenes, the `Scroll` edge cues, `PrestoAvalonia.ScrollValue` and `PrestoAvalonia.ScrollRemainingValue` also use (BRIDGE-SCROLL, BRIDGE-PARALLAX, BRIDGE-FOLLOW). Also specifies `PrestoAvalonia.OnScroll` and `PrestoAvalonia.RefreshScroll`.

## Requirements

### Creation and resolution

- **BRIDGE-SCROLLOBSERVER-001** — When `OnScroll` is called with no parameters, the observer shall use the default of every parameter.
  - Tests: `ScrollObserverTests.AnObserverWithoutATargetTakesTheLinkedAnimationsControl`
- **BRIDGE-SCROLLOBSERVER-002** — When an observer is created inside an ambient scope, the scope shall register it, so reverting the scope reverts it.
  - Tests: `ScrollObserverTests.AnObserverCreatedInsideAScopeRevertsWithIt`
- **BRIDGE-SCROLLOBSERVER-003** — The observer's `Id` shall be `ScrollObserverParams.Id` when set, and otherwise the number of observers created in the process so far, counting this one.
  - Tests: `ScrollObserverTests.TheObserverKeepsTheSuppliedId`
- **BRIDGE-SCROLLOBSERVER-004** — When `Container` is set, or the target already has a `ScrollViewer` ancestor, the observer shall join that scroller's shared `ScrollContainer` inside `OnScroll`, before it is `Ready`.
  - Tests: `ScrollObserverTests.CompletingTheResizeTickerBeforeTheObserverResolvesDoesNotThrow`
- **BRIDGE-SCROLLOBSERVER-005** — The observer shall resolve its target and container and measure its bounds on the next engine tick, not inside `OnScroll`; until then `Ready` is false and `Refresh` does nothing.
  - Tests: `ScrollObserverTests.RefreshBeforeTheObserverResolvesDoesNothing`
- **BRIDGE-SCROLLOBSERVER-006** — When no `Target` is set, the observer shall watch the first `Control` target of the linked `Animation`, or the first `Control` target among a linked `Timeline`'s child animations, read when `Link` is called, so children added to a linked `Timeline` afterwards are not seen.
  - Tests: `ScrollObserverTests.AnObserverWithoutATargetTakesTheLinkedAnimationsControl`, `ScrollObserverTests.AnObserverWithoutATargetTakesTheLinkedTimelinesFirstControl`
- **BRIDGE-SCROLLOBSERVER-007** — When the target is not loaded at resolution, the observer shall wait for its `Loaded` event and resolve then, finding its `ScrollViewer` ancestor at that point.
  - Tests: `ScrollObserverTests.AnObserverOfAnUnlaidOutTargetResolvesOnceItLoads`
- **BRIDGE-SCROLLOBSERVER-008** — The observer shall throw `InvalidOperationException` for a missing target or `ScrollViewer` from `OnScroll` when a loaded `Target` has no `ScrollViewer` ancestor and no `Container` is set, and from `Link` when an unresolved observer is left with no target or with such a target; otherwise from its resolution, at the target's `Loaded` or, for an observer never linked and without a target, on its first engine tick.
  - Tests: `ScrollObserverTests.ALoadedTargetOutsideAScrollViewerThrowsFromOnScrollAndLink`, `ScrollObserverTests.LinkingAnObjectWithNoControlThrowsFromLink`
- **BRIDGE-SCROLLOBSERVER-009** — When `Link` is called on an observer whose parameters name no target, resolved or not, the observer shall switch to the linked object's first control and refresh.
  - Tests: `ScrollObserverTests.LinkingAgainAfterResolutionSwitchesToTheNewLinkedControlAndRemeasures`

### Thresholds and bounds

- **BRIDGE-SCROLLOBSERVER-010** — When not set, `Axis` shall be `Vertical`, `Repeat` true, `Enter` `"end start"` (the container's end meeting the target's start) and `Leave` `"start end"`.
  - Tests: `ScrollObserverTests.RefreshUpdatesTheBounds`, `ScrollObserverTests.RepeatFalseRevertsTheObserverAfterCompletion`
- **BRIDGE-SCROLLOBSERVER-011** — When `Axis` is `Horizontal`, the observer shall measure and read the horizontal offset, extent and sizes instead of the vertical ones.
  - Tests: `ScrollObserverTests.TheHorizontalAxisWatchesTheHorizontalOffset`
- **BRIDGE-SCROLLOBSERVER-012** — A threshold string shall be read as the container half followed by the target half; a missing target half shall default to the target's start for `Enter` and its end for `Leave`, and a `double` threshold shall be a container half in pixels.
  - Tests: `ScrollObserverTests.AKeywordThresholdIsMeasuredAgainstTheContainerSize`, `ScrollObserverTests.ABareNumberThresholdIsPixels`
- **BRIDGE-SCROLLOBSERVER-013** — Each half shall map `start`/`top`/`left`/`min` to 0, `end`/`bottom`/`right`/`max` to 100%, `center` to 50%, a percentage to that fraction of the container's viewport (container half) or the target's size (target half), and any other number to pixels, ignoring a unit other than `%`.
  - Tests: `ScrollObserverTests.AKeywordThresholdIsMeasuredAgainstTheContainerSize`, `ScrollObserverTests.APercentageThresholdIsThatFractionOfTheContainerSize`, `ScrollObserverTests.ABareNumberThresholdIsPixels`
- **BRIDGE-SCROLLOBSERVER-014** — When a half carries a relative operator (`"bottom-=100"`), the observer shall apply it to the value of the part before the operator.
  - Tests: `ScrollObserverTests.ARelativeOperatorMovesTheThresholdOffTheKeyword`
- **BRIDGE-SCROLLOBSERVER-015** — A container half of `max` shall move the threshold so the target never enters before scroll 0, and `min` so it never leaves past the last scroll position; with a relative operator, `min` and `max` shall keep whichever of the moved and the clamped value lies further inside.
  - Tests: `ScrollObserverTests.MaxClampsTheEnterThresholdToWhatTheContainerCanScroll`, `ScrollObserverTests.MinClampsTheLeaveThresholdToWhatTheContainerCanScroll`
- **BRIDGE-SCROLLOBSERVER-016** — The observer shall set `Offset` to the target's layout position in the scrolled content, `OffsetStart` to enter-target + `Offset` − enter-container, `OffsetEnd` to leave-target + `Offset` − leave-container, and `Distance` to `max(OffsetEnd − OffsetStart, 0)`, each threshold half rounded to a whole pixel.
  - Tests: `ScrollObserverTests.RefreshUpdatesTheBounds`
- **BRIDGE-SCROLLOBSERVER-017** — While measuring, the observer shall hold the linked object at time 0 without callbacks and restore its time afterwards, so the animation it drives cannot move its own thresholds.
  - Tests: `ScrollObserverTests.MeasuringHoldsTheLinkedAnimationAtItsStartWithoutCallbacksAndRestoresItsTime`
- **BRIDGE-SCROLLOBSERVER-018** — `Refresh` shall re-read `Axis`, `Repeat`, `Enter`, `Leave` and `Pin`, measure again and re-evaluate the scroll position.
  - Tests: `ScrollObserverTests.RefreshUpdatesTheBounds`
- **BRIDGE-SCROLLOBSERVER-019** — When the scroller's viewport or extent changes, its container shall refresh every `Ready` observer 250 ms (× `Globals.TimeScale`) after the last such change, invoking each one's `OnResize` after its refresh.
  - Tests: `ScrollObserverTests.OnResizeFiresOnEveryContainerRefresh`, `ScrollStoryPageTests.AResizeMidScrollReMeasuresThePinWithoutMovingTheScrubOffTheScroll`
- **BRIDGE-SCROLLOBSERVER-020** — `RefreshScroll` shall perform that refresh at once, and do nothing for a scroller no observer watches.
  - Tests: `ScrollObserverTests.RefreshScrollRemeasuresEveryObserverOfTheScrollerAtOnce`

### Scroll state

- **BRIDGE-SCROLLOBSERVER-021** — The container shall hold the scroller's offset rounded to whole pixels in `ScrollX`/`ScrollY`, updated in every offset change notification.
  - Tests: `ScrollObserverTests.TheHorizontalAxisWatchesTheHorizontalOffset`
- **BRIDGE-SCROLLOBSERVER-022** — While awake (024), the container shall sample `Velocity` (pixels per millisecond, rounded to 5 decimals) and `BackwardX`/`BackwardY` at 30 fps, changing an axis's backward flag only when that axis moved; a first observer's first sample shall measure from the offset at its registration, not from the last sample taken before it.
  - Tests: `ScrollObserverTests.TheEngineIdlesAfterTheWakeWindowAndWakesOnTheNextScroll`, `ScrollObserverTests.TheEnterAndLeaveCallbacksFireInBothDirections`, `ScrollObserverTests.ScrollingWithoutObserversDoesNotWakeTheEngine`
- **BRIDGE-SCROLLOBSERVER-023** — `Progress` shall be `(Scroll − OffsetStart) / Distance` clamped to 0–1 and rounded to 6 decimals, and 0 when `Distance` is 0.
  - Tests: `ScrollObserverTests.TheHorizontalAxisWatchesTheHorizontalOffset`, `ScrollObserverTests.ASyncedObserverSeeksTheLinkedAnimationToTheScrollProgress`
- **BRIDGE-SCROLLOBSERVER-024** — While at least one observer is registered, the container shall evaluate its observers every frame for 500 ms (× `Globals.TimeScale`) after the last offset change and after its first observer registers, then pause both the evaluation ticker and the 30 fps data timer so the engine can idle. With no observer registered, an offset change or refresh shall start neither.
  - Tests: `ScrollObserverTests.TheEngineIdlesAfterTheWakeWindowAndWakesOnTheNextScroll`, `ScrollObserverTests.ScrollingWithoutObserversDoesNotWakeTheEngine`
- **BRIDGE-SCROLLOBSERVER-025** — While either axis is moving backward, the container shall evaluate its observers in reverse registration order.
  - Tests: `ScrollObserverTests.ObserversAreEvaluatedInReverseOrderWhileScrollingBackward`
- **BRIDGE-SCROLLOBSERVER-026** — `IsInView` shall be true only while `OffsetStart < Scroll < OffsetEnd`.
  - Tests: `ScrollObserverTests.TheEnterAndLeaveCallbacksFireInBothDirections`
- **BRIDGE-SCROLLOBSERVER-027** — `ProgressValue` shall be a `MotionValue` assigned `Progress` on every evaluation and left at its last value once the observer reverts.
  - Tests: `MotionValueSourceTests.ProgressValueMatchesTheObserverAcrossItsThresholds`, `MotionValueSourceTests.ObserverAndDraggableValuesFreezeOnRevert`

### Callbacks

- **BRIDGE-SCROLLOBSERVER-028** — When the target comes into view, the observer shall invoke `OnEnter` and then `OnEnterForward` or, while moving backward, `OnEnterBackward`.
  - Tests: `ScrollObserverTests.TheEnterAndLeaveCallbacksFireInBothDirections`, `ScrollStoryPageTests.EveryNamedThresholdReportsBothCrossingsInBothDirections`
- **BRIDGE-SCROLLOBSERVER-029** — When the target goes out of view, the observer shall invoke `OnLeave` and then `OnLeaveForward` or, while moving backward, `OnLeaveBackward`.
  - Tests: `ScrollObserverTests.TheEnterAndLeaveCallbacksFireInBothDirections`
- **BRIDGE-SCROLLOBSERVER-030** — When the scroll position lands exactly on a threshold before the target has ever entered, the observer shall run the enter callbacks once without setting `IsInView`.
  - Tests: `ScrollObserverTests.LandingExactlyOnAThresholdBeforeEverEnteringRunsTheEnterCallbacksOnceWithoutBeingInView`
- **BRIDGE-SCROLLOBSERVER-031** — The observer shall invoke `OnUpdate` on every evaluation while in view, on the evaluation that leaves the view, and on any evaluation that changes a seeking sync's progress.
  - Tests: `ScrollObserverTests.TheEnterAndLeaveCallbacksFireInBothDirections`
- **BRIDGE-SCROLLOBSERVER-032** — Within one evaluation, the observer shall run the enter callbacks, then the seek and `OnUpdate`, then the leave callbacks, then the completion check.
  - Tests: `ScrollObserverTests.AnEvaluationRunsTheEnterCallbacksThenUpdateThenTheLeaveCallbacksThenTheCompletion`, `ScrollObserverTests.ASeekingSyncSeeksTheLinkedAnimationBeforeOnUpdate`
- **BRIDGE-SCROLLOBSERVER-033** — When progress reaches 1 after rising above 0 since the scroll was last before `OffsetStart`, and the sync has completed (the linked progress was 1 for a seeking sync, the target left the view for a method or eased sync, at once with no sync), the observer shall complete once, invoking `OnSyncComplete` when a sync mode is in force, and complete again only after progress drops below 1.
  - Tests: `ScrollObserverTests.RepeatFalseRevertsTheObserverAfterCompletion`
- **BRIDGE-SCROLLOBSERVER-034** — When `Repeat` is false and the observer completes with no linked object or a completed one, the observer shall revert itself.
  - Tests: `ScrollObserverTests.RepeatFalseRevertsTheObserverAfterCompletion`

### Link and sync

- **BRIDGE-SCROLLOBSERVER-035** — `Link` shall pause the given object, keep it as `Linked` and return the observer.
  - Tests: `ScrollObserverTests.LinkPausesWhatItIsGivenAndKeepsIt`
- **BRIDGE-SCROLLOBSERVER-036** — When the linked object reverts, the observer shall revert with it.
  - Tests: `ScrollObserverTests.RevertingTheLinkedAnimationRevertsTheObserver`, `ScrollPinTests.RevertingTheLinkedAnimationReleasesThePin`
- **BRIDGE-SCROLLOBSERVER-037** — By default (`"play pause"`), the observer shall call the linked object's `Play` on enter and `Pause` on leave.
  - Tests: `ScrollObserverTests.TheDefaultSyncPlaysTheLinkedObjectOnEnterAndPausesItOnLeave`
- **BRIDGE-SCROLLOBSERVER-038** — A method sync shall accept `play`, `pause`, `resume`, `restart`, `reverse`, `alternate`, `complete`, `cancel`, `revert` and `reset` in any case, with one or two names meaning enter and leave, three or four meaning enter-forward, leave-forward, enter-backward and leave-backward, and an unknown or missing name doing nothing.
  - Tests: `ScrollObserverTests.AFourNameSyncRunsItsBackwardPairWhenTheScrollTurnsAround`
- **BRIDGE-SCROLLOBSERVER-039** — When `Sync` is `true`, `"linear"` or `Eases.None`, the observer shall have `SyncSmooth` 1 and seek the linked object to `Duration × Progress` on each update.
  - Tests: `ScrollObserverTests.SyncTrueIsASmoothSyncOfOne`, `ScrollObserverTests.SyncLinearIsASmoothSyncOfOne`, `ScrollObserverTests.ASyncedObserverSeeksTheLinkedAnimationToTheScrollProgress`
- **BRIDGE-SCROLLOBSERVER-040** — When `Sync` is a number below 1, the observer shall move the linked progress each evaluation by `Lerp(.01, .2, smoothing)` of the way to the scroll progress, nudged by .0001 at the ends, and keep the container awake while it converges.
  - Tests: `ScrollObserverTests.SyncANumberIsThatSmoothing`
- **BRIDGE-SCROLLOBSERVER-041** — When `Sync` is an `Ease` or a string `EaseParser.TryParse` accepts as an ease other than `Eases.None`, the observer shall set `SyncEase`, leave `SyncSmooth` null and seek the linked object to the eased progress.
  - Tests: `ScrollObserverTests.SyncAnEaseNameIsAnEasedSync`
- **BRIDGE-SCROLLOBSERVER-042** — When `Sync` is `false`, the observer shall report `Sync` false and never drive the linked object.
  - Tests: `ScrollObserverTests.SyncFalseNeverDrivesTheLinkedObject`

### Pin

- **BRIDGE-SCROLLOBSERVER-043** — When `Pin` is true, the observer shall write `Clamp(Scroll − OffsetStart, 0, Distance)` to the target's `"Y"` shorthand (`"X"` when horizontal) inside the scroller's offset notification, so the target stays put through its range without a frame of lag.
  - Tests: `ScrollPinTests.APinnedTargetStaysPutBetweenItsThresholdsWithoutAFrameOfLag`, `ScrollPinTests.BeforeTheRangeThePinnedTargetScrollsNormally`, `ScrollPinTests.AfterTheRangeThePinnedTargetRidesAtThePinnedDistance`, `ScrollPinTests.TheHorizontalAxisPinsAlongX`
- **BRIDGE-SCROLLOBSERVER-044** — While measuring, the observer shall lift the pin to 0 and re-apply it afterwards; when a refresh changes the axis, it shall revert the old shorthand.
  - Tests: `ScrollPinTests.ARefreshAfterAResizeKeepsThePinWithoutAccumulatingTheSpacer`
- **BRIDGE-SCROLLOBSERVER-045** — While pinned with `PinSpacing` not false, the observer shall set the target's trailing margin (bottom, or right when horizontal) at `Animation` priority to the margin it had when pinning began plus `Distance`.
  - Tests: `ScrollPinTests.PinSpacingPushesTheFollowingContentBackByTheDistance`, `ScrollPinTests.WithoutPinSpacingTheFollowingContentStays`, `ScrollPinTests.ARefreshAfterAResizeKeepsThePinWithoutAccumulatingTheSpacer`
- **BRIDGE-SCROLLOBSERVER-046** — A linked animation of a descendant of the pinned target shall still be seeked by the scroll.
  - Tests: `ScrollPinTests.ALinkedAnimationOfAChildOfThePinnedTargetStillScrubs`, `ScrollStoryPageTests.ThePinnedScrubIsSeekedToTheScrollPositionInBothDirections`

### Snap

- **BRIDGE-SCROLLOBSERVER-047** — When `Snap` is set, every offset change the snap did not write shall cancel a running snap and restart the wait, and the snap shall start once the offset has not changed for `Delay` (default 150 ms × `Globals.TimeScale`).
  - Tests: `ScrollSnapTests.AnIncrementSnapEasesToTheNearestStepOnceSettledLandsExactlyAndLetsTheEngineIdle`, `ScrollSnapTests.AUserScrollMidSnapStopsItAndANewSnapStartsFromThereOnceSettled`
- **BRIDGE-SCROLLOBSERVER-048** — The snap shall not start while any pointer pressed on the scroller (scrollbars included) remains down, one whose press became a touch or pen scroll included; releasing the last of them, even outside the scroller, or losing its capture to anything but that scroll, shall clear the pressed state and restart the snap wait.
  - Tests: `ScrollSnapTests.TheSnapWaitsWhileAPointerIsPressedOnTheScroller`, `ScrollSnapTests.ScrollContainerPointerDownDoesNotStickWhenReleasedOutside`, `ScrollSnapTests.TheSnapWaitsWhileAFingerRestsMidScroll`, `ScrollSnapTests.LosingTheCaptureClearsThePressedPointer`, `PressWatcherTests.EndsOnceOnAReleaseOrALostCapture`
- **BRIDGE-SCROLLOBSERVER-067** — When a touch or pen scroll ends, with inertia or without, the scroller's pressed state shall clear, and the snap shall run once the offset has settled.
  - Tests: `ScrollSnapTests.ATouchScrollThatEndsLetsTheSnapRun`, `ScrollSnapTests.TheSnapWaitsWhileAFingerRestsMidScroll`, `ScrollSnapTests.ATouchScrollOfANestedScrollerThatLeavesTheTreeEndsWithTheFinger`
- **BRIDGE-SCROLLOBSERVER-049** — The snap shall not start while the offset lies outside `[OffsetStart, OffsetEnd]`, while `Distance` is 0, or while a `"ScrollX"`/`"ScrollY"` tween holds the observer's axis (see BRIDGE-SCROLL).
  - Tests: `ScrollSnapTests.NothingSnapsOutsideTheThresholds`, `ScrollToTests.ASnapWaitsForTheScrollToAndSnapsAfterItsDelayOnceItEnds`
- **BRIDGE-SCROLLOBSERVER-050** — The snap target shall be `OffsetStart + map(progress) × Distance` clamped to the scrollable range, with progress taken from the unrounded offset; a double maps to its nearest multiple, a function or `ChainedUtil` to what it returns.
  - Tests: `ScrollSnapTests.AnIncrementSnapEasesToTheNearestStepOnceSettledLandsExactlyAndLetsTheEngineIdle`, `ScrollSnapTests.AFunctionSnapLandsOnWhatTheFunctionReturns`
- **BRIDGE-SCROLLOBSERVER-051** — `ScrollSnap.Labels` shall snap to 0, 1 and each label of a linked `Timeline` as a fraction of its duration, and leave the offset alone when the linked object is not a timeline with a positive duration.
  - Tests: `ScrollSnapTests.LabelSnappingLandsOnTheLinkedTimelinesLabelsFromEitherSide`, `ScrollStoryPageTests.ScrollingThatStopsBetweenTwoLabelsSettlesOnTheNearerOne`
- **BRIDGE-SCROLLOBSERVER-052** — The snap shall ease the offset over `Duration` (default 400 ms × `Globals.TimeScale`) on `Ease` (default `OutQuad`) with `SetCurrentValue`, land exactly on its last frame, and let the engine idle afterwards.
  - Tests: `ScrollSnapTests.AnIncrementSnapEasesToTheNearestStepOnceSettledLandsExactlyAndLetsTheEngineIdle`, `ScrollSnapTests.ASnapTakesAnEaseByName`
- **BRIDGE-SCROLLOBSERVER-069** — When the snap's `Ease` is a `Spring`, the snap shall last the spring's `SettlingDuration`, overriding `Duration` (as CORE-SPRING-031 has it for an animation).
  - Tests: `ScrollSnapTests.ASnapTakesASpringWhichSetsItsOwnDuration`
- **BRIDGE-SCROLLOBSERVER-053** — When an extent shrink clamps the snap's own write, the snap shall treat the change as foreign, stop and snap again within the new range once settled.
  - Tests: `ScrollSpikeTests.ASnapTreatsAClampOfItsOwnWriteAsForeignAndSnapsAgainWithinTheNewRange`
- **BRIDGE-SCROLLOBSERVER-059** — While the observer's engine has `ReducedMotion` or `ReduceAll` set when a snap starts, the snap shall write its target at once, after the usual `Delay`, instead of easing, and let the engine idle afterwards.
  - Tests: `ScrollSnapTests.AReducedSnapJumpsToItsStepOnceSettledAndLetsTheEngineIdle`

### Revert and lifetime

- **BRIDGE-SCROLLOBSERVER-054** — `Revert` shall release the pin and its spacer, cancel the snap, leave its container, set `Reverted` and clear `Ready`; a second call shall do nothing.
  - Tests: `ScrollPinTests.RevertRestoresTheUsersTransformAndMargin`, `ScrollSnapTests.RevertMidSnapStopsIt`
- **BRIDGE-SCROLLOBSERVER-055** — `Revert` shall leave the linked object as it is.
  - Tests: `ScrollObserverTests.RevertLeavesTheLinkedAnimationAsItIs`
- **BRIDGE-SCROLLOBSERVER-060** — Once reverted, the observer shall count as released to the scope it registered with (CORE-SCOPE).
  - Tests: `ScopePruningTests.RevertedBridgeRevertiblesArePrunedFromTheirScope`
- **BRIDGE-SCROLLOBSERVER-056** — When its last observer, scroll value, parallax element, parallax scene and edge cue have left, a container shall detach from its scroller, cancel its timers and leave the registry, so the next user creates a fresh one.
  - Tests: `ScrollObserverTests.RepeatFalseRevertsTheObserverAfterCompletion`, `ScrollObserverTests.RevertingTheLinkedAnimationRevertsTheObserver`, `ParallaxScrollTests.ScrollingASceneDoesNotWakeTheEngineAndDetachingTheHostReleasesTheContainer`
- **BRIDGE-SCROLLOBSERVER-068** — A container's timers shall register with no scope and take no default of the application's or a scope's, so reverting the scope its first user was created in shall leave the evaluation, the wake window and a pending refresh of the others running.
  - Tests: `ScrollObserverTests.RevertingTheScopeOfTheFirstObserverLeavesASmoothedSyncConverging`, `ScrollObserverTests.RevertingTheScopeOfTheFirstObserverKeepsThePendingRefresh`, `ScrollObserverTests.TheEngineIdlesAfterAScrollWhateverTheDefaults`
- **BRIDGE-SCROLLOBSERVER-061** — The scroller-to-container registry shall not keep a scroller alive: a scroller that leaves the tree with unreverted observers shall be collectable with its container and observers.
  - Tests: `ScrollObserverTests.AScrollerDroppedWithAnUnrevertedObserverIsCollectable`
- **BRIDGE-SCROLLOBSERVER-062** — When its resolved target detaches from the visual tree, the observer shall leave its container, release its pin and spacer, cancel its snap, set `Ready` false and clear `Container`, run no callbacks and leave the linked object as it is.
  - Tests: `ScrollObserverTests.ADetachedTargetsObserverIsNotEvaluatedAndReleasesTheScroller`, `ScrollObserverTests.ReattachingResumesAndReportsTheCrossingTheNewPositionImpliesWithNoCallbackAtTheDetach`, `ScrollPinTests.DetachingRestoresTheTransformAndMarginAndReturningPinsAgain`, `ScrollSnapTests.DetachingTheTargetMidSnapStopsIt`
- **BRIDGE-SCROLLOBSERVER-063** — When a suspended observer's target is loaded again, it shall resolve as on creation, joining `Container` or its current `ScrollViewer`, measure and evaluate; once reverted, a later load shall do nothing.
  - Tests: `ScrollObserverTests.ReattachingResumesAndReportsTheCrossingTheNewPositionImpliesWithNoCallbackAtTheDetach`, `ScrollObserverTests.ReattachingUnderAnotherScrollViewerWatchesTheNewOne`, `ScrollPinTests.DetachingRestoresTheTransformAndMarginAndReturningPinsAgain`, `ScrollObserverTests.RevertWhileSuspendedEndsTheObserverAndALaterLoadDoesNothing`
- **BRIDGE-SCROLLOBSERVER-064** — A target detached for good shall be collectable with its suspended observer and its linked object.
  - Tests: `ScrollObserverTests.ATargetDetachedForGoodIsCollectedWithItsObserverAndLinkedAnimation`
- **BRIDGE-SCROLLOBSERVER-065** — While notifying scroll values, parallax elements, parallax scenes or edge cues of an offset, viewport or extent change, removing or detaching an entry from inside its notification shall not throw and shall continue notifying the remaining entries.
  - Tests: `ScrollObserverTests.MutatingScrollContainerListsDuringUpdatesDoesNotThrow`, `ParallaxScrollTests.ASceneClearedWhileItsLayerScrollsLeavesTheOthersMoving`
- **BRIDGE-SCROLLOBSERVER-066** — Removing a scroll value that is no longer registered on the container shall be a no-op rather than throw.
  - Tests: `ScrollObserverTests.RemoveValueIsIdempotentOnMissingValues`

### Defaults

- **BRIDGE-SCROLLOBSERVER-057** (inherited) — When `Pin` is not set, the observer shall not pin its target.
  - Tests: `ScrollObserverTests.WithoutPinOrSnapTheObserverLeavesTheTargetAndTheOffsetAlone`
- **BRIDGE-SCROLLOBSERVER-058** (inherited) — When `Snap` is not set, the observer shall never move the scroller's offset.
  - Tests: `ScrollObserverTests.WithoutPinOrSnapTheObserverLeavesTheTargetAndTheOffsetAlone`

## Invariants

- At most one `ScrollContainer` exists per `ScrollViewer`.
- `Distance >= 0`, `0 <= Progress <= 1`, and `IsInView` implies `OffsetStart < Scroll < OffsetEnd`.
- A pinned target's pin shorthand lies in `[0, Distance]` after every offset notification.
- Snap writes go through the shared per-scroller `ScrollWriter`, which records the owner and the clamped value of each write.

## Edge cases

- A target created during the layout pass of the frame the observer resolves in waits for `Loaded` (007).
- Completing the container's resize ticker before the observer resolves does not throw (`ScrollObserverTests.CompletingTheResizeTickerBeforeTheObserverResolvesDoesNotThrow`).
- An observer can revert itself from inside a callback; the container's loop re-reads its list, so no observer is skipped or run twice. Scroll value, parallax, scene and edge-cue loops use the same index-safe traversal (065), and removing an unregistered scroll value is a no-op (066).
- A pointer pressed inside the scroller and released outside it clears `PointerDown` through its capture, or through the `TopLevel` release handler when it was not captured, and restarts the snap wait (048).
- A nested scroller that leaves the tree mid-scroll ends its gesture where nothing bubbles to the outer scroller. The outer container listens for the end on the nested one, so its `PointerDown` still clears when the finger lifts (067).
- Thresholds that cross give `Distance` 0, so `Progress` is 0 and no snap runs.
- Linking a `Timeline` that has no children yet throws from `Link` (008), since its first control is read then.
- A suspended target loaded again outside any `ScrollViewer`, with no `Container` set, throws from its `Loaded` (008, 063).
- `Sync = 0d` reports `Sync` true but seeks nothing.
- A sync string that is neither a method name nor an ease (for example `"none"`) is a method sync that does nothing.

## Threading and lifetime

- UI thread only. Resolution, evaluation and snapping run on the engine tick; pin updates run in the scroller's `Offset` property-changed notification.
- The container keeps its observers alive through the scroller's event handlers while their targets are attached and until they revert, and only while something else holds the scroller: the registry holds it weakly (061). A suspended observer is held only by its target's handlers, its linked object and its scope (064). A linked object's revert reverts the observer; the observer never reverts the linked object.

## Reduced motion

- The observer follows the user's own scroll and is not affected. Under `ReducedMotion` or `ReduceAll`, read as each snap starts, the snap jumps to its target after its `Delay` (059).

## Allocation

- Evaluation (`HandleScroll`) and pin updates allocate nothing per frame; thresholds are parsed into a shared static `DecomposedValue`. Not covered by an allocation test.

## Provenance

- `Link` replaces upstream's `autoplay: onScroll()`: the linked object is created paused and handed over, with the lifetimes still tied, because `TimerParams.Autoplay` is a `bool?` and cannot take an observer.
- Upstream's `debug` overlay and the function forms of `axis`, `repeat`, `enter` and `leave` are not ported; `Refresh` re-reads the values instead.
- The data timer pauses with the wake window instead of running forever, so the engine can stop the frame source while an idle observer is alive.
- Pin, `PinSpacing` and `Snap` have no upstream counterpart; they follow GSAP ScrollTrigger, since anime.js 4.5.0 has no pinning or snapping. `PinSpacing` grows a margin instead of inserting a spacer element, so the tree is untouched.
- CSS units other than `%` have no equivalent and are read as their bare number.

## Decisions

- **Pin, spacing and snap follow GSAP ScrollTrigger, layered on the ported observer.** They sit on top of `ScrollObserver` without changing its observer behavior, so the observer tests pass unchanged; `Scroll.Speed` and `Scroll.Smooth` likewise follow ScrollSmoother (BRIDGE-SCROLL). Reason: ScrollTrigger and ScrollSmoother are the established models for pinning, snapping, parallax and wheel smoothing, which the observer lacked.
- **The data timer pauses with the wake window.** Reason: the engine then has no children and can stop the frame source while an idle observer is alive. Rejected: upstream's always-running data timer.
- **The wake window opens only for observers.** A container held only by scroll values, parallax elements, parallax scenes or edge cues never starts its evaluation ticker or data timer; registering its first observer opens the window and takes the current offset as the data timer's previous sample. Reason: values, parallax, scenes and cues are written inside the offset notification and read neither `Velocity` nor the backward flags, which are reachable only through an observer's `Container`, so the tickers kept the engine awake for 500 ms after every scroll for nothing. The previous sample is reset because no sample was taken while no observer watched, and the gap would read as one movement.
- **The pin writes its own shorthand inside the `Offset` notification.** The pin owns the target's `"Y"` (or `"X"`) shorthand, so a linked animation should drive the target's descendants, and it is lifted while bounds are measured. Reason: written synchronously in the notification rather than on the next scroll tick, it never trails the content by a frame; it is lifted because `TranslatePoint` includes the render transform.
- **`PinSpacing` is a trailing margin, not a spacer element.** It is recomputed from the margin the target had when pinning began. Reason: the tree is untouched, the margin lies outside `Bounds` so it never moves the thresholds it is sized from, and recomputing keeps a refresh from accumulating it. Rejected: GSAP's spacer element wrapping the target.
- **The snap eases `Offset` with `SetCurrentValue` after a settle wait.** It starts after `Delay` with no offset change and no pointer down, inside the thresholds, and any offset change it did not write cancels it and restarts the wait. Reason: the write stays at the offset's local priority, below `Animation`, so the scroller's own input still moves it, and restarting on foreign changes means a snap starts only once a smooth scroll settles.
- **A reduced scroll snap jumps.** Under `ReducedMotion` or `ReduceAll` the snap writes its target at once after the settle wait. Reason: the snap moves the viewport on the user's behalf, the motion reduced motion exists to stop, and jumping keeps the snap's position contract. Rejected: dropping the snap; a configurable reduced duration.
- **The snap waits on stillness alone.** It starts after `Delay` with no offset change; it does not also wait for `Velocity` to settle. Reason: every offset change restarts the wait, so `Delay` of stillness already means the velocity is zero. Rejected: a velocity threshold on top.
- **A missing target or `ScrollViewer` throws where it is first known.** `OnScroll` throws for a loaded `Target` in no `ScrollViewer` without a `Container`, and `Link` throws on an unresolved observer left with no target or with such a target; only an unloaded target (at its `Loaded`) or an observer never linked and without a target (on its first tick) throws at resolution. Reason: an exception from an engine tick points nowhere near the mistake. Rejected: resolving inside `OnScroll`, since an observer created before the animation it watches takes its target from `Link`.
- **`ScrollSnap.Ease` is an `EaseValue`, and a spring overrides `Duration`.** Reason: every other ease option takes an ease, its name or a `Spring`, and a spring sets the duration of any animation it eases, whatever `Duration` says. Rejected: throwing for the pair, as a follower does (BRIDGE-FOLLOW-002), which has `Bounce` to offer instead.
- **The scroll axis is an `Orientation`.** `Axis`, `ScrollTo`, `ScrollValue` and `ScrollRemainingValue` take it, each defaulting to `Vertical` by name, since `default(Orientation)` is `Horizontal`. Reason: `Reorder`, `PointerValue` and `TiltValue` take it. Rejected: an enum of its own with the same two members, one more type to convert to.
- **`ScrollSnap.Labels` maps labels linearly onto progress.** A timeline lands on a label exactly only under a linear `Sync`. Reason: not recorded.
- **A snap waits for a running scroll-to.** A scroll tween's first write cancels a running snap, the snap does not start while a tween holds the axis, and the tween restarts every observer's wait when it lets go, so the snap comes its `Delay` after the scroll-to ends. Reason: not recorded.
- **Scroll velocity needs no API of its own.** It is `PrestoAvalonia.ScrollValue(scroller).VelocityOf()`. Reason: the motion value graph already provides it.
- **One `ScrollWriter` tells own writes, clamps and foreign writes apart.** See BRIDGE-SCROLL.
- **The core owns the cell, the bridge owns the sources.** See CORE-MOTIONVALUE.
- **The container registry is weak.** Scroller to container is a `ConditionalWeakTable`, like the bridge's other per-visual tables. Reason: an observer used to leave only on `Revert`, so one unreverted observer created outside a scope rooted its scroller and the tree under it for the life of the process. A detached target now also suspends its observer (see "A detached observer suspends rather than reverts").
- **A detached observer suspends rather than reverts.** On its target's detach it leaves its container, lifts its pin and spacer, cancels its snap and clears `Ready` and `Container`. Reason: detaches are often brief (a reparent, a page host swapping views), and BRIDGE-HELPERS already chose pause-and-resume over revert for animations for this reason; suspending also stops the per-frame cost and lets go of the scroller. Rejected: reverting on detach (irreversible on a brief detach, and it would break the link); keeping the observer in its container with an early return in `HandleScroll` (the container and scroller stay held, and a reparent into another scroller would watch the wrong one).
- **Suspending runs no callbacks; resuming re-evaluates.** Reason: a detach is not a scroll, so an `OnLeave` there would misreport what the user did; on return the observer evaluates against the new position, so a crossing that really happened is reported once. Rejected: firing `OnLeave` on detach.
- **The observer resumes on `Loaded`, not `AttachedToVisualTree`.** Reason: measuring needs layout, and first resolution already waits for `Loaded` (007) for the same reason. Rejected: resuming on `AttachedToVisualTree`, before the target has bounds.
- **A touch scroll holds the pointer down through its scroll gesture.** `ScrollContainer` keeps a press watcher for each pressed `IPointer` (see "A press watcher reports how the press ended") and drops it when the press ends. A `ScrollGestureEvent` that arrives while a pointer is pressed also holds that gesture's id, until the gesture's own target raises `ScrollGestureInertiaStarting` or `ScrollGestureEnded` for it. `PointerDown` is true while either is held, and the last release restarts the snap wait. Reason: when the scroll recognizer takes the pointer, Avalonia sends the release to the recognizer alone, so neither the scroller nor the `TopLevel` sees a `PointerReleased`, and one touch scroll would block `ScrollSnap` for good. Pointers are tracked one by one because a boolean would clear on the first finger's release, and a `TopLevel` handler goes with its pointer so an idle container is not rooted on the window. Rejected: listening for the capture loss alone, since the capture is lost as the scroll starts and the snap would start under a resting finger; clearing the set on the next press, which leaves a wheel scroll after a touch scroll without its snap; listening for the gesture's end on the scroller, which a nested scroller removed mid-scroll never reaches; a permanent `TopLevel` handler.
- **A press watcher reports how the press ended.** For one pointer and one control, `PressWatcher` listens for `PointerReleased` on the control's `TopLevel` (tunnel route, handled events too) and for `PointerCaptureLost` on the control by the direct route, stops on whichever comes first and says which it was. `ScrollContainer` holds one per pointer and `Pager` one at a time (BRIDGE-PAGER). Reason: both had written this by hand and missed ways a press ends without a release, and the capture loss, a direct event, was once subscribed to by the wrong route, so that detail is written once. Rejected: using it in `Transformable`, `Draggable` and the gesture arena, which hold the capture themselves or decide who gets it, so losing it means something else there.
- **The container creates its timers outside any scope, with the library's own defaults.** The engine's current scope is null and its defaults are a new `PrestoDefaults` while the four timers are created. Reason: the container lives as long as its last user (056) and cancels the timers itself; in its first user's scope, reverting that scope stopped another observer's smoothed `Sync` where it was and dropped a pending refresh, and a default `Loop` or `Delay` kept the engine awake after a scroll. Rejected: passing `Delay` and `Loop` on each timer, which lets the playback rate, alternate, reversed and default callbacks leak in.
- **Scroll value, parallax, scene and edge-cue updates iterate with index-safe loops.** Reason: disposing a `ScrollValue` or detaching a parallax or cue from inside its notification would otherwise throw `InvalidOperationException` on `foreach`, while snapshot arrays would allocate on every scroll frame. Rejected: `foreach` over the live list; copying the list to an array each update.

## Non-goals

- Smoothed wheel scrolling and parallax (BRIDGE-SCROLL), parallax scenes (BRIDGE-PARALLAX), scroll reveals (BRIDGE-REVEAL), scroll `MotionValue`s (BRIDGE-FOLLOW).
- Observing anything but a `ScrollViewer`.

## Open items

None.
