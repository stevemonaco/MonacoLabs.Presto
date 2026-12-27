# Gestures that are cut short let go

## Why

A code review claimed that gestures leave state behind when they are interrupted: reset, turned off, detached or canceled by the platform. Reproducing the claims against headless windows confirmed these, all reachable from ordinary app code:

- **One interrupted drag can turn off every swipe, reorder, sheet and pull in the app.** `Draggable.Reset()` mid-drag keeps the pointer. If the capture is then lost without a release (the card is removed, the window closes, the platform cancels it), the desktop's one mouse pointer stays recorded as grabbed, and the arena refuses every later press. In the drag's own window the next release clears it; if that window has closed, nothing does.
- **`Draggable.Disable()` mid-drag leaves the drag's ticker running.** It writes the axes every frame, so a later animation of `X` never moves the target (asked for 150, stayed at 20), and near a scroller's edge it scrolls the page to its end by itself (34 to 1 462 DIPs in 2 s).
- **A swipe-to-dismiss loses its command** when `ReduceAll` is on or the tokens' `Short` is 0: the row slides out and stays there, visible, with nothing run.
- **A `Pager` stops autoplaying for good** when it is detached mid-drag, when a touch on it is canceled, or when a page scroll starts on a button inside a slide.
- **A `PullToRefresh` removed mid-pull runs its refresh**, on a control that is gone, and stays registered with the reduced-motion signal until that work ends.

## What

1. `Draggable.Reset` lets go of the pointer, as `Disable` does.
2. `Draggable.Disable` mid-drag stops the drag completely: nothing is written or scrolled afterwards.
3. A `Draggable` whose target leaves the tree while its separate `Trigger` stays ends its drag, as BRIDGE-DRAGGABLE-104 already says, and forgets a pending press.
4. A dismiss runs its command and hides the row however short its slide is.
5. Clearing the swipe properties, or `Reorder.Enabled`, under a pressed pointer leaves that press to the other gestures and the scroller.
6. A `Pager` detached mid-drag autoplays and settles normally when it is attached again. Its press hold ends as soon as something outside the pager takes the pointer or the platform cancels it.
7. A `PullToRefresh` detached mid-pull drops the pull: no refresh, content back at 0.
8. `CreateTransformable` throws for a `MinScale` that is not positive, or above `MaxScale`.

**What does not change**
- The arena itself (`GestureArena.cs`), and the public API's shape.
- A throw already let go of runs on after `Disable`, and settles.
- Losing the capture still counts as a release for a swipe, a pull and a reorder (BRIDGE-SWIPE-022, BRIDGE-PULL-016, BRIDGE-REORDER-031).
- `Stop` mid-drag still pauses a drag that the next move takes up again.

## Decisions

**`Reset` lets go of the pointer.**
- `Reset` calls `ReleasePointer`, which drops the capture and the arena's grab record and stops listening for Escape.
- Reason: `Reset` ends the drag, so the draggable has no more use for the pointer, and its later release or capture loss is ignored because no drag is in progress. That is how the record outlived the press.
- The record's own end at the pointer's release stays, as a backstop.
- Rejected:
  - Ending every grab record in the arena on `PointerCaptureLost`. A grab whose capture is lost already lets go; `Reset` was the only way out that did not.
  - Clearing records when a `TopLevel` closes. It treats one symptom, and the same window would still refuse a press.

**`Disable` pauses the ticker, not the throw.**
- Reason: "drops the drag in progress" is about the pointer. BRIDGE-DRAGGABLE-088 already speaks of `Disable` while the release still moves the target. The gallery's Swipe deck disables a card and then retargets its axes, and halting would raise a settle inside `Disable`.
- Rejected: `Halt`, which also pauses a coasting release and calls `OnSettle`.

**A target that leaves without its trigger ends the drag from its own detach.**
- When the trigger is the target or inside it, Avalonia raises the capture loss as it detaches, and that path stays as it is. Otherwise nothing told the draggable, so the drag went on moving a detached target until the release, and a pending touch could still grab it.
- The handler leaves the arena in every case and releases only when the trigger is outside the target.
- Rejected: releasing on every detach. It would start the throw before the detach has paused the target's animations, instead of after, for every draggable that works today.

