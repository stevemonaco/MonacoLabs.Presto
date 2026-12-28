---
id: BRIDGE-DRAGGABLE
title: Draggable
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto.Draggables
sources:
  - MonacoLabs.Presto.Avalonia/Draggables
  - MonacoLabs.Presto.Avalonia/Gestures/GestureOwners.cs
  - MonacoLabs.Presto.Avalonia/PrestoAvalonia.cs
types:
  - Draggable
  - DraggableParams
  - DraggableAxisParams
  - DraggableCursorParams
  - Drop
  - DropHit
  - DropMiss
  - DragCarry
tests:
  - BridgeAllocationTests
  - DraggableTests
  - DraggableCarryTests
  - DropZoneTests
  - MotionValueSourceTests
  - DevToolsOriginTests
  - PagerTests
  - ReorderContainerTests
  - SheetTests
  - SwipeTests
  - TransformableTests
  - TweenListIntegrityTests
  - ScopePruningTests
upstream:
  - src/draggable/draggable.js
  - tests/suites/draggables.test.js
depends:
  - CORE-ANIMATABLE
  - CORE-INERTIA
  - CORE-SPRING
  - CORE-COMPOSITION
  - CORE-MOTIONVALUE
  - CORE-SCOPE
  - CORE-DIAGNOSTICS
  - BRIDGE-GESTURES
  - BRIDGE-TRANSFORMS
  - BRIDGE-TARGETS
  - BRIDGE-HELPERS
  - BRIDGE-LAYOUT
---

# Draggable

## Purpose

`Draggable`, initially ported from anime.js `createDraggable`, is single-pointer dragging of a control, written through a core `Animatable` (CORE-ANIMATABLE) over two mapped axis properties, with a drag threshold, per-axis enabling, snapping, modifiers, container bounds and friction, edge auto-scroll of the nearest `ScrollViewer`, and a release that throws the target on with the pointer's velocity, plus an opt-in inertia release (CORE-INERTIA). `Transformable` (BRIDGE-TRANSFORMABLE) is its multi-touch counterpart; `Pager`, `Reorder` and other controls reuse its edge-scroll defaults, and its 3-DIP default threshold is one of the shared drag thresholds in BRIDGE-GESTURES. A touch or pen press that a scroller around the target could also want, or that has to be held, joins BRIDGE-GESTURES's arena instead of grabbing at once. With `DraggableParams.Carry` the pointer drags a copy in the window's overlay layer instead of the target, so one draggable on a list serves every row; the drag outlives the row it came from, and the copy goes once it has been dropped, has faded or is back on its source. An opt-in `DraggableParams.DirectionLock` commits a drag on both axes to the axis it first moves along, which `Draggable.LockedAxis` reports. Also specifies `PrestoAvalonia.CreateDraggable`.

## Requirements

### Creation and ownership

- **BRIDGE-DRAGGABLE-001** — When `CreateDraggable` is called, the draggable shall capture the current engine and register itself with that engine's current `Scope`, so a scope revert reverts it.
  - Tests: `DraggableTests.ADraggableCreatedInAScopeIsRevertedWithIt`
- **BRIDGE-DRAGGABLE-002** — When `CreateDraggable` is called on a target a live `Draggable`, `Transformable` or swipe tracker drives, it shall throw `InvalidOperationException` naming both types; once the other owner is reverted, creation shall succeed.
  - Tests: `TransformableTests.ADraggableAndATransformableCannotShareATargetUntilOneIsReverted`, `TransformableTests.ASecondGestureOfTheSameTypeCannotShareATargetUntilTheFirstIsReverted`
- **BRIDGE-DRAGGABLE-003** — The draggable shall write its axes to the `"X"` and `"Y"` transform shorthands unless an axis `MapTo`, a `PropertyKey`, names another property, and those writes shall compose with other transform writers on the target (BRIDGE-TRANSFORMS).
  - Tests: `DraggableTests.DraggingMovesTheTargetByThePointerDelta`, `ReorderContainerTests.ADraggablesTranslationAddsToTheFlipThatIsEasingTheSameContainer`
- **BRIDGE-DRAGGABLE-004** — When an axis maps to a layout property, by a name such as `"Canvas.Left"` or by `PrestoKeys.Of`, the draggable shall start from that property's current value and drag it, leaving the other mapped property's value in place.
  - Tests: `DraggableTests.AnAxisCanBeMappedToALayoutProperty`
- **BRIDGE-DRAGGABLE-005** — When created, the draggable shall measure its bounds and clamp the current axis values into them without raising `OnUpdate`.
  - Tests: `DraggableTests.AContainerClampsToItsBoundsMinusPadding`
- **BRIDGE-DRAGGABLE-134** — While a target with a `Container` has no size yet, the draggable shall neither measure nor clamp, and shall do both after the first layout pass that gives it one.
  - Tests: `DraggableTests.ADraggableCreatedBeforeItsTargetIsLaidOutIsNotShiftedByThePadding`, `DraggableTests.ATargetLaidOutPastTheBoundsAfterItsDraggableIsCreatedIsClampedIntoThem`
- **BRIDGE-DRAGGABLE-135** — While another animation is playing on an axis's property, creation, `Refresh`, `Revert` and a press released without a drag shall not write that axis, so an entrance of the target plays to its end; a clamp skipped this way is not made up for when it ends.
  - Tests: `DraggableTests.AnEntranceMovingTheTargetPlaysOnWhenADraggableIsCreatedOnIt`, `DraggableTests.AnEntrancePlaysOnWhenItsDraggableIsRevertedOrRefreshed`, `DraggableTests.AClickOnATargetStillEnteringLeavesTheEntranceToFinish`
- **BRIDGE-DRAGGABLE-136** — When grabbed, refreshed or reset, the draggable shall read an idle axis's value from its target again; when a drag passes the threshold while another animation is playing on an axis, it shall take both axes over from where they are then, and that is also where the drag returns to when it is canceled.
  - Tests: `DraggableTests.AGrabStartsFromWhereAnotherAnimationLeftTheTarget`, `DraggableTests.ADragTakesATargetStillEnteringFromWhereItIsDrawn`
- **BRIDGE-DRAGGABLE-006** — The draggable's own timers and animations shall carry the diagnostics origin `"Draggable"`.
  - Tests: `DevToolsOriginTests.ADraggableReleaseAnimationCarriesDraggable`

### Grabbing and dragging

- **BRIDGE-DRAGGABLE-007** — Without `Carry`, when a mouse is pressed on the trigger with its left button, or a touch or pen press is not contested (BRIDGE-DRAGGABLE-094), and no drag is in progress or pending, the draggable shall mark the press handled, capture the pointer on the trigger, stop any running release, re-measure the bounds, reset `Velocity` and `Angle` to 0 and raise `OnGrab` before any movement; right and middle mouse presses shall be left unhandled and ignored.
  - Tests: `DraggableTests.OnUpdateOnlyFiresWhenTheTargetMoves`, `DraggableTests.RightClickDoesNotStartDrag`, `DraggableTests.AMousePressGrabsAtOnceWhereATouchWouldWait`, `DraggableTests.ATouchNoScrollerContestsGrabsOnThePress`
- **BRIDGE-DRAGGABLE-008** — While a drag is in progress, the draggable shall ignore further presses, moves, releases and capture losses from any pointer other than the one that grabbed.
  - Tests: `DraggableTests.ASecondPointerIsIgnoredMidDrag`, `DraggableTests.SecondFingerReleaseDoesNotAbortActiveDrag`
- **BRIDGE-DRAGGABLE-009** — Without `Carry`, when the trigger's press is already handled by the time it reaches the trigger (for example a `ListBoxItem`), the draggable shall never grab.
  - Tests: `ReorderContainerTests.ADraggableOnAListBoxItemNeverGrabsBecauseTheItemHandlesThePress`
- **BRIDGE-DRAGGABLE-133** — Without `Carry`, when the draggable grabs on the press (BRIDGE-DRAGGABLE-007), it shall report the pointer as grabbed to the gesture arena (BRIDGE-GESTURES-014), before `OnGrab`, until it lets go of the pointer, so a `Swipe`, `Sheet`, `PullToRefresh` or `Reorder` around it leaves the press alone.
  - Tests: `SwipeTests.ASwipeLeavesAPressADraggableInsideTheRowGrabbed`, `SwipeTests.OnceTheDraggableLetsGoTheNextPressSwipesTheRow`
- **BRIDGE-DRAGGABLE-010** — While the pointer has moved no more than `DragThreshold` window DIPs from the grab point on every enabled axis, whatever transform stands above the target, the draggable shall not move the target or raise `OnDrag`. A contested press won by moving has passed the threshold with the move that won it; one won by its hold has not.
  - Tests: `DraggableTests.MovementBelowTheDragThresholdIsSuppressed`, `DraggableTests.TheDragThresholdIsMeasuredInWindowUnitsUnderAScaledAncestor`, `DraggableTests.AContestedTouchGrabsWhereItWinsAndDragsFromThereWithoutAJump`, `DraggableTests.ATouchHeldForTheTouchHoldGrabsAndThenDragsOnBothAxes`
- **BRIDGE-DRAGGABLE-011** — Once a move passes the threshold, the draggable shall raise `OnDrag` on that move and on every later move of the same drag.
  - Tests: `DraggableTests.OnUpdateOnlyFiresWhenTheTargetMoves`, `DraggableTests.MovementBelowTheDragThresholdIsSuppressed`
- **BRIDGE-DRAGGABLE-012** — While dragging, the draggable shall move each enabled axis by the pointer's delta since the grab, converted into the units of the target's visual parent (BRIDGE-DRAGGABLE-125), applied on the next engine frame.
  - Tests: `DraggableTests.DraggingMovesTheTargetByThePointerDelta`, `DraggableTests.OnUpdateFiresForEveryHorizontalStep`
- **BRIDGE-DRAGGABLE-013** — When an axis has `Enabled = false`, the draggable shall never write that axis's property, and its `X`/`Y` setter shall be ignored for that axis.
  - Tests: `DraggableTests.ADisabledAxisStaysPut`
- **BRIDGE-DRAGGABLE-014** — The draggable shall raise `OnUpdate` once per axis write that actually changed the rendered position, and never on a frame where the target did not move.
  - Tests: `DraggableTests.OnUpdateOnlyFiresWhenTheTargetMoves`, `DraggableTests.OnUpdateFiresForEveryHorizontalStep`
- **BRIDGE-DRAGGABLE-015** — While the trigger is not grabbed, the draggable shall show the hover cursor while the pointer is over the trigger and restore the trigger's own cursor when it leaves; while grabbed it shall show the grab cursor, with `Carry` on the copy, which has the pointer.
  - Tests: `DraggableTests.TheCursorFollowsTheDragAndRevertPutsItBack`, `DraggableCarryTests.OnlyACarryWithoutASourceShowsADefaultHoverCursorAndTheHostShowsTheGrabCursor`
- **BRIDGE-DRAGGABLE-016** — When `Cursor.Enabled` is false, the draggable shall leave the trigger's cursor untouched.
  - Tests: `DraggableTests.DisabledCursorsLeaveTheTriggersCursorAlone`
- **BRIDGE-DRAGGABLE-017** — Without `Carry`, when the grab happens, the draggable shall scroll the nearest `ScrollViewer` so the target is in view, over 100 ms with `Eases.Out(3)`.
  - Tests: `DraggableTests.AGrabScrollsTheTargetIntoViewOverAHundredMilliseconds`

- **BRIDGE-DRAGGABLE-102** — While a pointer is grabbed, the draggable shall prevent gesture recognition on each of its moves, so no scroller around the target takes the drag.
  - Tests: `DraggableTests.AScrollerNeverTakesAGrabbedTouch`, `DraggableTests.AContestedTouchGrabsWhereItWinsAndDragsFromThereWithoutAJump`
- **BRIDGE-DRAGGABLE-105** — When `Lift` is set, the draggable shall play it on the target when it grabs (a contested touch when it wins, so with `TouchHold` when the hold wins), play it forward again when a release still in flight is grabbed, reverse it on release, and revert it when the release settles, before `OnSettle`; `Reset`, `Disable` and `Revert` shall revert it.
  - Tests: `DraggableTests.ALiftPlaysWhenTheHoldWinsAndIsRevertedWhenTheReleaseSettles`, `DraggableTests.ALiftPlaysAgainWhenTheSettlingTargetIsGrabbedOnceMore`
