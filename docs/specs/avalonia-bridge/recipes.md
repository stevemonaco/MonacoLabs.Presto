---
id: BRIDGE-RECIPES
title: Recipes
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto
  - MonacoLabs.Presto.Prebuilt
sources:
  - MonacoLabs.Presto.Avalonia/Recipes.cs
  - MonacoLabs.Presto.Avalonia/Recipes.Glyphs.cs
  - MonacoLabs.Presto.Avalonia/ReleaseExtensions.cs
  - MonacoLabs.Presto.Avalonia/Snapshots.cs
  - MonacoLabs.Presto.Avalonia/Prebuilt/Attention.cs
  - MonacoLabs.Presto.Avalonia/Prebuilt/Entrances.cs
  - MonacoLabs.Presto.Avalonia/Prebuilt/Exits.cs
  - MonacoLabs.Presto.Avalonia/Prebuilt/FoldOffset.cs
  - MonacoLabs.Presto.Avalonia/Prebuilt/Interactions.cs
  - MonacoLabs.Presto.Avalonia/Prebuilt/Layouts.cs
  - MonacoLabs.Presto.Avalonia/Prebuilt/Loading.cs
  - MonacoLabs.Presto.Avalonia/Prebuilt/Loops.cs
  - MonacoLabs.Presto.Avalonia/Prebuilt/Pages.cs
  - MonacoLabs.Presto.Avalonia/Prebuilt/Popovers.cs
  - MonacoLabs.Presto.Avalonia/Prebuilt/Reveals.cs
  - MonacoLabs.Presto.Avalonia/Prebuilt/SheenGradient.cs
  - MonacoLabs.Presto.Avalonia/Prebuilt/TextReveals.cs
  - MonacoLabs.Presto.Avalonia/Edge.cs
  - MonacoLabs.Presto.Avalonia/FadeDirection.cs
  - MonacoLabs.Presto.Avalonia/ReducedMorph.cs
  - MonacoLabs.Presto.Avalonia/MorphGlyphsExtension.cs
  - MonacoLabs.Presto.Avalonia/MorphIconExtension.cs
  - MonacoLabs.Presto.Avalonia/Shapes/IconMorph.cs
  - MonacoLabs.Presto.Avalonia/DigitRoll.cs
  - MonacoLabs.Presto.Avalonia/DigitColumn.cs
types:
  - Recipes
  - Attention
  - Entrances
  - Exits
  - Interactions
  - Layouts
  - Loading
  - Loops
  - Pages
  - Popovers
  - Reveals
  - TextReveals
  - Edge
  - FadeDirection
  - ReducedMorph
  - MorphGlyphsExtension
  - MorphIconExtension
  - DigitRoll
  - DigitColumn
tests:
  - RecipeTests
  - FoldRecipeTests
  - PageTransitionTests
  - PageBloomTests
  - PopoverRecipeTests
  - TextRevealTests
  - GlyphRevealTests
  - PresenceTextExitTests
  - RollDigitsTests
  - DigitRollTests
  - MorphIconTests
  - MorphTextTests
  - GlyphRecipeTests
  - ShatterTests
  - RecipeMarkupTests
  - ParallaxTests
  - PopoverFlyoutTests
  - RevealTests
  - BuilderRecipePagesTests
  - TypeLabPageTests
  - ConnectedTests
upstream: []
depends:
  - BRIDGE-TOKENS
  - BRIDGE-REDUCED
  - CORE-BUILDER
  - CORE-REDUCED
  - CORE-STAGGER
  - CORE-TIMELINE
  - CORE-CALLBACKS
  - CORE-COLORS
  - BRIDGE-TARGETS
  - BRIDGE-TRANSFORMS
  - BRIDGE-EFFECTS
  - BRIDGE-THREAD
  - BRIDGE-PAGES
  - BRIDGE-POPOVER
  - BRIDGE-TEXT
  - BRIDGE-TEXTREVEAL
  - BRIDGE-MOTION
  - BRIDGE-GLYPHS
  - BRIDGE-SHAPES
  - BRIDGE-PARALLAX
  - BRIDGE-PRESENCE-EXIT
  - BRIDGE-LAYOUT
---

# Recipes

## Purpose

Named, parameterized motion: each recipe is a factory that returns a new `AnimationBuilder` (or, for pages, a `PrestoPageTransition`) whose defaults come from `Recipes.Tokens` (BRIDGE-TOKENS) and which carries its own reduced form (CORE-REDUCED). The families live in `Prebuilt`; the `Recipes` facade forwards to them so one `using MonacoLabs.Presto;` is enough. This spec covers the facade, the rules every recipe shares and the motion families; the media families (`Draws`, `Particles`, `Sprites`, `Tints`) are in BRIDGE-RECIPES-MEDIA and the XAML forms in BRIDGE-MARKUP. It also specifies `{presto:MorphGlyphs}`, a `CueAction` (BRIDGE-ATTACH) that morphs the text block it sits on to each watched value.

## Requirements

### Shared rules

- **BRIDGE-RECIPES-001** — Each builder recipe shall return a new `AnimationBuilder` per call, so chaining onto one never changes another call's builder.
  - Tests: `RecipeTests.SwappingTheTokensRestylesLaterCallsButNotBuildersAlreadyMade`, `RecipeMarkupTests.EachElementGetsItsOwnBuilder`
- **BRIDGE-RECIPES-002** — `Recipes.Tokens` shall default to `MotionTokens.Standard`, and a recipe shall read it when called: replacing it shall restyle later calls and leave builders already made unchanged.
  - Tests: `RecipeTests.SwappingTheTokensRestylesLaterCallsButNotBuildersAlreadyMade`, `BuilderRecipePagesTests.MotionTokensPlaysEachColumnUnderItsOwnPresetAndRestoresTheTokensOnDetach`
- **BRIDGE-RECIPES-003** — When a `duration`, `ease`, `distance`, `scale`, `radius` or `intensity` argument is given, the recipe shall use it in place of its token default for that call only.
  - Tests: `RecipeTests.NamedArgumentsOverrideTheTokens`, `RecipeTests.IntensityScalesTheTravel`
- **BRIDGE-RECIPES-004** — When `delay` is given and `stagger` is false, the recipe shall set it as the builder's delay; when both are unset, it shall set no delay.
  - Tests: `RecipeTests.ADelayWithoutStaggerDelaysTheWholeBatchAndNoDelaySetsNone`
- **BRIDGE-RECIPES-005** — When `stagger` is true, the recipe shall delay each element of a batch by `Tokens.StaggerStep` more than the one before, starting at `delay` (`Presto.Stagger(step, new() { Start = delay })`).
  - Tests: `RecipeTests.StaggerDelaysEachElementOfABatchByTheTokenStep`
- **BRIDGE-RECIPES-006** — The intensity-taking recipes shall multiply their change from rest by `intensity` (default 1).
  - Tests: `RecipeTests.IntensityScalesTheTravel`, `RecipeTests.ReorderLiftGrowsOverARaisedShadowWithTheTokenTimingReadAtCallTime`
- **BRIDGE-RECIPES-007** — Every recipe in this spec that animates shall carry a `WhenReduced` alternative, picked by `ToParams` while `PrestoDefaults.ReducedMotion` is set (CORE-REDUCED), except the stateful text recipes, which read the flag themselves.
  - Tests: `RecipeTests.EachReducedFormOnlyFades`, `RecipeTests.EachReducedFormDropsTravelAndScaleAndOnlyLoadingLoops`
- **BRIDGE-RECIPES-008** — Recipes that blur, filter, mask, clip, draw a shadow or rotate in 3D (`BlurIn`, `BlurOut`, `FlipIn`, `FlipOut`, `Develop`, `FlashTint`, `Lift`, `ReorderLift`, `Glow`, `Colorize`, `Shimmer`, the reveals, `WordBlur`/`WordBlurOut`, `LineWipe`/`LineWipeOut`), and `DepthIn` and `KenBurns`, shall be rejected by `AnimateOnCompositor` with `NotSupportedException`; every other entrance, exit, attention, loop, interaction and loading recipe shall run on both the UI thread and the compositor.
  - Tests: `RecipeTests.EachRecipeRunsOnTheUIThreadAndOnTheCompositorUnlessDocumentedOtherwise`, `RevealTests.TheCompositorRejectsTheShorthandsOnlyTheBridgeRenders`
- **BRIDGE-RECIPES-009** — `Edge` shall map to a signed offset on one transform shorthand: `Left` → `X` negative, `Right` → `X` positive, `Top` → `Y` negative, `Bottom` → `Y` positive.
  - Tests: `RecipeTests.AnExitEndsAtItsStatedValues`, `RecipeMarkupTests.ARecipeOnAPageTransitionsExitsIsTheExitForm`

### Entrances

- **BRIDGE-RECIPES-010** — Each entrance shall state only start values, `Opacity` from 0 among them, so it lands on the element's own resting values.
  - Tests: `RecipeTests.AnEntranceLandsOnTheElementsRestingValues`
- **BRIDGE-RECIPES-011** — An entrance shall default to `Tokens.Medium` and `Tokens.Ease`; `PopIn`, `FlipIn` and `Gather` shall default to `Tokens.EmphasizedEase`, and `Develop` to `Tokens.Long`.
  - Tests: `RecipeTests.SwappingTheTokensRestylesLaterCallsButNotBuildersAlreadyMade`, `RecipeTests.TheImageRecipesTargetTheFilters`
- **BRIDGE-RECIPES-012** — `FadeUp` shall start `Y` at `+distance`, `FadeDown` at `-distance`, `FadeLeft` `X` at `+distance` and `FadeRight` at `-distance`, `distance` defaulting to `Tokens.Distance`.
  - Tests: `RecipeTests.NamedArgumentsOverrideTheTokens`, `RecipeMarkupTests.AFadeIsAnEntranceOnEnterAndAnExitOnExit`
- **BRIDGE-RECIPES-013** — `ScaleIn` and `PopIn` shall start `Scale` at `scale` (default `Tokens.Scale`); `BlurIn` shall start `Blur` at `radius` (default `Tokens.BlurRadius`).
  - Tests: `RecipeTests.AnEntranceLandsOnTheElementsRestingValues`
- **BRIDGE-RECIPES-014** — `SlideIn(edge)` shall start the edge's shorthand at its offset towards `edge` (BRIDGE-RECIPES-009), `distance` defaulting to four times `Tokens.Distance`.
  - Tests: `RecipeTests.AnEntranceLandsOnTheElementsRestingValues`
- **BRIDGE-RECIPES-015** — `FlipIn` shall start `RotateX` at `angle` degrees and hold `Perspective` at 800 from its first frame.
  - Tests: `RecipeTests.AnEntranceLandsOnTheElementsRestingValues`, `RecipeTests.FlipInAndFlipOutHoldFullPerspectiveFromTheFirstFrame`
- **BRIDGE-RECIPES-016** — `Develop` shall start a `PrestoImageBase` at `Sepia` 0.8, `Brightness` 1.6 and `Blur` `Tokens.BlurRadius`, and settle on its resting values.
  - Tests: `RecipeTests.DevelopSettlesFromSepiaBrightnessAndBlurOntoTheImagesRestingValues`
- **BRIDGE-RECIPES-017** — While `ReducedMotion` is set, an entrance shall become `Opacity` from 0 over `Tokens.Short`, keeping its delay or stagger.
  - Tests: `RecipeTests.EachReducedFormOnlyFades`, `RecipeTests.ReducedMotionMakesAPresenceEnterRecipePlayItsFade`, `RecipeTests.ReducedDevelopAndFlashTintOnlyFadeOrBlink`
- **BRIDGE-RECIPES-130** — `Fold(edge)` shall start `ScaleY` (`ScaleX` for `Left` and `Right`) at 0, with a `Y` (`X`) offset under the same ease that keeps `edge` (default `Top`) of a laid-out element still at every progress, whatever its `RenderTransformOrigin`; `FoldOut(edge)` shall end there. `Presence` measures the element as BRIDGE-PRESENCE-022 and BRIDGE-PRESENCE-EXIT-059 say.
  - Tests: `FoldRecipeTests.TheEdgeStaysStillWhateverTheOrigin`, `FoldRecipeTests.TheCompositorDrawsTheEdgeStill`, `FoldRecipeTests.AnInsertedElementFoldsAboutItsEdgeAndAgainAtAnotherSize`, `FoldRecipeTests.AGhostFoldsAboutItsEdge`, `FoldRecipeTests.TextPiecesFoldAboutTheirOwnEdge`
- **BRIDGE-RECIPES-131** — `Fold` and `FoldOut` shall pass `CanAnimateOnCompositor`, and started with a `Reflow` on the same clock shall keep the gap between the folding element and the neighbor that closes or opens the space under 1 DIP throughout.
  - Tests: `RecipeTests.EachRecipeRunsOnTheUIThreadAndOnTheCompositorUnlessDocumentedOtherwise`, `FoldRecipeTests.AnInsertedElementFoldsAboutItsEdgeAndAgainAtAnotherSize`, `FoldRecipeTests.TheRowsBelowFollowTheFoldingEdge`

### Exits

