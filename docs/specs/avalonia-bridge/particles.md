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
  - MonacoLabs.Presto.Avalonia/Compositor/ParticleOverlay.cs
  - MonacoLabs.Presto.Avalonia/ParticleEffect.cs
  - MonacoLabs.Presto.Avalonia/TimelineExtensions.cs
  - MonacoLabs.Presto.Avalonia/Prebuilt/Particles.cs
  - MonacoLabs.Presto.Avalonia/RecipesGlyphs.cs
  - MonacoLabs.Presto.Avalonia/BurstExtension.cs
types:
  - ParticleScene
  - ParticleFormation
  - FormationTransition
  - ParticleShape
  - ParticleEffect
  - TimelineExtensions
  - BurstExtension
tests:
  - ParticleSceneTests
  - ParticleFormationTests
  - ParticleRecipeTests
  - TimelineEffectTests
  - BridgeAllocationTests
  - ReferencePagesTests
  - BuilderRecipePagesTests
  - MicroInteractionsPageTests
  - StorefrontPageTests
upstream: []
depends:
  - CORE-PARTICLES
  - BRIDGE-SCENES
  - BRIDGE-RECIPES
  - BRIDGE-TOKENS
  - CORE-REDUCED
  - CORE-CALLBACKS
  - CORE-TIMELINE
  - BRIDGE-GLYPHS
  - BRIDGE-ATTACH
---

# Particle drawing and particle effects

## Purpose

`ParticleScene` is a `CompositorScene` (BRIDGE-SCENES) that steps any number of core `ParticleSystem`s (CORE-PARTICLES, which owns the simulation, emitter parameters and the per-system cap) and draws their particles on the render thread as one of the `ParticleShape`s. It also holds `ParticleFormation`s: particles that each spring towards a point of their own, can be pushed by a repel point and retargeted to new points, so together they draw a shape such as text. The recipes `Recipes.Confetti`, `Sparkles` and `Burst` (BRIDGE-RECIPES owns their facade) emit into one overlay scene per window, and `Recipes.Disintegrate` and `Assemble` blow a text block's letters away as a formation or gather them back; each returns a `ParticleEffect` handle that can be stopped, paused, completed, canceled and awaited. Under reduced motion they spawn nothing. `TimelineExtensions.AddEffect` plays such an effect as part of a `Timeline` (CORE-TIMELINE). Also specifies `Recipes.Confetti`, `Recipes.Sparkles`, `Recipes.Burst`, `Recipes.Disintegrate`, `Recipes.Assemble`, the copies of the first three on `Prebuilt.Particles`, and `{presto:Burst}`, a `CueAction` (BRIDGE-ATTACH) that bursts from the element it sits on.

## Requirements

### Scene

- **BRIDGE-PARTICLES-001** — When attached, a scene shall step every system it holds once per scene frame with the scene engine's `DeltaTime`, and redraw.
  - Tests: `ParticleSceneTests.ABurstDrawsAroundItsOriginAndNothingOnceItFinishes`
- **BRIDGE-PARTICLES-056** — While an attached scene holds no system and no formation, it shall run no timer and invalidate no frame, so its engine sleeps and its canvas requests no render-loop frames (BRIDGE-SCENES-015). It shall go idle after the frame that drops its last system or formation, which still redraws, and adding a system or formation shall wake it, stepping the first frame after the wake with a delta of 0 instead of the idle gap.
  - Tests: `ParticleSceneTests.EmptyParticleSceneStopsRequestingRenderFrames`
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

### Drawing

- **BRIDGE-PARTICLES-009** (inherited) — The scene shall draw each particle as its system's `EmitterParams.Shape` when that is a `ParticleShape`, and as `Circle` otherwise.
  - Tests: `ParticleSceneTests.EveryShapeDraws`
- **BRIDGE-PARTICLES-010** (inherited) — A particle's size shall be the width of a `Rect`, `RoundedRect`, `Bitmap` or `FromGeometry` shape, the diameter of a `Circle`, the thickness of a `Streak` and the font size of a `Glyph`, centered on the particle.
  - Tests: `ParticleSceneTests.EveryShapeDraws`
