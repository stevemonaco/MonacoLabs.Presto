---
id: BRIDGE-POPOVER
title: Popover open and close motion
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto.Avalonia/Popover.cs
  - MonacoLabs.Presto.Avalonia/PopoverRun.cs
  - MonacoLabs.Presto.Avalonia/OpenPopups.cs
  - MonacoLabs.Presto.Avalonia/Targets/AnimatedValue.cs
types:
  - Popover
tests:
  - PopoverFlyoutTests
  - PopoverPopupTests
  - PopoverContentExitTests
  - PopoverRecipeTests
  - PopupSpikeTests
  - RecipeMarkupTests
  - PopupsPageTests
upstream: []
depends:
  - BRIDGE-INIT
  - BRIDGE-TARGETS
  - BRIDGE-PRESENCE
  - BRIDGE-PRESENCE-EXIT
  - BRIDGE-RECIPES
  - BRIDGE-MARKUP
  - CORE-BUILDER
  - CORE-ANIMATION
  - CORE-REDUCED
  - CORE-DIAGNOSTICS
---

# Popover open and close motion

## Purpose

`Popover` gives popups Presto motion: an attached `Open` builder plays on the popup's presenter as it opens, and a `Close` builder plays on it before it closes. It works on flyouts (`PopupFlyoutBase`), `ContextMenu`, `Popup` and `ToolTip`, each closing by the mechanism its Avalonia type allows: flyouts and context menus by canceling the first `Closing` and replaying the close, a `Popup` by an `IsOpen` hold, and a tooltip (or a popup closed past its hold) at once with `Close` played on a ghost (BRIDGE-PRESENCE-EXIT). `Presence.ExitOnHide` on the presenter or its content's root makes the content leave first, timed against `Close` by `Presence.HideOrder`, and `Presence.EnterOnShow` there replays its entrances on every open (BRIDGE-PRESENCE). The placement-aware `Recipes.PopoverIn`/`PopoverOut` and `{presto:Popover}` are BRIDGE-RECIPES and BRIDGE-MARKUP.

## Requirements

### Owners and presenters

- **BRIDGE-POPOVER-001** — `Popover` shall play on the presenter of its owner: a flyout's `Popup.Child` (`FlyoutPresenter`, `MenuFlyoutPresenter`), the `ContextMenu` itself, a `Popup`'s child, the `ToolTip` itself.
  - Tests: `PopoverFlyoutTests.OpenRendersItsStartValuesOnTheFirstFrame`, `PopoverPopupTests.PopupOpenRendersItsStartValuesOnTheFirstFrame`, `PopoverPopupTests.AToolTipOpensFromItsStartValuesAndClosesAtOnceWhileCloseFadesItsGhost`
- **BRIDGE-POPOVER-002** — Each builder shall be read from the owner first and the presenter second, so a style reaches a flyout through its presenter (narrowed by a class from `FlyoutPresenterClasses`) and a value on the flyout wins.
  - Tests: `PopoverFlyoutTests.AStyleNarrowedByAPresenterClassSetsTheBuildersAndAValueOnTheFlyoutWins`, `PopupSpikeTests.FlyoutBaseIsNotStyleableSoStylesReachFlyoutsThroughTheirPresenters`
- **BRIDGE-POPOVER-003** — A `Popup` shall play when the `Popup` itself carries `Open` or `Close` (set directly or through a `/template/` style such as `ComboBox /template/ Popup#PART_Popup`) or, by the presenter fallback (BRIDGE-POPOVER-002), its child does, or when `ExitOnHide` or `EnterOnShow` is found on its child or the root of its child's content; the `Popup` hosting a flyout's or context menu's presenter (a `FlyoutPresenter`, `MenuFlyoutPresenter` or `ContextMenu` child) shall leave the presenter's builders to that owner.
  - Tests: `PopoverPopupTests.TheHoldKeepsThePopupDrawnUntilCloseEndsThenClosesIt`, `PopoverPopupTests.BuildersOnAPlainPopupsChildOpenAndHoldItAsOnThePopup`, `PopoverContentExitTests.ThePopupStaysOpenWhileItsContentLeavesFromTheLastRowAndOpensCleanAgain`
