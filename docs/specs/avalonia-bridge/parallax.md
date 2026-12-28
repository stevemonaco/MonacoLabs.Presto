---
id: BRIDGE-PARALLAX
title: Parallax scenes
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto.Avalonia/Parallax.cs
  - MonacoLabs.Presto.Avalonia/ParallaxScene.cs
  - MonacoLabs.Presto.Avalonia/ParallaxSceneExtension.cs
  - MonacoLabs.Presto.Avalonia/ExitGhost.cs
  - MonacoLabs.Presto.Avalonia/PrestoAvalonia.Values.cs
  - MonacoLabs.Presto.Avalonia/Events/PointerTracker.cs
  - MonacoLabs.Presto.Avalonia/Events/ScrollContainer.cs
  - MonacoLabs.Presto.Avalonia/Events/ScrollGeometry.cs
types:
  - Parallax
  - ParallaxScene
  - ParallaxSceneExtension
tests:
  - ParallaxTests
  - ParallaxScrollTests
  - BridgeAllocationTests
  - CarouselPageTests
  - ScrollStoryPageTests
  - ParallaxPageTests
  - ThroughTheLettersTests
upstream: []
depends:
  - BRIDGE-SCROLL
  - BRIDGE-SCROLLOBSERVER
  - BRIDGE-FOLLOW
  - BRIDGE-TRANSFORMS
  - BRIDGE-MAGNETIC
  - BRIDGE-PRESENCE-EXIT
  - CORE-MOTIONVALUE
  - CORE-REDUCED
---

# Parallax scenes

## Purpose

A host declares a camera (`Parallax.Scene`) and each control below it declares how deep it is (`Parallax.Depth`), so a picture made of layers moves as one when the pointer, the scroll, an idle drift or a value of the app moves the camera. Each layer is translated by its depth times the sum of the inputs, as the followed base of its `"X"` and `"Y"` shorthands (BRIDGE-FOLLOW-038), and `Parallax.Cover` enlarges it so its edges never show. `Scroll.Speed` (BRIDGE-SCROLL) stays for a single element that leads or lags the content around it. Also specifies `PrestoAvalonia.ParallaxValue`.

## Requirements

### Scenes and layers

- **BRIDGE-PARALLAX-001** — While a control with a `Depth` other than 0 is attached under a host with a `Scene`, the bridge shall translate it on each axis by its depth times the sum of the scene's inputs, each input being its amount in DIPs times its value from −1 to 1.
  - Tests: `ParallaxTests.EachLayerMovesByItsDepthAgainstThePointerAndRestsAtItsLayoutPosition`, `ParallaxScrollTests.TheScrollAddsToThePointerAndTheShift`, `CarouselPageTests.DraggingTheStripMovesEachParallaxLayerAtItsOwnRate`, `ThroughTheLettersTests.LeaningToOneSideNarrowsTheWallsThereAndTheRearOutlineGoesWithTheLand`, `ParallaxPageTests.FarLayersGoWithThePointerAndNearOnesAgainstItWhileTheTitleStands`, `ParallaxPageTests.TheDiveStaysPutWhileItsWaterRisesByDepthAndSinksBackTheSameWay`
- **BRIDGE-PARALLAX-002** — While every input is 0 (the pointer away, no shift, no drift, the host centered in its viewport), every layer shall be at its layout position.
  - Tests: `ParallaxTests.EachLayerMovesByItsDepthAgainstThePointerAndRestsAtItsLayoutPosition`, `ParallaxScrollTests.ANearLayerPassesFasterThanThePageAndRestsWithTheHostCentered`, `ParallaxPageTests.EveryLayerOfTheCenteredPanoramaStandsAtItsLayoutPositionOnceAssembled`
- **BRIDGE-PARALLAX-003** — A layer shall belong to the nearest host above it in the visual tree, however deep it sits; a `Scene` on the layer itself shall not count, so a host can be a layer of another.
  - Tests: `ParallaxTests.ALayerAtAnyDepthOfTheTreeAndOneAddedLaterMove`, `ParallaxTests.ALayerBelongsToTheNearestHostAboveItAndAHostCanBeALayerOfAnother`
