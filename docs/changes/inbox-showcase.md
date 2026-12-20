# Inbox: one app-like page where every list gesture has to get along

## Why

The gallery proves features one at a time, and Tempo is a small app with short lists. The bugs that reach users come from combinations: a swipe on a recycled row, a drag inside a scroller, a hover during an entrance, a dialog over a flyout. Several open changes are about exactly those, and each would otherwise be tested alone.

Backlog item this resolves: `[SAMPLE]` swipe-to-dismiss on a virtualized feed's recycled rows, done when a swiped row collapses out through `Presence.Exit` and a recycled row carries no stale swipe offset.

## What

A Showcase page, **Inbox** (`--page inbox`): a mail client with 2,000 seeded messages in a virtualized list.

| The user does | What it exercises |
|---|---|
| Swipes a row to archive or snooze, then scrolls it out of sight and back | `Swipe` on recycled rows, `Presence.Exit`, `ItemLayout` |
| Scrolls with a finger that starts on a row's avatar, or rests on it and drags the message to a folder | `DraggableParams.TouchHold` (BRIDGE-DRAGGABLE-099), `Drop` zones |
| Opens a message: the avatar and subject fly into the reader and the rest arrives around them | `Connected.AnchorAround` (BRIDGE-CONNECTED-030) |
| Selects several and archives them: the list empties outward from the row that was clicked | `StaggerFrom.Target` (CORE-STAGGER-024) |
| Opens the folder menu and picks: the items leave before the menu does | `Presence.ExitOnHide` (BRIDGE-POPOVER) |
| Presses Escape on a half-written reply: the card shakes and stays | `CanDismiss` and `Refusal` (BRIDGE-MODAL, BRIDGE-SHEET) |
| Turns on "Busy UI thread": the list keeps arriving, leaving and reacting | exits and `Motion` states on the render thread (BRIDGE-PRESENCE-EXIT-050, BRIDGE-MOTION-071) |

Undo through a toast restores an archived message to its place. Wide windows show the list beside the reader; compact ones push the reader as a page.

## Decisions

- **A new page, not the Activity feed.** Reason: the feed demonstrates every `Presence` trigger and is already dense. Its backlog item is about recycled rows, which this page has in the same virtualized `ListBox`.
- **MVVM throughout.** The view model uses only core types, and code-behind is limited to creating the draggables. Reason: that is how an app would use these features, and Tempo showed that missing XAML spellings only appear this way.
- **`PreferCompositor` is set once, on the page root.** Reason: that is the setup the two compositor changes exist to make safe.
- **It is built as the changes land.** The list, swipe, undo and reader need nothing new and come first; each change then adds its row of the table. Reason: the page is useful at once, and each change gets a real surface to be checked on. Rejected: waiting for all six.
- **Draggables are created per realized container and kept through recycling.** A new item resets the position. Reason: creating one per scroll would allocate on the scroll path. If this turns out awkward to write, that is a finding for BRIDGE-DRAGGABLE.
- **Plausible, invented mail.** Seeded senders and subjects from `Datasets`, no real names or brands.

## Spec changes

None of its own. Combinations the page proves become tests in the bridge suite under the spec that owns the behavior, so they do not depend on a sample. ARCHITECTURE §5 gains a line for the page.

## Tasks

1. **Data and layout.** View model, both arrangements, the phone layout test.
2. **The list.** Swipe, exit, reflow, undo. Bridge tests: a row recycled while open, while its release coasts and while its command runs shows no offset; a swiped row's exit in a virtualized list leaves the neighbors easing up.
3. **The reader.** With today's `Connected` first.
4. **One step per change as it lands**: avatar drag, `AnchorAround`, the outward archive, the folder menu, the reply dialog, the busy switch. Each step adds its page test.
5. **Combinations, as bridge tests.** A swipe started while the list is still arriving; a drag begun on a row that is being archived; the list filtered during an undo flight; a reader opened and closed within one flight.
6. **Cost.** Frame time of a fling through the list in Release, in both thread modes, and allocations per recycled row.
7. **By hand.** The table above on Desktop with a mouse, then on a touch screen or the Android head, in both motion modes.
8. **Findings** go to the backlog under their spec ids. The Activity feed swipe line is deleted.

## Open questions

None.
