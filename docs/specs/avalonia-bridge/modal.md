---
id: BRIDGE-MODAL
title: Modal host
package: MonacoLabs.Presto.Avalonia.Controls
namespaces:
  - MonacoLabs.Presto.Controls
sources:
  - MonacoLabs.Presto.Avalonia.Controls/Controls/Modal.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/OverlayPeer.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/Dismissal.cs
types:
  - Modal
tests:
  - ModalTests
  - StorefrontPageTests
  - InboxPageTests
upstream: []
depends:
  - BRIDGE-PRESENCE
  - BRIDGE-PRESENCE-EXIT
  - BRIDGE-RECIPES
  - BRIDGE-EFFECTS
  - BRIDGE-TOKENS
  - BRIDGE-HELPERS
  - BRIDGE-SHEET
  - BRIDGE-POPOVER
  - BRIDGE-ATTACH
  - CORE-REDUCED
---

# Modal host

## Purpose

`Modal` is a dialog control over a scrim that covers its host. `Open(element)` reveals its content in a circle grown from the element's center; Escape, back, a scrim tap or `Close()` closes it, shrinking back into that origin, and gives focus back to the opener. Show and hide go through `Presence`'s held hide (BRIDGE-PRESENCE), with the reveal and fades from `Recipes` (BRIDGE-RECIPES) and two optional blurs (BRIDGE-EFFECTS): `BackdropBlur` blurs whatever lies behind the scrim, and `Backdrop` one named element. `Presence.ExitOnHide` on the content makes what is inside it leave before the content closes. `CanDismiss` and the cancelable `Dismissing` (`DismissReason` and `DismissingEventArgs` are in BRIDGE-SHEET) let the app refuse the user's dismissals, which plays `Refusal` on the content.

## Requirements

A modal is **present** while it is attached to the visual tree and effectively visible.

### Layout

- **BRIDGE-MODAL-001** — The modal shall measure as its content's desired size, measuring the content even while closed, so opening and closing never change the host's layout.
  - Tests: `ModalTests.ItMeasuresAsItsContentWhetherOpenOrClosed`
- **BRIDGE-MODAL-002** — The modal shall arrange its scrim and its content's panel over its whole bounds, the content placing itself by its own alignment.
  - Tests: `ModalTests.OpeningShowsTheScrimBlursTheBackdropAndRevealsFromTheOriginsCenter`
- **BRIDGE-MODAL-003** — While closed, the scrim and the content's panel shall be invisible and take no hits.
  - Tests: `ModalTests.TheClosedModalNeitherHitTestsNorShows`

- **BRIDGE-MODAL-047** — The modal shall host its content under a `VisualLayerManager` with an adorner and an overlay layer, inside the panel that reveals and shrinks, so a ghost, shard or glyph morph in the content is drawn in the modal and clips and fades with it, and one from a page in a manager of its own stays under the scrim.
  - Tests: `ModalTests.ALeavingRowsGhostStandsInTheModalAndEndsWhenItCloses`, `ModalTests.AGhostFromAPageInItsOwnLayerManagerStaysUnderTheScrim`, `ModalTests.EachShowReplaysTheEntrancesInsideTheContent`
- **BRIDGE-MODAL-048** — When the modal is measured with an infinite dimension, its content's layers shall not break the layout, whatever they hold.
  - Tests: `ModalTests.AGhostInAModalMeasuredWithInfiniteSpaceDoesNotBreakTheLayout`

### Opening

- **BRIDGE-MODAL-004** — When `Open(from)` is called on a closed modal, it shall record the center of `from` as drawn, in the modal's coordinates and under either `FlowDirection` of the two, as the origin, through screen coordinates when `from` is under another visual root, and none when `from` is null or its root or the modal's has no top level, and set `IsOpen` true.
  - Tests: `ModalTests.OpeningShowsTheScrimBlursTheBackdropAndRevealsFromTheOriginsCenter`, `ModalTests.OpeningFromAnElementUnderAnotherVisualRootMapsThroughTheScreen`, `ModalTests.ItRevealsFromTheOpenerAsDrawnUnderEitherFlowDirection`
- **BRIDGE-MODAL-005** — When `Open(point)` is called on a closed modal, it shall use `point` as the origin and set `IsOpen` true.
  - Tests: `ModalTests.OpeningFromAPointRevealsAroundThatPoint`
