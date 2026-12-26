---
id: BRIDGE-RECIPES-MEDIA
title: Media recipes (draws, particles, sprites, tints)
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto.Prebuilt
sources:
  - MonacoLabs.Presto.Avalonia/Prebuilt/Draws.cs
  - MonacoLabs.Presto.Avalonia/Prebuilt/Particles.cs
  - MonacoLabs.Presto.Avalonia/Prebuilt/Sprites.cs
  - MonacoLabs.Presto.Avalonia/Prebuilt/Tints.cs
types:
  - Draws
  - Particles
  - Sprites
  - Tints
tests:
  - DrawRecipeTests
  - MorphIconTests
  - ParticleRecipeTests
  - RecipeTests
  - RecipeMarkupTests
  - BuilderRecipePagesTests
upstream: []
depends:
  - BRIDGE-RECIPES
  - BRIDGE-TOKENS
  - CORE-REDUCED
  - CORE-KEYFRAMES
  - CORE-COLORS
  - BRIDGE-SHAPES
  - BRIDGE-PARTICLES
  - BRIDGE-FRAMES
  - BRIDGE-THREAD
---

# Media recipes (draws, particles, sprites, tints)

## Purpose

The recipe families that drive a medium rather than a transform: stroke drawing on shapes, particle bursts in a window overlay or a canvas of the app's own, frame-by-frame playback of sprite sheets and image sequences, and color changes along a perceptual mix. They follow BRIDGE-RECIPES' shared rules (new builder per call, tokens read at call time, `stagger`), and each is forwarded from `Recipes` under the same name.

## Requirements

### Draws

- **BRIDGE-RECIPES-MEDIA-001** — `DrawIn` shall animate a shape's `Draw` property from `"0 0"` to `"0 1"`, so the stroke is drawn from its start to its end, over `Tokens.Medium` with `Tokens.Ease`.
  - Tests: `DrawRecipeTests.DrawInEndsDrawnAndDrawOutErased`
- **BRIDGE-RECIPES-MEDIA-002** — `DrawOut` shall animate `Draw` to `"1 1"`, erasing the stroke from its start.
  - Tests: `DrawRecipeTests.DrawInEndsDrawnAndDrawOutErased`
- **BRIDGE-RECIPES-MEDIA-003** — While `ReducedMotion` is set, `DrawIn` shall land on `"0 1"` and `DrawOut` on `"1 1"` with zero duration.
  - Tests: `DrawRecipeTests.DrawInEndsDrawnAndDrawOutErased`
- **BRIDGE-RECIPES-MEDIA-004** (inherited) — Each read of `Draws.Check` and `Draws.Cross` shall return a new geometry within a 20 × 20 box.
  - Tests: `DrawRecipeTests.TheMarksAreFreshGeometriesInATwentyUnitBox`
- **BRIDGE-RECIPES-MEDIA-024** — Each read of `Draws.FilledCheck` and `Draws.FilledCross` shall return a new geometry that draws, filled, what `Check` and `Cross` draw with a round pen 2.4 thick.
  - Tests: `MorphIconTests.TheFilledMarksDrawWhatTheStrokedOnesDo`

### Particles

- **BRIDGE-RECIPES-MEDIA-005** — A particle recipe shall emit into one shared overlay per window, laid over the anchor in top-level coordinates, or into the `CompositorCanvas` given as `into` or together with a `Rect`, in canvas coordinates (BRIDGE-PARTICLES-017), and return the `ParticleEffect` for its emitters.
  - Tests: `ParticleRecipeTests.ConfettiLaunchesFromTheAnchorsCenterInTopLevelCoordinates`, `ParticleRecipeTests.OneOverlayIsSharedPerWindowAndRemovedOnceIdle`, `ParticleRecipeTests.AnAnchorInAZoomedAndPannedBoardEmitsIntoItsCanvasInCanvasCoordinates`
- **BRIDGE-RECIPES-MEDIA-006** — `Confetti` shall launch two systems from the center of the anchor, or of the `Rect` given instead: three quarters of `count` as spinning, fluttering rectangles and one quarter as streaks, in `colors` (default a six-color accent palette), aimed upward with a 35° spread, falling under gravity over 1.8–2.6 s.
  - Tests: `ParticleRecipeTests.ConfettiLaunchesFromTheAnchorsCenterInTopLevelCoordinates`
- **BRIDGE-RECIPES-MEDIA-007** — When `from` is given, `Confetti` shall launch from the middle of that edge of the window, or of the canvas it emits into, spread along its whole length, aimed inward, with a 20° spread.
  - Tests: `ParticleRecipeTests.ConfettiFromAnEdgeLaunchesAlongItAndIntoTheWindow`, `ParticleRecipeTests.ConfettiFromAnEdgeInACanvasUsesTheCanvassEdges`