- **BRIDGE-PARTICLES-011** — Every shape except `Streak` shall rotate by the particle's `Rotation` in degrees; while the emitter's `Flutter` is not zero, it shall also scale horizontally by `cos(FlutterPhase)`.
  - Tests: `ParticleSceneTests.ShapesTurnByTheParticlesRotationAndFlutterNarrowsThemByTheCosineOfItsPhase`
- **BRIDGE-PARTICLES-012** (inherited) — A `Streak` shall point along the particle's velocity and trail behind it by its travel over 24 ms, never shorter than its size, with rounded ends.
  - Tests: `ParticleSceneTests.EveryShapeDraws`
- **BRIDGE-PARTICLES-013** — A particle shall draw in its color at its opacity; when the emitter has both `ColorMix` and `EndColor`, its color shall be quantized to 4 bits per channel.
  - Tests: `ParticleSceneTests.AColorMixedTowardsAnEndColorIsQuantizedToFourBitsPerChannel`
- **BRIDGE-PARTICLES-014** — A `Bitmap` shape shall draw the image at the particle's size, keeping its aspect ratio, at the particle's opacity and ignoring its color.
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

### Window overlay

- **BRIDGE-PARTICLES-017** — The particle recipes shall emit into one overlay scene per top level, created on first use in the window's `OverlayLayer`, sized to the top level and following its size, with coordinates equal to top-level coordinates.
  - Tests: `ParticleRecipeTests.ConfettiLaunchesFromTheAnchorsCenterInTopLevelCoordinates`, `ParticleRecipeTests.OneOverlayIsSharedPerWindowAndRemovedOnceIdle`, `ParticleFormationTests.DisintegratesParticlesStartOnTheLettersOfAScaledBlock`
- **BRIDGE-PARTICLES-018** — The overlay shall not take input (`IsHitTestVisible` false).
  - Tests: `ParticleRecipeTests.OneOverlayIsSharedPerWindowAndRemovedOnceIdle`
- **BRIDGE-PARTICLES-019** — When the overlay's last running system finishes, the overlay shall be removed one second later, unless another effect starts in that window first.
  - Tests: `ParticleRecipeTests.OneOverlayIsSharedPerWindowAndRemovedOnceIdle`
- **BRIDGE-PARTICLES-020** — When `ReducedMotion` is clear (the reduced check runs first, BRIDGE-RECIPES-MEDIA-010) and the anchor is not in a top level with an overlay layer, `Confetti`, `Sparkles` and `Burst` shall emit nothing, play nothing on the anchor, and return an effect that is already complete.
  - Tests: `ParticleRecipeTests.AnAnchorOutsideAWindowEmitsAndPlaysNothing`

### Recipes

- **BRIDGE-PARTICLES-021** — `Confetti` shall launch from the anchor's center, in top-level coordinates, two systems: `count − count / 4` fluttering, spinning rects and `count / 4` streaks, in `colors` or a six-color accent palette, aimed up with gravity.
  - Tests: `ParticleRecipeTests.ConfettiLaunchesFromTheAnchorsCenterInTopLevelCoordinates`
- **BRIDGE-PARTICLES-022** — When `from` is given, `Confetti` shall launch along the middle of that window edge, spread over its length and aimed into the window.
  - Tests: `ParticleRecipeTests.ConfettiFromAnEdgeLaunchesAlongItAndIntoTheWindow`
- **BRIDGE-PARTICLES-023** — `Sparkles` shall emit `rate` small fading circles a second (default gold) over the anchor's bounds until the effect is stopped.
  - Tests: `ParticleRecipeTests.SparklesRunUntilStopped`
