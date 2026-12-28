---
id: BRIDGE-PARTICLES
title: Particle drawing and particle effects
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto
  - MonacoLabs.Presto.Compositor
sources:
  - MonacoLabs.Presto.Avalonia/Compositor/ParticleScene.cs
  - MonacoLabs.Presto.Avalonia/Compositor/ParticleFormation.cs
  - MonacoLabs.Presto.Avalonia/Compositor/FormationTransition.cs
  - MonacoLabs.Presto.Avalonia/Compositor/ParticleShape.cs
  - MonacoLabs.Presto.Avalonia/Compositor/Blend.cs
  - MonacoLabs.Presto.Avalonia/Compositor/ParticleOverlay.cs
  - MonacoLabs.Presto.Avalonia/ParticleEffect.cs
  - MonacoLabs.Presto.Avalonia/Completion.cs
  - MonacoLabs.Presto.Avalonia/CompositorCanvasExtensions.cs
  - MonacoLabs.Presto.Avalonia/ProjectileParams.cs
  - MonacoLabs.Presto.Avalonia/ProjectileHead.cs
  - MonacoLabs.Presto.Avalonia/Compositor/ProjectileFlight.cs
  - MonacoLabs.Presto.Avalonia/TimelineExtensions.cs
  - MonacoLabs.Presto.Avalonia/Prebuilt/Particles.cs
  - MonacoLabs.Presto.Avalonia/Recipes.Glyphs.cs
  - MonacoLabs.Presto.Avalonia/BurstExtension.cs
types:
  - ParticleScene
  - ParticleFormation
  - FormationTransition
  - ParticleShape
  - Blend
  - ParticleEffect
  - CompositorCanvasExtensions
  - ProjectileParams
  - ProjectileHead
  - TimelineExtensions
  - BurstExtension
tests:
  - ParticleSceneTests
  - ParticleFormationTests
  - ParticleRecipeTests
  - ParticleCanvasTests
  - ProjectileCanvasTests
  - TimelineEffectTests
  - BridgeAllocationTests
  - ReferencePagesTests
  - BuilderRecipePagesTests
  - MicroInteractionsPageTests
  - StorefrontPageTests
upstream: []
depends:
  - CORE-PARTICLES
  - CORE-MOTIONPATH
  - BRIDGE-SCENES
  - BRIDGE-BACKENDS
  - BRIDGE-RECIPES
  - BRIDGE-TOKENS
  - CORE-REDUCED
  - CORE-SCOPE
  - CORE-CALLBACKS
  - CORE-TIMELINE
  - BRIDGE-GLYPHS
  - BRIDGE-ATTACH
---

# Particle drawing and particle effects

## Purpose

`ParticleScene` is a `CompositorScene` (BRIDGE-SCENES) that steps any number of core `ParticleSystem`s (CORE-PARTICLES, which owns the simulation, emitter parameters and the per-system cap) and draws their particles on the render thread as one of the `ParticleShape`s, each system with its own `Blend`. It also holds `ParticleFormation`s: particles that each spring towards a point of their own, can be pushed by a repel point and retargeted to new points, so together they draw a shape such as text. The recipes `Recipes.Confetti`, `Sparkles` and `Burst` (BRIDGE-RECIPES owns their facade) emit into one overlay scene per window, or into a `CompositorCanvas` of the app's own from an anchor or a `Rect`, and `Recipes.Disintegrate` and `Assemble` blow a text block's letters away as a formation or gather them back; each returns a `ParticleEffect` handle that can be stopped, paused, completed, canceled and awaited. Under reduced motion the recipes spawn nothing. `CompositorCanvasExtensions.Emit` starts hand-built emitters in the `ParticleScene` of any `CompositorCanvas` from the UI thread, in canvas coordinates, and returns the same handle, whose `MoveTo` moves the emitters afterwards. `Launch` starts projectiles there: a head that flies along a path, a trail it leaves and an impact where it lands. `TimelineExtensions.AddEffect` plays such an effect as part of a `Timeline` (CORE-TIMELINE). Also specifies `Recipes.Confetti`, `Recipes.Sparkles`, `Recipes.Burst`, `Recipes.Disintegrate`, `Recipes.Assemble`, the copies of the first three on `Prebuilt.Particles`, and `{presto:Burst}`, a `CueAction` (BRIDGE-ATTACH) that bursts from the element it sits on.

## Requirements

### Scene

- **BRIDGE-PARTICLES-001** — When attached, a scene shall step every system it holds once per scene frame with the scene engine's `DeltaTime`, and redraw.
  - Tests: `ParticleSceneTests.ABurstDrawsAroundItsOriginAndNothingOnceItFinishes`
- **BRIDGE-PARTICLES-056** — While an attached scene holds no system, no formation and no launched projectile that is still to land, it shall run no timer and invalidate no frame, so its engine sleeps and its canvas requests no render-loop frames (BRIDGE-SCENES-015). It shall go idle after the frame that drops the last of them, which still redraws, and adding one shall wake it, stepping the first frame after the wake with a delta of 0 instead of the idle gap.
  - Tests: `ParticleSceneTests.EmptyParticleSceneStopsRequestingRenderFrames`, `ProjectileCanvasTests.AStillPendingLaunchKeepsTheSceneAwakeAndTheEffectRunning`
- **BRIDGE-PARTICLES-002** — `Add(parameters, origin)` shall start a system emitting from `origin`, in canvas coordinates, and return it.
  - Tests: `ParticleSceneTests.ABurstDrawsAroundItsOriginAndNothingOnceItFinishes`
- **BRIDGE-PARTICLES-003** — The scene shall never hold more than `MaxLive` live particles across all its systems; spawns over the cap shall be dropped, not queued.
  - Tests: `ParticleSceneTests.SeveralSystemsNeverExceedTheSceneCap`
- **BRIDGE-PARTICLES-004** — `MaxLive` shall default to 4 000, or 1 000 on Browser, Android and iOS.
  - Tests: `ParticleSceneTests.SeveralSystemsNeverExceedTheSceneCap`
- **BRIDGE-PARTICLES-005** — `Live` shall be the number of live particles summed over the scene's systems.
  - Tests: `ParticleSceneTests.SeveralSystemsNeverExceedTheSceneCap`
- **BRIDGE-PARTICLES-006** — When a system finishes, the scene shall drop it and stop drawing its particles.
  - Tests: `ParticleSceneTests.ABurstDrawsAroundItsOriginAndNothingOnceItFinishes`, `ParticleSceneTests.EachSystemReportsItsFinishOnTheUIThreadAndIsDropped`
- **BRIDGE-PARTICLES-007** — When a system added with a completion callback finishes, the scene shall run the callback on the UI thread.
  - Tests: `ParticleSceneTests.EachSystemReportsItsFinishOnTheUIThreadAndIsDropped`
- **BRIDGE-PARTICLES-008** — While a system is paused, the scene shall neither step nor drop it, and shall keep drawing its particles where they are.
  - Tests: `ParticleSceneTests.APausedSystemIsNeitherSteppedNorDroppedAndKeepsDrawingWhereItIs`

- **BRIDGE-PARTICLES-071** — `Add(parameters, origin, finished)` shall be public and start a system as `Add(parameters, origin)` does, with `finished` (null for none) as the completion callback of BRIDGE-PARTICLES-007.
  - Tests: `ParticleSceneTests.EachSystemReportsItsFinishOnTheUIThreadAndIsDropped`

### Emitting into a canvas

- **BRIDGE-PARTICLES-072** — `CompositorCanvas.Emit(parameters, origin, inStepWith)`, and its overload over a list of `(EmitterParams, Point)` pairs, `inStepWith` optional in both, shall start each system in the canvas's `ParticleScene` at its origin, in canvas coordinates, and return one `ParticleEffect` covering them all; for an empty list the effect shall be already complete.
  - Tests: `ParticleCanvasTests.OriginsAreInCanvasCoordinatesUnderAScaledAndMovedParent`, `ParticleCanvasTests.ThenCompletesOnceTheLastSystemFinishes`, `ParticleCanvasTests.AnEmptyListIsAlreadyComplete`, `ParticleCanvasTests.StopLetsTheLiveParticlesFinish`, `ParticleCanvasTests.CancelAndCompleteClearTheParticlesAtOnce`, `ParticleCanvasTests.PauseFreezesOnlyItsOwnEffectAndResumeContinuesIt`
- **BRIDGE-PARTICLES-073** — `Emit` on a canvas whose `Scene` is not a `ParticleScene` shall throw `InvalidOperationException`; on a canvas whose `Scene` is null, it shall set a new `ParticleScene` first.
  - Tests: `ParticleCanvasTests.ACanvasWithAnotherSceneThrowsAndOneWithNoneGetsAParticleScene`
- **BRIDGE-PARTICLES-074** — `Emit` on a canvas outside the visual tree shall queue the systems, which start when it attaches (BRIDGE-SCENES-007).
  - Tests: `ParticleCanvasTests.ParticlesEmittedBeforeAttachStartOnAttach`
- **BRIDGE-PARTICLES-075** — `Emit` shall emit whether or not `ReducedMotion` is set.
  - Tests: `ParticleCanvasTests.EmitIgnoresReducedMotion`
- **BRIDGE-PARTICLES-108** — Each system of an `Emit` given `inStepWith` that rides `Along` shall start its path's clock (CORE-PARTICLES) at the `PathTime` of `inStepWith`'s first system riding a path, in emission order, plus its own `Along.Offset`, the clock being read in the render-thread job that starts the system. Its systems not on a path shall start as without `inStepWith`.
  - Tests: `ParticleCanvasTests.AnEffectEmittedInStepWithAnotherRidesItsPathClockPlusItsOffset`
- **BRIDGE-PARTICLES-109** — Given an `inStepWith` that is complete, or has no system riding a path, the clock shall start at `Along.Offset`.
  - Tests: `ParticleCanvasTests.InStepWithACompleteEffectOrOneOffAPathStartsAtTheOffset`
- **BRIDGE-PARTICLES-110** — `Emit` shall throw `ArgumentException` at the call, emitting nothing, for an `inStepWith` of another canvas.
  - Tests: `ParticleCanvasTests.InStepWithAnEffectOfAnotherCanvasThrows`

### Launching projectiles

- **BRIDGE-PARTICLES-087** — `CompositorCanvas.Launch(projectile, arrived)`, and its overload over any sequence of `ProjectileParams`, shall launch each projectile in the canvas's `ParticleScene`, in canvas coordinates, and return one `ParticleEffect` covering them all. The canvas's scene, a canvas outside the visual tree, an empty sequence and `ReducedMotion` shall be treated as `Emit` treats them (BRIDGE-PARTICLES-072 to -075).
  - Tests: `ProjectileCanvasTests.ALaunchTreatsItsCanvasAsEmitDoes`, `ProjectileCanvasTests.EachHeadArrivesOnceOnTheUIThreadWithItsProjectile`, `ProjectileCanvasTests.LaunchIgnoresReducedMotion`
- **BRIDGE-PARTICLES-088** — After `Delay` ms, 0 when not set, on the scene's clock the head shall appear at the path's start and ride the path for `Duration` ms, shaped by `Ease`, at constant size and opacity, turned with the path's heading and drawn over its trail; it shall be gone in the frame it lands. A delay, launch or landing that falls inside a frame shall count from its exact time.
  - Tests: `ProjectileCanvasTests.TheHeadLeavesAfterTheDelayAndArrivesAtTheEndPointOnTheScenesClock`, `ProjectileCanvasTests.TheEaseShapesTheFlight`, `ProjectileCanvasTests.TheHeadTurnsWithThePathAndTheTrailIsAimedFromItsHeadingAndLeftBehind`
