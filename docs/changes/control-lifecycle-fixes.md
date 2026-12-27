# Control lifecycle fixes

## Why

The shipped controls behave while they stay on screen, focused and laid out, and misbehave when one of those ends in the middle of something. A code review reported these; each one below was reproduced in a headless probe or, where marked, read in the source.

**Acts without the user**
- A `ProgressRing` held with Space or Enter confirms after the key is let go, if focus left the ring meanwhile (Tab, Alt+Tab, a dialog). Held and then disabled or hidden, it confirms too, by pointer or by key. Detached mid-hold, it confirms by itself once it is attached again. A press after a key hold has confirmed confirms a second time at once. For a control that guards destructive actions, this is the worst of the list.

**Stuck**
- An open `Modal` or `Sheet` on a hidden page (`IsVisible` false, still attached) takes the window's next Escape or back and closes unseen, ahead of an overlay the user can see.
- A toast with a countdown bar never leaves once its host has been detached and attached again.
- A `Sheet` detached while closing glides shut when it is back, but its panel stays shown: its edge strip stays hidden, so a `Drawer` can no longer be swiped open, and the next open replays no entrances. Detached during a drag, it comes back standing where the finger left it.
- A `Ripple` held by a key stays inked and keeps the render thread ticking when focus leaves before the key goes up, and the next key press is ignored.
- A `SubmitButton` that is `Busy` before its first layout is 0 wide until it goes idle.

**Left behind, or in the wrong place**
- A `Modal` that leaves the screen while open leaves its `Backdrop` blurred. When it returns, or is opened before it is attached, focus stays behind the scrim. Closed while away, it pulls focus to its old opener.
- A `Sheet` whose detents resolve out of order (`"0,250,0.5"` on a 400 DIP host) stands 50 DIP off its edge, and a 5 DIP nudge upwards closes it.
- A `Connected` flight in one window plays the anchored entrances of its key in every window.
- Two page hosts sharing one `PrestoPageTransition` snap each other's page back while both are swiped or settling.
- Smaller ones: a re-templated `SubmitButton` loses its spinner; `Modal`, `SubmitButton` and `Connected` accumulate stale references; `ThemeReveal` can leave its pictures up.

## What

1. **ProgressRing.** A hold ends when the ring loses focus, is disabled, is hidden or detaches: it raises `HoldCanceled` and rewinds, as a release does. While a hold stands, confirmed or not, another press or key starts nothing, and only letting go of the input that started it ends it.
2. **Dismissal.** Escape and back go to the most recently opened overlay that is effectively visible. A hidden one keeps its place in the order for when it shows again.
3. **Toast.** A countdown stops while its toast is off screen and goes on from where it stood when it is back, on the rebuilt bar if there is one.
4. **Sheet.** Detaching lands it on its detent at once, whatever it was doing. No detent resolves below the one before it.
5. **Ripple.** Losing focus cancels a key press.
6. **SubmitButton.** A state set before the first arrange shows collapsed as soon as the button has a size. A button re-templated while collapsed keeps its spinner or mark and its hidden content.
7. **Modal.** An open modal that stops being on screen lets go of its `Backdrop`, and takes it and the focus again when it returns. Closing off screen moves no focus.
8. **Connected.** A flight plays only the anchors and `AnchorAround` containers in its own window.
9. **PrestoPageTransition.** Progress runs are kept per page host.
10. **ThemeReveal.** Its pictures go when the reveal ends, when the surface detaches, and are never added when `change` throws.

**What does not change**
- `IsOpen` and `DetentIndex` survive a detach, so nothing writes to a bound view model because a page was left.
- `Sheet` has no focus trap (its non-goal: an edge sheet can be non-modal), and a `Modal`'s blurs still animate under reduced motion (BRIDGE-MODAL-023).
- A pointer press that leaves a `Ripple` host already cancels: Avalonia captures the pointer to the pressed element, so the host hears the move.
- No public API.

## Decisions

