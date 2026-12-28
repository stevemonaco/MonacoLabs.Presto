---
id: BRIDGE-SHEET
title: Sheet and drawer
package: MonacoLabs.Presto.Avalonia.Controls
namespaces:
  - MonacoLabs.Presto.Controls
sources:
  - MonacoLabs.Presto.Avalonia.Controls/Controls/Sheet.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/SheetDetents.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/SheetPresentation.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/Drawer.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/OverlayPeer.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/Dismissal.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/DismissReason.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/DismissingEventArgs.cs
types:
  - Sheet
  - SheetDetents
  - SheetPresentation
  - Drawer
  - DismissReason
  - DismissingEventArgs
tests:
  - SheetTests
  - SheetPresentationTests
  - DrawerTests
  - GesturesPageTests
upstream: []
depends:
  - CORE-ANIMATABLE
  - CORE-INERTIA
  - CORE-MOTIONVALUE
  - CORE-REDUCED
  - BRIDGE-FOLLOW
  - BRIDGE-PRESENCE
  - BRIDGE-PRESENCE-EXIT
  - BRIDGE-POPOVER
  - BRIDGE-TOKENS
  - BRIDGE-RECIPES
  - BRIDGE-GESTURES
  - BRIDGE-ATTACH
---

# Sheet and drawer

## Purpose

`Sheet` is a control that slides its content out from an edge of its host over a scrim and rests on a list of detents. A drag moves it, and a release coasts through inertia to the detent nearest where the fling would carry it. While closed, a strip `EdgeSwipe` DIPs deep along its edge opens it on a swipe in; `Drawer` is the preset with a 20-DIP strip and the `Left` edge, and a style can turn either into the other. Both fill their host (a page's panel or the window's `OverlayLayer`); their drag is their own pointer handling, not a `Draggable`, so an inner `ScrollViewer` can keep a touch scroll. With `Presentation` set to `Anchored`, the same sheet opens its content in an Avalonia `Flyout` at its `Anchor` instead, so one sheet with one `IsOpen` and one `Content` can be a side drawer, a bottom sheet or a popover across an app's breakpoints, switched by a style. `Presence.ExitOnHide` on the content makes what is inside it leave before either form closes. `CanDismiss` and the cancelable `Dismissing` let the app refuse the user's dismissals, as on a `Modal` (BRIDGE-MODAL), which plays `Refusal` on the content.

## Requirements

### Detents and layout

- **BRIDGE-SHEET-001** — `SheetDetents.Parse` shall read comma- or space-separated `GridLength`s, turning a plain number up to 1 into a star length of that fraction and keeping larger numbers as DIPs, `n*` as stars and `Auto` as auto.
  - Tests: `SheetTests.ADragReleasedBetweenDetentsSettlesOnTheNearest`, `DrawerTests.AnEdgeSwipeOpensIt`
- **BRIDGE-SHEET-002** — The sheet shall resolve each detent to an extent along its axis: a star length as that fraction of the host's extent, a pixel length as DIPs, `Auto` as the content's desired extent, each clamped to `[0, host extent]` and at least the one before it; no detents resolve as one detent at 0.
  - Tests: `SheetTests.DetentsNeverResolveBelowTheOneBefore`, `SheetTests.OpeningShowsTheContentAndPlaysTheEntrancesInside`, `GesturesPageTests.TappingTheHandleStepsTheCurtainToHalfThenFullWithTheContentLinked`
- **BRIDGE-SHEET-003** (inherited) — The sheet shall measure its content even while it is hidden, and take the available size, or the content's size in an infinite dimension.
  - Tests: `SheetTests.ItFillsTheOverlayLayer`
- **BRIDGE-SHEET-004** — The sheet shall arrange its scrim over its whole bounds and its content panel just past its `Edge`, as deep as the last detent, so the panel's translate along the axis is its extent.
  - Tests: `SheetTests.ItFillsTheOverlayLayer`, `DrawerTests.AnEdgeSwipeOpensIt`
- **BRIDGE-SHEET-005** (inherited) — When the resolved detents change (host resized, `Detents`, `Edge` or content extent changed) and no drag is in progress, the sheet shall land on `DetentIndex`'s detent at once.
  - Tests: `GesturesPageTests.TappingTheHandleStepsTheCurtainToHalfThenFullWithTheContentLinked`, `SheetTests.AnOpenSheetWhoseDetentsShrinkLandsOpenOnTheCoercedDetentAtOnce`
- **BRIDGE-SHEET-006** — When `Edge` changes, the sheet shall revert its animatable, rebuild it on the new axis and land on `DetentIndex`'s detent at once, keeping `IsOpen` and playing no entrances; a drag in progress shall be dropped.
  - Tests: `SheetTests.AnOpenSheetFlippedToTheBottomByAStyleStaysOpenOnItsNewEdgeWithoutReplayingEntrances`, `SheetTests.ChangingTheEdgeOrDetentsMidDragDropsTheDragAndALaterDragWorks`
- **BRIDGE-SHEET-007** — `Position` shall read the panel's extent out from its edge in DIPs, set from the panel's render in the same frame.
  - Tests: `SheetTests.TheScrimOpacityTracksThePosition`, `GesturesPageTests.PullingTheCurtainHalfwaySinksShrinksAndDimsTheContentWithIt`
- **BRIDGE-SHEET-039** — The sheet shall carry exactly one of the pseudo-classes `:left`, `:top`, `:right`, `:bottom`, matching `Edge`.
  - Tests: `SheetTests.TheEdgePseudoClassFollowsTheEdge`, `SheetTests.AStyleOnTheBottomEdgeReachesTheContent`

- **BRIDGE-SHEET-068** — The sheet shall host its content under a `VisualLayerManager` with an adorner and an overlay layer, inside the panel that slides, so a ghost, shard or glyph morph in the content is drawn in the sheet and moves with it; particle recipes keep the window's overlay (BRIDGE-PARTICLES-017), and in anchored presentation the content uses the flyout's layers.
  - Tests: `SheetTests.ALeavingRowsGhostStandsInTheSheetAndFollowsItsDrag`, `SheetTests.AMorphStartedDuringTheSlideInStaysOnItsBlockOnEveryFrame`, `SheetTests.TheEntrancesInsidePlayTheSameOnASecondOpenAfterAGhost`
- **BRIDGE-SHEET-069** — When the sheet is measured with an infinite dimension, its content's layers shall not break the layout, whatever they hold.
  - Tests: `SheetTests.AGhostInASheetMeasuredWithInfiniteSpaceDoesNotBreakTheLayout`

### Open state

- **BRIDGE-SHEET-008** — When `DetentIndex` changes, the sheet shall set `IsOpen` to `DetentIndex > 0` and, unless the change came from a release, coast to that detent.
  - Tests: `SheetTests.AnInnerScrollerHandsTheDragOffAtItsTopAndScrollsOtherwise`, `GesturesPageTests.TappingTheHandleStepsTheCurtainToHalfThenFullWithTheContentLinked`
- **BRIDGE-SHEET-009** — When `IsOpen` is set true on a sheet at detent 0, the sheet shall go to detent 1; when set false on an open sheet, to detent 0.
  - Tests: `SheetTests.OpeningShowsTheContentAndPlaysTheEntrancesInside`, `SheetTests.AnAllowedRequestRaisesDismissingWithItsReasonThenCloses`