- **BRIDGE-PARTICLES-024** — `Burst` shall emit `count` circles at once in a ring that slows and fades, in `color` or the first accent, each from the point where a ray from the anchor's center at an angle of `360° × i / count` leaves its bounds, mapped through the anchor's transform to the top level, aimed outward from the mapped center (within `180° / count` either way), and travelling about `distance` (default 58) top-level DIPs beyond that point over the mean lifetime.
  - Tests: `ParticleRecipeTests.OneOverlayIsSharedPerWindowAndRemovedOnceIdle`, `ParticleRecipeTests.BurstSparksStartOnTheEdgeOfAScaledAnchorAndTravelTheDistanceBeyondIt`
- **BRIDGE-PARTICLES-025** — While `PrestoDefaults.ReducedMotion` is set when a recipe is called, it shall spawn nothing, create no overlay, play `reduced` (default `Recipes.Pulse()`) on the anchor and return an effect that is already complete.
  - Tests: `ParticleRecipeTests.UnderReducedMotionNothingSpawnsAndTheReducedFormPlays`, `BuilderRecipePagesTests.SubmitFlowThrowsConfettiOnSuccessUnlessMotionIsReduced`, `MicroInteractionsPageTests.LikingBurstsParticlesUnlessMotionIsReducedWhenTheHeartFadesIn`
- **BRIDGE-PARTICLES-052** — `{presto:Burst}` shall provide a `CueAction` that, for a value that is not first, calls `Recipes.Burst` on its target with `Count` (default 24), `Color`, `Distance` and `Reduced`, does nothing for a first value, and throws `InvalidOperationException` for a target that is not a `Control`.
  - Tests: `ParticleRecipeTests.BurstOnACueEmitsFromItsTarget`, `ParticleRecipeTests.BurstOnACuePassesItsDistance`, `ParticleRecipeTests.BurstSkipsAFirstValueAndThrowsOffAControl`

### ParticleEffect

- **BRIDGE-PARTICLES-026** — `Then()` shall complete on the UI thread once the last of the effect's systems has finished and been dropped.
  - Tests: `ParticleRecipeTests.OneOverlayIsSharedPerWindowAndRemovedOnceIdle`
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
- **BRIDGE-PARTICLES-032** — The effect shall be awaitable, completing as `Then()` does.
  - Tests: `ParticleRecipeTests.AwaitingTheEffectCompletesAsThenDoes`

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
  - Tests: `TimelineEffectTests.PlayingPastThePositionStartsTheEffect`, `TimelineEffectTests.ATimelinePausedByACallbackAtThePositionStartsTheEffectOnResume`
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
- An overlay exists for a window exactly while some effect in it is running or within the idle second after the last one finished.

## Edge cases

- `Add`, `AddFormation`, `Live` and every member of a `ParticleFormation` belong to the render thread: call them from a scene callback or `CompositorCanvas.Invoke`; reading them from the UI thread races.
- `Retarget` finds each point's particle through a grid of cells about two particles wide, searched outward from the point, so retargeting thousands of particles costs a few milliseconds on the render thread once; points far from every remaining particle search more cells.
- A character with no outline, such as an emoji, spawns no particles in `Disintegrate` or `Assemble`; it disappears with the block and comes back with it.
- `Disintegrate` and `Assemble` read the block's transform as they start, so a block scrolled, moved or resized while the effect runs leaves its particles behind.
- Canceling a `Disintegrate` or `Assemble` effect removes its particles but leaves the block's `Opacity` where it stands, which is 0 until `Assemble`'s closing fade starts; `Complete()` leaves it at the effect's end state.
- A timeline joined to another with `Timeline.Sync` is moved by a seek every frame, so an effect in it never plays: it shows its end state once past its position and is undone before it (`TimelineEffectTests.InATimelineSyncedIntoAnotherTheEffectShowsItsEndState`). Add the effect to the outer timeline to see it play. A `Scrub` does the same.
- A seek to exactly the position leaves the effect to come, so playing on from a label starts it; a seek to the timeline's end shows the end state of an effect placed there.
- An iteration that plays backwards, and a timeline played in reverse, show an effect's end state down to its position.
- An effect at the very end of a looping timeline is seen only in the last iteration, unless the timeline has a `LoopDelay`.
- `Sparkles` never end by themselves, so a timeline that plays past them leaves them running: keep the effect from the factory and `Stop` it, or complete the timeline.
- The timeline's tweens of the same block's `Opacity` compose with each other, not with the effect: one after it needs an explicit from value, and a seek back from it into the gap before it shows what the tween before the effect left.
- Two effects that overlap on one block still follow BRIDGE-PARTICLES-047, in a timeline too.
- Under reduced motion the `reduced` builder plays even when the anchor is outside a window; outside reduced motion such an anchor plays nothing.
- The overlay's offset from the top level is measured once, when it is created.
- `Burst` with a `count` of 0 or less emits nothing, creates no overlay and returns an effect that is already complete (under reduced motion it still plays `reduced`).
- `Glyph` particles are about two orders of magnitude slower to draw than the other shapes; keep them to a few dozen live particles.

