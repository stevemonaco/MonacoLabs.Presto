---
id: BRIDGE-PRESENCE
title: Presence lifecycle (classification, arrivals, show and hide, modes)
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto.Avalonia/Presence.cs
  - MonacoLabs.Presto.Avalonia/Presence.Arrivals.cs
  - MonacoLabs.Presto.Avalonia/ArrivalBatch.cs
  - MonacoLabs.Presto.Avalonia/PresenceTracker.cs
  - MonacoLabs.Presto.Avalonia/PresenceWaiting.cs
  - MonacoLabs.Presto.Avalonia/HideBatch.cs
  - MonacoLabs.Presto.Avalonia/PresenceMode.cs
  - MonacoLabs.Presto.Avalonia/PresenceHideMode.cs
  - MonacoLabs.Presto.Avalonia/PresenceMoment.cs
  - MonacoLabs.Presto.Avalonia/ItemChanges.cs
  - MonacoLabs.Presto.Avalonia/ItemContainers.cs
  - MonacoLabs.Presto.Avalonia/Targets/VisibilityHold.cs
types:
  - Presence
  - PresenceHideMode
  - PresenceMode
tests:
  - PresenceLifecycleTests
  - MorphSurfaceTests
  - FoldRecipeTests
  - PresenceThreadTests
  - PresenceArrivalBatchTests
  - PresenceExitBatchTests
  - MotionPresenceTests
  - PresenceModeTests
  - PresenceVisibilityTests
  - PresenceEnterOnShowTests
  - PresenceExitOnHideTests
  - PresencePageTransitionTests
  - PresenceTextExitTests
  - WhenDetachedTests
  - ReorderContainerTests
  - ItemTransferTests
  - PopupSpikeTests
  - NestedLayerTests
  - TextRevealTests
  - GlyphRevealTests
  - GlyphRevealThreadTests
  - ReferencePagesTests
  - VisibilityPageTests
upstream: []
depends:
  - BRIDGE-PRESENCE-EXIT
  - BRIDGE-REVEAL
  - BRIDGE-INIT
  - BRIDGE-TARGETS
  - BRIDGE-HELPERS
  - BRIDGE-TEXTREVEAL
  - BRIDGE-THREAD
  - BRIDGE-MOTION
  - BRIDGE-PAGES
  - BRIDGE-DECLLAYOUT
  - CORE-BUILDER
  - CORE-ANIMATION
  - CORE-STAGGER
  - CORE-REDUCED
  - CORE-DIAGNOSTICS
---

# Presence lifecycle (classification, arrivals, show and hide, modes)

## Purpose

`Presence` is the bridge's lifecycle layer: attached `AnimationBuilder`s that play when an element appears with its view (`Initial`), arrives on its own into a loaded view (`Enter`), either (`Arrive`), is scrolled into view (`Reveal`, BRIDGE-REVEAL) or leaves on its own (`Exit`, played on a ghost, BRIDGE-PRESENCE-EXIT). One tracker per element classifies every arrival and departure by one rule, so the moments never disagree. This spec covers the classification, arrivals and their batches, the element a batch's stagger starts from (`IsOrigin`), the element's own `IsVisible` flips (`HideMode`) and what they play inside it (`EnterOnShow`, `ExitOnHide` with `HideOrder`), `Mode` (`Sync`/`Wait`) and the interplay with Presto page transitions. `Animate.OnAttached` (BRIDGE-ATTACH) is the unclassified trigger beside it.

## Requirements

### Tracking

- **BRIDGE-PRESENCE-001** — When any of `Initial`, `Enter`, `Arrive`, `Reveal` or `Exit` is set non-null or `EnterOnShow` or `ExitOnHide` is set true on a control, `Presence` shall start tracking the control's attaches, detaches and `IsVisible` changes.
  - Tests: `PresenceLifecycleTests.InitialPlaysOnlyWithTheViewAndEnterOnlyOnItsOwn`, `PresenceExitOnHideTests.HidingTheHostPlaysItsContentsExitsInPlaceInTreeOrderAndThenHidesIt`
- **BRIDGE-PRESENCE-002** — When every lifecycle builder is cleared and `EnterOnShow` and `ExitOnHide` are false, `Presence` shall stop tracking and revert the running arrival and any held hide.
  - Tests: `PresenceLifecycleTests.ClearingEveryLifecycleBuilderRevertsTheArrival`, `PresenceVisibilityTests.ClearingTheBuildersMidHoldReleasesTheHold`, `PresenceExitOnHideTests.HoweverTheHideEndsNothingIsLeftAndTheEngineIdles`
- **BRIDGE-PRESENCE-003** (inherited) — Setting a builder on a control that is attached and loaded (`Control.IsLoaded`), with no arrival running, shall play nothing until the control's next arrival or show.
  - Tests: `PresenceLifecycleTests.ABuilderSetOnAnAttachedElementPlaysNothingUntilItsNextArrival`
- **BRIDGE-PRESENCE-057** — When `Initial`, `Enter`, `Arrive` or `Reveal` is changed or cleared while another lifecycle builder stays set and an arrival is running, `Presence` shall revert the arrival and play its moment's builder from the builders now set (BRIDGE-PRESENCE-014), or nothing when that moment has none left.
  - Tests: `PresenceLifecycleTests.ChangingOrClearingOneBuilderWhileOthersStaySetRestartsTheArrivalWithTheNewSet`
- **BRIDGE-PRESENCE-004** (inherited) — While `Design.IsDesignMode` is true, setting a lifecycle property shall start no tracking.
  - Tests: `PresenceLifecycleTests.NothingIsTrackedInDesignMode`

### Classifying an arrival

- **BRIDGE-PRESENCE-005** — `Presence` shall classify an arrival once: when the control attaches to the visual tree, or, for an arrival builder first set between the attach and `Loaded`, when that builder is set; never at `Loaded`.
  - Tests: `PresenceLifecycleTests.EverythingShownWithTheWindowArrivesAsInitial`, `PresenceLifecycleTests.AnEnterAContainerQuerySetsOnANewRowPlaysAsItArrives`
- **BRIDGE-PRESENCE-006** — The arrival shall walk up the control's visual ancestors past those that are not loaded, are not a `Panel` and have exactly one visual child or are a `VisualLayerManager`, whatever layers it holds, and shall classify as `Enter` when the first ancestor that stops the walk is loaded (`Control.IsLoaded`). From an item container's template, whatever panels it holds, the walk shall continue at the container itself.
  - Tests: `NestedLayerTests.ContentUnderAManagerClassifiesTheSameWhateverLayersItHolds`, `PresenceLifecycleTests.AChildAddedToALoadedPanelEnters`, `PresenceLifecycleTests.SwappedInContentEntersWhileTheContentOfItsViewIsInitial`, `PresenceLifecycleTests.APanelInAContainersTemplateDoesNotDecideTheMoment`