- **BRIDGE-PARALLAX-004** — When a layer attaches, or gets its first `Depth` while attached, it shall stand at once where the camera puts it; a `Depth` change shall move it at once.
  - Tests: `ParallaxTests.ALayerAtAnyDepthOfTheTreeAndOneAddedLaterMove`
- **BRIDGE-PARALLAX-005** — When a `Scene` is set on a control that has layers below it, those it is nearest to shall move with it; when it is cleared, they shall move with the next host above, or stand free when there is none.
  - Tests: `ParallaxTests.SettingReplacingAndClearingASceneReHomesItsLayers`
- **BRIDGE-PARALLAX-006** — When a `Scene` is replaced, the new amounts and `Spring` shall apply at once, without a spring and without losing the pointer.
  - Tests: `ParallaxTests.SettingReplacingAndClearingASceneReHomesItsLayers`, `ParallaxTests.ReplacingASceneKeepsThePointerAndAppliesAtOnce`
- **BRIDGE-PARALLAX-007** — When a layer or its host detaches, or the layer's `Depth` returns to 0 or the only `Scene` above it is cleared, the bridge shall release the layer's `"X"` and `"Y"` bases, leaving its own transform; reattaching shall move it again.
  - Tests: `ParallaxTests.DetachingOrClearingLeavesTheLayersOwnTransform`
- **BRIDGE-PARALLAX-008** — A control whose `Depth` is 0 shall keep its render transform untouched.
  - Tests: `ParallaxTests.EachLayerMovesByItsDepthAgainstThePointerAndRestsAtItsLayoutPosition`
- **BRIDGE-PARALLAX-009** — `Scene`, `Depth`, `Cover`, `ShiftX` and `ShiftY` shall be settable from XAML, a scene as `{presto:ParallaxScene Pointer=24, Scroll=90, Drift=5, Shift=10}`.
  - Tests: `ParallaxTests.TheMarkupSetsASceneItsShiftAndDepths`

### Pointer

- **BRIDGE-PARALLAX-010** — The pointer value shall be, on each axis, the negated offset of the pointer from the host's center over half its size, clamped to −1 and 1.
  - Tests: `ParallaxTests.EachLayerMovesByItsDepthAgainstThePointerAndRestsAtItsLayoutPosition`, `ParallaxTests.AWindowCanBeTheHost`
- **BRIDGE-PARALLAX-011** — The pointer value shall follow the pointer through the scene's `Spring`, parsed as the `Spring` of `{presto:Follow}` is (BRIDGE-FOLLOW-059, -060), and be clamped again after it, so a spring that overshoots never moves a layer past its travel.
  - Tests: `ParallaxTests.ThePointerIsFollowedThroughTheSpringAndLeavingTheHostSpringsBack`, `ParallaxTests.ASpringThatOvershootsIsHeldWithinTheTravel`
- **BRIDGE-PARALLAX-012** — When `Spring` names no spring, setting it shall throw `FormatException`.
  - Tests: `ParallaxTests.ASpringThatIsNoSpringThrows`
- **BRIDGE-PARALLAX-013** — While the pointer is outside the host, or is a touch, pressed or not, the pointer value shall spring to 0.
  - Tests: `ParallaxTests.ThePointerIsFollowedThroughTheSpringAndLeavingTheHostSpringsBack`, `ParallaxTests.ATouchDoesNotMoveTheLayers`
- **BRIDGE-PARALLAX-014** — While the host's width or height is 0, the pointer value on that axis shall be 0.
  - Tests: `ParallaxTests.AHostWithNoSizeReadsNoPointer`
- **BRIDGE-PARALLAX-015** — All scenes over one `TopLevel` shall share its pointer tracker (BRIDGE-FOLLOW-070), and a scene whose `Pointer` is 0 shall not use one.
  - Tests: `ParallaxTests.ScenesOverOneWindowShareOneTrackerRemovedWithTheLast`

### Shift

