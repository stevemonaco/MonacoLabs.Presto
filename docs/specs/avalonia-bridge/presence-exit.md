---
id: BRIDGE-PRESENCE-EXIT
title: Presence exits and ghosts
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto.Avalonia/Presence.cs
  - MonacoLabs.Presto.Avalonia/Presence.Arrivals.cs
  - MonacoLabs.Presto.Avalonia/PresenceTracker.cs
  - MonacoLabs.Presto.Avalonia/ExitGhost.cs
  - MonacoLabs.Presto.Avalonia/GhostPath.cs
  - MonacoLabs.Presto.Avalonia/OverlayLayers.cs
  - MonacoLabs.Presto.Avalonia/VisualSnapshot.cs
  - MonacoLabs.Presto.Avalonia/Snapshots.cs
  - MonacoLabs.Presto.Avalonia/ItemContainers.cs
  - MonacoLabs.Presto.Avalonia/Text/PieceGhosts.cs
  - MonacoLabs.Presto.Avalonia/PrestoAvalonia.Layout.cs
types: []
tests:
  - PresenceTests
  - FoldRecipeTests
  - PresenceLifecycleTests
  - PresenceThreadTests
  - PresencePageTransitionTests
  - PresenceGhostScrollTests
  - SwipeTests
  - PresenceTextExitTests
  - PresenceModeTests
  - SnapshotScalingTests
  - ContentSizePresenceTests
  - WhenDetachedTests
  - AnimationBuilderBridgeTests
  - ReorderContainerTests
  - ActivityFeedPageTests
  - SchedulePageTests
  - BuilderRecipePagesTests
  - PresenceVisibilityTests
  - ScopePruningTests
  - PresenceExitBatchTests
  - ItemTransferTests
  - PresenceExitOnHideTests
  - PopoverContentExitTests
  - GlyphRevealThreadTests
  - NestedLayerTests
upstream: []
depends:
  - BRIDGE-PRESENCE
  - BRIDGE-HELPERS
  - BRIDGE-TRANSFORMS
  - BRIDGE-THREAD
  - BRIDGE-TEXTREVEAL
  - BRIDGE-CONTENTSIZE
  - BRIDGE-PAGES
  - CORE-ANIMATION
  - CORE-REDUCED
  - CORE-DIAGNOSTICS
  - CORE-SCOPE
---

# Presence exits and ghosts

## Purpose

The departure half of `Presence` (BRIDGE-PRESENCE): which departures play `Presence.Exit`, and the ghost they play on. A removed control cannot be kept, since a list may recycle it and a panel re-add it at once, so an exit plays on a snapshot of the element in the nearest `OverlayLayer`, on the thread `PrestoAvalonia.Thread` asks for, drawn and clipped where the element was. `PrestoAvalonia.AnimateExit` is the same ghost for code that removes a control itself. This spec owns no types; it specifies `Presence.ExitProperty`'s departure behavior and the `AnimateExit` members of `PrestoAvalonia` (owned by BRIDGE-HELPERS).

## Requirements

### Which departures exit

- **BRIDGE-PRESENCE-EXIT-001** — When an element with `Exit` detaches and its attachment point has no top level or is itself detached (the window closed, a whole view removed above it), `Presence` shall play nothing.
  - Tests: `PresenceTests.ClosingTheWindowLeavesNoGhost`
- **BRIDGE-PRESENCE-EXIT-002** — When any visual between the element and the root of the removed branch has other than one visual child, the departure shall play nothing, so an element removed with its view leaves no ghost. A `VisualLayerManager` counts as having only its `Child`, whatever layers it holds.
  - Tests: `PresenceTests.RemovingTheWholeViewAnElementLivesInLeavesNoGhost`, `NestedLayerTests.ContentUnderAManagerClassifiesTheSameWhateverLayersItHolds`, `PresenceLifecycleTests.ARowUnderAPanelInItsContainersTemplateExits`
- **BRIDGE-PRESENCE-EXIT-003** — When the nearest control at or above the attachment point is not loaded (a view shown again re-creating its item containers), the departure shall play nothing.
  - Tests: `PresenceLifecycleTests.AListInAViewShownAgainLeavesNoGhostsOfTheContainersItReCreates`, `PresenceLifecycleTests.AViewPutStraightBackIsInitialAgainWithoutGhosts`
- **BRIDGE-PRESENCE-EXIT-004** — When the attachment point is the content of a page host whose `PageTransition` is a `PrestoPageTransition`, the departure shall play nothing, so a page root leaves no ghost.
  - Tests: `PresencePageTransitionTests.APageRootsExitLeavesNoGhostUnderAPrestoTransition`, `PresencePageTransitionTests.ANavigationPageRootNeitherEntersNorLeavesAGhost`, `PresencePageTransitionTests.ATabPageNeitherEntersNorLeavesAGhost`, `PresencePageTransitionTests.ACarouselPageNeitherEntersNorLeavesAGhost`
- **BRIDGE-PRESENCE-EXIT-005** — When the attachment point is not effectively visible or any of its ancestors has opacity 0, the departure shall play nothing; a partial opacity still ghosts.
  - Tests: `PresencePageTransitionTests.AnElementLeavingAParentThatIsNotOnScreenLeavesNoGhost`, `PresencePageTransitionTests.AnElementLeavingAVisibleLoadedParentStillLeavesAGhost`, `PresencePageTransitionTests.APageRootsExitLeavesNoGhostAfterACrossFade`
- **BRIDGE-PRESENCE-EXIT-006** — When the element or any visual up to the removed root has opacity 0 (such as content still held by a `Wait`), or a visual between the two is hidden (such as a host removed mid-hide), or the removed root is the presenter of a popup whose `ExitOnHide` is found (BRIDGE-POPOVER-038), the departure shall play nothing.
  - Tests: `PresenceModeTests.AThirdContentWaitsForTheFirstExitAndTheHeldSecondLeavesNoGhost`, `PresenceExitOnHideTests.HoweverTheHideEndsNothingIsLeftAndTheEngineIdles`, `PopoverContentExitTests.AToolTipTakesItsContentWithTheGhost`