- **BRIDGE-SHEET-010** — `DetentIndex` shall be coerced into the declared `Detents` (`[0, Count - 1]`, 0 when there are none), not the arranged stops, and coerced again from the value last set when `Detents` changes.
  - Tests: `SheetTests.TheDetentIndexIsCoercedIntoTheDeclaredDetents`
- **BRIDGE-SHEET-040** — When `Detents` changes while the sheet is open, it shall stay open on the coerced `DetentIndex` and land on its detent at once; a drag in progress shall be dropped.
  - Tests: `SheetTests.AnOpenSheetWhoseDetentsShrinkLandsOpenOnTheCoercedDetentAtOnce`, `SheetTests.ChangingTheEdgeOrDetentsMidDragDropsTheDragAndALaterDragWorks`
- **BRIDGE-SHEET-038** — When `IsOpen` is set true on a sheet with no detent past the first, the index shall stay 0 and `IsOpen` shall revert to false, leaving the scrim taking no hits.
  - Tests: `SheetTests.OpeningASheetWithASingleDetentLeavesItClosed`
- **BRIDGE-SHEET-011** — While the sheet rests at an extent of 0, its panel shall be hidden; when it heads for an extent above 0 or is grabbed, the panel shall show, and it shall hide again when an animation to an extent of 0 completes, or once the content's exits have ended too when they play (BRIDGE-SHEET-051).
  - Tests: `SheetTests.OpeningShowsTheContentAndPlaysTheEntrancesInside`, `SheetTests.AnAllowedRequestRaisesDismissingWithItsReasonThenCloses`, `SheetTests.TheContentLeavesInItsHideOrderWithTheGlideAndThenThePanelHides`
- **BRIDGE-SHEET-012** — When the panel shows, the entrances inside the content shall replay through `Presence.EnterOnShow` on the panel.
  - Tests: `SheetTests.OpeningShowsTheContentAndPlaysTheEntrancesInside`
- **BRIDGE-SHEET-036** — `TimeConstant` shall set the time constant, in ms, of the inertia that settles the sheet on a detent after a release, an open or a close.
  - Tests: `SheetTests.AShorterTimeConstantSettlesSooner`
- **BRIDGE-SHEET-070** — When the sheet detaches while it glides or is dragged at its edge, it shall stand on `DetentIndex`'s detent at once, its panel hidden when that is at 0, keeping `IsOpen` and `DetentIndex`.
  - Tests: `SheetTests.DetachedMidGlideOrMidDragItStandsOnItsDetent`, `DrawerTests.ADrawerDetachedMidCloseStillOpensOnAnEdgeSwipe`
- **BRIDGE-SHEET-077** — `Closed` shall be raised once for each close, a change of `DetentIndex` from above 0 to 0 however it came about, once the glide has ended, the content's exits have too and the panel is hidden; under reduced motion that is in the same call.
  - Tests: `SheetTests.ClosedIsRaisedOnceTheSheetIsOffScreen`, `SheetTests.AClosedHandlerCanOpenTheSheetAgain`
- **BRIDGE-SHEET-078** — When the sheet is opened again, or grabbed and released open, before `Closed` is raised for a close, that close shall raise nothing.
  - Tests: `SheetTests.ASheetReopenedOrGrabbedOpenBeforeItHasGoneRaisesNoClosed`, `SheetPresentationTests.AFlyoutThatClosesOrOpensUnderAnOpenSheetRaisesNoClosed`
- **BRIDGE-SHEET-079** — When a layout lands a closing sheet at once (BRIDGE-SHEET-005), it shall raise `Closed` on the dispatcher's next turn.
  - Tests: `SheetTests.ASheetLandedMidCloseRaisesClosedOnceAndCanBeRemovedByItsHandler`
- **BRIDGE-SHEET-080** (inherited) — When the sheet detaches while a close has yet to raise `Closed`, it shall raise it as it detaches, and when it closes outside the visual tree, at once. Closed before it was ever laid out, it shall raise `Closed` when a layout first lands it, or when it detaches.
  - Tests: `SheetTests.ASheetLandedMidCloseRaisesClosedOnceAndCanBeRemovedByItsHandler`, `SheetTests.ClosedBeforeItWasEverLaidOutItRaisesClosedAsItIsLaidOutOrLeavesTheTreeAndAtOnceOutsideIt`, `SheetPresentationTests.ClosedIsRaisedOnceTheFlyoutHasClosed`
- **BRIDGE-SHEET-081** (inherited) — When the sheet closes to a first detent above 0, it shall raise `Closed` as it comes to rest there.
  - Tests: `SheetTests.ASheetClosedToAPeekRaisesClosedAsItComesToRestThere`
- **BRIDGE-SHEET-082** — An anchored sheet shall raise `Closed` on the dispatcher's next turn after its flyout has closed and the content is back in the panel, and nothing when the flyout closes or opens while the sheet stays open: at another anchor, or on a move to or from its edge.
  - Tests: `SheetPresentationTests.ClosedIsRaisedOnceTheFlyoutHasClosed`, `SheetPresentationTests.AFlyoutThatClosesOrOpensUnderAnOpenSheetRaisesNoClosed`, `SheetPresentationTests.AClosedHandlerCanOpenAnAnchoredSheetAgain`

### Scrim and dismissal

- **BRIDGE-SHEET-013** — The scrim's brush shall be `Scrim`, and its opacity shall follow the extent's progress from the first detent to the last, clamped to `[0, 1]`, and 0 when there are fewer than two detents or the last is not beyond the first.
  - Tests: `SheetTests.TheScrimOpacityTracksThePosition`, `GesturesPageTests.PullingTheCurtainHalfwaySinksShrinksAndDimsTheContentWithIt`
- **BRIDGE-SHEET-014** — The scrim shall take hits only while `IsOpen` is true, so none from the moment a close starts, and a tap on it shall ask to dismiss the sheet, with the reason `Scrim`, and be marked handled.
  - Tests: `SheetTests.AnAllowedRequestRaisesDismissingWithItsReasonThenCloses`, `SheetTests.TheContentLeavesInItsHideOrderWithTheGlideAndThenThePanelHides`
- **BRIDGE-SHEET-015** — While the sheet is in a visual tree, open, not presented anchored (BRIDGE-SHEET-046) and the most recently opened overlay on its top level that is effectively visible, an Escape key reaching that top level unhandled, or the top level's `BackRequested`, shall ask to dismiss it, with the reason `Escape` or `Back`, and be marked handled before the top level's own handlers run; while closed, or closing, those events shall pass.
  - Tests: `SheetTests.AnAllowedRequestRaisesDismissingWithItsReasonThenCloses`, `SheetTests.EscapeWhileTheContentLeavesPassesAndLeavesTheCloseAlone`, `SheetTests.AnOpenSheetGetsBackAndEscapeBeforeAnEarlierTopLevelHandler`, `SheetTests.EscapeClosesTheMostRecentlyOpenedOverlayFirst`, `ModalTests.EscapePassesAHiddenOverlayToTheVisibleOne`