- **BRIDGE-PARALLAX-016** — `ShiftX` and `ShiftY` on a host shall take a number, a string that is a number in the invariant culture, or a `MotionValue`, clamped to −1 and 1. A number shall apply at once, and a `MotionValue` at once and then on each flushed value, neither smoothed by `Spring`.
  - Tests: `ParallaxTests.AShiftIsANumberOrAMotionValueClampedAndAppliedAtOnce`, `ParallaxTests.TheMarkupSetsASceneItsShiftAndDepths`, `ParallaxPageTests.TheDiveStaysPutWhileItsWaterRisesByDepthAndSinksBackTheSameWay`
- **BRIDGE-PARALLAX-017** — When a shift is set to a string that is not a number, the setter shall throw `FormatException`, and to a number that is not finite, `ArgumentException`, leaving the old value.
  - Tests: `ParallaxTests.AShiftThatIsNoNumberThrowsAndKeepsTheOldValue`
- **BRIDGE-PARALLAX-018** — When a shift changes or the host detaches, the bridge shall stop listening to its `MotionValue`; on reattach it shall listen again and apply the latest value at once.
  - Tests: `ParallaxTests.AShiftIsANumberOrAMotionValueClampedAndAppliedAtOnce`, `ParallaxTests.AShiftValueIsFollowedOnlyWhileTheHostIsAttached`

### Scroll

- **BRIDGE-PARALLAX-019** — The scroll value shall be the signed distance from the viewport's center to the host's center over half the sum of their sizes, clamped to −1 and 1 and positive while the host is below or right of the center, and written in the scroller's offset notification.
  - Tests: `ParallaxScrollTests.ANearLayerPassesFasterThanThePageAndRestsWithTheHostCentered`, `ParallaxScrollTests.ASceneTallerThanTheViewportReachesItsTravelAsItLeaves`, `ParallaxScrollTests.AHostAtTheTopOfThePageStartsShortOfTheCenter`, `ScrollStoryPageTests.TheHeroLayersAreTranslatedByTheirDepths`
- **BRIDGE-PARALLAX-030** — The scroll value shall apply on the axis BRIDGE-SCROLL-003 picks for the nearest `ScrollViewer` above the host, and be 0 on the other axis and for a host in no `ScrollViewer`.
  - Tests: `ParallaxScrollTests.ANearLayerPassesFasterThanThePageAndRestsWithTheHostCentered`, `ParallaxTests.TheMarkupSetsASceneItsShiftAndDepths`
- **BRIDGE-PARALLAX-031** — When a layout pass moves or resizes the host or the viewport, the scroll value shall be measured again in that pass, not after the observers' debounce.
  - Tests: `ParallaxScrollTests.AViewportResizeAndALayoutChangeMeasureTheHostAgain`, `ParallaxScrollTests.AHostMovedByAnAncestorWhileTheExtentStaysIsMeasuredAgain`, `ParallaxScrollTests.AnOffsetClampedByShrunkenContentIsFollowed`
- **BRIDGE-PARALLAX-032** — A host shall hold its scroller's `ScrollContainer` while attached, without opening its wake window, and release it when it detaches.
  - Tests: `ParallaxScrollTests.ScrollingASceneDoesNotWakeTheEngineAndDetachingTheHostReleasesTheContainer`

### Drift

- **BRIDGE-PARALLAX-020** — While a scene's `Drift` is not 0, its camera shall wander within that amount on both axes, each axis a sine of its own period, starting from the center and easing in.
  - Tests: `ParallaxTests.ADriftStartsAtTheCenterEasesInAndStaysWithinItsAmountOnBothAxes`
- **BRIDGE-PARALLAX-034** — Each drifting scene shall take its own path, which a seed internal to the bridge replays.
  - Tests: `ParallaxTests.ADriftRepeatsFromItsSeedAndDiffersBetweenScenes`