- **BRIDGE-RECIPES-018** — Each exit shall use to-values only (except `FlipOut`'s held `Perspective`), ending at `Opacity` 0, over `Tokens.Short` with `Tokens.Ease` (`PopOut`, `FlipOut`: `Tokens.EmphasizedEase`; `FoldOut`: over `Tokens.Medium`; `Scatter` and `Fall`: BRIDGE-RECIPES-070, BRIDGE-RECIPES-071).
  - Tests: `RecipeTests.AnExitEndsAtItsStatedValues`
- **BRIDGE-RECIPES-019** — `FadeOutUp` shall end `Y` at `-distance`, `FadeOutDown` at `+distance`, `FadeOutLeft` `X` at `-distance`, `FadeOutRight` at `+distance`; `ScaleOut`/`PopOut` end `Scale` at `scale`; `BlurOut` ends `Blur` at `radius`; `SlideOut(edge)` ends at its offset towards `edge` (default four times `Distance`); `FlipOut` ends `RotateX` at `angle` (default -90) with `Perspective` held at 800 from its first frame. The defaults are those of the entrances.
  - Tests: `RecipeTests.AnExitEndsAtItsStatedValues`, `RecipeTests.FlipInAndFlipOutHoldFullPerspectiveFromTheFirstFrame`
- **BRIDGE-RECIPES-020** — While `ReducedMotion` is set, an exit shall become `Opacity` to 0 over `Tokens.Short`.
  - Tests: `RecipeTests.EachReducedFormOnlyFades`

### Attention

- **BRIDGE-RECIPES-021** — Each attention recipe shall be per-property keyframes, each frame `rest + offset × intensity`, ending at the property's identity, over `Tokens.Long` with `Tokens.Ease` on each keyframe.
  - Tests: `RecipeTests.AnAttentionRecipeEndsAtIdentity`, `RecipeTests.IntensityScalesTheTravel`
- **BRIDGE-RECIPES-022** (inherited) — The offsets shall be: `Shake` `X` -10, 10, -6, 6, -3, 3; `Pulse` `Scale` +0.06; `Wobble` `X` -16, 12, -9, 6, -3 with `Rotate` -5, 3, -3, 2, -1; `Jelly` `ScaleX` +0.25, -0.25, +0.15, -0.05, +0.05 with `ScaleY` negated; `Heartbeat` `Scale` +0.15, 0, +0.15; `Tada` `Scale` -0.1, +0.1, +0.1, +0.1, +0.1 with `Rotate` -3, 3, -3, 3, -3; `Bounce` `Y` -20, 0, -10, 0, -4.
  - Tests: `RecipeTests.IntensityScalesTheTravel`
- **BRIDGE-RECIPES-023** — `FlashTint` shall snap `TintColor` to `color` (default `DodgerBlue`) with zero duration and run `Tint` 0 → `intensity` → 0.
  - Tests: `RecipeTests.FlashTintRaisesTheTintInItsColorAndEndsAtIdentity`, `RecipeTests.TheImageRecipesTargetTheFilters`
- **BRIDGE-RECIPES-024** — While `ReducedMotion` is set, an attention recipe shall become `Opacity` keyframes 0.6 → 1 over `Tokens.Short`.
  - Tests: `RecipeTests.EachReducedFormDropsTravelAndScaleAndOnlyLoadingLoops`, `RecipeTests.ReducedDevelopAndFlashTintOnlyFadeOrBlink`

### Loops and loading

- **BRIDGE-RECIPES-025** — `Loops` and `Loading` recipes shall loop until canceled, each iteration lasting twice `Tokens.Long` with `InOutSine` unless stated otherwise.
  - Tests: `RecipeTests.EachRecipeRunsOnTheUIThreadAndOnTheCompositorUnlessDocumentedOtherwise`
- **BRIDGE-RECIPES-026** (inherited) — `Float` shall alternate `Y` to `-(distance ?? Distance / 2)`; `Spin` shall turn `Rotate` to 360 linearly over three times `Long`; `Breathe` shall alternate `Scale` to `1 + 0.05 × intensity`; `Blink` shall alternate `Opacity` to `max(0, 1 - 0.7 × intensity)`.
  - Tests: `RecipeTests.EachRecipeRunsOnTheUIThreadAndOnTheCompositorUnlessDocumentedOtherwise`
- **BRIDGE-RECIPES-027** — While `ReducedMotion` is set, a `Loops` recipe shall animate no property and play one iteration without alternating.
  - Tests: `RecipeTests.EachReducedFormDropsTravelAndScaleAndOnlyLoadingLoops`
- **BRIDGE-RECIPES-028** — `Shimmer` shall sweep `MaskSweep` 0 → 1; `Spinner` shall turn `Rotate` to 360 linearly over `Tokens.Long`; `Indeterminate(distance)` shall move `X` from `-distance` to `distance`; `Sheen` shall pass `CanAnimateOnCompositor`.
  - Tests: `RecipeTests.EachRecipeRunsOnTheUIThreadAndOnTheCompositorUnlessDocumentedOtherwise`, `RecipeTests.SheenDrawsItsBandOffTheElementAtBothEndsAndAcrossItBetween`
- **BRIDGE-RECIPES-132** — `Sheen(highlight, band, angle, duration, delay, ease, stagger)` shall animate the element's `Background` (or a shape's `Fill`) through a three-stop `Pad` linear gradient (base, highlight, base) in absolute units. Its band, `band` DIPs wide (default 2 × `Distance`, which is 48), is tilted by `angle` (default 20°) and travels from fully left of the element, every corner clear of it, to a third of its width past its right edge each iteration, so the band is at the middle of that travel at the iteration's midpoint.
  - Tests: `RecipeTests.SheenDrawsItsBandOffTheElementAtBothEndsAndAcrossItBetween`, `RecipeTests.ATiltedSheenClearsEveryCornerAtBothEnds`, `RecipeTests.SheenSweepsAShapesFillAndRevertRestoresIt`
- **BRIDGE-RECIPES-133** — `Sheen`'s base shall be the element's own solid brush, its opacity folded into the alpha, even while another animation holds the property, and gray when that brush is not solid or there is none; its highlight shall be `highlight`, or the base raised by 0.06 in OKLCH lightness, clamped to the gamut. Reverting shall uncover the element's own brush.
  - Tests: `RecipeTests.SheenTakesItsColorsFromTheElementsOwnSolidBrushOrTheHighlight`, `RecipeTests.ASheenOverARunningOneKeepsTheElementsColorAndRevertRestoresItsBrush`, `RecipeTests.SheenSweepsAShapesFillAndRevertRestoresIt`
- **BRIDGE-RECIPES-134** — Played by `Animate.OnAttached`, `Sheen` shall replay when the element's `Bounds` change (BRIDGE-ATTACH-046), so its travel fits the size layout gives the element.
  - Tests: `RecipeTests.AnAttachedSheenFitsTheSizeLayoutGivesTheElement`
- **BRIDGE-RECIPES-029** — `Dots` shall hop each element of a batch to `Y = -(distance ?? Distance / 3)` and back, each a sixth of an iteration after the one before, starting at `delay`.
  - Tests: `RecipeTests.DotsHopOneAfterAnother`
- **BRIDGE-RECIPES-030** — While `ReducedMotion` is set, a `Loading` recipe shall keep looping as an alternating `Opacity` pulse to 0.6 over three times `Long` with `InOutSine`, keeping `Dots`' stagger.
  - Tests: `RecipeTests.EachReducedFormDropsTravelAndScaleAndOnlyLoadingLoops`

### Scatter, fall and wave

- **BRIDGE-RECIPES-070** — `Scatter` shall end each target at a random `X` and `Y` offset, each within ±`distance` (default four times `Tokens.Distance`), a random `Rotate` within ±`spin` degrees (default 180), `Scale` 0.6 and `Opacity` 0, over `Tokens.Medium` with `Tokens.EmphasizedEase` except `Opacity`, which shall fade over the whole duration with `Tokens.Ease`; `Gather` shall start each target from the values `Scatter` with the same arguments ends it at, easing `Opacity` the same way.
  - Tests: `RecipeTests.ScatterEndsEachElementWithinItsDistanceAndSpin`, `RecipeTests.AnExitEndsAtItsStatedValues`, `RecipeTests.AnEntranceLandsOnTheElementsRestingValues`, `RecipeTests.ASeedReplaysTheSameOffsetsAndGatherStartsWhereScatterEnds`, `PresenceTextExitTests.AScatterExitFliesOneGhostPerCharacter`
- **BRIDGE-RECIPES-071** — `Fall` shall end each target at `Y = distance` (default six times `Tokens.Distance`) with `Eases.In(2)` over `Tokens.Long`, a random `X` drift within ±`distance / 4` and a random `Rotate` within ±`spin` degrees (default 45), and fade `Opacity` to 0 over the last third of its duration.
  - Tests: `RecipeTests.FallDropsItsDistanceWithASmallDriftAndFadesOverItsLastThird`, `RecipeTests.AnExitEndsAtItsStatedValues`
- **BRIDGE-RECIPES-072** — When `seed` is given, `Scatter`, `Gather` and `Fall` shall give the target at each index the same values on every play, its draws being numbers `3 × index` onward of `Utils.CreateSeededRandom(seed)`'s stream; without one, each value shall be drawn from `Utils.Random` when the animation is built.
  - Tests: `RecipeTests.ASeedReplaysTheSameOffsetsAndGatherStartsWhereScatterEnds`, `RecipeTests.ScatterEndsEachElementWithinItsDistanceAndSpin`
- **BRIDGE-RECIPES-073** — `Wave` shall alternate `Y` to `-(distance ?? Distance / 2)` forever, each iteration `Tokens.Long` with `InOutSine`, delaying the target at each index by `delay + index × (step ?? StaggerStep)`; it takes no `stagger`.
  - Tests: `RecipeTests.WaveDelaysEachElementByItsIndexTimesTheStep`, `RecipeTests.EachRecipeRunsOnTheUIThreadAndOnTheCompositorUnlessDocumentedOtherwise`, `RecipeTests.EachReducedFormDropsTravelAndScaleAndOnlyLoadingLoops`

### Depth and stills

- **BRIDGE-RECIPES-117** — `DepthIn` shall start a layer of a `Parallax` scene (BRIDGE-PARALLAX) `distance` DIPs times its `Parallax.Depth` below where the camera has it, so a far layer starts above, and enlarged by `scale` − 1 times the size of its depth, `distance` defaulting to `Tokens.Distance` and `scale` to 2 − `Tokens.Scale`, and settle both to nothing while it fades in. An element whose depth is 0 shall only fade.
  - Tests: `ParallaxTests.DepthInSettlesALayerByItsDepthOverACameraThatGoesOnMovingIt`, `ParallaxTests.DepthInOnlyFadesAtDepthZeroAndLeavesNoTransformOutsideAScene`, `RecipeMarkupTests.DepthSettlesALayerOnEnterAndSendsItBackOnExitOrWithOutTrue`
- **BRIDGE-RECIPES-118** — While `DepthIn` plays and after it ends, reverted or not, its layer shall go on following the pointer, scroll, drift and shift of its scene and keep its `Cover`, with no jump.
  - Tests: `ParallaxTests.DepthInSettlesALayerByItsDepthOverACameraThatGoesOnMovingIt`
- **BRIDGE-RECIPES-119** — `DepthOut` shall end `Y` at `distance` times the target's depth past where it stands, and `Scale` at 1 + (`scale` − 1) times the size of its depth times what it is, with `DepthIn`'s defaults, on the layer itself and on its exit ghost (BRIDGE-PARALLAX-043). An element whose depth is 0 shall only fade.
  - Tests: `ParallaxTests.DepthOutPlaysOnAGhostFromWhereTheSceneHadTheLayer`, `ParallaxTests.DepthOutOnAHeldHideStartsWhereTheSceneHasTheLayerAndAShowReturnsItToTheScene`, `RecipeTests.AnExitEndsAtItsStatedValues`, `RecipeMarkupTests.DepthSettlesALayerOnEnterAndSendsItBackOnExitOrWithOutTrue`
- **BRIDGE-RECIPES-120** — `KenBurns` shall alternate `Scale` to 1 + 0.15 × `intensity` and `RenderTransformOrigin` to 20% across and 30% down, each pass twenty times `Tokens.Long`, so the image pans as it zooms, also when started before it has a size, and covers its layout box throughout.
  - Tests: `RecipeTests.KenBurnsStartedBeforeLayoutPansAndZoomsAndNeverUncoversAnEdge`, `RecipeTests.EachRecipeRunsOnTheUIThreadAndOnTheCompositorUnlessDocumentedOtherwise`

### Interactions

- **BRIDGE-RECIPES-031** — Interaction recipes shall use absolute to-values over `Tokens.Short` with `Tokens.Ease`, so a `Motion` state holds them and returns to rest when left.
  - Tests: `RecipeTests.AnInteractionWorksAsAHoverStateAndReturnsToRest`
- **BRIDGE-RECIPES-032** (inherited) — `Lift` shall set `ShadowBlur` 12 × intensity and `ShadowOpacity` 0.25 and move `Y` to `-(distance ?? Distance / 6) × intensity`; reduced, it shall keep only the shadow.
  - Tests: `RecipeTests.TogglingReducedMotionTakesEffectAtTheNextTransition`, `RecipeMarkupTests.LiftPlaysOnHoverAndShakePlaysOnAttach`
- **BRIDGE-RECIPES-033** — `Grow` shall scale to `1 + 0.04 × intensity` and do nothing reduced; `PressIn` shall set `Opacity` `1 - 0.2 × intensity` and scale to `1 - 0.04 × intensity`, keeping only the opacity reduced.
  - Tests: `RecipeTests.AnInteractionWorksAsAHoverStateAndReturnsToRest`
- **BRIDGE-RECIPES-034** — `ReorderLift` shall set `ShadowBlur` 16 × intensity, `ShadowY` 6 × intensity, `ShadowOpacity` 0.3 and `Scale` `1 + ((scale ?? 1.03) - 1) × intensity`, leaving `X` and `Y` alone; reduced, only the three shadow properties.
  - Tests: `RecipeTests.ReorderLiftGrowsOverARaisedShadowWithTheTokenTimingReadAtCallTime`, `RecipeTests.ReducedReorderLiftOnlyRaisesTheShadow`
- **BRIDGE-RECIPES-035** — `Glow` (`ShadowBlur` 16 × intensity, `ShadowOpacity` 0.8, `ShadowColor` `color ?? DodgerBlue`), `Dim` (`Opacity` `1 - 0.4 × intensity`) and `Colorize` (`Grayscale` 0, `Saturate` 1) shall be the same with and without reduced motion.
  - Tests: `RecipeTests.AnInteractionWorksAsAHoverStateAndReturnsToRest`, `RecipeTests.ColorizeHoversAGrayscaleImageToFullColorAndBack`

### Layout, popovers and reveals

- **BRIDGE-RECIPES-036** — `Reflow` shall set only timing (`duration ?? Medium`, `delay`, `ease ?? Ease`), usable as a layout motion; reduced, its duration and delay shall be 0.
  - Tests: `RecipeTests.ReflowTakesItsTimingFromTheTokensAndIsALayoutMotion`, `RecipeTests.ReducedReflowMovesInstantly`
- **BRIDGE-RECIPES-135** — `ArcFlight` shall set only timing, usable as a layout motion: `duration ?? Long`, `delay`, `ease ?? Ease` for every axis but Y, and `arc ?? InOutCubic` as Y's ease.
  - Tests: `RecipeTests.ArcFlightTakesItsTimingFromTheTokensAndEasesYApart`
- **BRIDGE-RECIPES-136** — Reduced, `ArcFlight`'s duration and delay shall be 0.
  - Tests: `RecipeTests.ReducedArcFlightMovesInstantly`
- **BRIDGE-RECIPES-137** — As a connected flight, `ArcFlight` shall pass the shared-element builder rules (BRIDGE-CONNECTED-005) and its X shall lead its Y, so the element's path bends away from the straight line between its two slots.
  - Tests: `ConnectedTests.AnArcFlightLeadsWithXAndPassesTheSharedElementRules`
- **BRIDGE-RECIPES-037** — `PopoverIn` shall start at `Opacity` 0, `Scale` `scale ?? Tokens.Scale` and an `X`/`Y` offset of `distance ?? Distance / 2` towards the anchor from the presenter's edge facing it; `PopoverOut` shall end at the same values; both over `Tokens.Short`.
  - Tests: `PopoverRecipeTests.ThePresenterSlidesFromAndBackIntoTheEdgeFacingItsAnchor`, `RecipeMarkupTests.PopoverIsAnEntranceOnOpenAndAnExitOnClose`
- **BRIDGE-RECIPES-038** — When the popover recipe resolves the facing edge, it shall read the presenter's placed rect for `PopoverOut`, and for `PopoverIn` predict it from `Popup.Placement`, flipped where the presenter would not fit in the window (or screen for a native popup); a `Center` placement shall travel nowhere and a target that is not a popup's child shall use `Top`. In a right-to-left popup the edge shall be the one `X`, which runs mirrored there, has to move from.
  - Tests: `PopoverRecipeTests.ThePresenterSlidesFromAndBackIntoTheEdgeFacingItsAnchor`, `PopoverRecipeTests.AContextMenuAtThePointerSlidesDownFromItsTopEdge`, `PopoverRecipeTests.AComboBoxDropDownStyledThroughItsTemplateSlidesDownFromItsTopEdge`, `PopoverRecipeTests.ThePresenterSlidesOutOfAndBackIntoItsAnchorInARightToLeftWindow`
- **BRIDGE-RECIPES-039** — While `ReducedMotion` is set, `PopoverIn` shall fade `Opacity` from 0 and `PopoverOut` to 0, over `Tokens.Short`.
  - Tests: `PopoverFlyoutTests.UnderReduceAllCloseIsInstantAndOpenPlaysOnlyTheReducedFade`
