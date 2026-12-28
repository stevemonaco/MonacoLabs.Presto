---
id: BRIDGE-SWIPE
title: Swipe actions and swipe-to-dismiss
package: MonacoLabs.Presto.Avalonia.Controls
namespaces:
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto.Avalonia.Controls/Swipe.cs
  - MonacoLabs.Presto.Avalonia.Controls/Gestures/SwipeTracker.cs
  - MonacoLabs.Presto.Avalonia/Gestures/GestureOwners.cs
  - MonacoLabs.Presto.Avalonia.Controls/ChildHost.cs
types:
  - Swipe
tests:
  - SwipeTests
upstream: []
depends:
  - CORE-ANIMATABLE
  - CORE-INERTIA
  - CORE-REDUCED
  - BRIDGE-TRANSFORMS
  - BRIDGE-DRAGGABLE
  - BRIDGE-TRANSFORMABLE
  - BRIDGE-PRESENCE
  - BRIDGE-PRESENCE-EXIT
  - BRIDGE-DECLLAYOUT
  - BRIDGE-TOKENS
  - BRIDGE-GESTURES
---

# Swipe actions and swipe-to-dismiss

## Purpose

Swipe actions on a row, as SwiftUI's `swipeActions` and Flutter's `Dismissible`: a horizontal drag slides an element aside through its X shorthand (BRIDGE-TRANSFORMS) to reveal leading or trailing actions behind it, a partial reveal coasts open or closed through `Inertia` (CORE-INERTIA), and a swipe released past half the element's width commits through a command and can slide the element away, leaving the removal to `Presence` and `Animate.ItemLayout` (BRIDGE-PRESENCE, BRIDGE-DECLLAYOUT).

## Requirements

### Attaching

- **BRIDGE-SWIPE-001** (inherited) — When `Leading`, `Trailing` or `Dismiss` is first set to a non-default value on an element, the element shall become swipeable; `Command`, `LeadingCommand`, `TrailingCommand` or `CommandParameter` alone shall not.
  - Tests: `SwipeTests.APartialRevealSnapsOpen`
- **BRIDGE-SWIPE-002** (inherited) — When `Leading`, `Trailing` and `Dismiss` are all cleared, the element shall stop handling input, drop its action layers and revert its X animation.
  - Tests: `SwipeTests.ClearingEveryActionStopsTheSwipeDropsTheLayersAndRevertsX`
- **BRIDGE-SWIPE-049** — When `Leading`, `Trailing` and `Dismiss` are all cleared while a press is armed in the gesture arena, the released tracker shall leave the arena, so the pointer is not captured for it, and shall ignore any callback still in flight (`Won`, `Lost`, `EndedWithoutClaim`), hosting no layers, starting no drag and attaching no window handlers.
  - Tests: `SwipeTests.ClearingTheActionsUnderAPressLeavesItToTheScroller`, `SwipeTests.ClearingTheActionsAsADraggableInsideTheRowWinsLeavesTheRowAlone`, `SwipeTests.DetachingAnOpenRowReleasesTopLevelHandlersAndAReleasedTrackerCannotWinTheArena`
- **BRIDGE-SWIPE-003** (inherited) — When `Leading`, `Trailing` or `Dismiss` changes on a swipeable element, the element shall snap closed and drop its action layers, rebuilding them on the next reveal.
  - Tests: untested
- **BRIDGE-SWIPE-004** (inherited) — While in design mode, setting the properties shall do nothing.
  - Tests: `SwipeTests.SettingTheActionsInDesignModeDoesNothing`
- **BRIDGE-SWIPE-005** — When the element is already driven by a `Draggable` or `Transformable`, making it swipeable shall throw `InvalidOperationException`.
  - Tests: `SwipeTests.MakingAGestureDrivenElementSwipeableThrows`
- **BRIDGE-SWIPE-006** — A side's actions shall be its `Control`, or its `IDataTemplate` built with the element's `DataContext`; any other value shall give that side no actions.
  - Tests: `SwipeTests.APartialRevealSnapsOpen`, `SwipeTests.ADismissedRowOfAVirtualizedListLeavesOneGhostWhereTheSwipeLeftItWhileTheRowsBelowEaseUp`

### Action layers