- **BRIDGE-SHEET-058** — When the most recently opened overlay refuses Escape or back (BRIDGE-MODAL-039), the event shall be marked handled and every earlier overlay shall stay open and hear nothing.
  - Tests: `ModalTests.ARefusingUpperOverlayLeavesTheLowerOneOpenAndUnasked`

### Refusing a dismissal

- **BRIDGE-SHEET-059** — When a dismissal is asked for while `CanDismiss` is true, the sheet shall raise `Dismissing` with its reason, then close unless a handler cancels it.
  - Tests: `SheetTests.AnAllowedRequestRaisesDismissingWithItsReasonThenCloses`
- **BRIDGE-SHEET-060** — When a dismissal is asked for while `CanDismiss` is false, which raises no `Dismissing`, or a handler cancels it, the sheet shall stay open, leave the input handled and play `Refusal` on `Content`, or nothing when it is null.
  - Tests: `SheetTests.ARefusedRequestLeavesItOpenWithTheInputHandled`, `SheetTests.RefusalPlaysOnTheContentRestartsOnTheNextRefusalAndReverts`
- **BRIDGE-SHEET-061** — `Refusal` shall play as a one-shot trigger does (BRIDGE-ATTACH-049, -052): restart on each refusal, revert when it completes and play its reduced form under reduced motion. When the sheet closes, or the content leaves the visual tree, while it plays, it shall be reverted at once, before any content exit starts.
  - Tests: `SheetTests.RefusalPlaysOnTheContentRestartsOnTheNextRefusalAndReverts`, `SheetTests.RefusalEndsAtRestWhenTheSheetClosesOrDetachesWhileItPlays`, `SheetPresentationTests.ClosingAnAnchoredSheetInCodeAsksNothingEvenAfterARefusal`
- **BRIDGE-SHEET-062** — Closing through `IsOpen` or `DetentIndex` shall neither read `CanDismiss` nor raise `Dismissing`. When a `Dismissing` handler closes the sheet that way, the sheet shall close and play no `Refusal`, whether or not the handler also cancels.
  - Tests: `SheetTests.ClosingInCodeIgnoresTheRefusal`, `SheetTests.ADismissingHandlerThatClosesItPlaysNoRefusal`, `SheetPresentationTests.ADismissingHandlerThatClosesAnAnchoredSheetClosesItWhetherOrNotItCancels`
- **BRIDGE-SHEET-063** — When the release of an open sheet would land on its first detent, a peek above 0 included, the sheet shall ask to be dismissed with the reason `Drag` before it writes `DetentIndex`. When refused, it shall take the open detent (index 1 or above) nearest the projection and go straight there whatever the release velocity, or land there at once under reduced motion.
  - Tests: `SheetTests.AnAllowedRequestRaisesDismissingWithItsReasonThenCloses`, `SheetTests.ARefusedFlingGoesStraightToTheNearestOpenDetent`, `SheetTests.ARefusedDragHeldPastThePeekStillSettlesOpen`
- **BRIDGE-SHEET-064** — A drag released on an open detent, or begun on a closed or closing sheet, shall ask nothing, whatever `CanDismiss` says.
  - Tests: `SheetTests.ADragBetweenOpenDetentsAsksNothing`, `SheetTests.ADragThatStartsFromAClosedOrClosingSheetAsksNothing`
- **BRIDGE-SHEET-065** — When light dismiss or Escape starts to close the anchored flyout, the sheet shall ask to be dismissed, once, with the reason `Scrim` or `Escape`, before a `Popover.Close` or any content exit plays. When refused, it shall cancel the flyout's `Closing` and keep it open with the content in it, and the next such dismissal shall ask again.
  - Tests: `SheetPresentationTests.DismissingItsFlyoutRaisesDismissingOnceThenCloses`, `SheetPresentationTests.ARefusedDismissalKeepsItsFlyoutOpenAndPlaysRefusalEachTime`
- **BRIDGE-SHEET-066** — A close of the anchored flyout by its `Hide()`, by the sheet itself, by an opening `Modal` (BRIDGE-MODAL-045), or because the anchor, the sheet or the window leaves shall ask nothing and never be refused.
  - Tests: `SheetPresentationTests.ClosingAnAnchoredSheetInCodeAsksNothingEvenAfterARefusal`, `SheetPresentationTests.AFlyoutClosedByALeavingElementAsksNothing`, `SheetPresentationTests.AModalOpeningOverAnAnchoredSheetThatRefusesClosesItsFlyoutAndAsksNothing`

### Content exits at the edge

- **BRIDGE-SHEET-051** — When the sheet closes to an extent of 0 from one above it while `Presence.ExitOnHide` is true on `Content`, it shall play the `Presence.Exit` of everything its panel shows, `Content` included, as one batch (BRIDGE-PRESENCE-072) on the thread `PrestoAvalonia.Thread` asks for there, with its glide as the host's own exit, and keep the panel visible until both have ended; then the panel shall hide and every exit be reverted.
  - Tests: `SheetTests.TheContentLeavesInItsHideOrderWithTheGlideAndThenThePanelHides`, `SheetTests.TheContentLeavesOnTheRenderThreadWhereItAsksForThat`
- **BRIDGE-SHEET-052** — The glide shall be timed against the content's exits by the `Presence.HideOrder` of `Content` (BRIDGE-PRESENCE-073), the panel standing where it is, even partway through an opening glide, until its turn; the scrim shall follow the extent throughout.
  - Tests: `SheetTests.TheContentLeavesInItsHideOrderWithTheGlideAndThenThePanelHides`, `SheetTests.ClosedWhileItStillGlidesOpenThePanelStandsUntilItsContentHasLeft`
- **BRIDGE-SHEET-053** — When `ExitOnHide` is false or the sheet closes to a detent above 0, it shall play no content exit.
  - Tests: `SheetTests.ClosingToAPeekOrWithoutExitOnHidePlaysNoContentExit`
- **BRIDGE-SHEET-054** — When a drag is released towards an extent of 0, the content's exits shall play together with the fling, whatever `HideOrder` says.
  - Tests: `SheetTests.ADragReleasedClosedTakesItsContentOutWithTheFling`, `SheetTests.GrabbedWhileItsContentLeavesTheContentPlaysBackAndAReleaseDecides`
- **BRIDGE-SHEET-055** — When the sheet is opened again before it has hidden, it shall glide to its detent while every content exit plays back from where it stands, replaying no entrance; closed again meanwhile, what had begun shall go out again from where it stands.
  - Tests: `SheetTests.ReopenedWhileItsContentLeavesEverythingPlaysBackWithTheGlide`, `SheetTests.ClosedAgainWhileItGlidesBackTheContentAndTheGlideGoOutTogether`
- **BRIDGE-SHEET-056** — When the panel is grabbed while its content leaves, the content shall play back as the panel follows the pointer, and leave again if the release closes the sheet.
  - Tests: `SheetTests.GrabbedWhileItsContentLeavesTheContentPlaysBackAndAReleaseDecides`
- **BRIDGE-SHEET-057** — When, while its content leaves or plays back, an `Edge`, `Detents` or host-size change lands the sheet at once, it detaches, or the scope it was closed under reverts, every content exit shall be reverted at once and the sheet stand on `DetentIndex`'s detent, hidden when that is at 0.
  - Tests: `SheetTests.WhateverLandsTheSheetAtOnceMidBatchPutsItsContentAtRest`