- **BRIDGE-POPOVER-004** — When a popup opens and neither builder is found on its owner or presenter, nor `ExitOnHide` or `EnterOnShow` on its presenter or the root of its content, `Popover` shall not handle it: it opens and closes as Avalonia does and its presenter's transitions are left alone.
  - Tests: `PopoverFlyoutTests.OnlyAnOwnerWithPopoverIsHandledAndHasItsPresentersOpacityTransitionLifted`, `PopoverPopupTests.WithoutPopoverAPopupClosesAtOnce`
- **BRIDGE-POPOVER-005** (inherited) — A `Popup` whose child is not in the visual tree when `IsOpen` turns true shall get no run.
  - Tests: `PopoverPopupTests.APopupWhoseChildIsNotInTheTreeGetsNoRun`
- **BRIDGE-POPOVER-006** (inherited) — While `Design.IsDesignMode` is true, no run shall start.
  - Tests: `PopoverPopupTests.NoRunStartsInDesignMode`

### Open

- **BRIDGE-POPOVER-007** — When a handled popup opens, `Open` shall play on the presenter with its start values applied in the same turn, so the presenter never draws at rest first.
  - Tests: `PopoverFlyoutTests.OpenRendersItsStartValuesOnTheFirstFrame`, `PopoverPopupTests.PopupOpenRendersItsStartValuesOnTheFirstFrame`, `PopupsPageTests.AFlyoutOpensFromItsStartValuesAndStaysUntilItsCloseHasPlayed`
- **BRIDGE-POPOVER-008** — While a handled popup is open, its presenter's `Opacity` transitions shall be lifted (`Transitions` set at `Animation` priority to the list without them), and the lift shall be disposed when the popup closes.
  - Tests: `PopoverFlyoutTests.OnlyAnOwnerWithPopoverIsHandledAndHasItsPresentersOpacityTransitionLifted`, `PopoverPopupTests.AToolTipOpensFromItsStartValuesAndClosesAtOnceWhileCloseFadesItsGhost`
- **BRIDGE-POPOVER-009** (inherited) — Popover animations shall use `WhenDetached.Continue` and carry the diagnostics origin `"Popover"`.
  - Tests: `PopoverFlyoutTests.PopoverAnimationsContinueWhenDetachedAndCarryThePopoverOrigin`

### Flyouts and context menus

- **BRIDGE-POPOVER-010** — When a flyout or context menu with `Close` or `ExitOnHide` raises its first `Closing` (light dismiss, Escape, `Hide()`, `ContextMenu.Close()`), `Popover` shall cancel it, play `Close` on the live presenter and the content's exits (BRIDGE-POPOVER-034), and when all have ended close the popup through `Popup.Close()`, letting that `Closing` through.
  - Tests: `PopoverFlyoutTests.ClosePlaysOnTheLivePresenterAndThenCloses`, `PopoverContentExitTests.ThePopupStaysOpenWhileItsContentLeavesFromTheLastRowAndOpensCleanAgain`, `PopupsPageTests.AFlyoutOpensFromItsStartValuesAndStaysUntilItsCloseHasPlayed`
- **BRIDGE-POPOVER-011** — When a close is asked for again while `Close` or the content's exits play, `Popover` shall cancel it again and let them keep playing.
  - Tests: `PopoverFlyoutTests.ClosePlaysOnTheLivePresenterAndThenCloses`, `PopoverContentExitTests.ThePopupStaysOpenWhileItsContentLeavesFromTheLastRowAndOpensCleanAgain`
- **BRIDGE-POPOVER-012** (inherited) — A `Closing` another handler has already canceled shall be left alone.
  - Tests: `PopoverFlyoutTests.AClosingAnotherHandlerCanceledIsLeftAlone`
- **BRIDGE-POPOVER-013** — When the placement target is no longer under a top level, the popup shall close at once whatever `Closing` says, and the presenter's values and every content exit shall revert.
  - Tests: `PopoverFlyoutTests.AnAnchorDetachingClosesAtOnceAndRevertsTheClose`, `PopoverContentExitTests.AnAnchorLeavingMidCloseClosesAtOnce`, `PopupSpikeTests.AnOwnerDetachingClosesWhateverClosingSays`
- **BRIDGE-POPOVER-032** — When the presenter is no longer in a visual tree as the first `Closing` is raised, as a native popup's is when Windows destroys it before its owner window, the popup shall close at once with no `Close` and no content exits.
  - Tests: `SheetPresentationTests.ClosingTheWindowOverAnOpenFlyoutWithAnAnchoredPopoverCloseDoesNotThrow`