**The dismiss's command is set before its slide starts.**
- `_dismissing` is assigned before `Animatable.Set`, whose completion then finds it, whatever the duration. The separate call under reduced motion goes.
- Reason: a zero-length `Set` completes inside the call, and `ReduceAll` or a `Short` of 0 makes it one. Reduced motion had a special case for exactly this.

**A gesture that is turned off leaves the arena.**
- `SwipeTracker.Release` and `ReorderList.Drop` call `GestureArena.Leave`.
- Reason: the released member ignored its callbacks but still won, so the arena captured the pointer for it and stopped the scroller's recognizer, and the drag went nowhere.
- `SwipeTracker` keeps its `_released` guard: a member that leaves once the arena has closed is still told how the press ended.
- Rejected: `Leave` in every detach handler. The pressed element leaves the tree with the control, its capture loss closes the arena, and probes of `Swipe`, `Reorder` and `PullToRefresh` found none open afterwards.

**The pager hears a lost press through its own `PointerCaptureLost`.**
- Avalonia raises it on the pager only when the capture goes to nothing or to an element outside it, so a slider or button inside a slide that takes the pointer keeps the hold, and so does the pager's own drag.
- Reason: the pager waited for a release at the root, which never comes for a canceled touch or one a scroll recognizer took, and each touch is a new pointer, so no later release ended it.
- Rejected: ending the hold in the draggable's `OnRelease`, which misses a press on a button, where the draggable never joins.

**A pull whose control is removed is dropped, not released.**
- Detaching lets go of the pointer and puts the content back at 0 at once, without calling `Refresh`.
- Reason: nobody let go past the threshold; the page went away under the finger. BRIDGE-PULL-016 (a lost capture settles as a release) keeps applying while the control is attached.
- Rejected: only unregistering the reduced-motion follower, which would still start work for a page that is gone.

**`MinScale` must be positive.**
- `CreateTransformable` throws `ArgumentOutOfRangeException` for a `MinScale` of 0 or less, and for a `MaxScale` below `MinScale`.
- Reason: at scale 0 the focal point math divides by zero, and the translation stays NaN from then on. A negative scale mirrors the content. Reversed limits already throw, but from `Math.Clamp` in the middle of the first gesture.
- Rejected: clamping to a tiny positive scale, which hides the mistake and leaves content nobody can see or grab.

## Spec changes

**BRIDGE-GESTURES** (`gesture-arbitration.md`)
- 013, add: a gesture that is turned off while its press is pending shall leave the arena, so the press goes to the remaining members or the scroller.
- 014, add: a `Reset` mid-drag lets go of the pointer.
- Decision "The grab is reported to the arena, not inferred from the capture": its example of a gesture that never lets go (a `Reset` mid-drag) no longer applies. Keep the release as a backstop and say so.

**BRIDGE-DRAGGABLE** (`draggable.md`)
- 057, add: `Reset` shall release the pointer capture.
- 058, reword: "When `Disable` is called, the draggable shall drop the drag in progress and the pointer capture, restore the cursor and stop listening for pointers, leaving the target where it is and neither writing its axes nor scrolling afterwards; a release already in flight shall run on and settle. `Enable` …" (rest unchanged).
- 101: "… or the trigger **or the target** leaves the visual tree, while a press is pending …".
- 104, add: also when the `Trigger` stays in the tree.
- Add the decisions on `Reset`, `Disable` and a target that leaves without its trigger.

**BRIDGE-SWIPE** (`swipe-actions.md`)
- 027, add: also when the slide has no length (`ReduceAll`, or a `Tokens.Short` of 0).
- 049, reword: the released tracker shall leave the arena, so the pointer is not captured for it, and shall ignore any callback still in flight.
- Add the decision on the command's order.

**BRIDGE-REORDER** (`reorder.md`)
- Add: "When `Reorder.Enabled` becomes false while a press is pending, the list shall leave the pointer's arena, and a later move shall not capture the pointer for it."