- **BRIDGE-PARALLAX-035** — When a replacing scene has no `Drift`, the old one shall ease out, its amount counting as one of the scene's until it ends, and its timer shall then stop. A new `Drift` in place of another shall apply at once (BRIDGE-PARALLAX-006) and carry the path on.
  - Tests: `ParallaxTests.ARemovedDriftEasesOutUnderItsCoverAndThenRunsNoTimer`, `ParallaxTests.ANewDriftInPlaceOfAnotherAppliesAtOnceAndCarriesThePathOn`
- **BRIDGE-PARALLAX-036** — When `PrestoDefaults.ReducedMotion` is set, the drift shall stop at once and run no timer; when it is cleared, it shall start from the center again.
  - Tests: `ParallaxTests.ReducedMotionStopsTheDriftAtOnceAndItStartsFromTheCenterAgain`

### Layering and conflicts

- **BRIDGE-PARALLAX-021** — An animation of a layer's `"X"`, `"Y"` or scale shorthands shall play over the parallax and return to it when reverted.
  - Tests: `ParallaxTests.AnAnimationPlaysOverTheParallaxAndRevertingItReturnsToIt`, `ParallaxTests.AScaleAnimationPlaysOverTheCoverAndRevertsToIt`
- **BRIDGE-PARALLAX-022** — When `Depth` other than 0 meets `Follow.X`, `Follow.Y` or `Magnetic.Enabled` on one element, setting whichever comes second shall throw `InvalidOperationException` with a message that says to put one of them on a wrapper. The property that threw shall hold the value that was set and have no effect, while the first keeps moving the element.
  - Tests: `ParallaxTests.ADepthAndAnotherBaseOnOneElementThrowWhicheverComesSecond`, `ParallaxTests.ADepthAndAnotherFollowedShorthandShareAnElement`
- **BRIDGE-PARALLAX-033** — When a scene with a `Scroll` in a `ScrollViewer` moves a layer whose `Scroll.Speed` is not 1, a Debug build of the bridge shall log one warning for that layer, whichever was set first.
  - Tests: `ParallaxScrollTests.ASpeedOnALayerOfAScrolledSceneHidesTheSceneOnThatAxisAndWarnsOnce`, `ParallaxScrollTests.ASpeedOnALayerOfASceneWithoutScrollDoesNotWarn`
- **BRIDGE-PARALLAX-042** — While `Recipes.DepthIn` settles a layer (BRIDGE-RECIPES-117), its travel and scale shall be added to the layer's `"Y"` base and multiplied into its `"Scale"` base, in a scene or not, and leave no trace when they reach 0.
  - Tests: `ParallaxTests.DepthInSettlesALayerByItsDepthOverACameraThatGoesOnMovingIt`, `ParallaxTests.DepthInOnlyFadesAtDepthZeroAndLeavesNoTransformOutsideAScene`
- **BRIDGE-PARALLAX-043** — The exit ghost of a layer (BRIDGE-PRESENCE-EXIT-015) shall stand where its scene had put the layer and carry its depth for `Recipes.DepthOut`, and no scene shall move it.
  - Tests: `ParallaxTests.DepthOutPlaysOnAGhostFromWhereTheSceneHadTheLayer`

### Cover

- **BRIDGE-PARALLAX-023** — A layer with `Cover` shall be scaled about its center by the smallest factor that keeps its edges outside its layout box at every reachable offset: the larger, over the two axes, of 1 + 2 × travel ÷ the layer's size, where travel is the size of its depth times the sum of the sizes of the amounts that can act on that axis. `Scroll` counts only on the scroller's axis (BRIDGE-PARALLAX-030), and an axis on which the layer has no size does not count. What is left of a `DepthIn`'s travel counts as vertical travel.
  - Tests: `ParallaxTests.ACoveredLayersEdgesStayHiddenWhileItSettles`, `ParallaxScrollTests.ACoveredLayersEdgesNeverShowWithEveryInputAtItsExtreme`, `ParallaxScrollTests.TheScrollEnlargesACoveredLayerOnlyForTheScrollersAxis`, `ParallaxTests.ACoversFactorFollowsTheSizeTheDepthAndTheSceneAndNoInput`