## Threading and lifetime

- Recipes and `ParticleEffect` methods run on the UI thread; stepping and drawing run on the render thread on the scene's own engine (see BRIDGE-SCENES). Completion callbacks and `Then()` resolve on the UI thread.
- A timeline holds the effect it plays and reaches it through hooks on its child and itself (CORE-TIMELINE-050, -051); it stays in its scope after it ends, so reverting the scope still undoes the effect.
- Each overlay is held per `TopLevel` in a weak table; its idle timer runs on `Presto.Engine`.

## Reduced motion

- The recipes spawn nothing and play their `reduced` builder on the anchor (BRIDGE-PARTICLES-025); `Disintegrate` and `Assemble` fade the block out or in (BRIDGE-PARTICLES-045). The effect keeps that animation, so a timeline can pause, complete and undo it (BRIDGE-PARTICLES-068). A hand-built `ParticleScene` is the app's own drawing and is not affected by `ReducedMotion` or `ReduceAll`, as plain timers are not (Reduced motion emits nothing; hand-built scenes are exempt).

## Allocation

- Drawing a scene of 500 live particles allocates nothing per frame once the brush cache is warm; stepping them allocates nothing (CORE-PARTICLES).
  - Pinned by `BridgeAllocationTests.AParticleSceneOf500DrawsWithoutAllocating`.
- Stepping and drawing a formation of 500 particles pushed by a repel point allocates nothing per frame; `AddFormation` and `Retarget` allocate their buffers once.
  - Pinned by `BridgeAllocationTests.AFormationOf500StepsAndDrawsWithoutAllocating`.

## Provenance

- No upstream counterpart. The planned API listed `ParticleShape.Bitmap(IImage)`; the code takes a `Bitmap`.

## Decisions