**A hold ends when the ring stops being the thing held.**
- `LostFocus`, `IsEffectivelyEnabled` false, not effectively visible and detached all call `LetGo`.
- Reason: Avalonia's `Button` drops its press on `LostFocus`, and Avalonia clears focus on a disabled, hidden or detached element and when the window is deactivated, which covers mouse and keys. A touch focuses only on release, so a touch hold needs the other three.
- A pointer hold ends on `LostFocus` too, so an app that moves focus in `HoldStarted` cancels the hold. `Button` does the same.
- Rejected: checking the state only in `Confirm`, which leaves the ring filled and a hold standing.

**The first input owns the hold.**
- `OnPointerPressed` still captures and handles the press while a hold stands, but starts nothing. The key's release does not end a pointer's hold, nor the reverse.
- Reason: a second input restarts the fill from the middle, rewinds to the wrong value and, after a confirmation, confirms again with no wait. This replaces the edge case "a pointer press during a key hold starts a new hold".

**Dismissal skips hidden overlays rather than untracking them.**
- `Request` walks back to the newest entry whose owner is effectively visible, then applies `Dismissible` to that one as today.
- Reason: hiding a page is not closing what is on it, and the opening order has to survive. Untracking on hide needs a visibility handler per overlay and re-adds it as the newest.

**Toast time stops off screen.**
- The container's `DetachedFromVisualTree` pauses either kind of countdown. On `Loaded`, when the marked element is no longer the one being animated, a new animation runs the new one from the share left to 0 over the time left.
- Reason: `ContentPresenter` rebuilds its child each time it is attached to a logical tree, so the bar the countdown animates is gone for good and nothing resumes it. Today a toast without a bar runs out while away and one with a bar never does; a toast nobody can see has not been read.
- Rejected: letting both run out off screen; restarting the countdown, which BRIDGE-TOAST-006 rules out.

**A detached sheet lands.**
- `OnDetachedFromVisualTree` drops a drag and calls `Place` whenever the sheet has stops and does not present anchored, not only when content exits play.
- Reason: detaching pauses the glide, the pause already counts as the animatable's completion, and the completion that would hide the panel never comes again. BRIDGE-SHEET-057 lands the sheet at once for exits already. Probed: the panel hides, the edge swipe works again, and a dropped drag returns on its detent.
- Rejected: finishing the glide after reattaching, which plays a close the user has already navigated away from.

**Detents never step back.**
- Each stop is at least the one before it: `"0,250,0.5"` rests at 0, 250, 250 on a 400 DIP host.
- Reason: "from closed to fully open" is the property's contract, and mixed DIPs and fractions break it only at some window sizes, which an author will not see. The indexes keep their meaning; two of them merely coincide.
- Rejected: sorting, which changes what a bound `DetentIndex` means as the window resizes; throwing, which would do so on a resize.

**A modal is present while attached and effectively visible.**
- The same notion as BRIDGE-CONNECTED-037. Leaving while open, it unblurs `Backdrop` at once. Returning while open, it blurs it at once, then in a posted job moves focus to its initial focus unless focus is already inside. The recorded opener is kept, or taken as it returns when there is none. `IsOpen` set while not present changes only the state until it returns.
- Reason: a `Backdrop` can be anywhere, so it outlives the page. Posted because the content attaches after the modal.
- Rejected: closing on detach, which writes a bound `IsOpen` (the reason a `Sheet` stays open too); animating the unblur, since what it covered for has already gone.

**A submit button collapses once it has a size.**
- `Collapse` waits while the button's bounds are empty and runs at duration 0 on the first `Bounds` change that gives it one.
- Reason: a bound `State` can be `Busy` as the page loads, and the width recorded then is 0. There is nothing on screen to move from.

**A re-template re-hosts the layer at once.**
- `TemplateApplied` while collapsed appends the layer and hides the new content. The layer is added to each children list only when it is not in it: a re-template clears the visual children but not the logical ones, so today every round adds a logical duplicate.