- **BRIDGE-MODAL-006** — When `Open` is called on an open modal, it shall only replace the origin with the one it was given (found as -004 does, none for a null `from` or one whose root has no top level), so the close shrinks into it.
  - Tests: `ModalTests.OpeningAgainWhileOpenTakesTheNewOriginForTheClose`
- **BRIDGE-MODAL-007** — When `IsOpen` becomes true, the modal shall make the scrim and panel visible and hit-testable, with the scrim entering through `Recipes.Fade()`.
  - Tests: `ModalTests.OpeningShowsTheScrimBlursTheBackdropAndRevealsFromTheOriginsCenter`
- **BRIDGE-MODAL-008** — When it opens with an origin, the content's panel shall enter through `Recipes.CircularReveal` centered on the origin (a `ClipCircle` growing over `Tokens.Long`).
  - Tests: `ModalTests.OpeningShowsTheScrimBlursTheBackdropAndRevealsFromTheOriginsCenter`, `StorefrontPageTests.ClickingACardOpensItsQuickViewOverABlurredGridAndCloseHidesIt`
- **BRIDGE-MODAL-028** — When an element with `Modal.IsOrigin` true raises `Click` (a `Button`) or `Tapped` (any other `InputElement`), the bridge shall record it as the pending origin until the dispatcher's next job.
  - Tests: `ModalTests.AnIsOpenSetByAnIsOriginButtonsCommandRevealsFromTheButton`, `ModalTests.AnIsOriginElementsTapIsTheOrigin`, `ModalTests.AnOriginLessOpenInALaterJobShowsAtOnce`
- **BRIDGE-MODAL-029** — A modal that opens without an origin (`Open()`, an `Open(from)` that found none, or `IsOpen` set true) while an origin is pending shall open from the pending element's center, found as -004 does.
  - Tests: `ModalTests.AnIsOpenSetByAnIsOriginButtonsCommandRevealsFromTheButton`, `ModalTests.AnIsOriginElementsTapIsTheOrigin`
- **BRIDGE-MODAL-009** — When it opens without an origin and none is pending (`Open()` or `IsOpen` set directly), the content shall show at once, with no entrance of its own.
  - Tests: `ModalTests.AnOriginLessOpenInALaterJobShowsAtOnce`
- **BRIDGE-MODAL-010** — Each time the panel shows, the entrances inside the content shall replay through `Presence.EnterOnShow` on the panel.
  - Tests: `ModalTests.EachShowReplaysTheEntrancesInsideTheContent`
- **BRIDGE-MODAL-011** — When it opens while present, the modal shall record the top level's focused element and move focus to the content's initial focus: the first element in the content, in visual tree order, with `Modal.IsInitialFocus` true that is focusable, enabled and effectively visible, or else the content's panel.
  - Tests: `ModalTests.FocusMovesIntoItAndReturnsToTheOpener`, `ModalTests.TheMarkedElementTakesFocusAsItOpensAndTheOpenerGetsItBack`, `ModalTests.AMarkedElementThatCannotTakeFocusLeavesFocusOnThePanel`, `InboxPageTests.TheReplyOpensWithItsTextBoxFocused`
- **BRIDGE-MODAL-049** — An element marked with `Modal.IsInitialFocus` outside an open modal's content shall be left alone.
  - Tests: `ModalTests.TheMarkedElementTakesFocusAsItOpensAndTheOpenerGetsItBack`
- **BRIDGE-MODAL-012** — When it opens while present with `Backdrop` set, the backdrop shall animate its `Blur` to 6 over `Tokens.Medium` with `Tokens.Ease`.
  - Tests: `ModalTests.OpeningShowsTheScrimBlursTheBackdropAndRevealsFromTheOriginsCenter`
- **BRIDGE-MODAL-030** — When it opens with `BackdropBlur` above 0, the scrim shall animate its `BackdropBlur` shorthand to that radius over `Tokens.Medium` with `Tokens.Ease`.
  - Tests: `ModalTests.BackdropBlurBlursBehindTheScrimWhileOpenAndUnblursOnClose`, `StorefrontPageTests.ClickingACardOpensItsQuickViewOverABlurredGridAndCloseHidesIt`