### Drag

- **BRIDGE-SHEET-016** — The sheet shall consider a press only on its content or a descendant of it, or on its edge strip, one pointer at a time, and for a mouse only with the left button. A press that only dismisses a popup opened from the content shall not count.
  - Tests: `DrawerTests.ASwipeAwayFromTheEdgeDoesNothing`, `SheetTests.APressOnTheScrimClosesADropDownOpenedInsideAndDoesNotGrabTheSheet`
- **BRIDGE-SHEET-017** — A press the sheet considers shall join the pointer's gesture arena (BRIDGE-GESTURES) with a same-axis gate along the sheet's axis, whose `Accepts` is the scroller hand-off of BRIDGE-SHEET-018; when the gate drops out, as on a first move at least as far across as along, the sheet shall forget the press.
  - Tests: `SheetTests.ACrosswiseFirstMoveDropsThePressAndTheSheetStays`
- **BRIDGE-SHEET-018** — When the press began inside a `ScrollViewer` within the panel that can still scroll the way the pointer moves, the gate's `Accepts` shall refuse the move, leaving the drag to the scroller, unless the move opens the sheet further while it is below its last detent.
  - Tests: `SheetTests.AnInnerScrollerHandsTheDragOffAtItsTopAndScrollsOtherwise`
- **BRIDGE-SHEET-019** (inherited) — When the sheet wins the arena, it shall pause its running motion, show its panel and pick up from its current extent, including one rubber-banded past a bound; the arena captures the pointer for it.
  - Tests: `SheetTests.ADragReleasedBetweenDetentsSettlesOnTheNearest`
- **BRIDGE-SHEET-020** — While dragging, the sheet shall follow the pointer along its axis at once, rubber-banding with friction 0.35 past the first and last detents, and mark the moves handled and withheld from gesture recognizers.
  - Tests: `SheetTests.TheScrimOpacityTracksThePosition`, `SheetTests.AnInnerScrollerHandsTheDragOffAtItsTopAndScrollsOtherwise`
- **BRIDGE-SHEET-021** — When a drag is released or its capture is lost, the sheet shall project `extent + velocity · TimeConstant` (or keep the extent when it is outside the detents), clamp it to the detents, set `DetentIndex` to the nearest detent, unless that would dismiss the sheet and is refused (BRIDGE-SHEET-063), and coast there through `Inertia` from the release velocity, with `TimeConstant` as its time constant.
  - Tests: `SheetTests.ADragReleasedBetweenDetentsSettlesOnTheNearest`, `SheetTests.AFlingSkipsToTheNextDetent`
- **BRIDGE-SHEET-022** — When a coast to the first or last detent has its projected target past it, the sheet shall let it cross the bound and bounce back onto it with a spring of stiffness 500 and damping 38.
  - Tests: `GesturesPageTests.AFlickUpCoastsTheSheetOpenPastItsStopAndBouncesBackOntoIt`, `SheetTests.AHardFlingToTheFullDetentBouncesPastItOnceAndBarelySwingsBack`
- **BRIDGE-SHEET-023** (inherited) — When a release follows an actual drag, the sheet shall mark the release handled; a press that never became a drag shall leave the release unhandled.
  - Tests: `SheetTests.AReleaseIsHandledOnlyAfterADrag`
- **BRIDGE-SHEET-049** — While the sheet has no resolved stops (before its first arrange, or after `Detents` or `Edge` clears them before the next arrange), pointer drags shall be ignored without throwing.
  - Tests: `SheetTests.SheetDragBeforeArrangeDoesNotThrow`

### Edge swipe and drawer

- **BRIDGE-SHEET-024** — A `Drawer` shall default `Edge` to `Left`.
  - Tests: `DrawerTests.ADrawerDefaultsToTheLeftEdgeAndA20DipStrip`
- **BRIDGE-SHEET-025** — While a sheet's panel is hidden and it does not present anchored (BRIDGE-SHEET-041), a strip `EdgeSwipe` DIPs deep along its edge shall take presses, so a swipe in from that edge opens it.
  - Tests: `DrawerTests.AnEdgeSwipeOpensIt`, `DrawerTests.APlainSheetOpensOnAnEdgeSwipeOnlyWithAStrip`, `SheetPresentationTests.OpeningAnAnchoredSheetShowsItsContentInAFlyoutAtTheAnchorAndLeavesThePanelHidden`, `SheetPresentationTests.AClosedAnchoredSheetAttachedAgainWithItsAnchorKeepsItsEdgeStripHidden`
- **BRIDGE-SHEET-026** — A swipe starting outside the edge strip of a closed `Drawer` shall not open it.
  - Tests: `DrawerTests.ASwipeAwayFromTheEdgeDoesNothing`
- **BRIDGE-SHEET-027** — `EdgeSwipe` shall default to 0 on a `Sheet` and 20 on a `Drawer`, so a closed, hidden plain sheet takes no drag.
  - Tests: `DrawerTests.ADrawerDefaultsToTheLeftEdgeAndA20DipStrip`, `DrawerTests.APlainSheetOpensOnAnEdgeSwipeOnlyWithAStrip`

### Anchored presentation

- **BRIDGE-SHEET-041** — While `Presentation` is `Anchored` and `Anchor` is effectively visible in a top level, opening the sheet shall set `DetentIndex` to 1, move `Content` into `Flyout` (or a default `Flyout` when it is null) and show it at `Anchor`, leaving the panel, scrim and edge strip hidden and the scrim taking no hits.
  - Tests: `SheetPresentationTests.OpeningAnAnchoredSheetShowsItsContentInAFlyoutAtTheAnchorAndLeavesThePanelHidden`
- **BRIDGE-SHEET-042** — When the anchored flyout closes on its own (light dismiss or Escape, unless refused as BRIDGE-SHEET-065 says, or `Hide()`), the sheet shall set `IsOpen` false, and move `Content` back to its panel on the flyout's `Closed`, never earlier, so a `Popover.Close` and, with `Presence.ExitOnHide` on `Content`, the content's exits (BRIDGE-POPOVER-034) play with the content in it, and the content returns at rest.
  - Tests: `SheetPresentationTests.ClosingTheFlyoutClosesTheSheetAndReturnsTheContentToThePanel`, `SheetPresentationTests.APopoverCloseOnTheFlyoutPlaysWithTheContentBeforeItReturns`, `SheetPresentationTests.ItsContentLeavesInTheFlyoutBeforeItReturnsToThePanel`
- **BRIDGE-SHEET-043** — Setting `IsOpen` false on an anchored open sheet shall hide its flyout, so a `Popover.Close` on it and the content's exits play; set true again before the flyout has closed, the sheet shall show the flyout again once it has.
  - Tests: `SheetPresentationTests.ClosingTheFlyoutClosesTheSheetAndReturnsTheContentToThePanel`, `SheetPresentationTests.APopoverCloseOnTheFlyoutPlaysWithTheContentBeforeItReturns`, `SheetPresentationTests.ReopenedWhileItsFlyoutClosesItShowsTheFlyoutAgainOnceClosed`, `SheetPresentationTests.ItsContentLeavesInTheFlyoutBeforeItReturnsToThePanel`, `SheetPresentationTests.ReopenedOrFlippedToItsEdgeWhileItsContentLeavesItEndsUpOpenAndAtRest`