- **BRIDGE-SWIPE-007** — The actions shall be hosted lazily on the first grab or context request, each side in a clipping layer appended as a visual and logical child of the element itself, and re-appended if a re-template drops it.
  - Tests: `SwipeTests.TheActionsAreHostedInsideTheRowOnFirstUseAndAfterAReTemplate`
- **BRIDGE-SWIPE-008** — Each side's layer shall be arranged at the strip the element uncovers, outside the element's box (left of it for leading, right of it for trailing), as tall as the element and as wide as the offset, unrounded and in step with the offset on every drag move, so the actions hold still on screen while the element slides.
  - Tests: `SwipeTests.APartialRevealSnapsOpen`, `SwipeTests.ActionsStayPutWhileARowIsDraggedByFractionalOffsets`
- **BRIDGE-SWIPE-009** — Within its strip, a side's actions shall be laid out at least as wide as they measure, aligned to the element's edge they sit against, and clipped to the strip.
  - Tests: `SwipeTests.APartialRevealSnapsOpen`
- **BRIDGE-SWIPE-010** (inherited) — Only the side being revealed shall be visible; at offset 0 both shall be hidden unless a context request is opening one.
  - Tests: `SwipeTests.AShortDragSnapsClosed`
- **BRIDGE-SWIPE-011** — A side's open width shall be its actions' measured width.
  - Tests: `SwipeTests.APartialRevealSnapsOpen`

### Dragging

- **BRIDGE-SWIPE-012** — A press on the element, other than inside its action layers and while no press is armed on it, shall arm a drag by joining the pointer's gesture arena (BRIDGE-GESTURES), unless a `Draggable` or `Transformable` inside the element grabbed it (BRIDGE-GESTURES-014), which leaves the press alone and the element closed (a draggable that shares the row sets `TouchHold`; see BRIDGE-GESTURES, "The grab is reported to the arena"); a mouse press shall arm it only with the left button.
  - Tests: `SwipeTests.APartialRevealSnapsOpen`, `SwipeTests.ASwipeLeavesAPressADraggableInsideTheRowGrabbed`, `SwipeTests.ASwipeLeavesAPressAZoomedInTransformableInsideTheRowTook`, `SwipeTests.OnceTheDraggableLetsGoTheNextPressSwipesTheRow`
- ~~**BRIDGE-SWIPE-043**~~ — Removed with the gesture arena: a press another gesture takes is now reported lost (BRIDGE-SWIPE-045), so no armed press can outlive its pointer.
- **BRIDGE-SWIPE-013** — The element shall join the pointer's arena with a horizontal crosswise gate (BRIDGE-GESTURES-011, a pen counting as a touch); when the gate drops out, the press shall be left to the ancestor scroller.
  - Tests: `SwipeTests.AVerticalDragScrollsTheParentAndNeverOpens`, `SwipeTests.ATouchWithinItsSlopOrNotClearlyHorizontalNeverOpens`, `SwipeTests.APenSwipesWithTouchsSlop`
- **BRIDGE-SWIPE-014** — When the element wins the arena, it shall pause its running X animation and from then on mark each move handled; the capture and the gesture prevention are the arena's (BRIDGE-GESTURES-005).
  - Tests: `SwipeTests.APartialRevealSnapsOpen`
- **BRIDGE-SWIPE-015** — While dragging, X shall follow the pointer's horizontal travel from where the grab picked the element up, including a grab of an element still coasting or still playing a `Presence` arrival that leaves X alone, which then both come to rest.
  - Tests: `SwipeTests.APartialRevealSnapsOpen`, `SwipeTests.ASwipeBegunWhileTheRowsStillArriveFollowsThePointerAndBothComeToRest`
- **BRIDGE-SWIPE-016** — While dragging, X past its range shall rubber-band with friction 0.35; the range on each side shall be its actions' width, or the whole element's width when that side commits (BRIDGE-SWIPE-024); a side with no actions shall be limited to 0, unless the element has no actions at all and a side commits, when that side ranges over its width.
  - Tests: `SwipeTests.ASideWithNoCommandStopsAtItsActionsWidth`, `SwipeTests.ADragRubberBandsPastItsRange`
- **BRIDGE-SWIPE-017** — When a grab starts, the element shall become its list's open element, closing any other open element in the same list (its nearest `ItemsControl` ancestor, or its visual parent outside one).
  - Tests: `SwipeTests.ASecondRowOpeningClosesTheFirst`