- **BRIDGE-RECIPES-MEDIA-008** — `Sparkles` shall emit `rate` small circles a second in `color` (default gold) over the bounds of the anchor, or the `Rect` given instead, each living `Medium` to `Long` and fading, until the effect is stopped.
  - Tests: `ParticleRecipeTests.SparklesRunUntilStopped`, `ParticleRecipeTests.SparklesOverAnAreaCoverItUntilStopped`
- **BRIDGE-RECIPES-MEDIA-009** — `Burst` shall emit `count` circles in `color` (default the first accent) from the edge of the anchor, or of the `Rect` given instead, aimed outward in a full ring, that slow and fade over `Medium` to `Long` and travel about `distance` (default 58 DIPs) beyond the edge (BRIDGE-PARTICLES-024).
  - Tests: `ParticleRecipeTests.OneOverlayIsSharedPerWindowAndRemovedOnceIdle`, `ParticleRecipeTests.BurstSparksStartOnTheEdgeOfAScaledAnchorAndTravelTheDistanceBeyondIt`, `ParticleRecipeTests.BurstFromAPointLaunchesARingFromIt`, `ParticleRecipeTests.BurstFromAnAreaStartsOnItsEdge`
- **BRIDGE-RECIPES-MEDIA-010** — While `ReducedMotion` is set, a particle recipe shall emit nothing, play `reduced` (default `Recipes.Pulse()`, itself reduced to a blink) on the anchor, or nothing when given a `Rect`, and return an effect that is already complete; this check runs before the window check, so it holds for an anchor outside a window too; a running `Sparkles` stops once the flag is set (BRIDGE-PARTICLES).
  - Tests: `ParticleRecipeTests.UnderReducedMotionNothingSpawnsAndTheReducedFormPlays`, `ParticleRecipeTests.UnderReducedMotionAnAreaEmitsNothingAndAnAnchorPlaysItsReducedForm`, `ParticleRecipeTests.RunningSparklesStopOnceReducedMotionIsSetAndPlayNothing`, `BuilderRecipePagesTests.SubmitFlowThrowsConfettiOnSuccessUnlessMotionIsReduced`
- **BRIDGE-RECIPES-MEDIA-011** — When `ReducedMotion` is clear and the anchor is not in a window, or with `into` not in the canvas's window, a particle recipe shall emit nothing, play nothing on the anchor, and return an effect that is already complete.
  - Tests: `ParticleRecipeTests.AnAnchorOutsideAWindowEmitsAndPlaysNothing`, `ParticleRecipeTests.AnAnchorInAnotherWindowThanTheCanvasEmitsNothing`
- **BRIDGE-RECIPES-MEDIA-012** — Canceling a particle effect shall clear its particles and complete it at once.
  - Tests: `ParticleRecipeTests.CancelClearsAndCompletesAtOnce`

### Sprites

- **BRIDGE-RECIPES-MEDIA-013** — `PlayFrames` shall tween `Frame` linearly from 0 to each target's frame count over `frameCount × 1000 / fps` ms, reading the count per target (`SpriteSheet.EffectiveFrameCount`, `ImageSequence.FrameCount`, 1 for any other target).
  - Tests: `RecipeTests.PlayFramesPlaysAnImageSequencesFrames`, `RecipeMarkupTests.PlayFramesReadsEachSheetsFrameCount`
- **BRIDGE-RECIPES-MEDIA-014** — `PlayFrames` shall loop when `loop` (default true), play reversed when `reverse`, and set `delay` only when given; it takes no tokens and no `stagger`.
  - Tests: `RecipeMarkupTests.PlayFramesReadsEachSheetsFrameCount`
- **BRIDGE-RECIPES-MEDIA-015** — While `ReducedMotion` is set, `PlayFrames` shall drop the loop and the reverse and set `Frame` to 0 with zero duration.
  - Tests: `RecipeTests.ReducedPlayFramesHoldsFrameZero`

### Tints

- **BRIDGE-RECIPES-MEDIA-016** — `Recolor` shall animate `property` (`Background` when null) from each element's current color, read when the animation is built, to `to`, along the `PrestoColor.Mix` path in `space ?? Tokens.ColorSpace` with `hue ?? Tokens.Hue`, expanded by `TweenKeyframesBuilder.Color` over `Medium` with `Ease`, ending exactly on `to`.
  - Tests: `RecipeTests.RecolorFollowsTheTokensSpaceFromTheCurrentBackgroundAndEndsExactly`, `RecipeTests.RecolorAnimatesBackgroundWithoutAPropertyAndAnExplicitKeyOtherwise`
- **BRIDGE-RECIPES-MEDIA-017** — When resolving the start color, `Recolor` shall read it as `TweenKeyframesBuilder.Color` without `from` reads it (CORE-KEYFRAMES): a solid brush's color with its alpha multiplied by the brush opacity, a `Color` property's value, and transparent for anything else.
  - Tests: `RecipeTests.RecolorStartsEachElementFromItsOwnColorAndStaggers`