- **BRIDGE-PARTICLES-089** — `Trail` shall start with the head and emit along the same path (CORE-PARTICLES-056), its launch angles measured from the heading (CORE-PARTICLES-058) and its particles left behind.
  - Tests: `ProjectileCanvasTests.TheHeadTurnsWithThePathAndTheTrailIsAimedFromItsHeadingAndLeftBehind`
- **BRIDGE-PARTICLES-090** — `Impact` shall start at the path's end as the head lands.
  - Tests: `ProjectileCanvasTests.TheImpactStartsAtTheEndPointAsTheHeadLands`
- **BRIDGE-PARTICLES-091** — As each head lands, `arrived` shall run once on the UI thread with that head's `ProjectileParams`, also when `MaxLive` left no room for the head, and not once the effect is complete.
  - Tests: `ProjectileCanvasTests.EachHeadArrivesOnceOnTheUIThreadWithItsProjectile`, `ProjectileCanvasTests.AHeadWithNoRoomInTheSceneStillArrives`, `ProjectileCanvasTests.ACancelAsTheHeadLandsSuppressesTheArrival`
- **BRIDGE-PARTICLES-092** — The effect shall complete once every projectile has landed or been dropped and the last head, trail and impact particle has died.
  - Tests: `ProjectileCanvasTests.TheEffectCompletesOnceTheLastTrailOrImpactParticleHasDied`, `ProjectileCanvasTests.AStillPendingLaunchKeepsTheSceneAwakeAndTheEffectRunning`
- **BRIDGE-PARTICLES-093** — `Pause()` shall freeze the delays and flights too, and `Resume()` continue them.
  - Tests: `ProjectileCanvasTests.PauseFreezesTheDelayAndTheFlightAndResumeContinuesThem`
- **BRIDGE-PARTICLES-094** — `Stop()` shall end the trails and any impact already emitting, and drop every projectile still in its delay, which shall neither appear nor arrive. A head in flight shall go on to land, arrive and play its whole impact; one launched without a delay is in flight at once.
  - Tests: `ProjectileCanvasTests.StopDropsPendingProjectilesAndEndsTrailsWhileHeadsInFlightLand`, `ProjectileCanvasTests.StopRightAfterALaunchWithoutDelayLetsItFly`
- **BRIDGE-PARTICLES-095** — `Cancel()`, and all that ends an effect as it does (BRIDGE-PARTICLES-057, -076, -077), shall also drop the projectiles still in their delay or in flight, with no further impact or arrival.
  - Tests: `ProjectileCanvasTests.CancelAndADetachClearEverythingAndNothingMoreArrives`, `ProjectileCanvasTests.ACancelAsTheHeadLandsSuppressesTheArrival`
- **BRIDGE-PARTICLES-096** — Without `Path`, the path shall be `MotionPath.Through` over `From`, the point `Arc` (0 when not set) from the middle of the line between them, perpendicular to it, and `To`. A positive `Arc` shall lie on the upper side of the line, a negative one on the lower; for a vertical line, which has neither, positive is to the left of the direction of travel, and when `From` equals `To` it is straight up. With an `Arc` of 0 the path shall be straight, and with `From` equal to `To` as well, the head shall stay there until it lands. When `Path` is set, `From`, `To` and `Arc` shall not be used.
  - Tests: `ProjectileCanvasTests.AnArcPassesThroughThePointThatFarAboveTheMiddleOfTheLine`, `ProjectileCanvasTests.AProjectileThatGoesNowhereStaysPutAndLands`, `ProjectileCanvasTests.TheHeadTurnsWithThePathAndTheTrailIsAimedFromItsHeadingAndLeftBehind`
- **BRIDGE-PARTICLES-097** — `Launch` shall throw at the call, launching none of its projectiles: `ArgumentException` for one with neither a `Path` nor both `From` and `To`, for a `Trail` that sets `Along` or `Attached`, and for an `Impact` whose emission has no end, one riding a path that loops forever with no `Duration` included; `ArgumentOutOfRangeException` for a `Duration` that is not positive and finite and a `Delay` that is negative or not finite; and what the `ParticleSystem` constructor throws for a `Trail` or `Impact`.
  - Tests: `ProjectileCanvasTests.AnInvalidProjectileThrowsAtTheCallAndLaunchesNone`

### Drawing

- **BRIDGE-PARTICLES-009** (inherited) — The scene shall draw each particle as its system's `EmitterParams.Shape` when that is a `ParticleShape`, and as `Circle` otherwise.
  - Tests: `ParticleSceneTests.EveryShapeDraws`
- **BRIDGE-PARTICLES-010** (inherited) — A particle's size shall be the width of a `Rect`, `RoundedRect`, `Bitmap` or `FromGeometry` shape, the diameter of a `Circle` or `Glow`, the thickness of a `Streak` and the font size of a `Glyph`, centered on the particle.
  - Tests: `ParticleSceneTests.EveryShapeDraws`
- **BRIDGE-PARTICLES-011** — Every shape except `Streak` shall rotate by the particle's `Rotation` in degrees; while the emitter's `Flutter` is not zero, it shall also scale horizontally by `cos(FlutterPhase)`.
  - Tests: `ParticleSceneTests.ShapesTurnByTheParticlesRotationAndFlutterNarrowsThemByTheCosineOfItsPhase`
- **BRIDGE-PARTICLES-012** (inherited) — A `Streak` shall point along the particle's velocity and trail behind it by its travel over 24 ms, never shorter than its size, with rounded ends.
  - Tests: `ParticleSceneTests.EveryShapeDraws`
- **BRIDGE-PARTICLES-013** — A particle shall draw in its color at its opacity; when the emitter has `ColorOverLife`, or both `ColorMix` and `EndColor`, its color shall be quantized to 4 bits per channel. For a `Glow` that is the color and opacity of its center.
  - Tests: `ParticleSceneTests.AColorMixedTowardsAnEndColorIsQuantizedToFourBitsPerChannel`, `ParticleSceneTests.ARampedColorIsQuantizedToFourBitsPerChannel`, `ParticleSceneTests.ARampOverManyFramesReusesItsBrushes`
- **BRIDGE-PARTICLES-014** — A `Bitmap` shape shall draw the image at the particle's size, keeping its aspect ratio, at the particle's opacity and ignoring its color, and with the shape's `Blend`.
  - Tests: `ParticleSceneTests.EveryShapeDraws`
- **BRIDGE-PARTICLES-015** — `ParticleShape.Glyph` shall throw `ArgumentOutOfRangeException` for a character outside printable ASCII (`'!'` to `'~'`).
  - Tests: `ParticleSceneTests.AGlyphOutsidePrintableAsciiIsRejected`
- **BRIDGE-PARTICLES-016** — `ParticleShape.FromGeometry(geometry, size)` shall rasterize the geometry once, filled white in a box of `size`, and draw it as a `Bitmap` shape.
  - Tests: `ParticleSceneTests.EveryShapeDraws`
- **BRIDGE-PARTICLES-053** — `ParticleShape.Glyph` shall share one cached `SceneText` at `GlyphFontSize` across calls instead of allocating a new glyph run cache per call.
  - Tests: `ParticleSceneTests.ParticleShapeGlyphReusesASharedSceneText`
- **BRIDGE-PARTICLES-054** — `ParticleShape.FromGeometry` shall throw `ArgumentOutOfRangeException` when `size`'s width or height is not positive and finite.
  - Tests: `ParticleSceneTests.DisposingFromGeometryShapeDisposesOwnedBitmapWithoutDisposingCallerBitmap`
- **BRIDGE-PARTICLES-055** — `ParticleShape` shall implement `IDisposable`, idempotently disposing the bitmap created by `FromGeometry` while leaving caller-supplied `Bitmap` instances and the shared glyph cache untouched; a dispose from any thread shall wait for a draw of that bitmap in flight, and afterwards the shape and every `with` copy of it shall draw nothing.
  - Tests: `ParticleSceneTests.DisposingFromGeometryShapeDisposesOwnedBitmapWithoutDisposingCallerBitmap`, `ParticleSceneTests.ADisposedFromGeometryShapeAndItsCopiesDrawNothing`
- **BRIDGE-PARTICLES-078** — A system whose shape's `Blend` is not `Normal`, the default, shall draw each particle combined by that blend with what is under it, its own earlier particles and the controls beneath the canvas included: `Add` adds, clamped at white, `Screen` brightens without clamping and `Multiply` darkens. Every shape shall keep its size, rotation, flutter, color and opacity as BRIDGE-PARTICLES-009 to -014 say.
  - Tests: `ParticleSceneTests.OverlappingParticlesBlendWithEachOtherAndTheControlUnderTheCanvas`, `ParticleSceneTests.EveryShapeAddsEachParticleToTheOnesUnderIt`, `ParticleSceneTests.ABlendedShapeKeepsItsRotationFlutterAndSize`
- **BRIDGE-PARTICLES-079** — The scene shall draw its systems in the order they were added, each with its own blend.
  - Tests: `ParticleSceneTests.SystemsDrawInTheOrderAddedEachWithItsOwnBlend`
- **BRIDGE-PARTICLES-080** — Where the render backend does not support blending (BRIDGE-BACKENDS), every blend shall draw as `Normal`, and `SupportsBlending` shall say so (BRIDGE-SCENES-041).
  - Tests: `ParticleSceneTests.WithoutBlendingABlendedSystemDrawsAsNormal`
- **BRIDGE-PARTICLES-081** — Two `ParticleShape`s that differ only in `Blend` shall not be equal.
  - Tests: `ParticleSceneTests.ShapesThatDifferOnlyInBlendAreNotEqual`
- **BRIDGE-PARTICLES-082** — `ParticleShape.Glow(falloff)` shall draw a circle whose alpha stays at the particle's opacity from the center out to `1 − falloff` of its radius and falls linearly from there to 0 at the edge, with every blend and, where blending is unsupported, as `Normal`; `falloff` defaults to 1, and 0 draws a flat disc.
  - Tests: `ParticleSceneTests.AGlowFallsFromItsOpacityInTheCenterToNothingAtItsEdge`, `ParticleSceneTests.AGlowWithoutFalloffIsAFlatDisc`, `ParticleSceneTests.EveryShapeDraws`, `ParticleSceneTests.WithoutBlendingABlendedSystemDrawsAsNormal`
- **BRIDGE-PARTICLES-083** — `ParticleShape.Glow` shall throw `ArgumentOutOfRangeException` for a `falloff` outside 0..1 or NaN.
  - Tests: `ParticleSceneTests.AGlowsFalloffOutsideZeroToOneIsRejected`
- **BRIDGE-PARTICLES-084** — Two `Glow`s shall be equal only when their falloffs are.
  - Tests: `ParticleSceneTests.GlowsAreEqualWhenTheirFalloffIs`
- **BRIDGE-PARTICLES-085** — The gradients of `Glow` particles shall be cached: with `Normal` in the scene's brush cache, bounded as BRIDGE-SCENES-024 says, and with another blend by the render backend (BRIDGE-BACKENDS-024).
  - Tests: `ParticleSceneTests.GlowsOfManyColorsStayWithinTheCacheBound`, `ParticleSceneTests.AFullGlowCacheDisposesItsShaders`
