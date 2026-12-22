# Draggable under transforms, a direction lock, and swipe rows

## Why

Three `Draggable` gaps from the backlog, all about which units and which axis a press drives, and which gesture owns it:
- **A drag under a transformed ancestor outruns the pointer** ([BRIDGE-DRAGGABLE]). Confirmed in the source:
  - `HandlePressed` and `HandleMoved` read `e.GetPosition(null)`, in window DIPs, and `Update` adds each frame's window delta straight to `_coordX`/`_coordY`. Those coordinates are written to `X`/`Y`, or to a mapped layout property.
  - Both are in the units of the target's visual parent. The translation applies last in the target's own group (BRIDGE-TRANSFORMS-003), so the target's own transform never enters.
  - So under an ancestor scaled by 2 the target moves twice as far as the pointer. Under one rotated by 90° a rightward drag moves the target down the screen. Rotated and skewed ancestors matter as much as scaled ones.
  - `Velocity` and `Angle` come from the same window deltas, so the throw and an inertia release are off by the same factor and turned by the same angle.
  - The gallery's Arena card has its own pointer handlers for that reason (ARCHITECTURE §5).
- **No direction lock** ([BRIDGE-DRAGGABLE]). There is no drag that commits to the axis it first moves along, which Motion calls `dragDirectionLock` and GSAP Draggable calls `lockAxis`. draggable.md does not mention one.
- **A `Swipe` row steals a press from a draggable inside it** ([BRIDGE-SWIPE], and BRIDGE-DRAGGABLE's Open items):
  - Without `Carry`, an uncontested draggable handles the press and captures the pointer on its trigger. That includes a mouse, and any touch no scroller contests.
  - The row's `SwipeTracker` joins the arena on handled presses too, after the capture. The arena, opened late, watches the draggable's trigger and never sees a capture change.
  - The row's gate then wins at 3 DIPs (mouse) or 10 DIPs (touch) and captures the row, and the draggable takes the capture loss for a release and throws.

anime.js had the first one right. `draggable.js` maps every pointer position through the inverse of its parents' transforms (`Transforms.normalizePoint`). The port dropped that.

## What

**A drag measures in the parent's units.**
- **Each frame's pointer movement is converted.** It goes from window DIPs into the units of the dragged element's visual parent, through the linear part of the inverse of `parent.TransformToVisual(topLevel)`, read on that frame. The dragged element is the target, or with `Carry` the copy's host, whose parent is the overlay layer, so a carry keeps moving in window units.
- **Scale, rotation and skew all count.** A drag under a zoomed `Transformable`, a `Viewbox` or a rotated panel follows the pointer.
- **What is converted with it.**
  - `Velocity` and `Angle` are measured from the converted movement, so they are in the parent's units. The projection throw (`Velocity × 150` along `Angle`) and the inertia fling (`Velocity·cos/sin(Angle)`) therefore cover the same distance on screen as without the transform, and in the direction the hand moved.
  - The edge auto-scroll's compensation (the target moving with the content, BRIDGE-DRAGGABLE-046) is converted from the scroller's units.
  - The in-view checks of the grab, the release, `ScrollInView` and `AnimateInView` (017, 037, 048, 049) measure the target as drawn in the scroller. Their offsets are converted between the parent's units and the scroller's.
- **What stays in window DIPs.** `DragThreshold`, the contested slops and the hold slop measure the hand, not the content.
- **Where nothing stands above the target.** The conversion is the identity, so every existing draggable, `Pager` included, keeps its numbers.

**A direction lock, `DraggableParams.DirectionLock`** (default false).
- **When it locks.** With both axes enabled, the drag locks on the move that first passes the threshold. It takes the axis along which the travel since the grab is larger, measured in the parent's units (X on a tie).
- **Reading it.** `Draggable.LockedAxis` (`Orientation?`) is set before that move's `OnDrag`. It reads null until the lock.
- **What locking does.** Until the release, the other axis is handled as a disabled axis is for this drag only:
  - The drag, the edge auto-scroll, the throw and an inertia release leave it unwritten.
  - `Velocity` counts only the locked axis's motion, and `Angle` lies along it.
  - `OnSnap` reports only the locked axis.
- **When it clears.** `LockedAxis` stays readable through the release and `OnSettle`. It clears at the next grab, and on `Reset`, `Disable` and `Revert`.
- **With one axis disabled.** `DirectionLock` changes nothing and `LockedAxis` stays null.
- **Carries and contested touches.** For both, the threshold-passing move is the move that won (BRIDGE-DRAGGABLE-113 and 097), so they lock there. A press won by its hold locks on its first move past the threshold.
- **Touch inside a scroller.** Today a two-axis draggable is never contested by a scroller, as no direction tells its drag from a scroll. A locked one is contested, without `Carry`, when the scrollers above it that can scroll all scroll along one axis:
  - It joins with the crosswise gate along the other axis, as a one-axis draggable on that axis does (BRIDGE-DRAGGABLE-096, `TouchHold` included).
  - A touch across the list drags the card and locks to that axis. A touch along the list scrolls it.
  - With scrollers on both axes, or none, it is contested as any two-axis draggable is.

**A press a draggable grabbed is its own.**
- **The grab is reported.** When a `Draggable` without `Carry` grabs on the press (BRIDGE-DRAGGABLE-007), or a `Transformable` captures on its grab (BRIDGE-TRANSFORMABLE-009), it tells the arena (internal `GestureArena.Grabbed(pointer)`).
- **What the arena does with it.**
  - An arena already open on that pointer closes and tells every pending member it lost, as for an outside capture. That covers `Reorder`, which joins in the tunnel before the draggable grabs.
  - A later join for that press is refused and opens no arena, which covers `Swipe`, `Sheet` and `PullToRefresh`, which join as the press bubbles.
- **When the record ends.** It lasts until the gesture lets go of the pointer.
- **What a refused member does.** It arms nothing, so a `Swipe` row leaves the press and stays closed.

**The Arena card becomes a `Draggable`:**
- `X` maps to `Canvas.Left` and `Y` to `Canvas.Top`, with `MaxVelocity = 0`, so the card lands where it is let go.
- `OnGrab` starts the sparks, `OnUpdate` moves them, and `OnRelease` stops them.
- The page's own pointer handlers and fields go. The `Tapped` handler stays, so a tap on the card fires at nothing.

**What does not change:**
- Drop-zone hit testing, which already compares bounds as drawn in `TopLevel` coordinates.
- Container bounds, still measured in layout units from the target's offset in the container. They match the axis units whenever no transform stands between the target and its `Container`.
- A carry's arbitration: it always joins the arena, so `Swipe` and a carry still meet there (BRIDGE-DRAGGABLE-111).
- A contested draggable inside a `Swipe` row, which still wins a tie as the deeper element.
- `Swipe`, `Reorder`, `Sheet` and `PullToRefresh` themselves, which also read window positions. They are not fixed here, and the close adds a backlog line for each.

## Decisions

**Convert each frame's movement with that frame's transform, not one taken at the grab.**
- Reason: an ancestor can zoom or rotate mid-drag (Ctrl+wheel on the Arena while the card is held). A matrix taken at the grab, as upstream takes one at creation, would mis-scale every move after that.
- Rejected:
  - Reading `e.GetPosition(parent)` and diffing it. The edge auto-scroll moves the parent under a still pointer and is already added to the coordinates, so it would be counted twice.
  - Capturing the matrix at the grab or at creation.

**The linear part only.**
- Reason: deltas need no translation, and a 2×2 inverse costs nothing per frame. A frame whose matrix cannot be inverted (a scale of 0) moves nothing, rather than throwing or jumping.
- Rejected: a full projective mapping. A `RotateX`/`RotateY` perspective ancestor is approximated by its affine part, which is an edge case.

**Thresholds and slops stay in window DIPs.**
- Reason: they measure how far a hand moved before it meant to drag, so they must not shrink on a zoomed board. They are shared with the other gestures in the arena, which measure in window DIPs too (BRIDGE-GESTURES-011).
- Rejected: upstream's normalized threshold.

**Velocity is in the parent's units, so a throw looks the same on screen.**
- Reason: a throw lands `Velocity × 150` parent units away, which is the same window distance whatever the scale. So a flick on a zoomed board goes as far as the hand suggests. `MinVelocity` and `MaxVelocity` are in the same units.
- Rejected: window-unit velocity converted only at the throw. The release springs and `Velocity` as `OnRelease` reads it would then disagree with the axes they drive.

**`DirectionLock` is a bool, and `LockedAxis` reports the result.**
- Reason: a fixed axis is already `Enabled = false` on the other one. What is missing is choosing the axis from the gesture.
- No `OnLock` callback. The lock commits on the move that raises the first `OnDrag`, which reads `LockedAxis`.
- Rejected:
  - An `Orientation?` parameter.
  - A separate lock threshold, as one number is easier to tune and the drag already waits for it.

**The lock is judged in the parent's units.**
- Reason: the axes it chooses between are the parent's. Under a rotated ancestor, a drag along the screen's horizontal can be the target's Y.

**A lock makes a two-axis draggable contestable on one axis.**
- Reason: it is the only way a lock helps on touch inside a list. A drag across the list goes to the card, a drag along it scrolls, and `TouchHold` still drags either way.
- It is opt-in, so no existing draggable changes. With scrollers on both axes nothing tells the two apart, so it stays as two-axis draggables are today.
- Rejected: leaving a locked draggable uncontested, which grabs every touch and never lets the list scroll from it.

**A grab on the press closes the press to every other Presto gesture, whatever their axes.**
- Reason: by then the draggable has raised `OnGrab` and played its `Lift`. A gesture that takes the press afterwards is exactly the bug: a release and a throw for a drag that never happened.
- A draggable that should share a row with its swipe sets `TouchHold`. It is then contested and joins the arena on its own axis (BRIDGE-DRAGGABLE-094, 096).
- Rejected:
  - Letting a crosswise gesture take a press from a draggable that does not drag its axis.
  - Refusing any press captured inside the row, which would stop a row swiping from a `Button` in it.

**The grab is reported to the arena, not inferred from the capture.**
- Reason: `IPointer.Captured` cannot tell a draggable's capture from a `Button`'s, or from the implicit one on the pressed element.
- Rejected: each member checking `Captured` against a registry of triggers.

**`Transformable` reports its grab too, but stays out of the arena as a member.**
- Reason: once zoomed in it pans with one finger, and a swipe row around a zoomed photo would steal that the same way.
- The "`Transformable` stays out" decision (BRIDGE-GESTURES) keeps its reason: it still cannot wait for a second finger.

**The Arena card keeps no throw.**
- Reason: it is aimed at a target, and the page's test asserts it lands on one, as a carry lands where it is let go (BRIDGE-DRAGGABLE, "A carry has no throw").

## Spec changes

**BRIDGE-DRAGGABLE:**
- **Added requirements:**
  - **Units.** The draggable shall convert each frame's pointer movement from window DIPs into the units of the dragged element's visual parent, through the linear part of the inverse of that parent's transform to its `TopLevel` on that frame, so a drag under a scaled, rotated or skewed ancestor follows the pointer. A frame whose transform cannot be inverted shall not move the target.
  - **Scrolling.** The edge auto-scroll shall move the target with the content by the scroll converted into the parent's units. The in-view checks of BRIDGE-DRAGGABLE-017, 037, 048 and 049 shall measure the target as drawn in the scroller, converting their offsets between the parent's units and the scroller's.
  - **Locking.** When `DirectionLock` is true and both axes are enabled, the draggable shall lock the drag, on the move that first passes the threshold, to the axis along which the travel since the grab is larger in the parent's units (X on a tie), and set `LockedAxis` before that move's `OnDrag`.
  - **While locked.** Until the release, the drag, the edge auto-scroll, the projection throw and an inertia release shall leave the other axis unwritten. `Velocity` shall count only the locked axis's motion, with `Angle` along it, and `OnSnap` shall report only the locked axis.
  - **Clearing.** `LockedAxis` shall be null until the lock, stay set through the release, and clear at the next grab and on `Reset`, `Disable` and `Revert`.
  - **One axis.** With one axis disabled, `DirectionLock` shall change nothing and `LockedAxis` shall stay null.
  - **Locked touch in a scroller.** Without `Carry`, with `DirectionLock` and both axes enabled, a touch or pen press shall be contested when the `ScrollViewer`s above the target that can scroll all scroll along one axis. It shall then join with the gate a one-axis draggable on the other axis would use (BRIDGE-DRAGGABLE-096, 099), and a win by moving shall lock to that axis.
  - **Default.** When `DirectionLock` is not set, it shall be false.
  - **Reporting the grab.** Without `Carry`, when the draggable grabs on the press (BRIDGE-DRAGGABLE-007), it shall report the pointer as grabbed to the arena (BRIDGE-GESTURES) until it lets go of it.
- **Changed:**
  - 010: the threshold is measured in window DIPs.
  - 012: the target moves by the pointer's delta since the grab, converted into the parent's units.
  - 030: `Velocity` is the path length in the parent's units per ms, and `Angle` is measured in the same space.
  - 046: "move the target with the content" becomes "by the scroll converted into the parent's units".
  - 094: a direction-locked two-axis draggable is contested as the new requirement says.
- **Decisions:** the five draggable decisions above. "Unset options drag the target freely" gains `DirectionLock`.
- **Provenance:**
  - Upstream's `Transforms.normalizePoint` is restored. It differs in two ways: the matrix is read per frame and not once at creation, and the threshold stays in window DIPs where upstream normalizes it.
  - `DirectionLock` is not upstream (Motion's `dragDirectionLock`, GSAP's `lockAxis`).
- **Open items:** the `Swipe` bullet is struck.

**BRIDGE-GESTURES:**
- **Added requirement:** When a `Draggable` or `Transformable` reports a pointer it grabbed on its press outside the arena, an arena open on that pointer shall close and tell every pending member it lost, and until that gesture lets go of the pointer, a join on it shall be refused and open no arena.
- **Changed:** 001 (an arena opens on a join unless the pointer is grabbed).
- **Purpose:** names the grab report.
- **Decisions:** "The grab is reported to the arena". "`Transformable` stays out" adds that it reports its grab.

**BRIDGE-SWIPE:**
- **Changed:** 012 (a press arms a drag unless a `Draggable` or `Transformable` inside the element grabbed it, BRIDGE-GESTURES).
- **Edge cases:** a draggable inside the row that should share it sets `TouchHold`.

**BRIDGE-TRANSFORMABLE:**
- **Added requirement:** When it captures pointers on a grab (BRIDGE-TRANSFORMABLE-009), the transformable shall report each to the arena (BRIDGE-GESTURES) until it releases it.

**CORE-INERTIA:** no change. The fling takes velocities in whatever units the axes use.

**ARCHITECTURE §5:** the Arena card decision is rewritten. The card is a `Draggable` mapped to `Canvas.Left`/`Canvas.Top` with no throw, and its press is handled by the draggable, so the board does not pan.

## Tasks

1. **Units.**
   - Convert the pointer movement, the auto-scroll compensation and the in-view offsets through the parent's inverse linear transform, and derive `Velocity` and `Angle` from the converted movement.
   - Write the tests first. They fail today, as the bug was read, not reproduced.
   - New tests in `DraggableTests`:
     - `ADragUnderAScaledAncestorFollowsThePointer` (mouse and touch).
     - `ADragUnderARotatedAncestorFollowsThePointer`.
     - `AnAncestorZoomedMidDragMovesTheTargetInItsNewUnitsFromThen`.
     - `TheDragThresholdIsMeasuredInWindowUnitsUnderAScaledAncestor`.
     - `AThrowUnderAScaledAncestorCoversTheSameDistanceOnScreen`.
     - `AnInertiaReleaseUnderAScaledAncestorCoastsTheSameDistanceOnScreen`.
     - `AutoScrollInsideScaledContentKeepsTheTargetUnderThePointer`.
     - `ANonInvertibleAncestorMovesNothing`.
   - Stays green: `DraggableCarryTests.TheCopyStandsOverATransformedSourceAndFollowsInWindowUnits`.
   - New: `BridgeAllocationTests.ADragUnderAScaledAncestorAllocatesNothingPerFrame`.
2. **Direction lock.**
   - Add `DraggableParams.DirectionLock` and `Draggable.LockedAxis`, the lock, and the locked axis's exclusion from the drag, the auto-scroll, the velocity and both releases.
   - New tests in `DraggableTests`:
     - `ADirectionLockCommitsToTheAxisTheDragFirstMovesAlong` (horizontal-first, vertical-first, a tie).
     - `ALockedDragThrowsOnlyAlongItsAxis` (projection and inertia).
     - `ALockIsJudgedInTheParentsUnitsUnderARotatedAncestor`.
     - `WithOneAxisDisabledADirectionLockChangesNothing`.
     - `TheLockedAxisStaysThroughTheReleaseAndClearsAtTheNextGrabAndOnReset`.
     - `ALockedEdgeScrollScrollsOnlyAlongTheLockedAxis`.
   - New: `DraggableCarryTests.ALockedCarryFollowsOnlyTheAxisItWonAlong`.
   - The default stays pinned by `DraggableTests.DraggingMovesTheTargetByThePointerDelta`.
3. **Locked touch in a scroller.**
   - Make a locked two-axis draggable contested by single-axis scrollers, with the one-axis crosswise gate.
   - New tests in `DraggableTests`:
     - `InAListALockedTouchAcrossItDragsAndOneAlongItScrolls`.
     - `ALockedTouchHeldInAListLocksToTheAxisItThenMovesAlong`.
     - `WithScrollersOnBothAxesALockedTouchIsContestedAsAnyTwoAxisOne`.
   - New: `BridgeAllocationTests.APendingTouchOnADraggableAllocatesItsArenaAndNothingPerMove` gains a locked case.
4. **Grab report.**
   - Add `GestureArena.Grabbed`, the refused join, and the report from `Draggable` and `Transformable`. Members arm only on a successful join.
   - New tests in `GestureArenaTests`:
     - `AGrabOutsideTheArenaTellsItsPendingMembersTheyLost`.
     - `AJoinOnAGrabbedPointerOpensNoArenaUntilTheGrabLetsGo`.
   - New tests in `SwipeTests`:
     - `ASwipeLeavesAPressADraggableInsideTheRowGrabbed` (mouse and touch).
     - `ASwipeLeavesAPressAZoomedInTransformableInsideTheRowTook`.
     - `OnceTheDraggableLetsGoTheNextPressSwipesTheRow`.
   - Stay green:
     - `SwipeTests.ASwipeWinsBeforeTheTouchHoldOfADraggableInsideTheRow`.
     - `SwipeTests.AContestedDraggableInsideARowWinsTheMoveBothGatesPassOnAndTheRowStaysClosed`.
     - `DraggableCarryTests.InASwipeRowAMouseCarriesFromTheSourceAndSwipesFromElsewhere`.
     - `ReorderTests`, `SheetTests` and `PullToRefreshTests`.
     - `TasksViewTests` in `tests/Tempo.Tests` (swiped and reordered task rows).
5. **Arena card.**
   - Replace `CardPressed`, `CardMoved` and `CardReleased` with a `Draggable` created in `OnAttached`, and update the `ArenaSparks` snippet.
   - Tests: `ArenaPageTests.DraggingTheCardOnTheZoomedBoardTrailsSparksUntilReleasedAndNeitherPansNorFires` (mouse and touch) and `ArenaPageTests.UnderReducedMotionTheCardDragsWithoutSparks` stay green, unchanged.
6. **Lock demo.**
   - Add a direction-locked card, with its `CodePanel`, to the Draggable reference page.
   - Tests: `ReferencePagesTests` and `ReferencePageCodeTests` stay green.
7. **Docs.**
   - Update the BRIDGE-DRAGGABLE, BRIDGE-GESTURES, BRIDGE-SWIPE and BRIDGE-TRANSFORMABLE specs and ARCHITECTURE §5.
   - Add `PublicAPI.Unshipped.txt` entries and a GUIDE.md Draggable paragraph (transformed ancestors, `DirectionLock`).
   - Add a CHANGELOG entry. It names the behavior change for a draggable under a transformed ancestor.
   - At close, add backlog lines for `Swipe`, `Reorder`, `Sheet` and `PullToRefresh` under transformed ancestors.
8. **By hand on Desktop** (DevTools cannot drag):
   - `--page arena`:
     - Zoom in with Ctrl+wheel, then drag the card. It stays under the pointer, trails sparks, and neither pans the board nor fires.
     - Ctrl+wheel mid-drag. The card keeps tracking from there.
     - Escape mid-drag springs it back.
   - `--page draggable`: drag the locked card diagonally from rest, both ways round. It moves along the first axis only, and the other cards drag as before.
   - `--page inbox`: swipe a row, carry an avatar to a folder, and right-click a row. All as before.
   - Tempo: swipe and reorder task rows. As before.
   - On a touch screen, if one is available:
     - The Arena card under zoom.
     - The locked card dragged across and along a list.
     - A swipe from a row whose draggable grabbed. The row stays closed.

## Open questions

None.
