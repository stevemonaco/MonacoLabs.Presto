# Let a touch on a Draggable scroll the list it sits in

## Why

`Draggable` captures the pointer on the press (BRIDGE-DRAGGABLE-007), so a finger that lands on one can never scroll the `ScrollViewer` around it. A card in a scrolled column, a slider knob in a settings page or a `Pager` in a feed is a dead zone for scrolling, which on Android, iOS and the Browser head is most of the screen on a page like Board.

Every other Presto gesture solved this with the gesture arena (BRIDGE-GESTURES): `Swipe`, `Reorder`, `Sheet` and `PullToRefresh` join the press with a gate and let the scroller win when the finger goes its way. BRIDGE-GESTURES left `Draggable` out on purpose and sent the change to the backlog, because it is a behavior change:

- `[BRIDGE-DRAGGABLE]` Let a Draggable join the gesture arena and claim after its threshold, done when a vertical touch drag on a horizontal-only Draggable in a ScrollViewer scrolls it.
- BRIDGE-DRAGGABLE's open item: whether touch should get its own, larger `DragThreshold`.

## What

**A mouse drag does not change.** The press captures, raises `OnGrab` and shows the grab cursor, as now.

**A touch or pen press joins the arena when something else could want it**: the target sits in a `ScrollViewer` that can scroll along an axis the draggable does not drag, or `TouchHold` is set. Until the arena decides, the draggable has not grabbed: no capture, no handled event, no `OnGrab`, and the scroller's own recognizer sees the press. Then:

- The finger moves along a dragged axis, past 10 DIPs and twice as far as it moves across: the draggable wins, grabs, and drags from there.
- The finger moves the scroller's way: the draggable drops out and the list scrolls.
- The finger lifts first: it was a tap, and nothing is raised.

**`DraggableParams.TouchHold`** covers the draggable that drags on both axes, where no direction tells a drag from a scroll. With `TouchHold = 350`, a touch that rests for 350 ms lifts the target and then drags it anywhere, while a touch that moves first scrolls. This is what `Reorder` already does on touch.

**Everything else keeps today's press capture**: a draggable outside a scroller, one whose scroller only scrolls along the axis it drags, a free two-axis draggable without `TouchHold`, and a press that catches a target still flying from its last release.

`Pager` builds on `Draggable`, so a `Pager` inside a vertically scrolling page starts letting touch scroll the page with no change of its own.

## Decisions

- **Only a contested touch waits.** The arena is joined when a crosswise scroller is an ancestor or `TouchHold` is set. Reason: a wait costs 10 DIPs of travel before the target moves, which a knob on a fixed stage should not pay, and every existing draggable outside a scroller keeps its feel. Rejected: joining for every touch, which makes free-standing draggables lag; joining for the mouse too, which would delay `OnGrab` and the grab cursor for input that never scrolls by dragging.
- **The gate is `GestureGate.Crosswise`, not the draggable's threshold.** Reason: 10 DIPs and 2:1 are the numbers `Swipe` uses against the same scroller, and Avalonia's recognizer starts at 5 DIPs on its own axis. A `DragThreshold` larger than 10 raises the slop; a smaller one is ignored here. This answers the open item: touch gets a larger threshold only where it is contested.
- **The drag starts where the arena decided, so the target does not jump.** The grab point is the pointer's position at the win, not the press. Reason: a 10 DIP slop measured from the press would show as a 10 DIP jump. Rejected: keeping the press as origin, as the 3 DIP mouse threshold does, where the jump is too small to see.
- **`OnGrab` fires at the win.** Reason: `OnGrab` means the target is held, and apps lift or raise the card in it; raising it at a press that turns into a scroll would flash every card a finger scrolls over. Rejected: raising it at the press with a matching `OnRelease` on loss.
- **Catching a moving target captures at once.** A touch on a target whose release is still in flight grabs on the press. Reason: a finger on a flying card means to stop it.
- **`TouchHold` is a number on the params, off by default.** Reason: a hold delays a lift that needs no delay outside a scroller, so it is the app's choice. Rejected: turning it on by default for two-axis draggables in scrollers, which changes every such card from drag to hold on upgrade.
- **`Transformable` stays out.** Reason: it needs the first touch before it knows whether a second is coming, which the arena's one-pointer model does not cover. Its own backlog item stays.

## Spec changes

**BRIDGE-DRAGGABLE** (`draggable.md`), which gains BRIDGE-GESTURES in `depends`:
- -007 narrowed: "When a mouse pointer is pressed on the trigger, or a touch or pen press that is not contested (…), …" with the rest unchanged.
- -010 and -067 gain the contested touch slop.
- Added:
  - A touch or pen press shall be contested while an ancestor `ScrollViewer` of the target can scroll along an axis the draggable does not drag, or while `TouchHold` is above 0, unless a release of the target is in flight.
  - A contested press shall join the pointer's arena and, until it wins, leave the press unhandled, capture nothing and raise nothing.
  - When it wins, the draggable shall grab at the pointer's position then, raise `OnGrab`, and drag from there without moving the target by the slop.
  - When it loses, or the pointer is released first, the draggable shall raise no callback and leave the target, its velocity and its zone as they were.
  - When `TouchHold` is above 0, a touch or pen held within the hold slop for that long shall win; a touch that moves past the slop first shall lose the hold.
  - When `TouchHold` is not set, it shall be 0.
- The open item about a touch `DragThreshold` is closed by the gate decision.

**BRIDGE-GESTURES** (`gesture-arbitration.md`): decision "`Draggable` and `Transformable` stay out" becomes "`Transformable` stays out", with the reason above, and the Purpose lists `Draggable` as a member.

**BRIDGE-PAGER** (`pager.md`): an edge case stating that a touch across the strip scrolls the page around it.

## Tasks

1. **Specs.** The wording above, before code.
2. **Arena membership.** `Draggable` implements `IGestureMember`; `HandlePressed` splits into deciding whether the press is contested and `Grab(Point)`. Tests: a vertical touch on a horizontal draggable in a vertical scroller scrolls and raises nothing; a horizontal one drags with no jump; an uncontested touch and a mouse press grab on the press; a second press while pending is ignored; a detach or `Disable` while pending leaves the arena clean; a press on a flying target grabs at once.
3. **`TouchHold`.** Tests: rest then drag lifts; move first scrolls; a swipe row under the target wins before the hold.
4. **Neighbors.** `Pager` in a vertical `ScrollViewer`; a `Draggable` inside a `Sheet` and inside a `Swipe` row (the deepest wins); `Drop` zones and `CancelOnEscape` after a won press.
5. **Allocation.** A pending press allocates one arena and one entry; the moves after it allocate nothing.
6. **Gallery.** Draggable page: a horizontal rail inside a short vertical list, and a `TouchHold` card. Board: set `TouchHold` so the board scrolls sideways under a finger that starts on a card.
7. **By hand.** On a touch screen and on the Android head: Board, the Carousel inside the page scroller, and the new list. DevTools cannot drag, so this stays a backlog check if no device is at hand.
8. **Docs.** `PublicAPI.Unshipped.txt`, the guide's Draggable section, CHANGELOG under Changed, since touch behavior in scrollers changes.

## Open questions

None.