### Releasing

- **BRIDGE-SWIPE-018** — When a drag is released short of committing, the element shall coast through an `Inertia` with a 120 ms time constant to its side's open width when the projected rest (`x + velocity · TimeConstant`) reaches half that width, and to 0 otherwise, staying on the side it was dragged to.
  - Tests: `SwipeTests.APartialRevealSnapsOpen`, `SwipeTests.AShortDragSnapsClosed`
, `SwipeTests.AShortReleaseIsBackAtRestWithinFourHundredMilliseconds`
- **BRIDGE-SWIPE-019** — When a short drag is released with a fling whose projected rest passes half the open width, the side shall open.
  - Tests: `SwipeTests.AFlingOpens`
- **BRIDGE-SWIPE-020** (inherited) — When a drag is released beyond its side's open width without committing, the element shall land on the open width.
  - Tests: `SwipeTests.AReleasePastTheOpenWidthLandsOnIt`
- **BRIDGE-SWIPE-021** — When a press ends without a claim (a tap) while the element is open, the element shall close, and nothing pressed inside it shall click.
  - Tests: `SwipeTests.EscapeOrATapClosesTheOpenRow`, `SwipeTests.ATapThatClosesTheOpenRowClicksNothingInItAndTheNextOneDoes`
- **BRIDGE-SWIPE-041** — While `Reveal` is false, a drag released short of committing shall coast to 0 whatever its position or velocity, while a commit and a context request behave as when it is true.
  - Tests: `SwipeTests.WithoutRevealAPartialDragOrAFlingSpringsClosedAndAFullSwipeStillCommits`
- **BRIDGE-SWIPE-022** (inherited) — When the pointer's capture is lost mid-drag, the element shall settle as on a release.
  - Tests: `SwipeTests.LosingTheCaptureMidDragSettlesAsAReleaseDoes`
- **BRIDGE-SWIPE-045** — When the element loses the arena (its gate drops out, or another gesture captures the pointer), it shall forget the press without capturing, handling or closing anything, so its next press arms a drag again.
  - Tests: `SwipeTests.APressAnotherGestureCapturesIsLostAndTheNextSwipeOpens`, `SwipeTests.AVerticalDragScrollsTheParentAndNeverOpens`
- **BRIDGE-SWIPE-023** (inherited) — The release shall mark the pointer-released event handled only when a drag took place.
  - Tests: `SwipeTests.TheReleaseIsHandledOnlyAfterADrag`

### Committing

- **BRIDGE-SWIPE-024** — When a drag is released with `|x|` past half the element's width on a side that commits (its command can execute, or `Dismiss` is set and the side has no command, neither its own nor `Command`), the swipe shall commit by position alone, regardless of velocity.
  - Tests: `SwipeTests.AFullSwipeCommitsAndRunsTheCommand`, `SwipeTests.EachSideRunsItsOwnCommandWithTheParameter`, `SwipeTests.ADismissWithNoCommandStillSlidesTheRowOutAndHidesIt`
- **BRIDGE-SWIPE-046** — When the command a side would run has `CanExecute` false at a release past half the width, the release shall settle as one short of committing, whether or not `Dismiss` is set.
  - Tests: `SwipeTests.ASideWhoseCommandCannotExecuteSpringsBackInsteadOfCommitting`
- **BRIDGE-SWIPE-025** — A commit shall execute the side's own command (`LeadingCommand` for the leading side, `TrailingCommand` for the trailing) with `CommandParameter`, or, when that side has none, `Command` with `Edge.Right` for the leading side and `Edge.Left` for the trailing; only when its `CanExecute` of that parameter is true.
  - Tests: `SwipeTests.AFullSwipeCommitsAndRunsTheCommand`, `SwipeTests.EachSideRunsItsOwnCommandWithTheParameter`, `SwipeTests.ASideWithoutItsOwnCommandFallsBackToCommandWithTheEdge`, `SwipeTests.UnderReducedMotionAReleaseLandsAndADismissCommitsAtOnce`
- **BRIDGE-SWIPE-026** — When `Dismiss` is false, a commit shall run the command first and then coast the element closed.
  - Tests: `SwipeTests.AFullSwipeCommitsAndRunsTheCommand`