- **BRIDGE-DRAGGABLE-125** — The draggable shall convert each frame's pointer movement from window DIPs into the units of the dragged element's visual parent (the copy's host with `Carry`, whose parent is the overlay layer), through the linear part of the inverse of that parent's transform to its `TopLevel` on that frame, so a drag under a scaled, rotated or skewed ancestor follows the pointer. A frame whose transform cannot be inverted shall not move the target.
  - Tests: `DraggableTests.ADragUnderAScaledAncestorFollowsThePointer`, `DraggableTests.ADragUnderARotatedAncestorFollowsThePointer`, `DraggableTests.AnAncestorZoomedMidDragMovesTheTargetInItsNewUnitsFromThen`, `DraggableTests.ANonInvertibleAncestorMovesNothing`, `DraggableCarryTests.TheCopyStandsOverATransformedSourceAndFollowsInWindowUnits`

### Direction lock

- **BRIDGE-DRAGGABLE-127** — When `DirectionLock` is true and both axes are enabled, the draggable shall lock the drag, on the move that first passes the threshold, to the axis along which the travel since the grab is larger in the parent's units (BRIDGE-DRAGGABLE-125), X on a tie, and set `LockedAxis` before that move's `OnDrag`. For a carry or a contested press won by moving, that move is the one that won (BRIDGE-DRAGGABLE-113, 097, 131); a press won by its hold locks on its first move past the threshold.
  - Tests: `DraggableTests.ADirectionLockCommitsToTheAxisTheDragFirstMovesAlong`, `DraggableTests.ALockIsJudgedInTheParentsUnitsUnderARotatedAncestor`, `DraggableTests.ALockedTouchHeldInAListLocksToTheAxisItThenMovesAlong`, `DraggableCarryTests.ALockedCarryFollowsOnlyTheAxisItWonAlong`
- **BRIDGE-DRAGGABLE-128** — From the lock through the release that ends the drag, the drag, the edge auto-scroll, the projection throw and an inertia release shall leave the other axis unwritten. `Velocity` shall count only the locked axis's motion, with `Angle` along it (0 or π for X, ±π/2 for Y), and `OnSnap` shall report only the locked axis. `Reset` and the `X`/`Y` setters still write both axes.
  - Tests: `DraggableTests.ADirectionLockCommitsToTheAxisTheDragFirstMovesAlong`, `DraggableTests.ALockedDragThrowsOnlyAlongItsAxis`, `DraggableTests.ALockedEdgeScrollScrollsOnlyAlongTheLockedAxis`, `DraggableCarryTests.ALockedCarryFollowsOnlyTheAxisItWonAlong`
- **BRIDGE-DRAGGABLE-129** — `LockedAxis` shall be null until the lock, stay set through the release and `OnSettle`, and clear at the next grab and on `Reset`, `Disable` and `Revert`.
  - Tests: `DraggableTests.TheLockedAxisStaysThroughTheReleaseAndClearsAtTheNextGrabAndOnReset`, `DraggableTests.ADirectionLockCommitsToTheAxisTheDragFirstMovesAlong`
- **BRIDGE-DRAGGABLE-130** — With one axis disabled, `DirectionLock` shall change nothing and `LockedAxis` shall stay null.
  - Tests: `DraggableTests.WithOneAxisDisabledADirectionLockChangesNothing`

### Contested touch

- **BRIDGE-DRAGGABLE-094** — Without `Carry`, a touch or pen press shall be contested when no release of the target is in flight and either `TouchHold` is above 0, any `ScrollViewer` above the target can scroll (its extent exceeds its viewport and its scroll bar is not `Disabled`) along an axis the draggable does not drag, or a direction-locked draggable on both axes meets scrollers of one axis (BRIDGE-DRAGGABLE-131).
  - Tests: `DraggableTests.ATouchTheScrollerTakesFirstScrollsAndRaisesNothing`, `DraggableTests.ATouchNoScrollerContestsGrabsOnThePress`, `DraggableTests.AScrollerFurtherUpThanTheNearestContestsTheTouch`, `DraggableTests.ATouchOnATargetStillInFlightGrabsAtOnce`, `DraggableTests.InAListALockedTouchAcrossItDragsAndOneAlongItScrolls`, `PagerTests.ATouchCatchesACoastingStripAtOnceInsideAScrollingPage`
- **BRIDGE-DRAGGABLE-095** — When a press is contested, the draggable shall join the pointer's arena (BRIDGE-GESTURES) and, until it wins, leave the press unhandled, capture nothing, raise nothing, leave the target, its animations, `Velocity`, `Angle` and `Zone` as they are, and ignore further presses.
  - Tests: `DraggableTests.AContestedTapRaisesNothingAndLeavesAnAnimationOfTheTargetRunning`, `DraggableTests.ASecondPressWhileOneIsPendingIsIgnored`
- **BRIDGE-DRAGGABLE-103** — While a draggable is pending on a pointer, an uncontested `Draggable` and a `Transformable` around it shall leave the pointer's press alone, so it goes to the inner one or to the scroller.
  - Tests: `DraggableTests.AGestureAroundAPendingDraggableLeavesItTheTouch`
- **BRIDGE-DRAGGABLE-096** — Without `Carry` (BRIDGE-DRAGGABLE-112 governs a carry), while pending with one axis enabled, the draggable shall win when the touch moves along that axis past the larger of 10 DIPs and `DragThreshold`, and more than twice as far as across it, and lose when it passes that slop any other way. With both axes enabled, unless a direction lock joined it on one axis (BRIDGE-DRAGGABLE-131), it shall win only by its hold and lose when the touch moves more than 10 DIPs along either axis; with both disabled it shall never win.
  - Tests: `DraggableTests.AContestedTouchGrabsWhereItWinsAndDragsFromThereWithoutAJump`, `DraggableTests.ADragThresholdRaisesTheContestedSlopButNeverLowersIt`, `DraggableTests.WithATouchHoldATouchThatMovesFirstScrolls`, `DraggableTests.WithBothAxesDisabledATouchHoldNeverGrabs`, `SheetTests.AContestedDraggableInTheContentAndTheSheetEachTakeTheirOwnAxis`
- **BRIDGE-DRAGGABLE-097** — Without `Carry` (BRIDGE-DRAGGABLE-113 governs a carry), when it wins, the draggable shall grab as BRIDGE-DRAGGABLE-007 describes, at the pointer's position then, and drag from there, so the target does not move by the slop.
  - Tests: `DraggableTests.AContestedTouchGrabsWhereItWinsAndDragsFromThereWithoutAJump`, `DraggableTests.DisablingInsideTheGrabOfAContestedTouchLetsGoOfThePointer`
- **BRIDGE-DRAGGABLE-098** — When it loses, or the pointer is released first, the draggable shall raise no callback and leave the target, its animations, `Velocity`, `Angle` and `Zone` as they are.
  - Tests: `DraggableTests.ATouchTheScrollerTakesFirstScrollsAndRaisesNothing`, `DraggableTests.AContestedTapRaisesNothingAndLeavesAnAnimationOfTheTargetRunning`, `SwipeTests.ASwipeWinsBeforeTheTouchHoldOfADraggableInsideTheRow`
- **BRIDGE-DRAGGABLE-099** — When `TouchHold` is above 0, an axis is enabled and a touch or pen rests for that many milliseconds within 10 DIPs of its press, the draggable shall win; one that moves further first shall lose the hold, and one that a scroller takes first shall scroll.
  - Tests: `DraggableTests.ATouchHeldForTheTouchHoldGrabsAndThenDragsOnBothAxes`, `DraggableTests.WithATouchHoldATouchThatMovesFirstScrolls`, `SwipeTests.ASwipeWinsBeforeTheTouchHoldOfADraggableInsideTheRow`
- **BRIDGE-DRAGGABLE-131** — Without `Carry`, with `DirectionLock` and both axes enabled, a touch or pen press shall be contested when the `ScrollViewer`s above the target that can scroll all scroll along one axis. It shall then join with the gate a one-axis draggable on the other axis would use (BRIDGE-DRAGGABLE-096, 099), and a win by moving shall lock to that axis. With scrollers on both axes, or none, it shall be contested as any two-axis draggable is.
  - Tests: `DraggableTests.InAListALockedTouchAcrossItDragsAndOneAlongItScrolls`, `DraggableTests.ALockedTouchHeldInAListLocksToTheAxisItThenMovesAlong`, `DraggableTests.WithScrollersOnBothAxesALockedTouchIsContestedAsAnyTwoAxisOne`
- **BRIDGE-DRAGGABLE-101** — When `Disable`, `Reset` or `Revert` is called, or the trigger or the target leaves the visual tree, while a press is pending, the draggable shall forget the press, and neither a later move nor its hold shall grab.
  - Tests: `DraggableTests.EndingAPendingTouchLeavesNothingBehindAndALaterOneWorks`, `DraggableTests.ATargetRemovedFromUnderItsTriggerEndsTheDragAndForgetsAPendingTouch`, `DropZoneTests.ARowRemovedWhileItsHandleIsPressedDraggedOrThrownDropsNothingAndItsReusedContainerStartsClean`

### Bounds and friction

- **BRIDGE-DRAGGABLE-018** — When `Container` is set, the bounds shall be the positions at which the target's box stays inside the container's box inset by `ContainerPadding`, measured from the target's layout offset within the container.
  - Tests: `DraggableTests.AContainerClampsToItsBoundsMinusPadding`
- **BRIDGE-DRAGGABLE-019** — When `ContainerBounds` is set, the bounds shall be the returned rect inset by `ContainerPadding`, re-read on every measurement, taking precedence over `Container`.
  - Tests: `DraggableTests.ContainerBoundsAreInsetByThePaddingReReadOnRefreshAndOutrankTheContainer`
- **BRIDGE-DRAGGABLE-020** — When neither `Container` nor `ContainerBounds` is set, the axes shall be unbounded.
  - Tests: `DraggableTests.ReleasingWithVelocityThrowsTheTargetOnAndSettles`
- **BRIDGE-DRAGGABLE-021** — While dragging past a bound, the draggable shall move the target by the excess scaled by `1 − ContainerFriction`, so friction 1 pins it to the bound and 0 drags straight through.
  - Tests: `DraggableTests.AContainerClampsToItsBoundsMinusPadding`, `DraggableTests.AnOutOfBoundsReleaseEasesBackIntoTheContainer`
- **BRIDGE-DRAGGABLE-022** — When a drag is grabbed while the target sits past a bound, the draggable shall continue from the raw coordinate the cushioned position came from, so the target does not jump.
  - Tests: `DraggableTests.AGrabPastABoundPicksUpFromTheCushionedPosition`
- **BRIDGE-DRAGGABLE-023** — When the container leaves the visual tree mid-drag, the draggable shall keep its last measured bounds and not throw, including on a later `Refresh` and `Revert`.
  - Tests: `DraggableTests.RemovingTheParentMidDragDoesNotThrow`
- **BRIDGE-DRAGGABLE-024** — When the target or the container changes size, the draggable shall wait 150 ms × `Globals.TimeScale` of quiet (restarting on each change), then raise `OnResize`, call `Refresh`, then raise `OnAfterResize`.
  - Tests: `DraggableTests.RevertingDetachesTheResizeAndPointerHandlers`, `DraggableTests.ResizeRaisesOnResizeWithinTheDebounceInSecondsMode`

### Snapping and modifiers

- **BRIDGE-DRAGGABLE-025** — The draggable shall snap each axis with its own `DraggableAxisParams.Snap` when set, otherwise with `DraggableParams.Snap`.
  - Tests: `DraggableTests.AnInertiaReleaseDecaysOntoEachAxisSnap`
- **BRIDGE-DRAGGABLE-026** — While dragging, the draggable shall not snap the drawn position, but shall raise `OnSnap` on each frame where the snapped value of a snapping axis changed.
  - Tests: `DraggableTests.SnapQuantizesTheReleaseAndReportsEveryStep`
- **BRIDGE-DRAGGABLE-027** — When released, the draggable shall snap and clamp the destination, rounded to 5 decimals, and raise `OnSnap` before `OnRelease` only if that destination differs from the last snapped value of a snapping axis.
  - Tests: `DraggableTests.SnapQuantizesTheReleaseAndReportsEveryStep`
- **BRIDGE-DRAGGABLE-028** — The draggable shall apply an axis `Modifier` to that axis in place of `DraggableParams.Modifier`, through the animatable's modifier; a modifier must be idempotent because it is re-applied to its own output from the release on.
  - Tests: `DraggableTests.AnAxisModifierReplacesTheSharedOne`

### Release (projection, the upstream default)

- **BRIDGE-DRAGGABLE-029** — When the grabbing pointer (and no other pointer) is released or its capture is lost, the draggable shall end the drag once, release the capture and show the hover cursor.
  - Tests: `DraggableTests.TheCursorFollowsTheDragAndRevertPutsItBack`, `DraggableTests.SecondFingerReleaseDoesNotAbortActiveDrag`
- **BRIDGE-DRAGGABLE-030** — The draggable shall measure `Velocity` as the largest of the last three accepted samples (taken at least 17 ms apart in dilated engine time) of path length in the parent's units (BRIDGE-DRAGGABLE-125) per ms, with `Angle` measured in the same space, scaled by `VelocityMultiplier` and clamped to `[MinVelocity, MaxVelocity]`; a displacement that arrives before 17 ms have passed shall count toward the next accepted sample.
  - Tests: `DraggableTests.ReleasingWithVelocityThrowsTheTargetOnAndSettles`, `DraggableTests.VelocityIsMeasuredInDilatedEngineTime`, `DraggableTests.VelocityAt120HzKeepsTheMotionOfTheFramesBetweenSamples`, `DraggableTests.AThrowUnderAScaledAncestorCoversTheSameDistanceOnScreen`, `DraggableTests.AnInertiaReleaseUnderAScaledAncestorCoastsTheSameDistanceOnScreen`
- **BRIDGE-DRAGGABLE-031** — The velocity shall be the strongest of the last three samples, zero seeds included, so a negative multiplier with a negative `MinVelocity` reports a negative velocity from the first sample.
  - Tests: `DraggableTests.ANegativeMultiplierReportsANegativeVelocityAtOnce`
- **BRIDGE-DRAGGABLE-032** — When released without `ReleaseInertia`, the draggable shall throw each enabled axis `Velocity × 150` units along the release `Angle`, cushion the throw past the bounds by `1 − ReleaseContainerFriction`, then snap and clamp it as the destination.
  - Tests: `DraggableTests.ReleasingWithVelocityThrowsTheTargetOnAndSettles`
- **BRIDGE-DRAGGABLE-033** — When `ReleaseEase` is not a `Spring`, each axis shall ease to its destination with `ReleaseEase` over the settling duration of a spring (`ReleaseMass`, `ReleaseStiffness`, `ReleaseDamping`, launched at `Velocity`) minus the spring's rest duration.
  - Tests: `DraggableTests.ReleasingWithVelocityThrowsTheTargetOnAndSettles`
- **BRIDGE-DRAGGABLE-034** — When `ReleaseEase` is a `Spring`, it shall replace the release springs and be used as the ease over its full settling duration, and it shall land on the same coordinates an eased release does.
  - Tests: `DraggableTests.AReleaseEaseAndAReleaseSpringSettleAtTheSameCoordinates`
- **BRIDGE-DRAGGABLE-035** — When the throw lands past a bound, no release spring is supplied and the release friction is below 1, the draggable shall play two additive tweens on an internal target: out to the cushioned point over 65 % of the duration, and back to the clamped destination over the full duration.
  - Tests: `DraggableTests.AnOutOfBoundsReleaseEasesBackIntoTheContainer`
- **BRIDGE-DRAGGABLE-036** — When a release moves only one axis, or every axis duration is 0, the draggable shall raise `OnSettle` once, after both axes are written.
  - Tests: `DraggableTests.AReleaseThatOnlyMovesOneAxisSettlesOnceBothAreWritten`
- **BRIDGE-DRAGGABLE-037** — When released, the draggable shall raise `OnRelease` after the release animations exist, so they can be canceled from it, and without `Carry` shall scroll the nearest `ScrollViewer` so the destination sits `ScrollThreshold` inside its viewport over the longest axis duration.
  - Tests: `DraggableTests.ReleasingWithVelocityThrowsTheTargetOnAndSettles`
- **BRIDGE-DRAGGABLE-038** — While the release animates, `Velocity` and `Angle` shall report the target's own motion; once the axes have nothing left to play the draggable shall reset them to 0 and raise `OnSettle` once.
  - Tests: `DraggableTests.ReleasingWithVelocityThrowsTheTargetOnAndSettles`, `MotionValueSourceTests.DraggableValuesFollowADragAndTheReleaseSpring`
- **BRIDGE-DRAGGABLE-039** — When `OnSettle` calls `Reset`, both axes shall end at 0 and a new drag begun from inside it shall not be taken for the tail of the previous one.
  - Tests: `DraggableTests.ResettingInsideOnSettleLeavesBothAxesAtZero`, `DraggableTests.AReleaseThatOnlyMovesOneAxisSettlesOnceBothAreWritten`

### Release (inertia, opt-in)

- **BRIDGE-DRAGGABLE-040** — When `ReleaseInertia` is set, the release shall fling each enabled axis through `Animatable.Fling` at `Velocity·cos(Angle)` and `Velocity·sin(Angle)`, with the bounds as `Min`/`Max` and the axis snap as `ModifyTarget` unless the template sets its own, ignoring the template's `Velocity`, `Min` and `Max`, `ReleaseEase`, the release springs and `ReleaseContainerFriction`.
  - Tests: `DraggableTests.AnInertiaReleaseDecaysOntoEachAxisSnap`
- **BRIDGE-DRAGGABLE-041** — When an inertia release crosses a bound, the axis shall bounce past it and settle on the bound.
  - Tests: `DraggableTests.AnInertiaReleaseBouncesOffTheContainerAndSettlesOnItsBound`
- **BRIDGE-DRAGGABLE-074** — When a target is larger than its container on an axis, an inertia release shall pass that axis's bounds to `Animatable.Fling` in ascending order and settle between them.
  - Tests: `DraggableTests.AnInertiaReleaseOfATargetWiderThanItsContainerSettlesBetweenItsBounds`
- **BRIDGE-DRAGGABLE-042** — When `ReleaseInertia` is set and an axis is disabled, the release shall leave that axis unwritten.
  - Tests: `DraggableTests.AnInertiaReleaseLeavesADisabledAxisAlone`

### Refresh, retargeting and auto-scroll

- **BRIDGE-DRAGGABLE-043** — When `Refresh` is called, the draggable shall re-read padding, snaps, threshold, frictions, velocity limits, scroll settings and cursors, re-measure the bounds and, with no release in flight, clamp both axes into them without raising `OnUpdate`.
  - Tests: `DraggableTests.AContainerClampsToItsBoundsMinusPadding`
- **BRIDGE-DRAGGABLE-044** — When `Refresh` runs while a projection release is in flight and the snapped, clamped destination changed, the release shall be re-aimed there over its remaining time (canceling any overshoot) and `OnSettle` shall still fire once.
  - Tests: `DraggableTests.AContainerResizedMidThrowRetargetsTheReleaseAndSettlesOnce`
- **BRIDGE-DRAGGABLE-045** — When `Refresh` runs mid inertia release and the resting point falls outside the new bounds, the release shall be re-flung from the current value and velocity and `OnSettle` shall fire once.
  - Tests: `DraggableTests.ARefreshMidInertiaReleaseResolvesItAgainAndSettlesOnce`
- **BRIDGE-DRAGGABLE-046** — While dragging with the pointer inside the `ScrollThreshold` band at an edge of the nearest `ScrollViewer`'s viewport, the draggable shall scroll it each frame by up to `ScrollSpeed × 10`, ramping across the band, clamped to the extent, and, without `Carry`, move the target with the content by the scroll converted into the parent's units (BRIDGE-DRAGGABLE-126); it shall stop on release. With `Carry` see BRIDGE-DRAGGABLE-120.
  - Tests: `DraggableTests.AutoScrollAdvancesTheScrollViewerWhileThePointerSitsInTheEdgeBand`
- **BRIDGE-DRAGGABLE-047** — When `ScrollSpeed` or `ScrollThreshold` is 0, or a `ScrollInView` animation is running, the draggable shall not auto-scroll.
  - Tests: `DraggableTests.AZeroScrollSpeedOrThresholdTurnsAutoScrollOff`, `DraggableTests.AutoScrollWaitsForTheGrabsScrollIntoView`
- **BRIDGE-DRAGGABLE-048** — When `ScrollInView` is called and the target's destination is less than `gap` inside the viewport, the draggable shall animate the scroller's offset to bring it in, clamped to the extent; otherwise it shall do nothing.
  - Tests: `DraggableTests.ScrollInViewScrollsOnlyWhenTheTargetIsLessThanTheGapInside`
- **BRIDGE-DRAGGABLE-049** — When `AnimateInView` is called, the draggable shall stop, re-measure and move the target itself until it is `gap` inside the scroller's viewport, snapped and clamped like a release.
  - Tests: `DraggableTests.AnimateInViewMovesTheTargetBackIntoTheScrollViewersViewport`
- **BRIDGE-DRAGGABLE-126** — The edge auto-scroll shall move the target with the content by the scroll converted into the parent's units. The in-view checks of BRIDGE-DRAGGABLE-017, 037, 048 and 049 shall measure the target as drawn in the scroller, converting their offsets between the parent's units and the scroller's.
  - Tests: `DraggableTests.AutoScrollInsideScaledContentKeepsTheTargetUnderThePointer`, `DraggableTests.ScrollInViewScrollsOnlyWhenTheTargetIsLessThanTheGapInside`, `DraggableTests.AnimateInViewMovesTheTargetBackIntoTheScrollViewersViewport`, `DraggableTests.AnimateInViewUnderScaledContentBringsTheTargetGapInsideTheViewport`

### Escape

- **BRIDGE-DRAGGABLE-050** — When `CancelOnEscape` is true and Escape is pressed mid-drag, the draggable shall handle the key, end the drag, spring the target back to its value at the grab (a copy as BRIDGE-DRAGGABLE-124 describes), raise `OnRelease` once and `OnSettle` once, and ignore the later pointer release.
  - Tests: `DraggableTests.EscapeMidDragSpringsTheTargetBackToWhereItWasGrabbed`, `DropZoneTests.EscapeAfterAWonTouchReturnsTheTargetToItsValueAtTheWinAndMisses`
- **BRIDGE-DRAGGABLE-051** — When `CancelOnEscape` is false, Escape shall not affect the drag.
  - Tests: `DraggableTests.EscapeIsIgnoredWithoutCancelOnEscape`

### Values and progress

- **BRIDGE-DRAGGABLE-052** — `X` and `Y` shall read the animatable's current value rounded to the engine's precision; setting them shall write that axis at once (rounded to 5 decimals), unclamped, and raise `OnUpdate` if it moves.
  - Tests: `DraggableTests.EscapeMidDragSpringsTheTargetBackToWhereItWasGrabbed`, `ReorderContainerTests.ADraggablesTranslationAddsToTheFlipThatIsEasingTheSameContainer`
- **BRIDGE-DRAGGABLE-053** — `ProgressX`/`ProgressY` shall map the axis between its start and end bound to 0..1, and setting them shall map back.
  - Tests: `DraggableTests.PositionAnimatesByNameThroughItsTable`, `DraggableTests.ProgressMapsEachAxisAcrossItsBounds`
- **BRIDGE-DRAGGABLE-054** — `XValue`/`YValue` shall mirror `X`/`Y` on every render of the drag and the release, and shall freeze once the draggable reverts.
  - Tests: `MotionValueSourceTests.DraggableValuesFollowADragAndTheReleaseSpring`, `MotionValueSourceTests.ObserverAndDraggableValuesFreezeOnRevert`
- **BRIDGE-DRAGGABLE-093** — A `Draggable`'s `X`, `Y`, `ProgressX` and `ProgressY` shall be animatable by name without reflection, and any other name shall throw `ArgumentException`.
  - Tests: `DraggableTests.PositionAnimatesByNameThroughItsTable`

### Stop, reset, enable, revert

- **BRIDGE-DRAGGABLE-055** — When `Stop` is called, the draggable shall pause the drag and every animation on its axes, cancel its own overshoot and scroll animations and drop its references to them, and leave animations on other targets running, also when called from another animation's callback mid-frame.
  - Tests: `DraggableTests.ResetMidOvershootLeavesAnAnimationOnAnotherControlRunning`
- **BRIDGE-DRAGGABLE-056** — Grabbing an overshooting throw repeatedly (canceling the overshoot each time, including after its out leg completed) shall leave every engine and additive tween list acyclic and intact.
  - Tests: `DraggableTests.RegrabbingAnOvershootingThrowRepeatedlyKeepsTheTweenListsAcyclic`, `TweenListIntegrityTests.CancelingAnAdditiveAnimationTwiceKeepsTheListsIntactForTheNextOne`, `TweenListIntegrityTests.CancelingACompletedAdditiveAnimationKeepsTheListsIntact`
- **BRIDGE-DRAGGABLE-057** — When `Reset` is called, the draggable shall stop, cancel a pending resize, end any drag state and Escape listener, release the pointer capture, aim both axes' destination and snapped values at 0, write each axis that doesn't already read 0 to 0 without raising `OnUpdate` (an axis mapped to an unset property, which reads NaN, is written), and clear the velocity.
  - Tests: `DraggableTests.ResetMidDragLetsGoOfThePointer`, `DraggableTests.ResetMidOvershootLeavesAnAnimationOnAnotherControlRunning`, `DraggableTests.ResettingInsideOnSettleLeavesBothAxesAtZero`, `DraggableTests.ResettingAnUndraggedTargetWhoseShorthandsWereReleasedLogsNoMix`
- **BRIDGE-DRAGGABLE-107** — A `Reset` that leaves no transform, and a direct or a scope's revert of an undragged draggable, shall log no BRIDGE-THREAD-049 warning beside a layout move (the scope's revert through CORE-ANIMATABLE-062); a layout move during a release still warns once.
  - Tests: `DraggableTests.RevertingAnUndraggedTargetBesideALayoutMoveLogsNoMix`, `DraggableTests.ResettingAnUndraggedTargetWhoseShorthandsWereReleasedLogsNoMix`, `DraggableTests.ALayoutMoveDuringADragReleaseStillWarnsOnce`