- **BRIDGE-PARTICLES-086** — Once the caches are warm, drawing a system of additive `Glow` particles shall allocate no more than 128 bytes per frame (median), whatever the number of particles.
  - Tests: `BridgeAllocationTests.AnAdditiveGlowSceneOf500DrawsWithinItsBudget`

### Window overlay

- **BRIDGE-PARTICLES-017** — Unless given `into` or a canvas, the particle recipes shall emit into one overlay scene per top level, created on first use in the top level's own `OverlayLayer`, never one nested around the anchor, sized to the top level and following its size, with coordinates equal to top-level coordinates under either `FlowDirection`. Given one, `Confetti`, `Sparkles` and `Burst` shall emit into that canvas as `Emit` does (BRIDGE-PARTICLES-072 to -074), in canvas coordinates, an anchor being mapped to them by its transform to the canvas, whichever of the two is mirrored, and create no overlay.
  - Tests: `ParticleRecipeTests.ConfettiLaunchesFromTheAnchorsCenterInTopLevelCoordinates`, `ParticleRecipeTests.AnAnchorInAZoomedAndPannedBoardEmitsIntoItsCanvasInCanvasCoordinates`, `ParticleRecipeTests.OneOverlayIsSharedPerWindowAndRemovedOnceIdle`, `ParticleRecipeTests.AFirstEffectFromInsideANestedLayerUsesTheWindowsWhichPlaysTheNextOneToo`, `ParticleFormationTests.DisintegratesParticlesStartOnTheLettersOfAScaledBlock`, `ReferencePagesTests.OverTheOpenSheetTheOverlayBadgeSparklesAndTheOneInACanvasBeneathItIsCovered`, `ParticleRecipeTests.ABurstPlaysOnItsAnchorInARightToLeftWindow`
- **BRIDGE-PARTICLES-018** — The overlay shall not take input (`IsHitTestVisible` false).
  - Tests: `ParticleRecipeTests.OneOverlayIsSharedPerWindowAndRemovedOnceIdle`
- **BRIDGE-PARTICLES-019** — When the overlay's last running system finishes, the overlay shall be removed one second later, unless another effect starts in that window first.
  - Tests: `ParticleRecipeTests.OneOverlayIsSharedPerWindowAndRemovedOnceIdle`
- **BRIDGE-PARTICLES-020** — When `ReducedMotion` is clear (the reduced check runs first, BRIDGE-RECIPES-MEDIA-010) and the anchor is not in a top level with an overlay layer, or with `into` is not in the canvas's top level, `Confetti`, `Sparkles` and `Burst` shall emit nothing, play nothing on the anchor, and return an effect that is already complete.
  - Tests: `ParticleRecipeTests.AnAnchorOutsideAWindowEmitsAndPlaysNothing`, `ParticleRecipeTests.AnAnchorInAnotherWindowThanTheCanvasEmitsNothing`

### Recipes

- **BRIDGE-PARTICLES-021** — `Confetti` shall launch from the anchor's center, or that of the `Rect` given instead, two systems: `count − count / 4` fluttering, spinning rects and `count / 4` streaks, in `colors` or a six-color accent palette, aimed up with gravity.
  - Tests: `ParticleRecipeTests.ConfettiLaunchesFromTheAnchorsCenterInTopLevelCoordinates`, `ParticleRecipeTests.AnAnchorInAZoomedAndPannedBoardEmitsIntoItsCanvasInCanvasCoordinates`
- **BRIDGE-PARTICLES-022** — When `from` is given, `Confetti` shall launch along the middle of that edge of the window, or of the canvas it emits into, spread over its length and aimed inward.
  - Tests: `ParticleRecipeTests.ConfettiFromAnEdgeLaunchesAlongItAndIntoTheWindow`, `ParticleRecipeTests.ConfettiFromAnEdgeInACanvasUsesTheCanvassEdges`
- **BRIDGE-PARTICLES-023** — `Sparkles` shall emit `rate` small fading circles a second (default gold) over the anchor's bounds, as the axis-aligned box they map to when the recipe is called, or over the `Rect` given instead, until the effect is stopped.
  - Tests: `ParticleRecipeTests.SparklesRunUntilStopped`, `ParticleRecipeTests.SparklesFromAnAnchorOutsideAZoomedBoardCoverItsBoundsInCanvasCoordinates`, `ParticleRecipeTests.SparklesOverAnAreaCoverItUntilStopped`
- **BRIDGE-PARTICLES-024** — `Burst` shall emit `count` circles at once in a ring that slows and fades, in `color` or the first accent, each from the point where a ray from the anchor's center at an angle of `360° × i / count` leaves its bounds, mapped through the anchor's transform to the top level or canvas, aimed outward from the mapped center (within `180° / count` either way), and travelling about `distance` (default 58) DIPs of the top level or canvas beyond that point over the mean lifetime. A `Rect` shall take the place of the bounds, with no transform; where the outward vector is zero, as for a `Rect` with no size, a spark shall be aimed at its ray's angle.
  - Tests: `ParticleRecipeTests.OneOverlayIsSharedPerWindowAndRemovedOnceIdle`, `ParticleRecipeTests.BurstSparksStartOnTheEdgeOfAScaledAnchorAndTravelTheDistanceBeyondIt`, `ParticleRecipeTests.BurstFromAPointLaunchesARingFromIt`, `ParticleRecipeTests.BurstFromAnAreaStartsOnItsEdge`, `ParticleRecipeTests.AnAnchorInAZoomedAndPannedBoardEmitsIntoItsCanvasInCanvasCoordinates`
- **BRIDGE-PARTICLES-025** — While `PrestoDefaults.ReducedMotion` is set when a recipe is called, it shall spawn nothing, create no overlay, play `reduced` (default `Recipes.Pulse()`) on the anchor, with `into` too, and return an effect that is already complete; given a `Rect`, it shall play nothing.
  - Tests: `ParticleRecipeTests.UnderReducedMotionNothingSpawnsAndTheReducedFormPlays`, `ParticleRecipeTests.UnderReducedMotionAnAreaEmitsNothingAndAnAnchorPlaysItsReducedForm`, `BuilderRecipePagesTests.SubmitFlowThrowsConfettiOnSuccessUnlessMotionIsReduced`, `MicroInteractionsPageTests.LikingBurstsParticlesUnlessMotionIsReducedWhenTheHeartFadesIn`
- **BRIDGE-PARTICLES-107** — When `ReducedMotion` becomes set on the engine that was current as a `Sparkles` effect was created, the running effect shall stop as by `Stop()` (BRIDGE-PARTICLES-027), play nothing on its anchor, and not start again when the flag clears. A complete effect shall hold no registration for the signal.
  - Tests: `ParticleRecipeTests.RunningSparklesStopOnceReducedMotionIsSetAndPlayNothing`, `ParticleRecipeTests.StoppedSparklesStayStoppedWhenTheFlagClears`, `ParticleRecipeTests.ACompleteSparklesEffectHoldsNoSignalRegistration`
- **BRIDGE-PARTICLES-052** — `{presto:Burst}` shall provide a `CueAction` that, for a value that is not first, calls `Recipes.Burst` on its target with `Count` (default 24), `Color`, `Distance` and `Reduced`, does nothing for a first value, and throws `InvalidOperationException` for a target that is not a `Control`.
  - Tests: `ParticleRecipeTests.BurstOnACueEmitsFromItsTarget`, `ParticleRecipeTests.BurstOnACuePassesItsDistance`, `ParticleRecipeTests.BurstSkipsAFirstValueAndThrowsOffAControl`

### ParticleEffect

- **BRIDGE-PARTICLES-026** — `Then()` shall complete with the effect on the UI thread once the last of the effect's systems has finished and been dropped.
  - Tests: `ParticleRecipeTests.OneOverlayIsSharedPerWindowAndRemovedOnceIdle`, `ParticleRecipeTests.AwaitingAnEffectGivesIt`
- **BRIDGE-PARTICLES-111** — A callback given to `Then` shall run once with the effect, on the UI thread, inside the call or job that ends the effect and before the task completes, whenever `Then()` completes: on a cancel too, and on `Complete()` with the block already in its end state. On an effect already complete it shall run at once.
  - Tests: `ParticleRecipeTests.ThenRunsItsCallbackOnceHoweverTheEffectEnds`, `ParticleFormationTests.CompleteRemovesTheParticlesAndLeavesTheBlockInItsEndState`
- **BRIDGE-PARTICLES-112** — `Stop`, `MoveTo`, `Cancel`, `Complete`, `Pause`, `Resume` and `Revert` shall return the effect.
  - Tests: `ParticleRecipeTests.TheEffectsMethodsReturnIt`
- **BRIDGE-PARTICLES-027** — `Stop()` shall end the effect's emission and let its live particles finish.
  - Tests: `ParticleRecipeTests.SparklesRunUntilStopped`
- **BRIDGE-PARTICLES-028** — `Cancel()` shall remove every particle of the effect and complete `Then()` at once.
  - Tests: `ParticleRecipeTests.CancelClearsAndCompletesAtOnce`
- **BRIDGE-PARTICLES-029** — `Revert()` shall do what `Cancel()` does.
  - Tests: `ParticleRecipeTests.RevertClearsAndCompletesAtOnceAsCancelDoes`
- **BRIDGE-PARTICLES-030** — `Pause()` shall freeze the effect's particles and emission where they are, leaving other effects in the same overlay running, and `Resume()` shall continue them.
  - Tests: `ParticleRecipeTests.PauseFreezesOnlyItsOwnEffectAndResumeContinuesIt`
- **BRIDGE-PARTICLES-031** (inherited) — Once the effect is complete, `Stop`, `Cancel`, `Pause` and `Resume` shall do nothing, except as BRIDGE-PARTICLES-058 says.
  - Tests: `ParticleRecipeTests.ACompleteEffectIgnoresStopCancelPauseAndResume`
- **BRIDGE-PARTICLES-057** — `Complete()` shall remove every particle of the effect, complete `Then()` at once and leave the block of `Assemble` at `Opacity` 1 and that of `Disintegrate` at 0, before the effect's first frame and during `Assemble`'s closing fade too, which shall write nothing afterwards; for `Confetti`, `Sparkles` and `Burst` it shall do what `Cancel()` does. On a completed effect it shall do nothing, except as BRIDGE-PARTICLES-058 says.
  - Tests: `ParticleFormationTests.CompleteRemovesTheParticlesAndLeavesTheBlockInItsEndState`, `ParticleFormationTests.CompleteAndCancelEndAssemblesClosingFade`, `ParticleRecipeTests.CompleteOnAnEmitterClearsAndCompletesAsCancelDoes`
- **BRIDGE-PARTICLES-058** — On the effect a recipe returned under `ReducedMotion`, `Pause()`, `Resume()` and `Complete()` shall pause, resume and finish the animation playing in the particles' place, although `Then()` has completed.
  - Tests: `ParticleFormationTests.PauseResumeAndCompleteReachTheReducedFade`
- **BRIDGE-PARTICLES-032** — The effect shall be awaitable, completing as `Then()` does and giving the effect, as `ThenOrCancel()` does.
  - Tests: `ParticleRecipeTests.AwaitingTheEffectCompletesAsThenDoes`, `ParticleRecipeTests.AwaitingAnEffectGivesIt`