- **BRIDGE-SWIPE-027** — When `Dismiss` is true, a commit shall slide the element out to its full width over `Tokens.Short` on `Tokens.Ease`, then run the command, also when the slide has no length (`ReduceAll`, or a `Tokens.Short` of 0).
  - Tests: `SwipeTests.ADismissRunsItsCommandHoweverShortItsSlide`, `SwipeTests.ADismissedRowOfAVirtualizedListLeavesOneGhostWhereTheSwipeLeftItWhileTheRowsBelowEaseUp`
- **BRIDGE-SWIPE-028** — When a dismissed element is still attached, visible and showing the same `DataContext` after its command runs, it shall be hidden through `IsVisible = false`, which plays its `Presence` exit per its hide mode.
  - Tests: `SwipeTests.UnderReducedMotionAReleaseLandsAndADismissCommitsAtOnce`, `SwipeTests.ADismissCommandThatRecyclesItsRowRunsOnceAndLeavesTheNextItemVisible`
- **BRIDGE-SWIPE-029** — When the command removes the element's item, its `Presence.Exit` shall play as one ghost where the swipe left the element, and `Animate.ItemLayout` shall close the gap.
  - Tests: `SwipeTests.ADismissedRowOfAVirtualizedListLeavesOneGhostWhereTheSwipeLeftItWhileTheRowsBelowEaseUp`
- **BRIDGE-SWIPE-050** — When a dismissed element detaches or snaps closed (BRIDGE-SWIPE-036) before its slide ends, its command shall run once, in a posted job, with the parameter it had at the release, and the element shall not be hidden.
  - Tests: `SwipeTests.ADismissedRowScrolledOutOfSightMidSlideRunsItsCommandOnceForTheSwipedItem`
- **BRIDGE-SWIPE-052** — When an element is grabbed or tapped while a dismiss slides it out, the dismiss shall be canceled: its command shall not run, and the element shall stay visible and settle as after any other drag or tap.
  - Tests: `SwipeTests.GrabbingOrTappingADismissedRowMidSlideKeepsItAndRunsNoCommand`

### Closing

- **BRIDGE-SWIPE-030** — While an element is open, a tunneling pointer press anywhere in its window outside it shall close it.
  - Tests: `SwipeTests.EscapeOrATapClosesTheOpenRow`
- **BRIDGE-SWIPE-031** — While an element is open, Escape on its window shall close it and be handled, refocusing the element when focus was inside it.
  - Tests: `SwipeTests.EscapeOrATapClosesTheOpenRow`
- **BRIDGE-SWIPE-032** — When an element closes, it shall coast to 0 and release its open-element slot and its window handlers.
  - Tests: `SwipeTests.ASecondRowOpeningClosesTheFirst`
- **BRIDGE-SWIPE-048** — When an open or dragging swipeable element detaches from the visual tree, it shall cancel any in-flight drag capture and release its open-element slot and its `TopLevel` handlers without resetting X.
  - Tests: `SwipeTests.DetachingAnOpenRowReleasesTopLevelHandlersAndAReleasedTrackerCannotWinTheArena`

### Context request

- **BRIDGE-SWIPE-033** — When an element with actions and no `ContextMenu` or `ContextFlyout` receives an unhandled `ContextRequested`, it shall handle it and move closed → trailing (or leading when it has no trailing actions), trailing → leading (or closed when it has no leading actions), and leading → closed.
  - Tests: `SwipeTests.AContextRequestOpensTheTrailingThenTheLeadingActionsAndTheyRun`
- **BRIDGE-SWIPE-034** — When a context request without a pointer position opens a side, the first focusable element in that side's actions shall take focus.
  - Tests: `SwipeTests.AContextRequestOpensTheTrailingThenTheLeadingActionsAndTheyRun`
- **BRIDGE-SWIPE-035** — An element with its own `ContextMenu` or `ContextFlyout`, or with no actions, shall leave the context request alone.
  - Tests: `SwipeTests.AContextRequestIsLeftAloneWithItsOwnMenuOrNoActions`
- **BRIDGE-SWIPE-044** — A context request that arrives while a touch or pen press is armed on the element, or within 500 ms after one ends, shall be left alone, unhandled.
  - Tests: `SwipeTests.ALongPressContextRequestDuringOrJustAfterATouchLeavesTheRowClosed`

### Resetting