- **Particles are drawn on the render thread from a limited shape set.** `ParticleScene` is a public sealed `CompositorScene` holding any number of systems, stepped by a `Timer` on the scene engine with `Engine.DeltaTime`; the shapes are `Rect`, `RoundedRect`, `Circle`, `Streak`, `Glyph` and `Bitmap`, an arbitrary path is rasterized once on the UI thread (`FromGeometry`) and drawn as a bitmap, and rotation and flutter go through `PushPreTransform`. Reason: `ImmediateDrawingContext` has rectangles, ellipses, lines, glyph runs and bitmaps but no geometry, and `PushPreTransform` returns a struct, so it allocates nothing.
- **An empty scene pauses its step timer.** The timer is created paused unless the scene already holds work, paused at the end of the step that empties the scene and resumed by `Add` and `AddFormation`. Reason: with no running timer the scene engine stops its render-thread frame source (BRIDGE-SCENES-015), which removes both the per-frame tick and the redraw; the shared recipe overlay is empty for its idle second, and a hand-built scene for most of its life. The engine's `DeltaTime` after a sleep spans the sleep, so the first step after a wake uses 0 and a burst starts at its origin. A scene holding only paused systems keeps ticking, since it still has to draw them. Rejected: keeping the infinite timer and skipping `Invalidate`, which still wakes the compositor every vsync.
- **Color-over-life is quantized to keep the brush cache.** Palette colors are drawn as-is; a color-over-life curve is quantized to 4 bits per channel. Reason: `CompositorScene.Brush` keys on the exact color and quantizes only opacity, so quantizing lets brushes be reused.
- **One-call helpers share one overlay canvas per top level.** `Confetti`, `Sparkles` and `Burst` measure the anchor on the UI thread and post an emitter to one hit-test-invisible `CompositorCanvas` per `TopLevel` in its `OverlayLayer`, as exit ghosts are, created on first use and removed after a second with no live particle; each returns a `ParticleEffect` handle. Reason: not recorded.
- **Particle caps drop over-cap spawns.** `ParticleScene.MaxLive` defaults to 4 000 on desktop and 1 000 on Browser, Android and iOS (`EmitterParams.MaxParticles`, 500, bounds one system); spawns over a cap are dropped, not queued. Reason: starting points from the field sample's measurements (60 fps to about 7 500 drifting particles on the dev machine, lower on Browser), with desktop's 4 000 confirmed by measurement on the Particles page.
- **Reduced motion emits nothing; hand-built scenes are exempt.** Under `ReducedMotion` the recipes spawn nothing, resolve `Then()` at once and play an optional `reduced` builder on the anchor (default `Recipes.Pulse()`); `ReduceAll` does not affect a hand-built `ParticleScene`. Reason: a hand-built scene is the app's own drawing, exempt as `Presto.Set` and plain timers are.
- **Particles are not seekable; pause is per effect.** A particle simulation cannot be sought or reversed; `ParticleEffect` pauses and resumes through an internal flag on each of its systems, and a seeded burst can be replayed from the start. Reason: a simulation stepped by `dt` has no seekable timeline, and per-system pause keeps other effects in the same shared overlay running. Earlier, pause went through the effect's timer; replaced because one timer steps the whole overlay.
- **Particles are played by a timeline, never sought by one.** `AddEffect` starts, pauses, completes and undoes an effect with its timeline (hooks: CORE-TIMELINE-050, -051), and a seek past its position shows its end state. Reason: the simulation steps by elapsed time and has no state for a given moment, and showing the end state keeps the sequence around the effect right. Rejected: re-simulating from the start on every seek, which costs a full run per scrubbed frame.
- **`AddEffect` takes a factory.** Reason: an effect starts when it is created, so the timeline has to create it, and again after a seek back or a loop. Rejected: taking a `ParticleEffect`, which would already be playing and could play only once.
- **An effect takes no room on the timeline unless a duration is given.** Reason: an emitter, or an `Assemble` given no duration, ends when its particles die or its springs settle, which is not known up front; `duration` reserves room for what should follow it, and passing the same length to `Disintegrate` or `Assemble` makes the effect fill it. So that an effect added last is not cut off as it starts, a timeline that plays to its end lets it finish, and only `Complete()` ends it.
- **`Complete` on an emitter equals `Cancel`.** Reason: the end state of confetti is no confetti.
- **A reduced effect keeps the animation that plays in its place.** `Then()` still completes at once, but `Pause`, `Resume` and `Complete`, and the timeline, reach it. Reason: a skip is one `Complete()` in both motion modes. `Cancel` and `Revert` still leave it alone, since code that awaits an effect and then cancels it would stop the fade midway. Rejected: completing `Then()` with the fade, which changes what awaiting code sees under reduced motion.
- **An effect nothing can resume is completed, not frozen.** Canceling the timeline, or its targets leaving the tree, completes the effect. Reason: frozen particles would stay over the window, whatever it shows by then, and canceling an `Assemble` would leave its block invisible.
- **An effect restores the opacity it found.** Undone, it reverts its own writes, then writes back an opacity another animation had left there. Reason: reverting a write uncovers the block's own value, which is not what it showed when a tween before the effect had faded it. Rejected: always writing the old value, which would pin the opacity over the app's own later changes.
- **No XAML emitter surface.** Continuous emission is code plus `Recipes.Sparkles`; a one-off burst is `{presto:Burst}` on a cue. Reason: not recorded. Rejected: an attached `Particles.Emitter` started while attached or hovered.
- **Simulation in the core, drawing in the bridge.** See CORE-PARTICLES.
- **`{presto:Burst}` skips a first watched value.** Reason: a burst marks a moment, and a first value under `DoOnChanged` is the state the view starts in, not a change. A cue never passes a first value, so every raise bursts.
- **Particle text is a formation in `ParticleScene`.** Text sampled into points is drawn by the render-thread scene as one `ParticleFormation` per call. Reason: thousands of points need the render-thread scene, which the Particle field showcase already shows holding thousands of positioned particles. Rejected: one control per point.
- **Formation particles are the scene's own buffer, not core particles.** A `ParticleFormation` keeps its particles in an array of its own, stepped and drawn by the scene beside its systems and counted against the same `MaxLive`. Reason: a core particle is emitted with a lifetime and has no point to return to, and the core does not change for a bridge feature; a separate buffer keeps the spring step allocation-free. Rejected: adding targets to `ParticleSystem`.
- **Formation springs are slightly underdamped and scaled in time by `Duration`.** At the default `Duration` of 400, stiffness 0.0004 /ms² and damping 0.028 /ms (a damping ratio of 0.7, settling in about 400 ms from 150 DIPs); another `Duration` scales stiffness by the square and damping by the ratio, which keeps the damping ratio and the shape of the motion. The 0.04 DIP/ms² repel push is not scaled, and steps are at most 16 ms. Reason: a light overshoot reads as particles landing rather than sliding, and one time knob is what a page needs (the Particle type page has a duration slider); a push of 0.04 moves a particle under the repel point about half the default radius; capped steps keep the explicit integration stable after a slow frame. Rejected: separate stiffness and damping options, which let a caller lose the landing feel.
- **Transitions change how particles are paired or set off, not the spring.** `Nearest` is the least travel; `Sweep` and `Burst` keep nearest pairing and add a left-to-right hold or an outward throw; `Swarm` pairs by a fixed shuffle so particles cross the formation. Reason: nearest pairing already reads well, and the others are variations on one physics model, so spawns, fades, repel and settling behave the same in all four. Rejected: pairing by left-to-right rank for `Sweep`, which moves particles little more than nearest pairing.
- **A capped formation thins its points evenly.** When `MaxLive` leaves fewer particles than points, `AddFormation` and `Retarget` take points by a stride over the whole list. Reason: `GlyphPoints.Sample` orders fill points row by row, so taking the first ones cut off the end of a word's bottom rows (the Particle type page's TYPE lost the bottom of its E); a stride keeps the whole shape, only sparser. Rejected: the page sampling coarser until the word fits, which every caller would have to repeat.
- **Effect durations.** `Disintegrate` and `Assemble` take an optional `duration`, and `Burst` (with `Prebuilt.Particles.Burst`) an optional `distance` appended last, so positional calls still compile. The shipped signatures change, recorded with `*REMOVED*` lines and regenerated compatibility suppressions, as 0.5.0 already did for `Shatter`, `WriteIn` and `MorphGlyphs`. Reason: `hold` and `AddEffect` are new in 0.5.0, and a sequence around an effect needs its length up front instead of one measured by playing it; breaking changes between previews are allowed (ARCHITECTURE decisions). Rejected: overloads, since RS0026 is suppressed but the repo's precedent is one optional parameter.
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
- A XAML emitter surface; code plus `Recipes.Sparkles` covers continuous emission.
- A fill or color for `FromGeometry`, and colored `Bitmap` particles.

## Open items

- manual — the 1 000 particle cap for Android and iOS is unmeasured. On a trimmed WASM AOT Release publish in Chrome, at 60 frames a second, the Particles page at its 1 000 cap and the Particle type page at 1 000 particles held 60, the slowest frame 17 ms.
- `ParticleScene.AddFormation` takes one color (no per-point color or gradient), and a formation's color cannot change after it is created, so the Particle type page uses a single color rather than a gradient by x and rebuilds the scene on a color change.