- **BRIDGE-DRAGGABLE-058** — When `Disable` is called, the draggable shall drop the drag in progress and the pointer capture, restore the cursor and stop listening for pointers, leaving the target where it is and neither writing its axes nor scrolling afterwards; a release already in flight shall run on and settle (with `Carry`, BRIDGE-DRAGGABLE-116 instead). `Enable` shall attach the listeners again and is a no-op while enabled.
  - Tests: `DraggableTests.DisablingDropsTheDragUntilEnabledAgain`, `DraggableTests.DisableMidDragStopsWritingAndScrolling`, `DraggableTests.DisableStopsTheGrabsScrollIntoView`, `DraggableTests.DisableLeavesAThrowRunningToItsSettle`
- **BRIDGE-DRAGGABLE-059** — When `Revert` is called, the draggable shall reset, disable, revert its timers and animatable (restoring the axis properties and the cursor), detach its size handlers and release target ownership, after which pointer input and resizes have no effect.
  - Tests: `DraggableTests.RevertingDetachesTheResizeAndPointerHandlers`, `DraggableTests.TheCursorFollowsTheDragAndRevertPutsItBack`, `TransformableTests.ADraggableAndATransformableCannotShareATargetUntilOneIsReverted`
- **BRIDGE-DRAGGABLE-092** — Once reverted, the draggable shall count as released to the scope it registered with (CORE-SCOPE); `Enable` after that shall make it live again and return it to a scope that pruned it (CORE-SCOPE-052).
  - Tests: `ScopePruningTests.RevertedBridgeRevertiblesArePrunedFromTheirScope`, `ScopePruningTests.ABridgeRevertibleRevivedAfterAPruneIsRevertedByItsScope`