- **BRIDGE-RECIPES-040** — `CircularReveal` shall run `ClipCircle` 0 → 1 around a fixed `ClipCircleCenter` (the element's center by default, or `from`'s center as drawn, under either `FlowDirection` of the two) over `Tokens.Long`; reduced, `Opacity` from 0 over `Short`.
  - Tests: `PageBloomTests.ACircularRevealFromAnElementGrowsFromItsCenter`, `PageBloomTests.ReducedFadesTheNewPageInWithNoBloom`, `RevealTests.ACircularRevealOpensFromTheElementAsDrawnInARightToLeftWindow`
- **BRIDGE-RECIPES-041** — `ThemeReveal` shall snapshot `surface`, run `change`, lay out, snapshot again and reveal the new picture over the old one in the surface's overlay layer from `from`'s center, removing both pictures and disposing them when the reveal ends or the surface leaves the visual tree. Under either `FlowDirection`, the pictures shall stand on the surface as drawn and the reveal shall open from `from`'s center as drawn.
  - Tests: `PageBloomTests.AThemeRevealShowsTheNewLookInACircleOverTheOldThenRemovesItsPictures`, `PageBloomTests.AThemeRevealWhoseSurfaceDetachesRemovesItsPictures`, `RevealTests.ThemeRevealCoversItsSurfaceInARightToLeftWindow`
- **BRIDGE-RECIPES-042** — When a `ThemeReveal` starts on a surface whose earlier reveal is still running, the earlier one shall be removed first.
  - Tests: `PageBloomTests.ASecondThemeRevealReplacesTheFirst`
- **BRIDGE-RECIPES-099** — When a `ThemeReveal` animation is canceled or reverted before it completes, the reveal shall remove its pictures from the overlay layer.
  - Tests: `PageBloomTests.CancelingOrRevertingAThemeRevealRemovesItsPictures`
- **BRIDGE-RECIPES-043** (inherited) — When `surface` has no overlay layer, `ThemeReveal` shall throw `InvalidOperationException` before running `change`.
  - Tests: `RecipeTests.ThemeRevealWithoutAnOverlayLayerThrowsBeforeRunningTheChange`
- **BRIDGE-RECIPES-143** — When `change` throws, `ThemeReveal` shall add no picture, dispose the one it took and let the exception through.
  - Tests: `PageBloomTests.AThemeRevealWhoseChangeThrowsLeavesNothing`

### Pages

- **BRIDGE-RECIPES-044** — Each page recipe shall return a new `PrestoPageTransition` whose sides default to `Tokens.PageDuration` and `Tokens.PageEase`, read when the recipe is called, except as 045 and 051 state; each but `PageBloom` shall take `duration` and `ease` as its last arguments and use only transform, `Opacity` and `Scrim` keys, which all have composition counterparts.
  - Tests: `RecipeTests.EveryPropertyOfAPageRecipeHasACompositionCounterpart`, `RecipeTests.PageRecipesReadThePageTokensWhenCalled`, `RecipeMarkupTests.PageMarkupExtensionsProduceTransitionsWithTheirSettings`
- **BRIDGE-RECIPES-045** — `PageFade` shall crossfade the two pages at once over `duration` (default `Tokens.Short`), the incoming one from `Opacity` 0 and the outgoing one to 0, linearly unless `ease` is given, which then eases both fades.
  - Tests: `RecipeTests.PageRecipesReadThePageTokensWhenCalled`, `RecipeMarkupTests.PageMarkupExtensionsProduceTransitionsWithTheirSettings`
- **BRIDGE-RECIPES-046** — `PageFadeThrough` shall fade the outgoing page out over the first 30% of `duration` (default `PageDuration`), then fade the incoming one in while it grows from 0.92 on `ease` over the remaining 70%.
  - Tests: `RecipeMarkupTests.PageMarkupExtensionsProduceTransitionsWithTheirSettings`, `RecipeTests.NoPageRecipeShowsBothPagesAboveZeroOpacityAtOnce`
- **BRIDGE-RECIPES-047** — `PageSharedAxis` shall move both pages for the whole `duration` on `ease`, with staged fades (139): along `X` or `Y` the incoming one from `+distance` (default `Tokens.Distance`) and the outgoing one to `-distance`; along `Z` the incoming one from `Tokens.Scale` and the outgoing one to `2 - Tokens.Scale`, `distance` unused. Going back the incoming one shall arrive from `-distance` (or `2 - Tokens.Scale`) and the outgoing one leave to `+distance` (or `Tokens.Scale`).
  - Tests: `PageTransitionTests.ASharedAxisMovesBothPagesForTheWholeDuration`, `RecipeTests.ADirectionalPageRecipeGoesBackMirroredOnTheSameEase`, `RecipeMarkupTests.PageMarkupExtensionsProduceTransitionsWithTheirSettings`, `PageTransitionTests.ASharedAxisScaleOnTheCompositorHonorsTheHostsOrigin`
- **BRIDGE-RECIPES-048** — `PageSlide(edge)` shall bring the incoming page in from a full host size towards `edge` and move the outgoing one a full size out the opposite side, over `duration` on `ease`, the size read from the host's visual parent when the transition starts; going back the incoming page shall arrive from the opposite side and the outgoing one leave towards `edge`.
  - Tests: `RecipeTests.APageSlideTravelsTheWidthOfTheHostsParent`, `RecipeTests.ADirectionalPageRecipeGoesBackMirroredOnTheSameEase`
- **BRIDGE-RECIPES-049** — `PagePush(edge)` shall slide the incoming page in from a full size towards `edge` above the outgoing one, which moves a third of the size the other way while its `Scrim` rises from 0 to 0.2 and its `Opacity` stays; going back the outgoing page shall leave towards `edge` above the incoming one, which returns from a third of the size away while its `Scrim` falls from 0.2 to 0.
  - Tests: `RecipeTests.APagePushScrimsTheCoveredPageInsteadOfFadingIt`, `RecipeTests.ADirectionalPageRecipeGoesBackMirroredOnTheSameEase`, `RecipeMarkupTests.PageMarkupExtensionsProduceTransitionsWithTheirSettings`
- **BRIDGE-RECIPES-050** — While `ReducedMotion` is set, each side of `PageFade`, `PageFadeThrough`, `PageSharedAxis`, `PageSlide`, `PagePush` and `PageCover`, in both directions, shall be an `Opacity` fade (in from 0, out to 0) over `Short` on `Tokens.Ease` with no delay, whatever `duration` and `ease` were given, and shall write no `Scrim`.
  - Tests: `RecipeTests.ReducedMotionPlaysEachPageRecipesShortCrossfade`
- **BRIDGE-RECIPES-138** — `PageSharedAxis`, `PageSlide`, `PagePush` and `PageCover` shall set `BackEnter` and `BackExit` to their forward pair mirrored in direction, with the same eases, durations and staging, so no ease plays backwards; `PageFade` and `PageFadeThrough` shall set them to the forward pair itself.
  - Tests: `RecipeTests.ADirectionalPageRecipeGoesBackMirroredOnTheSameEase`, `RecipeTests.APageRecipeWithoutADirectionPlaysTheSamePairGoingBack`, `PageTransitionTests.ASharedAxisMovesBothPagesForTheWholeDuration`
- **BRIDGE-RECIPES-139** — `PageFadeThrough` and `PageSharedAxis` shall stage their fades: the outgoing page shall reach `Opacity` 0 linearly over the first 30% of the duration and the incoming one shall leave 0 from there, linearly over the rest, in both directions and on both threads, so the two pages never show above 0 together.
  - Tests: `RecipeTests.NoPageRecipeShowsBothPagesAboveZeroOpacityAtOnce`, `PageTransitionTests.UpdateKeepsStagedFadesStaged`
- **BRIDGE-RECIPES-140** — `PageCover(edge)`, `edge` defaulting to `Bottom`, shall slide the incoming page in from a full size towards `edge` above the outgoing one, which stays in place with no transform while its `Scrim` rises from 0 to 0.32; going back the outgoing page shall leave towards `edge` above the incoming one, whose `Scrim` falls from 0.32 to 0.
  - Tests: `RecipeTests.APageCoverLeavesTheCoveredPageInPlace`, `RecipeTests.ADirectionalPageRecipeGoesBackMirroredOnTheSameEase`
- **BRIDGE-RECIPES-141** — When a host hands `PageCover` one page only, as `NavigationPage` does for a modal, that page shall play alone: sliding in from `edge` when presented and away towards `edge` when dismissed.
  - Tests: `PageTransitionTests.APageCoverPresentsAndDismissesANavigationPageModal`
- **BRIDGE-RECIPES-142** — A `PagePush` or `PageCover` scrim shall run the whole `duration` on `ease`, as the travel does.
  - Tests: `RecipeTests.ADirectionalPageRecipeGoesBackMirroredOnTheSameEase`
- **BRIDGE-RECIPES-051** — `PageBloom` shall reveal the incoming page with `IncomingAbove` stacking in a `ClipCircle` over `Long` with `InOutQuart`, from the last pointer press in its window, or the host's center when a key was pressed since; the bloom that starts spends the press.
  - Tests: `PageBloomTests.TheClipGrowsFromThePressedPoint`, `PageBloomTests.TheKeyboardOriginIsTheCenter`, `PageBloomTests.ThePressIsSpentByTheBloomItStarted`
- **BRIDGE-RECIPES-052** — `PageBloom`'s exit shall finish the outgoing page's circle to 1 over `Short`, so interrupted blooms never stack, and both directions shall bloom; reduced, the exit shall set `ClipCircle` to 1 at once.
  - Tests: `PageBloomTests.RapidNavigationLeavesNoStackedLayers`, `PageBloomTests.ReducedFinishesAnInterruptedBloomAtOnce`
- **BRIDGE-RECIPES-053** — When a bloom begins and `ReducedMotion` is clear, the children of the incoming page's first `Panel` shall rise from `Y = Distance` and fade in over `Medium`, staggered by `StaggerStep` from the center, starting at 65% of `Long`, and end at their values at rest, also when an earlier rise of them was cut short; reduced, the page shall fade in over `Short` and the children shall not move.
  - Tests: `PageBloomTests.TheNewPagesChildrenRiseInFromTheCenterAt65Percent`, `PageBloomTests.ThePageBloomedAgainMidRiseShowsItsChildrenAtRest`, `PageBloomTests.ReducedFadesTheNewPageInWithNoBloom`

### Text reveals

- **BRIDGE-RECIPES-054** — Each text reveal shall delay its pieces by `TextSplitter.StaggerByLine(lineStep ?? 3 × StaggerStep, pieceStep, delay)` and take no `stagger`.
  - Tests: `TextRevealTests.WordFadeStartsEachLineAfterEveryWordOfTheLineBefore`, `PresenceTextExitTests.CharCascadeOutStartsEachLinesGhostsAfterTheLineBefore`
- **BRIDGE-RECIPES-055** — `LineRise` shall start lines at `Opacity` 0 one line height down; `LineMask` one line height down without fading; `LineWipe` at `ClipInset` `"0 0 100% 0"` to `"0 0 0% 0"`; all over `Long` with `pieceStep` 0.
  - Tests: `TextRevealTests.LineMaskRisesEachLineBehindItsClipToRest`, `TextRevealTests.LineWipeEndsWithNoClipOnAnyLine`, `GlyphRevealTests.AnArrivalPlaysOnEveryPieceOnceTheyExistAndEndsAtRest`
- **BRIDGE-RECIPES-056** — `WordFade` shall start words at `Opacity` 0 and `Y = Distance`, `WordBlur` at `Opacity` 0 and `Blur = BlurRadius`, both over `Medium` with `pieceStep` half `StaggerStep`; `CharCascade` shall start characters at `Opacity` 0 and `Y = -Distance` over `Medium` with `EmphasizedEase` and `pieceStep` a fifth of `StaggerStep`.
  - Tests: `TextRevealTests.WordFadeStartsEachLineAfterEveryWordOfTheLineBefore`, `TextRevealTests.CharCascadeAnimatesEveryCharacter`, `GlyphRevealTests.AnArrivalPlaysOnEveryPieceOnceTheyExistAndEndsAtRest`
- **BRIDGE-RECIPES-057** — Each `Out` form shall mirror its reveal with to-values and the same timing: `LineRiseOut` to `Opacity` 0 one line up, `LineMaskOut` one line up, `LineWipeOut` `ClipInset` `"0% 0 0 0"` → `"100% 0 0 0"`, `WordFadeOut` to `Y = -Distance`, `WordBlurOut` to `Blur = BlurRadius`, `CharCascadeOut` to `Y = +Distance`.
  - Tests: `PresenceTextExitTests.TextExitRecipesAnimateEveryGhostToItsEndAndDismissTheHost`
- **BRIDGE-RECIPES-058** — While `ReducedMotion` is set, a text reveal shall become `Opacity` from 0 and an `Out` form `Opacity` to 0, over `Short`.
  - Tests: `TextRevealTests.ReducedTextRevealsFadeTheBlockUnsplit`, `PresenceTextExitTests.ReducedTextExitRecipesFadeOneWholeGhostOverShort`, `GlyphRevealTests.AReducedRevealFadesTheWholeControl`, `GlyphRevealTests.AReducedExitFadesOneWholeGhost`
- **BRIDGE-RECIPES-129** — The text reveals and their `Out` forms shall play on the pieces of an `AnimatedText` as on those of a split block, except that where they play on live glyphs `LineWipe` and `WordBlur` throw, as a glyph has no clip or blur (BRIDGE-TEXTREVEAL-040).
  - Tests: `GlyphRevealTests.AnArrivalPlaysOnEveryPieceOnceTheyExistAndEndsAtRest`, `GlyphRevealTests.AnExitAnimatesEveryGhostToItsEndAndDismissesTheHost`, `GlyphRevealTests.ARecipeForWhatAGlyphDoesNotHaveThrowsNamingIt`

### Stateful text recipes

- **BRIDGE-RECIPES-059** — `Typewriter` shall split the block into characters, fade each in from 0 over `duration ?? charDelay`, each `charDelay ?? StaggerStep` after the one before starting at `delay`, and revert the split when the animation ends.
  - Tests: `RecipeTests.TypewriterRevealsTheCharactersInOrder`, `GlyphRecipeTests.AnEffectThatIsCanceledLeavesTheBlockWhole`
- **BRIDGE-RECIPES-060** — When `ReducedMotion` is set as `Typewriter` is called, it shall play `Fade(delay: delay)` on the whole block instead.
  - Tests: `RecipeTests.ReducedTypewriterFadesTheWholeBlock`
- **BRIDGE-RECIPES-061** — `CountUp` shall tween `Text` from the number the block shows (parsed in the current culture, or 0) to `to`, formatting each value with `format ?? "N0"` in the current culture, over `Long`; reduced, it shall set the formatted end value on the first frame.
  - Tests: `RecipeTests.CountUpEndsOnTheFormattedValue`, `RecipeTests.ReducedCountUpSetsTheEndValueOnTheFirstFrame`
- **BRIDGE-RECIPES-062** — `RollDigits` shall roll only the characters that change, each column's old glyph leaving and new glyph entering by one line height (upwards when counting up, downwards when counting down) inside a clip, columns starting right to left `StaggerStep` apart, over `Medium`, and end as the plain formatted text.
  - Tests: `RollDigitsTests.OnlyTheChangedDigitsRoll`, `RollDigitsTests.MidRollTheOldGlyphIsAboveAndTheNewBelowInsideTheClip`, `RollDigitsTests.ColumnsStartRightToLeft`, `RollDigitsTests.CountingDownRollsTheOtherWay`, `RollDigitsTests.EndsAsThePlainFormattedText`, `RollDigitsTests.AddingADigitAddsAColumnThatRollsIn`