- **BRIDGE-MODAL-045** — When it opens while present, after recording its origin and opener, the modal shall close the light-dismiss popups open on its window, those opened from inside another popup included, newest first: a flyout through `Hide()`, a context menu or menu bar through `Close()`, any other popup so that its `Popover.Close` plays (BRIDGE-POPOVER-041). It shall leave a popup without light dismiss, such as a tooltip, one on another window, and every popup the modal sits in.
  - Tests: `ModalTests.AButtonInAFlyoutIsItsOriginAndTheFlyoutClosesWithFocusLeftInside`, `ModalTests.OpeningItClosesALightDismissPopupThatCanOpenAgain`, `ModalTests.OpeningItClosesEveryLightDismissPopupAndTheMenuBarOfOne`, `ModalTests.OpeningItLeavesStickyPopupsToolTipsAndOtherWindowsAlone`, `ModalTests.AModalInsideNestedFlyoutsClosesOnlyTheOthers`
- **BRIDGE-MODAL-046** — When a popup it closed moves focus out of the modal as it closes, at once or after its `Close`, the modal shall give focus back to the element inside it that last had it, or else to the content's initial focus (BRIDGE-MODAL-011).
  - Tests: `ModalTests.APopupThatTakesFocusBackAsItClosesLeavesItWhereItWasInside`, `ModalTests.AButtonInAFlyoutIsItsOriginAndTheFlyoutClosesWithFocusLeftInside`

### Closing

- **BRIDGE-MODAL-013** — When `IsOpen` becomes false, the modal shall set the scrim and panel invisible and not hit-testable at once, so they take no input while their exits, and those inside the content (BRIDGE-MODAL-034), play under the held hide.
  - Tests: `ModalTests.TheClosedModalNeitherHitTestsNorShows`, `ModalTests.TheContentLeavesInItsHideOrderWithThePanelWhileTheScrimFadesAtOnce`
- **BRIDGE-MODAL-014** — When it closes, the scrim shall exit through `Recipes.FadeOut()`.
  - Tests: `ModalTests.TheClosedModalNeitherHitTestsNorShows`
- **BRIDGE-MODAL-015** — When it closes after opening from an origin, the panel shall exit by shrinking its `ClipCircle` to 0 around that origin over `Tokens.Medium` with `Tokens.Ease`; after opening without one, by `Recipes.FadeOut()`. The exit shall start at once, or when `HideOrder` says if content exits play (BRIDGE-MODAL-035). The origin is cleared as the close starts.
  - Tests: `ModalTests.ReopeningMidCloseGrowsBackFromWhereTheCircleStands`, `ModalTests.TheContentLeavesInItsHideOrderWithThePanelWhileTheScrimFadesAtOnce`
- **BRIDGE-MODAL-016** — When it closes while present with `Backdrop` set, the backdrop shall animate its `Blur` back to 0 over `Tokens.Medium`.
  - Tests: `ModalTests.AnAllowedRequestRaisesDismissingWithItsReasonThenCloses`
- **BRIDGE-MODAL-027** — When `Backdrop` is replaced while the modal is open and present, the old backdrop shall animate its `Blur` back to 0 and the new one to 6, both over `Tokens.Medium` with `Tokens.Ease`.
  - Tests: `ModalTests.ABackdropReplacedWhileOpenUnblursAndTheNewOneBlurs`
- **BRIDGE-MODAL-031** — When it closes while the scrim's backdrop blur is above 0, the scrim shall animate its `BackdropBlur` back to 0 over `Tokens.Medium` with `Tokens.Ease`.
  - Tests: `ModalTests.BackdropBlurBlursBehindTheScrimWhileOpenAndUnblursOnClose`
- **BRIDGE-MODAL-032** — When `BackdropBlur` changes while the modal is open, the scrim's backdrop blur shall animate to the new radius over `Tokens.Medium` with `Tokens.Ease`.
  - Tests: `ModalTests.BackdropBlurChangedWhileOpenAnimatesToTheNewRadius`
- **BRIDGE-MODAL-017** — When it closes while present, the modal shall return focus to the element recorded at opening, then raise `Closed`, however it was closed.
  - Tests: `ModalTests.FocusMovesIntoItAndReturnsToTheOpener`, `ModalTests.AnOutsideClickClosesItAndAnInsideClickDoesNot`