- **BRIDGE-POPOVER-014** — When a context menu is requested again (`Opening`) while `Close` or the content's exits play, `Popover` shall play them all back from where they stand (`Reverse`) and write `Popup.IsOpen` true again under the canceled close, so a later close plays again.
  - Tests: `PopoverFlyoutTests.AContextMenuRequestedAgainMidClosePlaysBackFromWhereItStands`, `PopoverContentExitTests.ReopenedMidCloseEveryExitPlaysBackTogether`
- **BRIDGE-POPOVER-015** — When `ShowAt` is called on a flyout's current target while `Close` or the content's exits play, they shall finish and the flyout close; on another target, the run shall end at once, every content exit reverted, and `Open` replay from its start values.
  - Tests: `PopoverFlyoutTests.AShowAtMidCloseOnTheSameTargetLetsCloseFinishAndOnAnotherReplaysOpen`, `PopoverContentExitTests.ShownAtAnotherTargetMidCloseTheContentIsBackAtRest`
- **BRIDGE-POPOVER-016** (inherited) — When a popup's run ends (it closed), `Popover` shall revert the presenter's `Open` and `Close` animations, leaving it at its base values.
  - Tests: `PopoverFlyoutTests.ClosePlaysOnTheLivePresenterAndThenCloses`

### Popup

- **BRIDGE-POPOVER-017** — When a `Popup` opens with `Close` or `ExitOnHide` set, `Popover` shall hold `IsOpen` true at `Animation` priority until its close ends.
  - Tests: `PopoverPopupTests.TheHoldKeepsThePopupDrawnUntilCloseEndsThenClosesIt`, `PopoverContentExitTests.ThePopupStaysOpenWhileItsContentLeavesFromTheLastRowAndOpensCleanAgain`
- **BRIDGE-POPOVER-018** — While held, the base `IsOpen` shall be polled every 30 ms by a dispatcher timer, not an engine timer, so an open popup lets the engine idle.
  - Tests: `PopoverPopupTests.AnOpenHeldPopupLetsTheEngineIdleAndAWriteUnderTheHoldStillStartsClose`