### Defaults

- **BRIDGE-DRAGGABLE-060** — When `Trigger` is not set, the draggable shall listen for pointers on the target itself.
  - Tests: `DraggableTests.DraggingMovesTheTargetByThePointerDelta`
- **BRIDGE-DRAGGABLE-061** — When an axis's `Enabled` is not set, or the axis has no `DraggableAxisParams`, that axis shall be enabled.
  - Tests: `DraggableTests.DraggingMovesTheTargetByThePointerDelta`
- **BRIDGE-DRAGGABLE-062** — When an axis's `Composition` is not set, the axis shall write with `Composition.Replace`.
  - Tests: `DraggableTests.AnAxisComposesByReplaceByDefault`
- **BRIDGE-DRAGGABLE-063** — When `ContainerPadding` is not set, the bounds shall have no padding.
  - Tests: `DraggableTests.NoPaddingBoundsTheTargetByTheContainersBox`
- **BRIDGE-DRAGGABLE-064** — When `ContainerFriction` is not set, the drag friction past a bound shall be 0.8.
  - Tests: `DraggableTests.AnOutOfBoundsReleaseEasesBackIntoTheContainer`
- **BRIDGE-DRAGGABLE-065** — When `ReleaseContainerFriction` is not set, the release friction shall equal the drag friction.
  - Tests: `DraggableTests.TheReleaseCushionsPastABoundWithTheDragFrictionByDefault`
- **BRIDGE-DRAGGABLE-066** — When `CancelOnEscape` is not set, Escape shall cancel a drag as BRIDGE-DRAGGABLE-050 describes.
  - Tests: `DraggableTests.EscapeMidDragSpringsTheTargetBackToWhereItWasGrabbed`
- **BRIDGE-DRAGGABLE-067** — When `DragThreshold` is not set, the drag threshold shall be 3, and a contested touch's slop 10.
  - Tests: `DraggableTests.MovementBelowTheDragThresholdIsSuppressed`, `DraggableTests.AContestedTouchGrabsWhereItWinsAndDragsFromThereWithoutAJump`
- **BRIDGE-DRAGGABLE-100** — Without `Carry`, when `TouchHold` is not set, it shall be 0, so only a scroller contests a touch; a carry then wins by moving (BRIDGE-DRAGGABLE-112).
  - Tests: `DraggableTests.ATouchNoScrollerContestsGrabsOnThePress`
- **BRIDGE-DRAGGABLE-132** — When `DirectionLock` is not set, it shall be false.
  - Tests: `DraggableTests.DraggingMovesTheTargetByThePointerDelta`
- **BRIDGE-DRAGGABLE-106** — When `Lift` is not set, the draggable shall animate nothing on the grab.
  - Tests: `DraggableTests.ALiftPlaysWhenTheHoldWinsAndIsRevertedWhenTheReleaseSettles`
- **BRIDGE-DRAGGABLE-068** — When `ReleaseEase` is not set, the release shall ease with `Eases.OutQuint`.
  - Tests: `DraggableTests.TheDefaultReleaseEasesOutQuintOverAMassOneStiffnessEightyDampingTwentySpring`
- **BRIDGE-DRAGGABLE-069** — When `ReleaseMass`, `ReleaseStiffness` or `ReleaseDamping` is not set, the release spring shall use mass 1, stiffness 80 and damping 20 respectively.
  - Tests: `DraggableTests.TheDefaultReleaseEasesOutQuintOverAMassOneStiffnessEightyDampingTwentySpring`
- **BRIDGE-DRAGGABLE-070** — When `MinVelocity`, `MaxVelocity` or `VelocityMultiplier` is not set, the velocity shall be clamped to at least 0 and at most 50 (0 with `Carry`, so there is no throw) and scaled by 1 respectively.
  - Tests: `DraggableTests.VelocityDefaultsToUnscaledAndAtMostFifty`, `DraggableCarryTests.ACarryIsThrownOnlyWithAMaxVelocity`
- **BRIDGE-DRAGGABLE-071** — When `ScrollSpeed` is not set, the edge auto-scroll speed shall be 1.5, and when `ScrollThreshold` is not set, the edge band shall be 20 wide.
  - Tests: `DraggableTests.AutoScrollDefaultsToSpeedOnePointFiveInATwentyWideBand`
- **BRIDGE-DRAGGABLE-072** — When `Cursor` is not set, cursors shall be enabled, and when `OnHover` or `OnGrab` is not set, the draggable shall show `StandardCursorType.Hand` on hover and `StandardCursorType.SizeAll` while grabbed; with a `DragCarry.Source` set there shall be no default hover cursor.
  - Tests: `DraggableTests.TheDefaultCursorsAreHandOnHoverAndSizeAllWhileGrabbed`, `DraggableCarryTests.OnlyACarryWithoutASourceShowsADefaultHoverCursorAndTheHostShowsTheGrabCursor`
- **BRIDGE-DRAGGABLE-073** — When `ScrollInView` or `AnimateInView` is called without a duration, gap or ease, it shall animate over 350 ms × `Globals.TimeScale` with a gap of 0 and `Eases.InOutQuad`.
  - Tests: `DraggableTests.BringingIntoViewDefaultsToThreeHundredFiftyMillisecondsOfInOutQuadWithNoGap`

### Drop zones

- **BRIDGE-DRAGGABLE-075** — When `Drop.Group` is set on a control attached to a `TopLevel`, the control shall be a drop zone of that group in that `TopLevel` until the group is cleared or the control detaches; a zone that attaches again is registered after every zone already there.
  - Tests: `DropZoneTests.AZoneRegistersOnAttachAndLeavesOnDetach`
- **BRIDGE-DRAGGABLE-076** — When `Drop.Enabled` is false, or the zone is not effectively visible (itself or through an ancestor), the draggable shall not consider it.
  - Tests: `DropZoneTests.ADisabledOrHiddenZoneIsIgnored`
- **BRIDGE-DRAGGABLE-077** — When `Drop.Enabled` is not set, the zone shall be enabled.
  - Tests: `DropZoneTests.ADisabledOrHiddenZoneIsIgnored`
- **BRIDGE-DRAGGABLE-078** — While a draggable with a `DropGroup` is dragged past the threshold, and while the release that follows moves the target until it settles, the draggable shall hit test that group's usable zones in the target's `TopLevel` on every frame, comparing bounds as drawn in `TopLevel` coordinates (render transforms included), and never count the target or its descendants as a zone.
  - Tests: `DropZoneTests.CenterHitsTheZoneUnderTheTargetsCenter`, `DropZoneTests.AFlungCardTracksZonesThroughTheThrow`, `DropZoneTests.ATouchThatWonTheArenaTracksZonesAndDrops`
- **BRIDGE-DRAGGABLE-079** — With `DropHit.Center` the hit zone shall be one containing the drawn target's center; with `DropHit.Pointer`, one containing the grabbing pointer, with the zone held at release kept through the release; with `DropHit.Overlap`, the one whose bounds intersect the drawn target's over the largest non-empty area.
  - Tests: `DropZoneTests.CenterHitsTheZoneUnderTheTargetsCenter`, `DropZoneTests.PointerHitsTheZoneUnderThePointer`, `DropZoneTests.OverlapPicksTheLargestIntersection`
- **BRIDGE-DRAGGABLE-080** — When several zones hit (or, for `Overlap`, share the largest area), the zone registered last shall win.
  - Tests: `DropZoneTests.TheLastRegisteredZoneWinsATie`
- **BRIDGE-DRAGGABLE-081** — When the hit zone changes, the draggable shall set `Zone` to it (or null), remove the `:dragover` pseudo-class from the previous zone, set it on the new one, then raise `OnZoneChange` once.
  - Tests: `DropZoneTests.ZoneChangesRaiseOnceAndMoveThePseudoClass`
- **BRIDGE-DRAGGABLE-082** — A zone for which `CanDrop` returns false shall never become `Zone`; the best accepting zone is hit instead.
  - Tests: `DropZoneTests.ARejectedZoneNeverBecomesZone`
- **BRIDGE-DRAGGABLE-083** — When `DropHit` is not set, the draggable shall hit test with `DropHit.Center`.
  - Tests: `DropZoneTests.CenterHitsTheZoneUnderTheTargetsCenter`
- **BRIDGE-DRAGGABLE-084** — When the release of a drag that passed the threshold settles with `Zone` set, a draggable with a `DropGroup` shall raise `OnDrop` once, after `OnSettle`, with `Zone` naming the zone taken before `OnSettle` ran (even if `OnSettle` reset the draggable), then clear `Zone`, remove the `:dragover` pseudo-class and unsubscribe from zone-left notifications without raising `OnZoneChange`, even if `OnDrop` throws.
  - Tests: `DropZoneTests.SettlingOverAZoneDropsAfterOnSettle`, `DropZoneTests.ATouchThatWonTheArenaTracksZonesAndDrops`, `DropZoneTests.AResetInOnSettleStillDropsOnTheZone`, `DropZoneTests.AFlungCardTracksZonesThroughTheThrow`, `DropZoneTests.ExceptionInOnDropStillClearsZoneAndUnsubscribes`
- **BRIDGE-DRAGGABLE-085** — When that release settles with no `Zone`, the draggable shall raise `OnDropMiss` once, after `OnSettle`; with `DropMiss.ReturnHome` and the target away from its value at the grab (with `Carry`, BRIDGE-DRAGGABLE-122 and 123 instead), it shall first start springing the target back there with the release spring, a return that does not hit test, resolves no drop and ends in an `OnSettle` of its own.
  - Tests: `DropZoneTests.SettlingOverNothingMissesAndReturnsHome`