- **BRIDGE-MODAL-018** — When the modal reopens before its exits end, the scrim, the panel and every exit inside the content shall play back from where they stand rather than restart, and no entrance shall replay.
  - Tests: `ModalTests.ReopeningMidCloseGrowsBackFromWhereTheCircleStands`, `ModalTests.ReopenedWhileItsContentLeavesEverythingPlaysBack`
- **BRIDGE-MODAL-019** — A tap on the scrim shall ask to dismiss the modal, with the reason `Scrim`, and be marked handled; a tap on the content shall not ask.
  - Tests: `ModalTests.AnOutsideClickClosesItAndAnInsideClickDoesNot`, `ModalTests.AnAllowedRequestRaisesDismissingWithItsReasonThenCloses`
- **BRIDGE-MODAL-020** — While the modal is in a visual tree, open and the most recently opened overlay on its top level that is effectively visible, an Escape key reaching that top level unhandled, or the top level's `BackRequested`, shall ask to dismiss the modal, with the reason `Escape` or `Back`, and be marked handled before the top level's own handlers run.
  - Tests: `ModalTests.AnAllowedRequestRaisesDismissingWithItsReasonThenCloses`, `SheetTests.EscapeClosesTheMostRecentlyOpenedOverlayFirst`, `ModalTests.EscapePassesAHiddenOverlayToTheVisibleOne`
- **BRIDGE-MODAL-021** — When `Scrim` is null, the scrim shall draw nothing and leave a tap there to the host.
  - Tests: `ModalTests.ANullScrimDrawsNothingAndLeavesATapToTheHost`

### Leaving the screen

- **BRIDGE-MODAL-051** — When an open modal stops being present, its `Backdrop` shall unblur at once; when it is present again, or for the first time, the backdrop shall blur at once, and on the dispatcher's next turn focus shall move to the initial focus (BRIDGE-MODAL-011), unless it is already inside. The opener recorded before it left shall be kept; without one, the element focused as it returns shall be recorded.
  - Tests: `ModalTests.AnOpenModalLeavingTheScreenUnblursItsBackdropAndBlursItAgainOnReturn`, `ModalTests.AnOpenModalTakesFocusWhenItIsAttachedOrShownAgain`
- **BRIDGE-MODAL-052** — When it closes while not present, the modal shall move no focus and still raise `Closed`.
  - Tests: `ModalTests.ClosingWhileDetachedMovesNoFocus`

### Refusing a dismissal

- **BRIDGE-MODAL-038** — When a dismissal is asked for while `CanDismiss` is true, the modal shall raise `Dismissing` with its reason, then close unless a handler cancels it.
  - Tests: `ModalTests.AnAllowedRequestRaisesDismissingWithItsReasonThenCloses`
- **BRIDGE-MODAL-039** — When a dismissal is asked for while `CanDismiss` is false, which raises no `Dismissing`, or a handler cancels it, the modal shall stay open, leave the input handled and play `Refusal` on `Content`, or nothing when it is null.
  - Tests: `ModalTests.ARefusedRequestLeavesItOpenWithTheInputHandled`, `ModalTests.RefusalPlaysOnTheContentRestartsOnTheNextRefusalAndReverts`
- **BRIDGE-MODAL-040** — `Refusal` shall play as a one-shot trigger does (BRIDGE-ATTACH-049, -052): restart on each refusal, revert when it completes, play its reduced form under reduced motion, and leave the content at its base values under `ReduceAll`.
  - Tests: `ModalTests.RefusalPlaysOnTheContentRestartsOnTheNextRefusalAndReverts`, `ModalTests.UnderReduceAllRefusalLeavesTheContentAtRest`
- **BRIDGE-MODAL-041** — When the modal closes, or the content leaves the visual tree, while `Refusal` plays, it shall be reverted at once, before any exit starts.
  - Tests: `ModalTests.RefusalEndsAtRestWhenTheModalClosesOrTheContentLeavesWhileItPlays`
- **BRIDGE-MODAL-042** — Closing through `IsOpen` or `Close()` shall neither read `CanDismiss` nor raise `Dismissing`. When a `Dismissing` handler closes the modal that way, the modal shall neither close again nor play `Refusal`, whether or not the handler also cancels.
  - Tests: `ModalTests.ClosingInCodeIgnoresTheRefusal`, `ModalTests.ADismissingHandlerThatClosesItClosesItOnceWithNoRefusal`

### Keyboard focus