**Connected's registry keeps one flight per key and window.**
- Anchors play, and arriving anchors and containers look for a flight, only in the flight's `TopLevel`. The table maps a `TopLevel` weakly to a weak flight, so BRIDGE-CONNECTED-025 holds.
- Reason: "A flight stays in its `TopLevel`" already governs flights, and an entrance belongs to one.
- Rejected: only filtering the anchors by window, since a second window's flight would still replace the first one's record.

**Progress runs are keyed by the pair's page host.**
- The host is the two pages' visual parent. A new triple reverts only the earlier run under the same parent, and `Reset` finds the run by either page.
- Reason: one instance is documented to serve several hosts, and a style resource makes it so. Within one host, BRIDGE-PAGES-026 stands. Two hosts overlap whenever one settles as the other is dragged.
- Rejected: documenting one instance per swiped host.

**`ThemeReveal` removes its pictures through the reveal's end callback.**
- `WhenEnded` replaces `ThenOrCancel().ContinueWith(…, FromCurrentSynchronizationContext())`, and `surface.DetachedFromVisualTree` removes them too.
- Reason: the callback runs in the turn the reveal ends and needs no synchronization context, whose absence throws today after the pictures are up, so they stay for good. Page transitions and presence exits end this way ("A host run ends with its animation's end callback", BRIDGE-PAGES). Probed for an end, a cancel and a revert: it runs once.

## Spec changes

**BRIDGE-SUBMIT** (`progress-and-submit.md`)
- 012, reword: "…and no hold stands…"; a hold stands from its start until it is let go, confirmed or not.
- 014, reword: "When the input that started the hold is let go (the pointer's capture is lost, or the key goes up), or the ring loses focus, is disabled, stops being effectively visible or detaches, the ring shall stop the hold and rewind…"
- Add: "While a hold stands, a press or a key-down shall start no other hold, and letting go of an input that did not start it shall not end it."
- Add: "When `State` leaves `Idle` before the button has been arranged with a size, the button shall collapse at once when it first is."
- 019, reword: the layer is re-appended when a template is applied while collapsed, with the new content hidden, and is each children list's only entry for it.
- Edge cases: strike the key-and-pointer sentence.

**BRIDGE-SHEET** (`sheet.md`)
- 002, add: "each at least the one before it".
- 015, reword: "the most recently opened overlay on its top level that is effectively visible".
- Add: "When the sheet detaches while it glides or is dragged at its edge, it shall stand on `DetentIndex`'s detent at once, its panel hidden when that is at 0."
- Decision "The newest open overlay wins Escape and back": add hidden overlays.

**BRIDGE-MODAL** (`modal.md`)
- 011, 012, 016 and 017: each applies while the modal is present (attached and effectively visible).
- 020, reword as BRIDGE-SHEET-015.
- Add: "When an open modal stops being present, its `Backdrop` shall unblur at once; when it is present again, the backdrop shall blur at once and focus shall move to the initial focus, unless it is already inside."
- Add: "When it closes while not present, the modal shall move no focus and still raise `Closed`."
- Threading and lifetime: the last focused element is held only while open, and dropped when `Content` changes.

**BRIDGE-TOAST** (`toast-host.md`)
- 006, reword: "…a later reload shall continue it from where it stood, on the element marked then."
- 009, add: "or while the container is detached".

**BRIDGE-RIPPLE** (`press-ripple.md`)
- 016, add: "or, for a key press, the control loses focus".

**BRIDGE-CONNECTED** (`connected.md`)
- 013, 014, 030 and 033: the flight is one in the element's own `TopLevel`.
- 034, add: the container shall drop its handlers on the parts.

**BRIDGE-PAGES** (`page-transitions.md`)
- 026 and 034: "the run of the same page host".
- Invariant: "…except one progress run per page host". Decision "Progress seeks one paused run per transition" becomes "per page host".