- **BRIDGE-RECIPES-063** — While rolling, the block shall keep the plain text's line box.
  - Tests: `RollDigitsTests.TheTextKeepsItsLineBoxWhileRolling`
- **BRIDGE-RECIPES-064** — When `RollDigits` is called on a block that is still rolling, it shall complete the running roll first and roll from its end value.
  - Tests: `RollDigitsTests.RollingAgainMidRollEndsOnTheSecondValue`
- **BRIDGE-RECIPES-065** — When `ReducedMotion` is set as `RollDigits` is called, it shall play `CountUp`'s reduced form, setting the end text on the first frame.
  - Tests: `RollDigitsTests.ReducedSetsTheEndValueOnTheFirstFrame`
- **BRIDGE-RECIPES-074** — `MorphText` shall split the block into characters and pair them by grapheme, the k-th occurrence of a grapheme in the new text with the k-th in the old one, in reading order, comparing with `StringComparer.OrdinalIgnoreCase` when `ignoreCase` is true and ordinally otherwise.
  - Tests: `MorphTextTests.TheKthOccurrenceOfALetterPairsWithTheKthInTheNewText`, `MorphTextTests.IgnoreCasePairsLettersThatDifferOnlyInCase`
- **BRIDGE-RECIPES-075** — Each paired new character shall start at `X`/`Y` = its partner's old slot minus its own slot (`TextSplitter.SlotOf`), plus how far the block moved in its window, in the block's own units, so it is drawn where its partner was, on any line, and move to 0 over `Tokens.Long` with `Tokens.EmphasizedEase`.
  - Tests: `MorphTextTests.MatchedLettersStartAtTheirOldSlotsAndEndAtTheirNewOnes`, `MorphTextTests.LettersFlyBetweenLines`
- **BRIDGE-RECIPES-076** — Each old character without a partner shall leave as a snapshot at its old slot in the nearest overlay layer, playing `Scatter()`; each new character without a partner shall play `PopIn()`; both start with the morph.
  - Tests: `MorphTextTests.UnmatchedOldLettersLeaveAsGhostsThatAreDismissed`, `MorphTextTests.LeavingLettersStandOnTheirSlotsInTheNearestOverlayLayer`, `MorphTextTests.UnmatchedNewLettersPopIn`
- **BRIDGE-RECIPES-077** — With `explode`, each paired character shall first move over `Tokens.Medium` with `Tokens.EmphasizedEase` to its partner's place offset by `Scatter`'s `X`, `Y` and `Rotate` for seed 0 at its index among the paired characters, hold there for `Tokens.Short`, then move `X`, `Y` and `Rotate` to 0 over `Tokens.Long`.
  - Tests: `MorphTextTests.ExplodeHoldsTheMatchedLettersAtSeededPointsBeforeGathering`
- **BRIDGE-RECIPES-078** — When the morph completes, the block shall be unsplit with `Text` equal to `text`, and the ghosts removed from the overlay layer with their bitmaps disposed.
  - Tests: `MorphTextTests.EndsAsThePlainNewText`, `MorphTextTests.UnmatchedOldLettersLeaveAsGhostsThatAreDismissed`, `TypeLabPageTests.ShatterEndsAsThePlainNextWord`
- **BRIDGE-RECIPES-079** — When `MorphText` is called on a block that is still morphing, it shall complete the running morph first and morph from its end text.
  - Tests: `MorphTextTests.MorphingAgainMidMorphCompletesTheFirst`
- **BRIDGE-RECIPES-080** — When `ReducedMotion` is set as `MorphText` is called, it shall not split the block and shall return a timeline that fades `Opacity` to 0 over `Tokens.Short`, sets `Text`, and fades from 0 back to the block's opacity over `Tokens.Short`.
  - Tests: `MorphTextTests.ReducedCrossfadesTheBlock`
- **BRIDGE-RECIPES-081** — While it morphs, `MorphText` shall hold the block's `Width` at its width laid out with the new text, at `Animation` priority, so a resize of its container does not end the morph (-150), and release it when the morph ends (-146).
  - Tests: `MorphTextTests.AResizeMidMorphNeitherResplitsNorStallsIt`, `TypeLabPageTests.ShatterEndsAsThePlainNextWord`
- **BRIDGE-RECIPES-082** — With `shape`, `MorphText` shall split the new text into outline pieces (BRIDGE-TEXT), and each new outline piece without a partner shall take, while any remain, the old character without a partner and with an outline whose slot center, shifted as in -075, is nearest its own slot center; it shall start at that character's slot with its outline as `Data` and move to rest while morphing (`MorphTo`, BRIDGE-SHAPES) into its own outline over `Tokens.Long` with `Tokens.Ease`, and that old character shall leave no ghost. Characters left over shall scatter or pop in as in -076; without `shape`, -074 to -081 hold unchanged.
  - Tests: `MorphTextTests.ShapeMorphsUnmatchedOldLettersIntoTheNearestUnmatchedNewOnesInsteadOfLeavingGhosts`, `MorphTextTests.ShapeLeavesOnlyTheLeftoverOldLettersAsGhosts`
- **BRIDGE-RECIPES-083** — `WriteIn` shall hold the block's width as -081 does, split it into character outline pieces, give each a `Transparent` fill and a stroke of the block's `Foreground`, `FontSize / 32` thick, with none of it drawn, and trace it with `"Draw"` `"0 0"` → `"0 1"` over `duration ?? Tokens.Long` with `ease ?? Tokens.Ease`, each piece `step` (default `Tokens.StaggerStep`) after the one before in reading order, starting at `delay`. A `step` of 0 shall trace every letter together.
  - Tests: `GlyphRecipeTests.WriteInTracesUnfilledOutlinesInReadingOrderThenEndsAsPlainText`, `GlyphRecipeTests.WriteInWithNoStepTracesEveryLetterTogether`
- **BRIDGE-RECIPES-084** — When the last trace ends, `WriteIn` shall fade each outline piece's `Fill` to the block's `Foreground` and its `StrokeThickness` to 0 over `Tokens.Medium` with `Tokens.Ease`, a character without an outline fading `Opacity` from 0 with them, and when that completes the block shall be unsplit with its own text, unless the effect is held (-122).
  - Tests: `GlyphRecipeTests.WriteInTracesUnfilledOutlinesInReadingOrderThenEndsAsPlainText`
- **BRIDGE-RECIPES-085** — `MorphGlyphs` shall pair the new text's character at index `j` (counting as a character split does) with the old one at `j`, or at `j + old count − new count` when both texts parse as numbers in the current culture, or both consist only of decimal digits, white space and punctuation with at least one digit, so the last characters pair.
  - Tests: `GlyphRecipeTests.ANumberKeepsItsUnitsColumnAndAnExtraDigitGrowsFromItsSlotCenter`, `GlyphRecipeTests.AClockLosingAMinuteDigitPairsFromTheEnd`, `GlyphRecipeTests.ALabelAndANumeralPairFromTheStart`
- **BRIDGE-RECIPES-086** — `MorphGlyphs` shall not split the block. It shall set `Text` to `text`, keep every character that stays drawn by the block, hide each character that moves in place without changing the block's layout, and play the moving characters as pieces in a canvas in the block's adorner layer. A pair where both characters have an outline shall morph from the old character's outline at its old slot into the new one's at its slot, over `Tokens.Long` with `Tokens.Ease`. Slots and outlines are those of the block's own text layout, before and after the change.
  - Tests: `GlyphRecipeTests.MorphGlyphsMorphsEachOutlineIntoTheCharacterAtItsPositionAndEndsAsPlainText`, `GlyphRecipeTests.ANumberKeepsItsUnitsColumnAndAnExtraDigitGrowsFromItsSlotCenter`, `GlyphRecipeTests.MorphGlyphsOnlyTheChangedDigitsGetPieces`, `GlyphRecipeTests.MorphGlyphsPiecesFollowAScaledViewbox`, `GlyphRecipeTests.MorphGlyphsPiecesInANestedLayerStayOnTheBlockAsAnAncestorMoves`
- **BRIDGE-RECIPES-100** — A `MorphGlyphs` pair whose graphemes are ordinally equal and whose slot in the window has moved by no more than 0.1 DIP on either axis shall stay: no piece, no hiding, no animation.
  - Tests: `GlyphRecipeTests.MorphGlyphsEqualCharactersInPlaceStayAsTheBlocksText`, `GlyphRecipeTests.MorphGlyphsOnlyTheChangedDigitsGetPieces`
- **BRIDGE-RECIPES-101** — A `MorphGlyphs` pair whose graphemes are equal but whose slot moved further shall slide its outline from the old slot to the new one without reshaping, as -086.
  - Tests: `GlyphRecipeTests.MorphGlyphsAnEqualCharacterWhoseSlotMovedSlides`
- **BRIDGE-RECIPES-087** — A new character without a partner shall grow `Scale` from 0 about its slot center, and an old one without a partner shall shrink to `Scale` 0 about its old slot center, as outline pieces filled with the block's `Foreground`, over `Tokens.Long` with `Tokens.EmphasizedEase`. In a pair where either character has no outline, the old one shall fade `Opacity` to 0 and the new one fade from 0 over `Tokens.Long` with `Tokens.Ease`. Each is drawn as its outline, or as a text piece in the block's font when it has none.
  - Tests: `GlyphRecipeTests.ANumberKeepsItsUnitsColumnAndAnExtraDigitGrowsFromItsSlotCenter`, `GlyphRecipeTests.AnExtraOldDigitCollapsesIntoItsSlotCenterAndIsDismissed`, `GlyphRecipeTests.MorphGlyphsALeavingCharacterIsAnOutlineInTheForeground`, `GlyphRecipeTests.APairWithoutAnOutlineCrossfades`
- **BRIDGE-RECIPES-088** — While it morphs, `MorphGlyphs` shall hold the block's width as -081 does. When it ends (-146) and is not held (-122), the block shall be plain `Text` with no character hidden, showing `text` unless it was reverted, its width released and the canvas removed from the adorner layer.
  - Tests: `GlyphRecipeTests.MorphGlyphsMorphsEachOutlineIntoTheCharacterAtItsPositionAndEndsAsPlainText`, `GlyphRecipeTests.AnExtraOldDigitCollapsesIntoItsSlotCenterAndIsDismissed`
- **BRIDGE-RECIPES-102** — When no pair moves, `MorphGlyphs` shall set `Text` to `text` and return a completed `Timeline`, adding no canvas, holding no width and hiding no character, with `hold` or without.
  - Tests: `GlyphRecipeTests.MorphGlyphsNoChangeAddsNoHostAndCompletesAtOnce`
- **BRIDGE-RECIPES-103** — When the block's `Text` is set by anything other than the morph while `MorphGlyphs` plays on it, the morph shall complete at once and the block keep the text that was set, its binding intact. While a held one is on it, playing, completed or reduced, it shall revert instead, and the block also keep the text that was set.
  - Tests: `GlyphRecipeTests.MorphGlyphsASetTextMidMorphCompletesAndKeepsIt`, `GlyphRecipeTests.AHeldMorphGlyphsRevertsToATextSetFromOutside`
- **BRIDGE-RECIPES-089** — `WriteIn`, `MorphGlyphs`, `MorphText`, `Typewriter` and `RollDigits` shall share one running effect per block, their reduced forms included: when any of them is called on a block another is still playing on, it shall complete that one first, or revert it if it is held, completed or not, and start from the text it ends on.
  - Tests: `GlyphRecipeTests.WritingInAgainMidWriteCompletesTheFirst`, `GlyphRecipeTests.MorphingGlyphsAgainMidMorphCompletesTheFirst`, `MorphTextTests.MorphingAgainMidMorphCompletesTheFirst`, `GlyphRecipeTests.AnEffectOnAHeldBlockRevertsTheHeldOneFirst`, `GlyphRecipeTests.AnEffectStartedAsAnotherCompletesPlaysOnTheWholeBlock`, `RecipeTests.TypewriterCalledAgainKeepsTheText`, `RecipeTests.TypewriterOverARollKeepsTheRolledText`
- **BRIDGE-RECIPES-096** — When a block that `WriteIn`, `MorphGlyphs`, `MorphText`, `Typewriter`, `RollDigits` or `Shatter` is still playing on leaves the visual tree, the recipe shall complete at once: the block plain at its end text with its width released, and its snapshots, shards and pieces removed from the overlay and adorner layers. A held one, completed or not, shall be reverted instead.
  - Tests: `GlyphRecipeTests.ATextMorphWhoseBlockDetachesMidPlayCompletes`, `GlyphRecipeTests.ATextMorphWhoseLayerLeavesTheTreeMidPlayCompletes`, `GlyphRecipeTests.AHeldEffectGivesTheBlockBackForGoodWhenItIsReverted`
- **BRIDGE-RECIPES-098** — When `WriteIn`, `MorphGlyphs`, `MorphText` or `Shatter` is called on a block that is not in a `TopLevel`, and `MorphGlyphs` on a block with no adorner layer, it shall not split the block and shall return its reduced form already completed, so the block is left at the end text and opacity at once.
  - Tests: `GlyphRecipeTests.AMorphStartedAsItsBlockLeavesASecondWindowCompletes`, `GlyphRecipeTests.MorphGlyphsABlockWithoutAnAdornerLayerCompletesAtOnce`, `ShatterTests.AHeldShatterOfABlockInNoWindowCompletesAtOnce`
- **BRIDGE-RECIPES-149** — In a right-to-left window, the text recipes shall draw their pieces, shards, snapshots and columns where the block draws its characters.
  - Tests: `GlyphRecipeTests.PiecesStandOnTheTextInARightToLeftWindow`
- **BRIDGE-RECIPES-097** — `MorphText`, `MorphGlyphs`, their reduced crossfade and `RollDigits` shall write the block's `Text` with `SetCurrentValue`, so a binding on it survives and a later source change still updates the block.
  - Tests: `TextRevealTests.MorphTextKeepsTheBlocksBinding`
- **BRIDGE-RECIPES-090** — When `ReducedMotion` is set as `WriteIn` is called, it shall not split the block and shall fade its `Opacity` from 0 over `Tokens.Short` after `delay`. As `MorphGlyphs` is called with `reduced` `Crossfade`, it shall crossfade as -080. With `Instant`, it shall set `Text` to `text`, leave `Opacity` alone and return a completed `Timeline`. These forms shall be held too, showing the old text again when sought back before the change, and a held `Instant` shall return a 1 ms timeline that sets the text at its end.
  - Tests: `GlyphRecipeTests.ReducedWriteInFadesTheBlockInWithoutSplitting`, `GlyphRecipeTests.ReducedMorphGlyphsCrossfadesWithoutSplitting`, `GlyphRecipeTests.ReducedInstantSetsTheTextAtOnce`, `GlyphRecipeTests.AHeldEffectDrawsWhateverItIsSoughtToAfterItCompletes`