- **BRIDGE-MODAL-043** — While the modal is open, Tab and Shift+Tab shall cycle through the content's focusable elements and the content's panel, and stay on the panel when there are none.
  - Tests: `ModalTests.TabCyclesWithinTheContentAndFocusStillReturnsToTheOpener`, `ModalTests.TabStaysInAModalWithNothingToFocus`

### Content exits

- **BRIDGE-MODAL-034** — When it closes while `Presence.ExitOnHide` is true on `Content`, the modal shall play the `Presence.Exit` of everything its panel shows, `Content` included, as one batch (BRIDGE-PRESENCE-072), and keep the panel visible until they and the panel's own exit have ended; then every exit shall be reverted. When it is false, only the scrim and the panel shall exit.
  - Tests: `ModalTests.TheContentLeavesInItsHideOrderWithThePanelWhileTheScrimFadesAtOnce`, `ModalTests.ReducedOrWithoutExitOnHideNoContentExitPlays`
- **BRIDGE-MODAL-035** — The panel's own exit shall be timed against the content's by the `Presence.HideOrder` of `Content` (BRIDGE-PRESENCE-073), while the scrim and both backdrop blurs leave as the close starts whatever it is.
  - Tests: `ModalTests.TheContentLeavesInItsHideOrderWithThePanelWhileTheScrimFadesAtOnce`
- **BRIDGE-MODAL-036** — While the exits play, Escape and `BackRequested` shall pass the modal by, leaving them to play on and raising no second `Closed`.
  - Tests: `ModalTests.EscapeOrBackWhileTheContentLeavesPassesAndLeavesTheCloseAlone`
- **BRIDGE-MODAL-037** — When the modal detaches while content exits play, they shall be reverted at once, and it shall be closed when it attaches again.
  - Tests: `ModalTests.DetachedWhileItsContentLeavesItIsClosedAndAtRest`

### Accessibility

- **BRIDGE-MODAL-053** — The modal's automation peer shall have the role `Window` and the name the app gives through `AutomationProperties.Name`, and none without one.
  - Tests: `ModalTests.ItIsAWindowInTheAutomationTreeOnlyWhileOpen`
- **BRIDGE-MODAL-054** — While the modal is closed, neither it nor its content shall be in the automation tree's control view, and its peer shall have no children: from the moment it starts to close, while its exits still play, until it opens, mid-exit included.
  - Tests: `ModalTests.ItIsAWindowInTheAutomationTreeOnlyWhileOpen`
- **BRIDGE-MODAL-055** — When it opens, the modal and its content shall be in the automation tree before focus moves into it, so a client can walk up from the focused element through the modal to the window.
  - Tests: `ModalTests.FocusLandsInTheAutomationTreeAsItOpens`
- **BRIDGE-MODAL-056** — When it opens or closes and a client has met it, the modal shall tell the client once that the children of its peer's parent changed, and nothing of the parent's as its motion plays; when none has, it shall create no peer.
  - Tests: `ModalTests.AnAutomationClientHearsItEnterAndLeaveTheTreeOnceEach`
- **BRIDGE-MODAL-057** — While the modal is open, the elements behind it shall stay in the automation tree.
  - Tests: `ModalTests.WhatIsBehindItStaysInTheAutomationTree`

### Reduced motion

- **BRIDGE-MODAL-022** — While `ReducedMotion` is set, read at each open and close, the content shall show and hide at once, with no reveal, shrink or fade and no content exits. Under `ReduceAll` alone it shall also hide in the call that closes it (BRIDGE-PRESENCE-087).
  - Tests: `ModalTests.UnderReducedMotionTheContentShowsAndHidesAtOnceAndTheScrimFades`, `ModalTests.ReducedOrWithoutExitOnHideNoContentExitPlays`
- **BRIDGE-MODAL-023** — While `ReducedMotion` is set, the scrim shall still fade in and out through the fade recipes' reduced forms, and both backdrop blurs shall still animate.
  - Tests: `ModalTests.UnderReducedMotionTheContentShowsAndHidesAtOnceAndTheScrimFades`, `ModalTests.UnderReducedMotionBackdropBlurStillAnimates`

### Defaults

- **BRIDGE-MODAL-024** (inherited) — When `IsOpen` is not set, the modal shall be closed.
  - Tests: `ModalTests.ByDefaultItIsClosedWithA32PercentBlackScrim`