**BRIDGE-PULL** (`pull-to-refresh.md`)
- Add: "When the control is detached mid-pull, it shall let go of the pointer and put the content back at 0 at once, without calling `Refresh` or registering for `ReducedMotionChanged`."
- 016: "… lost mid-pull **while attached** …".

**BRIDGE-PAGER** (`pager.md`)
- 023, add: a press shall stop holding autoplay when it is released, when the pointer is captured outside the pager, or when the platform cancels it.
- 039, add: and end a drag in progress, so a pager attached again autoplays and settles its next drag.
- Decision "Autoplay holds on press, not on the grab": the hold ends at the release or as the pager loses the pointer.

**BRIDGE-TRANSFORMABLE** (`transformable.md`)
- Add: "When `MinScale` is not positive or `MaxScale` is below `MinScale`, `CreateTransformable` shall throw `ArgumentOutOfRangeException` and claim nothing."
- Add the decision.

## Tasks

Tasks 1 to 4 share no source, test or spec file, except that task 2 needs task 1's `Draggable.Reset` for the arena test it adds.

1. **Draggable** (`Draggables/Draggable.cs`).
   - `Reset` calls `ReleasePointer` in place of `StopListeningForEscape`; `Disable` pauses `_updateTicker`; `HandleDetached` leaves the arena, and releases when the trigger is outside the target.
   - `DraggableTests.ResetMidDragLetsGoOfThePointer`: the capture is null.
   - `DraggableTests.DisableMidDragStopsWritingAndScrolling`: held in a scroller's edge band, then disabled, the offset stays and a later `X` animation reaches its end.
   - `DraggableTests.DisableLeavesAThrowRunningToItsSettle`.
   - `DraggableTests.ATargetRemovedFromUnderItsTriggerEndsTheDragAndForgetsAPendingTouch`: a theory over held and pending.
2. **Swipe, Reorder and the arena's spec** (`Gestures/SwipeTracker.cs`, `ReorderList.cs`).
   - `Commit` sets `_dismissing` first; `Release` and `Drop` leave the arena.
   - `SwipeTests.ADismissRunsItsCommandHoweverShortItsSlide`: a theory over `ReduceAll`, `Short` 0 and `ReducedMotion`: the command runs once and the row is hidden.
   - `SwipeTests.ClearingTheActionsUnderAPressLeavesItToTheScroller`: pressed on the row's content, the capture does not move to the row, and recognition is not prevented.
   - `ReorderTests.DisablingUnderAPendingPressCapturesNothing`.
   - `GestureArenaTests.ADragResetAndThenLeftWithoutAReleaseRefusesNoLaterPress`: one mouse pointer reused across two windows, the first closed after `Reset`. It needs a helper that keeps its `Pointer`, as `Touch` makes a new one per press.
3. **Pager** (`MonacoLabs.Presto.Avalonia.Controls/Controls/Pager.cs`).
   - Clear `_dragging` on detach; end the press on the pager's `PointerCaptureLost`.
   - `PagerTests.APagerDetachedMidDragAutoplaysAndSettlesOnceAttachedAgain`.
   - `PagerTests.ACanceledPressStopsHoldingAutoplay`: a theory over a canceled touch and a mouse whose capture is lost.
   - `PagerTests.AScrollThatStartsOnAButtonInASlideStopsHoldingAutoplay`.
4. **PullToRefresh** (`MonacoLabs.Presto.Avalonia.Controls/Controls/PullToRefresh.cs`).
   - Split letting go of the pointer out of `Lift`, and call it on detach.
   - `PullToRefreshTests.DetachingMidPullDropsThePullWithoutRefreshing`: past the threshold, no call and no follower, and attached again the next pull works.
5. **Transformable** (`Gestures/Transformable.cs`, the exception doc on `PrestoAvalonia.CreateTransformable`).
   - `TransformableTests.ScaleLimitsThatAreNotPositiveOrAreReversedThrow`: and the target can still be given another gesture.
6. **CHANGELOG** entries: the fixes, and the new exception.
7. **Visual checks on Desktop.**
   - `--page carousel`: with a mouse, drag and let go; autoplay resumes once the pointer leaves.
   - `--page swipe-deck`: fling cards away and undo; each leaves as before.

## Open questions

None.