- **BRIDGE-SHEET-044** — When `Presentation` or `Anchor` changes while the sheet is open, the sheet shall stay open: to anchored, its panel shall hide at once, `DetentIndex` become 1 and its flyout open; to another visible `Anchor` while already anchored, its flyout shall close and reopen at the new anchor once closed; to the edge, its flyout shall close and, once it has closed, the panel land open on `DetentIndex`'s detent at once. A flyout closed this way shall play the content's exits first, as any close does, and the content shall stand at rest where it shows next; one opened while the content leaves at the edge shall show it at rest at once.
  - Tests: `SheetPresentationTests.AnOpenSheetMovesBetweenItsEdgeAndItsFlyoutWhenThePresentationFlips`, `SheetPresentationTests.ChangingSheetAnchorWhileOpenMovesFlyout`, `SheetPresentationTests.ReopenedOrFlippedToItsEdgeWhileItsContentLeavesItEndsUpOpenAndAtRest`, `SheetPresentationTests.ReopenedAnchoredWhileItsContentLeavesAtTheEdgeTheFlyoutShowsItAtRest`
- **BRIDGE-SHEET-045** — While `Presentation` is `Anchored` and `Anchor` is null or not effectively visible, the sheet shall open at its edge; when the anchor of an open anchored sheet stops being effectively visible, its flyout shall close and the sheet land open at its edge.
  - Tests: `SheetPresentationTests.WithoutAVisibleAnchorItOpensAtItsEdge`, `SheetPresentationTests.AStyleHidingTheAnchorWhileOpenMovesTheSheetToItsEdge`
- **BRIDGE-SHEET-046** — While its content is in its flyout, the sheet shall not take Escape or back through `Dismissal`: as the newest open overlay it lets both pass, closing no earlier overlay, and its flyout's own dismissal closes it.
  - Tests: `SheetPresentationTests.EscapeOnAnAnchoredSheetIsLeftToItsFlyout`
- **BRIDGE-SHEET-048** — When a sheet detaches from the visual tree while presented anchored, it shall drop any active drag, unsubscribe its flyout's `Closed` handler and its anchor's visibility handler, return `Content` to its panel at rest, and hide the flyout.
  - Tests: `SheetPresentationTests.DetachedMidCloseOrReducedTheContentReturnsAtOnceAndAtRest`, `SheetPresentationTests.DetachingAnOpenAnchoredSheetClosesItsFlyoutAndReleasesAnchorHandlers`, `SheetPresentationTests.ClosingTheWindowOverAnOpenFlyoutWithAnAnchoredPopoverCloseDoesNotThrow`
- **BRIDGE-SHEET-050** — A sheet that detaches while open shall keep `IsOpen` and `DetentIndex`, and when it attaches again with `Presentation` `Anchored` it shall present again on the dispatcher's next turn: in its flyout at the anchor when the anchor is visible, and otherwise at its edge.
  - Tests: `SheetPresentationTests.AnOpenAnchoredSheetPresentsAgainWhenItIsAttachedAgain`

### Accessibility

- **BRIDGE-SHEET-071** — While the sheet is open at its edge with a `Scrim`, its automation peer shall have the role `Window`, and otherwise `Pane`, read whenever a client asks. Its name shall be the app's `AutomationProperties.Name`, and none without one.
  - Tests: `SheetTests.ItIsAWindowToAutomationWhileItsScrimBlocksAndOtherwiseAPane`, `SheetTests.ItIsInTheAutomationTreeOnlyWhileOpen`
- **BRIDGE-SHEET-072** — While the sheet is closed at an extent of 0, neither it nor its content shall be in the automation tree's control view, and its peer shall have no children: from the moment it starts to close, while it still glides, until it opens, mid-glide included.
  - Tests: `SheetTests.ItIsInTheAutomationTreeOnlyWhileOpen`
- **BRIDGE-SHEET-073** — While the sheet is closed at a first detent above 0 with its panel showing, it shall stay in the automation tree with its content, as a `Pane`.
  - Tests: `SheetTests.APeekStaysInTheAutomationTreeAsAPane`
- **BRIDGE-SHEET-074** — While the sheet presents anchored, it shall be out of the automation tree and its content in it through the flyout; once the flyout has closed on a sheet that stays open at its edge, both shall be in it.
  - Tests: `SheetPresentationTests.AnAnchoredSheetLeavesTheAutomationTreeToItsFlyout`
- **BRIDGE-SHEET-075** — While the sheet blocks what is behind it, the elements there shall stay in the automation tree.
  - Tests: `SheetTests.WhatIsBehindABlockingSheetStaysInTheAutomationTree`
- **BRIDGE-SHEET-076** — When the sheet enters or leaves the automation tree and a client has met it, the sheet shall tell the client once that the children of its peer's parent changed, a change of `Detents` to or from a peek included, and nothing of the parent's as it glides.
  - Tests: `SheetTests.AnAutomationClientHearsItEnterAndLeaveTheTreeOnceEach`

### Reduced motion

- **BRIDGE-SHEET-028** — While `ReducedMotion` is set, read at each release or `DetentIndex` change, the sheet shall land on its detent at once instead of coasting, closing with no content exits, at its edge or in its flyout. Under `ReduceAll` alone it shall also close in the same call.
  - Tests: `SheetTests.UnderReducedMotionItLandsAtOnceAndTheScrimFades`, `DrawerTests.UnderReducedMotionAnEdgeSwipeLandsOpenAtOnce`, `SheetTests.ReducedTheSheetLandsClosedAtOnceWithNoContentExit`, `SheetPresentationTests.DetachedMidCloseOrReducedTheContentReturnsAtOnceAndAtRest`
- **BRIDGE-SHEET-029** — While `ReducedMotion` is set, the scrim's opacity shall fade to its new value over `Tokens.Short`, linearly, rather than jump.
  - Tests: `SheetTests.UnderReducedMotionItLandsAtOnceAndTheScrimFades`

### Defaults

- **BRIDGE-SHEET-030** — When `Detents` is not set, the sheet shall rest on `"0,Auto"`: closed, and open at its content's own extent.
  - Tests: `SheetTests.WithoutDetentsItOpensToItsContentsOwnExtent`
- **BRIDGE-SHEET-031** — When `Edge` is not set on a `Sheet`, it shall slide out from the bottom edge.
  - Tests: `SheetTests.ADragReleasedBetweenDetentsSettlesOnTheNearest`
- **BRIDGE-SHEET-032** (inherited) — When `DetentIndex` and `IsOpen` are not set, the sheet shall rest closed on its first detent.
  - Tests: `SheetTests.ItDefaultsClosedOnTheFirstDetentWithTwoWayStateAClippedBoundsAndATranslucentBlackScrim`
- **BRIDGE-SHEET-033** — `DetentIndex` and `IsOpen` shall bind two-way by default.
  - Tests: `SheetTests.ItDefaultsClosedOnTheFirstDetentWithTwoWayStateAClippedBoundsAndATranslucentBlackScrim`