- **BRIDGE-MODAL-025** — When a binding to `IsOpen` sets no mode, it shall bind two-way.
  - Tests: `ModalTests.ABindingToIsOpenWithNoModeWritesBackToItsSource`
- **BRIDGE-MODAL-026** — When `Scrim` is not set, the scrim shall be a 32 % black solid brush (`#52000000`).
  - Tests: `ModalTests.ByDefaultItIsClosedWithA32PercentBlackScrim`
- **BRIDGE-MODAL-033** — When `BackdropBlur` is not set, it shall be 0, and opening and closing shall animate no backdrop blur.
  - Tests: `ModalTests.BackdropBlurChangedWhileOpenAnimatesToTheNewRadius`

- **BRIDGE-MODAL-044** — When they are not set, `CanDismiss` shall be true and `Refusal` null.
  - Tests: `ModalTests.AnAllowedRequestRaisesDismissingWithItsReasonThenCloses`, `ModalTests.ARefusedRequestLeavesItOpenWithTheInputHandled`
- **BRIDGE-MODAL-050** — When `Modal.IsInitialFocus` is not set, it shall be false.
  - Tests: `ModalTests.FocusMovesIntoItAndReturnsToTheOpener`

## Invariants

- The scrim and the panel share visibility and hit-testability, both equal to `IsOpen`.
- `Closed` is raised exactly once per transition of `IsOpen` to false.

## Edge cases

- `IsOpen = true` from a binding opens without an origin, unless an `IsOrigin` element's `Click` or `Tapped` in the same dispatcher job left one pending (-029), as when its command sets the bound value.
- With no focused element at opening, closing returns focus nowhere. Nor does it when the opener sat in a popup the modal closed, since the opener has left the tree with it (`ModalTests.AButtonInAFlyoutIsItsOriginAndTheFlyoutClosesWithFocusLeftInside`).
- Closing a popup can run code that closes the modal again; it then stays closed (`ModalTests.APopupWhoseClosingClosesTheModalLeavesItClosed`).
- A popup opened before the bridge was initialized is not closed (BRIDGE-POPOVER, Edge cases).
- Under `HideOrder` `BeforeChildren` the panel has shrunk or faded away before the content's exits start, so they play unseen while the modal stays in the tree.
- A ghost in the modal's layer is clipped with its panel, and closing the modal ends its exit as the panel hides (BRIDGE-PRESENCE-EXIT-058; `ModalTests.ALeavingRowsGhostStandsInTheModalAndEndsWhenItCloses`).
- Avalonia dismisses a flyout, menu or drop-down opened from the content through a layer inside the panel, so a press outside the modal on a sibling drawn after it (`ModalTests.APressOnASiblingDrawnAfterItLeavesADropDownInsideOpen`), or under a clip above it, does not close one, nor does any press once the panel has hidden under an open flyout (ARCHITECTURE §4).
- The modal itself is not focusable; the content's panel is.
- A press on the scrim held while the modal closes asks nothing on its release (`ModalTests.AScrimPressHeldWhileItClosesAsksNothing`).

## Threading and lifetime

- UI thread only. An open modal is tracked on its top level while in a visual tree. While attached it follows its own internal `IsEffectivelyVisibleChanged`, through `[UnsafeAccessor]`. The recorded opener and the element inside that last had focus are held only while open, the latter only until `Content` changes (`ModalTests.AClosedModalDoesNotHoldItsLastFocusedElement`). A popup it is closing holds the modal until it has closed. The pending origin is one static reference, cleared by a dispatcher post at the next job.

## Reduced motion

- Read at each open and close: the content shows and hides at once; no content exits play, and the scrim still fades and the backdrop still blurs (BRIDGE-MODAL-022–023).
- Read at each refusal: `Refusal` plays its reduced form (BRIDGE-MODAL-040).

## Allocation

- Each open and close builds its `Presence` builders and up to two blur animations, and each refusal one animation. Not on the tick path. Each open also copies the record of open popups. Each `IsOrigin` activation posts one dispatcher job to clear the pending origin.

## Provenance

- No upstream counterpart.

## Decisions