- **BRIDGE-POPOVER-019** — When the base `IsOpen` turns false (a local write or a binding, such as the `ComboBox`'s `IsDropDownOpen`), `Close` shall play on the child and the content's exits inside it (BRIDGE-POPOVER-034), and when all have ended the hold shall be released, closing the popup.
  - Tests: `PopoverPopupTests.TheHoldKeepsThePopupDrawnUntilCloseEndsThenClosesIt`, `PopoverContentExitTests.ThePopupStaysOpenWhileItsContentLeavesFromTheLastRowAndOpensCleanAgain`, `PopoverPopupTests.ABoundIsOpenFollowsEveryCloseAndReopensFromTheViewModel`
- **BRIDGE-POPOVER-020** — When the base `IsOpen` turns true again while `Close` or the content's exits play, they shall all play back from where they stand and the popup stay open.
  - Tests: `PopoverPopupTests.ReopenedMidClosePlaysBackFromWhereItStands`, `PopoverContentExitTests.ReopenedMidCloseEveryExitPlaysBackTogether`
- **BRIDGE-POPOVER-021** — A `ClearValue(IsOpen)` under the hold shall be lost (the base still reads true), so a held popup is closed by writing false.
  - Tests: `PopupSpikeTests.AClearValueUnderAStandingHoldIsLostSoReleasingLeavesThePopupOpen`
- **BRIDGE-POPOVER-022** — When light dismiss closes a held popup past `IsOpen`, it shall close at once and `Close` shall play on a ghost of the child at the position recorded while open, mirrored if the child was drawn mirrored, as in -024; the base `IsOpen` shall then read false, so a two-way binding follows. The content shall leave with the ghost, or with the popup when there is no `Close`, playing no exit of its own.
  - Tests: `PopoverPopupTests.LightDismissClosesAtOnceAndPlaysCloseOnAGhost`, `PopoverPopupTests.ALightDismissedPopupsGhostStandsOnItAndMovesItsWayUnderEitherFlowDirection`, `PopoverContentExitTests.ALightDismissedPopupTakesItsContentWithTheGhost`, `PopoverPopupTests.ABoundIsOpenFollowsEveryCloseAndReopensFromTheViewModel`
- **BRIDGE-POPOVER-023** — When a held popup detaches mid-close, the hold shall be released and the popup close at once, with no ghost and every content exit reverted.
  - Tests: `PopoverPopupTests.APopupDetachingMidCloseReleasesTheHoldAtOnce`, `PopoverContentExitTests.AnAnchorLeavingMidCloseClosesAtOnce`

### ToolTip

- **BRIDGE-POPOVER-024** — When a `ToolTip` with `Close` closes, it shall close at once, and `Close` shall play on a ghost snapshotted with `Opacity` held at 1, placed at the window position recorded through the screen while it was open, in its anchor window's overlay, and mirrored if the tooltip was drawn mirrored, so `X` runs the way it would have moved the tooltip. `ExitOnHide` shall play nothing in a tooltip, with or without `Close`.
  - Tests: `PopoverPopupTests.AToolTipOpensFromItsStartValuesAndClosesAtOnceWhileCloseFadesItsGhost`, `PopoverContentExitTests.AToolTipTakesItsContentWithTheGhost`, `PopoverPopupTests.AToolTipsGhostStandsOnItAndMovesItsWayUnderEitherFlowDirection`, `PopoverPopupTests.AToolTipsGhostKeepsTheAlignmentOfItsTextInARightToLeftWindow`
- **BRIDGE-POPOVER-025** — When the popup has left the logical tree (its anchor left), the window has no overlay layer, or no position was recorded, a ghosting close shall close with no ghost.
  - Tests: `PopoverPopupTests.AToolTipWhoseAnchorLeavesClosesWithoutAGhost`

### The content of a popup

- **BRIDGE-POPOVER-034** — When a popup that can be held closes and `Presence.ExitOnHide` is true on its presenter or, else, on the root of its content (the child of a `ContentControl` or `Decorator` presenter), `Popover` shall play the `Presence.Exit` of everything the presenter shows, that root included, on the live elements as one batch in visual-tree order (BRIDGE-PRESENCE-072), and keep the popup open until they and `Close`, where it is set, have ended.
  - Tests: `PopoverContentExitTests.ThePopupStaysOpenWhileItsContentLeavesFromTheLastRowAndOpensCleanAgain`, `PopoverContentExitTests.TheRootOfATemplateIsReadOnTheFirstOpen`
- **BRIDGE-POPOVER-035** — `Close` shall be timed against the content's exits as the host's own exit is (BRIDGE-PRESENCE-073), by the `HideOrder` of the element `ExitOnHide` was found on.
  - Tests: `PopoverContentExitTests.TheHideOrderTimesCloseAgainstTheContent`
- **BRIDGE-POPOVER-036** — When nothing inside has an exit to play and there is no `Close`, or the last element still leaving is removed, the popup shall close at once.
  - Tests: `PopoverContentExitTests.ReducedOrWithNothingToPlayThePopupClosesAtOnce`, `PopoverContentExitTests.RemovingTheLastLeavingRowClosesThePopup`
- **BRIDGE-POPOVER-037** — The content's exits shall play on the UI thread, as `Close` does, whatever `PrestoAvalonia.Thread` the content inherits.
  - Tests: `PopoverContentExitTests.TheContentLeavesOnTheUIThreadWhateverItInherits`
- **BRIDGE-POPOVER-038** — When the popup has closed, however it closed, or has been reopened and everything has played back, every content exit shall be reverted, and no element under a presenter whose `ExitOnHide` is found shall leave a ghost of its own as the popup takes it out of the tree.
  - Tests: `PopoverContentExitTests.ThePopupStaysOpenWhileItsContentLeavesFromTheLastRowAndOpensCleanAgain`, `PopoverContentExitTests.ReopenedMidCloseEveryExitPlaysBackTogether`, `PopoverContentExitTests.AnAnchorLeavingMidCloseClosesAtOnce`, `PopoverContentExitTests.ALightDismissedPopupTakesItsContentWithTheGhost`
- **BRIDGE-POPOVER-039** — When a popup opens and `Presence.EnterOnShow` is true on its presenter or the root of its content, `Popover` shall replay `Enter ?? Arrive` of everything the presenter shows, that root included, as one batch in visual-tree order before the first frame (BRIDGE-PRESENCE-045), each element playing once, on every open; a close reopened midway shall replay none.
  - Tests: `PopoverContentExitTests.EnterOnShowReplaysTheContentsEntrancesOnEveryOpen`, `PopoverContentExitTests.ReopenedMidCloseEveryExitPlaysBackTogether`

### Open popups

- **BRIDGE-POPOVER-040** — `Popover`'s class handlers shall record every flyout, context menu and other popup from its open to its close, with or without builders, so those open on a top level can be found, without keeping one alive.
  - Tests: `PopoverFlyoutTests.AnOpenPopupIsRecordedOnceUntilItClosesOrIsDropped`, `ModalTests.OpeningItLeavesStickyPopupsToolTipsAndOtherWindowsAlone`
- **BRIDGE-POPOVER-041** — When a `Modal` closes a popup (BRIDGE-MODAL-045), it shall close as its own close does, playing `Close` and the content's exits, and shall open again from the control or binding that drives its `IsOpen`.
  - Tests: `ModalTests.OpeningItClosesALightDismissPopupThatCanOpenAgain`

### The thread of a ghost

- **BRIDGE-POPOVER-033** — The ghost a tooltip or a popup closed past its hold leaves shall play `Close` on the UI thread, whatever `PrestoAvalonia.Thread` its presenter inherits.
  - Tests: `PopoverPopupTests.AToolTipsGhostPlaysOnTheUIThreadWhateverItsThread`

### Reduced motion

- **BRIDGE-POPOVER-026** — When `PrestoDefaults.ReducedMotion` is true as the popup closes, it shall close at once with no `Close`, no content exits and no ghost.
  - Tests: `PopoverFlyoutTests.UnderReducedMotionCloseIsInstant`, `PopoverContentExitTests.ReducedOrWithNothingToPlayThePopupClosesAtOnce`
- **BRIDGE-POPOVER-027** — Under reduced motion `Open` shall play the builder's reduced form.
  - Tests: `PopoverFlyoutTests.OpenRendersItsStartValuesOnTheFirstFrame`, `PopoverPopupTests.PopupOpenRendersItsStartValuesOnTheFirstFrame`
- **BRIDGE-POPOVER-028** — When `Close` and the content's exits complete on their first frame, as all do under `ReduceAll`, the popup shall close at once.
  - Tests: `PopoverContentExitTests.ReducedOrWithNothingToPlayThePopupClosesAtOnce`, `PopoverFlyoutTests.UnderReduceAllCloseIsInstantAndOpenPlaysOnlyTheReducedFade`, `PopoverPopupTests.UnderReduceAllCloseIsInstantAndOpenPlaysOnlyTheReducedFade`

### Recipes

- **BRIDGE-POPOVER-029** — `Recipes.PopoverIn`/`PopoverOut` set as `Open`/`Close` shall slide the presenter from and back into the edge facing its anchor (BRIDGE-RECIPES), and `{presto:Popover}` shall provide the entrance on `Open` and the exit on `Close` (BRIDGE-MARKUP).
  - Tests: `PopoverRecipeTests.ThePresenterSlidesFromAndBackIntoTheEdgeFacingItsAnchor`, `RecipeMarkupTests.PopoverIsAnEntranceOnOpenAndAnExitOnClose`

### Defaults

- **BRIDGE-POPOVER-030** (inherited) — When `Open` is not set on a handled popup's owner or presenter, the popup shall open with no Popover motion.
  - Tests: `PopoverPopupTests.WithoutOpenAHandledPopupOpensWithNoMotion`
- **BRIDGE-POPOVER-031** (inherited) — When neither `Close` nor `ExitOnHide` is set on a handled popup, the popup shall close at once, as Avalonia closes it.
  - Tests: `PopoverFlyoutTests.OnlyAnOwnerWithPopoverIsHandledAndHasItsPresentersOpacityTransitionLifted`

## Invariants

- An owner has at most one run, from its open to its close; a run never outlives the popup's open.
- After a run ends, the presenter has no Popover animation, its content no exit, no lifted `Transitions` value and the popup no `IsOpen` hold.

## Edge cases

- A flyout cannot be reopened mid-close on the same target: Avalonia's `ShowAt` returns early while open and `Hide()` raises a `Closing`, so both read as a repeated close.
- A flyout owned by a `Sheet`'s anchored presentation is handled like any flyout; the sheet moves its content out, or shows the flyout again, only after `Closed` (BRIDGE-SHEET-042, BRIDGE-SHEET-043).
- Only the Fluent `ToolTip` animates its own open with an `Opacity` transition; its fade comes back once the tooltip has closed (`PopupSpikeTests.OnlyTheFluentToolTipAnimatesItsOwnOpenWithAnOpacityTransition`).
- `ExitOnHide` and `Close` are read as the close starts, but a `Popup` takes its hold as it opens, so one set while it is open comes into effect at the next open.
- A templated root (`Flyout.ContentTemplate`) is built as the flyout opens, before its first layout pass, to read the two properties from it.
- A menu's presenter has no single content root, so its properties are set on the `ContextMenu`, or on a `MenuFlyoutPresenter` through a style.
- Recording starts with `PrestoAvalonia.EnsureInitialized` or the first use of `Popover` or `Presence`, so a popup opened before either, in an app that never calls `UsePresto()`, is not recorded.
- The polling timer is internal and replaceable for tests (`PopoverRun.StartPolling`).

## Threading and lifetime

- UI thread only. The run lives in a private attached property on the owner and is released when the popup closes; it unsubscribes every event it took. The dispatcher poll stops with the run.
- The record of open popups is one static list of weak references, read by top level when a `Modal` opens. An entry goes when its popup closes; one whose popup was collected while open goes at the next open or close of any popup.

## Reduced motion

- Read as the popup closes (BRIDGE-POPOVER-026), which skips the content's exits too; `Open` and the content's entrances resolve their reduced forms; recipes reduce to a `Short` fade.

## Allocation

- Not on the tick path. Each open of any popup allocates its entry in the record. Each open allocates its run, params and animation; the 30 ms poll reads one base value.

## Provenance

- No upstream counterpart.

## Decisions

- **Attached `Open`/`Close` builders, styled through presenters.** A static `Popover` attaches the builders to flyouts, `ContextMenu`, `Popup` and `ToolTip`; motion plays on the presenter with start values applied in the opening turn, a value on the owner wins over a presenter style, and only the owner plays them. Reason: `FlyoutBase` is not a `StyledElement`, so styles reach flyouts through their presenters; presenters are reused across opens while hosts are not; and `Presence` on popup content fires at a template-dependent moment and never on the presenter.
- **Flyouts and context menus close by cancel-and-replay.** The first `Closing` is canceled, `Close` plays on the live presenter, then `Popup.Close()` lets the second through; a detached placement target or presenter closes at once. Reason: a detached presenter has no screen position, so `Close` could not find its edge; also, after Escape or a canceled `ContextMenu.Close()`, `IsOpen` is already false, so `Hide()` or `Close()` would write nothing.
- **A `Popup` is held open by an `IsOpen` hold polled on a dispatcher timer.** The hold is pushed at `Animation` priority as the popup opens and the base value read every 30 ms, so the popup is closed by writing false. Reason: a hold taken in `IsOpen`'s change notification comes too late (class handlers have already closed the popup), writes under a hold raise nothing, so the base must be polled, and a dispatcher timer lets the engine idle. Rejected: an engine timer for the poll.
- **Popups that cannot be held close at once and play `Close` on a ghost.** A `ToolTip` and a light-dismissed held `Popup` are snapshotted (with `Opacity` held at 1) at their recorded position in the anchor window's overlay. Reason: `ToolTipClosing` cannot cancel, `ToolTipService` clears `IsOpen`, and light dismiss calls the popup's close directly, past any hold; earlier, light dismiss closed with no motion, replaced so it closes like a tooltip. Whether the child was drawn mirrored is read from the popup, whose `FlowDirection` its host inherits, since the ghost hangs on the window, which is never mirrored itself.
- **`Popover` does not take `PrestoAvalonia.Thread`.** `Open`, `Close` and the ghost play on the UI thread. Reason: a presenter often sits in a native popup with its own lifetime, so it waits until `Presence` exits on the compositor have settled, when it can adopt the same end callback. The content's exits follow `Close`, so one close does not end on two clocks.
- **The setting is read from the surface's content.** `ExitOnHide` with `HideOrder`, and `EnterOnShow`, are looked for on the presenter and then on the root of its content. Reason: a flyout's presenter belongs to its theme, so an app sets properties on its own content.
- **The presenter is the host, wherever the setting is found.** The batch covers everything the presenter shows, so a content root that carries `ExitOnHide` and an `Exit` of its own plays both, and the host's own exit is always `Close`. Reason: the surface is what closes, and its root is content like the rest.
- **`EnterOnShow` on a popup plays on every open, the first included.** Reason: the content attaches with its popup and classifies as `Initial`, so `Enter` alone never played, and a menu that folds away each time should also unfold each time.
- **Content that its popup waits for leaves no ghost.** Where the popup cannot wait (a tooltip, light dismiss past the hold, reduced motion, a leaving anchor), a lone content root would otherwise count as a departure of its own (BRIDGE-PRESENCE-EXIT-002) and leave a ghost beside the popup's. Reason: `ExitOnHide` says the content leaves with its surface.
- **`Close` and the content's exits are one `HideBatch`.** A `Close` alone plays through it too. Reason: reopening, repeated closes and the revert then have one path.
- **Only a `ContextMenu` plays `Close` back when reopened mid-close.** On a flyout, `ShowAt` on the same target or `Hide()` mid-close counts as a repeated close, and `ShowAt` on another target ends the run and replays `Open`. Reason: `ShowAt` returns early while the flyout is open, and only `ContextMenu` raises `Opening` again.
- **A plain `Popup`'s child is its presenter, builders included.** Builders set only on the child start a run, held open as on the `Popup`; a `FlyoutPresenter`, `MenuFlyoutPresenter` or `ContextMenu` child belongs to its flyout or menu, which plays them. Reason: the presenter fallback promised it, while a run started only from the `Popup`, so builders on a plain popup's child did nothing; the presenter types tell another owner's popup apart without tracking which popups flyouts and menus create.
- **Presto records the open popups itself.** The class handlers that play the builders also record each owner, and the top level is looked up when the record is read. Reason: a `Modal` closes a popup through its owner, a flyout through `Hide()` and a context menu through `Close()`, while Avalonia's `TopLevel.OpenedPopups` lists only the `Popup` inside each, which does not lead back to its flyout; a popup can also turn `IsOpen` true before it has a top level.
- **A held popup closed by Presto clears the value it wrote.** `IsOpen` is written false under the hold, so `Close` plays, and cleared one dispatcher job after the popup has closed. Reason: a local value left there shadows a template binding, so a `ComboBox` would never open its drop-down again, and clearing it before the binding has written the close back reopens the popup. Rejected: writing `IsOpen` false on a popup with no hold, which shadows the binding too; `Popup.Close()` keeps it.
- **Presenter `Opacity` transitions are lifted while open.** Reason: the Fluent `ToolTip`'s own opacity transition would fight the builder.
- **Reduced popups close at once.** Read at close, with no `Close` and no ghost; `Open` plays the builder's reduced form, and a `Close` that completes on its first frame closes at once. Reason: not recorded beyond the reduced-motion rule (BRIDGE-REDUCED).
- **Shown again mid-exit plays the exit back.** See BRIDGE-PRESENCE.
- **`PopoverIn` predicts the facing edge from the placement.** See BRIDGE-RECIPES.
- **A bindable flyout `IsOpen` is not Presto's job.** Opening and closing a flyout from a view model is an MVVM gap in Avalonia (`FlyoutBase.IsOpen` is read-only and `ShowAttachedFlyout` is a method), not a motion one, and Presto ships no MVVM helpers. Reason: Popover's motion already plays for any opener, since `ShowAt` or `ShowAttachedFlyout` plays `Open` and any `Hide()` plays `Close` (BRIDGE-POPOVER-010), so an app or community `IsOpen` behavior gets the motion unchanged; for a state held while open, `Button.Flyout` sets `:flyout-open`, which `Motion` already takes as a condition. Rejected: a `Popover.IsOpen` attached property, which would own anchor and placement policy that Avalonia leaves to the app.

## Non-goals

- Reopening a flyout mid-close with `Close` played back.
- Holding a `ToolTip` open: Avalonia's tooltip service cannot be held, so it ghosts.
- Predicting `Pointer` placements in the recipes (BRIDGE-RECIPES).
- A bindable `IsOpen` for flyouts (see A bindable flyout `IsOpen` is not Presto's job).

## Open items

None.