- **BRIDGE-SHEET-034** — When `Scrim` is not set, the scrim shall be black at 32 % alpha (`#52000000`).
  - Tests: `SheetTests.ItDefaultsClosedOnTheFirstDetentWithTwoWayStateAClippedBoundsAndATranslucentBlackScrim`
- **BRIDGE-SHEET-035** — When `ClipToBounds` is not set, the sheet shall clip to its bounds.
  - Tests: `SheetTests.ItDefaultsClosedOnTheFirstDetentWithTwoWayStateAClippedBoundsAndATranslucentBlackScrim`
- **BRIDGE-SHEET-037** (inherited) — When `TimeConstant` is not set, it shall be 350.
  - Tests: `SheetTests.TheDefaultTimeConstantIs350`
- **BRIDGE-SHEET-047** — When `Presentation` is not set, it shall be `Edge`.
  - Tests: `SheetPresentationTests.ThePresentationDefaultsToTheEdge`
- **BRIDGE-SHEET-067** — When they are not set, `CanDismiss` shall be true and `Refusal` null.
  - Tests: `SheetTests.AnAllowedRequestRaisesDismissingWithItsReasonThenCloses`, `SheetTests.ARefusedRequestLeavesItOpenWithTheInputHandled`

## Invariants

- `IsOpen == (DetentIndex > 0)` after every property change, in both presentations.
- The edge strip is visible exactly while the panel is hidden and the sheet presents at its edge (read when the panel shows or hides, or `Presentation` or `Anchor` changes).
- The content is in the panel or, while presented anchored and until the flyout has closed, in the flyout; never in both.
- After a release, `DetentIndex` names the detent the sheet is heading for.

## Edge cases

- A first detent above 0 (a peek): the sheet closes to it, stays shown, and its scrim is 0 there.
- An `Auto` detent over empty content resolves to 0, yet its index is above 0, so the sheet reads open.
- A drag released with no motion outside the detents lands on the nearer end.
- `Scrim = null`: the scrim draws nothing and a tap there reaches the host.
- Capture lost mid-drag (another control captures) settles as a release.
- An anchored sheet with a single detent stays closed, as at an edge (BRIDGE-SHEET-038; `SheetPresentationTests.AnAnchoredSheetWithASingleDetentStaysClosed`).
- A style that hides `Anchor` while the anchored flyout is open: Avalonia leaves a flyout open at a hidden target, so the sheet closes it and lands open at its edge (BRIDGE-SHEET-045).
- A sheet flipped back to anchored while its flyout is still closing waits for `Closed`, then shows it again.
- A drag starting while `_stops` is empty (before first arrange, or after `Detents`/`Edge` changed before the next arrange) is ignored without throwing (BRIDGE-SHEET-049).
- Under `HideOrder` `BeforeChildren` the panel has left the host before the content's exits start, so they play unseen while the panel stays visible off its edge.
- The panel still takes presses while its content leaves, so it can be grabbed (BRIDGE-SHEET-056); a button in it can be clicked until the glide has taken it away.
- A content exit that changes the content's own size moves an `Auto` detent, which lands the sheet closed at once (BRIDGE-SHEET-005).
- An anchored sheet is dismissed by its flyout, so `CanDismiss = false` cancels that flyout's `Closing` when light dismiss or Escape raised it (BRIDGE-SHEET-065). Light dismiss includes the window losing focus, which Avalonia treats as an outside press.
- A refused Escape leaves the flyout popup's `IsOpen` false under the canceled close, as Avalonia cleared it, so the sheet writes it true again; without that the next dismissal would close and ask nothing.
- A ghost in the sheet's layer is clipped by the sheet, and closing the sheet ends its exit as the panel hides (BRIDGE-PRESENCE-EXIT-058; `SheetTests.ClosingTheSheetMidExitEndsTheExitAndLeavesNoGhost`).
- Avalonia dismisses a flyout, menu or drop-down opened from the content through a layer inside the panel. A press within the sheet's bounds closes it, but one outside them does not, since the sheet clips (`SheetTests.APressOutsideASheetNarrowerThanTheWindowLeavesADropDownInsideOpen`), and neither does any press once the panel has hidden under an open flyout (ARCHITECTURE §4).
- A closed sheet swiped in from its edge enters the automation tree when the release opens it, not as the drag shows it.
- A role that changes while the sheet stays in the automation tree, such as a peek that opens, raises no event, since Avalonia has none for it; a client reads the new role when it next asks.
- A flyout whose `ShowMode` dismisses it as the pointer moves away closes with no `Closing`, so that cannot be refused.

## Threading and lifetime

- UI thread only. The animatable on the panel's axis shorthand is created on first move or arrange, and reverted on an `Edge` change; the next arrange rebuilds it at the detent, leaving a shown panel shown. An open sheet is tracked on its top level while in a visual tree, and moves with it. While presented anchored, the sheet subscribes to its flyout's `Closing` and `Closed`, its popup's internal `Closing` and its anchor's internal `IsEffectivelyVisibleChanged` (both through `[UnsafeAccessor]`), and drops them all once the flyout has closed or when the sheet detaches from the visual tree (also dropping any active drag, returning `Content` to the panel and hiding the flyout so neither `Flyout` nor `Anchor` keeps a detached sheet rooted).

## Reduced motion

- Read at each release or `DetentIndex` change: land at once; no content exits play, and the scrim fades over `Tokens.Short` (BRIDGE-SHEET-028–029). A drag still follows the pointer, and a refused one lands on its open detent at once (BRIDGE-SHEET-063).
- Read at each refusal: `Refusal` plays its reduced form (BRIDGE-SHEET-061).

## Allocation

- Pointer moves set the animatable without allocating; a release allocates one fling, and a refusal one animation. Arrange allocates the resolved detent array.

## Provenance

- No upstream counterpart.

## Decisions