- **BRIDGE-SWIPE-036** — When the element is attached to a visual tree, its `DataContext` changes, or it is shown again (`IsVisible` true at any priority but `Animation`), it shall snap closed and hide its action layers at once.
  - Tests: `SwipeTests.AttachingRecyclingOrReShowingSnapsClosedAtOnce`, `SwipeTests.AVirtualizedRowScrolledOutOfSightWhileDraggedCoastingOrOpenIsClosedWhateverItShowsNext`
- **BRIDGE-SWIPE-051** — When an open element, or one being dragged or coasting open, leaves its effective viewport, it shall cancel the drag and snap closed at once.
  - Tests: `SwipeTests.AVirtualizedRowScrolledOutOfSightWhileDraggedCoastingOrOpenIsClosedWhateverItShowsNext`
- **BRIDGE-SWIPE-037** (inherited) — When the element's size changes, its action layers shall be re-placed.
  - Tests: `SwipeTests.AResizedRowRePlacesItsActions`

### Reduced motion

- **BRIDGE-SWIPE-038** — While `Presto.Defaults.ReducedMotion` is true at a release, a close or a context request, the element shall land on its snap at once.
  - Tests: `SwipeTests.UnderReducedMotionAReleaseLandsAndADismissCommitsAtOnce`
- **BRIDGE-SWIPE-039** — While `Presto.Defaults.ReducedMotion` is true at a commit with `Dismiss`, the element shall move out at once and its command shall run in the same call.
  - Tests: `SwipeTests.UnderReducedMotionAReleaseLandsAndADismissCommitsAtOnce`

### Accessibility

- **BRIDGE-SWIPE-053** — An action shall be in the automation tree only while the element is dragged or open and its side is the one showing: it leaves at the moment the element starts to close, while its layer still shows.
  - Tests: `SwipeTests.TheActionsAreInTheAutomationTreeOnlyWhileTheRowIsOpen`

### Defaults

- **BRIDGE-SWIPE-040** (inherited) — When `Dismiss` is not set, it shall be false, so a commit runs the command and coasts the element closed.
  - Tests: `SwipeTests.AFullSwipeCommitsAndRunsTheCommand`
- **BRIDGE-SWIPE-042** — When `Reveal` is not set, it shall be true, so a release can rest open on its actions.
  - Tests: `SwipeTests.APartialRevealSnapsOpen`
- **BRIDGE-SWIPE-047** — When `LeadingCommand`, `TrailingCommand` or `CommandParameter` is not set, it shall be null, so a side without its own command falls back to `Command`.
  - Tests: `SwipeTests.ASideWithoutItsOwnCommandFallsBackToCommandWithTheEdge`

## Invariants

- At most one open element per list scope.
- The element moves only through its X shorthand; the actions never shift the element's layout or its parent's children.
- While closed, no window-level handlers are attached.

## Edge cases

- A press inside the actions never arms a drag, so their buttons click normally.
- A second pointer while one is armed or dragging is ignored.
- The element must not clip to its bounds, or the strip outside it is clipped away.
- A `Control` given as `Leading`/`Trailing` can only be hosted by one element; share actions through an `IDataTemplate`.
- A side commits only with a command it can execute (its own, or `Command`), or with `Dismiss` and no command at all; otherwise its drag stops at its actions' width plus rubber band.
- The commands and their `CanExecute` are read on each drag move and release, not when the element becomes swipeable, so a command set or enabled mid-drag widens that side's range (BRIDGE-SWIPE-016) from the next move, and clearing or disabling it narrows it.
- With `Dismiss` set and no command on a side, a full swipe on it slides the element out and hides it, running nothing.
- A virtualizing panel keeps the container that last had focus, usually the row just swiped, arranged outside the viewport instead of recycling it, so only BRIDGE-SWIPE-051 closes that one.

## Threading and lifetime

- UI thread only. The tracker lives in a private attached property and holds the element's handlers; open elements are kept in a `ConditionalWeakTable` keyed by list scope, so a collected list releases its entry. Detaching from the visual tree cancels any active drag capture and releases both the open-element slot and the `TopLevel` handlers, so a detached open element is collectable while its list and window stay alive. Window handlers exist only while open and attached. A tracker released by clearing the swipe properties leaves the pointer's `GestureArena` and ignores any callback still in flight.

## Reduced motion