- **The newest open overlay wins Escape and back**, among those effectively visible. See BRIDGE-SHEET, also for "Dismissal skips hidden overlays rather than untracking them".
- **A modal is present while attached and effectively visible.** The same notion as BRIDGE-CONNECTED-037. An open modal lets go of its `Backdrop` as it leaves and takes it and the focus again as it returns, and `IsOpen` set in between changes only the state: no blur, no focus and no popup closed. Reason: a `Backdrop` can be anywhere, so it outlives the page the modal is on and stayed blurred with nothing over it; a returning modal left focus behind its scrim, and one closed while away pulled focus to an opener on a page the user had left. The focus move is posted because the content attaches after the modal. Rejected: closing on detach, which writes a bound `IsOpen` because a page was left (the reason a `Sheet` stays open too); animating the blur as it leaves and returns, since what it covered for has already gone.
- **`Sheet` and `Modal` nest one by themselves; a page does not.** The content sits in a `VisualLayerManager` with both layers on, inside the panel. See BRIDGE-SHEET, which also has why the overlay layer has a maximum size.
- **Modal is a control with `Open` methods.** `Modal` exposes `Open(element)`, `Open(point)` and `Close()` over a two-way `IsOpen`. Reason: every page hosts it over a particular view under its own chrome, which a static builder would have to locate and draw above, and the scrim is a sibling of the content, which an attached property could add only by reaching into a parent's children. Rejected: a static `Modal.Open(content, from:)` building an overlay in the window's `OverlayLayer`; an attached `IsOpen` on an overlay control.
- **The origin is an argument to `Open`, or the activating element, held for one dispatcher job.** The reveal origin is passed to each `Open`, not held in a property; an opening without one takes the element with `Modal.IsOrigin` whose `Button.Click` or `Tapped` was raised in the same dispatcher job. Reason: it belongs to one opening. In MVVM the button runs a command and the view model opens the modal, so nothing that knows the button calls `Open`; `Click` is raised before the command executes, so the origin is pending before a bound `IsOpen` flips. Holding it for one job means a later origin-less open, such as a keyboard shortcut, does not grow from a stale button. Rejected: the focused element as origin (a flyout's button has focus in the popup's top level, not the modal's); an `Origin` property on `Modal` (an element binding would not cross a `UserControl` boundary such as Tempo's `SettingsFlyout`).
- **`Open(from)` under another visual root maps through screen coordinates.** `from`'s center goes through `PointToScreen` and the modal's `PointToClient` when `TranslatePoint` finds no common root. Reason: a button in a flyout's popup sits under another root, and screen coordinates are correct for popups on every desktop head (it was Tempo's workaround). A root with no top level still gives no origin.
- **A reopened modal follows its latest input.** `Open` while open replaces the origin the close shrinks into, and a `Backdrop` replaced while open unblurs as the new one blurs. Reason: the latest call or setting is what the caller means now; keeping the first origin shrank the content into an element the caller had moved on from, and a replaced backdrop stayed blurred for good. Rejected: ignoring `Open` while open.
- **`Modal` keeps `Backdrop` and adds `BackdropBlur`.** `BackdropBlur` animates the scrim's own `BackdropBlur` shorthand (BRIDGE-EFFECTS), so it blurs whatever lies behind the scrim, needs no reference to the control behind, and does not re-render that control as an effect layer. Reason: the two blur different things. `Backdrop` blurs one named control wherever it is, even when the modal does not cover it, while `BackdropBlur` blurs only what the scrim covers. Content above the scrim, ghosts in the window's own layer included, stays sharp under both. Rejected: replacing `Backdrop`, which apps that blur a control the modal does not cover still need.
- **The motion is fixed by `Recipes.Tokens`.** The reveal, shrink and fades use the token durations and ease, with no builders exposed. Reason: all three pages that hosted a modal wanted the same circle or none.
- **It measures as its content even while closed.** Reason: opening then never changes an auto-sized host's layout.
- **Closing goes through `Presence`'s held hide.** The modal sets the scrim's and content's `Presence.Enter`/`Exit` at each open and close, then flips their `IsVisible`. Reason: neither takes input once closing starts, and reopening mid-close plays the exits back from where they stand.
- **The content's exits are the panel's held hide.** The panel takes `ExitOnHide` and `HideOrder` from `Content` at each close. Reason: the panel is what hides, and an app can only set properties on its own content. Why content exits are opt-in, play live, hold the surface and take no input is in BRIDGE-PRESENCE's Decisions.
- **Opening closes the light-dismiss popups.** Reason: a popup is drawn in its own window above the modal, and opening a dialog is an action outside the popup, which is what light dismiss means; a deliberately sticky popup stays. Rejected: drawing the modal in a popup of its own, which loses `BackdropBlur` and the circular reveal.
- **A popup's `Close` plays over the opening modal.** Reason: on Windows Desktop, with Tempo's settings popover and its native popup window, the rows and the card were gone 400 ms after the press while the dialog grew from the button under them, which reads as one handing over to the other. Rejected: closing the popup at once, which cuts off motion the app asked for.
- **Only user dismissals can be refused.** Escape, back and a scrim tap ask; `IsOpen = false` and `Close()` always close. Reason: a bound `IsOpen` has already changed by the time the control hears of it, so a veto there would leave the view model and the view disagreeing. Rejected: a cancelable `Closing` for every close.
- **A bindable flag beside the event.** `CanDismiss` refuses without raising `Dismissing`. Reason: most refusals are a state the view model already has, and an event needs code-behind; when the flag is false there is nothing left to decide. Rejected: only the event.
- **The overlay plays the refusal.** `Refusal` plays on the content as a one-shot trigger does, and nothing plays when it is unset. Reason: a refused Escape with no feedback looks broken, and only the control knows that a dismissal was refused. Rejected: a default shake, which nobody asked for.
- **Tab cycles.** The modal's `KeyboardNavigation.TabNavigation` defaults to `Cycle`, with the panel as one of the stops. Reason: focus behind a scrim is invisible to a sighted user and a trap for a screen reader, and a click cannot leave already. Rejected: an opt-in, since no dialog wants the other behavior; `Cycle` on the panel, which Avalonia does not apply to Tab from the panel itself, where focus starts; a panel that is no tab stop, which lets Tab out of content with nothing to focus.
- **The content marks its initial focus with an attached flag.** `Modal.IsInitialFocus` on an element inside the content; a modal without one focuses its panel as before. Reason: the element belongs to the app's content, often behind a `UserControl` boundary that an element binding cannot cross, the reason `Modal.IsOrigin` is a flag too, and a flag reads in place in XAML. Rejected: an `InitialFocus` element property on `Modal`; focusing the first focusable element by default, which changes every modal and can put focus on a destructive button.
- **A modal has the `Window` role.** Reason: Avalonia's peers have no dialog role, and nothing in 12.2 sets UI Automation's `IsDialog`. Rejected: `Pane`, which says nothing of what opened.
- **The automation tree follows `IsOpen`, not the motion.** The peer of a `Modal` or `Sheet` lists its panel by the open state, whatever the panel's visibility. Reason: `Presence` holds the panel visible for the exits, so Avalonia's own filter would still offer content that takes no input. Rejected: only marking the overlay as no control element, since UI Automation then promotes its children.
- **The overlay's parent reports that it entered or left.** Reason: the overlay stays its parent's child and only its own control-element state changes, for which Avalonia has no event. A change reported by the overlay alone names, as it opens, an element the client has not met (seen on Windows with a UI Automation client). This is what Avalonia does when `IsVisible` changes, through its protected `InvalidateChildren`, reached with `[UnsafeAccessor]`. The children are read at once, not when the client asks, because a peer gets its parent only then and the focus event sends the client up from the content. Rejected: a peer that listens to its owner's `PropertyChanged`, which is raised after focus has moved.
- **The focused panel is no element of its own.** With no initial focus marked, focus stands on the content's panel, whose peer is not a control element. Reason: UI Automation then reports the focus on the modal itself, which is what opened. Rejected: showing the panel to automation, an unnamed group between the modal and its content.
- **What is behind a blocking overlay stays in the automation tree.** See BRIDGE-SHEET.
- **A marked element that cannot take focus is skipped.** The next marked element that is focusable, enabled and effectively visible takes focus, or else the panel. Reason: a hidden or disabled field (a "Send" kept disabled until there is text) is a state, not an error. Rejected: throwing, or leaving focus nowhere.

## Non-goals

- No static `Modal.Open(content)` that builds an overlay, and no attached form (see Decisions, "Modal is a control with `Open` methods"); `Modal.IsOrigin` marks an opener, not an overlay.
- The open and close motion are fixed by `Recipes.Tokens`, not exposed as builders (see Decisions, "The motion is fixed by `Recipes.Tokens`").

## Open items

None.
