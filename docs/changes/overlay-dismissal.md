# Let a Modal or Sheet refuse to be dismissed

## Why

Escape, back and a tap on the scrim always close a `Modal` (BRIDGE-MODAL-019, -020), and a `Sheet` adds the drag. An app with unsaved work, a running upload or a required choice has no supported way to say no. Tempo's confirm dialog works around it by handling `KeyDown` before the top level does, which only works while focus is inside the dialog and does nothing for back or the scrim.

Two more gaps make a Presto modal less modal than it looks:

- A light-dismiss flyout that is open when the modal opens draws above it, in its own popup window, so Tempo closes its settings by hand first (`MainViewModel.RequestConfirm`).
- Tab leaves the dialog for the page behind the scrim, a stated non-goal.

Backlog items: the two `[BRIDGE-MODAL]` lines under Tempo findings.

## What

**A dismissal can be refused.** `Modal` and `Sheet` gain three members:

- `CanDismiss` (default true), bindable, so a view model can hold an overlay open: `CanDismiss="{Binding !HasUnsavedChanges}"`.
- `Dismissing`, a cancelable event that carries a `DismissReason` (`Escape`, `Back`, `Scrim` or `Drag`), for a decision that depends on how the user asked.
- `Refusal`, an `AnimationBuilder?` that plays on the content when a dismissal is refused:

```xml
<presto:Modal IsOpen="{Binding IsConfirmOpen}" CanDismiss="{Binding !IsHolding}" Refusal="{presto:Shake}" />
```

A refused Escape or back is still handled, so it never falls through to the page. `IsOpen = false` and `Close()` always close: they are the app's decision, not the user's.

**Opening a modal closes open flyouts and menus** on the same top level, after the modal has taken its origin from the button that opened it.

**Tab stays in the modal** while it is open.

## Decisions

- **Only user dismissals can be refused.** Reason: a bound `IsOpen` has already changed by the time the control hears of it, so a veto there would leave the view model and the view disagreeing. Rejected: a cancelable `Closing` for every close.
- **A bindable flag beside the event.** Reason: most refusals are a state the view model already has, and an event needs code-behind. When `CanDismiss` is false the event is not raised, because there is nothing left to decide.
- **The overlay plays the refusal.** Reason: a refused Escape with no feedback looks broken, and the only place that knows a dismissal was refused is the control. It plays as a one-shot trigger does: it restarts on the next refusal and reverts when it completes. Unset, nothing plays, so nobody gets a shake they did not ask for.
- **A sheet that cannot be dismissed still drags between its open detents.** A release that would land on the closed detent asks first, with `Drag`, and settles on the nearest open detent when refused. Reason: resizing is not dismissing.
- **Popups are tracked by Presto.** Avalonia exposes no list of open popups, but `Popover` already has class handlers on the `IsOpen` of flyouts, menus and popups. They also record what is open per top level, weakly. The modal closes only light-dismiss ones, so a deliberate sticky popup stays, and never one that contains the modal. Reason: opening a dialog is an action outside the flyout, which is what light dismiss means. Rejected: drawing the modal in a popup of its own, which loses `BackdropBlur` and the circular reveal.
- **Tab cycles.** `KeyboardNavigation.TabNavigation="Cycle"` on the content's panel, so the non-goal "No focus trap" is struck. Reason: focus behind a scrim is invisible to a sighted user and a trap for a screen reader. Clicking cannot leave already. Rejected: an opt-in, since no dialog wants the other behavior. A `Sheet` does not cycle, because an edge sheet can be non-modal.

## Spec changes

**BRIDGE-MODAL**
- -019 and -020 changed: the tap, key or request "shall ask to dismiss the modal".
- Added:
  - When a dismissal is asked for and `CanDismiss` is true, the modal shall raise `Dismissing` with its reason and close unless a handler cancels it.
  - When `CanDismiss` is false or a handler cancels, the modal shall stay open, mark the input handled and play `Refusal` on its content.
  - `Refusal` shall restart on each refusal, revert when it completes, and play its reduced form under reduced motion.
  - Closing through `IsOpen` or `Close()` shall neither read `CanDismiss` nor raise `Dismissing`.
  - When it opens, the modal shall close the light-dismiss popups open on its top level, other than one containing it, after recording its origin.
  - While open, Tab and Shift+Tab shall cycle within the content.
- The focus-trap non-goal is struck.

**BRIDGE-SHEET**: the same dismissal requirements with the `Drag` reason and the settle rule. An edge case: an anchored sheet is dismissed by its flyout, so `CanDismiss = false` cancels that flyout's `Closing` when light dismiss or Escape raised it.

**BRIDGE-POPOVER**: `Popover`'s class handlers shall record open popups per top level without keeping a closed one alive.

Ownership: `DismissReason` and the event args belong to BRIDGE-SHEET, which already owns the decision on who wins Escape.

## Tasks

1. **Specs.** The wording above.
2. **`Dismissal`.** An overlay registers a request callback instead of having its `IsOpen` cleared. Tests: two stacked overlays where the upper one refuses; the lower one stays open and hears nothing.
3. **`Modal`.** The members, the scrim, the refusal motion. Tests for each reason, `CanDismiss` against a canceled event, both motion modes, `IsOpen = false` closing a modal that refuses.
4. **`Sheet`.** Escape, back, scrim, drag, fling and the anchored form.
5. **Popups.** The registry and closing on open. Tests: a flyout button opening a modal still gives it its origin; a sticky popup stays; a closed flyout is collectable. Desktop check with native popups, which headless runs do not have: whether the flyout's `Close` may play over the opening modal or should be skipped.
6. **Tab.** Forward and back past the ends, with focus returning to the opener after closing.
7. **Tempo.** `ConfirmDialog.OnKeyDown` and its pressed flag move to `CanDismiss` and `Refusal`, and `RequestConfirm` stops closing the settings.
8. **Gallery and docs.** Storefront's quick view or the Adaptive sheet shows a refusal. `PublicAPI.Unshipped.txt`, the guide's Modal and Sheet sections, CHANGELOG with the Tab change under Changed.

## Open questions

None. Task 5 settles how the flyout leaves, by eye.