- Read at each release, close and commit: the element lands on its snap at once and a dismiss commits at once. The drag itself is unchanged.

## Allocation

- Per pointer move: one `Animatable.Set` and a velocity sample; no LINQ. Hosting and context requests allocate and are off the tick path.

## Provenance

- No upstream counterpart.

## Decisions

- **Rows coast on a 120 ms time constant.** Reason: `Inertia`'s 350 ms default took about 1.5 s for a short release to settle, which read as sluggish; 120 ms lands in about half a second, and flings still open because the projection uses the same constant.
- **A long press is not a context request for the actions.** A touch or pen hold raises a context request (Avalonia's or Windows' press-and-hold, during the hold or as it ends), and opening the actions there cycled a held row through delete and complete at random; on touch the actions are swiped to, and a hold may belong to `Reorder.TouchHold`. The request is left unhandled for anything else on the route; right-click and the menu key still open the actions. Rejected: a grace keyed to the engine clock, which stops when nothing animates.
- **`Reveal` turns off resting open, not the actions.** With it false the actions still show under the drag and a full swipe still commits, but no release pins them. Reason: on touch a small sideways drift snapped Tempo's rows open on their check and delete, and the user had to start another gesture to close them; a context request stays the way to open them on purpose. Rejected: removing the actions, which loses the feedback of what a full swipe will do.
- **A touch or pen needs a wider slop and a clearly horizontal start** (BRIDGE-GESTURES' crosswise gate). Reason: a finger drifts a few DIPs and rarely moves dead straight, so on the 3-DIP majority rule an intended scroll or reorder hold in Tempo's task list often grabbed the row and a small flick snapped it open. Rejected: a wider slop for every pointer, which makes mouse swipes feel sticky.
- **Action layers live inside the swiped element.** Each side's actions sit in a clipping layer appended to the element's own visual and logical children, hosted lazily on the first reveal, re-appended if a re-template drops it, and arranging itself at the strip the element uncovers outside its box; a side opens as wide as its actions measure. Reason: the parent's children belong to a panel or a generator by index; in the element, the layer's draw order never matters and the element moves only through its X shorthand, so it must not clip to its bounds. Rejected: appending the layers to the parent.
- **The strip is placed without layout rounding, and on each drag move.** Reason: the element slides by a fractional render transform, so a rounded strip shifted against it by up to a pixel, and placing it only from the offset's `Changed` (raised on the next engine frame) left it a move behind; both read as the actions shaking. Rejected: rounding the offset itself, which steps the drag.
- **A full swipe commits by position alone.** A release past half the element's width commits, never one judged by its projected fling. Reason: not recorded.
- **The axis lock drops a vertical-first press.** The lock is the arena's crosswise gate (BRIDGE-GESTURES for the numbers); a press whose gate drops out is forgotten without capturing or handling it. Reason: a touch scroll then reaches the ancestor `ScrollViewer`. Rejected: closing an open row on any arena loss, which a vertical drop-out never did.
- **One command per side, plus a shared parameter.** `LeadingCommand` and `TrailingCommand` get `CommandParameter`. Reason: a row's two sides usually do different things to the row's item, and the parameter lets a list-level command (delete) take the item without an event back from the item's view model. Rejected: passing a `SwipeCommit(edge, item)` record to `Command` (the view model then depends on a Presto type, and one command still has to switch on the edge); passing the `DataContext` implicitly (Avalonia's `Button` passes null without a `CommandParameter`, and an implicit parameter is surprising).
- **`Command` stays as the fallback for a side with no command of its own, and keeps receiving the `Edge`.** Reason: "dismiss either way" is one command (`Toast`, the Gestures page), and the edge is what it needs. `CommandParameter` goes only to the side commands, so `Command`'s parameter never changes meaning. Rejected: dropping `Command` before the preview, which turns every either-way dismissal into two identical setters.
- **A side commits only when its command can execute, or with `Dismiss` and no command at all.** `CanExecute` is read at each drag move and release, as the command itself already is. Reason: per-side commands make "this side does nothing" common (a done task can only be deleted), and such a side should stop at its actions instead of dragging the full width to a commit that runs nothing. A dismiss that hides the row while its item stays in the view model also leaves the view and the model disagreeing, so `Dismiss` does not outrun a command that cannot execute. A side with no command keeps committing, since then hiding is the whole effect (BRIDGE-SWIPE-001). Rejected: an opt-in `Swipe.DismissRequiresCommand`, which leaves the broken case as the default; requiring a command for every dismiss, which breaks hide-only dismissal.
- **`Swipe` is in the root namespace.** Reason: the other attached patterns (`Reorder`, `Accordion`, `Pane`, `Selection`, `Skeleton`) are there.
- **Swipe claims `GestureOwners`.** A `Draggable` or `Transformable` on the same element throws. Reason: one live gesture per control (see BRIDGE-DRAGGABLE).
- **One element is open per list.** A grab or open closes the list's other open element. Reason: not recorded.
- **The accessible path is the context request.** `ContextRequested` (the menu key, Shift+F10, a right-click or a touch hold) cycles trailing, leading, closed. Reason: the actions must be reachable without swiping. Rejected: keyboard-only swiping.
- **Detaching releases the open slot and window handlers without resetting X.** Detaching cancels any active drag capture and removes the element's open-element slot and `TopLevel` handlers, leaving X untouched until re-attach (`HandleAttached` snaps closed). Reason: `Presence.Exit` snapshots a dismissed row during detach, so resetting X there would snap the row back before the ghost is captured, while releasing the slot and window handlers prevents a detached open row from staying rooted by its list or window. Rejected: calling `Reset()` on detach (breaks dismissed-row exit snapshots).
- **A released tracker leaves the arena and ignores a callback still in flight.** Clearing the swipe properties leaves the pointer's arena (BRIDGE-GESTURES, "A gesture that is turned off leaves the arena") and forgets the pointer, so `Won`, `Lost` and `EndedWithoutClaim` are no-ops. Reason: a member that leaves once the arena has closed is still told how the press ended, and without the guard `Won()` would re-host layers, start dragging and attach `TopLevel` handlers on an unswipeable element. Rejected: the guard alone, as before, with which the released tracker still won and kept the press from the scroller.
- **The dismiss's command is set before its slide starts.** Reason: a slide with no length (`ReduceAll`, a `Tokens.Short` of 0, reduced motion) completes inside the `Animatable.Set` that starts it, and the completion must find the command; set afterwards, the row slid out and stayed there with nothing run. Rejected: running the command separately when the slide has no length, as reduced motion did, which missed the other two.