- **The newest open overlay wins Escape and back.** `Dismissal` handles both through class handlers on `TopLevel`, which run before any instance handler there, and calls the request callback, with a `DismissReason`, of only the most recently opened `Sheet` or `Modal` still open and effectively visible on that top level; the overlay decides whether to close, and the event is handled either way. Reason: instance handlers run in subscription order, so an app handler subscribed before the overlay attached (the gallery shell's back navigation) ran first and had to resubscribe on every page load, and of two stacked overlays the first attached closed even when it lay underneath. A refused event that went on would close the overlay below, or navigate the page, in place of the one that refused. Escape still reaches focused controls inside the overlay first, as it bubbles; an app can preempt Escape by tunneling. Rejected: fixing only the stacking order; documenting the subscription order.
- **Dismissal skips hidden overlays rather than untracking them.** A request walks back to the newest open overlay that is effectively visible, and that one alone may refuse it or let it pass; with none visible the event passes. A hidden overlay stays in the list, in its place. Reason: a page kept alive but hidden took the window's next Escape and closed something unseen, ahead of an overlay the user could see; yet hiding a page is not closing what is on it, so the opening order has to survive until it shows again. Rejected: untracking on hide, which needs a visibility handler per overlay and adds it back as the newest.
- **A detached sheet lands.** Detaching drops a drag and places a sheet that shows its panel at the edge on its detent at once, not only when content exits play. Reason: detaching pauses the glide, which already counts as the animatable's completion, so the completion that would hide the panel never came again: the edge strip stayed hidden, no swipe opened a `Drawer`, and the next open replayed no entrances. A dropped drag left the sheet where the finger had been. Rejected: finishing the glide after reattaching, which plays a close the user has already navigated away from.
- **Detents never step back.** Each resolved detent is at least the one before it, so `"0,250,0.5"` rests at 0, 250 and 250 on a 400 DIP host. Reason: `Detents` runs from closed to fully open, and a mix of DIPs and fractions breaks that only at some window sizes, which an author will not see; the panel was then arranged less deep than its middle detent, and a slight drag closed it. The indexes keep their meaning, and two of them merely coincide. Rejected: sorting, which changes what a bound `DetentIndex` means as the window resizes; throwing, which would do so on a resize.
- **Sheet is an untemplated control with its own drag.** `Sheet`, with a sealed `Drawer` subclass, is a control that builds its scrim, panel and edge strip as visual children and takes its look from its `Content`; its drag is its own pointer handling, built like `Swipe`'s and started through the gesture arena (BRIDGE-GESTURES). Reason: the scrim and edge strip are siblings an attached property on the panel could only add by reaching into its parent's children; the bridge ships no themes; `Draggable`'s press captures the pointer, so it could never hand a touch scroll to an inner `ScrollViewer`. Rejected: an attached form; a drag built on `Draggable`.
- **`IsOpen` means "index above 0".** `DetentIndex` is coerced into the declared detents, and the `IsOpen` handler re-syncs after writing the index, so opening a single-detent sheet reads closed again. Reason: it stays independent of layout and cannot flip after an arrange. Rejected: "resolved extent above 0", which would change as the host or content resizes.
- **`EdgeSwipe` becomes a public styled property; `Drawer` stays.** Reason: the edge strip was the one behavior bound to the type, and it must follow the edge (a bottom sheet with a right-edge strip makes no sense). `Drawer` keeps working as the preset with `Left` and 20. Rejected: making `Drawer` obsolete (breaks nothing to keep, and its default edge reads well in XAML).
- **Edge pseudo-classes on the sheet.** Reason: a side panel and a bottom sheet need different chrome (border side, corner radius, grab handle) on the same content, and a pseudo-class is how Avalonia content follows its host's state. Rejected: a templated sheet with per-edge parts (the sheet is deliberately untemplated, see Sheet is an untemplated control with its own drag).
- **An edge or detent change while open keeps the sheet open and lands at once.** Reason: a breakpoint flip is a layout change, not a user gesture, so moving the open panel to its new edge without a glide matches what the rest of the layout does on resize; it reuses BRIDGE-SHEET-005's land-at-once. Rejected: closing on a flip (it loses the user's place); gliding to the new edge (the panel would slide across the content while the window is being dragged).
- **Extend `Sheet` rather than add a new adaptive control.** Reason: `Edge` and `Detents` are already styled properties, so most of the feature is making the rest styleable and keeping the open state across a change; one control keeps one `IsOpen`, one `Content`, and the one Escape/back registration (`Dismissal`). Rejected: an `AdaptiveSurface` that hosts a `Drawer`, a `Sheet` and a flyout and moves content between them (three open states to reconcile); a `Breakpoints` collection of edge/detent sets on the sheet (duplicates styles).
- **No breakpoint API; the switch is a style.** Reason: Avalonia has container queries and classes, and an app's breakpoint drives more than its surfaces (Tempo's bottom bar, Tasks page and Stats layout all key off `.compact`). Rejected: a `Sheet.CompactWidth` threshold (a second, competing breakpoint).
- **`Sheet` and `Modal` nest one by themselves; a page does not.** Their content sits in a `VisualLayerManager` with both layers on, inside the panel that moves. Reason: they own that panel, and content that moves is exactly where the window's layers are wrong: a `MorphGlyphs` started during the slide-in was drawn about 87 DIPs off its block. The page behind belongs to the app, and a control cannot wrap its siblings. Rejected: an open sheet or modal moving itself into the overlay layer, which breaks its place in the app's tree, its styles and its data context.
- **The nested overlay layer has a maximum size**, as every one Presto draws in does (BRIDGE-PRESENCE-EXIT-061). Reason: Avalonia's `OverlayLayer` desires all the space it is offered, so a sheet or modal in a `StackPanel` or an auto-sized row would throw in layout once a ghost had made the layer. Rejected: measuring the panel with the content's size, which hides a later growth of the content from the host.
- **Anchored presentation reuses Avalonia's `Flyout`.** Reason: placement, light dismiss, popup windows and `Popover` motion already work there; the sheet only owns the content's move and the open state, which is the part apps get wrong (moving content out of a popup that is still playing its close). Rejected: arranging the sheet's own panel beside the anchor (reimplements popup placement and leaves the window's bounds); making `FlyoutBase.IsOpen` bindable in `Popover` (still two contents).
- **The content returns to the panel only after the flyout has closed.** Reason: `Popover.Close` plays on the live presenter (BRIDGE-POPOVER-010), so moving the content earlier empties the flyout mid-close; for the same reason a reopen or a flip while it closes waits for `Closed`, as Avalonia's `ShowAt` returns early on a flyout still open. Rejected: moving it on `Closing` (blank close).
- **Anchored falls back to the edge when `Anchor` is null or not effectively visible, also while open.** Reason: a style may hide the anchor at the same breakpoint (Tempo hides the gear in compact), and opening a flyout on a hidden element fails or places it at the origin. Avalonia closes a flyout when its target leaves the tree (BRIDGE-POPOVER-013) but not when a style hides it, so the sheet watches the anchor's effective visibility while presented anchored and moves to its edge, open, as on a presentation flip. Rejected: throwing or staying closed; closing the sheet when the anchor hides (the proposal assumed the flyout closes on its own, and closing would lose the user's place at the breakpoint).
- **Anchored, the sheet does not take Escape or back through `Dismissal`.** `Dismissal.Attach` takes a predicate, and while the newest open overlay's predicate is false both events pass. Reason: the flyout already closes on Escape and light dismiss, and a second handler would close the sheet ahead of a flyout opened above it; passing, rather than skipping to an earlier overlay, keeps Escape from closing what lies under the flyout. Rejected: handling Escape in both (double close); dropping the sheet from the open list (Escape would close an earlier overlay under the flyout).
- **An anchored sheet needs two detents, like an edge sheet.** A single-detent sheet stays closed when anchored too (BRIDGE-SHEET-038); the default `"0,Auto"` already has two. Reason: it keeps BRIDGE-SHEET-010's coercion whole for every presentation. Rejected: ignoring the detent count when anchored and setting `DetentIndex` to 1 past the coercion, which breaks BRIDGE-SHEET-010 for one state.
- **`Sheet.Flyout` is a `Flyout`, not any `PopupFlyoutBase`.** Reason: the sheet moves its content into the flyout's `Content`, which only `Flyout` has. Rejected: `PopupFlyoutBase`, whose subtypes build their presenter differently.
- **`TimeConstant` on `Sheet`, not a duration.** The settle's speed is set by a `TimeConstant` styled property. Reason: the settle is inertia, so its knob is the inertia's time constant, which keeps the fling physics: a shorter one settles sooner while a fast fling still projects from its release velocity. Rejected: a `Duration`; a shared `Inertia` property, which would expose the internal `ModifyTarget` and bounds.
- **Detaching an open anchored sheet closes its flyout and releases its handlers immediately.** `OnDetachedFromVisualTree` drops any active drag, unsubscribes `Flyout.Closed` and the anchor's visibility handler, returns `Content` to the panel, and calls `Flyout.Hide()`. Reason: a detached `Sheet` whose `Anchor` or `Flyout` stays alive in the window would otherwise stay rooted by those handlers and leave an orphaned flyout open. Rejected: waiting for `Flyout.Closed` after detach (leaves handlers attached to `Anchor` and `Flyout`).
- **An open anchored sheet presents again when it is attached again.** Detaching hides the flyout but leaves `IsOpen` true, and the next attach posts the same re-present that follows a flyout closing under an open sheet. Reason: navigating away and back left `IsOpen` true with nothing shown until it was toggled off and on; an edge sheet stays open across a detach, so the anchored form does too, and a two-way bound `IsOpen` is not written by navigation. Posted rather than done in the attach because the anchor may attach after the sheet. Rejected: closing on detach, which writes a bound view-model property as a side effect of leaving a page and differs from the edge presentation.
- **Changing `Anchor` while open hides the flyout and reopens it on `Closed` at the new anchor.** `Present` hides `_held` whenever `!ReferenceEquals(Anchor, _heldAt)`, and `HandleFlyoutClosed` keeps `IsOpen` true and posts reopening to the UI dispatcher so it runs right after `Hide()` finishes. Reason: Avalonia's `Flyout.ShowAt` returns early while the flyout is still open or closing, and Avalonia clears `Flyout.Target` after raising `Closed`, so synchronous reopening inside `Closed` leaves `Target` null; hiding first also preserves `Popover.Close` before showing at the new target. Rejected: leaving the flyout on the old anchor; calling `ShowAt` synchronously inside `Closed`.
- **Drags with empty resolved stops are ignored.** `TakesFromScroller` and `Won` guard `_stops.Length == 0`. Reason: `_stops` is empty before the first `ArrangeOverride` and after `Detents` or `Edge` clears it ahead of the next layout pass, so indexing `_stops[0]` or `_stops[^1]` would throw `IndexOutOfRangeException`. Rejected: synthesizing fake stops before arrange.
- **The glide is the sheet's own exit.** Its content leaves in the batch that serves any hidden host, with the glide in the place of the host's `Exit`, and the two properties are read from `Content`. Reason: opening, dragging and landing stay one inertia on one axis, and only its turn is new. Why content exits are opt-in, play live, hold the surface and play back together is in BRIDGE-PRESENCE's Decisions. Rejected: an `Exit` on the panel, which would fight the drag for the same translate.
- **A released drag takes its content with it, whatever `HideOrder` says.** Reason: a fling cannot stop under the finger that threw it, wait for the content, and then go on. Rejected: holding the panel where it was let go, which reads as the sheet refusing the throw.
- **The bounce at the end detents is damped near critical.** The glide's inertia bounces with stiffness 500 and damping 38, a damping ratio near 0.85: it goes past the detent about half as far as before and swings back under 1% of that. Reason: the inertia's own default (500/10, CORE-INERTIA-043), a ratio near 0.22, swung back 49% of the way it went past, which read as jelly on a phone. How far a fling goes past still grows with its speed.
- **Refusing a dismissal works as on a `Modal`.** Only user dismissals can be refused, through a bindable flag beside the event, and the overlay plays the refusal. See BRIDGE-MODAL.
- **A sheet that cannot be dismissed still drags between its open detents.** Only a release that would land on the closed detent asks, and a refused one settles on the nearest open detent. Reason: resizing is not dismissing. The refused release drops its throw, since a fling left to cross the closed detent would show the sheet closed while it reads open. Rejected: blocking the drag, which would feel stuck.
- **Light dismiss of the anchored flyout counts as `Scrim`.** Reason: it is the same gesture, a press outside the surface, and an app that flips between the edge and a flyout at a breakpoint handles one reason. Rejected: a reason of its own, for a difference the app cannot act on.
- **A flyout's user dismissals are told apart by its popup's `Closing`.** Light dismiss and Escape close the flyout's `Popup`, whose internal `Closing` event makes the flyout raise its own, while `Hide()` raises the flyout's directly. The sheet puts a handler first on the popup's event, so a flyout `Closing` that follows it came from the popup, and the popup's `IsOpen`, which only Escape clears first, gives the reason. A close already let through, a leaving anchor and a destroyed popup raise it too and are left out. Reason: `Closing` carries no reason, and this follows Avalonia's own close path rather than the input that led to it. Rejected: watching presses, keys and window focus, which would repeat Avalonia's light dismiss and miss a case; treating every `Closing` the sheet did not start as the user's, which would refuse an app's `Hide()`.
- **A sheet that blocks what is behind it has the `Window` role, as a modal does, and any other is a `Pane`.** Blocking means open at the edge with a scrim. Why a dialog is a `Window`, and how its peer enters and leaves the automation tree, is in BRIDGE-MODAL's Decisions ("A modal has the `Window` role"). Reason: a null `Scrim` leaves taps to the host, so the page behind is still in use, and the sheet is one more part of it.
- **A peek stays in the automation tree as a `Pane`.** Reason: a sheet closed at a detent above 0 reads `IsOpen` false, yet its content is on the screen and takes input, and it blocks nothing. Rejected: following `IsOpen` alone, which hides controls a sighted user can press.
- **Anchored, the sheet is left out of the automation tree.** Reason: the content is in the flyout, which has a peer of its own, so the sheet would be an empty pane. That includes the moment between a flyout closing and the next one opening.
- **What is behind a blocking overlay stays in the automation tree.** An app that wants it hidden hides it. Reason: a control can hide its siblings only by writing to the app's elements, which it does not own. Rejected: writing `AutomationProperties.AccessibilityView` on them and restoring it on close, which would overwrite what the app sets there, on every element behind, since it hides only the one it is set on.
- **`Closed` waits until the sheet has gone, where a `Modal` raises its own as the close starts.** Reason: what an app does then, such as removing the sheet or clearing what it showed, would otherwise cut its glide and the content's exits short, and `IsOpen` already tells when a close starts. A modal's comes with the focus it gives back as it starts to close (BRIDGE-MODAL-017), and keeps that moment. Rejected: raising it as `IsOpen` turns false, which says nothing `IsOpen` does not.
- **Every close raises `Closed`, one the user never sees end included.** A sheet that leaves the tree mid-close raises it there, and a peek at rest counts as closed. Reason: code that waits for the event to clean up must not wait for good. A sheet that detaches while open is still open, so it raises nothing.
- **`Closed` is posted out of a layout and out of its flyout's own `Closed`.** Reason: a handler that removes the sheet would change its host's children while the host arranges them, and one that opens it again would show the flyout before Avalonia has finished hiding it, which clears its target.

## Non-goals

- Not templated and ships no theme; the content gives the look (see Sheet is an untemplated control with its own drag).
- No `Presence` builder for the sheet's own slide; the glide is the motion.
- No modal focus trap or focus return (see BRIDGE-MODAL for that): Tab does not cycle within a sheet, because an edge sheet can be non-modal.

## Open items

None.