**BRIDGE-RECIPES** (`recipes.md`)
- 041, add: pictures are removed when the surface detaches as well.
- Add: "When `change` throws, `ThemeReveal` shall add no picture, dispose the one it took and let the exception through."
- Rewrite the decision "`ThemeReveal` waits with `ThenOrCancel`".

## Tasks

Tasks 1 to 6 share no source file, spec or test class.

1. **ProgressRing and SubmitButton** (`MonacoLabs.Presto.Avalonia.Controls/Controls/ProgressRing.cs`, `SubmitButton.cs`).
   - `ProgressRingTests.AHoldEndsWhenTheRingLosesFocusIsDisabledHiddenOrDetached`: theory over the four and over key, mouse and touch. No `Confirmed`, one `HoldCanceled`, also after reattaching.
   - `ProgressRingTests.ASecondInputDuringAHoldStartsNothing`: before and after the confirmation, in both orders.
   - `SubmitButtonTests.BusyBeforeTheFirstLayoutShowsCollapsed`: height wide while busy, its own size after; reduced as well.
   - `SubmitButtonTests.ARetemplateWhileBusyKeepsTheSpinner`, with one logical and one visual layer after three rounds.
2. **Sheet, Modal and Dismissal** (`MonacoLabs.Presto.Avalonia.Controls/Controls/Sheet.cs`, `MonacoLabs.Presto.Avalonia.Controls/Controls/Modal.cs`, `MonacoLabs.Presto.Avalonia.Controls/Controls/Dismissal.cs`).
   - `SheetTests.DetachedMidGlideOrMidDragItStandsOnItsDetent`: close, open and drag.
   - `DrawerTests.ADrawerDetachedMidCloseStillOpensOnAnEdgeSwipe`.
   - `SheetTests.DetentsNeverResolveBelowTheOneBefore`: position, panel depth, and a nudge that stays open.
   - `ModalTests.EscapePassesAHiddenOverlayToTheVisibleOne`, and unhandled when only the hidden one is open.
   - `ModalTests.AnOpenModalLeavingTheScreenUnblursItsBackdropAndBlursItAgainOnReturn`: hidden and detached.
   - `ModalTests.AnOpenModalTakesFocusWhenItIsAttachedOrShownAgain`, opened before its first attach included.
   - `ModalTests.ClosingWhileDetachedMovesNoFocus`.
   - `ModalTests.AClosedModalDoesNotHoldItsLastFocusedElement`: weak reference after a content swap.
3. **Toast** (`MonacoLabs.Presto.Avalonia.Controls/Controls/Toast.cs`). `ToastHostTests.ADetachedToastHoldsItsCountdownAndFinishesItWhenBack`: with and without a bar, and with the pointer over it or focus in it as it detaches.
4. **Ripple** (`Ripple.cs`). `RippleTests.LosingFocusCancelsAKeyPress`: the handler idles, and the next key press ripples.
5. **Connected** (`Connected.cs`).
   - `ConnectedTests.AFlightPlaysOnlyTheEntrancesOfItsOwnWindow`: a present anchor, an arriving one and an `AnchorAround` container.
   - `ConnectedTests.AContainerShownInPlaceAgainKeepsOneHandlerPerPart`.
6. **Page transition and theme reveal** (`PrestoPageTransition.cs`, `Prebuilt/Reveals.cs`).
   - `PageTransitionTests.HostsSharingATransitionSeekIndependently`.
   - `PageBloomTests.AThemeRevealWhoseSurfaceDetachesRemovesItsPictures`, `PageBloomTests.AThemeRevealWhoseChangeThrowsLeavesNothing`, and `CancelingOrRevertingAThemeRevealRemovesItsPictures` without waiting for a job.
7. **Changelog and a look on Desktop.** CHANGELOG entries. In Tempo, hold Space on the confirm dialog's ring (`Views/ConfirmDialog.axaml`) and press Tab, then again and Alt+Tab: it rewinds and nothing is confirmed.

## Open questions

None.