- **BRIDGE-PARALLAX-037** — The factor shall be written as the followed base of the layer's `"Scale"` shorthand when the layer's size, its `Depth`, its scene or its scroller changes or a `DepthIn` settles it, and not when an input moves. `ReducedMotion` shall not change it.
  - Tests: `ParallaxTests.ACoversFactorFollowsTheSizeTheDepthAndTheSceneAndNoInput`, `ParallaxTests.ACoverKeepsItsScaleWhenReducedMotionFlips`
- **BRIDGE-PARALLAX-038** — When `Cover` is cleared or the layer leaves its scene (BRIDGE-PARALLAX-007), the bridge shall release the `"Scale"` base.
  - Tests: `ParallaxTests.ClearingACoverOrLeavingTheSceneReleasesTheScale`

### Reading the camera

- **BRIDGE-PARALLAX-024** — `PrestoAvalonia.ParallaxValue` shall hold the sum of the inputs, each weighted by its amount, over the sum of the sizes of the amounts that can act on that axis: −1 to 1, positive towards the right and the bottom.
  - Tests: `ParallaxTests.AParallaxValueWeighsEachInputByItsAmount`, `ParallaxScrollTests.AParallaxValueCountsTheScrollOnlyOnTheScrollersAxis`, `ParallaxPageTests.ShadowsSlideAgainstTheTiltUnderAFixedLightFurtherForAHigherSheet`
- **BRIDGE-PARALLAX-039** — `ParallaxValue` shall hold 0 while the host has no scene, its amounts are 0 or `ReducedMotion` is set, and follow a scene set later.
  - Tests: `ParallaxTests.AParallaxValueIsZeroWithoutASceneOrUnderReducedMotion`, `ParallaxPageTests.UnderReducedMotionTheShadowBoxHangsFlatWithItsShadowsAtRest`
- **BRIDGE-PARALLAX-040** — When the host leaves the visual tree, or the scope that was current at creation reverts, a `ParallaxValue` shall stop at its last value and not revive on reattach, as BRIDGE-FOLLOW-053 and -074 have it.
  - Tests: `ParallaxTests.AParallaxValueStopsWithItsScopeOrWhenItsHostDetaches`

### Reduced motion, visibility and design mode

- **BRIDGE-PARALLAX-025** — While `PrestoDefaults.ReducedMotion` is set, every layer shall be at its layout position, and the scene shall follow a change of the flag at once.
  - Tests: `ParallaxTests.UnderReducedMotionEveryLayerStandsAtItsLayoutPositionAndAChangeShowsAtOnce`, `CarouselPageTests.UnderReducedMotionTheParallaxLayersHoldStillOnTheDraggedStrip`, `ScrollStoryPageTests.UnderReducedMotionTheHeroLayersAndTheNumeralScrollWithThePage`, `ParallaxPageTests.UnderReducedMotionThePanoramaStandsStillAndItsFirefliesGlow`, `ParallaxPageTests.UnderReducedMotionTheShadowBoxHangsFlatWithItsShadowsAtRest`, `ParallaxPageTests.UnderReducedMotionTheDiveDarkensWhileItsLayersRest`, `ThroughTheLettersTests.UnderReducedMotionNothingMovesAndTheWallsKeepTheirPerspective`
- **BRIDGE-PARALLAX-026** — While the host is out of view or not effectively visible, the scene shall write nothing and run no timer and no spring. A host is out of view when both its layout slot and its box as drawn lie outside the viewport of any one `ScrollViewer` above it, on the axes that one scrolls, read after each layout pass.
  - Tests: `ParallaxScrollTests.ADriftingSceneScrolledOutOfViewStopsTheEngineAndCarriesOnWhenBack`, `ParallaxScrollTests.AScenesPointerRestsWhileScrolledOutOfViewAndIsReadAtOnceWhenBack`, `ParallaxScrollTests.AnOuterScrollerTakesASceneOutOfViewToo`, `ParallaxScrollTests.AScenePinnedOrTranslatedIntoViewKeepsRunning`, `ParallaxTests.AHiddenSceneWritesNothingAndStopsTheEngineUntilItShows`