- **BRIDGE-PRESENCE-EXIT-007** — When the element is an item container of a watched list, or the content of one, it shall exit only when its item was just removed or the list just reset; a row recycled, moved or transferred by the list shall play nothing.
  - Tests: `PresenceTests.AnItemRemovedFromItsCollectionLeavesAGhost`, `PresenceLifecycleTests.APageRemovedFromATreeViewSectionExits`, `PresenceLifecycleTests.ClearingAListExitsEveryRow`, `PresenceLifecycleTests.ScrollingAVirtualizedListPlaysNothingAndLeavesNoGhosts`, `PresenceLifecycleTests.AVirtualizedListStillEntersAddedItemsAndExitsRemovedOnes`, `ReorderContainerTests.AMovePlaysNeitherTheEnterNorTheExitOfTheMovedRow`, `ItemTransferTests.ARowMovedToAnotherListFliesWithoutExitOrEntranceAndItsArmResumesAfterLanding`, `ItemTransferTests.ListsWithoutASharedGroupDoNotFlyAndExitAndEnter`, `ItemTransferTests.AnAddBeforeItsRemovalDoesNotFlyAndExitsAndEnters`
- **BRIDGE-PRESENCE-EXIT-046** — When a transfer is confirmed after the leaving row's ghost was created, `Presence` shall dismiss the ghost in the same layout pass, before it is drawn; a transfer that is declined leaves the ghost to play its exit.
  - Tests: `ItemTransferTests.ARowMovedToAnotherListFliesWithoutExitOrEntranceAndItsArmResumesAfterLanding`, `ItemTransferTests.RemovingAndReinsertingAnItemInOneGroupedListFliesWithoutExitOrEntrance`, `ItemTransferTests.ACollapsedDestinationLetsTheLeavingContainerExitAndTheArrivingOneEnter`
- **BRIDGE-PRESENCE-EXIT-008** — When the element's base `IsVisible` is false at the detach, the departure shall play nothing.
  - Tests: `PresenceVisibilityTests.DetachingMidHoldReleasesTheHoldAndCancelsTheExit`
- **BRIDGE-PRESENCE-EXIT-009** — When an element exits, `Presence` shall snapshot it before reverting its arrival, so the ghost shows it as drawn mid-entrance and the element itself returns to its base values.
  - Tests: `PresenceLifecycleTests.ALeavingElementIsGhostedAsDrawnMidEntranceAndThenReverted`
- **BRIDGE-PRESENCE-EXIT-048** — When the element's arrival runs on the compositor, the ghost shall show it where the arrival's mirror stands (BRIDGE-PRESENCE-064).
  - Tests: `PresenceThreadTests.AGhostIsDrawnWhereTheArrivalWasDrawn`
- **BRIDGE-PRESENCE-EXIT-010** — When an element attaches again while its ghost is still exiting, or before its batch has started, `Presence` shall cancel the ghost's animation or dismiss the waiting ghost, removing it, and classify the new arrival.
  - Tests: `PresenceLifecycleTests.AnElementAddedBackWhileItsGhostExitsDismissesTheGhostAndEnters`, `PresenceExitBatchTests.AnElementRemovedAndInsertedAgainInOneJobLeavesNoGhostAndTheOthersKeepTheirIndices`

### The ghost