- **BRIDGE-RECIPES-105** — `{presto:MorphGlyphs}` shall provide a `CueAction` on a `TextBlock` target that first completes the block's running text morph, or reverts a held one, then sets `Text` with `SetCurrentValue` to the value's text (`ToString()`, empty for null) for a first value, for any value while the block is not loaded, and, with `MorphBlank` false, for a change to or from empty text; otherwise it shall call `MorphGlyphs` with that text and `Reduced` (default `Crossfade`). `MorphBlank` shall default to true. It shall throw `InvalidOperationException` for a target that is not a `TextBlock`. A morph it started completes when the block detaches, as -096.
  - Tests: `GlyphRecipeTests.MorphGlyphsOnAWatchSetsTheFirstValueAtOnceAndMorphsALaterOne`, `GlyphRecipeTests.MorphGlyphsOnAWatchSetsAValueAtOnceWhileTheBlockIsNotLoaded`, `GlyphRecipeTests.MorphGlyphsWithoutMorphBlankSetsAChangeToOrFromEmptyAtOnceAndStillMorphsWordToWord`, `GlyphRecipeTests.MorphGlyphsOnAWatchCompletesWhenTheBlockDetachesMidMorph`, `GlyphRecipeTests.MorphGlyphsOffATextBlockThrows`
- **BRIDGE-RECIPES-091** — `Shatter` shall cut each character's outline into `GlyphShards.Of(outline, count ?? 8, (seed ?? 0) + index)` (BRIDGE-GLYPHS) and put each shard, as a `Path` filled with the block's `Foreground` turning about its bounds center, at its character's slot in a canvas at the block's origin in the nearest overlay layer; a character without an outline shall leave as a snapshot there, as -076. Held, the canvas shall be in the block's adorner layer, following the block's transforms and not clipped to it.
  - Tests: `ShatterTests.ShardsCoverTheLettersOnTheOverlayInTheBlocksForeground`, `ShatterTests.ShardsCoverTheLettersInTheNearestOverlayLayer`, `ShatterTests.AHeldShattersShardsStayOnTheLettersInAScaledViewboxThatIsResized`, `ShatterTests.AHeldShattersShardsFlyOutOfTheBlock`
- **BRIDGE-RECIPES-092** — `Shatter` shall return a playing timeline that fades the block's `Opacity` to 0 over 1 ms and plays `Scatter(distance, spin, seed, duration)` (-070) on the shards and snapshots, both at 0, so they fly over `duration` (default `Tokens.Medium`); when it ends (-147), completed in either direction, and is not held (-122), the shards and snapshots shall leave the nearest overlay layer with the snapshots' bitmaps disposed, so played forward the block ends at `Opacity` 0 and reversed mid-play the shards end on their slots and the block at its own opacity.
  - Tests: `ShatterTests.ShardsFlyApartSpinningAndCompletingRemovesThemLeavingTheBlockHidden`, `ShatterTests.ReversedTheShardsReformOnTheirSlotsAndTheBlockComesBack`, `ShatterTests.TheShardsFlyOverTheDurationAndStayVisibleLateInTheFlight`
- **BRIDGE-RECIPES-093** — `Shatter` shall share -089's running effect per block: called on a block that a text morph, a `Typewriter`, a `RollDigits` or another shatter is still playing on, it shall complete that one first, or revert it if it is held.
  - Tests: `ShatterTests.ShatteringAgainMidShatterCompletesTheFirst`, `ShatterTests.ShatteringMidTypewriterOrRollDigitsCompletesItFirst`, `GlyphRecipeTests.AnEffectOnAHeldBlockRevertsTheHeldOneFirst`
- **BRIDGE-RECIPES-094** — When `ReducedMotion` is set as `Shatter` is called, or the block has no overlay layer (held, no adorner layer), it shall not cut the block and shall fade its `Opacity` to 0 over `Tokens.Short` with `Tokens.Ease`, a fade that shall be held too.
  - Tests: `ShatterTests.ReducedFadesTheBlockWithoutShards`, `ShatterTests.AHeldShatterDrawsWhateverItIsSoughtToAfterItCompletes`
- **BRIDGE-RECIPES-095** — With both `explode` and `shape`, each old character `MorphText` leaves over with an outline shall leave as the shards of `GlyphShards.Of(outline, 8, index)` at its old slot, filled with the block's `Foreground`, instead of a snapshot, playing `Scatter()` with the snapshots and removed with them when the morph completes.
  - Tests: `MorphTextTests.ExplodingShapeMorphShattersTheLeftoverOldLettersIntoShards`

### Text recipe ends

- **BRIDGE-RECIPES-146** — When `WriteIn`, `MorphGlyphs`, `MorphText`, their reduced forms, `Typewriter` or `RollDigits` on a block, not held, ends in any way (completed, with its callbacks muted or replaced too, canceled or reverted), the block shall be whole with its width released, and the canvases, pieces and bitmaps gone. Completed or canceled it shall show the end text; reverted, by itself or its scope, the text from before the call; and in either case a text set by anything else meanwhile, a binding on `Text` intact. One that already ended shall not set the text again when it is reverted. The exception is a reduced `RollDigits`, which is `CountUp`'s tween of `Text` (-065): it shall write its number at the end of its delay over a text set meanwhile, and reverted after it completed, put the old text back if the block still shows that number.
  - Tests: `GlyphRecipeTests.AnEffectThatIsCanceledLeavesTheBlockWhole`, `GlyphRecipeTests.AnEffectThatIsRevertedShowsTheTextFromBefore`, `GlyphRecipeTests.AMutedCompleteStillCleansUp`, `GlyphRecipeTests.TextSetMeanwhileSurvivesACancel`, `GlyphRecipeTests.AnEffectRevertedAfterItEndedDoesNotSetTheTextAgain`, `MorphTextTests.ACanceledMorphDisposesItsSnapshots`, `RollDigitsTests.ReducedWritesItsNumberOverATextSetDuringItsDelay`
- **BRIDGE-RECIPES-147** — When a `Shatter` that is not held ends in any way, its shards and snapshots shall be removed and the bitmaps disposed; canceled, it shall leave the block's `Opacity` where it stands, and reverted, at its own.
  - Tests: `ShatterTests.CancelingRemovesTheShards`
- **BRIDGE-RECIPES-148** — When a reduced `MorphText` or `MorphGlyphs` crossfade is canceled, the block shall be at its own `Opacity`, unless another animation of its `Opacity` canceled the crossfade by taking over, which shall play on from where the block stood.
  - Tests: `MorphTextTests.ACanceledReducedMorphIsReadable`, `MorphTextTests.AFadeThatTakesOverAReducedMorphPlaysOnOverTheNewText`
- **BRIDGE-RECIPES-150** — When the block that a `WriteIn`, `Typewriter` or `MorphText` has split would be split again (BRIDGE-TEXT-017, BRIDGE-TEXT-059, BRIDGE-TEXT-066: its `Text` set by anything else, its typography, its `FlowDirection` or its width changed), the effect shall complete at once, or revert when it is held, and the block shall be whole, show its current text, a binding on it intact, and have its width released.
  - Tests: `GlyphRecipeTests.ATextSetMidEffectCompletesItAndIsKept`, `GlyphRecipeTests.AFontChangeMidEffectCompletesIt`, `RecipeTests.AResizeMidTypewriterCompletesIt`, `GlyphRecipeTests.AHeldWriteInRevertsToATextSetFromOutside`, `GlyphRecipeTests.AHeldWriteInRevertsWhenItsFontChanges`, `MorphTextTests.AMorphWhoseLettersAllPairEndsWhenItsTextIsSet`

### Held glyph recipes

- **BRIDGE-RECIPES-122** — With `hold`, `WriteIn`, `MorphGlyphs` and `Shatter` shall keep their pieces, shards, snapshots, hidden characters and the block's width when they complete, in either direction, and shall draw any progress they are sought, reversed or driven to by another timeline's `Sync` (CORE-TIMELINE) as they drew it on the first pass.
  - Tests: `GlyphRecipeTests.AHeldEffectDrawsWhateverItIsSoughtToAfterItCompletes`, `GlyphRecipeTests.AHeldEffectKeepsItsPiecesWhenItsContainerIsResized`, `ShatterTests.AHeldShatterDrawsWhateverItIsSoughtToAfterItCompletes`
- **BRIDGE-RECIPES-123** — When a held effect is reverted, by itself, by its scope or by -089, -093, -096 and -150, the block shall show the text it had before the effect, or one set by anything else meanwhile (-103, -150), whole, at its own `Opacity` and with its width released, the canvas shall leave the adorner layer and the snapshots' bitmaps be disposed. A timeline that goes on driving the reverted effect shall change nothing.
  - Tests: `GlyphRecipeTests.AHeldEffectGivesTheBlockBackForGoodWhenItIsReverted`
- **BRIDGE-RECIPES-124** — A held effect shall show its start from the moment it is created, before the timeline it is synced into reaches it.
  - Tests: `GlyphRecipeTests.AHeldEffectDrawsWhateverItIsSoughtToAfterItCompletes`, `ShatterTests.AHeldShatterDrawsWhateverItIsSoughtToAfterItCompletes`
- **BRIDGE-RECIPES-125** — At its start a held `Shatter` shall show no shards and leave the block at the `Opacity` it had when the playhead last entered it, so a block that is hidden or fading in earlier in the sequence does so undisturbed.
  - Tests: `ShatterTests.AHeldShatterLeavesTheBlockToItsSequenceUntilItStarts`
- **BRIDGE-RECIPES-126** — A held effect's fades of the block's `Opacity` shall not cut short another animation's.
  - Tests: `GlyphRecipeTests.AReducedHeldMorphLeavesTheFadesOfItsSequenceAlone`, `ShatterTests.AHeldShatterLeavesTheBlockToItsSequenceUntilItStarts`
- **BRIDGE-RECIPES-127** — `MorphGlyphs`' pieces, held or not, shall follow the block's own `Opacity`.
  - Tests: `GlyphRecipeTests.MorphGlyphsPiecesFollowTheBlocksOpacity`
- **BRIDGE-RECIPES-128** — `MorphGlyphs`' pieces, held or not, shall be clipped by what clips the block, wherever the adorner layer sits in the window, and not by the block, whose `ClipToBounds` shall be off at `Animation` priority while it morphs and restored when it completes or, held, when it is reverted.
  - Tests: `GlyphRecipeTests.MorphGlyphsPiecesAreClippedWhereTheBlocksTextIs`, `GlyphRecipeTests.MorphGlyphsDrawsAWideGlyphPastTheBlocksEdgeUpToWhatClipsIt`

### Digits without a block

- **BRIDGE-RECIPES-106** — `RollDigits` on a `DigitRoll` shall pair, stagger, time and restart as it does on a block (-062, -064), each column that changes going from `Leaving` to `Entering` with its eased `Progress`, and end with one column at rest per character.
  - Tests: `DigitRollTests.OnlyTheChangedColumnsRollAndTheyEndSettled`, `DigitRollTests.ItPairsAndStaggersAsTheTextBlockFormDoes`, `DigitRollTests.BothCharactersMoveOneLineInTheDirectionItCounts`, `DigitRollTests.ALostDigitLeavesAndItsColumnGoes`, `DigitRollTests.RollingAgainMidRollStartsFromTheFirstEnd`, `DigitRollTests.RollingToTheSameNumberCompletes`
- **BRIDGE-RECIPES-107** — A `DigitRoll` shall raise `Changed` at most once per frame, and only when its columns changed.
  - Tests: `DigitRollTests.ChangedIsRaisedOncePerFrameAndNotAtRest`
- **BRIDGE-RECIPES-108** — When `ReducedMotion` is set as `RollDigits` is called on a `DigitRoll`, it shall land on the end value on the first frame.
  - Tests: `DigitRollTests.ReducedLandsOnTheFirstFrame`
- **BRIDGE-RECIPES-145** — When `RollDigits` on a `DigitRoll` is canceled, or completed with its callbacks muted, the roll shall settle on the new value; when it is reverted, by itself or its scope, on the value from before the call. Either way it shall raise `Changed` once. A roll that already ended shall change nothing when it is reverted, also while a later one plays.
  - Tests: `DigitRollTests.CancelingSettlesAndRevertingGoesBack`

### Icon morphs

- **BRIDGE-RECIPES-109** — `MorphIcon` shall draw a path with a `Fill` through contours paired as BRIDGE-SHAPES-032 to -036 pair them, whatever the number of figures, its frames next to either end matching that icon.
  - Tests: `MorphIconTests.AFilledIconLeavesAndArrivesExactlyAndNeverLosesItsInk`
- **BRIDGE-RECIPES-110** — On a path with only a `Stroke`, `MorphIcon` shall morph the stroke when both icons have one figure, and otherwise the outlines the path's pen draws of both, filled with the `Stroke` until the morph ends.
  - Tests: `MorphIconTests.AStrokedIconLeavesAndArrivesExactly`, `MorphIconTests.AStrokeBetweenSingleFiguresStaysAStroke`, `MorphIconTests.AStrokeOfSeveralFiguresIsFilledWhileItMorphsAndGetsItsPaintBack`
- **BRIDGE-RECIPES-121** — On a path whose stroke `DrawIn` has drawn to its end, with or without a `Fill`, `MorphIcon` shall draw the whole stroke, without gaps, during the morph and on the icon it ends on, also when it morphs back.
  - Tests: `MorphIconTests.AnIconDrawnInMorphsThereAndBackWithItsStrokeWhole`
- **BRIDGE-RECIPES-111** — When it completes, `MorphIcon` shall leave the path on the icon's own geometry, written with `SetCurrentValue` so a binding on `Data` survives, unless `Data` was set meanwhile, which wins.
  - Tests: `MorphIconTests.ItEndsOnTheGeometryItselfAndKeepsTheBinding`, `MorphIconTests.DataSetMidMorphWins`
- **BRIDGE-RECIPES-144** — When `MorphIcon` ends in any way it shall release `Data`, `Fill` and `Stroke`: canceled, on the icon nearer to where it stands; reverted, by itself or its scope and also after it completed, on the icon it started from. An animation that a later call carried on from (-112, -113) shall not end the morph when it is canceled.
  - Tests: `MorphIconTests.ACanceledMorphLandsOnTheNearerIconAndReleasesThePath`, `MorphIconTests.ARevertedMorphShowsTheFirstIcon`, `MorphIconTests.TurningBackMidMorphStillCarriesOn`
- **BRIDGE-RECIPES-112** — With `holdDuration`, `MorphIcon` shall show the icon for that many milliseconds, morph back and release `Data`. Called again with the same icon meanwhile, it shall carry on from where it stands and hold again in full.
  - Tests: `MorphIconTests.HoldShowsTheIconThenMorphsBackAndLetsGo`, `MorphIconTests.PlayingAgainWhileHeldHoldsItLonger`
- **BRIDGE-RECIPES-113** — When `MorphIcon` is called with the icon a running morph started from, it shall turn back from where it stands; with any other icon it shall complete the running one first.
  - Tests: `MorphIconTests.GoingBackMidMorphTurnsAroundFromWhereItStands`
- **BRIDGE-RECIPES-114** — With `fit`, the icon shall be scaled evenly and centered into the bounds of the path's first icon, which later morphs of the path keep to.
  - Tests: `MorphIconTests.TheIconIsFittedIntoTheBoundsOfTheFirst`
- **BRIDGE-RECIPES-115** — When `ReducedMotion` is set as it is called, `MorphIcon` shall swap the icon on the first frame and keep `holdDuration`. On a path that has no `Data` or is not in a window, and when the path leaves it, it shall complete at once.
  - Tests: `MorphIconTests.ReducedItSwapsAtOnceAndKeepsTheHold`, `MorphIconTests.APathWithNoIconTakesItAtOnce`, `MorphIconTests.OutsideAWindowOrLeavingOneItCompletesAtOnce`