- **BRIDGE-PARALLAX-041** — When the host comes back into view or is shown, every layer shall stand where the inputs now put it before that frame is drawn, with no spring from where it was, and the drift shall carry on from where it paused.
  - Tests: `ParallaxScrollTests.ADriftingSceneScrolledOutOfViewStopsTheEngineAndCarriesOnWhenBack`, `ParallaxScrollTests.AScenesPointerRestsWhileScrolledOutOfViewAndIsReadAtOnceWhenBack`, `ParallaxTests.AHiddenSceneWritesNothingAndStopsTheEngineUntilItShows`
- **BRIDGE-PARALLAX-027** — In design mode, the properties shall do nothing.
  - Tests: `ParallaxTests.DoesNothingInDesignMode`

### Defaults

- **BRIDGE-PARALLAX-028** — When not set, `Depth` and every amount of a `ParallaxScene` shall be 0, `Cover` false, and the pointer shall follow `Springs.Gentle`.
  - Tests: `ParallaxTests.UnsetADepthAndEveryAmountAreZeroAndTheSpringIsGentle`
- **BRIDGE-PARALLAX-029** (inherited) — The drift shall have a period of 12 s on the horizontal axis and 12 s times the golden ratio on the vertical one, and ease in and out over 2 s.
  - Tests: `ParallaxTests.ADriftStartsAtTheCenterEasesInAndStaysWithinItsAmountOnBothAxes`, `ParallaxTests.ARemovedDriftEasesOutUnderItsCoverAndThenRunsNoTimer`

## Invariants

- Each input's value stays within −1 and 1, so a layer never travels further than its depth times the sum of the amounts.
- A layer belongs to at most one host.
- A scene has at most one timer, its drift's.
- The pointer is measured against the host's layout slot, so moving the host as a layer of another scene does not change what it reads (BRIDGE-FOLLOW-068).

## Edge cases

- A pen counts as a mouse: it moves the camera while over the host, pressed or not.
- Only the host's bounds decide whether the pointer is inside it, so a pointer over another control drawn on top still counts.
- When one of the pair in BRIDGE-PARALLAX-022 is cleared, the one that threw takes effect only when it is set again to a different value.
- Moving the host under a resting pointer (a scroll, a layout change) moves the camera, as for the other pointer values (BRIDGE-FOLLOW-069).
- A host moved by a `ScrollObserver` pin reads as if it still scrolled, because the scroll is measured from its layout slot, which a pin does not move. A pinned scene uses `Shift`, and runs while the pin keeps it in view.
- A scene that a render transform alone moves into view, with its layout slot outside too, starts again with the next layout pass. A slide of a `Pager` does not meet this in a scroller of the other axis, since only the scrolled axes count.
- A host in no `ScrollViewer` is always in view, even pushed past its window's edge.
- A host side of 0 counts as 1 for BRIDGE-PARALLAX-026, since what an empty host holds can still show.
- `Cover` counts `Shift` on both axes even while only one of `ShiftX` and `ShiftY` is set, so a layer shifted along its long side alone is enlarged for travel along its short side that it never makes.
- `Cover` assumes a centered `RenderTransformOrigin`: about any other origin the scale grows the layer more to one side, and the opposite edge can show.
- `Cover` and `DepthIn` write the same `"Scale"` base as `Follow.Scale`, so on one layer whichever wrote last shows, and `DepthIn` releases the base when it ends. Put `Follow.Scale` on a wrapper.
- A layer whose `Depth` comes from a style leaves its scene as it loses its styles, just before its exit is snapshotted, so its ghost starts from the layout position. Set `Depth` on the layer itself. So does one whose first `Presence` property is set while it is attached, until it attaches again.
- A scroller that changes the axis it scrolls while the scene is in it changes a layer's `Cover` with the layer's next change of size, depth or scene.
- A layer whose own `RenderTransform` is replaced while the scene holds it keeps the limits of BRIDGE-TRANSFORMS: the new value shows once the layer is released.

## Threading and lifetime

