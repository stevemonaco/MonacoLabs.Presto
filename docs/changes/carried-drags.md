# Carried drags: dragging a copy out of a list

## Why

`Draggable` moves its target in place. That is right for a knob or a card on a board, and wrong for the most common desktop drag, taking an item from a list to somewhere else. Inside a list:

- the scroller clips the target as soon as it leaves the list;
- the release scrolls the list to bring the landing into view (BRIDGE-DRAGGABLE-037);
- a virtualizing list recycles the container, and the drag ends when its target leaves the tree (BRIDGE-DRAGGABLE-104);
- a `Swipe` row takes a horizontal drag from a draggable inside it that captured the press (BRIDGE-DRAGGABLE, Open items).

The gallery's Inbox page drags avatars to folders, and its `InboxCarry` snippet shows the cost: about 70 lines that create one stand-in control and one `Draggable` per container, place the stand-in by hand in a page-wide `Canvas`, show it from `OnDrag`, hide it from `OnSettle`, fade it on a miss and reset it as the container detaches. The avatar also sits outside the swiped row, behind a hole in it, so a finger that starts on the avatar cannot swipe the row.

## What

**`DraggableParams.Carry`.** With a `DragCarry` set, the pointer drags a copy in the window's overlay layer, above every scroller, while the element it came from stays where it is. `X`, `Y`, `Lift`, `Snap`, drop zones and the callbacks work on the copy.

**One draggable for a whole list.** `DragCarry.Source` picks the element to carry from the visual that was pressed, or null for none. The draggable is created once on the list, so no container needs one of its own and recycling does not matter:

```csharp
PrestoAvalonia.CreateDraggable(Messages, new DraggableParams
{
    Carry = new() { Source = pressed => pressed.FindAncestorOfType<Avatar>(includeSelf: true) },
    TouchHold = 350,
    DropGroup = "folders",
    CanDrop = (_, zone) => Folder(zone) != Inbox.Folder,
    OnDrop = drag => Inbox.Move(Folder(drag.Zone!), (MailMessageViewModel)drag.Item!),
});
```

- `Draggable.Item` is the source's `DataContext`, and `Draggable.Source` the element, both as they were at the grab.
- The copy is a snapshot of the source by default. `DragCarry.ContentTemplate` builds it from the item instead, as for a "3 messages" badge.
- `DragCarry.SourceOpacity` dims the source while its copy is out (1, unchanged, by default).
- The drag outlives its source: scrolling or recycling the row does not end it, and near an edge the list it came from still auto-scrolls.

**Release.** The copy stops where it is let go, without a throw, and is removed after `OnDrop`. On a miss it fades out where it is. With `DropMiss.ReturnHome` it springs back to the source, wherever that has scrolled to, or fades when the source is gone or out of view.

**Clicks, scrolling and swipes keep working.** A carry never grabs on the press. It joins the gesture arena, a mouse included, and claims once the pointer has moved past the threshold, or once a touch has rested for `TouchHold`. Until then the press is the row's: it selects, scrolls or swipes.

What does not change: a draggable without `Carry`. `Reorder` keeps dragging its containers in place.

## Decisions

- **A copy in the overlay layer, not the element itself.** Reason: nothing inside a scroller can draw outside it, and reparenting a container out of its list breaks the panel that owns it. `Presence` exits solve the same problem the same way ("Exits play on a ghost"). Rejected: turning off the list's clipping during a drag, which shows every other row too.
- **It extends `Draggable`.** Reason: thresholds, holds, zones, Escape and the callbacks are the same, and an app can turn a board card into a carried one by setting one property. Rejected: a separate `DragSource` class, or Avalonia's `DragDrop`, which carries data between apps but gives the app no visual to animate.
- **The overlay layer is the window's, even from inside a sheet.** Reason: a carry exists to cross containers. This differs from ghosts, which [scoped-motion-layers](scoped-motion-layers.md) keeps in the nearest layer.
- **The pointer is captured to the copy's host, not to the source.** Reason: Avalonia releases a capture when its element leaves the tree, so a capture on a row would end the drag as the list recycles it.
- **A carry always goes through the arena.** Reason: grabbing on the press would take the click from every row of a list. It also settles the `Swipe` conflict for carries: the arena tells the row it lost, and the deepest element wins a tie, so the carry joins at its source's depth. The backlog's `Swipe` item stays open for draggables without `Carry`.
- **`TouchHold` stays the app's choice.** With it unset, a touch claims after 3 DIPs in any direction, before a scroller's 5, so a finger that starts on a source never scrolls. That suits a drag handle and not a whole row, and the guide says so. Rejected: a different default under `Carry`, since one parameter with two defaults is harder to learn than the rule.
- **No throw.** Unless `MaxVelocity` is set, a carried release has no velocity. Reason: a copy aimed at a zone should land where it was let go, as the operating system's own drags do; the Inbox page sets `MaxVelocity = 0` for this.
- **`DropMiss.Stay` fades the copy.** Reason: a copy cannot stay in the overlay, and the default has to leave nothing behind.
- **A snapshot is the default copy.** Reason: it needs no template and looks exactly like what was pressed. It is taken when the drag starts, before `SourceOpacity` applies. A template is live, so it can show a count that changes.