- **BRIDGE-DRAGGABLE-086** — When Escape cancels a drag that passed the threshold (BRIDGE-DRAGGABLE-050), a draggable with a `DropGroup` shall clear `Zone` and the pseudo-class without raising `OnZoneChange`, stop hit testing, raise `OnDropMiss` once after `OnRelease`, and never raise `OnDrop` for that drag.
  - Tests: `DropZoneTests.EscapeIsAMiss`, `DropZoneTests.EscapeAfterAWonTouchReturnsTheTargetToItsValueAtTheWinAndMisses`
- **BRIDGE-DRAGGABLE-087** — When the zone that is a draggable's `Zone` detaches, has its `Drop.Group` changed or cleared, or has `Drop.Enabled` set false, the draggable shall clear `Zone` and the pseudo-class and raise `OnZoneChange`, whether or not its target is moving.
  - Tests: `DropZoneTests.AZoneDetachingMidDragClearsZone`
- **BRIDGE-DRAGGABLE-088** — When `Stop`, `Reset`, `Disable` or `Revert` is called, mid-drag or while the release still moves the target, the draggable shall clear `Zone` and the pseudo-class and end the drop, raising neither `OnDrop` nor `OnDropMiss` for it; a grab during the release keeps `Zone`, and the drop resolves when the new release settles.
  - Tests: `DropZoneTests.RevertClearsZoneWithoutDropping`, `DropZoneTests.ARegrabMidThrowKeepsZoneAndDropsOnTheNextSettle`
- **BRIDGE-DRAGGABLE-104** — Without `Carry`, when the target leaves the visual tree mid-drag or while the release still moves it, the draggable shall clear `Zone` and the pseudo-class and end the drop, raising none of `OnZoneChange`, `OnDrop` and `OnDropMiss` for it. The drag itself ends as on a capture loss, also when the `Trigger` stays in the tree, and the target keeps its position until `Reset`.
  - Tests: `DraggableTests.ATargetRemovedFromUnderItsTriggerEndsTheDragAndForgetsAPendingTouch`, `DropZoneTests.ARowRemovedWhileItsHandleIsPressedDraggedOrThrownDropsNothingAndItsReusedContainerStartsClean`
- **BRIDGE-DRAGGABLE-089** — When `DropMiss` is not set, a miss shall leave the target where it settled, or fade its copy there (BRIDGE-DRAGGABLE-122).
  - Tests: `DropZoneTests.AZoneDetachingMidDragClearsZone`, `DraggableCarryTests.AMissFadesTheCopyWhereItIsAndRemovesIt`
- **BRIDGE-DRAGGABLE-090** — `Reparent(panel, index)` shall measure where the target is drawn, move it from its parent panel into `panel` at `index` (appended when null), reset both axes to 0 without raising `OnUpdate`, and fly it from the measured bounds into its new slot as a position-only one-shot shared element (BRIDGE-LAYOUT) over the release settling duration with the release ease; an `AnimateLayout` armed on the target in code shall be armed again once the flight lands.
  - Tests: `DropZoneTests.ReparentMovesIntoThePanelAndFliesFromWhereTheDragLeftIt`
- **BRIDGE-DRAGGABLE-091** — When the target's parent is not a `Panel`, `Reparent` shall throw `InvalidOperationException` and move nothing.
  - Tests: `DropZoneTests.ReparentOnANonPanelParentThrows`

### Carrying a copy

- **BRIDGE-DRAGGABLE-108** — With `Carry`, a grab shall set `Source` and `Item` to the source and its `DataContext` then, start `X` and `Y` at 0, and place a copy in the overlay layer of the source's `TopLevel` (never one nested around the source) exactly over the source as drawn, under either `FlowDirection`, at the grab and while it moves. The copy shall take the target's place for the axes, which move it in window units, for `Lift`, the bounds, drop-zone hit testing and the callbacks; the source shall not move, and a zone in the draggable's own target shall count.
  - Tests: `DraggableCarryTests.TheCopyStandsOverTheSourceInAScrolledListAndFollowsThePointerWhileTheSourceStays`, `DraggableCarryTests.TheCopyStandsOverATransformedSourceAndFollowsInWindowUnits`, `DraggableCarryTests.TheCopyIsInTheWindowsLayerFromInsideANestedOne`, `DraggableCarryTests.TheLiftPlaysOnTheCopy`, `DraggableCarryTests.ACarryDropsWhereItIsLetGoOnAZoneAroundTheListAndIsRemovedAfterOnDrop`, `DraggableCarryTests.ACopyStandsOnItsSourceInARightToLeftWindow`, `DraggableCarryTests.ATemplateInPlaceOfATextBlockFlowsRightToLeft`
- **BRIDGE-DRAGGABLE-109** — The copy shall be a snapshot of the source at the window's `RenderScaling`, or, when `ContentTemplate` is set, what it builds from `Item`, laid out in a box of the source's size and transform. It shall not be hit-test visible.
  - Tests: `DraggableCarryTests.TheCopyStandsOverTheSourceInAScrolledListAndFollowsThePointerWhileTheSourceStays`, `DraggableCarryTests.AContentTemplateIsBuiltFromTheItemInTheSourcesBox`
- **BRIDGE-DRAGGABLE-110** — With `Carry`, each accepted press on the trigger, one already handled included, shall call `DragCarry.Source` with the pressed visual; when it returns null the draggable shall leave the press alone. When `Source` is not set, the source shall be the draggable's target.
  - Tests: `DraggableCarryTests.ANullSourceLeavesThePressAlone`, `DraggableCarryTests.WithoutASourceTheTargetItselfIsCarried`, `DraggableCarryTests.AClickOnASourceStillSelectsItsListBoxItem`
- **BRIDGE-DRAGGABLE-111** — With `Carry`, a press with a source, a left mouse press included, shall join the pointer's arena (BRIDGE-GESTURES) at the source's depth and be pending as BRIDGE-DRAGGABLE-095, 098, 101 and 103 describe until it wins.
  - Tests: `DraggableCarryTests.AClickOnASourceStillSelectsItsListBoxItem`, `DraggableCarryTests.InASwipeRowAMouseCarriesFromTheSourceAndSwipesFromElsewhere`, `DraggableCarryTests.AHoldOnTheSourceBeatsTheRowsSwipeOnlyWhenItWins`
- **BRIDGE-DRAGGABLE-112** — A pending carry shall win when the pointer moves past `DragThreshold`, in any direction with both axes enabled and further along the axis than across it with one; with both disabled it shall never win. When `TouchHold` is above 0, a touch or pen shall win only by resting that long within 10 DIPs of its press, and a mouse still by moving.
  - Tests: `DraggableCarryTests.AMouseCarriesPastTheDragThresholdInAnyDirection`, `DraggableCarryTests.ACarryClaimsOnlyAlongAnEnabledAxis`, `DraggableCarryTests.ATouchThatMovesFirstScrollsWithATouchHoldAndOneThatRestsCarries`, `DraggableCarryTests.WithoutATouchHoldATouchCarriesAlongTheListBeforeItScrolls`, `DraggableCarryTests.AMouseCarriesByMovingWhateverTheTouchHold`
- **BRIDGE-DRAGGABLE-113** — A carry that wins by moving shall raise `OnGrab` and `OnDrag` on that move and drag from where the pointer was pressed; one that wins by its hold shall drag from where the pointer is then.
  - Tests: `DraggableCarryTests.AMouseCarriesPastTheDragThresholdInAnyDirection`, `DraggableCarryTests.ATouchThatMovesFirstScrollsWithATouchHoldAndOneThatRestsCarries`
- **BRIDGE-DRAGGABLE-114** — While a carry is held, the pointer shall be captured to the copy's host, and to nothing once the copy is removed.
  - Tests: `DraggableCarryTests.OnlyACarryWithoutASourceShowsADefaultHoverCursorAndTheHostShowsTheGrabCursor`, `DraggableCarryTests.EveryWayOutRemovesTheCopyDisposesItsBitmapAndRestoresTheSource`
- **BRIDGE-DRAGGABLE-115** — While the copy is out and the source shows `Item`, the source's opacity shall be `SourceOpacity`, applied after the snapshot. It shall be taken back, with no local value left behind, as the copy is removed or as soon as the source shows another item; at 1, its default, the opacity shall not be touched.
  - Tests: `DraggableCarryTests.TheSnapshotIsTakenBeforeTheSourceIsDimmed`, `DraggableCarryTests.ASourceRecycledForAnotherItemIsNoLongerDimmed`, `DraggableCarryTests.EveryWayOutRemovesTheCopyDisposesItsBitmapAndRestoresTheSource`
- **BRIDGE-DRAGGABLE-116** — `Stop` after the release, and `Reset`, `Disable`, `Revert` and a scope's revert at any time, mid-fade and mid-return included, shall remove the copy at once. Removing the copy shall dispose its bitmap.
  - Tests: `DraggableCarryTests.EveryWayOutRemovesTheCopyDisposesItsBitmapAndRestoresTheSource`
- **BRIDGE-DRAGGABLE-117** — Creating a draggable with both `Carry` and `Container`, and calling `Reparent` on one with `Carry`, shall throw `InvalidOperationException`.
  - Tests: `DraggableCarryTests.ReparentAndAContainerThrowWithCarry`
- **BRIDGE-DRAGGABLE-118** — While a carry is held, detaching or recycling its source shall not end the drag, and `Item` and `Source` shall stay what they were at the grab.
  - Tests: `DraggableCarryTests.ADropStillNamesTheItemWhoseRowWasRecycledOrRemovedMidDrag`, `DraggableCarryTests.ASourceRecycledForAnotherItemIsNoLongerDimmed`
- **BRIDGE-DRAGGABLE-119** — With `Carry`, when the draggable's own target leaves the visual tree, the draggable shall end a drag in progress as on a capture loss, but with no drop, no miss and no throw, and remove the copy at once.
  - Tests: `DraggableCarryTests.DetachingTheListEndsTheDragWithoutADropOrAMiss`, `DraggableCarryTests.EveryWayOutRemovesTheCopyDisposesItsBitmapAndRestoresTheSource`
- **BRIDGE-DRAGGABLE-120** — With `Carry`, the edge auto-scroll shall scroll the `ScrollViewer` that was nearest to the source at the grab, also once the source has been recycled, only while the pointer is inside its viewport, and shall not move the copy. `ScrollInView` shall do nothing, and `AnimateInView` nothing beyond `Stop`.
  - Tests: `DraggableCarryTests.AnEdgeScrollsTheSourcesListAndNotTheCopyUntilThePointerLeavesIt`
- **BRIDGE-DRAGGABLE-121** — When a carry's release settles over a zone, the draggable shall raise `OnSettle`, then `OnDrop` with `Zone` and `Item` readable, and then remove the copy, even if `OnDrop` throws. When a carry that never passed the threshold is let go, it shall resolve no drop and remove the copy at once.
  - Tests: `DraggableCarryTests.ACarryDropsWhereItIsLetGoOnAZoneAroundTheListAndIsRemovedAfterOnDrop`, `DraggableCarryTests.ADropStillNamesTheItemWhoseRowWasRecycledOrRemovedMidDrag`, `DraggableCarryTests.TheCopyIsRemovedWhenOnDropThrows`, `DraggableCarryTests.AHoldLetGoInPlaceResolvesNoDropAndLeavesNoCopy`
- **BRIDGE-DRAGGABLE-122** — When a carry misses, the draggable shall start fading the copy where it is over `Recipes.Tokens.Short`, raise `OnDropMiss`, and remove the copy as the fade ends, with no further `OnSettle`.
  - Tests: `DraggableCarryTests.AMissFadesTheCopyWhereItIsAndRemovesIt`, `DraggableCarryTests.ASecondGrabWhileAMissLeavesStartsClean`
- **BRIDGE-DRAGGABLE-123** — With `DropMiss.ReturnHome`, a missed copy shall instead spring, with the release spring, to its source as drawn when the return starts, and be removed after the `OnSettle` that return ends in, provided the source is attached, still shows an item equal to `Item` and is in view: effectively visible, and its drawn bounds intersecting the viewport of the scroller in BRIDGE-DRAGGABLE-120, if there is one. Otherwise, and under `ReducedMotion`, the copy shall fade.
  - Tests: `DraggableCarryTests.AReturnLandsOnTheSourceWhereItHasScrolledTo`, `DraggableCarryTests.ACopyWithNoWayHomeFadesInstead`, `DraggableCarryTests.APressThatWaitsWhileACopyFliesHomeLeavesTheReturnRunning`