- **A committed dismiss runs its command for the item that was swiped, even when the row is recycled first.** The command and its parameter are read at the release, and recycling or detaching the row mid-slide posts the command. Reason: the user let go past the commit point, and a fling right after it must neither lose the archive nor archive the item the container shows next. Posted, because a virtualizing panel recycles a row inside its own measure, where a command that changes the list would re-enter it; it used to run right there, as detaching completes the slide. Rejected: running the command at the release, which removes the row before it has slid out.
- **An open row that leaves the viewport snaps closed.** Reason: whether the list recycles a row depends on where the focus is, so the same scroll there and back left one row open and another closed, and an open row out of sight kept taking Escape. Rejected: closing as the scroll starts, which a touch does already by pressing outside the row and which would close a row on a wheel notch that leaves it in view.
- **The actions leave the automation tree as the element starts to close.** See ARCHITECTURE §4; their layers get the stand-in peer of BRIDGE-ACCORDION's Decisions ("What is collapsed leaves the automation tree through a stand-in peer").

## Non-goals

- Card throws (the Swipe deck sample stays page code).
- Vertical swipes, multiple simultaneously open rows, or a threshold other than half the width.
- Keyboard-only swiping; the context request is the accessible path.

## Open items

- BRIDGE-SWIPE-003 disagrees with the code when a side is a `Control`: changing another side (say `Trailing` on an element whose `Leading` is a `Button`) unhosts both layers but leaves each `Control` the child of its dropped layer, so the next reveal throws `InvalidOperationException` ("already has a visual parent") hosting it in a new layer. Sides given as `IDataTemplate` rebuild. Untested until fixed.
- BRIDGE-SWIPE-029 does not hold when a style sets the swipe properties (a `ListBoxItem` style, say): leaving the logical tree withdraws the style before the visual detach, so the tracker is released and X reverted before `Presence.Exit` takes its snapshot, and the ghost of a dismissed row stands back in its slot instead of where the swipe left it. Set on the content of the item template, as the tests do, it holds.