- **BRIDGE-PRESENCE-007** — When the walk stops at an ancestor that is not loaded (a `Panel`, or one other than a `VisualLayerManager` with other than one visual child, neither in an item container's template) or reaches the root, the arrival shall classify as `Initial`.
  - Tests: `PresenceLifecycleTests.EverythingShownWithTheWindowArrivesAsInitial`, `PresenceLifecycleTests.ElementsAddedTogetherInOneSubtreeAreInitial`, `PresenceLifecycleTests.TheOnlyRowOfAListNavigatedInIsInitialEvenThroughSingleChildWrappers`, `PopupSpikeTests.PopupContentArrivesAsInitialAndOnReopenAsEnterUnlessItsTemplateWrapsItWithSiblings`, `PresenceLifecycleTests.APanelInAContainersTemplateDoesNotDecideTheMoment`
- **BRIDGE-PRESENCE-008** — When a view is shown again, the arrivals inside it shall classify as `Initial` again.
  - Tests: `PresenceLifecycleTests.AViewShownAgainIsInitialAgain`, `PresenceLifecycleTests.AViewPutStraightBackIsInitialAgainWithoutGhosts`
- **BRIDGE-PRESENCE-009** — When the walk reaches the content of a page host whose `PageTransition` is a `PrestoPageTransition` (a `TransitioningContentControl` or `NavigationPage` presenter, a `TabControl`'s content presenter, a `Carousel` item container), the arrival shall classify as `Initial`, so a page root's `Enter` does not play and its `Initial` does.
  - Tests: `PresencePageTransitionTests.APageRootsEnterDoesNotPlayUnderAPrestoTransition`, `PresencePageTransitionTests.APageRootsInitialPlaysUnderAPrestoTransition`, `PresencePageTransitionTests.ANavigationPageRootNeitherEntersNorLeavesAGhost`, `PresencePageTransitionTests.ATabPageNeitherEntersNorLeavesAGhost`, `PresencePageTransitionTests.ACarouselPageNeitherEntersNorLeavesAGhost`
- **BRIDGE-PRESENCE-099** — When the walk reaches a loaded `MorphSurface`, the root of the content it swaps in shall play nothing, and an element inside that content shall classify as `Initial`.
  - Tests: `MorphSurfaceTests.ThePresenceOfAContentsRootStaysOutOfTheMorph`
- **BRIDGE-PRESENCE-010** — When the control is an item container, or (in) the content of one, and its list has been watched for one finished layout pass, an arrival the walk calls `Enter` shall stay `Enter` only when the control's item (`DataContext`) was just added; otherwise the list decides. A container's list is the `ItemsControl` hosting its items panel, so a container nested in a `TreeView` section belongs to that section.
  - Tests: `PresenceLifecycleTests.ItemsAListLoadsWithAreInitialAndItemsAddedLaterEnter`, `PresenceLifecycleTests.AVirtualizedListStillEntersAddedItemsAndExitsRemovedOnes`, `PresenceLifecycleTests.APageInATreeViewSectionBelongsToTheSection`, `PresenceLifecycleTests.APageRemovedFromATreeViewSectionExits`
- **BRIDGE-PRESENCE-011** — When the list realizes a row for an item it already had (as it does while scrolling), the arrival shall classify as a realization, which plays no `Initial`, `Enter` or `Arrive` (only `Reveal`, BRIDGE-REVEAL).
  - Tests: `PresenceLifecycleTests.ScrollingAVirtualizedListPlaysNothingAndLeavesNoGhosts`
- **BRIDGE-PRESENCE-012** — When the list hosts a row for an item it has just moved, the arrival shall play nothing.
  - Tests: `ReorderContainerTests.AMovePlaysNeitherTheEnterNorTheExitOfTheMovedRow`, `ItemTransferTests.AMoveInAGroupedListIsNoTransferAndPlaysNothing`
- **BRIDGE-PRESENCE-059** — When the list hosts a row for an item it has just received through a transfer (BRIDGE-DECLLAYOUT), the arrival shall play nothing.
  - Tests: `ItemTransferTests.ARowMovedToAnotherListFliesWithoutExitOrEntranceAndItsArmResumesAfterLanding`, `ItemTransferTests.RemovingAndReinsertingAnItemInOneGroupedListFliesWithoutExitOrEntrance`, `ItemTransferTests.AnAddBeforeItsRemovalDoesNotFlyAndExitsAndEnters`, `ItemTransferTests.ListsWithoutASharedGroupDoNotFlyAndExitAndEnter`
- **BRIDGE-PRESENCE-060** — When that transfer is declined at the arriving container's first layout pass (BRIDGE-DECLLAYOUT), `Presence` shall then play the arrival the row would have played without the group, laid out.
  - Tests: `ItemTransferTests.ACollapsedDestinationLetsTheLeavingContainerExitAndTheArrivingOneEnter`
- **BRIDGE-PRESENCE-013** (inherited) — When the list has just reset, a row it realizes shall classify as `Initial`.
  - Tests: `PresenceLifecycleTests.ARowRealizedAfterAResetIsInitial`

### Playing an arrival

- **BRIDGE-PRESENCE-014** — An `Initial` arrival shall play `Initial ?? Arrive` and an `Enter` arrival `Enter ?? Arrive`; an element with only `Initial` plays nothing on an enter, and one with only `Enter` nothing on an initial load.
  - Tests: `PresenceLifecycleTests.InitialPlaysOnlyWithTheViewAndEnterOnlyOnItsOwn`, `PresenceLifecycleTests.ASetInitialOrEnterWinsOverArriveForItsOwnMoment`
- **BRIDGE-PRESENCE-015** — An arrival animation shall apply its start values in the turn the control attaches, before its first frame is drawn.
  - Tests: `PresenceLifecycleTests.InitialPlaysOnlyWithTheViewAndEnterOnlyOnItsOwn`
- **BRIDGE-PRESENCE-098** — When `Initial`, `Enter` or `Arrive` is set on a control that is attached and not yet loaded, and no arrival has played since that attach, `Presence` shall play the arrival its classification calls for (BRIDGE-PRESENCE-014), as if the builder had been set at the attach. It shall join the batch of its layout pass while that batch is open (BRIDGE-PRESENCE-020) and write its start values before the next frame (BRIDGE-PRESENCE-015).
  - Tests: `PresenceLifecycleTests.AnEnterAContainerQuerySetsOnANewRowPlaysAsItArrives`, `PresenceLifecycleTests.ABuilderSetBeforeLoadedJoinsItsPassesBatch`
- **BRIDGE-PRESENCE-016** — When the control attaches again, `Presence` shall revert its previous arrival before classifying the new one.
  - Tests: `PresenceLifecycleTests.AnElementAddedBackWhileItsGhostExitsDismissesTheGhostAndEnters`
- **BRIDGE-PRESENCE-017** — When the control detaches, `Presence` shall revert its arrival (after any exit has snapshotted it), rather than leave it paused by the detach rule (arrivals use `WhenDetached.Continue`).
  - Tests: `WhenDetachedTests.APresenceEnterOnADetachingControlIsRevertedByPresenceNotHeldPaused`, `PresenceLifecycleTests.RecyclingOrDetachingARowRevertsItsRunningReveal`
- **BRIDGE-PRESENCE-018** — When the control is a `TextBlock` or `AnimatedText` whose `TextReveal.Pieces` is not `None` and the builder is not a reduced form, the arrival shall play on the block's split pieces or the `AnimatedText`'s own (BRIDGE-TEXTREVEAL).
  - Tests: `TextRevealTests.InitialWordsAnimateEveryWordAndNotTheBlockWhichWaitsHiddenForTheSplit`, `GlyphRevealTests.AnArrivalPlaysOnEveryPieceOnceTheyExistAndEndsAtRest`
- **BRIDGE-PRESENCE-019** — Every animation `Presence` creates shall carry the diagnostics origin `"Presence"` and initialize the bridge first.
  - Tests: `PresenceLifecycleTests.EveryPresenceAnimationCarriesThePresenceOrigin`

### The thread of an arrival or held hide

- **BRIDGE-PRESENCE-062** — An arrival (`Initial`, `Enter`, `Arrive` or `Reveal`) shall play on the thread `PrestoAvalonia.Thread` (BRIDGE-THREAD-073) asks for on the element, unless under `PreferCompositor` it combines with an animation of the element on the UI thread, which it then joins there as it starts (BRIDGE-THREAD-086) or midway (BRIDGE-THREAD-087), with its batch index and targets, so a stagger resolves as on the UI thread, over the whole batch (BRIDGE-PRESENCE-022) included. An exit held by `HideMode.Hold` (BRIDGE-PRESENCE-036) shall play on that thread too, with the same exception. Both follow it on the pieces of an `AnimatedText` too (BRIDGE-TEXTREVEAL-044), but on a split `TextBlock` (BRIDGE-PRESENCE-018, BRIDGE-PRESENCE-043) they shall play on the UI thread whatever the thread, which is no fallback.
  - Tests: `PresenceThreadTests.AnArrivalPlaysOnTheThreadItsElementAsksFor`, `PresenceThreadTests.AListStaggersByArrivalOrderOnEitherThread`, `PresenceArrivalBatchTests.AnInitialLoadStaggersOverTheWholeBatch`, `PresenceThreadTests.AScrollRevealFadesInOnTheRenderThread`, `PresenceThreadTests.AnEntranceHeldByWaitFadesInOnceReleased`, `PresenceThreadTests.ATextRevealArrivalStaysOnTheUIThread`, `PresenceVisibilityTests.ABoundHidePlaysTheExitOnTheLiveElementInItsSlotAndThenHides`, `PresenceThreadTests.AHeldTextExitStaysOnTheUIThread`, `GlyphRevealThreadTests.ARevealPlaysOnTheThreadItsControlAsksForAndDrawsAsOnTheUIThread`, `MotionPresenceTests.AHoverOnTheUIThreadTakesTheCompositorEntranceAlong`, `MotionPresenceTests.AHeldExitRightAfterItsArrivalMovedPlaysOnTheUIThreadAndBack`, `MotionPresenceTests.ACompositorHeldExitJoinsAStateOnTheUIThread`
- **BRIDGE-PRESENCE-063** — A compositor arrival shall be reverted by a departure and by a replay, and canceled by `Presto.Remove`, as a UI-thread one is.
  - Tests: `PresenceThreadTests.LeavingOrReplayingRevertsTheArrivalAndRemoveCancelsIt`
- **BRIDGE-PRESENCE-064** — When an exit takes over an element with a compositor arrival, running or completed, the exit shall start where the arrival drew it. When the exit plays on the UI thread or on a ghost, the element itself shall first stand there, unless the arrival had moved to the UI thread, where the exit takes its properties over as from any UI-thread arrival; a compositor exit shall take the properties it animates over from the arrival (BRIDGE-THREAD-046), which keeps the rest until the element hides.
  - Tests: `PresenceThreadTests.AHeldExitStartsWhereTheArrivalWasDrawn`, `PresenceThreadTests.AnExitAfterACompletedArrivalStartsFromWhereItEnded`, `PresenceThreadTests.AnExitOfSomePropertiesLeavesTheRestToTheArrivalUntilTheElementHides`, `PresenceThreadTests.AGhostIsDrawnWhereTheArrivalWasDrawn`, `MotionPresenceTests.AHeldExitRightAfterItsArrivalMovedPlaysOnTheUIThreadAndBack`
- **BRIDGE-PRESENCE-065** — In a Debug build, an arrival, held hide or ghost's exit that `PreferCompositor` plays on the UI thread because the compositor cannot carry it shall log the BRIDGE-ATTACH-051 warning with the origin `Presence`. One that joins an animation there (BRIDGE-PRESENCE-062) shall log none.
  - Tests: `PresenceThreadTests.AnArrivalTheCompositorCannotCarryFallsBackAndIsNotedAsPresence`, `PresenceThreadTests.AnExitTheCompositorCannotCarryFallsBackAndIsNotedForItsElement`, `MotionPresenceTests.AHoverOnTheUIThreadTakesTheCompositorEntranceAlong`, `MotionPresenceTests.AHeldExitRightAfterItsArrivalMovedPlaysOnTheUIThreadAndBack`
- **BRIDGE-PRESENCE-068** — When a held exit over a completed arrival is played back (BRIDGE-PRESENCE-039), shown again within its delay included, the element shall rest where the arrival ended, on either thread, for every property the arrival animated, even away from its base values, until the arrival is reverted, and a later hide shall start there. A compositor exit over a compositor arrival shall rest there on the compositor, with no frame drawn elsewhere; a UI-thread exit, and a compositor exit that has moved to the UI thread meanwhile, on the element's own properties. What a `Motion` state still holds shall stay with the state.
  - Tests: `PresenceThreadTests.AHideShownAgainRestsWhereTheArrivalEndedAndCanBeHiddenAgain`, `PresenceVisibilityTests.ShownAgainWithinTheExitDelayRestsWhereTheArrivalEnded`, `MotionPresenceTests.AHideShownAgainMidExitKeepsTheStatesThatHold`, `MotionPresenceTests.AHideShownAgainMidExitLeavesALoopingRecolorRunning`, `MotionPresenceTests.AHideShownAgainAfterItMovedRestsWhereTheArrivalEnded`
- **BRIDGE-PRESENCE-069** — When creating a held exit throws, as `AnimationThread.Compositor` does for one the compositor cannot carry, the element shall hide with no visibility hold and no base watcher left.
  - Tests: `PresenceThreadTests.AStrictThreadThrowsForAHeldExitTheCompositorCannotCarryAndHoldsNothing`
- **BRIDGE-PRESENCE-070** — When an element with `Motion` states leaves or hides, its exit, held or on a ghost, shall start where the states and the arrival have the element, on either thread, whichever of the properties was set first and also when a style set the states.
  - Tests: `MotionPresenceTests.AnExitStartsWhereTheStateHasTheElement`
- **BRIDGE-PRESENCE-071** — While an exit plays on an element on the UI thread, one that moved there included, its `Motion` states shall play there too. When it ends, or a ghost hide or `PrestoAvalonia.AnimateExit` has taken its snapshot, and when the element attaches again, the states that hold shall be back on their own thread.
  - Tests: `MotionPresenceTests.AStateLeftDuringAnExitOnTheUIThreadDrawsOneScale`, `MotionPresenceTests.AHideShownAgainMidExitKeepsTheStatesThatHold`, `MotionPresenceTests.AGhostHideLeavesTheStatesHeldOnTheirThread`, `MotionPresenceTests.AnimateExitLeavesTheStatesOfAControlThatStaysOnTheirThread`, `MotionPresenceTests.AnElementThatLeftInAStateAndComesBackIsOnTheCompositorAgain`

### Batches and order staggers

- **BRIDGE-PRESENCE-020** — Arrivals under the same nearest ancestor `Panel` outside an item container's template (else the top level) in one layout pass shall form a batch, and each arrival's animation shall resolve function values and `Presto.Stagger` with its arrival index and the arrivals so far as its targets, unless BRIDGE-PRESENCE-022 applies. An element that attaches again in the same pass shall keep its index.
  - Tests: `PresenceLifecycleTests.ItemsAddedInOnePassStaggerByArrivalOrder`, `PresenceLifecycleTests.AListStaggersInWithTheViewItLoadsWith`, `PresenceLifecycleTests.ContentAttachedAgainInOnePassKeepsItsPlacesInTheBatch`, `PresenceLifecycleTests.RowsUnderAPanelInTheirContainersTemplateShareOneBatch`
- **BRIDGE-PRESENCE-021** — A batch shall close once the layout pass that formed it has finished, so arrivals in a later pass start a new batch at index 0.
  - Tests: `PresenceLifecycleTests.ArrivalsInALaterLayoutPassStartANewBatch`
- **BRIDGE-PRESENCE-022** — When an arrival's stagger depends on the group (CORE-STAGGER-046), or a value on the element's size (`Fold`, BRIDGE-RECIPES-130), wherever the builder takes a per-target value, the batch shall be resolved in the `LayoutUpdated` that ends the pass which formed it, each such member playing with its index in the batch and the batch's members, laid out, as its targets; otherwise a stagger shall see the arrivals so far as its total.
  - Tests: `PresenceArrivalBatchTests.AnInitialLoadStaggersOverTheWholeBatch`, `PresenceArrivalBatchTests.AStaggerInAValueOrAKeyframeSeesTheWholeBatchToo`, `PresenceArrivalBatchTests.AnOriginThatAttachesLaterInThePassIsMeasuredWhereItIsLaidOut`, `PresenceArrivalBatchTests.ItemsAddedLaterFormABatchOfTheirOwn`, `PresenceLifecycleTests.ItemsAddedInOnePassStaggerByArrivalOrder`, `FoldRecipeTests.AnInsertedElementFoldsAboutItsEdgeAndAgainAtAnotherSize`
- **BRIDGE-PRESENCE-090** — Until its batch is resolved, each such member shall stand at its start values and run none of its callbacks, and no frame shall show it at rest or jumping as it starts to play.
  - Tests: `PresenceArrivalBatchTests.AMemberStandsAtItsStartUntilThePassEndsAndItsCallbacksRunOnce`, `PresenceArrivalBatchTests.EveryOtherCallbackRunsForTheAnimationThatPlaysAlone`, `PresenceArrivalBatchTests.EveryFrameOfAnInitialLoadDrawsItsRowsComingInFromTheLast`
- **BRIDGE-PRESENCE-091** — A member that detaches before its batch is resolved shall leave the batch, and the rest shall keep their order.
  - Tests: `PresenceArrivalBatchTests.AMemberThatLeavesBeforeThePassEndsLeavesTheOthersInOrderAndOneThatReturnsKeepsItsPlace`
- **BRIDGE-PRESENCE-097** — `Presence.IsOrigin` on a member of an arrival, exit or hide batch, read as the member arrives or leaves, shall make it the origin of a stagger that asks for one (BRIDGE-MARKUP-031): with several marked the last in batch order, with none the first member. A change to it afterwards shall not affect that batch, and alone it shall play nothing.
  - Tests: `PresenceArrivalBatchTests.ABatchSpreadsFromTheLastElementMarkedAsItArrivedOrFromTheFirst`, `PresenceExitBatchTests.AnExitBatchSpreadsFromTheLastRowMarkedAsItLeftOrFromTheFirst`, `PresenceExitBatchTests.TheContentOfAHiddenHostLeavesFromTheElementMarkedAsItHid`
- **BRIDGE-PRESENCE-092** — When the members were laid out before they arrive (shown by an `EnterOnShow` host, released by a `Wait`, revealed by one pass or frame), their batch shall be resolved in the call that plays them all.
  - Tests: `PresenceArrivalBatchTests.ShowingAnEnterOnShowHostStaggersItsContentAsOneBatch`, `PresenceArrivalBatchTests.RowsAWaitHeldBackStaggerAsOneBatchWhenReleased`, `PresenceArrivalBatchTests.ElementsScrolledIntoViewInOneFrameStaggerAsOneBatch`, `PresenceArrivalBatchTests.RowsAVirtualizingListRevealsInOnePassStaggerAsOneBatch`
- **BRIDGE-PRESENCE-093** — A function value that reads the total shall not count as depending on the group: alone it shall see the arrivals so far.
  - Tests: `PresenceArrivalBatchTests.AFunctionValueAloneStillSeesTheArrivalsSoFar`
- **BRIDGE-PRESENCE-094** — A resolved arrival shall leave alone the properties that something took over or `Presto.Remove` removed while it waited, such as those of a state that holds (BRIDGE-MOTION-079).
  - Tests: `PresenceArrivalBatchTests.AStateThatHoldsAsTheyArriveKeepsItsPropertiesFromThem`, `PresenceArrivalBatchTests.AnArrivalRemovedBeforeThePassEndsStaysRemoved`
- **BRIDGE-PRESENCE-095** — A resolved arrival shall belong to the scope and carry the origin it arrived with, and a builder changed before or after the batch is resolved shall replay it (BRIDGE-PRESENCE-057), elements replayed in one turn forming one batch.
  - Tests: `PresenceArrivalBatchTests.TheScopeTheyArrivedInRevertsThemBeforeAndAfterThePassEnds`, `PresenceArrivalBatchTests.EveryAnimationOfABatchCarriesThePresenceOrigin`, `PresenceArrivalBatchTests.ChangingTheBuilderWhileTheyArriveReplaysThemAsOneBatch`
- **BRIDGE-PRESENCE-096** — Under `ReducedMotion` the reduced form shall stagger over the batch in the same way; under `ReduceAll` a member shall land on the end value its place in the batch gives it, in the pass that resolves it.
  - Tests: `PresenceArrivalBatchTests.UnderReducedMotionTheReducedFormStaggersOverTheBatch`, `PresenceArrivalBatchTests.UnderReduceAllEveryMemberLandsOnItsOwnEndValueInThatPass`
- **BRIDGE-PRESENCE-061** — When an arrival batch's host detaches from the visual tree before the layout pass that would close its batch runs, `Presence` shall unsubscribe its pending batch close handlers and remove the host from the pending arrival batch map at once.
  - Tests: `PresenceLifecycleTests.PanelDetachedBeforeLayoutDoesNotLeakInPresenceBatches`, `PresenceArrivalBatchTests.APanelTakenOutBeforeThePassEndsLeavesNothingAndPutBackStartsOver`

### Mode (Sync and Wait)

- **BRIDGE-PRESENCE-023** — The mode host of an element shall be its nearest ancestor that sets `Mode`, walking from an item container to its list; with no such host, or under `Sync`, arrivals shall enter while exits play.
  - Tests: `PresenceModeTests.UnderSyncTheEnterPlaysWhileTheGhostExits`
- **BRIDGE-PRESENCE-024** — When an exit ghost of something leaving a host in `Wait` starts, the host shall wait until every exit ghost started under it has ended.
  - Tests: `PresenceModeTests.AWaitingListHoldsAnAddedRowUntilTheRemovedRowsGhostEnds`, `ReferencePagesTests.TheWaitingWizardHoldsTheNextStepUntilTheOldStepsGhostEnds`
- **BRIDGE-PRESENCE-025** — While a host waits, every `Initial` or `Enter` arrival and every show under it shall be held at opacity 0 at `Animation` priority with its entrance not started.
  - Tests: `PresenceModeTests.UnderWaitTheNewContentEntersOnlyOnceTheExitEnds`, `PresenceModeTests.AShowWhileAWaitRunsIsHeldAndReleasedWithTheArrivals`
- **BRIDGE-PRESENCE-026** — While a content host (its exit anchor a `ContentPresenter` or `Decorator`) waits, its new content root shall be held at opacity 0 even when it has no lifecycle builder.
  - Tests: `PresenceModeTests.NewContentWithoutABuilderAppearsWhenTheExitEnds`
- **BRIDGE-PRESENCE-027** — When the last exit under a waiting host ends, `Presence` shall lift every hold first and then play the held entrances, laid out.
  - Tests: `PresenceModeTests.UnderWaitTheNewContentEntersOnlyOnceTheExitEnds`, `PresenceModeTests.AThirdContentWaitsForTheFirstExitAndTheHeldSecondLeavesNoGhost`
- **BRIDGE-PRESENCE-028** — When a held element detaches, it shall leave no ghost and play no entrance, and its hold shall be released after the detach.
  - Tests: `PresenceModeTests.AThirdContentWaitsForTheFirstExitAndTheHeldSecondLeavesNoGhost`, `ReferencePagesTests.DoubleClickingNextInTheWaitingWizardEndsOnTheThirdStepVisibleAndReleasesTheSkippedStep`
- **BRIDGE-PRESENCE-029** — When a waiting host's `Mode` is cleared or set to anything but `Wait`, `Presence` shall release the wait at once.
  - Tests: `PresenceModeTests.ClearingTheModeReleasesTheHold`
- **BRIDGE-PRESENCE-030** — When an exit completes inside its creation (an instant exit, as under `ReduceAll`), the wait it started shall end in the same call.
  - Tests: `PresenceModeTests.UnderReduceAllTheWaitEndsWithTheInstantExit`
- **BRIDGE-PRESENCE-031** — An `Exit` set by a style setter, which leaving the logical tree withdraws before the visual detach, shall still play on that detach and start the wait.
  - Tests: `PresenceModeTests.AnExitFromAStyleSetterGhostsTheSwappedContentAndStartsTheWait`
- **BRIDGE-PRESENCE-032** — A held hide (`HideMode = Hold`) and `PrestoAvalonia.AnimateExit` shall start no wait.
  - Tests: `PresenceModeTests.AHeldHideUnderAWaitHostStartsNoWait`, `PresenceModeTests.AHeldHideAndAnImperativeExitStartNoWait`
- **BRIDGE-PRESENCE-055** — When an exit under a `Wait` host completes inside its creation (as under `ReduceAll`), the content that replaces it shall not be held: it shows at full opacity and no ghost is left.
  - Tests: `PresenceModeTests.UnderReduceAllTheWaitEndsWithTheInstantExit`
- **BRIDGE-PRESENCE-058** — When an element under a host in `Wait` with no exit in flight is shown, its entrance shall play from the end of the dispatcher turn (the exit batch job), held when an exit under the host started by then.
  - Tests: `PresenceModeTests.AnEmptyLineShownByCountFadesInOnlyOnceTheLastRowsGhostEnds`, `PresenceModeTests.AShowUnderAWaitHostWithNothingExitingPlaysInTheSameTurnBeforeAFrame`, `ReferencePagesTests.ClearRowsHoldsTheEmptyLineUntilTheLastGhostEndsUnderWaitAndFadesItInWhileTheyLeaveUnderSync`

### IsVisible show and hide

- **BRIDGE-PRESENCE-033** — `Presence` shall treat an `IsVisible` change as a show or hide only when it is raised below `Animation` priority and the base value differs from the one last recorded; Presto's own `Animation`-priority visibility writes shall play nothing.
  - Tests: `PresenceVisibilityTests.AnimationPriorityVisibilityHoldsPlayNothing`
- **BRIDGE-PRESENCE-034** — When an attached element is shown, `Presence` shall play `Initial ?? Arrive` while its view is still loading and `Enter ?? Arrive` otherwise, after reverting its previous arrival.
  - Tests: `PresenceVisibilityTests.HiddenAtLoadAndShownLaterEnters`
- **BRIDGE-PRESENCE-035** — When an attached element is hidden and has an `Exit`, or `ExitOnHide` with an exit to play inside (BRIDGE-PRESENCE-074), is loaded, has a non-zero own opacity (a compositor animation's, while one drives it) and its parent chain is effectively visible with no ancestor at opacity 0, `Presence` shall play the exit as `HideMode` says; otherwise it shall hide at once with no exit.
  - Tests: `PresenceVisibilityTests.AnElementNotDrawnHidesAtOnceWithoutItsExit`, `PresenceVisibilityTests.AnElementWithoutBuildersHidesAtOnce`, `PresenceThreadTests.AnElementItsArrivalStillDrawsAtOpacityZeroHidesAtOnce`
- **BRIDGE-PRESENCE-036** — Under `HideMode.Hold` (the default), the hide shall hold `IsVisible` true at `Animation` priority while the exit plays on the live element in its layout slot, and when the exit ends (with `ExitOnHide`, when the whole batch has, BRIDGE-PRESENCE-072) shall release the hold and revert the exit in one commit, so the element hides at its base values and no frame shows it at rest.
  - Tests: `PresenceVisibilityTests.ABoundHidePlaysTheExitOnTheLiveElementInItsSlotAndThenHides`, `PresenceThreadTests.NoFrameShowsTheElementAtRestWhenItsHeldExitEnds`, `VisibilityPageTests.TheBoundToggleHidesTheCardOnlyOnceItsExitHasPlayed`
- **BRIDGE-PRESENCE-037** — When a held exit ends, layout shall close the slot, which `Animate.ItemLayout` or `Animate.ContentSize` can ease (BRIDGE-DECLLAYOUT).
  - Tests: `PresenceVisibilityTests.ItemLayoutClosesTheSlotOnceTheHeldExitEnds`
- **BRIDGE-PRESENCE-038** — While a held exit plays, `Presence` shall read the base `IsVisible` on every engine frame, since the hold hides base changes from notifications.
  - Tests: `PresenceVisibilityTests.ShownAgainMidExitPlaysBackFromWhereItStands`, `PresenceVisibilityTests.ABaseChangeUnderTheHoldIsNoticedWithinAFrameEvenBeforeADelayedExitBegins`
- **BRIDGE-PRESENCE-066** — When a hold ends by any route (completion, a playback after a re-show, a cancel, a scope revert, a detach, cleared builders), the per-frame read shall stop with it, so the engine can idle.
  - Tests: `PresenceVisibilityTests.TheBaseWatcherStopsWithTheHoldSoTheEngineIdles`, `PresenceVisibilityTests.RevertingTheScopeOfAHideReleasesTheHoldAndStopsTheWatcher`
- **BRIDGE-PRESENCE-067** — When an element is shown again before its held exit has begun (inside its delay), `Presence` shall end the hold and revert the exit at once.
  - Tests: `PresenceVisibilityTests.ABaseChangeUnderTheHoldIsNoticedWithinAFrameEvenBeforeADelayedExitBegins`
- **BRIDGE-PRESENCE-039** — When an element is shown again mid held exit, `Presence` shall release the hold and play the exit back from where it stands (`Reverse`) instead of its entrance; hidden again mid-way, it shall play the exit forward. Both shall keep the exit's thread.
  - Tests: `PresenceVisibilityTests.ShownAgainMidExitPlaysBackFromWhereItStands`, `PresenceTextExitTests.ShownAgainMidHeldHideThePieceExitPlaysBack`
- **BRIDGE-PRESENCE-040** — Under `HideMode.Ghost`, the hide shall let layout close the slot at once and play the exit on a ghost (BRIDGE-PRESENCE-EXIT) snapshotted under a momentary visibility hold, then revert the arrival.
  - Tests: `PresenceVisibilityTests.GhostModeClosesTheSlotAtOnceWhileAGhostExits`, `VisibilityPageTests.TheGhostCardLeavesTheLayoutAtOnce`, `PresenceTextExitTests.AGhostHideCollapsesAtOnceAndGhostsPerPieceInOneHost`
- **BRIDGE-PRESENCE-041** — When an element hidden under `Ghost` is shown again mid-exit, `Presence` shall dismiss the ghost and play the entrance.
  - Tests: `PresenceVisibilityTests.GhostModeShownAgainMidExitDismissesTheGhostAndEnters`
- **BRIDGE-PRESENCE-042** — When an element detaches mid held exit, `Presence` shall release the hold, cancel and revert the exit, and play no departure exit, since its base is hidden.
  - Tests: `PresenceVisibilityTests.DetachingMidHoldReleasesTheHoldAndCancelsTheExit`, `PresenceTextExitTests.DetachingMidHeldHideReleasesTheHoldAndRevertsTheSplit`
- **BRIDGE-PRESENCE-043** — When a split `TextBlock` is hidden under `Hold`, the exit shall play on its live pieces with no ghost and the block shall be whole again once hidden; its reduced form plays on the unsplit block. A re-split mid-exit shall carry the exit on over the new pieces without ending the hide. An `AnimatedText` with `TextReveal.Pieces` shall be hidden the same way, on its own pieces.
  - Tests: `PresenceTextExitTests.AHeldHidePlaysOnTheLiveCharsAndHidesWholeOnceItEnds`, `PresenceTextExitTests.AReducedHeldHidePlaysOnTheUnsplitBlock`, `PresenceVisibilityTests.AReSplitKeepsTheHideHeldUntilItsNewPiecesHaveLeft`, `GlyphRevealTests.AHeldHidePlaysOnTheLiveGlyphsAndHidesOnceItEnds`, `GlyphRevealTests.NewGlyphsMidHeldHideLeaveTooWithoutEndingIt`
- **BRIDGE-PRESENCE-044** — When an exit completes inside its creation, as under `ReduceAll`, the hide shall end in the same call, and a show shall land at once.
  - Tests: `PresenceVisibilityTests.UnderReduceAllAHideAndAShowAreInstant`, `PresenceTextExitTests.UnderReduceAllAHideIsInstantAndLeavesNoSplit`, `PresenceModeTests.UnderReduceAllAShowUnderAWaitHostLandsInTheSameCall`
- **BRIDGE-PRESENCE-056** (inherited) — When the element's base `IsVisible` changes while it is detached, `Presence` shall record the new value and play nothing.
  - Tests: `PresenceVisibilityTests.AVisibilityFlipWhileDetachedPlaysNothing`

### EnterOnShow

- **BRIDGE-PRESENCE-045** — When a host with `EnterOnShow` true is shown, `Presence` shall replay `Enter ?? Arrive` on its descendants as one batch keyed by the host, in visual-tree order, in the layout pass that shows them.
  - Tests: `PresenceEnterOnShowTests.ShowingTheHostStaggersItsRevealedChildrenInOrder`
- **BRIDGE-PRESENCE-046** — When `EnterOnShow` is false (the default), showing a host shall replay nothing on its descendants.
  - Tests: `PresenceEnterOnShowTests.WithoutEnterOnShowNothingReplays`
- **BRIDGE-PRESENCE-047** — Set on a template part that collapses (an `Expander`'s `Border#ExpanderContent`), `EnterOnShow` shall replay the content's entrances on every expand, the first included.
  - Tests: `PresenceEnterOnShowTests.ExpandingAnExpanderReplaysItsContentsEntrances`, `PresenceEnterOnShowTests.TheFirstExpandOfANeverOpenedExpanderReplaysTheRowsThatAttachInThatPass`
- **BRIDGE-PRESENCE-048** — The replay shall skip a descendant whose own `IsVisible` is false, with its subtree, and a descendant under a nested `EnterOnShow` host shown in the same pass shall play once, in the outer batch.
  - Tests: `PresenceEnterOnShowTests.AHiddenChildIsSkippedAndOneUnderANestedHostShownWithItEntersOnce`
- **BRIDGE-PRESENCE-049** — The host's own entrance shall play apart from the batch, in the same frame.
  - Tests: `PresenceEnterOnShowTests.TheHostsOwnEntrancePlaysApartFromTheBatchInTheSameFrame`
- **BRIDGE-PRESENCE-050** (inherited) — When the host is no longer effectively visible by the pass that would replay, or a descendant is mid held hide, that replay shall be skipped.
  - Tests: `PresenceEnterOnShowTests.AHostHiddenAgainBeforeTheReplayingPassReplaysNothing`, `PresenceEnterOnShowTests.ADescendantMidHeldHideIsLeftOutOfTheReplay`
- **BRIDGE-PRESENCE-051** — When `ExitOnHide` is false, hiding a host shall play only the host's own `Exit`, nothing on its descendants.
  - Tests: `PresenceEnterOnShowTests.HidingTheHostPlaysOnlyItsOwnExit`
- **BRIDGE-PRESENCE-052** — Under `ReduceAll` the replayed descendants shall land at once.
  - Tests: `PresenceEnterOnShowTests.UnderReduceAllRevealedChildrenLandAtOnce`

### ExitOnHide

- **BRIDGE-PRESENCE-072** — When a host with `ExitOnHide` true that is drawn (BRIDGE-PRESENCE-035) is hidden, `Presence` shall play the `Exit` of its effectively visible descendants on the live elements, as one batch in visual-tree order whose members are the targets function values and `Presto.Stagger` resolve against, and shall hold the host visible until they and its own exit have ended; then the host shall hide with everything at its base values and no frame shown at rest.
  - Tests: `PresenceExitOnHideTests.HidingTheHostPlaysItsContentsExitsInPlaceInTreeOrderAndThenHidesIt`, `PresenceExitOnHideTests.AStaggerFromTheLastRowLeavesInReverse`
- **BRIDGE-PRESENCE-073** — The host's own `Exit` shall start when the last content exit has ended under `HideOrder` `AfterChildren`, with the content under `Together`, and before it under `BeforeChildren`, where the content starts when the host's exit has ended.
  - Tests: `PresenceExitOnHideTests.TheHideOrderTimesTheHostsOwnExitAgainstItsContent`
- **BRIDGE-PRESENCE-074** — A host with no `Exit` of its own shall be held for its content alone, and one with neither an `Exit` nor one to play inside shall hide at once.
  - Tests: `PresenceExitOnHideTests.HidingTheHostPlaysItsContentsExitsInPlaceInTreeOrderAndThenHidesIt`, `PresenceExitOnHideTests.AHostWithNothingToPlayHidesAtOnce`
- **BRIDGE-PRESENCE-075** — The batch shall leave out a descendant whose own `IsVisible` is false and one at own opacity 0, each with its subtree, and one mid held hide of its own shall keep that hide.
  - Tests: `PresenceExitOnHideTests.AHiddenChildIsSkippedWithItsSubtreeAndOneHidingItselfKeepsItsOwnHide`, `PresenceExitOnHideTests.AHostWithNothingToPlayHidesAtOnce`
- **BRIDGE-PRESENCE-076** — While the batch plays forward, an entrance that has left its element at opacity 0 so far shall stay there; when the host is shown again it shall go on, unless a newer animation has canceled it, and when the host has hidden it shall be reverted.
  - Tests: `PresenceExitOnHideTests.AChildMidEntranceLeavesFromWhereItIsDrawnAndOneNotYetSeenStaysUnseen`, `PresenceExitOnHideTests.AnEntranceAHideHeldBackGoesOnWhenTheHostIsShownAgain`, `PresenceExitOnHideTests.AnEntranceReplacedDuringAHideStaysCanceledWhenTheHostIsShownAgain`
- **BRIDGE-PRESENCE-077** — A nested `ExitOnHide` host hidden in the same dispatcher turn shall leave in the outer host's batch, whichever was hidden first, and stay visible until that batch ends; one that is not itself hidden shall be walked through like any element.
  - Tests: `PresenceExitOnHideTests.ANestedHostHiddenInTheSamePassLeavesWithTheOuterOne`, `PresenceExitOnHideTests.AHiddenChildIsSkippedWithItsSubtreeAndOneHidingItselfKeepsItsOwnHide`
- **BRIDGE-PRESENCE-078** — The batch shall start in one `DispatcherPriority.Send` job, before the next layout pass and render, and a host shown again before that job shall drop its hold and play nothing.
  - Tests: `PresenceExitOnHideTests.AHostShownAgainInTheSameTurnDropsItsHold`, `PresenceExitOnHideTests.HidingTheHostPlaysItsContentsExitsInPlaceInTreeOrderAndThenHidesIt`
- **BRIDGE-PRESENCE-079** — When the host is shown again before the batch ends, `Presence` shall release its hold and play back every exit that has begun from where it stands, completed ones included, all together and instead of any entrance; an exit still inside its delay shall be reverted at once.
  - Tests: `PresenceExitOnHideTests.ShownAgainEveryExitPlaysBackTogetherFromWhereItStands`, `PresenceExitOnHideTests.ShownAgainExitsStillInsideTheirDelayAreRevertedAtOnce`
- **BRIDGE-PRESENCE-080** — When the host is hidden again while they play back, the exits shall play forward from where they stand, and an exit that had not started, was reverted inside its delay or was fully wound back shall start anew, in the order `HideOrder` gives.
  - Tests: `PresenceExitOnHideTests.HiddenAgainTheExitsPlayForwardAndTheHostsOwnStartsInItsOrder`, `PresenceExitOnHideTests.HiddenAgainInTheHostsPhaseEveryExitPlaysForwardFromWhereItStands`, `PresenceExitOnHideTests.AnExitFullyWoundBackStartsAnewWhenTheHostIsHiddenAgain`
- **BRIDGE-PRESENCE-081** — When the host has hidden, detaches or has its builders cleared, or the scope it was hidden under reverts, every content exit and the arrivals of their elements shall be reverted and the base watcher shall stop, so the next show starts clean and the engine can idle.
  - Tests: `PresenceExitOnHideTests.HoweverTheHideEndsNothingIsLeftAndTheEngineIdles`, `PresenceExitOnHideTests.AChildMidEntranceLeavesFromWhereItIsDrawnAndOneNotYetSeenStaysUnseen`
- **BRIDGE-PRESENCE-082** — A content exit shall do to its element what a held exit does: start where a running arrival has it drawn (BRIDGE-PRESENCE-064), borrow its `Motion` states while it plays on the UI thread (BRIDGE-PRESENCE-071) and play on the pieces of a split `TextBlock` or an `AnimatedText` (BRIDGE-PRESENCE-043).
  - Tests: `PresenceExitOnHideTests.AChildMidEntranceLeavesFromWhereItIsDrawnAndOneNotYetSeenStaysUnseen`, `PresenceExitOnHideTests.AStateThatHoldsIsBackOnItsThreadOnceTheHostHasHidden`, `PresenceExitOnHideTests.ASplitBlockLeavesOnItsPieces`
- **BRIDGE-PRESENCE-083** — An element added to the host mid-batch shall not join it, and one removed while the batch plays forward, or whose builders are cleared, shall leave it with its exit reverted and no ghost, and the batch shall end with the others.
  - Tests: `PresenceExitOnHideTests.AChildAddedMidBatchDoesNotJoinAndOnesRemovedLeaveItWithNoGhost`, `PresenceExitOnHideTests.HoweverTheHideEndsNothingIsLeftAndTheEngineIdles`
- **BRIDGE-PRESENCE-084** — A descendant with an `Exit` or `ExitOnHide` hidden itself while the batch plays forward shall stay visible until the batch ends or the host is shown again.
  - Tests: `PresenceExitOnHideTests.ARowHiddenMidBatchStaysUntilTheHostHidesAndIsTrackedAfterwards`, `PresenceExitOnHideTests.ANestedHostHiddenInTheSamePassLeavesWithTheOuterOne`
- **BRIDGE-PRESENCE-085** — Content exits shall play on the thread `PrestoAvalonia.Thread` asks for on the host, unless one combines with an animation of its own element on the UI thread (BRIDGE-PRESENCE-062), which leaves the others as they were, each an animation of its own with the origin `"Presence"`, sharing compiled tracks (BRIDGE-THREAD-079).
  - Tests: `PresenceExitOnHideTests.HidingTheHostPlaysItsContentsExitsInPlaceInTreeOrderAndThenHidesIt`, `PresenceThreadTests.ABatchOfFortyRowsCompilesOnce`, `PresenceExitOnHideTests.ARowHeldByAUIThreadStateLeavesThereAndTheOthersOnTheCompositor`
- **BRIDGE-PRESENCE-086** — When creating any exit of the batch throws, those started shall be reverted and the host shall hide with no visibility hold and no base watcher left.
  - Tests: `PresenceExitOnHideTests.AStrictThreadThatThrowsRevertsTheBatchAndHidesTheHost`
- **BRIDGE-PRESENCE-087** — Under `ReducedMotion` each exit of the batch shall play its reduced form; under `ReduceAll` the batch shall start in the call that hides the host, so a host whose exits it makes instant hides in the same call.
  - Tests: `PresenceExitOnHideTests.UnderReducedMotionEachExitPlaysItsReducedForm`, `PresenceExitOnHideTests.UnderReduceAllTheHostHidesInTheSameCall`
- **BRIDGE-PRESENCE-088** — Under `HideMode.Ghost`, and when the host leaves the visual tree, `ExitOnHide` shall play nothing inside the host.
  - Tests: `PresenceExitOnHideTests.AGhostHideTakesTheContentWithThePicture`, `PresenceExitOnHideTests.AHostRemovedFromTheTreePlaysNothingInside`

### Diagnostics and samples

- **BRIDGE-PRESENCE-053** — The classification shall be observable end to end in the sample's Lifecycle page log.
  - Tests: `ReferencePagesTests.LifecycleLogsWhatPresenceClassified`

### Defaults

- **BRIDGE-PRESENCE-054** (inherited) — When no ancestor sets `Mode`, the element shall behave as under `Sync`; `Mode`'s default value is `Sync`.
  - Tests: `PresenceModeTests.WithoutAModeHostTheEnterPlaysWhileTheGhostExits`
- **BRIDGE-PRESENCE-089** — `ExitOnHide` shall default to false and `HideOrder` to `AfterChildren`.
  - Tests: `PresenceExitOnHideTests.ExitOnHideIsOffAndTheHostWaitsForItsContentByDefault`

## Invariants

- Each tracked element has at most one running arrival and at most one held hide; a new arrival or show reverts the previous arrival first.
- An element leaves in at most one hide batch, whose members are fixed when it starts and only ever shrink; a hide that is played back and then forward again is still the same batch.
- An element's hold on `IsVisible` is owned through `VisibilityHold`, which lets several owners hold one visual; the last owner to change its value wins, and the base value shows once all release.
- Holds at opacity 0 (`Wait`) are at `Animation` priority and are always released, by the wait's end, a detach or a mode change.

## Edge cases

- A `ContainerQuery`'s setter lands on a new element after its `AttachedToVisualTree` handlers have run: within the attach when the query already matches, and in the container's measure, before the element's first measure and render, when the query first matches as the container is laid out (`PresenceLifecycleTests.AnEnterAContainerQuerySetsOnANewRowPlaysAsItArrives`). Either way it lands before the first frame, so the arrival it sets plays as one set at the attach (BRIDGE-PRESENCE-098). A builder whose setter lands after the first render but before `Loaded` draws the element at rest for that frame.
- A list is watched from the first lifecycle arrival in it with a `DataContext`; until the first layout pass after that ends, its rows are classified by the general walk (BRIDGE-PRESENCE-006/007).
- An item container with lifecycle builders of its own (a `TreeViewItem` styled with `Presence.Exit`) is classified by its list like row content, top-level containers included.
- A host whose nearest `Mode` setter is `Sync` shadows a `Wait` further up.
- When a compositor exit animates a transform that an animation started through code moves on the UI thread, or has left away from its base value there, the two offsets add (BRIDGE-THREAD, Edge cases). Over an arrival that plays or rests there the exit plays on the UI thread itself (BRIDGE-PRESENCE-062).
- A held exit over a running arrival, once played back, leaves the properties both animate at their base values, on either thread.
- A `Motion` state entered while an arrival runs takes the properties it names from where they stand, and the arrival plays on with the others; on the compositor the state takes each composition property whole and brings the channels it does not name to rest (BRIDGE-MOTION-076). The arrival never gets them back: they return to the element's base.
- A held exit over a state that still holds, once it ends or is played back, leaves the properties both animate, and on the compositor the composition properties both animate, at their base values until the state next changes, on either thread. After a played-back compositor exit over a completed compositor arrival they stay where the state had them (BRIDGE-PRESENCE-068), and compositor states beside an exit on the UI thread are entered again (BRIDGE-PRESENCE-071).
- A template that creates a builder per item, as a recipe markup extension (`{presto:Lift}`) set directly on an element inside a `DataTemplate` does, gives each member of a batch its own, so none share compiled tracks (BRIDGE-THREAD-079); a builder resource, or a style setter, is one instance for every row. A `WhenReduced` form is built again for each play, so its members share only bare values, not a `from`, keyframes or per-property settings.
- An element hidden by its parent (not its own `IsVisible`) plays nothing; only `EnterOnShow` on the parent replays its entrance and `ExitOnHide` there plays its exit.
- A descendant with no `Exit` stays as it is until the host hides; under `AfterChildren` it leaves with the host's own exit.
- An element whose content exit plays while a descendant of its own is in the batch moves and fades that descendant with it, as nested exits multiply.
- Under `BeforeChildren` a host whose exit ends at opacity 0 hides its content's exits from view; the order suits a host whose exit leaves it visible, such as a backdrop fading its color.
- An entrance held at opacity 0 by a `Wait` host that is released mid-batch plays, as it would in a host that is not hiding.

- A stagger that depends on the group does so for the members whose builders hold it; a batch can mix them with members that play at once, which count in its total and order.
- A function value beside a stagger that depends on the group is called twice: once for the start values, as the only member of a batch of one, and once as the member it is.
- An arrival that waits for its batch while its element is under a hidden ancestor that no layout pass reaches plays when one does, as the ancestor is shown.

## Threading and lifetime

- UI thread only. Batches, pending `EnterOnShow` and `ExitOnHide` hosts and pending scroll crossings are static, process-wide collections keyed by visual; each is cleared after the pass, turn or frame that filled it, and a pending arrival batch host is also removed synchronously if it detaches before layout runs.
- The tracker lives in a private attached property and holds the control's events; it is released when every builder is cleared, or on a detach that leaves no builder. UI-thread arrivals and held hides use `WhenDetached.Continue`, and compositor ones have no use for a lifetime, since their mirror animates a scratch object; `Presence` reverts them itself.
- Per-list state (`ItemChanges`) is kept in a `ConditionalWeakTable`, so a collected list takes it along.

## Reduced motion

- Every builder is played through `ToParams()`, which resolves `WhenReduced` and `ReduceAll` (CORE-REDUCED). Under `ReduceAll` exits complete inside their creation: holds and waits end in the same call and ghosts are dismissed at once. A reduced form on split text plays on the unsplit block.
- An `ExitOnHide` batch plays the same way: each exit in its reduced form, and under `ReduceAll` not deferred to the end of the turn (BRIDGE-PRESENCE-087).

## Allocation

- Not on the tick path, except a held exit's per-frame base-visibility read, which allocates nothing (`PresenceVisibilityTests.TheBaseWatcherAllocatesNothingPerFrame`, `PresenceExitOnHideTests.OneWatcherServesTheBatchAndAllocatesNothingPerFrame`); each held hide allocates one timer for it, which serves a whole `ExitOnHide` batch. Each arrival allocates its params, animation and a copy of its batch's targets (`BridgeAllocationTests.AStaggeredArrivalStaysWithinBudget`). One whose stagger depends on the group allocates a second animation, and the batch's members share one copy of the targets.

## Provenance

- No upstream counterpart. A growing batch staggers because `Presto.Stagger` rebuilds its cache when the target count changes, a deviation CORE-STAGGER owns.

## Decisions

- **Every arrival and departure is classified once, by one rule.** One internal classification sorts each into Initial, Enter, Exit or Unload (plus the internal Realize, Recycle and Move), and Unload (leaving with the view) plays nothing. Reason: the earlier pairing of an unfiltered `Animate.OnAttached` with a filtered `Presence.Exit` had different rules and undefined ordering, and could not tell a view's initial load from an item added later. Rejected: a `Presence.Unload` ghost of a whole view, since page transitions belong to the navigation host.
- **A builder set before `Loaded` counts as set at the attach.** An arrival builder set on an attached control that has not loaded, with no arrival played since the attach, classifies (if the tracker was made after the attach) and plays then. Reason: a style setter can land after the attach and still before the first frame, as a `ContainerQuery` does when its query first matches; `Exit` is read at the departure, so the same style made `Exit` play and `Enter` not. `Loaded` comes after the first render, so before it the arrival can still start unseen. Rejected: recording a classification on every attached control, which would add a tracker to every control in an app; classifying at `Loaded`, which shows one frame at rest (below); recording the limit, as `ContainerQuery` is Avalonia's own adaptive-layout tool and the Inbox and Tempo already use it.
- **Classification happens at attach, never at `Loaded`.** An arrival into a loaded host (`Control.IsLoaded`) is an Enter, anything else Initial. Reason: `Loaded` runs after the first render, so an animation started there shows one frame at rest; `IsLoaded` is set after first layout and render and cleared by `Unloaded`, so a re-shown cached view counts as Initial.
- **One tracker per element; a detach snapshots the exit before reverting the arrival.** The tracker owns every `Presence` property; a re-attach while its own ghost exits dismisses the ghost, and every attach is classified afresh. Reason: with independent handlers the order depended on XAML attribute order, so a ghost of a row removed mid-entrance started from either look, and a recycled control must be left clean.
- **Arrivals stop at panels.** The walk passes non-panel, single-child, not-yet-loaded ancestors and stops at the first panel, multi-child or loaded one. Reason: an `ItemsControl` realizing its first item holds one child for a moment, so a "wraps only it" walk passed the panel, misclassifying a view's only row or splitting one list into several batches.
- **The walk skips a container's template only.** It goes from the content straight to its item container and applies its usual rule from there; batches are keyed past that template too. Reason: the container's template is the theme's business, and Semi's and an app's own should classify alike. A panel in the item template still groups what is inside it.
- **The origin is a flag on the element.** `Presence.IsOrigin` marks it, as `Modal.IsOrigin` does a modal's. Reason: the view model knows which item is the origin, and a flag binds in the item template. Rejected: a text form for `StaggerFrom.Target`, since markup cannot name a row in a list; taking the pressed element, since a bulk action is usually pressed on a toolbar.
- **A manager counts as a single-child wrapper to `Presence`.** The walk passes a `VisualLayerManager` by its `Child`, and a departure does the same (BRIDGE-PRESENCE-EXIT-002). Its layers are extra visual children, created on first use. Reason: whether some earlier ghost created a layer must not decide whether an element plays `Initial` or `Enter`, or leaves a ghost.
- **Arrival batches are keyed by the nearest `Panel` outside a container's template.** Exit batches are BRIDGE-PRESENCE-EXIT's. Each animation is created at its own attach. Reason: creating it at attach lets the first frame show from-values, and keying by the deciding ancestor split a list once its containers had loaded.
- **A batch whose stagger depends on the group is resolved at the end of the layout pass, not at the next tick.** In `LayoutUpdated` each member is replaced by an animation with the batch's final index and targets. Reason: only then are the total and the positions known, and nothing has been drawn; `EnterOnShow` plays from the same event (BRIDGE-PRESENCE-045). Rejected: deferring to the first engine tick, which runs before layout, so realized rows would render a frame at rest; predicting the total from `ItemsSource.Count`, wrong under virtualization and for panels.
- **Until then a stand-in holds the start values.** It is the arrival itself as the only member of a batch, paused and without its callbacks; on the compositor it plays, since nothing is committed before the pass ends. Reason: states, exits and `Presto.Remove` in the same turn find an arrival to take over from, as they do without a batch, and the resolved one then plays only what is left to it. Rejected: writing the start values without an animation, which none of them would see.
- **Every stand-in goes before the first member plays, and its staggers measure again.** Reason: a start value such as `X` moves an element, which would be measured there, and the stagger keeps distances by count, so those of an earlier batch of the same size would stay.
- **Only staggers that depend on the group, and `Fold`'s offset, take that path.** The stagger says so itself (CORE-STAGGER-046), and the offset is known by its type, as it needs the element's size, which it does not have as it attaches. Reason: a plain `Presto.Stagger(30)` gives the same values either way, so the common list pays nothing and no existing arrival changes. A function value that reads the total cannot be told from one that does not, so it keeps seeing the arrivals so far.
- **The item-change window and a batch end after the next layout pass.** They close on `LayoutUpdated` plus a posted job, not at `DispatcherPriority.Loaded`. Reason: on Desktop layout runs on the next render tick, so `Loaded` ran before the pass that realized an added row, which then read as a scroll realization.
- **Pending arrival batches close on detach as well as after layout.** Registering a non-laid-out arrival batch listens to both `LayoutUpdated` and `DetachedFromVisualTree` on the batch host, unsubscribing both handlers on whichever fires first and removing the host from the static batch map synchronously on detach. Reason: a panel detached before `LayoutUpdated` fires would otherwise stay rooted in the static batch map indefinitely. Rejected: keying the batch map with a `ConditionalWeakTable`, which cannot be cleared by stale pass handlers cleanly and still leaves `LayoutUpdated` subscribed until layout runs.
- **Lists decide for their items; realization and recycling play nothing.** An item container's content enters only if its item was just added and exits only if it was removed or the list reset, and so does a container itself; a realization, a move and a transfer (BRIDGE-DECLLAYOUT) are the three kinds of non-arrival; the owner list is the `ItemsControl` hosting the items panel. Reason: a virtualizing panel detaches content when it recycles a container, so scrolled rows exited and entered, and a recycled container has lost the logical parent `ItemsControlFromItemContainer` reads. A container's parent is the panel itself, whose templated parent is the list above a nested `TreeView` section, so the panel resolves to its hosting list first; before, a page added to or removed from a section played nothing. Rejected: accepting that scrolled-in rows enter (as Framer does), a `Presence.IsInitialScope`, and treating a virtualizing panel's realizations as Initial (the panel does not say why it realized).
- **A `Move` is tracked as a move.** The list records moved items, the arrival classifies as Move and the departure as a recycle, so Enter, Exit and Reveal play nothing. Reason: a move used to play the moved row's exit on a ghost and its enter on the new row.
- **A transfer candidate is a non-arrival at attach; a decline plays the arrival late.** A row whose item matches a pending transfer classifies as Move when it attaches, and if the transfer is declined at the arriving container's first layout pass, the rows inside that container still classified Move play the arrival they would have played without the group, laid out. Reason: the arrival is classified at attach (BRIDGE-PRESENCE-005) and the transfer is confirmed only later, so the entrance must be withheld first; a decline happens only when the container is not effectively visible, where an arrival a pass late shows nothing different. Rejected: holding every attach in a grouped list until its first layout pass, which would delay ordinary entrances a frame and change BRIDGE-PRESENCE-015.
- **The first-appearance moment is named `Initial`.** Reason: it reads as first appearance (Framer Motion's term). Rejected: `Load`, since Avalonia's `Loaded` also fires for items added later; `Appear`.
- **`Arrive` is a real attached property and the fallback for both arrivals.** Initial plays `Initial ?? Arrive`, Enter plays `Enter ?? Arrive`; Realize, Recycle and Exit are unaffected. Reason: only a real property works from style setters and bindings, and setting Initial and Enter to one builder was duplication that pushed the sample back to `OnAttached`, which wrongly plays on recycling.
- **A Presto page transition counts as navigation.** Content under a host whose `PageTransition` is a `PrestoPageTransition` arrives as Initial and departs as Unload, so rows keep their Initial stagger under the transition. Reason: a page host nulls the old page's content while it is still visible at opacity 0, and its `Exit` ghosted and popped back into view.
- **`Presence.Mode` is `Sync` or `Wait`; there is no `popLayout`.** `Wait` holds incoming arrivals and shows, and a content host's new root even without a builder, at opacity 0 until the last exit ghost ends; `Sync` is the default. Reason: it matches Motion's `AnimatePresence mode="wait"`, with hold-until-measured as precedent. Rejected: `popLayout`, since a ghost never holds layout, so it would equal `Sync`.
- **Under `Wait`, a show is held like an attach, decided at the end of the turn.** A show under a `Wait` host with no exit in flight plays its entrance from the exit batch job (BRIDGE-PRESENCE-EXIT), held if an exit under the host started by then. Reason: an empty-state line, the usual element that appears when a list empties, is shown through `IsVisible`, not attached, and `ObservableCollection` raises `Count` before `CollectionChanged`, so the show can come before the last removal in the same turn. The job runs at `Send` priority, before layout and render, so BRIDGE-PRESENCE-015 still holds.
- **An element's own `IsVisible` flip is a lifecycle moment, played on the live element.** A show plays its arrival and a hide its `Exit`. Reason: most apps and Fluent templates show and hide through `IsVisible`, and a fade-out otherwise needed a `Motion` state plus code.
- **`HideMode` defaults to `Hold`.** The exit plays on the live element under a `VisibilityHold` taken in the `IsVisible` notification, keeping its slot; `Ghost` (layout collapses at once, the snapshot taken under a momentary hold) is opt-in and the one exception to "an element leaving invisible is never ghosted". Reason: the spike found the live path workable, and a snapshot of an invisible element draws nothing. Rejected: `Ghost` as the default.
- **Base flips are told from Presto's writes by base value plus priority.** The tracker records `GetBaseValue(IsVisible)`, skips changes at `Animation` priority, acts only when the base differs, and re-reads the base each frame while holding its own exit. Reason: neither test works alone (a hold's release carries the uncovered value's priority, and a hold pushed inside a template-priority flip still reads the old base), and nothing reports a base change under a hold.
- **The base watcher is an engine timer, one per held hide.** It is created with the hold, outside the caller's scope, and canceled when the hold ends; it runs on while the exit plays backwards. Reason: nothing reports a base change under a hold, so something must poll, and the exit's own `OnUpdate` is silent through its delay and has no compositor counterpart; a second hide has to be noticed during the playback; registered with the caller's scope, a revert would stop it. A UI thread too busy to poll is also too busy to have shown the element again. Rejected: a dispatcher timer like `Popover`'s, which would notice a re-show up to 30 ms late in the middle of a fade.
- **Ancestor reveal is opt-in `EnterOnShow`.** A shown host replays its effectively visible descendants' `Enter ?? Arrive` as one batch in visual-tree order, laid out; a nested host shown in the same pass joins the outer batch, and hiding plays only the host's `Exit` unless `ExitOnHide` is set. Reason: expanding a deep subtree should not replay everything by default, one batch in tree order keeps order staggers working, and joining avoids a double replay.
- **Content exits on a hide are opt-in, `ExitOnHide`.** Reason: an `Exit` inside a dialog otherwise means "when this is removed", and playing it on every close would make existing surfaces close slower. Rejected: turning it on with `EnterOnShow`, for the same reason.
- **The content leaves live, in place, not on ghosts.** Reason: the host is held visible anyway, so its content is still there, and showing it again can play it back as a held hide does (BRIDGE-PRESENCE-039). Each exit is reverted once the host has hidden, so the next show starts clean. Rejected: ghosts of the parts, which could not be played back onto the elements.
- **The host waits for its content by default, and `HideOrder` is a `MotionOrder`.** Reason: the point is to see the content leave, and a container that goes first hides it; `MotionOrder` already names the three choices. Rejected: the name `ExitOrder`, which BRIDGE-PRESENCE-EXIT rejected for ordering unrelated batches.
- **Showing the host again plays every exit back together.** The host's exit and every content exit reverse from where they stand, and `EnterOnShow` replays nothing. Reason: restarting the entrances would jump, and a mix of reversing and replaying would not read as one motion.
- **A hide batch starts at the end of the dispatcher turn.** The holds are taken in the notifications and the batch starts from the job that starts exit batches, which merges a pending host into the outermost one. Reason: one change often hides a host and one inside it, in either order, and the outer one has to find the inner one's content before it has started leaving by itself. The job runs before layout and render, so nothing is late on screen. Under `ReduceAll` there is nothing to merge for, and the host has to hide in the same call.
- **Content not seen yet stays unseen.** An entrance still at opacity 0, such as that of a row waiting for its stagger, is paused while the host hides. Reason: a menu closed while its rows still ripple in would otherwise bring the last rows in while the first ones leave. Rejected: giving those rows an exit, which holds the host open to play something nobody sees.
- **An element hidden mid-batch is held with its host.** Reason: a binding that hides a nested host a turn later than the outer one, or only when the host is hidden again, would pop it out mid-exit; its base is read again when the hold ends, since the hold hides changes from notifications.
- **Leaving the tree is not hiding.** A host removed mid-view, with or without `ExitOnHide`, leaves no ghosts of its parts (BRIDGE-PRESENCE-EXIT-002). Reason: page transitions own that moment.
- **Surfaces that cannot be held do not run content exits.** A host under `HideMode.Ghost`, a tooltip and a light-dismissed `Popup` closed past its hold are a bitmap by then, and their content leaves with the picture. Reason: nothing is left on screen to play them on.
- **Shown again mid-exit plays the exit back.** Under `Hold` the held exit reverses from where it stands (hidden again, it plays forward); under `Ghost` the ghost is dismissed and `Enter` plays; a held hide starts no `Wait`. Reason: an entrance with a `from` would snap and a from-less one would land on the mid-exit value, while reversing lands on the exit's start.
- **No `AutoAlpha` shorthand; `VisibilityHold` stays.** A GSAP-style `AutoAlpha` was built and removed, and the internal owner-keyed hold backs the held hide. Reason: `IsVisible = false` takes the element out of layout, unlike CSS `visibility: hidden`, so a fade ending hidden jumps; `HideMode.Hold` covers the need. Rejected: `AutoAlpha`.
- **A builder change restarts a running arrival.** Changing or clearing `Initial`, `Enter`, `Arrive` or `Reveal` while the element stays tracked reverts a running arrival and replays its moment from the builders now set; a finished arrival is left alone, and `Exit`, `EnterOnShow` or `ExitOnHide` changes restart nothing. Reason: a replaced surface follows its latest input; before, only clearing every builder reverted the arrival, so a cleared or swapped `Enter` kept playing the old one.
- **Arrivals and exits take `PrestoAvalonia.Thread`.** Held hides are covered here, ghosts by BRIDGE-PRESENCE-EXIT-050. Reason: an entrance stalls while content loads on the UI thread, and an exit while the view replacing it is built. The compositor carries neither `OnUpdate` nor `OnPause`, so a hide tracks the base `IsVisible` through the base watcher and its end through the end callback (BRIDGE-PRESENCE-EXIT). Split text stays on the UI thread in both directions: it has up to hundreds of pieces, and its recipes blur and mask. The pieces of an `AnimatedText` follow the thread (BRIDGE-TEXTREVEAL).
- **A hide that is shown again reverses on its own thread.** `CompositorAnimation.Reverse` recompiles from the mirror, so BRIDGE-PRESENCE-039 reads the same on both threads.
- **A played-back compositor exit leaves the arrival's end values on the compositor.** The exit took the composition properties, so reverting it writes identity; the arrival's mirror then stands the element where it ended through an instant compositor animation, in the same commit. Reason: a completed arrival rests there. The end values are read from what is drawn as the playback ends, not from the arrival, since a state may have taken properties over from it. Rejected: standing the element's own properties there, as a UI-thread exit needs, since the render transform and the next compositor exit's translation would add up.
- **A played-back exit hands over on the UI thread too.** When a played-back UI-thread exit ends over a completed arrival, the tracker reads the drawn value of every property the arrival animated, reverts the exit and the arrival, and sets the values that differ through an instant animation that stands in for the arrival until it is reverted. A property a `Motion` state holds is first dropped from the arrival and left to the state, and a brush is read as a snapshot, since a reverted tween rewrites the brush it drew. Reason: a UI-thread revert cannot restore the arrival: Replace composition overrode its tween when the exit was built, a transform shorthand reverts to identity (BRIDGE-TRANSFORMS-016), and a plain property to the first original the shared `AnimatedValue` holds. Rejected: parity limited to the properties the compositor carries (X, Y, Rotate, the scales, Opacity, brushes), which would still lose `Width` or an effect.
- **Each compositor arrival is its own animation, with its batch index.** Reason: each tracker keeps one handle to revert, and staggers resolve exactly as on the UI thread. The batch's arrivals share compiled tracks (BRIDGE-THREAD-079), so what is left per arrival is its mirror and its key frame animations. A batch resolved after its layout pass replaces each member's animation by another of its own, which shares the same tracks. Rejected: one animation over a resolved batch, which reverts all of it when one element leaves.
- **A `WhenDetached` on an arrival's builder is ignored on either thread.** Reason: `Presence` reverts the arrival at the detach itself, a compositor one's mirror targets a scratch object, so a detach never pauses it, and a set `WhenDetached` would make every arrival fall back.
- **An exit takes over from the arrival's mirror; a replay does not.** Before a UI-thread exit or a ghost's snapshot, the element's own properties are set to what is drawn (the arrival's mirror and those of the `Motion` states that took properties over) and the arrival is reverted, in one commit, as `PrestoPageTransition` does between threads. Reason: the snapshot and the exit's start values are read from the element, which the render thread never writes. A compositor exit needs none of it: it seeds from the mirror and takes the properties over in the registry (BRIDGE-THREAD-046). A replay reverts the arrival first on the UI thread too, so it starts from the element's base on both.
- **The state behind `Presence` is in classes of its own.** `Presence` holds the properties, the classification (`Presence.Arrivals.cs`) and the end-of-turn job. `PresenceTracker` is one element's arrival and exit, `ArrivalBatch` the arrivals under one panel, `PresenceWaiting` what a `Wait` host holds back and `ExitGhost` a ghost and its batch, each with its own static lists. Reason: each has its own fields and its own end, and nothing else then touches its lists. Rejected: splitting `PresenceTracker` into an arrival and an exit, which hand the element's animations and lent states to each other.
- **Features that manage their own lifetimes pass `WhenDetached.Continue`.** See BRIDGE-HELPERS.
- **A stagger rebuilds when the target count changes.** See CORE-STAGGER.
- **Exits play on a ghost.** See BRIDGE-PRESENCE-EXIT.
- **Hiding split text follows `HideMode`.** See BRIDGE-TEXTREVEAL.

## Non-goals

- A Motion-style `popLayout` mode: a ghost never holds layout, so it would equal `Sync` (`PresenceMode` remarks).
- Reveal mirroring by scroll direction.

## Open items

- BRIDGE-PRESENCE-019: only the origin is pinned; that `Presence` initializes the bridge before animating is not observable once a test has initialized it.