- **BRIDGE-RECIPES-MEDIA-018** — `Recolor` shall carry itself as its reduced form, so it is the same while `ReducedMotion` is set and `ReduceAll` leaves it alone, since a color change is not motion.
  - Tests: `RecipeTests.RecolorIsTheSameUnderReducedMotionAndFromXaml`, `RecipeTests.RecolorIsLeftAloneByReduceAll`
- **BRIDGE-RECIPES-MEDIA-023** — When `property` is a brush property other than `OpacityMask`, `Recolor` shall pass `CanAnimateOnCompositor`, so it runs on the compositor through `AnimateOnCompositor` or `PreferCompositor` (BRIDGE-THREAD), ending exactly on `to`.
  - Tests: `RecipeTests.RecolorOfABrushPropertyRunsOnTheCompositorEndingExactlyOnTo`

### Defaults

- **BRIDGE-RECIPES-MEDIA-019** — When `count` is not given, `Confetti` shall launch 120 pieces.
  - Tests: `ParticleRecipeTests.TheRecipesDefaultToOneHundredTwentyConfettiThirtySparklesASecondAndTwentyFourBurstCircles`
- **BRIDGE-RECIPES-MEDIA-020** — When `rate` is not given, `Sparkles` shall emit 30 circles a second.
  - Tests: `ParticleRecipeTests.TheRecipesDefaultToOneHundredTwentyConfettiThirtySparklesASecondAndTwentyFourBurstCircles`
- **BRIDGE-RECIPES-MEDIA-021** — When `count` is not given, `Burst` shall emit 24 circles.
  - Tests: `ParticleRecipeTests.TheRecipesDefaultToOneHundredTwentyConfettiThirtySparklesASecondAndTwentyFourBurstCircles`
- **BRIDGE-RECIPES-MEDIA-022** — When `fps` is not given, `PlayFrames` shall play 24 frames a second.
  - Tests: `RecipeTests.PlayFramesDelaysOnlyWhenGivenADelayAndDefaultsToTwentyFourFramesASecond`

## Invariants

- Every draw, sprite and tint call returns a new builder; every particle call returns a new effect (or the shared completed one).
- Only a tint of a brush property can run on the compositor (BRIDGE-RECIPES-MEDIA-023): draws and frames are UI-thread properties, and particles draw on their own render-thread scene.

## Edge cases

- `Recolor` on a gradient or null brush starts from transparent.
- As a `Motion` state, a recolor follows its path into the state from wherever the property stands, and the return to rest is a straight tween to the base value (BRIDGE-MOTION-012).
- `PlayFrames` on a target that is neither sprite control plays one frame.
- `Confetti(count: 3)` launches 3 rectangles and no streaks (`count / 4` is 0).

## Threading and lifetime

- UI thread. The particle overlay is held per `TopLevel` in a weak table and removed by an idle timer after its last system ends (BRIDGE-PARTICLES).

## Reduced motion

- Draws land at once; particles emit nothing and play `reduced` on the anchor, if there is one; sprites hold frame 0 (deliberately unlike Lottie's end frame; see Reduced playback holds frame 0); tints are unchanged, and `ReduceAll` leaves them alone.

## Allocation

- Not on the tick path for the builders. `PlayFrames`' duration and end are function values evaluated once per target. Particle emission cost is BRIDGE-PARTICLES'.

## Provenance

- No upstream counterpart.

## Decisions

- **Filled marks are separate geometries.** Reason: an open stroke filled draws as a solid wedge, so a filled icon needs the mark's outline. Rejected: widening an open geometry automatically in `MorphIcon`, since icon data often leaves out the closing `Z` and would be widened by mistake.
- **`ColorSpace` and `Hue` are trailing optional parameters.** See BRIDGE-TOKENS.
- **`Recolor` takes a nullable key, null meaning `Background`.** Its `property` is a `PropertyKey?` defaulting to null, and `RecolorExtension` keeps its string `Property`, which converts. Reason: a struct parameter cannot default to a string constant, and a key parameter takes `PrestoKeys.Of(...)` as well as a name.
- **`Recolor` carries itself as its reduced form.** Reason: a recolor is the same under reduced motion because a color change is not motion, and without a reduced form `ReduceAll` snaps it, which made Tempo restate its accents. Rejected: leaving `ReduceAll` to snap recolors; an app that wants recolors snapped sets `Duration(0)` in its own reduced form.
- **`Play` and `PlayFrames` are thin wrappers.** See BRIDGE-FRAMES.
- **Reduced playback holds frame 0.** See BRIDGE-FRAMES.

## Non-goals

- Glyph or bitmap particle recipes; arbitrary marks beyond `Check` and `Cross`.

## Open items

None.