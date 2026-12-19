# Let content leave before its container closes

## Why

`Presence.EnterOnShow` replays the entrances inside a panel, flyout or dialog each time it shows. There is no counterpart for leaving. Hiding a host plays only the host's own exit (BRIDGE-PRESENCE-051), so content that cascaded in vanishes as a block. Tempo's settings rows arrive one after another and then leave with the popover in one piece.

This is the half of an orchestrated surface people notice when it is missing: menus that fold away, dialogs whose buttons drop before the card shrinks. Framer Motion covers it with `AnimatePresence` propagation.

Backlog item: `[BRIDGE-POPOVER]` A popover's content cannot leave in a reversed stagger.

## What

**`Presence.ExitOnHide`** on a host plays the `Presence.Exit` of everything inside it when the host hides, as one batch, and keeps the host shown until the last of them ends. It works wherever Presto already holds a surface open to play its exit:

- an element hidden through `IsVisible`,
- a flyout, context menu or `Popup` with `Popover` motion,
- a `Modal` or `Sheet`.

**`Presence.HideOrder`** times the host's own exit against its content: `AfterChildren` (the default), `Together` or `BeforeChildren`.

```xml
<StackPanel presto:Presence.EnterOnShow="True" presto:Presence.ExitOnHide="True">
  <Button presto:Presence.Enter="{presto:Fade Direction=Up, Stagger=30}"
          presto:Presence.Exit="{presto:Fade Direction=Down, Stagger=20}" />
</StackPanel>
```

A batch knows its members up front, so a stagger from the last row works from code today, and from XAML once `stagger-origins.md` adds `From`.

## Decisions

- **Opt-in, like `EnterOnShow`.** Reason: an `Exit` inside a dialog today means "when this is removed". Playing it on every close would make existing surfaces close slower.
- **The content plays live, in place, not on ghosts.** Reason: the host is being held open anyway, so its content is still there. Closing again or reopening can then play it back, as a held hide does (BRIDGE-PRESENCE-039). Each exit reverts once the host is hidden, so the next show starts clean.
- **The host waits for its content by default.** Reason: the point is to see the content leave, and a container that shrinks first hides it. `MotionOrder` already names the three choices, so it is reused. Rejected: the name `ExitOrder`, which BRIDGE-PRESENCE-EXIT rejected for ordering unrelated batches.
- **Reopening plays everything back together.** The host's exit and every content exit reverse from where they stand. Reason: restarting the entrances would jump, and a mix of reversing and replaying would not read as one motion.
- **The setting is read from the surface's content.** `Modal`, `Sheet` and `Popover` look at the presenter and then at its content root. Reason: a flyout's presenter belongs to its theme, so an app sets properties on its own content. `EnterOnShow` is found there too.
- **Surfaces that cannot be held do not run it.** A tooltip, a light-dismissed `Popup` closed past its hold, and a host under `HideMode.Ghost` are a bitmap by then. Their content leaves with the picture, as now.
- **Leaving the tree is not hiding.** A view removed with its content still leaves no ghosts of the parts (BRIDGE-PRESENCE-EXIT-002). Reason: page transitions own that moment.
- **A modal takes no input while its content leaves.** BRIDGE-MODAL-013 already drops hit testing as the close starts, and it starts with the content's exits.

## Spec changes

**BRIDGE-PRESENCE**
- -051 changed: "When `ExitOnHide` is false, hiding a host shall play only the host's own `Exit`."
- Added:
  - When a host with `ExitOnHide` true is hidden, `Presence` shall play the `Exit` of its effectively visible descendants on the live elements, as one batch in visual-tree order with the batch as each one's targets, and hold the host visible until they and its own exit have ended.
  - The host's own exit shall be timed by `HideOrder`, `AfterChildren` when it is not set.
  - A nested host that would hide in the same pass shall join the outer batch, and a descendant whose own `IsVisible` is false shall be skipped with its subtree.
  - When the host is shown again before the batch ends, every exit shall play back from where it stands.
  - When the host hides or detaches, every content exit shall be reverted.
  - A host with no `Exit` of its own shall be held for its content alone.
  - Under `ReduceAll` the host shall hide in the same call.

**BRIDGE-POPOVER**
- -010 and -019 extended: the popup closes once `Close` and the content's exits have ended. A popup with `ExitOnHide` content and no `Close` is held for the content.
- -026 stands: under reduced motion a popup closes at once.

**BRIDGE-MODAL** -013 and -015, **BRIDGE-SHEET**'s close: the panel's exit waits as `HideOrder` says. The sheet's glide is its own exit.

## Tasks

1. **Specs.** The wording above.
2. **The batch.** Collecting, playing, reversing and reverting, in a type of its own beside `Presence.Waiting`, since `Presence.cs` is already 1,357 lines. Tests on a plain panel hidden through `IsVisible`: each order, a stagger from `Last`, reopening at several points, hiding again, a child added or removed mid-batch, nested hosts, a child mid-entrance when the hide starts.
3. **`Popover`.** Flyout, context menu, held `Popup`, a second close request while closing, and an anchor that leaves mid-close, which closes at once.
4. **`Modal` and `Sheet`.** Including Escape during the close, and an anchored sheet whose content must not move back before the batch ends (BRIDGE-SHEET-042).
5. **Reduced motion.** Both flags, on every surface.
6. **Tempo.** The settings rows leave in reverse, in the popover and in the bottom sheet. Watched on Desktop with a native popup.
7. **Gallery.** The Popups page's menu and the Lifecycle page's host card get the switch, with the order picker.
8. **Docs.** `PublicAPI.Unshipped.txt`, the guide's Presence section beside `EnterOnShow`, CHANGELOG.

Held exits follow `PrestoAvalonia.Thread` (BRIDGE-PRESENCE-062), so the content exits take the host's thread and end through the same end callback (BRIDGE-PRESENCE-EXIT, "One end callback ends an exit").

## Open questions

None.