- **BRIDGE-PRESENCE-EXIT-011** — The ghost shall be an `Image` of the element in a non-hit-testable host added to the `OverlayLayer` nearest the attachment point (that of the nearest `VisualLayerManager` with one, else the top level's), and the exit shall animate the ghost, never the element.
  - Tests: `NestedLayerTests.AGhostAndAMorphStandInTheNestedLayersUnderASiblingDrawnAfter`, `PresenceTests.TheExitPlaysOnTheGhost`, `PresenceTests.ABlurExitBlursTheGhostAndLeavesTheElementUntouched`
- **BRIDGE-PRESENCE-EXIT-061** — An overlay layer that a ghost, a text morph, a shatter or a reveal is drawn in shall get a finite maximum size, unless the app set one, so a `VisualLayerManager` measured with infinite space afterwards does not throw in layout.
  - Tests: `NestedLayerTests.ALayerInAScrollerTakesWhatIsDrawnInIt`, `SchedulePageTests.LeavingForAPageAsTallAsItsContentAfterPagingDoesNotBreakTheLayout`
- **BRIDGE-PRESENCE-EXIT-012** — The ghost shall stand where the element was drawn in its former parent: a removed panel child's slot, a removed item's row, replaced content's box beside the new content; under either `FlowDirection` of the window and of the attachment point.
  - Tests: `PresenceTests.ARemovedPanelChildLeavesAGhostInItsSlotUntilItsExitEnds`, `PresenceTests.AnItemRemovedFromItsCollectionLeavesAGhost`, `PresenceTests.ReplacedContentLeavesAGhostBesideTheNewContent`, `ActivityFeedPageTests.DismissingARowRemovesItsEventAndCollapsesAGhost`, `PresenceTests.AnExitStandsOnItsElementUnderEitherFlowDirection`, `PresenceTests.ARemovedItemsGhostStandsOnItsRowAndMovesItsWay`, `PresenceTextExitTests.EachGhostStandsOnItsPieceInARightToLeftWindow`
- **BRIDGE-PRESENCE-EXIT-062** — A transform the exit animates shall move the ghost in the direction it would have moved the element, so `X` runs to the left where the attachment point is drawn right to left.
  - Tests: `PresenceTests.AnExitMovesItsGhostTheWayItWouldHaveMovedTheElement`, `PresenceTests.ARemovedItemsGhostStandsOnItsRowAndMovesItsWay`
- **BRIDGE-PRESENCE-EXIT-013** — While the element's item container sits in a `VirtualizingPanel`, `Presence` shall record where the element is drawn after every layout pass and place its ghost there, since the panel moves the container before the content detaches. A layer slid since that pass carries the recorded place with it.
  - Tests: `NestedLayerTests.ARowOfAVirtualizedListInASlidingLayerIsGhostedWhereItIsDrawn`, `PresenceLifecycleTests.ARowRemovedFromAScrolledVirtualizedListIsGhostedWhereItWasDrawn`
- **BRIDGE-PRESENCE-EXIT-014** — The snapshot shall draw the element with the styles, dynamic resources and inherited values it had where it was drawn, lending the removed branch's logical root to the nearest logically attached ancestor with its `DataContext` pinned for the render. Its text shall keep its alignment and its direction.
  - Tests: `PresenceTests.AGhostKeepsTheStylesAndResourcesTheRemovedItemHad`, `PresenceLifecycleTests.AGhostOfARecycledRowKeepsWhatItInheritedFromItsContainer`, `PresenceTests.AGhostKeepsTheAlignmentOfItsText`
- **BRIDGE-PRESENCE-EXIT-015** — The transform the shorthands hold (BRIDGE-TRANSFORMS) shall move onto the ghost as a `MatrixTransform` about the element's `RenderTransformOrigin`, and any other render transform shall be drawn into a snapshot cropped to the element's untransformed box, so the ghost draws where the transform had moved the element.
  - Tests: `PresenceTests.AGhostIsDrawnWhereTheElementsRenderTransformHadMovedIt`, `SwipeTests.ADismissedRowOfAVirtualizedListLeavesOneGhostWhereTheSwipeLeftItWhileTheRowsBelowEaseUp`
- **BRIDGE-PRESENCE-EXIT-016** — The snapshot shall be rendered at device resolution into a 96-DPI bitmap sized ÷ render scaling, so on a scaled display the ghost draws where and as large as the element did.
  - Tests: `SnapshotScalingTests.AnExitGhostDrawsWhereAndAsLargeAsTheElementDid`, `ContentSizePresenceTests.TheHostRemovedMidResizeGhostsAtItsDrawnSize`
- **BRIDGE-PRESENCE-EXIT-017** — The ghost shall be clipped to the boxes of the clipping ancestors (`ClipToBounds`, or a `ContentSize` host) from the attachment point up to its layer's `VisualLayerManager`, starting above the item container when the attachment point is one, and in the window's own layer to the top level's bounds too. A clipping box is where the ancestor is drawn, mirrored or not. What is above a nested layer clips the layer itself.
  - Tests: `PresenceTests.AGhostLeavingAScrolledListIsClippedToTheViewport`, `ContentSizePresenceTests.ASwapMidResizeRetargetsFromTheCurrentSizeAndClipsItsGhostThere`, `ContentSizePresenceTests.ASwapGhostsTheOldContentEntersTheNewAndResizesBetween`, `PresenceTests.AnExitStandsOnItsElementUnderEitherFlowDirection`
- **BRIDGE-PRESENCE-EXIT-018** (inherited) — Each clipping box other than the top level's shall keep the size it had when the exit started, so a list or host shrinking as the element leaves does not cut off its ghost.
  - Tests: `PresenceTests.AClippingAncestorShrinkingAsTheElementLeavesKeepsItsExitStartSizeForTheGhost`
- **BRIDGE-PRESENCE-EXIT-019** — When the attachment point and its clipping ancestors move during the exit (a scroll), `Presence` shall re-place the ghost and recompute its clip on each layout pass of the ghost's host, so the ghost follows its anchor and never draws outside the clip.
  - Tests: `PresenceGhostScrollTests.ScrollingMidExitMovesTheGhostWithItsAnchorAndReclipsIt`, `PresenceGhostScrollTests.AGhostKeepsToTheStartEdgeOfAWindowThatGrows`
- **BRIDGE-PRESENCE-EXIT-060** — A render transform of the attachment point or of an ancestor below the layer that changes after the exit started shall move neither the ghost nor its clip.
  - Tests: `PresenceGhostScrollTests.AnAncestorThatStartsToSlideInTheSameTurnLeavesTheGhostWhereItsElementWasDrawn`
- **BRIDGE-PRESENCE-EXIT-057** — A ghost shall be placed, clipped and kept in step with its anchor in its layer's coordinates, so in a layer that is translated or scaled it stands on its element, and a render transform on or above the layer moves the ghost and its clip with it, with no layout pass.
  - Tests: `NestedLayerTests.AGhostStandsOnItsElementWhereverItsLayerIs`, `PresenceGhostScrollTests.ScrollingMidExitMovesTheGhostWithItsAnchorAndReclipsIt`
- **BRIDGE-PRESENCE-EXIT-020** — When the exit completes or is canceled, `Presence` shall remove the ghost's host from the overlay and dispose every ghost bitmap exactly once; an exit that completes inside its creation (as under `ReduceAll`) shall do so in the same call.
  - Tests: `PresenceTests.ARemovedPanelChildLeavesAGhostInItsSlotUntilItsExitEnds`, `PresenceTests.CancelingTheExitRemovesTheGhost`, `PresenceTests.ClosingTheWindowMidExitOrBeforeItStartsStillDismissesTheGhost`, `PresenceTextExitTests.TheHostIsDismissedWhenTheLastGhostEnds`, `PresenceTextExitTests.ReduceAllLeavesNoGhost`
- **BRIDGE-PRESENCE-EXIT-047** — Dismissing an exit ghost shall be idempotent and shall dispose its snapshot `WriteableBitmap`s and release any `PresenceMode.Wait` barrier even when its host was already removed from the overlay or when creating or starting the exit animation throws (in which case the ghost's host is removed from the overlay before the exception propagates).
  - Tests: `PresenceTests.ExitGhostDisposesBitmapWhenOverlayIsClearedBeforeDismiss`, `PresenceTests.ExitGhostStartExceptionDisposesBitmapRemovesHostAndReleasesWait`
- **BRIDGE-PRESENCE-EXIT-049** — A ghost shall be dismissed, its bitmaps disposed and its `Wait` released once, however its exit ends (completion, a cancel, a revert, another animation taking its last property), on either thread.
  - Tests: `PresenceTests.AGhostIsDismissedOnceHoweverItsExitEnds`, `CompositorRegistryTests.TheEndCallbackRunsOnceAfterOnCompleteHoweverTheAnimationEnds`
- **BRIDGE-PRESENCE-EXIT-058** — When a ghost's layer leaves the visual tree or stops being effectively visible while its window stays shown, the ghost's exit shall complete, or not start when its batch is still waiting, and the ghost shall be dismissed (BRIDGE-PRESENCE-EXIT-047) in the same call, on either thread. Minimizing the window is not hiding.
  - Tests: `NestedLayerTests.ALayerThatLeavesOrHidesEndsItsGhostsAtOnce`, `NestedLayerTests.MinimizingTheWindowKeepsAGhost`
- **BRIDGE-PRESENCE-EXIT-021** — A ghost's exit shall run to completion even when its window closes (`WhenDetached.Continue` on the UI thread; a compositor animation has no lifetime to carry).
  - Tests: `WhenDetachedTests.AnExitGhostRunsToCompletionWhenItsWindowCloses`, `PresenceTests.ClosingTheWindowMidExitOrBeforeItStartsStillDismissesTheGhost`
- **BRIDGE-PRESENCE-EXIT-037** — Once an exit's ghosts are dismissed, its ghost animation shall count as released to the scope it registered with (CORE-SCOPE).
  - Tests: `ScopePruningTests.TextSwapsWithPresenceInsideAScopeStayBounded`, `ScopePruningTests.SwappedOutBlocksAreCollectableWhileTheScopeLives`
- **BRIDGE-PRESENCE-EXIT-022** (inherited) — When the element has a zero width or height, or there is no overlay layer above it or in its top level, no ghost shall be created and nothing shall play.
  - Tests: `PresenceTests.AZeroSizedElementLeavesNoGhost`
- **BRIDGE-PRESENCE-EXIT-023** — The exit animation shall carry the diagnostics origin `"Presence"`.
  - Tests: `PresenceTests.TheExitCarriesThePresenceOrigin`

### The thread of a ghost's exit

- **BRIDGE-PRESENCE-EXIT-050** — A ghost's exit shall play on the thread `PrestoAvalonia.Thread` (BRIDGE-THREAD-073) asks for on the leaving element, read as it was drawn, so a value it inherited or a style gave it still counts. Under `PreferCompositor` an exit the compositor cannot carry shall fall back with the BRIDGE-PRESENCE-065 note, naming the element's type. The piece ghosts (BRIDGE-PRESENCE-EXIT-024) of a split block or an `AnimatedText` shall play on the UI thread whatever the thread, which is no fallback.
  - Tests: `PresenceThreadTests.AGhostPlaysOnTheThreadItsElementAskedForAsItLeft`, `PresenceTests.TheExitPlaysOnTheGhost`, `PresenceThreadTests.AnExitTheCompositorCannotCarryFallsBackAndIsNotedForItsElement`, `PresenceThreadTests.ASplitBlocksPieceGhostsStayOnTheUIThreadAndItsWholeGhostDoesNot`, `GlyphRevealThreadTests.PieceGhostsStayOnTheUIThread`
- **BRIDGE-PRESENCE-EXIT-051** — When a ghost has left the visual tree by the time its exit starts (its window closed or its overlay was cleared in the same turn), the exit shall play on the UI thread, so it still ends.
  - Tests: `PresenceTests.ClosingTheWindowMidExitOrBeforeItStartsStillDismissesTheGhost`, `PresenceTests.ExitGhostDisposesBitmapWhenOverlayIsClearedBeforeDismiss`
- **BRIDGE-PRESENCE-EXIT-052** — A ghost of an element with a render transform shall draw the same mid-exit on either thread: the element's transform first, then the exit's scale, rotation and translation, about the same origin.
  - Tests: `PresenceThreadTests.AGhostOfATransformedElementDrawsTheSameMidExitOnEitherThread`

### Batches

- **BRIDGE-PRESENCE-EXIT-038** — Departures that start a ghost under the same nearest `Panel` at or above their attachment point, outside an item container's template (else its top level), in one dispatcher turn shall form an exit batch.
  - Tests: `PresenceExitBatchTests.ClearingAListBottomUpStaggersTheGhostsTopRowFirst`, `PresenceExitBatchTests.TwoListsClearedInOneJobStaggerIndependently`
- **BRIDGE-PRESENCE-EXIT-039** — An exit batch shall start its members' exits in one job posted at `DispatcherPriority.Send` by its first departure, so they start before the next layout pass and render.
  - Tests: `PresenceExitBatchTests.AGhostStandsInTheOverlayUntilTheJobStartsItsExitBeforeAnyLayoutPass`
- **BRIDGE-PRESENCE-EXIT-040** — Each member's exit shall resolve function values and `Presto.Stagger` with its index in the batch and with the batch's ghosts as its targets. The batch is ordered by ghost position, line by line: two ghosts share a line when the vertical center of either lies between the other's top and bottom edges, each line measured against its topmost ghost; lines run top to bottom, each in the attachment point's `FlowDirection`; ties keep departure order.
  - Tests: `PresenceExitBatchTests.ClearingAListBottomUpStaggersTheGhostsTopRowFirst`, `PresenceExitBatchTests.AStaggerFromLastDelaysTheTopGhostMost`, `PresenceExitBatchTests.AGridStaggerOverAClearedUniformGridDelaysByCellDistance`, `PresenceExitBatchTests.ASingleRemovalPlaysAtIndexZeroOfOne`, `PresenceExitBatchTests.BarsOfDifferentHeightsOnOneBaselineLeaveLeftToRight`, `PresenceExitBatchTests.TopAlignedCardsOfDifferentHeightsLeaveLeftToRight`, `PresenceExitBatchTests.ARightToLeftLineLeavesRightToLeft`, `PresenceExitBatchTests.ARightToLeftLineOfItemsLeavesRightToLeft`
- **BRIDGE-PRESENCE-EXIT-055** — When a member's stagger measures positions (an auto grid, `StaggerFrom.Target` or `StaggerFrom.Point`), it shall measure where the batch's ghosts stand, in the top level's coordinates (BRIDGE-HELPERS-017), again for each batch, the piece ghosts of a text (BRIDGE-PRESENCE-EXIT-045) included.
  - Tests: `PresenceExitBatchTests.AnAutoGridMeasuresWhereTheGhostsStandForEachBatch`, `PresenceExitBatchTests.GhostsScatterFromAnElementThatStays`, `PresenceTextExitTests.AStaggerThatMeasuresPositionsStartsThePiecesByWhereTheirGhostsStand`
- **BRIDGE-PRESENCE-EXIT-059** — When an exit's value depends on the element's size (`FoldOut`, BRIDGE-RECIPES-130), it shall measure the ghost laid out, in a batch or alone.
  - Tests: `FoldRecipeTests.AGhostFoldsAboutItsEdge`, `FoldRecipeTests.AGhostInNoBatchFoldsAboutItsEdge`
- **BRIDGE-PRESENCE-EXIT-056** — When the origin of a member's stagger is an element that leaves in the same batch, is inside one, or is the item container around one, it shall be where that element's ghost stands.
  - Tests: `PresenceExitBatchTests.GhostsScatterFromTheGhostOfAnElementThatLeavesWithThem`, `PresenceExitBatchTests.GhostsScatterFromTheGhostOfTheContentOfAContainer`
- **BRIDGE-PRESENCE-EXIT-041** — Until its batch starts, a ghost shall stand in the overlay as its element was drawn.
  - Tests: `PresenceExitBatchTests.AGhostStandsInTheOverlayUntilTheJobStartsItsExitBeforeAnyLayoutPass`
- **BRIDGE-PRESENCE-EXIT-042** — When an element attaches again before its batch starts, `Presence` shall dismiss its ghost with no exit, end the wait it started, and leave the other members' order unchanged.
  - Tests: `PresenceExitBatchTests.AnElementRemovedAndInsertedAgainInOneJobLeavesNoGhostAndTheOthersKeepTheirIndices`
- **BRIDGE-PRESENCE-EXIT-043** — A ghost's `DataContext` shall be the leaving element's `DataContext`.
  - Tests: `PresenceExitBatchTests.ASingleRemovalPlaysAtIndexZeroOfOne`, `PresenceExitBatchTests.AnElementRemovedAndInsertedAgainInOneJobLeavesNoGhostAndTheOthersKeepTheirIndices`
- **BRIDGE-PRESENCE-EXIT-044** — Under `ReduceAll`, a departure whose exit `ReduceAll` makes instant (not a `WhenReduced` form) shall start at the departure, outside any batch.
  - Tests: `PresenceExitBatchTests.UnderReduceAllAClearLeavesNoGhostInTheSameCall`, `PresenceTextExitTests.ReduceAllLeavesNoGhost`
- **BRIDGE-PRESENCE-EXIT-045** — The piece ghosts of a `TextBlock` or `AnimatedText` shall be their own batch (BRIDGE-PRESENCE-EXIT-024), started at the departure, and `AnimateExit` and hides shall start at once and join no batch.
  - Tests: `PresenceTextExitTests.AnIndexStaggerStartsTheGhostsInReadingOrder`, `PresenceTests.AnimateExitGhostsAnAttachedControlThatIsThenRemoved`, `PresenceVisibilityTests.GhostModeClosesTheSlotAtOnceWhileAGhostExits`

- **BRIDGE-PRESENCE-EXIT-054** — An exit batch's members on the compositor shall share compiled tracks when their values and timing agree (BRIDGE-THREAD-079).
  - Tests: `PresenceThreadTests.ABatchOfFortyRowsCompilesOnce`

### Text ghosts

- **BRIDGE-PRESENCE-EXIT-024** — When the leaving element is a `TextBlock` or `AnimatedText` whose `TextReveal.Pieces` is not `None` and the exit is not a reduced form, it shall leave as one ghost per piece, each standing in its piece's slot under one shared host, the ghosts being the exit's targets in reading order.
  - Tests: `PresenceTextExitTests.EachGhostStandsInItsPiecesSlot`, `PresenceTextExitTests.AnIndexStaggerStartsTheGhostsInReadingOrder`, `PresenceTextExitTests.TextExitRecipesAnimateEveryGhostToItsEndAndDismissTheHost`, `GlyphRevealTests.ALeavingTextHasOneGhostPerPieceInItsSlotKnowingItsLine`, `GlyphRevealTests.AnExitAnimatesEveryGhostToItsEndAndDismissesTheHost`
- **BRIDGE-PRESENCE-EXIT-025** — Piece ghosts shall carry their line index, index in line and the text's line height, so `StaggerByLine` and `LineHeightOf` work on them.
  - Tests: `PresenceTextExitTests.StaggerByLineStartsEveryGhostOfALineAfterEveryGhostOfTheLineBefore`, `PresenceTextExitTests.LineHeightOfAGhostIsTheBlocksLineHeight`, `PresenceTextExitTests.CharCascadeOutStartsEachLinesGhostsAfterTheLineBefore`
- **BRIDGE-PRESENCE-EXIT-026** — With more than 256 pieces (`PieceGhosts.Max`) at the asked level, the ghosts shall coarsen chars → words → lines, then fall back to one whole-element ghost.
  - Tests: `PresenceTextExitTests.OverTheCapGhostsCoarsenFromCharsToWordsToLinesToOneWholeGhost`
- **BRIDGE-PRESENCE-EXIT-027** — A masked text (`TextReveal.Mask`) shall clip each piece ghost to its piece's box.
  - Tests: `PresenceTextExitTests.AMaskedLineGhostIsClippedToItsLineBox`
- **BRIDGE-PRESENCE-EXIT-028** — A block still split by an in-flight arrival shall be ghosted from its live pieces as drawn; otherwise it shall be split for the snapshot and the split reverted before the call returns. An `AnimatedText` shall be ghosted from its own pieces as drawn.
  - Tests: `PresenceTextExitTests.LeavingMidRevealGhostsTheLivePiecesAsDrawn`, `GlyphRevealTests.LeavingMidRevealGhostsThePiecesWhereTheyAreDrawn`
- **BRIDGE-PRESENCE-EXIT-029** — A reduced exit on such a text shall play on one whole-element ghost.
  - Tests: `PresenceTextExitTests.ReducedTextExitRecipesFadeOneWholeGhostOverShort`

### AnimateExit

- **BRIDGE-PRESENCE-EXIT-030** — `AnimateExit` shall play the exit on a ghost of the control drawn where the control is now, where its `Motion` states have it on either thread included, clipped as a departure is, so the caller can remove the control in the same frame.
  - Tests: `PresenceTests.AnimateExitGhostsAnAttachedControlThatIsThenRemoved`, `MotionPresenceTests.AnExitStartsWhereTheStateHasTheElement`, `BuilderRecipePagesTests.ClosingAToastRemovesItAtOnceAndPlaysItsExitOnAGhost`
- **BRIDGE-PRESENCE-EXIT-031** — `AnimateExit` shall return `null` and play nothing when the control has no visual parent or top level, or no ghost can be drawn (BRIDGE-PRESENCE-EXIT-022).
  - Tests: `PresenceTests.AnimateExitGhostsAnAttachedControlThatIsThenRemoved`
- **BRIDGE-PRESENCE-EXIT-032** — Canceling the animation `AnimateExit` returns shall remove the ghost.
  - Tests: `PresenceTests.CancelingTheExitRemovesTheGhost`
- **BRIDGE-PRESENCE-EXIT-053** — `AnimateExit` shall follow the control's thread as a departure does (BRIDGE-PRESENCE-EXIT-050) and return a `ThreadedAnimation` for the thread it got; awaiting it once the exit has completed, its ghost already dismissed, shall complete; after a cancel or revert it stays pending, as any interrupted animation's `Then` does.
  - Tests: `PresenceTests.CancelingTheExitRemovesTheGhost`, `PresenceThreadTests.AnimateExitOnTheCompositorCanBeAwaitedAfterItsGhostHasGone`
- **BRIDGE-PRESENCE-EXIT-033** — The `Action<AnimationBuilder>` overload shall behave as the builder overload with `Presto.Build(exit)`.
  - Tests: `AnimationBuilderBridgeTests.ALambdaExitPlaysOnAGhostAsItsBuilderDoes`
- **BRIDGE-PRESENCE-EXIT-034** — When the control is not effectively visible (it or an ancestor is hidden), or it or any ancestor has opacity 0, `AnimateExit` shall return `null` and draw no ghost, as a departure does (BRIDGE-PRESENCE-EXIT-005/006).
  - Tests: `PresenceTests.AnimateExitGhostsNothingHiddenOrAtOpacityZeroItselfOrThroughAnAncestor`
- **BRIDGE-PRESENCE-EXIT-036** (inherited) — `AnimateExit` shall apply none of the other departure rules (loaded parent, page hosts, lists, single-child branch) and start no `Wait`.
  - Tests: `PresenceTests.AnimateExitGhostsAPageAPrestoTransitionHosts`, `PresenceModeTests.AHeldHideAndAnImperativeExitStartNoWait`

### Defaults

- **BRIDGE-PRESENCE-EXIT-035** (inherited) — When `Exit` is not set, and no style setter withdrew one in the same departure (BRIDGE-PRESENCE-031), a departure shall create no ghost and play nothing.
  - Tests: `PresenceTests.WithoutAnExitADepartureLeavesNoGhost`

## Invariants

- A ghost exists only while its exit waits for its batch or runs; its host is in the overlay exactly from the departure to the exit's completion or cancellation, or to its dismissal by a re-attach before its batch starts, by a confirmed transfer or with its layer.
- The leaving element is never animated by its exit and is left at its base values.

## Edge cases

- Clearing a list (`Reset`) ghosts every row that was drawn.
- A departure with no `Exit` still reverts the arrival.
- A `StaggerFrom.Target` that has left the tree with no ghost in the batch has no place in the window, so the batch's job throws (BRIDGE-HELPERS-041).
- Content that was animating inside the element holds still in the ghost: a snapshot is a bitmap.

## Threading and lifetime

- UI thread only. The ghost host's `LayoutUpdated` handler lives as long as the host and leaves with it, and so do the ghost's handlers on its layer's detach and visibility.
- Open exit batches are a static, process-wide map keyed by visual, emptied by the job that starts them.
- A UI-thread exit runs with `WhenDetached.Continue` and a compositor one through its mirror, both on the current engine; dismissal is idempotent and always disposes the snapshot bitmaps and releases any `PresenceMode.Wait` barrier, even if the overlay was already cleared or starting the exit threw.

## Reduced motion

- The exit's `ToParams()` resolves `WhenReduced` and `ReduceAll`. A reduced exit on split text uses one whole ghost. Under `ReduceAll` the exit completes at once and no ghost is left.

## Allocation

- Not on the tick path. Each exit allocates its bitmap(s), images, canvases and params; the per-layout-pass re-placement allocates nothing beyond the clip intersection.

## Provenance

- No upstream counterpart.

## Decisions

- **Exits play on a ghost.** On removal the element is snapshotted at the window's render scaling into a non-hit-testable `Image` in the nearest `OverlayLayer` at its drawn slot, clipped to its former ancestors' clip boxes; the exit plays on the ghost, the real control is untouched, and the ghost leaves the overlay when its animation completes or is canceled or reverted, so a scope revert clears it. `Presence.Exit` (attached) and `PrestoAvalonia.AnimateExit` (imperative, `null` when not on screen) are the two surfaces. Reason: Avalonia cannot keep a removed control mounted as Framer's `AnimatePresence` does, since an item container can be recycled and a panel child re-added the moment it leaves, while at `DetachedFromVisualTree` the control still renders into a bitmap and `AttachmentPoint` is the still-attached parent; clipping keeps a row leaving a scrolled list inside the list, and render scaling keeps it crisp. Rejected: enter and leave inside layout transitions, which need a presenter hook, not a layout hook.
- **Ghosts of a leaving sheet's content leave with it.** A ghost in a nested layer, such as a sheet's, is clipped by what the layer is in and hidden when it closes, and its exit then ends at once. Reason: a row should not outlive the surface it was on. A window that closes or hides is another case: its exits run to completion (BRIDGE-PRESENCE-EXIT-021). Rejected: handing the ghosts to the window's layer as the sheet closes.
- **A nested layer's ghosts are not clipped by what is above the layer.** Reason: the layer is clipped there already, and a clip computed from it would go stale while the layer slides by a render transform, which brings no layout pass.
- **Motion drawn outside its element uses the nearest layer.** See ARCHITECTURE §4.
- **A manager counts as a single-child wrapper to `Presence`.** See BRIDGE-PRESENCE.
- **A ghost only when the element leaves on its own.** An element is ghosted only when `AttachmentPoint` is still attached and every visual between it and the removed subtree's root has exactly one visual child. Reason: it separates an item removed from a list (its container wraps only it) from a page navigated away, which takes many elements with it and should leave no ghost of each; a closing window has a null `AttachmentPoint`.
- **An exit needs a loaded parent.** A departure exits only out of a loaded parent, the mirror of the arrival rule. Reason: a view shown again re-creates its item containers before it has loaded, which ghosted every row.
- **The snapshot borrows the removed branch's styles.** The branch's logical root is lent to the nearest logically attached ancestor with its `DataContext` pinned for the render, then released; the transform the shorthands hold is suspended by emptying the composer's group and moved onto the ghost as a `MatrixTransform`, while other render transforms stay baked in. The snapshot is a still frame. Reason: Avalonia strips a removed branch's styles and dynamic resources before any detach event fires, and a compositor snapshot is impossible once the composition visual is gone; emptying the group changes no property, so the composer does not re-assert; `RenderTargetBitmap` bakes in the render transform and crops to the untransformed box.
- **A removed item's container inherits from its panel until its ghost is made.** The panel is lent as its inheritance parent while the departure is classified, its mirroring read and the ghost rendered. Reason: Avalonia takes a removed item's container out of the logical tree while it still stands in the panel, so in a right-to-left window it had fallen back to left to right, and its exit ran and was ordered the wrong way.
- **The snapshot lays out text and recomputes mirroring first.** Text blocks whose measure is invalid are measured and arranged again with the constraint and box they had, and Avalonia is told to recompute mirroring for the cut branch. Reason: inherited values that go and come back invalidate a `TextBlock`, which then draws its text left-aligned whatever its alignment, and a visual cut from its parent keeps the mirroring it was drawn with there.
- **Ghosts of virtualized rows use the last drawn slot.** Content of a container in a `VirtualizingPanel` records where it is drawn after each layout pass and its ghost uses that slot, clipped only by what is outside the item container. Reason: a virtualizing panel moves a removed item's container before the content detaches, and the recycled container clipped the ghost to itself.
- **Ghosts are re-placed on every layout pass.** A ghost's host is re-placed and its clip recomputed on each layout pass while it lives. Reason: placing it once at the exit's start left ghosts shifted and outside their card after a scroll mid-exit. Rejected: hosting ghosts in a layer inside the nearest clipping ancestor (reason not recorded).
- **A ghost follows layout, not the render transforms under its layer.** The transforms between the attachment point and the layer are kept as they were when the exit started (BRIDGE-PRESENCE-EXIT-060). Reason: a panel that slides its new content in moves to its start in the turn the old content leaves, and the ghost jumped there on its first layout pass, then stood still while the panel slid, since a render transform brings no layout pass. Rejected: following the transform on every frame, which draws the leaving content sliding in with the arriving.
- **A ghost's host takes the flow direction of the place its element left.** The host is as wide as its layer and is mirrored when the attachment point is drawn mirrored, and positions and clips are converted into its coordinates. Reason: an overlay layer is never mirrored but its children are, about their own width, so a host with no width drew left of the window, and a mirrored element's `X` runs the other way, so an exit with `X(20)` has to move its ghost as it would have moved the element. Piece ghosts stay left to right inside the host, as the slots of a split are. Rejected: a left-to-right host for every ghost, which places it right and slides it the wrong way.
- **The window's clip follows the window's size.** Reason: a right-to-left window grows away from the ghost's side, so the box it had at the exit's start would cut the ghost off, and the window's edge clips what a shrinking one loses anyway.
- **A ghost's picture is turned to how the window shows it.** Reason: Avalonia never mirrors an `Image`, and renders a visual still in a mirrored parent as that parent lays it out, so a ghost of a hidden control in a right-to-left window showed its text backwards.
- **Presto caps every overlay layer it draws in.** Reason: Avalonia's `OverlayLayer` desires all the space it is offered, so a `VisualLayerManager` in a scroller worked until the first ghost created its layer, then threw in the next measure with infinite space, often long after and on another page. Rejected: asking the app for a `Width` and `Height`, as the guide did, which our own Schedule page missed.
- **Exit builders animate only what an `Image` has.** An exit animates transform shorthands, `Opacity`, effects and other `Image` properties; a property only the original control has (such as `Background`) throws as on any other target, as the docs on `Exit` say. Reason: a consequence of the ghost being an `Image`.
- **A ghost's clip is not inflated for blur.** Effect shorthands apply to the ghost directly. Reason: the clip box is the set of ancestor clips that would have cut the live element's blur too.
- **`AnimateExit` ghosts only what is drawn.** A control hidden or at opacity 0, itself or through an ancestor, gets no ghost and `null`, by the same on-screen test a departure uses. Reason: a snapshot of an undrawn control would pop into view as it exits; before, `AnimateExit` ghosted it anyway, unlike a departure.
- **Exit ghost animations stay registered and become released once dismissed.** A ghost's exit registers with the scope current at the departure, and counts as released (CORE-SCOPE) once its ghosts are dismissed. Reason: a scope's revert mid-exit still cancels the exit and dismisses the ghosts, and once dismissed nothing the exit changed is on screen, so a long-lived scope that swaps content does not grow by one exit per swap. Rejected: creating them outside the current scope, as `PieceGhosts` does for its split, which would let ghosts keep playing over the next page after a navigation.
- **Exit batches close at the end of the dispatcher turn, not after the next layout pass.** Reason: a collection change detaches its containers synchronously, within the job that changed the collection (`Clear`, a run of `RemoveAt`, an `ItemsSource` swap), so a job posted at `DispatcherPriority.Send` from the first departure runs after every departure of the change, and before layout and render. One job drains every batch open in the turn. Rejected: closing on `ItemChanges.AfterLayout` as arrivals do, which runs after a render, so every ghost would draw a frame at rest and the stagger would start a frame late.
- **Ghosts stand still until their batch starts.** A ghost added to the overlay at its detach shows the element as drawn until the batch's job starts its exit. Reason: no frame is drawn in between, and if one were, the ghost would look as the element did. Accepted: an exit with explicit `from` values would show its element's look for that frame.
- **Exit batches are keyed by the nearest `Panel` at or above the attachment point outside an item container's template, else its top level.** Reason: this mirrors the arrival key, so a list's rows form one batch and two lists cleared together form two, each with its own index. Rejected: one batch per turn, which would stagger the second list on from the first list's last row.
- **Members are ordered by their ghosts' positions, not by departure order, line by line.** Lines run top to bottom, each left to right, or right to left when the attachment point's `FlowDirection` is `RightToLeft`; ties keep departure order. Two ghosts share a line when the vertical center of either lies between the other's top and bottom edges, each line measured against its topmost ghost. Reason: removal order is whatever the view model did, while where a ghost stands is what the reader sees, and a reader sees bars on one baseline as one line, read left to right; ordering by top edges made height decide the order, which no layout means. The center rule is symmetric, so bars on a baseline and top-aligned cards both form one line, while rows that touch do not; measuring against each line's topmost ghost keeps a masonry layout from chaining into one line. Rejected: ordering by bottom edges, which reverses top-aligned cards of different heights; an opt-in sort key (`Presence.ExitOrder`), a setting nobody knows to reach for, to fix a default that contradicts its own reason; the items' former indices, which a `Reset` does not report and a non-list panel does not have.
- **A ghost carries its element's `DataContext`.** Reason: function values on an exit receive the ghost (an `Image`), so without it a per-item exit could not read its item. The ghost has no bindings, so pinning the context has no other effect.
- **One `Exit` per element, no batch-only exit.** A delete and a clear use the same builder, and a lone delete is index 0 of 1. Reason: a stagger already does nothing for one element, and function values see the total, so a builder can tell a clear from a delete if it must. Rejected: a `Presence.BatchExit`, which would double every exit rule (pieces, reduced forms, `Wait`).
- **No ordering between batches.** Two batches that close in one turn start together. Reason: `Wait` already orders the step that matters, and an order between unrelated lists would need a shared host and an order key nothing else uses. Rejected: a `Presence.ExitOrder`, and an awaitable `Presence.WhenExited(host)`.
- **`ReduceAll` exits do not batch**, except a `WhenReduced` form, which `ReduceAll` leaves alone and is not instant. Reason: they complete inside their creation and land everything at once, so there is no stagger to honor, and deferring them would break the same-call guarantees of BRIDGE-PRESENCE-030/-044/-055 and BRIDGE-PRESENCE-EXIT-020.
- **Split text starts its piece ghosts at the departure.** A leaving split `TextBlock` is its own batch of pieces in reading order, never merged with sibling rows. Reason: its targets and order are complete at the departure, as its arrival plays on its pieces, so deferring it would change nothing a reader sees.
- **An element attaching again before its batch starts leaves the batch.** Its ghost is dismissed with no exit played, the `Wait` it started ends, and the other members keep their order. Reason: a remove-then-insert in one turn is not a departure, as BRIDGE-PRESENCE-EXIT-010 says for a ghost that has started.
- **A confirmed transfer dismisses the leaver's ghost; the ghost is still made.** A row leaving a grouped list is ghosted at its detach as any removed row is, and the transfer's confirmation, in the arriving container's first layout pass, dismisses the ghost the way an element attaching again does (BRIDGE-PRESENCE-EXIT-010, -042). Reason: the removal detaches the row before the matching add is known, and confirmation needs the arriving container laid out, after the batch job has already started the exit; layout comes before render, so the ghost is never drawn, and a declined transfer keeps it, so a row never vanishes without motion. Rejected: deferring a grouped list's ghosts to its next layout pass, which would leave every ordinary removal in a grouped list a frame late.
- **A batch's ghosts are laid out before its exits are created when a stagger depends on the group or a value on the ghost's size.** Only the layer the ghosts stand in is measured and arranged. Reason: the job starts the exits before the layout pass that would place the ghosts, so every one would be measured in the overlay's corner. Rejected: `UpdateLayout` on the window, which would lay out the list that is still changing; starting the exits after the next layout pass, which BRIDGE-PRESENCE-EXIT-039 rules out.
- **An origin that leaves is its ghost.** Reason: a clicked row that is removed with the others is the natural origin, and once detached it has no position of its own.
- **Batched exits register with the scope of their departure.** The job makes the scope current at each departure current while it creates that exit. Reason: the job runs outside the code that removed the element, and BRIDGE-PRESENCE-EXIT-037 ties an exit to that scope.
- **Ghost dismissal is idempotent and never gates bitmap disposal or `Wait` release on overlay removal.** `ExitGhost.Dismiss` tracks a `_dismissed` flag, removes the host from the overlay without returning early when it is already absent, clears each ghost's `Source` and disposes its bitmap, and invokes the wait-release callback; `ExitGhost.Place` disposes snapshot bitmaps on exception and `ExitGhost.Start` calls `Dismiss` on exception after restoring `CurrentScope`. Reason: gating cleanup on `_overlay.Children.Remove(_host)` leaked native `WriteableBitmap`s and wedged `PresenceMode.Wait` whenever the overlay was cleared first, and a bad exit property (such as a non-`Image` property) threw out of `Start` leaving an orphaned ghost, live bitmap, and permanent wait hold.
- **One end callback ends an exit.** `Timer` and `CompositorAnimation` run one internal callback once, whether the animation completes, is canceled, is reverted or loses its last tween or track, after the builder's own `OnComplete` and `OnPause`; ghosts, held hides and `PrestoPageTransition` end through it. Attached to an animation that has already ended, as an instant one has, it runs at once. On the compositor it also runs after `Then` has resolved, since a revert winds the mirror back. Reason: each site wrapped `OnComplete` and `OnPause` and checked `Canceled` by hand, a muted completion fired neither, and the compositor has no pause callback to wrap. Each holds one callback: in Debug builds, setting a different one while one is pending fails an assertion, and setting the same one again is allowed, as a popover does when its close turns back. A caller that hooks an animation again keeps one callback for it, or takes the pending one off first. Reason: nothing needs two, every cleanup depends on the hook, and a second callback used to replace the first without a word; the suites run in Debug, so they check every path they cover. Rejected: an `OnPause` on `CompositorAnimationParams`, a public surface for an internal need; a list of callbacks, which an animation that moves between threads would pile up and each animation would carry.
- **The thread is read while the element is styled for its snapshot.** Reason: at the visual detach a removed element has already lost its inherited values and style setters, so a plain read would see the default; the snapshot lends them back (BRIDGE-PRESENCE-EXIT-014).
- **Ghosts animate one by one.** Each ghost's compositor exit is an animation of its own, created with its batch index and the batch's ghosts as targets. Reason: each ghost is dismissed when its own exit ends, and an element attaching again cancels only its own. Rejected: one compositor animation over the whole batch, which holds every ghost until the last ends.
- **The exits of piece ghosts stay on the UI thread**, an `AnimatedText`'s too, whose arrivals and held exits do not. Reason: a text leaves as up to 256 ghosts, and the recipes for them blur and mask. A whole-element ghost of a block follows the thread like any other.
- **`Popover.Close` keeps its own thread.** A popover's ghost plays on the UI thread whatever its presenter inherits. See BRIDGE-POPOVER.
- **The ghost's own transform and the composition transform multiply.** The ghost keeps the element's shorthand transform as its render transform on both threads. Reason: Avalonia applies a visual's render transform first and then its composition scale, rotation and translation about the same origin, the order `RenderTransformComposer` gives shorthands over a foreign transform, so nothing needs wrapping or converting.
- **A dismissed compositor exit is canceled, not reverted, and counts as released.** Reason: a revert winds the mirror back to its start, so a handle awaited later would never complete, and restoring a ghost that is gone shows nothing.
- **`AnimateExit` returns a `ThreadedAnimation`.** Reason: the exit may be either kind of animation, and this is the handle the other thread-aware entry points return; code that only keeps, cancels or awaits it recompiles unchanged.
- **A leaving block exits as one ghost per piece.** See BRIDGE-TEXTREVEAL.
- **One overlay host per text exit.** See BRIDGE-TEXTREVEAL.
- **Hiding split text follows `HideMode`.** See BRIDGE-TEXTREVEAL.
- **Every arrival and departure is classified once, by one rule.** See BRIDGE-PRESENCE.
- **One tracker per element; a detach snapshots the exit before reverting the arrival.** See BRIDGE-PRESENCE.
- **Lists decide for their items; realization and recycling play nothing.** See BRIDGE-PRESENCE.
- **A `Move` is tracked as a move.** See BRIDGE-PRESENCE.
- **A Presto page transition counts as navigation.** See BRIDGE-PRESENCE.
- **`Presence.Mode` is `Sync` or `Wait`; there is no `popLayout`.** See BRIDGE-PRESENCE.
- **A content size host owns its size.** See BRIDGE-CONTENTSIZE.
- **Features that manage their own lifetimes pass `WhenDetached.Continue`.** See BRIDGE-HELPERS.

## Non-goals

- Keeping or animating the real control after removal.
- Animating content inside the ghost; only the ghost's transform shorthands, `Opacity` and effects animate.

## Open items

- BRIDGE-PRESENCE-EXIT-022: only the zero-size half is pinned; an element with no overlay layer above it or in its top level is not built headlessly.
- An exit that does not autoplay is dismissed at once on the compositor, where on the UI thread its ghost stands until the exit is played: an unstarted compositor animation reads as finished (BRIDGE-THREAD, Open items).