- **BRIDGE-PARTICLES-103** — `ThenOrCancel()` shall complete on the UI thread when the last system has finished, on `Complete()`, and when the anchor ends the effect (BRIDGE-PARTICLES-099). Under reduced motion, where nothing is emitted, it shall complete at once.
  - Tests: `ParticleRecipeTests.ThenOrCancelCompletesWhenTheLastParticleDiesOrOnComplete`
- **BRIDGE-PARTICLES-104** — `ThenOrCancel()` shall be canceled by `Cancel()`, `Revert()`, a timeline undoing the effect, a later `Disintegrate` or `Assemble` on the same block (BRIDGE-PARTICLES-047), and the canvas detaching or taking another scene (BRIDGE-PARTICLES-076), while `Then()` completes on each of them as before.
  - Tests: `ParticleRecipeTests.ThenOrCancelIsCanceledByCancelRevertAndADetachedCanvas`, `ParticleFormationTests.ASecondDisintegrateCancelsTheFirstsThenOrCancel`
- **BRIDGE-PARTICLES-105** — On an effect already ended, `ThenOrCancel()` shall return a completed or canceled task by how it ended.
  - Tests: `ParticleRecipeTests.ThenOrCancelCompletesWhenTheLastParticleDiesOrOnComplete`, `ParticleRecipeTests.ThenOrCancelIsCanceledByCancelRevertAndADetachedCanvas`
- **BRIDGE-PARTICLES-106** — When the token is canceled first, the task shall be canceled and the effect keep running. The task shall run its continuations asynchronously, and so shall `Then()` and an `await` of the effect, however it ends.
  - Tests: `ParticleRecipeTests.ThenOrCancelCompletesWhenTheLastParticleDiesOrOnComplete`, `ParticleRecipeTests.ThenNeverResumesInline`

- **BRIDGE-PARTICLES-076** — When an effect's canvas detaches, or its `Scene` is replaced, attached or not (BRIDGE-SCENES-003, -007), the effect, if still running, shall complete as by `Cancel()`, and attaching again shall show none of its particles.
  - Tests: `ParticleCanvasTests.DetachingTheCanvasCompletesItsEffectsAndAttachingAgainShowsNoneOfThem`, `ParticleCanvasTests.ReplacingTheSceneCompletesItsEffects`
- **BRIDGE-PARTICLES-077** — An effect that emits, a recipe's included, shall register with the scope current as it is created, so reverting the scope reverts it, and shall count as released (CORE-SCOPE-048) once complete.
  - Tests: `ParticleCanvasTests.RevertingAControlScopeCancelsItsEffectsAndLeavesOthersRunning`, `ParticleCanvasTests.AScopeDropsCompletedEffects`
- **BRIDGE-PARTICLES-098** — `MoveTo(origin)` shall set the origin of every system of the effect, in canvas coordinates, on the next scene frame, the next step spreading its spawns over the move (CORE-PARTICLES-055), so an emitter moved every UI frame leaves no gap wider than its spawn spacing. It shall not move a system that rides `Along`, a formation or an effect of `Launch`, and shall do nothing on a completed effect.
  - Tests: `ParticleCanvasTests.AnEmitterMovedEveryFrameLeavesNoGapInItsTrail`, `ParticleCanvasTests.MoveToMovesEveryEmitterExceptOnesRidingAPath`, `ParticleCanvasTests.MoveToDoesNothingOnACompletedEffect`, `ProjectileCanvasTests.MoveToLeavesProjectilesOnTheirPaths`

### Ending with the anchor

- **BRIDGE-PARTICLES-099** — When the anchor of a running effect of `Confetti`, `Sparkles`, `Burst`, `Disintegrate` or `Assemble`, in the overlay or with `into`, is detached from the visual tree or not effectively visible at the end of the dispatcher job in which it became so, the effect shall end as by `Complete()` (BRIDGE-PARTICLES-057), and no frame drawn after that shall show its particles.
  - Tests: `ParticleRecipeTests.AnEffectEndsWhenItsAnchorIsHiddenOrDetached`, `ParticleRecipeTests.AnAnchorMovedToAnotherParentKeepsItsEffect`, `ParticleRecipeTests.AnAssembleWhoseBlockIsHiddenLeavesItShown`, `ParticleRecipeTests.AwaitingAnEffectEndedByItsAnchorCompletesNormally`, `ParticleRecipeTests.EffectsWithoutAnAnchorIgnoreHiddenControls`, `ParticleRecipeTests.TheReducedFormPlaysOnWhenItsAnchorIsHidden`, `ReferencePagesTests.SwitchingTheFramedPageEndsBothBadgesSparklesAndSwitchingBackStartsNewOnes`
- **BRIDGE-PARTICLES-100** — When such a recipe is called with an anchor in a window that is not effectively visible, and the anchor is still not at the end of that dispatcher job, the effect shall end the same way, no frame having shown its particles.
  - Tests: `ParticleRecipeTests.AnAnchorShownInTheTurnOfTheCallGetsItsEffect`
- **BRIDGE-PARTICLES-101** — Showing or attaching the anchor again shall not start the effect again.
  - Tests: `ParticleRecipeTests.AnAnchorShownAgainStartsNothing`
- **BRIDGE-PARTICLES-102** — A completed effect shall hold no subscription on its anchor, however it completed.
  - Tests: `ParticleRecipeTests.ACompletedEffectLetsGoOfItsAnchor`

### Defaults

- **BRIDGE-PARTICLES-033** — When `count` is not given, `Confetti` shall launch 120 particles.
  - Tests: `ParticleRecipeTests.TheRecipesDefaultToOneHundredTwentyConfettiThirtySparklesASecondAndTwentyFourBurstCircles`
- **BRIDGE-PARTICLES-034** — When `rate` is not given, `Sparkles` shall emit 30 particles a second.
  - Tests: `ParticleRecipeTests.TheRecipesDefaultToOneHundredTwentyConfettiThirtySparklesASecondAndTwentyFourBurstCircles`
- **BRIDGE-PARTICLES-035** — When `count` is not given, `Burst` shall emit 24 particles.
  - Tests: `ParticleRecipeTests.TheRecipesDefaultToOneHundredTwentyConfettiThirtySparklesASecondAndTwentyFourBurstCircles`

### Formations

- **BRIDGE-PARTICLES-036** — `AddFormation(points, color, size)` shall place one particle on each point, in canvas coordinates; when the room left under `MaxLive` is smaller than the point count, it shall place one on each point at index `⌊i × points / room⌋` for each `i` below the room, so the points it uses spread evenly over the whole list.
  - Tests: `ParticleFormationTests.AFormationSpringsOntoItsPointsAndDrawsThere`, `ParticleFormationTests.FormationsCountAgainstTheSceneCap`, `ParticleFormationTests.ACappedFormationThinsItsPointsEvenly`
- **BRIDGE-PARTICLES-037** — Each frame, every particle of a formation shall accelerate towards its point by `0.0004 × s² × displacement − 0.028 × s × velocity` (DIPs and ms), where `s` is 400 divided by the formation's `Duration`, integrated in steps of at most 16 ms over a frame time capped at 100 ms.
  - Tests: `ParticleFormationTests.AFormationSpringsOntoItsPointsAndDrawsThere`, `ParticleFormationTests.DurationScalesTheSpringInTime`
- **BRIDGE-PARTICLES-048** — A formation's `Duration` shall default to 400, and setting it to 0 or less shall throw `ArgumentOutOfRangeException`.
  - Tests: `ParticleFormationTests.DurationScalesTheSpringInTime`
- **BRIDGE-PARTICLES-038** — While `Repel` is set, a particle closer to it than `RepelRadius` (default 80) shall also accelerate away from it by `0.04 × (1 − distance / RepelRadius)` DIP/ms²; particles farther away shall not be pushed.
  - Tests: `ParticleFormationTests.ARepelPointPushesOnlyTheParticlesWithinItsRadius`
- **BRIDGE-PARTICLES-039** — `Retarget(points, transition)` shall give each point, in order, a particle not yet given one and not fading out: the nearest one, or with `Swarm` the next in a shuffle of those particles seeded with 0; each point left over shall spawn a particle on itself that fades in over 300 ms, and each particle left over shall fade out over 300 ms and be removed at opacity 0. When the points outnumber the formation's particles not fading out plus the room left under `MaxLive`, it shall first thin them to that many as `AddFormation` does.
  - Tests: `ParticleFormationTests.RetargetPairsNearestAndSpawnsOrFadesTheDifference`, `ParticleFormationTests.FormationsCountAgainstTheSceneCap`, `ParticleFormationTests.RetargetPairsAsAFullNearestScanWouldWithTiesToTheLowerIndex`, `ParticleFormationTests.SwarmPairsBySeededShuffleRatherThanDistance`, `ParticleFormationTests.ACappedFormationThinsItsPointsEvenly`
- **BRIDGE-PARTICLES-049** — With `Sweep`, `Retarget` shall hold each particle's spring and fade for `0.6 × Duration` times its distance from the formation's leftmost particle as a share of the formation's width.
  - Tests: `ParticleFormationTests.SweepSetsParticlesOffLeftToRight`