- **BRIDGE-DRAGGABLE-124** — When Escape cancels a carry, the copy shall return to its source under the conditions of BRIDGE-DRAGGABLE-123 whatever `DropMiss` is, and otherwise fade where it is, `OnSettle` then coming at once, before `OnRelease`.
  - Tests: `DraggableCarryTests.AReturnLandsOnTheSourceWhereItHasScrolledTo`, `DraggableCarryTests.ACopyWithNoWayHomeFadesInstead`

## Invariants

- At most one pointer drives the draggable at a time, or waits to, and from the grab the trigger, or the copy's host with `Carry`, holds that pointer's capture until release. A pending press holds none.
- An axis with `Enabled = false` is never written, by the drag, the release, the setters or `Reset`.
- `OnSettle` fires at most once per release, after both axes have been written; `Velocity` and `Angle` are 0 when it fires. A `DropMiss.ReturnHome` return is not a release: it ends in an `OnSettle` of its own.
- `OnDrop` and `OnDropMiss` fire at most once per release, never both, and only for a draggable with a `DropGroup`.
- Once a drag has fully ended (its release or return settled, or it was canceled, stopped, reset, disabled or reverted), `Zone` is null and no zone carries `:dragover` from it.
- After `Stop`, the draggable holds no reference to a canceled overshoot or scroll animation, so no animation is canceled twice through it.
- At most one copy is out per draggable. Once it is gone, its bitmap is disposed, its source has its own opacity and no pointer is captured to its host.
- A target is driven by at most one gesture type (`Draggable` or `Transformable`) at a time.

## Edge cases

- A drag threshold of 0 starts the drag on any movement; the comparison is strictly greater than the threshold.
- A `ContainerFriction` or `ReleaseContainerFriction` outside `[0, 1]` is clamped. Friction 1 (`1 − f == 0`) skips both the drag cushion inversion at grab and the release overshoot.
- `MaxVelocity = 0`, the default with `Carry`, makes every release a pure snap with no throw. A release with nothing to play settles inside itself, so `OnSettle` and `OnDrop` or `OnDropMiss` come before `OnRelease`.
- `Reset` writes 0 even when 0 lies outside the container bounds; it does not clamp.
- The `X`/`Y` setters do not clamp to the bounds; only `Refresh`, a drag and a release do.
- Creating a second `Draggable` on a target that already has one does not throw (ownership only rejects a different gesture type); both then listen to the trigger.
- Without `Carry`, a press already handled by a child or by the trigger itself (as `ListBoxItem` does) never grabs, and never joins the arena.
- A carry cannot tell a `ListBoxItem`'s handled press from that of a slider inside the source, and takes the drag from either; `DragCarry.Source` returns null for a pressed visual that keeps its own drag.
- A scroller claims a touch after 5 DIPs, so a carry without `TouchHold` and with a larger `DragThreshold` loses it to a list that scrolls that way.
- A new carry started while a thrown copy is still in flight ends that release with neither a drop nor a miss, as `Reset` does: a copy cannot be caught, since the press lands on the row under it.
- A return moves only along the enabled axes, so with one disabled a copy whose source has scrolled the other way ends beside it.
- Two items that compare equal count as the same item, so boxed values and records find their way home.
- A snapshot crops what a `RenderTransform` set on the source itself, other than through Presto's shorthands, draws outside the source's layout box, as an exit ghost does.
- `ContentTemplate` content sees the styles and resources of the application and the window, not those of the page the source is on.
- A `ScrollViewer` that scrolls both ways contests a one-axis draggable and starts at 5 DIPs, before the draggable's 10, so a touch along the dragged axis scrolls it too, unless its content cannot scroll further that way. `TouchHold` lets such a target be dragged (`DraggableTests.ATouchTheScrollerTakesFirstScrollsAndRaisesNothing`).
- A hold let go in place raises `OnGrab`, `OnRelease` and `OnSettle`, but resolves no drop (`DropZoneTests.AHoldLetGoInPlaceOverAZoneResolvesNoDrop`).
- Inside a `Swipe` row, a contested draggable on X and the row have the same gate, so the deeper draggable wins and the row stays closed (`SwipeTests.AContestedDraggableInsideARowWinsTheMoveBothGatesPassOnAndTheRowStaysClosed`).
- On an axis it shares with a `Sheet` around it, a contested draggable loses: the sheet claims after 3 DIPs, before the draggable's 10. Only when one move passes both slops does the deeper draggable win (`SheetTests.OnASharedAxisTheSheetClaimsBeforeAContestedDraggableUnlessTheFirstMovePassesBothSlops`).
- Pointer capture loss (for example the window losing capture) ends the drag exactly like a release, including the throw.
- A direct `Revert` after another animation of the axes released their shorthands still logs BRIDGE-THREAD-049 beside a layout move, because `Animatable.Revert` renders the live axis animations back to their start; a `Reset` or a scope's revert does not.
- A target that returns to the tree mid-throw, as a recycled container's does, plays the throw on until `Reset`. `ItemsControl` rebuilds the content of a recycled container, so a draggable kept through recycling needs its target in the container's own template; one on the content belongs to one item and is created again with it.

## Threading and lifetime

- With `Carry`, one host control lives as long as the draggable, which keeps `Animate`, `XValue` and `YValue` the same across grabs; it is in the overlay layer only while a copy is out. `Source`, `Item` and the source's scroller stay referenced until the next grab. The drag depends on the draggable's own target staying in the tree, not on the source.
- UI thread only. The draggable captures `Engine.Current` at construction and uses that engine for pointer-time work (velocity timing, precision), since pointer events arrive when another engine may be ambient.
- It registers with the engine's current `Scope`; the scope's revert, or `Revert`, releases every handler and reverts a `Reparent` flight still in the air. Until then the trigger's and container's event handlers keep the draggable alive as long as those controls are.
- A pending press is held by its pointer's arena, which closes at the latest when the pointer is released; its hold runs in engine time.
- Velocity uses dilated engine time (`Engine.Now`), so `TimeDilation` and DevTools freezes apply.

## Reduced motion

- The drag itself is direct manipulation and is never reduced. The release, overshoot and scroll animations are ordinary engine animations, so `ReduceAll` collapses them to their end values like any other animation (CORE-REDUCED); the draggable has no reduced form of its own. A `DropMiss.ReturnHome` return is such an animation. A carried copy fades instead of returning under `ReducedMotion` (BRIDGE-DRAGGABLE-123), and that fade, a reduced form already, is not collapsed by `ReduceAll`. `Reparent`'s flight is a layout transition, so it lands in one frame under `ReducedMotion` (BRIDGE-LAYOUT). All but the carry's fade is untested.

## Allocation

- The per-frame drag update and the render callback allocate nothing of their own, the conversion into the parent's units included (`BridgeAllocationTests.ADragUnderAScaledAncestorAllocatesNothingPerFrame`); axis writes go through `Animatable.Set` (CORE-ANIMATABLE). A release allocates its animations (and, out of bounds, two overshoot animations); `XValue`/`YValue` are created once on first read. A contested press allocates its arena, one entry and their handlers, and the moves after it allocate nothing while it is pending (`BridgeAllocationTests.APendingTouchOnADraggableAllocatesItsArenaAndNothingPerMove`); its gate, and a direction-locked draggable's two crosswise gates, are built by `Refresh`, so a locked press allocates no more. A carry builds its gate on the press and its copy, with the snapshot's bitmap, on the grab; a carried move allocates nothing more than one in place (`BridgeAllocationTests.ACarriedMoveAllocatesNothingPerFrame`). Drop-zone hit testing allocates nothing per frame (`BridgeAllocationTests.DropHitTestingAllocatesNothingPerFrame`); only a zone change allocates, in the pseudo-class update and the zone-left subscription.

## Provenance