- **BRIDGE-RECIPES-116** — `{presto:MorphIcon}` shall provide a `CueAction` on a `Path` that calls `MorphIcon` with a value that is a `Geometry`, with the path's own icon for `false`, and with `To` otherwise, at once for a first value. It shall pass a positive `HoldDuration` on as `holdDuration`. A first value other than `true` or a `Geometry` shall do nothing. On any other target it shall throw `InvalidOperationException`.
  - Tests: `MorphIconTests.OnACueTheExtensionMorphsThereAndBack`, `MorphIconTests.OnAWatchedBoolTheExtensionShowsToWhileTrue`, `MorphIconTests.AFirstWatchedTrueIsShownAtOnceAndAGeometryIsMorphedTo`, `MorphIconTests.OffAPathTheExtensionThrows`

### Defaults

- **BRIDGE-RECIPES-066** (inherited) — When `angle` is not given, `FlipIn` shall start `RotateX` at 90 degrees.
  - Tests: `RecipeTests.FlipInStartsAtNinetyDegreesByDefault`
- **BRIDGE-RECIPES-067** — When `ease` is not given, the popover recipes, `ArcFlight`, `CircularReveal`, `ThemeReveal`, the text reveals other than `CharCascade` and `CharCascadeOut`, `Typewriter`, `CountUp` and `RollDigits` shall use `Tokens.Ease`, and `ThemeReveal` shall last `Tokens.Long` when `duration` is not given.
  - Tests: `RecipeTests.WithoutAnEaseTheseRecipesUseTheTokenEase`, `RecipeTests.ThemeRevealDefaultsToTheSurfacesCenterTheLongDurationAndTheTokenEase`
- **BRIDGE-RECIPES-068** (inherited) — When `from` is not given, `ThemeReveal` shall reveal from the surface's center.
  - Tests: `RecipeTests.ThemeRevealDefaultsToTheSurfacesCenterTheLongDurationAndTheTokenEase`
- **BRIDGE-RECIPES-069** — When `format` is not given, `RollDigits` shall format with `"N0"` in the current culture.
  - Tests: `RollDigitsTests.AddingADigitAddsAColumnThatRollsIn`
- **BRIDGE-RECIPES-104** — When `reduced` is not given, `MorphGlyphs` shall use `ReducedMorph.Crossfade`.
  - Tests: `GlyphRecipeTests.ReducedMorphGlyphsCrossfadesWithoutSplitting`

## Invariants

- A recipe never caches a builder: two calls with the same arguments return distinct, equal builders.
- Every recipe reads `Recipes.Tokens` once per call; the tokens of one call are never mixed with another's.
- Entrances and text reveals state from-values only; exits, attention, loops, interactions and popover-out state to-values only.

## Edge cases

- `Recipes.Tokens = MotionTokens.Reduced` gives zero travel and linear timing without setting `ReducedMotion`.
- `Dots` and `Indeterminate` take no `stagger`/need a `distance` respectively; `Dots`' `delay` becomes its stagger start.
- `RollDigits`, `Typewriter`, `MorphText`, `WriteIn`, `MorphGlyphs` and `Shatter` need a laid-out block, which a `DigitRoll` does not: `RollDigits` reads `TextLayout.TextLines[0]`, `MorphGlyphs` reads its slots and outlines from `TextLayout`, the others split by wrapped lines.
- A stretched block whose container resizes mid-morph keeps its width until the morph completes, or a held effect is reverted, then takes the new one (081, 122). A block in no window morphs without ghosts and without the window-position correction.
- Pieces in the adorner layer follow the block's transforms and its own `Opacity`, not an ancestor's `Opacity`. A held `Shatter`'s emoji snapshots are rendered at the window's scale, so a scaled-up block shows them softer than its text.
- Pieces, ghosts and shards draw over everything in the layer manager they are in, so under the window's own they show over an in-tree `Sheet` or `Modal` that covers the block, and pieces trail an ancestor that moves until the next layout pass. Content inside a `Sheet` or `Modal` has layers of its own; wrap a page behind them in a `VisualLayerManager` with `EnableOverlayLayer="True"`. That manager may be measured with infinite space, as in a `ScrollViewer` or an auto-sized panel (BRIDGE-PRESENCE-EXIT-061).
- A held effect does not follow a later change of its block's `Foreground`, nor a held `MorphGlyphs` or `Shatter` one of its font, nor a held `Shatter` one of its `Text`: it has to be reverted and played again. A held `WriteIn` reverts on a new font or `Text` (150), and a held `MorphGlyphs` on a new `Text` (103).
- `DepthOut` holds its layer still against the camera while it plays, as every animation of `"Y"` does (BRIDGE-PARALLAX-021).
- A block that reveals by pieces (BRIDGE-TEXTREVEAL) only fades under `DepthIn` and a held `DepthOut`: they play on its pieces, which have no depth.
- `Fold` and `FoldOut` measure the element as the animation is created, so outside `Presence` it must be laid out by then.
- A `FoldOut` on the UI thread runs up to 12 ms ahead of the `Reflow` beside it, which plays on the render thread, since a resumed timer is backdated (CORE-TIMER-037).
- `Sheen` measures the element as the animation is created, so outside `Animate.OnAttached` it must be laid out by then, and a later resize leaves its travel as it was.
- `KenBurns` with a negative `intensity`, or an ease that undershoots, shrinks the image below its box and shows its edges.
- `MorphIcon` on a path drawn only in part leaves gaps in the stroke: the dashes keep the first icon's length (BRIDGE-SHAPES-004) while `Data` changes.
- A `MorphIcon` that carried on from a running one starts between the two icons, so reverting it alone ends on the icon nearer to where it took over; reverting their scope ends on the path's first.
- `PageBloom` with no `Panel` in the incoming page reveals the page and animates no children.
- `PagePush` and `PageCover` darken the page beneath only where the host hands the transition both pages: a `NavigationPage` modal hands it the modal alone (141), so nothing is scrimmed there.
- A host whose composition child-visual slot is taken gets no scrim under `PagePush` or `PageCover` (BRIDGE-EFFECTS); the pages still travel.

## Threading and lifetime

- UI thread only, like all bridge calls. Builders hold no element; the stateful text recipes and `ThemeReveal` return a playing `Animation` (`MorphText`, `MorphGlyphs`, `WriteIn` and `Shatter` a `Timeline`) on the target's engine.
- `MorphIcon` needs a path that does not stretch its `Data`, as `MorphTo` does. It tracks the running morph and the path's first icon per path in weak tables, and plays on until it ends whether or not the path is visible.
- `PageBloom` installs one tunneling `PointerPressed`/`KeyDown` class handler on `TopLevel` on first use, process-wide, and keys the last press per window in a weak table.
- `ThemeReveal` and the text effects (`MorphText`, `MorphGlyphs`, `WriteIn`, `Shatter`, `Typewriter` and `RollDigits`, one table for the six) track the running animation per surface/block in a weak table. A `MorphGlyphs` also holds a `PropertyChanged` handler on its block until it ends or, held, is reverted, and so does a reduced crossfade.
- A held effect stays in that table, and registered with its scope, after it completes. Reverting it, its scope or a window that closes is what releases it; reverting a timeline it was synced into does not.

## Reduced motion

- Each family's reduced form is a requirement above: entrances, exits, text reveals, popovers, reveals and pages fade over `Short`; attention blinks; loops are static; loading pulses; interactions keep color, opacity and shadow; `Reflow` and `ArcFlight` land at once; `MorphText` crossfades the unsplit block, `MorphGlyphs` crossfades it or, with `Instant`, sets it at once, `WriteIn` fades it in and `Shatter` fades it out. With `hold` these forms are held as the full ones are.
- The reduced forms inherit the full form's settings, so delays, staggers and callbacks survive (CORE-REDUCED).

## Allocation

- Not on the tick path: each call allocates a builder and its closures. The function values recipes install (`Across`, popover `Travel`, `OneLineDown`, the random offsets) run once per target when the animation is built.

## Provenance

- No upstream counterpart: anime.js ships no recipes. The family namespace `Prebuilt` replaces the planned `MonacoLabs.Presto.Recipes`, because a namespace of that name cannot sit beside the `Recipes` type (CS0101).

## Decisions