- **BRIDGE-PARTICLES-050** — With `Burst`, `Retarget` shall add to each particle a velocity away from the formation's mean position of `0.35 × the formation's larger side × √stiffness`, scaled per particle between 0.6 and 1.4.
  - Tests: `ParticleFormationTests.BurstThrowsEveryParticleOutwardBeforeItGathers`
- **BRIDGE-PARTICLES-051** — When `transition` is not given, `Retarget` shall pair as `Nearest`.
  - Tests: `ParticleFormationTests.RetargetPairsNearestAndSpawnsOrFadesTheDifference`
- **BRIDGE-PARTICLES-040** — A formation's particles shall count towards `Live` and `MaxLive`, for systems' spawns as for the formation's own.
  - Tests: `ParticleFormationTests.FormationsCountAgainstTheSceneCap`
- **BRIDGE-PARTICLES-041** — The scene shall draw each formation particle as a square of the formation's `size` centered on the particle, in its color at its opacity, and shall drop a formation once it holds no particle.
  - Tests: `ParticleFormationTests.AFormationSpringsOntoItsPointsAndDrawsThere`, `ParticleFormationTests.RetargetPairsNearestAndSpawnsOrFadesTheDifference`

### Text particles

- **BRIDGE-PARTICLES-042** — `Disintegrate(block)` and `Assemble(block)` shall sample each character's outline (as `PrestoAvalonia.GlyphOutline` reads it) with `GlyphPoints.Sample(outline, size / scale, Fill, index)` (BRIDGE-GLYPHS) at the character's slot, where `scale` is the square root of the area scale of the block's transform to the top level and `size` is `max(2, FontSize × scale / 24)`; map each point through that transform into top-level coordinates; set the block's `Opacity` to 0 at once; and add a formation of those points to the window's overlay, colored as the block's `Foreground` (black when it is not a solid color) with particles `size` top-level DIPs wide.
  - Tests: `ParticleFormationTests.DisintegrateHidesTheBlockAndBlowsItsFillPointsAway`, `ParticleFormationTests.AssembleConvergesOnTheLettersThenShowsTheBlock`, `ParticleFormationTests.AnUnscaledBlocksParticlesAreItsFillPointsAsWideAsTheirSpacing`, `ParticleFormationTests.DisintegratesParticlesStartOnTheLettersOfAScaledBlock`, `ParticleFormationTests.AssemblesParticlesConvergeOnTheLettersOfAScaledBlock`
- **BRIDGE-PARTICLES-043** — `Disintegrate` shall release its particles from their points left to right over the first half of twice `Tokens.Long`; each particle shall be given the drift velocity (0.12, −0.06) DIP/ms, each axis scaled per particle between 0.5 and 1.5, when the dispersal starts, its spring damping that velocity until the particle is released; a released particle shall be pushed by a turbulence field of 0.0008 DIP/ms² and fade out over the second half; the effect shall complete once the last has faded, leaving the block at `Opacity` 0. All of this shall play `2 × Tokens.Long / duration` times as fast, so the effect lasts `duration` (default twice `Tokens.Long`) and its particles take the same paths; a `duration` that is not positive shall throw `ArgumentOutOfRangeException`.
  - Tests: `ParticleFormationTests.DisintegrateHidesTheBlockAndBlowsItsFillPointsAway`, `ParticleFormationTests.DisintegrateGivenADurationLastsExactlyThatLongAndTravelsAsFar`
- **BRIDGE-PARTICLES-044** — `Assemble` shall start each particle away from its point along the drift by `Tokens.Long` to twice that, plus up to `Tokens.Distance` either way on each axis, drawn from seed 0, fading in over 300 ms; once every particle is opaque, within 0.5 DIP of its point and slower than 0.02 DIP/ms, the block shall fade to `Opacity` 1 over 300 ms with `Tokens.Ease` while the particles fade out, and the effect shall complete once they have. Given a `duration`, it shall instead set the formation's `Duration` to `duration − 300`, fade the particles in over that time when it is shorter than 300 ms, and once that time has passed snap every particle onto its point, at rest, and close as above, so the effect lasts `duration`; a `duration` of 300 or less shall throw `ArgumentOutOfRangeException`.
  - Tests: `ParticleFormationTests.AssembleConvergesOnTheLettersThenShowsTheBlock`, `ParticleFormationTests.AssembleGivenADurationLastsExactlyThatLong`, `ParticleFormationTests.SettleBySnapsAStragglerOntoItsPointAtTheDeadline`
- **BRIDGE-PARTICLES-045** — When `ReducedMotion` is set as `Disintegrate` or `Assemble` is called, or the block has no overlay layer, it shall spawn nothing, create no overlay and return an effect that is already complete, and `Disintegrate` shall fade the block's `Opacity` to 0, `Assemble` from 0 to 1, over `Tokens.Short` with `Tokens.Ease`.
  - Tests: `ParticleFormationTests.ReducedTheBlockFadesAndNothingSpawns`
- **BRIDGE-PARTICLES-046** — On an effect holding a formation, `Cancel()` and `Revert()` shall remove its particles, `Pause()` and `Resume()` shall freeze and continue it, and `Stop()` shall do nothing. `Cancel()`, `Pause()` and `Resume()` shall also stop, hold and continue the closing fade of `Assemble`.
  - Tests: `ParticleFormationTests.PauseAndResumeFreezeAndContinueAFormationAndStopLeavesItRunning`, `ParticleFormationTests.CancelAndRevertRemoveAFormationsParticles`, `ParticleFormationTests.CompleteAndCancelEndAssemblesClosingFade`, `ParticleFormationTests.PauseHoldsAssemblesClosingFade`
- **BRIDGE-PARTICLES-047** — When `Disintegrate` or `Assemble` is called on a block whose previous `Disintegrate` or `Assemble` effect is still running, it shall cancel that effect first, so its particles are removed, its `Then()` completes and it no longer changes the block's `Opacity`.
  - Tests: `ParticleFormationTests.StartingAgainMidEffectCancelsTheFirst`

### In a timeline

- **BRIDGE-PARTICLES-059** — When a timeline plays forwards past the position of an effect added with `AddEffect(effect, position, duration)`, it shall call `effect`, which creates and starts the effect; building the timeline shall not.
  - Tests: `TimelineEffectTests.PlayingPastThePositionStartsTheEffect`, `TimelineEffectTests.ATimelinePausedByACallbackAtThePositionStartsTheEffectOnResume`, `TimelineEffectTests.APausePointAtThePositionStartsTheEffectOnResume`
- **BRIDGE-PARTICLES-060** — When the timeline is paused or resumed, it shall pause or resume the effect.
  - Tests: `TimelineEffectTests.PausingAndResumingTheTimelineFreezesAndContinuesTheEffect`
- **BRIDGE-PARTICLES-061** — When the timeline is completed, it shall complete the effect (BRIDGE-PARTICLES-057), first creating it if it had not started, so no particle is drawn.
  - Tests: `TimelineEffectTests.CompletingTheTimelineShowsTheEndState`, `TimelineEffectTests.CompletingAnEndedTimelineCompletesTheEffectStillRunning`, `TimelineEffectTests.AnEmitterIsCanceledByACompleteAndSpawnsNothingWhenSoughtPast`
- **BRIDGE-PARTICLES-062** — When the timeline is sought to a time past the position, muted or not, in either direction and inside the given `duration` too, it shall complete the effect as BRIDGE-PARTICLES-061 does.
  - Tests: `TimelineEffectTests.SeekingPastThePositionShowsTheEndState`, `TimelineEffectTests.ADurationReservesRoomAndASeekIntoItShowsTheEndState`
- **BRIDGE-PARTICLES-063** — When the playhead returns to the position or before it, by a seek, muted or not, or by playing backwards, the timeline shall cancel the effect and restore the `Opacity` the block of `Disintegrate` or `Assemble` had before it started; playing past the position again shall create a new effect.
  - Tests: `TimelineEffectTests.SeekingBackBeforeThePositionUndoesTheEffectAndPlayingOnStartsANewOne`, `TimelineEffectTests.SeekingToTheEndAndBackBeforePlayingLeavesNothingBehind`, `TimelineEffectTests.AnIterationPlayedBackwardsShowsTheEndStateAndThenUndoesIt`, `TimelineEffectTests.UndoingTwoEffectsOnOneBlockGivesBackTheOpacityItHadBeforeTheFirst`
- **BRIDGE-PARTICLES-064** — When the timeline or its scope is reverted, also after the timeline has ended, the effect shall be undone as by BRIDGE-PARTICLES-063.
  - Tests: `TimelineEffectTests.RevertingTheTimelineOrItsScopeUndoesTheEffect`, `TimelineEffectTests.UndoingTwoEffectsOnOneBlockGivesBackTheOpacityItHadBeforeTheFirst`
- **BRIDGE-PARTICLES-065** — An effect shall take no room on the timeline, or `duration` when it is given.
  - Tests: `TimelineEffectTests.ADurationReservesRoomAndASeekIntoItShowsTheEndState`, `TimelineEffectTests.AnEffectStillRunningWhenTheTimelineEndsFinishesByItself`
- **BRIDGE-PARTICLES-066** — When a looping timeline enters an iteration that plays forwards, it shall undo the effect before any child renders and start a new one once it passes the position.
  - Tests: `TimelineEffectTests.ALoopingTimelineRestartsTheEffectEachIteration`
- **BRIDGE-PARTICLES-067** — When the timeline plays to its end while the effect runs, the effect shall finish by itself.
  - Tests: `TimelineEffectTests.AnEffectStillRunningWhenTheTimelineEndsFinishesByItself`
- **BRIDGE-PARTICLES-068** — Under `ReducedMotion`, the timeline shall pause, resume, complete and undo the animation playing in the particles' place as it does the particles.
  - Tests: `TimelineEffectTests.ReducedTheTimelinePausesAndResumesTheFade`, `TimelineEffectTests.ReducedTheTimelineCompletesAndUndoesTheFade`, `TimelineEffectTests.AnEmittersReducedFormFollowsTheTimelineToo`
- **BRIDGE-PARTICLES-069** — When the timeline is canceled before its end, or is paused because its last target left the visual tree (`PrestoAvalonia.WhenDetached`), it shall complete the effect.
  - Tests: `TimelineEffectTests.CancelingTheTimelineCompletesTheEffectRatherThanLeaveItFrozen`, `TimelineEffectTests.ATimelinePausedByItsTargetsLeavingTheTreeCompletesTheEffect`
- **BRIDGE-PARTICLES-070** — The fades of an effect a timeline plays shall not compose, so they shall not cut short the timeline's own tweens of the block's `Opacity`.
  - Tests: `TimelineEffectTests.TheTimelinesOwnFadesOfTheBlockSurviveTheEffect`, `TimelineEffectTests.AssemblesClosingFadeLeavesTheTimelinesOwnFadeWhole`

## Invariants

- A scene's live count, formations included, never exceeds `MaxLive`, and each system's never exceeds its `MaxParticles` (CORE-PARTICLES).
- Systems and formations are touched only on the render thread; `ParticleEffect` reaches them through `CompositorCanvas.Invoke`.
- An effect never outlives its scene's time on the canvas: it is complete once the canvas has detached or been given another scene.
- An overlay exists for a window exactly while some effect in it is running or within the idle second after the last one finished.

## Edge cases

- `Add`, `AddFormation`, `Live`, `SupportsBlending` and every member of a `ParticleFormation` belong to the render thread: call them from a scene callback or `CompositorCanvas.Invoke`; reading them from the UI thread races.
- `Retarget` finds each point's particle through a grid of cells about two particles wide, searched outward from the point, so retargeting thousands of particles costs a few milliseconds on the render thread once; points far from every remaining particle search more cells.
- A character with no outline, such as an emoji, spawns no particles in `Disintegrate` or `Assemble`; it disappears with the block and comes back with it.
- `Disintegrate` and `Assemble` read the block's transform as they start, so a block scrolled, moved or resized while the effect runs leaves its particles behind.
- Canceling a `Disintegrate` or `Assemble` effect removes its particles but leaves the block's `Opacity` where it stands, which is 0 until `Assemble`'s closing fade starts; `Complete()` leaves it at the effect's end state.
- A timeline joined to another with `Timeline.Sync` is moved by a seek every frame, so an effect in it never plays: it shows its end state once past its position and is undone before it (`TimelineEffectTests.InATimelineSyncedIntoAnotherTheEffectShowsItsEndState`). Add the effect to the outer timeline to see it play. A `Scrub` does the same.
- A seek to exactly the position leaves the effect to come, so playing on from a label starts it; a seek to the timeline's end shows the end state of an effect placed there.
- An iteration that plays backwards, and a timeline played in reverse, show an effect's end state down to its position.
- An effect at the very end of a looping timeline is seen only in the last iteration, unless the timeline has a `LoopDelay`.
- `Sparkles` never end by themselves, so a timeline that plays past them leaves them running: keep the effect from the factory and `Stop` it, or complete the timeline. Setting `ReducedMotion` stops them too (BRIDGE-PARTICLES-107); clearing it again starts nothing, so a page that wants them back calls `Sparkles` again.
- The timeline's tweens of the same block's `Opacity` compose with each other, not with the effect: one after it needs an explicit from value, and a seek back from it into the gap before it shows what the tween before the effect left.
- Two effects that overlap on one block still follow BRIDGE-PARTICLES-047, in a timeline too.
- Under reduced motion the `reduced` builder plays even when the anchor is outside a window; outside reduced motion such an anchor plays nothing.
- The overlay's offset from the top level is measured once, when it is created.
- `Burst` with a `count` of 0 or less emits nothing, creates no overlay and returns an effect that is already complete (under reduced motion it still plays `reduced` on an anchor).
- `Confetti` with `from` reads the canvas's size when it is called, so on a canvas not laid out yet it launches from the origin.
- The anchor's place in the canvas is read when the recipe is called: particles stay where they are on the canvas when the anchor moves, and move with the canvas.
- Fading, clipping, scrolling away or covering the anchor ends nothing (`ParticleRecipeTests.AFadedOrScrolledAwayAnchorKeepsItsEffect`).
- During a page transition the old page stays visible, so its particles last until it is hidden or removed. A hide that `Presence` holds for an exit ends the effect once the element is hidden.
- An effect in a timeline that ends with its anchor leaves the timeline playing (`TimelineEffectTests.AnEffectEndedByItsAnchorLeavesTheTimelinePlaying`), and a loop that creates it again under a hidden anchor shows nothing.
- `MoveTo` gives every system of the effect the same origin, so those of a list emitted at different points gather on it. It runs one frame behind the UI thread, and of several calls between two scene frames only the last counts.
- A `Streak` head draws as a dot, since a head has no velocity of its own: use another shape, or a trail of streaks.
- A `Trail` with a `Duration` of its own emits for that long, at the path's end once the head has landed. An `Impact` that sets `Along` rides that path instead of starting where the head landed.
- `Trail` angles start from the heading, so the default `Angle` of −90 points to the left of the flight; 180 is backwards.
- Projectiles that share a `Trail` with a `Seed` leave identical trails.
- `Glyph` particles are about two orders of magnitude slower to draw than the other shapes; keep them to a few dozen live particles. Blended, each is also a layer of its own.
- `Add` lights up the controls under the canvas, and shows nothing over white. Under an ancestor Avalonia draws into a layer of its own, as one with an `Effect` or an `OpacityMask`, particles blend only with what is in that layer.

- An `await` on an effect ended by a detach resumes in a later dispatcher job, so an `Emit` made there plays when the canvas attaches again (`ParticleCanvasTests.AnEmitAwaitingADetachedEffectPlaysOnTheNextAttach`). After one ended by a scene swap, an `Emit` made there goes to the new scene.

## Threading and lifetime

- `Emit`, `Launch`, recipes and `ParticleEffect` methods run on the UI thread; stepping and drawing run on the render thread on the scene's own engine (see BRIDGE-SCENES). Completion callbacks and `Then()` resolve on the UI thread.
- A running effect is held by its canvas, its anchor and the scope it was created in; a completed one lets go of the canvas and the anchor, and the scope drops it at its next prune.
- A timeline holds the effect it plays and reaches it through hooks on its child and itself (CORE-TIMELINE-050, -051); it stays in its scope after it ends, so reverting the scope still undoes the effect.
- Each overlay is held per `TopLevel` in a weak table; its idle timer runs on `Presto.Engine`.

## Reduced motion

- The recipes spawn nothing and play their `reduced` builder on the anchor, or nothing when given a `Rect` (BRIDGE-PARTICLES-025); `Disintegrate` and `Assemble` fade the block out or in (BRIDGE-PARTICLES-045). The effect keeps that animation, so a timeline can pause, complete and undo it (BRIDGE-PARTICLES-068). A `Sparkles` effect already running when `ReducedMotion` is set stops as by `Stop()`, its live particles finishing their short lives, and does not start again when the flag clears (BRIDGE-PARTICLES-107); the finite recipes finish in the form they started with. A hand-built `ParticleScene`, and what `Emit` and `Launch` start in one, is the app's own drawing and is not affected by `ReducedMotion` or `ReduceAll`, as plain timers are not (Reduced motion emits nothing; hand-built scenes are exempt).

## Allocation

- Drawing a scene of 500 live particles allocates nothing per frame once the brush cache is warm; stepping them allocates nothing (CORE-PARTICLES).
  - Pinned by `BridgeAllocationTests.AParticleSceneOf500DrawsWithoutAllocating`.
- A system with a blend other than `Normal` allocates a fixed amount per frame and nothing per particle: 120 bytes measured for one system of circles or glows. Avalonia allocates 88 of them to lease the canvas, 24 for the feature and 64 for the lease, so the 64 bytes of the other budgets are out of reach; the other 32 are the frame's one backend. A blended `Glyph` allocates its layer, which is not pinned.
  - Pinned by `BridgeAllocationTests.AnAdditiveGlowSceneOf500DrawsWithinItsBudget`.
- A `Normal` `Glow` allocates 344 bytes per particle and frame, measured at 500 particles: Avalonia builds a shader for each ellipse a gradient brush fills. Not pinned.
- Stepping and drawing a formation of 500 particles pushed by a repel point allocates nothing per frame; `AddFormation` and `Retarget` allocate their buffers once.
  - Pinned by `BridgeAllocationTests.AFormationOf500StepsAndDrawsWithoutAllocating`.
- A `Sparkles` effect registers for the reduced-motion signal once per call, never per frame, and leaves the list as it completes, so a signal with no effect running allocates nothing; the scene budgets above are unchanged.
  - Pinned by `BridgeAllocationTests.ASignalWithNothingLiveAllocatesNothing`.

## Provenance

- No upstream counterpart. The planned API listed `ParticleShape.Bitmap(IImage)`; the code takes a `Bitmap`.

## Decisions

- **Particles are drawn on the render thread from a limited shape set.** `ParticleScene` is a public sealed `CompositorScene` holding any number of systems, stepped by a `Timer` on the scene engine with `Engine.DeltaTime`; the shapes are `Rect`, `RoundedRect`, `Circle`, `Streak`, `Glyph` and `Bitmap`, an arbitrary path is rasterized once on the UI thread (`FromGeometry`) and drawn as a bitmap, and rotation and flutter go through `PushPreTransform`. Reason: `ImmediateDrawingContext` has rectangles, ellipses, lines, glyph runs and bitmaps but no geometry, and `PushPreTransform` returns a struct, so it allocates nothing.
- **An empty scene pauses its step timer.** The timer is created paused unless the scene already holds work, paused at the end of the step that empties the scene and resumed by `Add` and `AddFormation`. Reason: with no running timer the scene engine stops its render-thread frame source (BRIDGE-SCENES-015), which removes both the per-frame tick and the redraw; the shared recipe overlay is empty for its idle second, and a hand-built scene for most of its life. The engine's `DeltaTime` after a sleep spans the sleep, so the first step after a wake uses 0 and a burst starts at its origin. A scene holding only paused systems keeps ticking, since it still has to draw them. Rejected: keeping the infinite timer and skipping `Invalidate`, which still wakes the compositor every vsync.
- **`Blend` is on `ParticleShape`, not on `EmitterParams`.** Reason: the core is free of drawing, and `EmitterParams.Shape` is already its opaque slot for it. Rejected: a core `EmitterParams.Blend`.
- **Presto has its own `Blend` with four values.** Reason: these are the modes effects need, and the type crosses the render seam without naming a Skia type or Avalonia's `BitmapBlendingMode`; more can be added. Rejected: exposing all of `BitmapBlendingMode`, whose Porter-Duff modes make no sense for particles.
- **`SupportsBlending` starts true.** Reason: only a drawing context can answer, and a `Normal` system does not ask one. An app that adds a blended system when it reads true finds out as that system draws, and takes its other look from then on; starting false, it would never try. How each shape blends, and what it was measured against, is in BRIDGE-BACKENDS Decisions.
- **`Glow` is a method, `Glow(falloff = 1)`.** It is written `ParticleShape.Glow() with { Blend = Blend.Add }`. Reason: C# allows no property and method of one name, and a parameter is how `RoundedRect(radius)` takes its own. Rejected: a `Glow` property with a `Falloff` to set, which would be on every shape.
- **A `Glow` is a `Circle` with a falloff.** The falloff is the outer part of the radius that fades, linearly. Reason: size, placement and blending are then those of a circle, and 0 is one exactly. Rejected: an exponent on the fade, whose flat end is a limit rather than a value.
- **A `Normal` `Glow` fills its circle with Avalonia's radial gradient brush.** Reason: a soft circle is useful without blending, and that needs no render backend. It costs an allocation per particle, which a blended one does not have, so a `Normal` `Glow` is deliberately outside the scene allocation budget (BRIDGE-SCENES-025). Rejected: leasing the canvas for it too, which would leave no soft shape where there is no lease.
- **Ordinary controls get no blend property.** Reason: Avalonia has no backend-neutral way to composite a control's subtree with a blend. Rejected: an attached property that renders the subtree to a bitmap every frame.
- **Color-over-life is quantized to keep the brush cache.** Palette colors are drawn as-is; a color over life, mixed or ramped, is quantized to 4 bits per channel. Reason: `CompositorScene.Brush` keys on the exact color and quantizes only opacity, so quantizing lets brushes be reused.
- **One-call helpers share one overlay canvas per top level.** `Confetti`, `Sparkles` and `Burst` measure the anchor on the UI thread and post an emitter to one hit-test-invisible `CompositorCanvas` per `TopLevel` in its `OverlayLayer`, as exit ghosts are, created on first use and removed after a second with no live particle; each returns a `ParticleEffect` handle. Reason: not recorded.
- **The overlay canvas is drawn left to right, and an anchor is mapped to `into` through the window.** Reason: the overlay's coordinates are the window's, which are never mirrored, and a canvas that inherits right-to-left drew a burst on the wrong side of the window. Mapping straight from an anchor to a canvas beside it is wrong once one of them is mirrored (BRIDGE-RECIPES, "`ThemeReveal`'s pictures are drawn left to right, and the reveals map points through the window").
- **Particles stay on the window.** The recipes draw in the top level's own overlay layer even from an anchor inside a nested `VisualLayerManager`; an app that wants particles to stay inside a layer gives `Confetti`, `Sparkles` and `Burst` an `into` canvas there. Reason: confetti from a button in a sheet should fall over the whole window, and a window has one scene, which would be lost with a nested layer it was placed in. Rejected: the nearest layer, as the text recipes use.
- **Particle caps drop over-cap spawns.** `ParticleScene.MaxLive` defaults to 4 000 on desktop and 1 000 on Browser, Android and iOS (`EmitterParams.MaxParticles`, 500, bounds one system); spawns over a cap are dropped, not queued. Reason: starting points from the field sample's measurements (60 fps to about 7 500 drifting particles on the dev machine, lower on Browser), with desktop's 4 000 confirmed by measurement on the Particles page.
- **Reduced motion emits nothing; hand-built scenes are exempt.** Under `ReducedMotion` the recipes spawn nothing, resolve `Then()` at once and play an optional `reduced` builder on the anchor (default `Recipes.Pulse()`); neither flag affects hand-built emission, by `ParticleScene.Add`, `Emit` or `Launch`, before or after a flip. A `Sparkles` effect already running stops when the flag is set (Running `Sparkles` stop when reduced motion is set). Reason: a hand-built scene is the app's own drawing, exempt as `Presto.Set` and plain timers are, and only the app knows its still form.
- **Running `Sparkles` stop when reduced motion is set.** This is the one exception to BRIDGE-REDUCED's "Caller-owned handles keep their form, on both threads". Reason: that rule protects `await`, seek state and identity. A `Sparkles` effect has no seek state, and stopping completes `Then()` normally, as an anchor that leaves does. A `Sparkles` effect is also the one recipe that never ends by itself, and infinite motion that ignores the flag is the failure BRIDGE-REDUCED's "Persistent motion follows a flag change" exists to prevent. It stops instead of clearing: the page is still on screen, and sparkles fading out over their short lives are less motion than a jump, while nothing new spawns. The effect is registered through `ReducedMotionFollowers` on the engine current at the call, only while it runs. Rejected: clearing at once; playing the `reduced` pulse, which marks a call, not a flip; restarting when the flag clears, which would revive an effect whose `Then()` has completed (An effect that ended with its anchor does not resume). `Confetti`, `Burst`, `Disintegrate` and `Assemble` are finite and finish in the form they started with (BRIDGE-REDUCED-044).
- **`Emit` is an extension on `CompositorCanvas`, not a method on `ParticleScene`.** Reason: the scene lives on the render thread, and the UI thread reaches it only through its canvas; `Emit` posts the work as the overlay does. Rejected: a posted `ParticleScene.Emit` message, which returns no handle and needs `OnMessage` plumbing.
- **`Launch` is sugar over two or three systems per projectile.** The scene only holds, per projectile, the clock that starts them. Reason: everything it does is reachable from `Along`, `Attached` and `Emit`, so a custom projectile is still possible. Rejected: a dedicated projectile simulation in the scene.
- **A projectile's delay, flight and landing run on the scene's clock.** `arrived` follows that clock, not the head particle. Reason: head, trail and impact then agree to the frame, and game logic such as damage does not depend on the particle cap. Rejected: UI-thread timers, which drift from the render thread; the head particle's death, which never comes for a head the cap dropped.
- **`Arc` builds a lob with `MotionPath.Through` over three points.** Reason: the spline passes through the middle point, so `Arc` is the height a caller sees, with no Bézier to sample by hand; a caller who needs another curve passes `Path`. Above is the upper side of the screen whichever way the shot goes, since a lob rises to the left too. Rejected: a fixed side of the direction of travel, which would make shots to the left sag.
- **A `Trail` is aimed from the heading.** Reason: exhaust points backwards on any shot, which nothing else in `Launch` can say, while smoke that spreads all around is unaffected and rising smoke is a negative `Gravity`. Rejected: angles fixed to the canvas, as a plain emitter has.
- **A `Trail` that sets `Along` or `Attached` throws.** Reason: `Launch` gives it the path, and attached particles would fly with the head instead of trailing it. Rejected: overriding both silently.
- **`Stop` lets heads in flight land, impact and arrival included, and drops those still waiting.** Reason: a shot already fired finishes as it would have, while `Stop` still means that nothing new starts. An `Impact` therefore has to end by itself, or a stopped effect might never complete. Rejected: dropping the impact, which leaves a shell that vanishes on its target; still launching the waiting ones, which leaves no way to cease fire.
- **`Launch` is exempt from reduced motion, as `Emit` is.** Reason: it is the app's own drawing, and a game decides its own reduced form, such as a short static line. Rejected: a built-in reduced form.
- **`MoveTo` spreads the move over one step.** Reason: the UI thread and the render thread tick at different moments, and a jump would leave a gap in the trail. Rejected: extrapolating from the last two positions, which overshoots when the source stops.
- **`MoveTo` leaves an effect of `Launch` alone.** Reason: its path is fixed when it is launched, and moving only the impact would part it from the head.
- **A canvas without a `ParticleScene` throws.** Reason: emitting into a scene that cannot draw particles is a bug, and silently emitting nothing hides it. A canvas with no scene yet gets a new `ParticleScene`, the only reading of the call.
- **`Emit` takes a point, with no anchor overload.** Reason: a caller with a control can map its bounds into the canvas in one call. Rejected: an anchor on `Emit` for symmetry with the recipes, which adds overloads nothing asked for.
- **Starting in step is a parameter of `Emit`, resolved on the render thread.** `inStepWith` is appended last to both overloads, and the shipped signatures change as under Effect durations. Reason: emitter parameters cannot change in flight, so a new value takes a new effect, and the new effect has to carry on where the path is. Only the render thread knows that exactly, since that is where the clock runs; a page reading the clock across threads is a frame or two late on every restart, and the errors add up. It also serves a trail added to a head already in flight. Rejected: a UI-thread `ParticleEffect.PathTime` snapshot, which is always a frame or two late; phases counted on the scene's own clock, which would start every looping path at an unpredictable point; changing an effect's parameters in place, which rebuilds the pool and the resolved curves.
- **An `inStepWith` of another canvas throws.** Reason: two scenes step at different moments and can be paused or detached apart, so "in step" could not be kept. Rejected: reading across scenes and hoping.
- **The `Rect` overloads reuse the anchor geometry.** A `Rect` in canvas space is the anchor's calculation with the identity transform; the overlay, `into` and a `Rect` differ only in the bounds, transform, surface size and what emits. The new `into` is appended last, and the shipped signatures change as under Effect durations. Reason: one code path, and a zero-size rect gives the obvious point burst. Rejected: separate `Point` overloads, which would duplicate `Burst`'s edge math.
- **Under reduced motion, a `Rect` recipe emits nothing and returns a completed effect.** Reason: there is no anchor to play `reduced` on, and the caller can play its own reduced form.
- **`Sparkles` cover the anchor's bounds as mapped.** Reason: with `into`, an anchor outside a zoomed canvas has another size in canvas coordinates, and its own width and height would cover the wrong area; the overlay takes the same path, so a scaled anchor is covered as drawn there too.
- **Recipes join the ambient scope too.** Reason: a confetti burst started by a control that then leaves the tree should not outlive the scope that made it, and the timeline path already reverts with its scope (BRIDGE-PARTICLES-064). Rejected: registering only canvas effects, which would make two kinds of `ParticleEffect` with different lifetimes.
- **A detached canvas completes its effects.** The canvas tells its effects before it sends the detach, so their clears still reach the scene and a reattached one does not replay them; a replaced scene, or a queue cleared with one, ends them the same way. Reason: the scene's engine stops on detach (BRIDGE-SCENES-004), so the `finished` callbacks would never run and `Then()` would hang.
- **Particles are not seekable; pause is per effect.** A particle simulation cannot be sought or reversed; `ParticleEffect` pauses and resumes through an internal flag on each of its systems, and a seeded burst can be replayed from the start. Reason: a simulation stepped by `dt` has no seekable timeline, and per-system pause keeps other effects in the same shared overlay running. Earlier, pause went through the effect's timer; replaced because one timer steps the whole overlay.
- **Particles are played by a timeline, never sought by one.** `AddEffect` starts, pauses, completes and undoes an effect with its timeline (hooks: CORE-TIMELINE-050, -051), and a seek past its position shows its end state. Reason: the simulation steps by elapsed time and has no state for a given moment, and showing the end state keeps the sequence around the effect right. Rejected: re-simulating from the start on every seek, which costs a full run per scrubbed frame.
- **`AddEffect` takes a factory.** Reason: an effect starts when it is created, so the timeline has to create it, and again after a seek back or a loop. Rejected: taking a `ParticleEffect`, which would already be playing and could play only once.
- **An effect takes no room on the timeline unless a duration is given.** Reason: an emitter, or an `Assemble` given no duration, ends when its particles die or its springs settle, which is not known up front; `duration` reserves room for what should follow it, and passing the same length to `Disintegrate` or `Assemble` makes the effect fill it. So that an effect added last is not cut off as it starts, a timeline that plays to its end lets it finish, and only `Complete()` ends it.
- **`Complete` on an emitter equals `Cancel`.** Reason: the end state of confetti is no confetti.
- **A reduced effect keeps the animation that plays in its place.** `Then()` still completes at once, but `Pause`, `Resume` and `Complete`, and the timeline, reach it. Reason: a skip is one `Complete()` in both motion modes. `Cancel` and `Revert` still leave it alone, since code that awaits an effect and then cancels it would stop the fade midway. Rejected: completing `Then()` with the fade, which changes what awaiting code sees under reduced motion.
- **An effect nothing can resume is completed, not frozen.** Canceling the timeline, or its targets leaving the tree, completes the effect. Reason: frozen particles would stay over the window, whatever it shows by then, and canceling an `Assemble` would leave its block invisible.
- **An anchored effect ends when its anchor is gone, by default.** Reason: whatever outlives a page is drawn over the next one, and nobody who writes `_ = Recipes.Burst(control)` expects sparks there. Rejected: a parameter that opts in, which would have to be known before the bug is met.
- **There is no parameter to opt out, or to choose between stopping and clearing.** Reason: an effect that should outlive a control has the wrong anchor. One that stays works: a parent, the page, or the window for `Confetti` from an edge, where the anchor only picks the window; an effect at the place of something being removed is a `Rect` in a canvas. Rejected: `outlive: true`, one more optional argument on three recipes and `{presto:Burst}` for a case that has a spelling.
- **It breaks three uses.** A burst on a row that is then deleted, confetti from a button in a dialog that closes on the same click, and `into` with a game piece destroyed as it explodes now show nothing or are cut short. Reason: each has a fix in the choice of anchor above. A window used as the anchor pulses whole under reduced motion, so it should be given `reduced`.
- **Effective visibility counts, not only attachment.** Reason: a page kept hidden for a swipe back is the case an app cannot catch, since nothing unloads; `Animate.OnAttached`, `Motion` and the marquee follow the same signal.
- **Opacity, clipping, scrolling and being covered do not count.** Reason: `Disintegrate` and `Assemble` set their own block's `Opacity` to 0, and a fade-out often launches the burst that goes with it; an anchor scrolled away usually comes back, and knowing about it takes a check on every layout pass. Particles that should scroll, clip or be covered with their surroundings go `into` a canvas there. Rejected: the in-view test of `Parallax`, which suits a loop that pauses and resumes.
- **The particles are cleared at once.** Reason: any that stay are drawn over the next page. Rejected: `Stop`, which leaves up to 2.6 s of them; fading them out over `Tokens.Short`, the same bug for a shorter time.
- **The effect ends as by `Complete()`, not `Cancel()`.** Reason: for the emitters the two are equal, but a canceled `Assemble` leaves its title at `Opacity` 0, and the page would come back without it.
- **The anchor is judged at the end of the turn, in a job of `Send` priority.** Reason: a control that is reparented detaches and attaches in one turn, a badge is often shown by the change that fires its burst, and code awaiting the effect must not run inside Avalonia's walk over the tree. The job runs before the next layout and render, so nothing is drawn late; `Presence` ends its batches the same way. Rejected: ending inside the event.
- **An effect that ended with its anchor does not resume.** Reason: it has completed, `Then()` has resolved, its scope has dropped it, and a one-shot would play its last half second out of context. Rejected: pausing `Sparkles` while hidden, as `Animate.OnAttached` does with loops, since the effect would never complete on a page that stays hidden and the two kinds of recipe would follow different rules.
- **`Then()` completes normally when the anchor ends the effect.** Reason: it does so after `Cancel` and after the canvas detaches (BRIDGE-PARTICLES-028, -076), so the code after an `await` runs when the user navigates away, as it does for those. Rejected: a canceled task, which would throw `TaskCanceledException` into every `await Recipes.Confetti(submit)`.
- **`ParticleEffect.Then` keeps completing on cancel.** `ThenOrCancel` is the one that tells a cancel from a completion. Reason: `Then` shipped completing on cancel, and "`Then()` completes normally when the anchor ends the effect" depends on it, so code after `await Recipes.Confetti(submit)` must not throw. Rejected: changing `Then` to hang on cancel like the core's, which breaks every `await` on an effect that a page leaving cancels.
- **`Then`'s callback runs on a cancel too.** Reason: it follows `Then`, so the callback and the code after an `await` never disagree about whether the effect ended. Code that has to tell a cancel apart awaits `ThenOrCancel`. Rejected: a callback for completions only, as `Timer.Then`'s is, since there `Then` stays pending on a cancel.
- **`ProjectileHead` has `required` properties, not positional parameters.** Reason: a trail or a blend may follow, and a member added to a positional record changes its constructor and `Deconstruct`, which breaks.
- **An anchor or `Complete()` ending a particle effect completes `ThenOrCancel`, and a canvas leaving cancels it.** The effect records whether it ended as by `Cancel` or as by `Complete` and settles a second task completion source, made on the first call, to match, leaving `Then()` as it was. Reason: BRIDGE-PARTICLES-099 and -057 already name the first two "as by `Complete()`" and BRIDGE-PARTICLES-076 the canvas "as by `Cancel()`", so the wait follows the words the spec uses; an effect with no pending wait allocates nothing more. Rejected: canceling on an anchor's detach, which turns a user navigating away into an exception at an `await` whose code was meant to run then.
- **The reduced form does not follow the anchor's rule.** Reason: it animates the anchor itself, so it is hidden with it, and ending it midway would leave the anchor's opacity between two values. The effect returned with it is already complete.
- **An effect watches its anchor through two events, without polling.** It subscribes to `DetachedFromVisualTree` and `IsEffectivelyVisibleChanged`, which Avalonia raises from the walk it already does, and drops both as it completes. Reason: a burst costs two subscriptions once, and a long-lived anchor holds no finished effect. Rejected: tracking anchors in the overlay, since `into` effects need the same rule.
- **An effect restores the opacity it found.** Undone, it reverts its own writes, then writes back an opacity another animation had left there. Reason: reverting a write uncovers the block's own value, which is not what it showed when a tween before the effect had faded it. Rejected: always writing the old value, which would pin the opacity over the app's own later changes.
- **No XAML emitter surface.** Continuous emission is code plus `Recipes.Sparkles`; a one-off burst is `{presto:Burst}` on a cue. Reason: not recorded. Rejected: an attached `Particles.Emitter` started while attached or hovered.
- **Simulation in the core, drawing in the bridge.** See CORE-PARTICLES.
- **`{presto:Burst}` skips a first watched value.** Reason: a burst marks a moment, and a first value under `DoOnChanged` is the state the view starts in, not a change. A cue never passes a first value, so every raise bursts.
- **Particle text is a formation in `ParticleScene`.** Text sampled into points is drawn by the render-thread scene as one `ParticleFormation` per call. Reason: thousands of points need the render-thread scene, which the Particle field showcase already shows holding thousands of positioned particles. Rejected: one control per point.
- **Formation particles are the scene's own buffer, not core particles.** A `ParticleFormation` keeps its particles in an array of its own, stepped and drawn by the scene beside its systems and counted against the same `MaxLive`. Reason: a core particle is emitted with a lifetime and has no point to return to, and the core does not change for a bridge feature; a separate buffer keeps the spring step allocation-free. Rejected: adding targets to `ParticleSystem`.
- **Formation springs are slightly underdamped and scaled in time by `Duration`.** At the default `Duration` of 400, stiffness 0.0004 /ms² and damping 0.028 /ms (a damping ratio of 0.7, settling in about 400 ms from 150 DIPs); another `Duration` scales stiffness by the square and damping by the ratio, which keeps the damping ratio and the shape of the motion. The 0.04 DIP/ms² repel push is not scaled, and steps are at most 16 ms. Reason: a light overshoot reads as particles landing rather than sliding, and one time knob is what a page needs (the Particle type page has a duration slider); a push of 0.04 moves a particle under the repel point about half the default radius; capped steps keep the explicit integration stable after a slow frame. Rejected: separate stiffness and damping options, which let a caller lose the landing feel.
- **Transitions change how particles are paired or set off, not the spring.** `Nearest` is the least travel; `Sweep` and `Burst` keep nearest pairing and add a left-to-right hold or an outward throw; `Swarm` pairs by a fixed shuffle so particles cross the formation. Reason: nearest pairing already reads well, and the others are variations on one physics model, so spawns, fades, repel and settling behave the same in all four. Rejected: pairing by left-to-right rank for `Sweep`, which moves particles little more than nearest pairing.
- **A capped formation thins its points evenly.** When `MaxLive` leaves fewer particles than points, `AddFormation` and `Retarget` take points by a stride over the whole list. Reason: `GlyphPoints.Sample` orders fill points row by row, so taking the first ones cut off the end of a word's bottom rows (the Particle type page's TYPE lost the bottom of its E); a stride keeps the whole shape, only sparser. Rejected: the page sampling coarser until the word fits, which every caller would have to repeat.
- **Effect durations.** `Disintegrate` and `Assemble` take an optional `duration`, and `Burst` (with `Prebuilt.Particles.Burst`) an optional `distance` before `reduced`. The shipped signatures change, recorded with `*REMOVED*` lines and regenerated compatibility suppressions, as 0.5.0 already did for `Shatter`, `WriteIn` and `MorphGlyphs`. Reason: `hold` and `AddEffect` are new in 0.5.0, and a sequence around an effect needs its length up front instead of one measured by playing it; breaking changes between previews are allowed (ARCHITECTURE decisions). Rejected: overloads, since the repo's precedent before 1.0 is one optional parameter; `distance` appended last, as it first shipped, since what an effect looks like comes first and all three particle recipes end in `reduced, into`.
- **`Disintegrate` keeps its travel distance.** A given `duration` runs the whole dispersal `2 × Tokens.Long / duration` times as fast: the release, the fade, the drift and the turbulence. Reason: `duration` should change pace, not shape. Scaling only the drift, as first planned, keeps too little: a particle's drift is mostly damped away by its spring while it waits to be released, so the turbulence moves it most, and an unscaled turbulence covers a quarter of the distance in half the time.
- **`Assemble` meets its duration through a deadline.** The formation's spring is time-scaled to `duration − FadeTime`, keeping its damping ratio, and at that deadline every particle snaps home and the settle runs, so the closing fade takes the last `FadeTime`; the threshold no longer ends it early. A `duration` at or below `FadeTime` (300 ms) throws `ArgumentOutOfRangeException`. Reason: the threshold settle cannot be time-scaled exactly, since its velocity threshold, token-dependent start offsets and frame stepping all break scaling, so only a deadline makes the length exact. Particles fade in by the deadline when it is under 300 ms, so the closing fade starts from opaque and still takes its full time.
- **`Burst` starts at the edge.** Each spark starts where a ray from the anchor's center leaves its bounds, mapped through `TransformToVisual` to the top level (so a `Viewbox` or render transform counts), aimed outward and given a speed that, slowed by the drag, covers `distance` beyond the edge over the mean lifetime. Each is emitted as its own one-particle system with its own origin, all in the bridge, so the core emitter does not change. Reason: a distance alone still starts at the center, so on a large anchor the sparks spent their flight hidden under it (they never left an anchor wider than about 120 DIPs). Rejected: a ring spawn mode on the core `EmitterParams`, which is additive and could come later.
- **`ParticleShape.Bitmap` takes a `Bitmap`, not an `IImage`.** Reason: the shape draws through the render thread's immediate context, which draws bitmaps; an `IImage` such as a `DrawingImage` would have to be rasterized first, as `FromGeometry` does.
- **`Retarget` pairs greedily by nearest particle.** Each point in order takes the nearest free particle; spawned particles fade in on their point and surplus particles fade out where they head. Reason: simple, and close enough to the optimal assignment for word-to-word moves. Rejected: optimal assignment (Hungarian algorithm), cubic in the particle count.
- **`Disintegrate` and `Assemble` return a `ParticleEffect`.** Reason: their particles are a render-thread simulation that cannot be sought or reversed, like the other particle recipes, and the effect is awaitable and cancelable as theirs is. Rejected: a `Timeline`, which would promise seeking; `AddEffect` plays the effect inside one instead. Their particles tile the letters: one per fill point at a spacing of `FontSize / 24` (at least 2 DIPs) as drawn in the window, as wide as the spacing, so a letter has about the same number of particles at any size. Their reduced form fades the block, since disintegrating is the explosive motion reduced motion opts out of.
- **Particle text is mapped to the top level, not drawn in the block's space.** `Assemble`'s scatter and the drift stay in top-level DIPs. Reason: in a `Viewbox` or under a render transform the particles have to lie on the drawn letters, and a block scaled down to phone size would otherwise spawn many sub-pixel particles. A particle stays a square whose area follows the block's, so it is not rotated or stretched with it. Rejected: an overlay inside the block's own space, since every block shares the window's one scene.
- **`ParticleShape.Glyph` shares a static `SceneText` cache.** `Glyph` accepts only printable ASCII `'!'..'~'` at fixed `GlyphFontSize` in `Typeface.Default`, so one lazily created `SceneText` serves every glyph shape in the process without rebuilding 95 glyph runs per call. Rejected: a per-character `IImmutableGlyphRunReference` array, which still caches the same characters with extra code.
- **`ParticleShape.Dispose()` disposes only bitmaps created by `FromGeometry`.** Callers passing an existing `Bitmap` to `ParticleShape.Bitmap` retain ownership of it, and shared static shapes and the shared glyph cache are never disposed or mutated; `FromGeometry` validates positive finite sizes and disposes its temporary bitmap if rasterizing throws. The rasterized bitmap sits in a holder that the shape's `with` copies share and that the render thread draws through under a lock `Dispose` also takes. Reason: a shape is disposed on the UI thread while the render thread may be drawing it, a disposed shape still named its bitmap, and a copy shared the bitmap without knowing it was gone, so each could hand Skia a disposed bitmap. The lock is uncontended except in that race and is taken once per bitmap particle. Rejected: leaving `FromGeometry` bitmaps undisposable or disposing caller-owned bitmaps; an `Interlocked` swap of the owning field alone, which protects against a double dispose but not against a draw that already read the bitmap.

## Non-goals

- Seeking or reversing emitted particles.
- A reduced form for `Emit` and `Launch`: hand-built emission is the app's own drawing, and the app decides what reduced motion leaves of it.
- A XAML emitter surface; code plus `Recipes.Sparkles` covers continuous emission.
- A fill or color for `FromGeometry`, and colored `Bitmap` particles.

## Open items

- manual — the 1 000 particle cap for Android and iOS is unmeasured. On a trimmed WASM AOT Release publish in Chrome, at 60 frames a second, the Particles page at its 1 000 cap and the Particle type page at 1 000 particles held 60, the slowest frame 17 ms.
- `ParticleScene.AddFormation` takes one color (no per-point color or gradient), and a formation's color cannot change after it is created, so the Particle type page uses a single color rather than a gradient by x and rebuilds the scene on a color change.