## Spec changes

**BRIDGE-DRAGGABLE**
- Added: with `Carry`, a grab shall place a copy of the source in the top level's overlay layer over the source as drawn, and the axes, `Lift` and drop-zone hit tests shall act on the copy; the source shall not move.
- Added: the copy shall be a snapshot of the source at the window's scaling, or `ContentTemplate` built over `Item` when it is set; it shall not be hit-test visible, and its bitmap shall be disposed when it is removed.
- Added: `Source` shall be called with the pressed visual; when it returns null the draggable shall not join the press. When it is not set, the source is the draggable's target.
- Added: with `Carry`, every press shall join the arena at the source's depth: a mouse claims past `DragThreshold` in any direction an enabled axis allows, a touch or pen by the same rule or, when `TouchHold` is above 0, only by the hold.
- Added: while a carry is held, detaching or recycling the source shall not end the drag, and `Item` shall stay the item taken at the grab. Detaching the draggable's own target shall end it as a capture loss, and remove the copy.
- Added: the edge auto-scroll shall scroll the source's nearest scroller at the grab and shall not move the copy; -017 and -037 shall not apply.
- Added: a settle over a zone shall raise `OnDrop` and then remove the copy; a miss shall raise `OnDropMiss` and fade the copy over `Tokens.Short`, or, with `ReturnHome` and the source attached, showing the same item and in view, spring it to the source as now drawn.
- Added: `Reset`, `Disable`, `Revert` and a scope's revert shall remove the copy at once and restore the source's opacity.
- Added: under `ReducedMotion` a `ReturnHome` copy shall fade instead of traveling.
- Added: `Reparent` with `Carry` shall throw `InvalidOperationException`; so shall `Container`, which has to be an ancestor of what is dragged (`ContainerBounds` works).
- -104 restricted to draggables without `Carry`. Non-goal "Draggables are created in code" stays.
- New type owned: `DragCarry`.

**BRIDGE-GESTURES**: -011 gains the any-direction gate (3 DIPs) that a carry uses.

## Tasks

1. **Separate the dragged visual from the target** inside `Draggable` (hit testing, axes, lift, bounds, scroller), with no behavior change. The existing `DraggableTests` and `DropZoneTests` pass unchanged.
2. **Arena join.** Tests: a click on a source still selects its `ListBoxItem`; a mouse move past the threshold carries; a touch that moves first scrolls when `TouchHold` is set; inside a `Swipe` row, a mouse drag from the source carries and one from elsewhere swipes; a hold on the source beats the row's swipe only when it wins.
3. **The copy.** Tests: it stands over the source at the grab in a scrolled list and under a scaled parent; the source does not move; the bitmap is disposed on every way out; `ContentTemplate` gets the item; `SourceOpacity` is restored.
4. **Lifetime.** Tests: the source is recycled mid-drag and the drop still names its item; removing the item mid-drag; the list detaching; a scope revert; a second grab while a miss fades.
5. **Release.** Tests: drop order of callbacks; a miss fades; `ReturnHome` lands on the source after the list scrolled, and fades when it is out of view, recycled for another item, or under reduced motion; Escape.
6. **Allocation.** Extend `BridgeAllocationTests`: a carried move allocates nothing of its own.
7. **Samples.** Inbox: replace `InboxCarry` with one draggable and put the avatar back inside the swiped row; drop the `Carried` canvas and the container template. The Draggable reference page gains a list-to-list carry with a count badge. Visual check on Desktop, and touch on Android if a device is at hand.
8. **Docs.** GUIDE, *Draggable*: "Dragging out of a list", with the `TouchHold` advice. `PublicAPI.Unshipped.txt`, `llms.txt`, CHANGELOG.

Resolves the backlog's [BRIDGE-DRAGGABLE] Inbox finding, and its [BRIDGE-SWIPE] avatar finding for carried drags; that line is rewritten to cover only draggables without `Carry`.

## Open questions

None.