- UI thread only. The host and each layer live in private attached values on their controls, so nothing outlives them. A host listens to the pointer, its shifts, its scroller, layout passes, its effective visibility and the reduced-motion signal only while attached. The drift's timer and the pointer's springs live only while the scene can be seen and may move.

## Reduced motion

- Nothing moves (BRIDGE-PARALLAX-025) and nothing runs (BRIDGE-PARALLAX-036); a covered layer keeps its scale (BRIDGE-PARALLAX-037).

## Allocation

- Setting a scene or a depth, attaching, re-homing, and leaving or entering the view allocate.
- A pointer move or an offset notification allocates nothing beyond the layers' shorthand writes: 80 bytes for each layer and axis that moved, the change args Avalonia raises for the write to its `TranslateTransform` (BRIDGE-TRANSFORMS Allocation). With 20 layers that is 3200 bytes for a frame that moves both axes and 1600 for a scroll.
  - Pinned by `BridgeAllocationTests.ASceneOfTwentyLayersAllocatesOnlyTheirTransformWrites`.

## Provenance

- No upstream counterpart.

## Decisions

- **A scene with layers, not more per-element properties.** Reason: depth only means something relative to a camera, and one host computes the camera once for all its layers. Rejected: `Parallax.PointerSpeed` beside `Scroll.Speed`, which repeats the amounts on every layer and cannot sum them.
- **`Scroll.Speed` stays.** Reason: it suits a loose element in an article that should lead or lag the text, and nothing about it is wrong there. On a layer of a scene it would hide the scene's movement along the scroller's axis, being written as an animation over the followed base (BRIDGE-SCROLL-088), so with `Scroll` set that logs a Debug warning.
- **Scroll is measured from the scene's center to the viewport's center**, clamped to −1 and 1 where the scene leaves the viewport. Reason: the composition is right in the middle of the screen, where it is looked at, and travel is bounded, which is what lets `Cover` work.
- **A host at the top of a page keeps its offset at rest.** It never reaches the center, so its layers start slightly apart. Reason: on Scroll story's 520 high hero with `Scroll` at 160, looked at 1400×1000 and 400×850, the layers start 8 to 24 DIPs from their layout positions, which reads as composition and not as a flaw, and `Cover` hides every edge. Rejected: measuring from the nearest position the host can reach, which would give the scroll value a different scale for each host.
- **Near layers move with the scroll and against the pointer.** A nearer layer passes faster as the page scrolls, and slides away from the pointer as if the viewer leaned towards it. Reason: both are what a camera move does, so inputs add up instead of fighting.
- **The scroll part is written in the offset notification, the rest on the engine.** Reason: a layer that trails its page by a frame shimmers, which is why `Scroll.Speed` does the same (BRIDGE-SCROLL-004). Pointer and drift have nothing to stay in step with.
- **The host is measured after each layout pass, and only then.** Its slot is kept in content coordinates, so the offset notification needs no measuring while the content is still arranged at the old offset. Reason: a layout pass is the only thing that moves a slot. Rejected: measuring on the host's `Bounds` and the scroller's `Viewport` and `Extent`, as `Scroll.Speed` does (a host moved by an ancestor while the extent stays, such as one in a reordered list, would keep its old position, and `Bounds` changes before its ancestors' do).
- **A layer's offset is the base of its `"X"` and `"Y"`**, the layer `Follow` writes. Reason: an entrance or a hover lift then plays over it and returns to it, as with `Magnetic`. The cost is that `Follow.X`, `Follow.Y` and `Magnetic` cannot share an element with a depth; put one of them on a wrapper. Setting both throws, where it is set, and the property that threw keeps its value without effect, as a bad `Follow` string does (BRIDGE-FOLLOW-036).
- **Layers find their host by walking up the visual tree, and a new host finds its layers by walking down.** Reason: both walks happen only on attach or when a scene is set or cleared, and the visual tree is what "under the host" means. Rejected: an inherited attached property, which follows the logical tree, so the content of a popup opened inside the scene would move with it.
- **A bad shift is rejected by the property's validation.** Reason: the setter then throws before the value is stored, as `Magnetic.Spring` does (BRIDGE-MAGNETIC-010), so the camera and the property never disagree.
- **A shift is not smoothed.** Reason: it usually carries a value that already moves, such as a pager's offset or a pinned scroll, and a graph states its own smoothing (BRIDGE-FOLLOW-042).
- **`Cover` scales about the center by the most the layer can travel.** The scale follows from the scene's amounts, the depth and the layer's size, so it changes only with layout. Reason: scaling needs nothing from the artwork. Rejected: growing the layer's bounds, which changes the layout of whatever is inside it.
- **A removed drift keeps its share of `Cover` until it has eased out.** Reason: the layer still moves that far, and an edge that shows is worse than a scale that settles two seconds later.
- **Drift is two slow sines of different periods, one for each axis, seeded per scene.** Reason: the path does not visibly repeat, two scenes do not move in step, and a test can replay it. It starts and stops eased, and pauses while the scene is out of view, as loops do when hidden. The seed is internal, because nothing outside the tests needs a path again.
- **`ParallaxValue` counts only the amounts that act on its axis.** Reason: a vertical scroller never moves the camera sideways, so counting its amount would keep the X value from ever reaching 1. Rejected: one sum for both axes.
- **Under reduced motion nothing moves.** Layers stand at rest and `Cover` keeps its scale, so the picture does not change size when the setting flips. Reason: parallax is a known trigger for vestibular discomfort, so there is no gentler variant.
- **Touch has no pointer part.** A finger is either scrolling or gone. Reason: following a press would fight the scroll.
- **A scene that cannot be seen costs nothing, and out of view is read from the scrollers above, after each layout pass.** Scrolling always causes a layout pass in the frame that draws it, so one check finds the scene coming into view in time, for nested scrollers too. Rejected: Avalonia's `EffectiveViewportChanged`, which clips to the window and to every clipping ancestor and is also raised only by layout passes, so a scene brought in by a render transform (a `Pager` slide, a page transition, an entrance) would stay still while it shows.
- **The layout slot and the drawn box both count as in view.** Reason: a pinned scene is drawn away from its slot, and an entrance can start outside the viewport and move in with no layout pass.
- **It runs on the UI thread.** Reason: pointer and scroll arrive there. The cost is redrawing the layers, measured on the Windows Desktop gallery's Parallax page (Release, 1400×1000 at 100% scaling, Ryzen 9 9950X, Intel Arc B580, a 180 Hz display, about 5% background load) with every shift set and the scroll offset written each frame, drift on in the first three scenes, Shadow box tilting, and the train of Through the letters running while its viewer moves from side to side. Over 16 s each, twice, Night crossing averaged 93 fps, Shadow box 87, The dive 123, Through the letters 151 and a sweep of the whole page 113, on the UI thread and the render thread alike. 95% of frames came within 17 ms everywhere, the longest took 19 ms, and the process used at most 55% of one core. That is above the 60 fps aimed for, so no layer is rasterized beyond the blurred ones that already were (Shadow box's shadows, The dive's nearest kelp, the poles and bushes beside the train's track). Rejected: rasterizing static layers as a rule, which costs memory and blurs a layer that `Cover` or `DepthIn` scales.
- **A layer leaves its scene after its exit is snapshotted.** It subscribes to the detach on each attach, behind `Presence`. Reason: the ghost must start where the layer was drawn, whichever of `Depth` and `Exit` the XAML names first.
- **A ghost carries its depth in a property of its own.** Reason: with `Parallax.Depth` set it would be a layer, and a scene on the window would move it a second time.

## Non-goals

- Device tilt: Avalonia has no motion-sensor API, and an app that has one can feed `ShiftX` and `ShiftY`.
- A page transition of its own: `PagePush` already moves the outgoing page a third as far (BRIDGE-RECIPES).

## Open items

- manual — a touchpad through the Parallax page's pinned scene is unchecked. On a trimmed WASM AOT Release publish in Chrome, at 60 frames a second, the page held 60 at rest, under the pointer and through a scroll of the whole page.