- No `dragSpeed`, as nothing has asked for it. `DragThreshold` is one number with no mouse/touch split (upstream: 3 mouse, 7 touch), because the other Presto drags share the 3-DIP threshold (BRIDGE-GESTURES); a touch gets a larger one only where it is contested (see The contested gate is `Crosswise`).
- Parameters are plain values, not function-based (`parseDraggableFunctionParameter`), except `ContainerBounds`, which is a delegate read on every measurement; `ContainerPadding` is a `Thickness`. Reason: a draggable has one target, so per-target functions buy nothing, and the bounds are the only option a control needed to change while live (`Pager`'s `Loop`).
- No container defaults to unbounded; upstream defaults to the document body, which has no counterpart here.
- The grab does not raise the target's z-index, because Avalonia's `ZIndex` orders siblings within one panel only, so lifting is the app's call (the Board sample lifts in `OnDrag`). Upstream passes a touch through to a scrollable child of the trigger and sets the trigger's `touch-action` to the axis it does not drag; here the gesture arena decides between the drag and a scroller around the target, and a scroller inside the trigger gets no pass-through.
- Cursors are set on the trigger (Hand / SizeAll), not on the document body (grab / grabbing), because Avalonia has no document body and no grab cursors.
- Upstream's `Transforms.normalizePoint`, which maps pointer points through the inverse of the parents' transforms, is restored (BRIDGE-DRAGGABLE-125), with two differences: the matrix is read on every frame rather than once at creation, and the threshold stays in window DIPs where upstream normalizes it (see Convert each frame's movement with that frame's transform, and Thresholds and slops stay in window DIPs).
- `DirectionLock` is not upstream; Motion has it as `dragDirectionLock` and GSAP Draggable as `lockAxis` (see `DirectionLock` is a bool, and `LockedAxis` reports the result).
- Not upstream: `CancelOnEscape` (see Decisions), `ReleaseInertia` (see Decisions), `XValue`/`YValue` (MotionValue sources, CORE-MOTIONVALUE), and `Refresh` re-aiming a release in flight, because a container resized mid-throw otherwise replaced the release with a muted zero-duration write, leaving the target stopped mid-air with no `OnSettle`.
- `Stop` cancels the overshoot and scroll animations and drops its references instead of removing the overshoot target, because canceling the overshoot on every grab removed additive tweens twice and corrupted the tween lists; the idempotent sibling removal underneath is a core deviation (CORE-COMPOSITION).
- The release's zero-duration axis writes rely on the core's top-level `Stretch` keeping its offset (CORE-TIMER), because stretching a 1e-11 setter otherwise scaled the offset by ~10¹⁴ and started the release late or never; release springs set their own velocity, which is why `Animatable` momentum is opt-in (CORE-ANIMATABLE).

## Decisions

- **A draggable shares its axes until a drag moves them.** An entrance or any other animation of X or Y plays on through creation, a refresh, a revert and a click, and the first move of a drag takes over where the target is drawn (BRIDGE-DRAGGABLE-135, 136). Reason: a draggable is usually created as its element arrives, and writing the axes then left a list's or calendar's items stranded partway through `FadeLeft` or `Fold`. Rejected: taking over at the press, as a click would strand the entrance too; waiting for the entrance to end before the target can be grabbed.
- **The first clamp waits for the target's slot.** Reason: before its first layout a target reads as standing at the container's corner, so `ContainerPadding` pushed it off its slot for good (BRIDGE-DRAGGABLE-134). Rejected: leaving it to the resize that follows, which comes 150 ms late and raises `OnResize`.
- **One live gesture per control.** `GestureOwners.Claim` throws when the target already has a live `Draggable`, `Transformable` or swipe tracker, the same type included, until that owner is reverted. Reason: two gesture objects on one control both handle its pointer events and move it twice, and a second claim of the same type used to overwrite the owner, so its `Revert` freed a control the first still drove; in practice this is a forgotten `Revert` before rebuilding, which should fail where it happens. Multi-touch on one element is a `Transformable`'s job, and separate controls dragged at once are unaffected. Rejected: handing over by reverting the old owner, which snaps the element back to its origin; allowing it.
- **Draggable reads engine time.** Velocity timing reads the engine's public `Now`, not the frame source's. Reason: the frame source keeps wall time while the engine is frozen or dilated.
- **Draggable samples velocity through `VelocityTracker` with upstream's clamping.** The draggable feeds the core `VelocityTracker` through an internal overload that clamps and rounds each sample when taken, from a zero-seeded three-sample stack as `draggable.js` does, and reports the strongest sample as the public tracker does. Reason: clamping each sample once means a mid-drag `Refresh` that changes the limits applies only to later samples, and the overload allocates nothing; the draggable's samples are speeds, never negative under the default `MinVelocity` of 0, so the strongest sample is upstream's plain maximum, and one selection rule serves both. Only a negative `MinVelocity` with a negative `VelocityMultiplier` tells them apart, where the throw now runs backwards instead of upstream's 0. Rejected: upstream's plain maximum as a second rule; feeding the public tracker unchanged.
- **The sampler keeps the motion of frames it does not sample.** A displacement that arrives under the 17 ms interval counts toward the next accepted sample instead of being dropped, as the public `Add` keeps it through its baseline (CORE-INERTIA-033); the interval and the three-sample window stay. Reason: the draggable has already applied that motion, so dropping it lost about two thirds of a fling's speed at 120 Hz and half at 60 Hz, and a throw went shorter on a phone than on a monitor. Rejected: shortening the interval, which makes one slow final frame decide the velocity.
- **The projection release stays the default; inertia is opt-in.** Without `ReleaseInertia` the release projects the throw and eases to the snapped, clamped destination; with it, each axis is flung at `Velocity·cos/sin(Angle)` with the bounds as `Min`/`Max` and the axis snap as `ModifyTarget` unless set, bypassing overshoot, cushion and `ReleaseEase`, ignoring the template's `Velocity`, `Min` and `Max`, and re-flinging on `Refresh` only when the rest point leaves the new bounds. Reason: the projection's feel is tuned through `ReleaseEase` or a release spring and the container cushion, all of which an inertia release bypasses, so existing draggables keep their tuning; a decay suits content flicked like a page, which is where `Pager` opts in. Rejected: rebuilding the release on inertia, as first planned.
- **Unset options drag the target freely; the feel constants are upstream's.** Without `Trigger`, an axis `Enabled` or `Composition`, `ContainerPadding`, `ReleaseContainerFriction` or `DirectionLock`, the target is its own handle, both axes move and write with the core default `Replace` and neither is locked out, the bounds are the container's box and the release cushions as the drag does (BRIDGE-DRAGGABLE-060 to 063, 065, 132). Reason: `CreateDraggable(control)` then drags the control, and each option narrows that. The 3-DIP threshold (067) is the one the other Presto drags share on their scroll axis (BRIDGE-GESTURES). The drag friction 0.8, `Eases.OutQuint`, the release spring (mass 1, stiffness 80, damping 20), the velocity limits 0 to 50, the scroll speed 1.5 and 20-wide band, and `ScrollInView`'s 350 ms `InOutQuad` (064, 068 to 071, 073) are kept from upstream; no other reason recorded.
- **Escape cancels a drag by default.** `CancelOnEscape` defaults to true, springing the target back to its grab value (BRIDGE-DRAGGABLE-050, 066). Reason: `Reorder` always cancels on Escape, as Windows drag and drop does, and a drag that cannot be backed out of strands the user mid-gesture. Rejected: keeping it opt-in, which left most draggables without it.
- **One pointer grabs, and only from an unhandled press.** A mouse and an uncontested touch or pen grab on the press; a contested one grabs when it wins the arena (see Only a contested touch waits). For mouse input only the left button starts a drag so right/middle clicks pass through to context menus and other handlers; other pointers' presses, moves, releases and capture losses are ignored mid-drag, and a press already handled never grabs (BRIDGE-DRAGGABLE-007, 008, 009, 029). Reason: a second pointer is multi-touch, which is a `Transformable`'s job, lifting a second finger must not abort an active touch drag, and a control that handled the press (a `ListBoxItem` selecting) owns it, as Avalonia's routing intends.
- **Only a contested touch waits.** A press joins the arena when a scroller above the target scrolls across the drag, or when `TouchHold` is set; every other press grabs at once (BRIDGE-DRAGGABLE-007, 094). Reason: a wait costs 10 DIPs of travel before the target moves, which a knob on a fixed stage should not pay, and every draggable outside a scroller keeps its feel. Rejected: joining for every touch, which makes free-standing draggables lag; joining for the mouse too, which would delay `OnGrab` and the grab cursor for input that never scrolls by dragging.
- **The contested gate is `Crosswise`, not the draggable's threshold.** 10 DIPs at 2:1, raised by a larger `DragThreshold` and not lowered by a smaller one. Reason: they are the numbers `Swipe` uses against the same scroller, whose recognizer starts at 5 DIPs on its own axis. A draggable on both axes never claims by moving, as no direction tells its drag from a scroll, unless a direction lock makes it contestable on one axis (see A lock makes a two-axis draggable contestable on one axis). Rejected: a touch `DragThreshold` of its own (upstream's 7), which would also slow the touches nothing contests.
- **The drag starts where the arena decided.** The grab point is the pointer's position at the win, not at the press. Reason: a 10-DIP slop measured from the press would show as a 10-DIP jump. Rejected: keeping the press as the origin, as the 3-DIP mouse threshold does, where the jump is too small to see.
- **`OnGrab` is raised at the win.** Reason: `OnGrab` means the target is held, and apps lift the card in it, so raising it at a press that turns into a scroll would flash every card a finger scrolls over. Rejected: raising it at the press with a matching `OnRelease` on a loss.
- **Catching a moving target captures at once.** A touch on a target whose release is in flight grabs on the press. Reason: a finger on a flying card means to stop it.
- **`TouchHold` is a number on the params, off by default.** Reason: a hold delays a lift that needs no delay outside a scroller, so it is the app's choice. Rejected: turning it on by default for two-axis draggables in scrollers, which would change every such card from a drag to a hold.
- **A carry drags a copy in the overlay layer, not the element itself.** Reason: nothing inside a scroller can draw outside it, and reparenting a container out of its list breaks the panel that owns it. `Presence` exits solve the same problem the same way. Rejected: turning off the list's clipping during a drag, which shows every other row too.
- **A carry extends `Draggable`.** Reason: thresholds, holds, zones, Escape and the callbacks are the same, and an app can turn a board card into a carried one by setting one property. Rejected: a separate `DragSource` class, or Avalonia's `DragDrop`, which carries data between apps but gives the app no visual to animate.
- **The copy is in the window's overlay layer, even from inside a sheet.** Reason: a carry exists to cross containers. This differs from ghosts, which stay in the nearest layer ([ARCHITECTURE](../../ARCHITECTURE.md) §4).
- **A carried copy's host takes the source's flow direction.** For a snapshot, which carries the source's own transform, that is the direction of the source's parent. Reason: a `ContentTemplate` lays out in place of the source, so it has to start at the same side, and a transform inside the copy runs as it does on the source. The axes still move the host in window units, where `X` runs to the right, as the pointer does. Rejected: a left-to-right host, in which a template starts at the wrong side.
- **A carry captures the pointer to the copy's host, not to the source.** Reason: Avalonia releases a capture when its element leaves the tree, so a capture on a row would end the drag as the list recycles it.
- **A carry always goes through the arena.** A mouse press joins too. Reason: grabbing on the press would take the click from every row of a list. It also settles the `Swipe` conflict for carries: the arena tells the row it lost, and the deepest element wins a tie, so the carry joins at its source's depth.
- **A carry's `TouchHold` stays the app's choice.** With it unset, a touch claims after 3 DIPs in any direction, before a scroller's 5, so a finger that starts on a source never scrolls. That suits a drag handle and not a whole row. Rejected: a different default under `Carry`, since one parameter with two defaults is harder to learn than the rule.
- **A carry that wins by moving starts from the press.** Reason: the copy then keeps the place under the pointer it was pressed at, however far the first move of a fast drag went, and its threshold is the 3 DIPs a mouse drag already jumps by unseen. Rejected: starting where the arena decided, as a contested touch does, which leaves the copy behind a fast mouse for the whole drag.
- **A carry has no throw.** `MaxVelocity` defaults to 0 with it. Reason: a copy aimed at a zone should land where it was let go, as the operating system's own drags do.
- **`DropMiss.Stay` fades the copy.** Reason: a copy cannot stay in the overlay, and the default has to leave nothing behind.
- **A return goes to the source's place now, or not at all.** Home is where the source is drawn when the return starts, and a source that is gone, shows another item or is out of view is no home. Reason: the list can scroll and recycle during the drag, and a copy flying to its old place would land on another row. In view is judged by the source's own scroller, as the list clips it there.
- **Escape sends a copy home whatever `DropMiss` is.** Reason: Escape springs every other draggable back too (BRIDGE-DRAGGABLE-050), and says "put it back" where a miss may mean anything.
- **A carry scrolls its list only from inside it.** Reason: the copy is meant to leave the list, and a zone level with an edge band would otherwise scroll the list, and the source with it, for as long as the copy is over the zone. In-place drags keep scrolling past the edge. Rejected: scrolling from anywhere beyond the edge for a carry too.
- **A recycled source is undimmed at once.** Reason: the element shows another item then, which nobody is dragging. It is not dimmed again when its item scrolls back, as that item may be in another element.
- **A snapshot is the default copy.** Reason: it needs no template and looks exactly like what was pressed, being taken when the drag starts, before `SourceOpacity` applies. A template is live, so it can show a count that changes; it fills the source's box, so its own alignment places a badge.
- **A picked source shows no hover cursor of its own accord.** With `DragCarry.Source` set, the default hand is off; an app sets `Cursor` on its sources, and an explicit `OnHover` still shows over the whole trigger. Reason: the trigger is then a whole list, most of which cannot be grabbed. Rejected: calling `Source` on every move to find out, when it is documented to run once per press.
- **`Lift` is opt-in and is reverted when the release settles.** It plays when the draggable wins its press (after a `TouchHold`, the hold), reverses on release and is reverted at the settle, before `OnSettle` and `OnDrop`. Off by default for the reason `TouchHold` is: a lift is the app's choice. The Board sets `Recipes.ReorderLift()`, which `Reorder` plays. Reason for the settle: a drop then measures the target at rest for `Reparent` and can animate the lift's own properties. Rejected: reverting when the reverse ends, which could land after an `OnDrop` animation of the same properties and undo it.
- **A grabbed pointer is closed to scrollers.** Every move of a grabbed pointer prevents gesture recognition, whether the press grabbed at once or after the arena. Reason: Avalonia's recognizer tracks a press that was handled and captured, so it took an uncontested touch after 5 DIPs and the draggable released with a throw. Rejected: preventing it only after a contested win, which leaves a touch on a two-axis card half dragged.
- **Teardown mid-drag is quiet.** A container leaving the tree keeps its last bounds without throwing, and a `Reset` inside `OnSettle` starts the next drag clean (BRIDGE-DRAGGABLE-023, 039). Reason: both happen while a view tears down or recycles a card, where an exception or a stale tail would break the code doing it.
- **A draggable is animated by name through its own member table.** `X`, `Y`, `ProgressX` and `ProgressY` resolve through the core's member table (CORE-TARGETS), as do the internal overshoot and auto-scroll coordinates, so `Presto.Animate(draggable, …)` (anime.js's idiom, and how `Pager` travels) works in trimmed and NativeAOT apps. Reason: the reflected path loses these members under NativeAOT.
- **Convert each frame's movement with that frame's transform.** The pointer's movement is taken into the parent's units through the parent's transform to its `TopLevel` as it is on that frame (BRIDGE-DRAGGABLE-125). Reason: an ancestor can zoom or rotate mid-drag (Ctrl+wheel on a zoomable board while a card is held), and a matrix taken at the grab, as upstream takes one at creation, would mis-scale every move after that. Rejected: reading `e.GetPosition(parent)` and diffing it, as the edge auto-scroll moves the parent under a still pointer and is already added to the coordinates, so it would be counted twice; capturing the matrix at the grab or at creation.
- **The linear part only.** Movement, the auto-scroll compensation and the in-view offsets go through the 2×2 part of the transform, with no translation. Reason: deltas need no translation, and a 2×2 inverse costs nothing per frame; a frame whose matrix cannot be inverted (a scale of 0) moves nothing, rather than throwing or jumping. Rejected: a full projective mapping, as a `RotateX`/`RotateY` perspective ancestor approximated by its affine part is an edge case.
- **Thresholds and slops stay in window DIPs.** `DragThreshold`, the contested slops and the hold slop are measured before the conversion (BRIDGE-DRAGGABLE-010). Reason: they measure how far a hand moved before it meant to drag, so they must not shrink on a zoomed board, and they are shared with the other gestures in the arena, which measure in window DIPs too (BRIDGE-GESTURES-011). Rejected: upstream's normalized threshold.
- **Velocity is in the parent's units.** `Velocity` and `Angle` come from the converted movement (BRIDGE-DRAGGABLE-030), and `MinVelocity` and `MaxVelocity` are in the same units. Reason: a throw lands `Velocity × 150` parent units away, which is the same window distance whatever the scale, so a flick on a zoomed board goes as far as the hand suggests, and in the direction it moved. Rejected: window-unit velocity converted only at the throw, as the release springs and `Velocity` as `OnRelease` reads it would then disagree with the axes they drive.
- **`DirectionLock` is a bool, and `LockedAxis` reports the result.** Reason: a fixed axis is already `Enabled = false` on the other one; what was missing is choosing the axis from the gesture. There is no `OnLock` callback, as the lock commits on the move that raises the first `OnDrag`, which reads `LockedAxis` (BRIDGE-DRAGGABLE-127). Rejected: an `Orientation?` parameter; a separate lock threshold, as one number is easier to tune and the drag already waits for it.
- **The lock is judged in the parent's units.** The travel since the grab is converted as the drag's movement is (BRIDGE-DRAGGABLE-125) before its axes are compared. Reason: the axes it chooses between are the parent's, and under a rotated ancestor a drag along the screen's horizontal can be the target's Y. Rejected: comparing window DIPs, as the thresholds do, which would lock a rotated card to the wrong axis.
- **A lock makes a two-axis draggable contestable on one axis.** Among scrollers of one axis it joins with the crosswise gate of a one-axis draggable on the other axis, `TouchHold` included (BRIDGE-DRAGGABLE-131). Reason: it is the only way a lock helps on touch inside a list: a drag across the list goes to the card, a drag along it scrolls, and `TouchHold` still drags either way. It is opt-in, so no existing draggable changes, and with scrollers on both axes nothing tells the two apart, so it stays as two-axis draggables are. Rejected: leaving a locked draggable uncontested, which grabs every touch and never lets the list scroll from it.
- **A grab on the press is reported to the arena before `OnGrab`, and `TouchHold` is the opt-out.** Reason: no other Presto gesture can then take the press after `OnGrab` and `Lift` have run (BRIDGE-DRAGGABLE-133); a draggable with `TouchHold` is contested and joins the arena on its own axis instead (BRIDGE-DRAGGABLE-094, 096). See BRIDGE-GESTURES, "The grab is reported to the arena".
- **VelocityTracker is a public core type.** See CORE-INERTIA.
- **Sibling removal is idempotent.** See CORE-COMPOSITION.
- **Spring momentum on retarget is opt-in.** See CORE-ANIMATABLE.
- **One owner per element.** See BRIDGE-TRANSFORMABLE.
- **The axis `Modifier` stays re-applied on release, documented as needing idempotence.** From the release on, the animatable re-applies an axis modifier to its own output, and `DraggableAxisParams.Modifier` documents that it must be idempotent. Reason: the only feature it hurt, pull-to-refresh, damps its travel itself instead (BRIDGE-PULL). Rejected: changing how the release applies the modifier.
- **Zones are attached properties on a new `Drop` class, matched by a string group.** Reason: zones are usually declared in XAML next to their content, while draggables are created in code; a string key lets the two meet without holding references. Rejected: `DraggableParams.Zones` as a control list (stale when zones are templated or recycled); a zone-side `Accepts` type filter (`CanDrop` on the draggable is enough and has the dragged item in hand).
- **The zone's switch is `Drop.Enabled`.** Reason: `Reorder`, `Ripple`, `Tilt`, `Magnetic` and `Accordion` spell theirs so.
- **`MapTo` is a `PropertyKey`.** See "One key type for every key-taking API" (CORE-TARGETS).
- **Zones are found per `TopLevel` through a registry the attached property maintains on attach/detach.** Reason: hit testing stays a walk over a short list with no visual-tree search per frame. Rejected: scanning the tree on grab (misses zones that appear mid-drag, costs per grab).
- **Hit testing defaults to the target's center; `Pointer` and `Overlap` are opt-in.** `Center`: the drawn target's center lies inside the zone's bounds. `Pointer`: the grabbing pointer lies inside. `Overlap`: the zone with the largest intersection with the drawn target's bounds, any intersection counting. Ties go to the zone registered last (topmost by convention). Reason: center is what users expect for cards; pointer suits large or offset-grabbed targets; overlap removes dead gaps between adjacent zones (Board's column spacing). Rejected: nearest zone by distance (Board's earlier rule), which always picks something and so cannot express "dropped nowhere".
- **The hover tracks the drawn target through the release throw, and the drop resolves when the release settles.** Reason: a flung card drops where it visibly comes to rest, as Board did with `OnUpdate`/`OnSettle`. Rejected: resolving at pointer release from the projected destination, which disagrees with what the user sees when bounds or friction cushion the throw.
- **The draggable does not reparent on its own; `Reparent` is an explicit helper called from `OnDrop`.** Reason: what a drop means (move, copy, delete, update a view model whose template then moves the item) is the app's; but the measure-before-reparent ordering is subtle enough to package once.
- **A zone `CanDrop` rejects is skipped, not a blocker.** The hit falls to the best zone that accepts, or to none. Reason: a rejected zone under an accepting one (a locked column over the board) should not hide the accepting one, and "over a zone that refuses" is no different to the drop from "over nothing". Rejected: a rejected hit clearing `Zone` even when another zone accepts.
- **During the drag, zones are hit tested once per frame after both axes are written.** The drag frame tests in its update rather than in each axis's render callback, which runs once per axis write. Reason: a diagonal move would otherwise be tested half-applied, raising a spurious `OnZoneChange` at a corner. The release has no such split and tests in the render callback.
- **Escape is a miss, raised at cancel time.** With `CancelOnEscape` (the default), the drag already springs home (BRIDGE-DRAGGABLE-050); it clears the zone, stops hit testing and raises `OnDropMiss` right after `OnRelease`, never `OnDrop`, so `ReturnHome` adds nothing. Reason: the outcome is known when the key is pressed, and the app can react while the target is still springing back. Rejected: waiting for the return to settle.
- **A drop or a miss clears `Zone` without `OnZoneChange`.** Reason: `OnDrop` and `OnDropMiss` already report the end of the hover, and a trailing `OnZoneChange(null)` would make every drop look like a leave first. A zone that leaves mid-drag (BRIDGE-DRAGGABLE-087) is not a resolution, so it does raise `OnZoneChange`.
- **The drop target is taken before `OnSettle`.** `OnDrop` names the zone the release settled over even when `OnSettle` calls `Reset`, which clears `Zone`. Reason: `Reset` from `OnSettle` is the common way to land a card (BRIDGE-DRAGGABLE-039), and it must not swallow the drop it precedes.
- **The `ReturnHome` return is not a release.** It starts before `OnDropMiss` (so `OnDropMiss` can stop or reset it, as `OnRelease` can cancel a release), does not hit test, resolves nothing, and ends in its own `OnSettle`, as any other non-drag motion of the axes (`AnimateInView`, a scripted `Animate.Set`) does. Reason: `OnSettle` then always means the target came to rest, and "at most once per release" stays true. Rejected: suppressing the second `OnSettle`, which would leave an app with no signal that the target is home.
- **Only a drag that passed the threshold resolves a drop.** A press released without moving, or a settle of a motion the drag did not start, raises neither callback. Reason: a click on a card is not a drop on the zone it already sits in.
- **A grab during the release keeps `Zone`; `Stop` clears it.** The grab halts the release without `Stop`'s zone clearing, so a card caught mid-throw resolves against the zone it is over when the new release settles. `Stop`, `Reset`, `Disable` and `Revert` end the drop with neither callback. Reason: catching a flung card continues the same gesture, while the public calls are the app taking over.
- **A target that leaves the tree drops nothing.** Reason: a row archived mid-drag or mid-throw takes its item with it, and the drop was raised for that item from inside the removal. The app hears `OnRelease` for a drag cut short and calls `Reset` for the container's next item. Rejected: raising `OnDropMiss`, which the app would answer by sending home a card that is gone.
- **A draggable listens for zones leaving only while it holds one.** It subscribes to the registry's internal event when `Zone` becomes non-null and unsubscribes when it clears. Reason: the event is static, so a permanent subscription would keep every draggable with a `DropGroup` alive until it is reverted.
- **Drop targets stay small for v1.** `OnDrop` fires when the release settles only, never early at release; zones get no routed `Drop.DragEnter`/`DragLeave`/`Dropped` events, as the `:dragover` pseudo-class covers zone styling; `Reparent` lives on `Draggable`, not as a general `PrestoAvalonia` helper, as only a drop needs it; the class is named `Drop` despite Avalonia's `DragDrop`, because `presto:Drop.Group` reads as what it declares and the namespace keeps them apart. Rejected: an early `OnDrop` for long releases; zone-side routed events; the name `DropZone`.
- **`Reparent` flies like the release settles and keeps the target's own layout transition.** The flight lasts the release spring's settling duration at rest, less the spring's rest tail (`Spring.RestDuration` × `Globals.TimeScale`) unless `ReleaseEase` is itself a spring, as a `DropMiss.ReturnHome` return does, and eases with `ReleaseEase` (`Eases.OutQuint` by default, the spring's ease when it is a spring). It is position-only and one-shot, and the draggable owns it, so a scope revert, which reverts the draggable, cannot orphan it; a code `AnimateLayout` it displaces is armed again when it lands, while a XAML `Animate.Layout` re-arms itself. Reason: the landing then reads as the end of the release, and a card keeps the reflow it had between drops. Rejected: a duration parameter, which every caller would set to the release's; easing size, as a dropped card keeps its size.
- **`Reset` writes 0 unclamped.** Both axes go to 0 even when the container's bounds exclude it. Reason: reset means the origin, the transform the target had before the draggable, as upstream's `reset` (`setX(0)`, `setY(0)`) does. Rejected: clamping into the bounds, which would make `Reset` land somewhere other than where the target started.
- **`Reset` skips axes already at 0.** `Reset`, and with it `Revert`, still aims the destination and snapped values at 0 but writes an axis only when it doesn't already read 0; an axis mapped to an unset property such as `Canvas.Left` reads NaN and is written. Reason: when another animation of the axis has released its shorthand, the 0 write creates a transform only for `Revert` to drop it, and that creation is what trips BRIDGE-THREAD-049 beside a layout move. Rejected: exempting identity writes from the warning, which would include the shorthand silently, so a later real write would never warn.
- **`Reset` lets go of the pointer.** It drops the capture and the arena's grab record. Reason: `Reset` ends the drag, so the draggable has no more use for the pointer and ignores its later release or capture loss, and a record left behind refused every later press of the one mouse pointer (BRIDGE-GESTURES-014). Rejected: ending every grab record in the arena on `PointerCaptureLost`, as `Reset` was the only way out that did not let go; clearing the records as a `TopLevel` closes, which leaves the same window refusing a press.
- **`Disable` pauses the ticker, not the throw.** It stops what the held drag drives, its ticker and the grab's scroll into view, and leaves a release alone. Reason: "drops the drag in progress" is about the pointer, and the gallery's Swipe deck disables a card and then retargets its axes. Rejected: halting as `Stop` does, which also pauses a coasting release and raises `OnSettle` inside `Disable`.
- **A target that leaves without its trigger ends the drag from its own detach.** When the trigger is the target or inside it, the capture loss Avalonia raises as it detaches ends the drag; otherwise the draggable releases as the target detaches (BRIDGE-DRAGGABLE-104), and it forgets a pending press in every case. Reason: nothing else told the draggable, so the drag moved a detached target until the release, and a pending touch could still grab it. Rejected: releasing on every detach, which would start the throw before the detach has paused the target's animations.
- **Drop cleanup runs in `finally`.** `HandleSettle` runs `MoveZone(null)` in a `finally` block around `OnDrop`. Reason: an exception in user drop code must not leak `:dragover` or a static `DropZones.Left` subscription.
- **A drag is in one phase.** `DragPhase` (idle, pending, grabbed, dragging, released) replaces three flags. Reason: the flags excluded each other, and `Reset`, `Disable`, `Grab` and `Release` each cleared them by hand. A carry's press can wait in the arena while an earlier copy still flies home, so the pending pointer is kept beside the phase, which stays released until that flight settles. The flags that hold in several phases stay. Rejected: the same in `Sheet`, `Pager`, `PullToRefresh`, `Ripple`, `ProgressRing` and `Transformable`, whose flags are mostly independent.
- **`Draggable` is split into partial files by subject, with the carried copy as a class.** `Draggable.Input.cs`, `Draggable.Throw.cs` and `Draggable.Zones.cs` hold parts of one class, as they share most of their state and separate classes would pass it back and forth. `CarriedCopy` is a class because the copy has its own fields and its own end.

## Non-goals

- Multi-touch pan, pinch or rotate (BRIDGE-TRANSFORMABLE).
- Per-axis velocity: `Velocity` is a speed with an `Angle`.
- Reordering items in a list (BRIDGE-REORDER owns its own pointer).
- Draggables are created in code; drop zones are declared through `Drop` attached properties.

## Open items

- No tests for reduced-motion behavior of the release.