- **`Fold` moves the element instead of setting its origin.** The offset at scale 0 is the element's size times the distance between its origin and the edge, and scale and offset share one eased progress. Reason: a recipe cannot set `RenderTransformOrigin` and the compositor cannot animate it, while scale and translation run there. Rejected: a documented requirement to set the origin, the mistake this removes.
- **The name is `Fold`, with an exit form `FoldOut`.** Reason: it follows `Scale`/`ScaleOut` and `Blur`/`BlurOut`. Rejected: `Collapse`, which in Avalonia suggests `IsVisible` or an `Expander` and reads badly for an entrance.
- **`FoldOut` lasts `Medium`, where other exits last `Short`.** Reason: it exists to match the `Reflow` beside it. A shorter fold would leave a gap for the rows to close, a longer one would overlap them.
- **`FlipIn` and `FlipOut` hold their perspective.** `Perspective` runs from 800 to 800 instead of to 800 from wherever it stands. Reason: on a control with no perspective yet the depth started at 0 (none) and passed through tiny depths, which magnified the control far past its bounds early in the move. Rejected: interpolating depth as its reciprocal for every `Perspective` tween, a wider behavior change.
- **Holding is a parameter, not the default.** Reason: the recipes end as plain text on purpose ("The glyph recipes end as plain text"), and a one-off effect should clean up after itself.
- **A held effect is owned by its timeline.** Reverting it or its scope, or the block leaving the tree, gives the block back; completion does not. Reason: something must end it, and those are the ways every other Presto object ends. A block that leaves the tree reverts it rather than completing it, because a held effect's end is not a state anyone asked to keep.
- **`Timeline.Sync` is how a held effect joins a sequence.** Reason: it already drives a paused timer's `CurrentTime` in both directions, so the core needs nothing new. `Sync` does not own what it drives, so reverting the outer timeline leaves the held one; both register with the ambient scope, which reverts both.
- **A second effect on a held block reverts the first.** Reason: one split per block is still the limit (-089), and completing a held effect does not release the block. A sequence that plays two effects on one word uses two blocks.
- **`MorphText` has no `hold`.** Reason: its ghosts and width hold span two texts, and no sample needs to seek it. It can follow the same pattern later.
- **`MorphGlyphs` turns off the compositor's adorner clip.** Avalonia 12.2 clips an adorner twice, through its `Clip` and in the compositor, and the second clip is off by the adorner layer's offset in its parent, so in a `VisualLayerManager` inside a padded element it cut the letters' edges. The recipe clears the internal `AdornerIsClipped` of its canvas and keeps the first clip. Rejected: `AdornerLayer.IsClipEnabled` false, which turns both off, so a morph in a scrolled list would draw outside it.
- **`MorphGlyphs` unclips the block, not the adorner layer.** The block's `ClipToBounds` is set false at `Animation` priority for the morph and restored on completion, or on revert when held, as a split block's is; the adorner layer keeps its own clip, so what clips the block still clips the pieces. Reason: the block holds the new text's width, so a wide glyph morphing into a narrow one was cut at the narrow one's edge, and the block's own clip is the only one in the way.
- **A reverted held `MorphGlyphs` shows the text from before the call.** Reason: `Revert` restores originals everywhere else. A `Text` written from outside meanwhile wins, as it does over a playing morph, so a binding's newer value is never overwritten.
- **A held `Shatter`'s shards live in the adorner layer.** Reason: a held effect lives long enough for its block to be scrolled, resized or scaled by a `Viewbox`, which overlay shards in window coordinates do not follow ("`MorphGlyphs`' pieces live in the adorner layer, not the overlay layer"). They are not clipped, since a `TextBlock` clips to its bounds and the shards fly out of them. One that is not held stays on the overlay layer, where it is gone before any of that matters.
- **A held `Shatter` reads the block's `Opacity` when the playhead enters it, and held fades do not compose.** Reason: the effect is created before the sequence plays, when the block may still be hidden, and it is timed from its creation rather than from where it is synced, so composing it would cut short the sequence's own fades.
- **A held `ReducedMorph.Instant` lasts 1 ms.** Reason: a timeline with no length has no before to seek back to.
- **Outline morphs do not overshoot.** A morphing pair moves and reshapes on `Tokens.Ease`, while unpaired characters keep `Tokens.EmphasizedEase` for their scale. Reason: an overshooting ease (`OutBack` in the standard tokens) drives the outline past its target shape and back, which reads as a wobble in the letter rather than a bounce. Rejected: `Tokens.EmphasizedEase` for the morph.
- **Recipes are factories that read the tokens at call time.** Each recipe call returns a new `AnimationBuilder` (a page recipe a new `PrestoPageTransition`) reading `Recipes.Tokens` when called; stateful recipes are methods returning the playing `Animation` or small bridge types. Reason: chaining `.Delay(…)` onto one call never touches another caller's copy, and replacing the tokens restyles later calls while builders already made keep their values. Rejected: shared static builders.
- **The families live in `Prebuilt`, the facade in the root namespace.** The catalog is in the bridge, one class per family in `MonacoLabs.Presto.Prebuilt`; `Recipes` (a forwarding facade), `Edge` and the markup extensions are in the root namespace. Reason: nearly every recipe names a bridge shorthand; a `MonacoLabs.Presto.Recipes` namespace cannot sit beside the `Recipes` type (CS0101), and root placement lets one `using` cover `Recipes.SlideIn(Edge.Left)` and the existing `presto` XAML prefix cover the extensions. Rejected: the namespace `MonacoLabs.Presto.Recipes`.
- **Entrances state from-values; every other family states to-values.** `Connected.DefaultAnchorMotion` is from-only for the same reason. Reason: a from-only entrance lands on the element's own resting values (a card resting at `Opacity` 0.6 lands on 0.6), and a `Motion` state rejects from-only values.
- **Entrances and exits are compositor-safe, with documented exceptions.** They use transform, opacity and per-property keyframes only, so they run through `AnimateOnCompositor` as well as `Presence` and `Animate.OnAttached`; `BlurIn`, `BlurOut`, `FlipIn`, `FlipOut`, `DepthIn` and `Develop` are UI-thread only. Reason: the compositor has no `RotateX`, `Perspective` or filters, and `DepthIn` moves what the UI thread adds to a layer's camera.
- **Every recipe takes the same optional arguments, and `stagger` is a bool.** `duration`, `delay`, `ease`, `distance` or `intensity`, and `stagger`, which delays each element by `Tokens.StaggerStep` after `delay`; another step is chained with `.Delay(Presto.Stagger(…))`. Interactions take no `stagger`, and `Dots` staggers itself. Reason: a `Motion` state applies to one element, and `Dots` staggers its batch by a sixth of an iteration. Rejected: `stagger` as a step value.
- **Every recipe carries its own reduced form.** Entrances and exits become short fades, attention blinks `Opacity` 1 → 0.6 → 1, loops are static, loading indicators become a slow `Opacity` pulse, and interactions keep color and shadow but drop travel and scale. Reason: loading pulses so a wait still shows; otherwise not recorded.
- **`Sheen` moves a gradient's points; it does not mask or translate a child.** Reason: a linear gradient's `StartPoint` and `EndPoint` compile to exact two-key-frame composition tracks (BRIDGE-THREAD-016/063), with no extra visual per bone, on any element with a solid fill. Rejected: a translated highlight child clipped by the bone, which needs a template part per bone and relies on rounded-corner clipping of children; an `OpacityMask` on the compositor, which Avalonia does not offer; a `CompositorScene` drawing every bone, which separates the bones from layout and allocates a brush per frame.
- **`Sheen`'s rest between passes is part of the travel.** The band runs on past the right edge by a third of the width. Reason: it keeps the animation to one plain tween per point, the shape that compiles exactly. Rejected: `LoopDelay`, a requirement on the compositor path only to make a pause.
- **`Sheen`'s highlight is the base raised in OKLCH lightness.** By 0.06, clamped, unless `highlight` is given. Reason: skeleton bones are a step off their background on either theme, lightening them reads correctly on both, and a perceptual space keeps the step even across hues. Rejected: a white overlay at fixed alpha, which one brush cannot express and which washes out light bones.
- **`Sheen` sweeps a fill that is not a solid color from gray.** Reason: a gradient or image bone is a styling slip. Rejected: throwing, which a style setter turns into a crash at template time.
- **`Sheen` replays on `Bounds` under `OnAttached`.** Reason: an attach comes before the first layout, when the element has no size to travel, and the points are absolute. Rejected: relative points, which tilt the band differently on every element and cannot give it a width in DIPs.
- **The recipe is called `Sheen`, despite the `Shine` control.** Reason: `Shine` is a control that draws a glint and `Sheen` a loading recipe. Rejected: `Sweep`, which reads like `MaskSweep`, the technique `Sheen` replaces for bones.
- **Loops ease with `InOutSine`, not the token ease.** `Loops` and `Loading` iterate over twice `Long` with `InOutSine`, the spins linearly. Reason: the token ease would stall a loop at each turn.
- **`DepthIn` animates what the scene adds, not the layer's shorthands.** Its values are two internal attached amounts that `Parallax` adds to the layer's own offset and scale, at rest 0. Reason: a finished `Presence` arrival is not reverted, so an animation of `"Y"` or `"Scale"` would hide the scene's base for good, and the camera may move while the entrance plays. Rejected: reverting the entrance when it lands, which jumps by whatever the camera did meanwhile and needs a rule of its own in every trigger.
- **`DepthOut` animates the shorthands.** Reason: it usually plays on a ghost, which is no layer, and the element is gone or hidden when it ends, so nothing is left frozen; `Y`, `Scale` and `Opacity` also run on the compositor.
- **Every layer starts enlarged, far ones too.** Reason: a layer that started smaller would show its edges inside the frame until it landed. The travel does have a direction: near layers rise and far ones drop. Rejected: shrinking far layers, as a camera moving in depth would.
- **`KenBurns` pans by moving the origin of its zoom.** Reason: a scale of at least 1 about a point inside the image can never uncover an edge, and it needs no size, so it can start before the first layout. The cost is that the compositor, which takes the origin as fixed, cannot play it. Rejected: `X` and `Y` computed from `Bounds`.
- **The image recipes follow their families and have no markup extensions.** `Colorize` is an interaction, `Develop` an entrance that also fades in over `Long`, and `FlashTint` an attention recipe that sets `TintColor` with a zero-duration tween; reduced, `FlashTint` keeps the attention blink and `Colorize` its color change. Reason: interactions keep color when reduced like the others; no family has an extension for every recipe (`Grow`, `Dim`, `FlipIn`, `Pulse` have none).
- **`Typewriter` reads the reduced flag at call time.** It plays `Fade` on the whole block when reduced instead of using `WhenReduced`; `CountUp` uses `WhenReduced`. Reason: `Typewriter`'s reduced form animates the block rather than the split characters.
- **`Typewriter` stays the code-first form.** It keeps returning an `Animation` on a laid-out block, with `CharCascade` as the trigger form. Reason: rebuilding it on the retargeting machinery would change its return type.
- **A `DigitRoll` is state, and `RollDigits` plays it.** It pairs its characters with the code the block form uses. Reason: content that draws its own text cannot embed a block or a control, and one verb for both keeps their timing and reduced form alike; it lives in the bridge because the recipe's defaults come from `Recipes.Tokens`. Rejected: a drawing control; a `MotionValue` of the number, which counts through the values between.
- **`MorphIcon` cuts icons finer than `MorphTo`.** It flattens curves in steps of 1/64 of the icon's box and samples 48 points per box length. Reason: `MorphTo`'s defaults (3-unit steps, .33 points per unit) suit display text; on a 24-unit icon they cut corners on the first frame and left an overlap with the exact check of only 0.82 to 0.91 on the last, against 0.99 at the finer setting, so the swap to the exact geometry does not show. A frame costs 10 to 58 µs and about 1 KB.
- **`MorphIcon` always pairs contours of a filled icon, and outlines a stroke of several figures.** Reason: `MorphTo` morphs two single figures as an open polyline, which shrank a filled play icon midway and notched the check, and closes every figure when there are several, which ended a stroked copy icon on a triangle instead of a check. A stroke between two single figures stays a stroke, since a chevron then stays a clean line.
- **`MorphIcon` fits by default.** Reason: `Draws.Check` sits in a 20-unit box and icon sets use 16 or 24. `fit` is an option because icons of one set already share a box, where scaling a small check up to the first icon's bounds would be wrong.
- **The icon's hold is `holdDuration`.** Reason: it is milliseconds, while `hold` in `WriteIn`, `MorphGlyphs` and `Shatter` is a `bool` that keeps the effect seekable. `{presto:MorphIcon}` calls it `HoldDuration` to match.
- **An icon morph called again carries on from where it stands.** Reason: a second copy while the check shows should keep it there rather than replay it, and a toggle flipped back mid-morph should turn around rather than jump.
- **`MorphIcon` keeps its nearest-icon rule.** However it ends, it lands on the icon nearer to its progress. Reason: a path cannot rest between two icons, and a revert seeks to 0 first, so it lands on the starting icon with no special case.
- **Cleanup runs from the timer's end hook as well as `OnComplete`.** `MorphIcon`, `RollDigits`, `ThemeReveal`, the text recipes that are not held and `Pane` (BRIDGE-ACCORDION) let go through one internal helper, `ReleaseWhenEnded`, which hooks both and does the work once, from whichever comes first, told whether the timer was reverted. It is added after an `OnComplete` already set. Reason: the end hook also runs on a cancel, a revert, a muted complete and one whose `OnComplete` the caller replaced, which `OnComplete` misses; `OnComplete` runs first when a recipe completes, also one synced into another timeline, so a handler the caller adds to it finds the recipe let go; and each recipe had a run-once release of its own. Rejected: the timer's revert hook, which misses a cancel and keeps the timer from being released to its scope; a disposable bag that each recipe fills, since the bugs were a missed way of ending, not a forgotten subscription.
- **Canceled means the new value, reverted means the old one.** Reason: a recipe that changes what is shown cannot rest halfway, so a cancel settles on what it was heading for, and a revert puts back what was there, as every tween does. A text set from outside meanwhile wins over both. `MorphIcon` differs on a cancel, by its nearest-icon rule. A canceled `Shatter` leaves the block's `Opacity` where it stands, as any canceled fade does, and so do a reduced `WriteIn` and `Typewriter`; the reduced crossfade goes to the block's own, since the new text has to be readable. Rejected: leaving a canceled recipe's pieces in place for the app to clean up, which it cannot, as they are internal.
- **`RollDigits` builds its own column row.** It builds clipped columns inside one `InlineUIContainer`, with margins from the first line's metrics so the line box matches the plain text, and rolls straight from old to new. Reason: a `TextSplitter` piece holds a single glyph and cannot gain or lose a column; without the margins Consolas drew 3 px taller on desktop. Rejected: `TextSplitter`; counting through the values between, as `CountUp` does.
- **`Reflow` is a `Layouts` family of its own and takes no `stagger`.** Reason: the `Interactions` family's "short, reduced keeps color" shape does not fit, and a stagger makes the delay per-target, which `LayoutMotion.From` rejects. Rejected: placing it in `Interactions`.
- **`ArcFlight` reads the tokens, with Y's arc ease fixed.** Duration is `Tokens.Long` and the travel ease `Tokens.Ease`, read at the call as every recipe does; `arc` defaults to `InOutCubic` whatever the tokens. Reason: a flight across a view is the "large or deliberate move" `Long` is for, and the arc comes from the contrast between an ease-out travel and an in-out Y; each token set's ease is out-shaped or linear, so the path bends under all three. Rejected: `OutQuint` and 620 ms, the gallery's values, which would ignore `Recipes.Tokens` (the sample states its own duration); a parameter choosing which axis leads, since swapping `ease` and `arc` already does.
- **Page recipes are transform, opacity and scrim only.** They live in `Prebuilt.Pages`, return a new transition reading the tokens when called, and each but `PageBloom` ends with `duration` and `ease`. Reason: every key has a composition counterpart, so they run on the render thread while the UI thread builds the new page; and a recipe that could not be retuned had to be rebuilt by hand, both builders, to change one duration.
- **Page recipe shapes.** Each recipe is shaped for one relation between two pages: `PageFadeThrough` for peers with no order, `PageSharedAxis` for peers in an order, `PagePush` for parent to child, `PageCover` for a modal task, `PageSlide` for a continuous strip and `PageFade` for pictures and pages that share a layout. Reason: a transition says how two pages relate, so a set chosen by relation gives an app one default to keep per kind of navigation. The Desktop checks, at full speed and at 0.1×, kept the scrim strengths (0.2 for `PagePush`, 0.32 for `PageCover`) and the 30% split: each scrim rose evenly over the whole covered page with no seam at the edge of the page above, and no staged pair showed its two pages together.
- **Recipes mirror going back; the transition still reverses.** `PageSharedAxis`, `PageSlide`, `PagePush` and `PageCover` build their back pair through one helper that takes a direction sign, so the direction flips and the eases, durations and staging do not; `PrestoPageTransition` keeps reversing a pair that sets no back builders (BRIDGE-PAGES). Reason: a reversed ease-out is an ease-in, so the page returned to started slowly and stopped dead, and a reversed shared axis gave the entrance's timing to the leaving page. Mirroring is defined for a recipe that knows its own axis, but not for an arbitrary builder (function values, keyframes, scale). Rejected: changing the transition's default, which breaks hand-built pairs that rely on reversal; an automatic mirror that negates `X` and `Y`.
- **Page fades are linear and staged at 30%; travel takes the ease.** Where a recipe fades both pages while one of them moves, the outgoing page fades to 0 over the first 30% of the duration and the incoming one from 0 over the rest, both linear, while translation and scale run the whole duration on the ease. Reason: two readable pages never lie over each other, and the split is fade-through's, which already read well. Rejected: a crossfade the length of the travel, which showed text over text for the first 200 ms.
- **`PageFade` is a true crossfade.** Both pages fade at once over `Short`, linearly unless an `ease` is given, and the same pair plays going back. Reason: it is the recipe for pictures and pages that share a layout, where the overlap is the point and a staged fade would blink what the two pages share; and the same pair both ways keeps a given ease from playing backwards. Rejected: staging it like the others, which makes it a fade-through without the scale.
- **Shared axis is one movement.** Both sides of `PageSharedAxis` last the same duration, replacing the earlier `Short`/`Medium` ratio. Reason: the two pages are meant to move as one sheet, and different durations made the back direction give the entrance to the wrong page.
- **`PagePush` and `PageCover` darken the covered page with `Scrim`.** The scrim (BRIDGE-EFFECTS) rises for the whole duration on the travel's ease, and the page's `Opacity` is left alone. Reason: an `Opacity` of 0.6 showed whatever is behind the host through the page (on a light theme the page got lighter) and nothing separated two pages with the same background; and on the travel's ease the darkening follows how far the page above has come.
- **`PageCover` leaves the covered page still.** It gets the scrim and no transform. Reason: a scaled page uncovers the host's background around it, outside the scrim. Rejected: receding to 0.96 as a sheet does.
- **A reduced page side keeps `Tokens.Ease`.** Each reduced side is a `Short` fade on `Tokens.Ease` with no delay and no `Scrim`, whatever `duration` and `ease` the call gave. Reason: it is the crossfade every page recipe had before the page tokens, and a travel curve, a staged delay or a scrim has no meaning for a fade that short.
- **`PageBloom` is a page recipe whose origin is the last press.** It returns a `PrestoPageTransition` (a `ClipCircle` reveal, `IncomingAbove`); a tunneling `TopLevel` handler records the last press per window, a key press clears it and the bloom that uses it spends it; its tiles are the first `Panel`'s children. Reason: it inherits the take-over and revert rules of the page recipes, and a transition is handed only the two hosts. Rejected: a transition type of its own; a colored disk over the old page.
- **A bloom puts the children of an unfinished rise back first.** The last rise of each panel is kept in a weak table and reverted unless it completed. Reason: a rise ends at the values it finds, so a page opened again mid-rise kept its children at the opacity they stood at, which was 0 before they had started. Rejected: ending at an opacity of 1, which loses an opacity the app set.
- **`PageBloom`'s reduced exit lands at once.** Its `WhenReduced` sets `ClipCircle` to 1 with zero duration. Reason: the exit only finishes an interrupted circle, and a growing circle is the motion reduced motion opts out of; the incoming page's fade is the whole reduced transition. Rejected: keeping the exit exempt from BRIDGE-RECIPES-007.
- **`PopoverIn` predicts the facing edge from the placement.** It reads `Popup.Placement`, flipped by measured fit; a `Center` placement does not slide. Reason: nothing reports a constraint flip, and at open the placed rects do not exist yet. In a right-to-left popup the boxes are compared mirrored, since the presenter's `X` runs mirrored too.
- **Random recipes are seeded.** `Scatter`, `Gather` and `Fall` take an optional `seed`; with one, the target at each index draws from a fixed position of that seed's stream, so the values do not depend on how often the builder was played, and without one they draw from the shared generator. `X` and `Y` are drawn independently, so `Scatter` fills a square. Reason: reproducible tests, and a replay that looks the same. Rejected: one generator consumed across plays, which would give a second play new values.
- **`Wave` steps by index, not by line.** Reason: it is a loop recipe used on any batch, and on a split line the index is reading order. A multi-line wave can chain `.Delay(TextSplitter.StaggerByLine(…))`.
- **Recipes vs. not.** `Scatter`, `Gather`, `Fall`, `Wave` and `MorphText` are recipes because each is a reusable verb on any batch or block; `TextPath` is layout, not motion (it holds state, has no duration and is driven by other animations), and `SplitFlap` is a control that owns per-cell state and draws tiles a `TextBlock` cannot. A "slam" entrance is `PopIn(scale: 2.5)`. Rejected: `Recipes.Slam`, a `Recipes.AlongPath` builder.
- **`MorphText` pairs by k-th occurrence, case-sensitive unless `ignoreCase`.** Pairing is in reading order. Reason: it is deterministic and cheap, reading order keeps letters from crossing needlessly, and `ignoreCase` lets "Listen" → "Silent" pair the `L`. Rejected: nearest-slot matching, which is order-dependent and costs O(n²) for little visual gain.
- **`MorphText` follows `RollDigits`' lifetime rules.** It returns the playing `Timeline`; a second call on a block still morphing completes the first; it reads the reduced flag at call time and, when reduced, crossfades the block (`Opacity` to 0, set the text, back from 0, `Tokens.Short` each). Reason: one consistent rule for stateful text recipes (BRIDGE-RECIPES-064, the `Typewriter` decision).
- **`MorphText` FLIPs over `SlotOf`.** It captures the old slots, sets the new text, lays the block out, splits it and starts each paired piece at its partner's old slot, corrected by how far the block moved in its window (a centered title moves as its width changes). Ghosts are snapshots in the overlay layer, as `Presence` exits leave. Reason: nothing is measured offscreen, and the old split is gone before the new one exists. Rejected: `TextSplitter.Measure(block, text)`, a second layout path that would have to match the real one.
- **`MorphText` starts every part at once and seeds `explode` with 0.** Ghosts scatter and new letters pop in as the paired ones fly. Reason: a child placed later on the timeline does not write its from-values before it starts, so a delayed `PopIn` would show its letter at rest until then; the fixed seed makes the same pair of texts burst the same way on every play, as the seeded recipes do.
- **`MorphText` holds the block's width instead of surviving a re-split.** Reason: the morph plays on the pieces of one split, so a new width would end it (-150), and split letters measure slightly differently from shaped text, so a block sized to its text re-split on its own. A morph lasts `Tokens.Long` plus a hold, so delaying a container resize until it ends costs little. Rejected: rebuilding the morph over the new pieces with `KeepTime`, which would replace the `Timeline` `MorphText` returned.
- **`WriteIn` and `MorphGlyphs` fade when reduced.** `WriteIn` fades the unsplit block in and `MorphGlyphs` crossfades it as `MorphText` does, or with `ReducedMorph.Instant` sets the text at once. Reason: tracing and reshaping letters are large continuous motions, which is what reduced motion opts out of, and a ticking counter that crossfades every second flickers.
- **The glyph recipes end as plain text.** `WriteIn` plays on outline pieces and unsplits when it completes; `MorphGlyphs` unhides its moving characters and removes its pieces. Reason: outline pieces draw unhinted geometry that differs slightly from the block's rendering at small sizes; the swap is invisible at display sizes and keeps text selectable and accessible at rest (BRIDGE-GLYPHS).
- **`WriteIn` thins its stroke away as the fill comes in.** Reason: the stroke widens the letters by its thickness, so dropping it with the fill makes the swap to plain text invisible. Its thickness follows the font size so the trace reads alike at any size. Rejected: a `strokeThickness` argument nobody asked for.
- **`WriteIn` traces outline fonts only.** Reason: outline tracing then filling is a recognized style on its own; a single-line font can come later through `TextOutline` with open contours.
- **`MorphGlyphs` pairs by position, from the end for numbers and numerals.** Both texts pair from the end when both parse as numbers in the current culture, or both consist only of decimal digits, white space and punctuation with at least one digit. Reason: it is the digit-clock and label-to-icon morph, where position is the meaning, and aligning numbers on the end keeps a counter's units column in place as it gains a digit. Characters without a partner grow from or collapse into their slot's center, and pairs without an outline (emoji, color glyphs) crossfade, so one such character never breaks the effect. A clock string (`120:00` → `99:59`, `9:59` → `10:00`) is a number in meaning but not to `double.TryParse`, and from the start it would pair `1` with `9` and `:` with `5` and morph every character. Rejected: `MorphText`'s grapheme pairing, which would fly the digits of a counter sideways; `TimeSpan` parsing (`120:00` fails as hours); a caller-supplied alignment parameter, since the rule covers clocks, counters and scores without one.
- **The reduced form of `MorphGlyphs` is a per-call choice, `ReducedMorph`, defaulting to `Crossfade`.** Reason: on one page a counter wants `Instant` and a button label wants the crossfade, so it belongs to the call, not to `Tokens` or `Defaults`. An enum reads at the call site (`reduced: ReducedMorph.Instant`) and leaves room for another form. Rejected: a bool `instant` (reads as the full form being instant); detecting ticking from call frequency (magic, and the first tick still flickers); making `Instant` the default (a label swap with no transition loses the change cue the crossfade gives).
- **`{presto:MorphGlyphs}`' `MorphBlank` is an option, on by default.** Reason: growing glyphs out of empty text is a legitimate effect. Tempo's start label hides while it is empty, so a morph into or out of nothing is wasted there, and that is a property of the label, not of the morph.
- **`{presto:MorphGlyphs}` sets rather than morphs a first value and any value while the block is not loaded.** Reason: the first value is the text the view starts with, and an unloaded block has no layout to read slots from, so a morph would only flash. It keeps no state of its own: it completes the running morph through the recipe's per-block table, which also completes it on detach (-096), so one action instance shared by a style serves every block. Rejected: a per-target table and detach handler in the action (duplicates the recipe's).
- **`MorphText` keeps its crossfade.** It is a title effect, not a ticking one, and nothing has asked for an instant form. Adding the same parameter later is additive.
- **`MorphGlyphs` hides a character in the block with a transparent `Run`.** The block's text is laid out as `Inlines`, each hidden grapheme a `Run` whose `Foreground` is transparent, and restored by clearing `Inlines` and writing `Text` with `SetCurrentValue`. Reason: `GlyphRecipeTests.HidingACharacterKeepsTheBlocksLayout` pins that Avalonia shapes runs differing only in brush together, so Inter's `12:30` with its `3` hidden keeps every glyph, position and the raised `colon.case` of the plain text (BRIDGE-GLYPHS-017). Rejected: an `OpacityMask` with transparent rectangles over the moving slots, the fallback had the runs broken shaping, which would also clip ink a neighbor overhangs into a hidden slot.
- **`MorphText(shape: true)` pairs leftovers by nearest slot.** Matched letters keep their grapheme pairing (-074); only the letters it leaves over morph, each new one into the nearest old one. Reason: grapheme pairing already decides who flies; nearest-first among the rest keeps morphs short, and the counts are small. Without `shape` nothing changes, so existing callers keep the ghosts.
- **A detached text morph completes.** The block's `DetachedFromVisualTree` completes whatever morph is running on it. Reason: the overlay ghosts, the split and the width hold are released only when it ends, and a detached morph paused under the default `WhenDetached` and stranded them (Tempo's Focus/Stats swap left the overlay host behind, and had to complete its morphs on unload); these recipes mean "change the text", so the end is the state to keep. Rejected: reverting, which would bring back the old text; pausing and cleaning up only.
- **A text morph on a detached block completes at once.** Reason: a detached block's animations pause (`WhenDetached.Pause`) before their first frame, so a split morph would hold the block split and blank until it returned, and -096 only catches a block that leaves while one plays. Rejected: deferring the morph to the next attach, which would replay a stale change.
- **The text effects share one running table.** A call to `MorphText`, `MorphGlyphs`, `WriteIn`, `Shatter`, `Typewriter` or `RollDigits` completes whichever is running on the block; `MorphText` and `WriteIn` also share the split, the ghost snapshots and the width hold, while `MorphGlyphs` hides characters in the unsplit block and plays in its adorner layer. Reason: a block can host one split or one set of hidden characters at a time, and one rule for re-entry (-079) is easier to reason about than three.
- **`MorphGlyphs` hides characters in the block instead of splitting it.** Reason: a character that stays must look exactly like the plain text, and only the block's own layout achieves that; any split shapes each piece alone, which drops Inter's raised colon and kerning and turns a stay into an unhinted outline. Rejected: keeping the split and making stays text pieces, which still drops the colon's `calt` and kerning; shaping whole lines inside the splitter, a rewrite of every split user's slot model for one recipe.
- **`MorphGlyphs`' pieces live in the adorner layer, not the overlay layer.** Its canvas adorns the block. Reason: the adorner layer applies the adorned element's transform, so a morph in a scaled `Viewbox` or under a `RenderTransform` lines up with the text it replaces, where overlay ghosts were placed in window coordinates at snapshot size. Pieces skip layout rounding, which would shift them by up to half a pixel that the scale magnifies. A block with no adorner layer completes at once, as a detached block does (-098). Rejected: the overlay layer (wrong under scale); a decorator wrapped around the block (it would change the visual tree the app built).
- **`MorphGlyphs` reads slots and outlines from the block's `TextLayout`.** Slots come from `HitTestTextRange` per grapheme and outlines from the glyphs the layout shaped for it (BRIDGE-GLYPHS). Reason: they are what the block draws, in context and with its features, so the end swap from piece to text cannot jump. Rejected: shaping each grapheme alone, where the colon hop came from.
- **Equal `MorphGlyphs` pairs stay, with no opt-out.** A stay needs the same grapheme and the same window position within 0.1 DIP on each axis; otherwise the pair slides. Reason: morphing a glyph onto itself in place shows nothing but the hinting swap and the context loss, so no caller wants it; tabular and end-aligned texts lay equal characters out at identical positions while a centered or proportional block shifts them, and a stay shows its new position from the first frame, so a moved stay would jump. 0.1 DIP absorbs the window-origin correction's float noise. Rejected: an opt-in `keepEqual` flag, which would leave the default broken for clocks; comparing graphemes only (a centered block's equal characters would jump); comparing slots in block coordinates (a centered block moves in its parent as its width changes).
- **`MorphGlyphs`' leaving characters are outlines, not snapshots.** Reason: a vector piece filled with `Foreground` costs no bitmap and stays sharp at any scale. Characters without an outline (emoji, color glyphs) draw as text pieces in the block's font. Rejected: keeping `Snapshots.Snapshot` ghosts.
- **An outside `Text` write ends a `MorphGlyphs`.** The morph watches `Text` and completes on any write it did not make, ending on that text. Reason: the morph would otherwise end on its own text and overwrite a binding's newer value.
- **A split that is about to be redone ends the recipe that made it.** The splitter has an internal callback that runs in place of its re-split, and `WriteIn`, `Typewriter` and `MorphText` set it to end the running effect: completed, or reverted when it is held (-150), as `MorphGlyphs` ends on an outside `Text` write (-103). `TextSplitter.Refresh` still splits, since nothing refreshes a recipe's splitter. Reason: the pieces the effect plays on are about to go, which paused it and left the block in pieces, and the one place every re-split goes through covers text, font, direction and width with no second split to throw away. Rejected: carrying on over the new pieces, since the recipes return their timeline and building it again would replace the handle the caller holds; listening for `Text` in each recipe, which misses the font and the width. Accepted: a `Typewriter` completes when its window is resized while it types.
- **Shards are `Path` controls on the overlay layer, not particles.** Reason: shards need the text's fill and must be seekable and reversible to re-form, which ordinary tweens give and render-thread particles do not (`FromGeometry` is white-only and the scene cannot draw geometry). Rejected: rasterized shard particles.
- **A canvas in the overlay layer is placed through the top level.** The block's origin goes from the block to the window and from there to the layer's `VisualLayerManager`, which the layer fills and which has its size before a layer made by the call is laid out, and every canvas and `RollDigits`' row flow left to right, the columns in the order the text draws its characters. Reason: Avalonia's `TranslatePoint` straight between two visuals is right only when one holds the other, so where a mirror or a scale lies between the block and the layer it gave a wrong point; a layer made by the call has no width of its own to mirror about yet; and slots are measured from the block's left edge, which a mirrored canvas would count from the right.
- **`Shatter` is the vector `Scatter` and ends as an exit.** It plays `Scatter` itself on the shards, so `distance`, `spin`, `seed` and `duration` mean what they mean there, and it hides the block with a 1 ms `Opacity` tween rather than `Timeline.Set`, because a reversed timeline that ends at 0 leaves a `Set` at 0 applied. Played forward, the block stays at `Opacity` 0 as `Scatter` leaves an element; reversed, the shards re-form and the block shows again. Reason: an exit that brought the text back would undo itself, while the reversed timeline gives the re-form. Its reduced form fades the block out, since shattering is the explosive motion reduced motion opts out of. Rejected: restoring the block when played forward.
- **`Shatter` takes its duration as an optional parameter before `hold`, as `WriteIn` does.** The shipped signature changes, with a `*REMOVED*` line and a compatibility suppression, as this release already did for `hold`. Reason: an effect added to a timeline should know its own length rather than have the caller measure it; breaking changes between previews are allowed (ARCHITECTURE decisions). Rejected: an overload, since the repo's precedent before 1.0 is one optional parameter.
- **`Scatter`'s opacity gets its own ease.** `Opacity` tweens over the whole duration with `Tokens.Ease` while the flight keeps `Tokens.EmphasizedEase` or the caller's `ease`, and `Gather` mirrors it. Reason: under `OutBack(1.7)` the eased opacity reached 0 at about 37% of the span and overshot below it, and under `MotionTokens.Expressive` (an elastic ease) it blinked back in, so the shards of a shatter vanished a third of the way through their flight. Rejected: only adding a duration to `Shatter`, which would leave a shatter lopsided forwards and backwards.
- **`MorphText` shatters only on outline splits.** Its leftover old letters become shards only with both `explode` and `shape`, `shape` being what splits the morph into outlines. Reason: the proposal ties shards to outline splits, and without `shape` existing `explode` callers keep their snapshots. Rejected: a further `shards` parameter.
- **Shards are not capped per glyph.** Measured headless in Release on the default font: cutting takes about 0.5 ms a glyph at 72 px and 1.6 ms at 200 px for 8 shards, and fewer for more shards; a 24-character line at 72 px is about 190 `Path`s, a fraction of the controls the stress bench's UI-thread modes animate. A shard count above a glyph's triangle count already yields one shard per triangle. Reason: no cap was needed (proposal: cap only if the stress bench requires it).
- **`ThemeReveal` removes its pictures through the reveal's end callback.** They go in the turn the reveal completes, is canceled or is reverted, and when `surface` leaves the visual tree. A reveal that has completed is not reverted with them, which would cancel its `ThenOrCancel`. Reason: `Then` never resolves for an interrupted reveal, which left both snapshots on the overlay layer, the new one unclipped over the surface; the end callback needs no synchronization context and ends the reveal as page transitions end a host run ("A host run ends with its animation's end callback", BRIDGE-PAGES). Rejected: continuing on `ThenOrCancel`, used before: it removed them a posted job later, and without a synchronization context it threw once the pictures were up, so they stayed for good.
- **`ThemeReveal`'s pictures are drawn left to right, and the reveals map points through the window.** Reason: the pictures show the surface as the window does, so nothing in them is to be mirrored. Avalonia's `TransformToVisual` multiplies in the wrong order between two visuals of which neither is above the other, so it is wrong as soon as one is mirrored or scaled; from a visual to its ancestor, and back down, it is right. Rejected: mapping straight from `from` to the surface or the target, which are often siblings.
- **Motion tokens live in the library.** See BRIDGE-TOKENS.
- **Reduced motion is an app-set flag with a per-builder alternative.** See CORE-REDUCED.
- **`{presto:Reflow}` is the shorthand, and its reduced form is instant.** See BRIDGE-DECLLAYOUT.
- **One markup extension per family verb, with the exit form detected from the target.** See BRIDGE-MARKUP.
- **Reduced text reveals never split, and one attribute configures the block.** See BRIDGE-TEXTREVEAL.

## Non-goals

- Shared static builders, recipe registration by name, and timelines or keyframes authored in XAML (BRIDGE-ATTACH).
- A `stagger` on state recipes: a `Motion` state applies to one element.

## Open items

- `MorphText(explode, shape)` has no shard-count parameter (fixed at 8, BRIDGE-RECIPES-095; a `shards` parameter was rejected), so a shard-count control cannot drive a shatter-then-re-form morph: Glyph lab's Shatter panel runs `Shatter` at the slider's count and pops the next word in with `PopIn` rather than forming it from the shards.
