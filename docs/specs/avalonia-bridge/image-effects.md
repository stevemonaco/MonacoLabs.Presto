---
id: BRIDGE-IMAGE
title: Image effects and pixel transitions
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto.Controls
sources:
  - MonacoLabs.Presto.Avalonia/Controls/PrestoImageBase.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/FilteredImage.cs
  - MonacoLabs.Presto.Avalonia/Controls/ImageEffect.cs
  - MonacoLabs.Presto.Avalonia/Controls/ImageEffectDrawOperation.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/ImageTransitionDrawOperation.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/ImageTransition.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/ImageTransitionKind.cs
  - MonacoLabs.Presto.Avalonia/ColorMatrix.cs
  - MonacoLabs.Presto.Avalonia/Rendering/Skia/SkiaFilterCompiler.cs
types:
  - PrestoImageBase
  - FilteredImage
  - ImageTransition
  - ImageTransitionKind
tests:
  - FilteredImageTests
  - ImageTransitionTests
  - ColorMatrixTests
  - RenderBackendTests
  - AnimationBuilderBridgeTests
  - BridgeAllocationTests
  - ReferencePagesTests
  - PhotoViewerPageTests
  - SnapshotScalingTests
upstream: []
depends:
  - BRIDGE-BACKENDS
  - BRIDGE-SHADERS
  - BRIDGE-TARGETS
  - BRIDGE-HELPERS
  - BRIDGE-THREAD
  - BRIDGE-MOTION
  - BRIDGE-RECIPES
  - CORE-ANIMATION
  - CORE-BUILDER
  - CORE-EASES
---

# Image effects and pixel transitions

## Purpose

`PrestoImageBase` is an `Image`-compatible control (Avalonia seals `Image.Render`) that sizes, stretches and draws one image region through CSS-style color filters and three noise and block effects (`Ripple`, `Pixelate`, `Dissolve`), all plain styled properties that every Presto animation path can drive. `FilteredImage` is its concrete form and adds source swaps animated as a crossfade, dissolve, pixelate, ripple or wipe, or through a transition program (BRIDGE-SHADERS) that mixes the two images, and a `ShaderEffect` (BRIDGE-SHADERS) applied after every built-in filter, whose source program samples the filtered image as its `content`. `SpriteSheet` and `ImageSequence` (BRIDGE-FRAMES) derive from the base, so their frames are filterable. The image recipes `Colorize`, `Develop` and `FlashTint` belong to BRIDGE-RECIPES. Also specifies the image filter and effect methods of `PropertyBuilderExtensions` (`Brightness` through `DissolveSoftness`).

## Requirements

### Layout and drawing

- **BRIDGE-IMAGE-001** — The image controls shall measure and arrange exactly as `Image` does for the same source, `Stretch` and `StretchDirection`, sized by the source rect of the measured image.
  - Tests: `FilteredImageTests.MeasureAndArrangeMatchImage`
- **BRIDGE-IMAGE-002** — When there is no image to draw, the control shall measure to zero and draw nothing.
  - Tests: `ImageSequenceTests.NoFramesRendersNothing`
- **BRIDGE-IMAGE-003** — The base `Render` shall draw `SourceRect(CurrentImage)` of `CurrentImage`, placed by `Stretch` and centered within the bounds, through the filters and effects.
  - Tests: `FilteredImageTests.DefaultFiltersDrawExactlyAsImage`, `SpriteSheetTests.EachFrameDrawsItsCell`
- **BRIDGE-IMAGE-004** (inherited) — When the control's width or height is zero, drawing shall draw nothing.
  - Tests: `FilteredImageTests.AZeroWidthOrHeightDrawsNothing`
- **BRIDGE-IMAGE-086** — When an image's size is empty in either axis, the control shall draw nothing for it, in a filter or a transition, and rasterize nothing; a `Shader` transition shall sample it as transparent.
  - Tests: `ImageTransitionTests.AnEmptyDrawingTransitionsToAnImageInEveryKind`
- **BRIDGE-IMAGE-005** — When every filter and effect is at its identity value, the control shall draw the image plainly, pixel-identical to an `Image`, with no layer, whatever the noise tuning (`DissolveScale`, `DissolveSoftness`, `RippleScale`, `Seed`).
  - Tests: `FilteredImageTests.DefaultFiltersDrawExactlyAsImage`, `FilteredImageTests.IdentityEffectsDrawExactlyAsImageWhateverTheirNoise`
- **BRIDGE-IMAGE-006** (inherited) — The effect path shall be at identity when the composed matrix is the identity within 1e-6 per element, `Ripple` is 0, `Pixelate` is at most 1, `Dissolve` is at most 0 and, on a `FilteredImage`, `ShaderEffect` is null.
  - Tests: `FilteredImageTests.IdentityEffectsDrawExactlyAsImageWhateverTheirNoise`, `ColorMatrixTests.EachFactoryAtItsIdentityValueIsTheIdentity`, `FilteredImageTests.WithoutASkiaLeaseAShaderEffectDrawsTheBitmapUnfiltered`
- **BRIDGE-IMAGE-007** — When an animation returns every filter to identity, the control shall draw plainly again.
  - Tests: `FilteredImageTests.AnAnimatedFilterRendersBetweenFramesAndRevertsToTheLocalValue`, `FilteredImageTests.AnAnimatedDissolveBackToZeroDrawsPlainAgain`, `FilteredImageTests.AHoverOnSaturateReturnsToTheBaseValue`
- **BRIDGE-IMAGE-008** — A filtered draw shall still be subject to ancestors' opacity, clip and render transforms.
  - Tests: `FilteredImageTests.AncestorOpacityClipAndScaleStillApplyToTheFilteredLayer`
- **BRIDGE-IMAGE-009** — When the drawn region is part of the image and is scaled, the control shall inset the sampled rect by half a source pixel so neighboring cells never bleed into its edges, filtered or not. A region too thin for the inset shall be sampled at its middle.
  - Tests: `SpriteSheetTests.DefaultInterpolationKeepsNeighboringCellsOutOfTheFrameEdges`, `SpriteSheetTests.AFilteredFrameIsFilteredWithoutNeighboringCells`, `FilteredImageTests.AOnePixelCropDrawsPlainFilteredAndThroughASourceProgram`
- **BRIDGE-IMAGE-010** — A filtered `CroppedBitmap` over a `Bitmap` shall be filtered from its own region of the underlying bitmap only.
  - Tests: `FilteredImageTests.ACroppedBitmapIsFilteredFromItsOwnRegionOnly`
- **BRIDGE-IMAGE-011** — When a non-bitmap `IImage` (such as a `DrawingImage`) is filtered, the control shall rasterize it at the destination size times the render scaling, reuse the raster while the image, source rect, size and scaling are unchanged, and rasterize again when any of them changes.
  - Tests: `FilteredImageTests.ADrawingIsRasterizedOnceWhileFilteringAndAgainAfterAResize`
- **BRIDGE-IMAGE-012** — When a rasterized `DrawingImage` invalidates, the control shall drop its rasters and redraw from the new drawing.
  - Tests: `FilteredImageTests.ADrawingIsRasterizedAgainWhenTheDrawingChanges`
- **BRIDGE-IMAGE-013** — Every non-bitmap source drawn in one render shall keep its own raster, and a raster not drawn in a render shall be dropped once that render is over.
  - Tests: `ImageTransitionTests.TwoDrawingsAreEachRasterizedOnceThroughATransition`, `FilteredImageTests.ASubclassDrawsCellsThroughTheFilters`
- **BRIDGE-IMAGE-014** (inherited) — When the control detaches from the visual tree, it shall release every raster it holds.
  - Tests: `FilteredImageTests.DetachingReleasesTheRastersSoAReattachedDrawingIsRasterizedAgain`
- **BRIDGE-IMAGE-015** — A subclass overriding `Render` shall be able to draw any image region through the protected `DrawImage(context, image, sourceRect)`, which applies the control's own `Stretch`, `StretchDirection`, filters and effects.
  - Tests: `FilteredImageTests.ASubclassDrawsCellsThroughTheFilters`
- **BRIDGE-IMAGE-016** — When the backend does not support filter layers (BRIDGE-BACKENDS), a filtered draw shall draw the bitmap unfiltered and not throw.
  - Tests: `FilteredImageTests.WithoutASkiaLeaseAFilteredDrawDrawsTheBitmapUnfilteredAndDoesNotThrow`
- **BRIDGE-IMAGE-069** — When the control renders into an offscreen `RenderTargetBitmap` or snapshot, it shall dispose the draw operation immediately after the synchronous draw so the retained raster and native filters are released.
  - Tests: `FilteredImageTests.RenderingFilteredImageIntoAnOffscreenBitmapReleasesItsRasterRefCount`

- **BRIDGE-IMAGE-071** — At any render scaling, a filtered image shall draw at the same place and size whether or not its effect is identity, whatever its source (a bitmap of any DPI, a cropped bitmap or a drawing), and so shall the snapshot an interrupted transition starts from.
  - Tests: `SnapshotScalingTests.AFilteredDrawingDrawsWhereAndAsLargeAsItsPlainDraw`, `SnapshotScalingTests.AnInterruptedTransitionStartsFromThePictureThatWasOnScreen`

### Color filters

- **BRIDGE-IMAGE-017** — The color filters shall compose into one 5×4 matrix in the fixed order Brightness → Contrast → Saturate → Grayscale → Sepia → HueRotate → Tint → Duotone → Invert, whatever order they were set or animated in.
  - Tests: `ColorMatrixTests.ThenAppliesTheReceiverFirstAndComposeRunsBrightnessBeforeInvert`
- **BRIDGE-IMAGE-018** — `Brightness`, `Contrast`, `Saturate`, `Grayscale`, `Sepia`, `HueRotate` and `Invert` shall use the Filter Effects Level 1 matrices, except that `Saturate` uses the luminance weights 0.2126/0.7152/0.0722 so `Grayscale(a)` equals `Saturate(1 − a)`.
  - Tests: `ColorMatrixTests.FullStrengthFactoriesMatchTheSpecMatrices`, `FilteredImageTests.GrayscaleRendersTheSpecLuminance`, `FilteredImageTests.InvertTurnsRedCyan`, `FilteredImageTests.HueRotateMapsRedToItsSpecValue`
- **BRIDGE-IMAGE-019** — A `HueRotate` of 360 degrees shall be the identity.
  - Tests: `ColorMatrixTests.AFullHueTurnIsTheIdentity`
- **BRIDGE-IMAGE-020** — `Tint` shall map luminance onto `TintColor` (black stays black, white becomes the color), blended with the identity by its amount.
  - Tests: `ColorMatrixTests.FullTintMapsLuminanceOntoTheColor`, `FilteredImageTests.TintMapsLuminanceOntoTheColor`
- **BRIDGE-IMAGE-021** — `Duotone` shall map luminance onto the segment from `DuotoneShadow` (black) to `DuotoneHighlight` (white), blended with the identity by its amount.
  - Tests: `ColorMatrixTests.FullDuotoneMapsBlackToTheShadowAndWhiteToTheHighlight`
- **BRIDGE-IMAGE-022** — The amounts of `Grayscale`, `Sepia`, `Tint`, `Duotone` and `Invert` shall be clamped to 0..1; `Brightness`, `Contrast` and `Saturate` shall not be clamped.
  - Tests: `ColorMatrixTests.TheMixingAmountsClampToZeroThroughOneAndTheMultipliersDoNot`
- **BRIDGE-IMAGE-023** — Color matrix offsets shall be applied in normalized 0..1 units.
  - Tests: `FilteredImageTests.InvertTurnsRedCyan`
- **BRIDGE-IMAGE-070** — While the nine filter amounts are at their defaults, the control shall take the identity matrix without composing, the same matrix composing them gives; with any one amount off its default it shall compose and filter.
  - Tests: `FilteredImageTests.DefaultFiltersComposeExactlyTheIdentity`, `FilteredImageTests.AnySingleFilterOffItsDefaultStillFilters`

### Effects

- **BRIDGE-IMAGE-024** — The effects shall apply after the color matrix, in the order Ripple → Pixelate → Dissolve, each stage skipped at its identity value.
  - Tests: `FilteredImageTests.ColorFiltersApplyToThePixelsADissolveKeeps`, `FilteredImageTests.TheDissolveMaskIsNotPixelated`, `RenderBackendTests.AnImageEffectIsAMatrixRipplePixelateDissolveAndWipeChain`, `RenderBackendTests.AnImageEffectLeavesOutTheStagesAtIdentity`
- **BRIDGE-IMAGE-025** — `Dissolve` shall hide pixels where seeded fractal noise of feature size `DissolveScale` falls below a threshold that `Dissolve` moves from all kept (0) to all gone (1), with an edge `DissolveSoftness` wide.
  - Tests: `FilteredImageTests.AHalfDissolveKeepsSomePixelsAndClearsOthers`
- **BRIDGE-IMAGE-026** — When `Dissolve` is 1 or more, the image shall be fully transparent.
  - Tests: `FilteredImageTests.AFullDissolveIsTransparent`
- **BRIDGE-IMAGE-027** — The same `Seed` shall draw the same noise pattern, and a different seed a different one, for both `Dissolve` and `Ripple`.
  - Tests: `FilteredImageTests.TheSameSeedDissolvesTheSamePixels`, `FilteredImageTests.RippleMovesPixelsTheSameWayForTheSameSeedWithinTheDestination`
- **BRIDGE-IMAGE-028** — The dissolve mask shall be neither pixelated nor rippled.
  - Tests: `FilteredImageTests.TheDissolveMaskIsNotPixelated`
- **BRIDGE-IMAGE-029** — `Pixelate` shall draw uniform blocks `Pixelate` DIPs wide, aligned to the destination's top-left, each one nearest-sampled pixel of the image.
  - Tests: `FilteredImageTests.PixelateDrawsUniformBlocksFromTheTopLeft`
- **BRIDGE-IMAGE-030** — When the block size does not divide the destination, partial right and bottom blocks shall be opaque and sampled from inside the image.
  - Tests: `FilteredImageTests.PixelateDrawsPartialEdgeBlocksOpaque`, `FilteredImageTests.PixelateSamplesPartialEdgeBlocksFromInsideTheImage`
- **BRIDGE-IMAGE-031** — `Ripple` shall displace pixels by up to `Ripple` DIPs through seeded fractal noise of feature size `RippleScale`, at any render scaling.
  - Tests: `FilteredImageTests.RippleMovesPixelsTheSameWayForTheSameSeedWithinTheDestination`
- **BRIDGE-IMAGE-032** — A rippled image shall keep its edges opaque, sampling the image's edge for pixels displaced from outside it, and draw nothing past its destination rect.
  - Tests: `FilteredImageTests.RippleKeepsTheEdgesOpaque`, `FilteredImageTests.RippleMovesPixelsTheSameWayForTheSameSeedWithinTheDestination`
- **BRIDGE-IMAGE-033** (inherited) — `RippleScale`, `DissolveScale` and `DissolveSoftness` below 1e-3 shall be treated as 1e-3.
  - Tests: `FilteredImageTests.NoiseTuningBelowAThousandthDrawsAsAThousandth`

### Shader effect

- **BRIDGE-IMAGE-072** — `FilteredImage.ShaderEffect` shall apply after every built-in filter and effect, as the last element of the chain: a `ColorFilter` program shall map each pixel's color, and a `Shader` program shall keep the pixels by its alpha.
  - Tests: `FilteredImageTests.AColorFilterThatInvertsDrawsAsTheInvertPropertyDoes`, `FilteredImageTests.TheShaderEffectAppliesAfterTheColorFilters`, `FilteredImageTests.AShaderMaskHidesTheLeftHalfOfTheDrawnImage`, `RenderBackendTests.AnImageEffectIsAMatrixRipplePixelateDissolveAndWipeChain`
- **BRIDGE-IMAGE-073** — Setting `ShaderEffect` to an effect whose program is a `Blender` shall throw `ArgumentException` and leave the property unchanged, on `FilteredImage` and on `Distort`, which shares the property.
  - Tests: `FilteredImageTests.ABlenderProgramThrowsArgumentException`
- **BRIDGE-IMAGE-074** — A program's `p` shall be in DIPs from the top left of the drawn image's destination rect, and a `float2 size` it declares shall be that rect's size, whatever the effect holds for it.
  - Tests: `FilteredImageTests.AShaderMaskHidesTheLeftHalfOfTheDrawnImage`
- **BRIDGE-IMAGE-075** — While the control is attached, a change of a uniform of its `ShaderEffect` shall redraw it with the new value.
  - Tests: `FilteredImageTests.SettingAUniformRedrawsTheImage`
- **BRIDGE-IMAGE-076** — When the backend does not support filter layers, a draw with a `ShaderEffect` shall draw the bitmap unfiltered, as BRIDGE-IMAGE-016 does, and a source effect shall copy no pixels.
  - Tests: `FilteredImageTests.WithoutASkiaLeaseAShaderEffectDrawsTheBitmapUnfiltered`, `FilteredImageTests.WithoutASkiaLeaseASourceEffectDrawsTheBitmapUnfiltered`
- **BRIDGE-IMAGE-077** — When the `ShaderEffect`'s program is a source program (`uniform shader content;`, BRIDGE-SHADERS-040), the control shall fill the drawn image's destination rect through it instead of drawing the image, its `content` the image after the built-in filters and effects (the color matrix, `Ripple`, `Pixelate`, `Dissolve` and a transition's wipe), with `p` and `size` as BRIDGE-IMAGE-074 gives them.
  - Tests: `FilteredImageTests.ALensAfterGrayscaleDrawsGrayPixelsFromNearerTheCenter`
- **BRIDGE-IMAGE-078** — `content` sampled past the drawn region shall follow the effect's `TileMode` (BRIDGE-SHADERS-041), at the edges of a `CroppedBitmap`'s own region rather than its bitmap's.
  - Tests: `FilteredImageTests.ALensSamplingPastTheEdgeFollowsTheTileMode`, `FilteredImageTests.ALensOverACroppedBitmapSamplesItsOwnRegionOnly`
- **BRIDGE-IMAGE-079** — For a source effect, the control shall keep one source image per bitmap it draws (a `Bitmap`, the `Bitmap` under a `CroppedBitmap`, the raster of a non-bitmap source or a transition snapshot) and render scaling, retained by each draw operation, so its pixels are copied once while a uniform animates and again only for a new bitmap or scaling; a rasterized source reuses its raster (BRIDGE-IMAGE-011).
  - Tests: `FilteredImageTests.AnAnimatedUniformCopiesTheSourceOnce`, `FilteredImageTests.ADrawingWithALensIsRasterizedOnceWhileFiltering`
- **BRIDGE-IMAGE-080** — A source image not drawn in a render shall be dropped once that render is over, and every source image dropped when the control detaches, its copy released with its last draw operation.
  - Tests: `FilteredImageTests.ANewSourceIsCopiedAgainAndTheOldHolderDroppedAndDetachingReleasesThem`

### Animating the properties

- **BRIDGE-IMAGE-034** — Every filter and effect shall be an ordinary styled property that affects render, so `Animate`, builders, `Motion` states, bindings, style setters and `Revert` work on it unchanged; `Revert` restores the local value.
  - Tests: `FilteredImageTests.AnAnimatedFilterRendersBetweenFramesAndRevertsToTheLocalValue`, `FilteredImageTests.AHoverOnSaturateReturnsToTheBaseValue`
- **BRIDGE-IMAGE-035** — The builder methods (`.Grayscale(1)`, `.Dissolve(…)`, …) shall write the `PrestoImageBase` property key, the same as the indexer, so they animate every subclass of the base.
  - Tests: `AnimationBuilderBridgeTests.ImageFilterMethodsWriteTheIndexerKeysAndValues`, `AnimationBuilderBridgeTests.ImageFilterOverloadsWriteTheSameKey`, `AnimationBuilderBridgeTests.AFilterMethodAnimatesEveryImageOnTheBase`
- **BRIDGE-IMAGE-036** — `AnimateOnCompositor` naming a filter property shall throw `NotSupportedException`.
  - Tests: `FilteredImageTests.AnimatingAFilterOnTheCompositorIsNotSupported`

### Source transitions

- **BRIDGE-IMAGE-037** — `TransitionTo(source, transition)` shall set `Source` at once and return the `Animation` that moves the transition from the previous image (progress 0) to `source` alone (progress 1).
  - Tests: `ImageTransitionTests.ProgressZeroDrawsTheOldImageAndOneTheNew`
- **BRIDGE-IMAGE-038** — When the transition's `Builder` is null, the transition shall last 600 ms eased with `Eases.InOutQuad`; otherwise the builder's timing shall apply.
  - Tests: `ImageTransitionTests.WithoutABuilderATransitionPlaysSixHundredMillisecondsEasedInOutQuad`
- **BRIDGE-IMAGE-039** — While a transition runs, the control shall arrange to the incoming image, so the outgoing image never shows outside the incoming one's placement under any `Stretch`, including after an interruption.
  - Tests: `ImageTransitionTests.TheOldImageNeverShowsBesideANewOneOfAnotherAspect`, `ImageTransitionTests.AnInterruptedTransitionNeverShowsBesideANewImageOfAnotherAspect`
- **BRIDGE-IMAGE-040** — `Crossfade` shall draw the outgoing image opaque and the incoming one over it at opacity `p`, so an opaque pair never darkens mid-way.
  - Tests: `ImageTransitionTests.AHalfCrossfadeOfAnOpaquePairDoesNotDarken`
- **BRIDGE-IMAGE-041** — `Ripple` shall crossfade as `Crossfade` does while displacing both images by `PeakRipple · sin(π·p)` DIPs.
  - Tests: `ImageTransitionTests.AnOpaqueRipplePairNeverDarkens`, `ImageTransitionTests.BothImagesContributeMidway`
- **BRIDGE-IMAGE-042** — `Dissolve` shall draw the incoming image over the outgoing one with its `Dissolve` at `1 − p`, overriding the control's own `Dissolve`.
  - Tests: `ImageTransitionTests.AHalfDissolveShowsRedAndBluePixels`
- **BRIDGE-IMAGE-043** — `Wipe` shall draw the incoming image over the outgoing one behind a linear edge at `Angle` degrees (0 sweeping left to right) with an edge `Feather` wide, revealed by `p`.
  - Tests: `ImageTransitionTests.BothImagesContributeMidway`
- **BRIDGE-IMAGE-044** — `Pixelate` shall draw only the outgoing image before `p = 0.5` and only the incoming one from then on, with blocks of `1 + (PeakPixelate − 1)·(1 − |2p − 1|)` DIPs, and its edge blocks shall stay opaque.
  - Tests: `ImageTransitionTests.PixelateBlocksTheOldImageThenTheNewOne`, `ImageTransitionTests.APixelateTransitionNeverDarkensTheEdgeBlocks`
- **BRIDGE-IMAGE-045** — The control's color filters shall apply to both images during a transition, and its noise tuning (`Seed`, `DissolveScale`, `DissolveSoftness`, `RippleScale`) shall come from the control.
  - Tests: `ImageTransitionTests.ColorFiltersApplyToBothImagesMidTransition`
- **BRIDGE-IMAGE-046** — The control shall release the outgoing image and snapshot and draw the new source alone on transition completion, revert, cancellation (interruption), or detach, never prematurely when `TransitionProgress` crosses 1 during an overshooting ease or spring.
  - Tests: `ImageTransitionTests.CompletingReleasesTheOutgoingImage`, `ImageTransitionTests.SpringSourceTransitionCompletesWithOvershootWithoutPrematureRelease`, `ImageTransitionTests.CancelingOrMutedCompletionReleasesOutgoingAndDrawsNewSourceAlone`
- **BRIDGE-IMAGE-047** — When the transition's animation is reverted, the control shall snap to the new source and release the outgoing image.
  - Tests: `ImageTransitionTests.RevertSnapsToTheNewSource`
- **BRIDGE-IMAGE-048** — When a new transition starts while one is running, the control shall cancel the running animation and use a snapshot of the composite on screen, the size of the control, as the outgoing image, drawn filling the control with no color filters of its own.
  - Tests: `ImageTransitionTests.AnInterruptionStartsFromTheCompositeOnScreenAndEndsOnTheNewSource`
- **BRIDGE-IMAGE-049** (inherited) — When `TransitionTo` is given the current `Source` and no transition is running, it shall change nothing on screen and return an animation that only runs the transition's timing.
  - Tests: `ImageTransitionTests.TheSameSourceWithNoTransitionRunningChangesNothingButStillRunsTheTiming`
- **BRIDGE-IMAGE-050** — While `SourceTransition` is set and the control is attached, a change of `Source` from a non-null image, including through a binding, shall play that transition from the previous image.
  - Tests: `ImageTransitionTests.WithSourceTransitionAssigningSourcePlaysATransition`, `ImageTransitionTests.ABoundSourceChangeTransitions`
- **BRIDGE-IMAGE-051** — When `SourceTransition` is null, the control is detached, or the previous source was null, a `Source` change shall snap as `Image` does.
  - Tests: `ImageTransitionTests.WithoutSourceTransitionSourceSnaps`, `ImageTransitionTests.SettingSourceBeforeAttachDoesNotTransition`
- **BRIDGE-IMAGE-052** — `TransitionTo` shall not also trigger `SourceTransition` for its own `Source` write.
  - Tests: `ImageTransitionTests.TransitionToDoesNotAlsoPlayTheSourceTransitionForItsOwnSourceWrite`
- **BRIDGE-IMAGE-053** — When the control detaches mid-transition, it shall complete the animation and dispose the snapshot it held.
  - Tests: `ImageTransitionTests.DetachingMidTransitionReleasesTheOutgoingImage`
- **BRIDGE-IMAGE-081** — `Shader` shall play its `Effect` between the old and the new image over the timing: one draw shall fill the control's bounds through the effect's transition program (BRIDGE-SHADERS-044), its `from` the outgoing image as the control would draw it (placed by `Stretch`, or the snapshot filling the control after an interruption, BRIDGE-IMAGE-048), its `to` the incoming image at its placement, `progress` the transition progress clamped to 0..1, and `p` and `size` the control's bounds in DIPs.
  - Tests: `ImageTransitionTests.ProgressZeroDrawsTheOldImageAndOneTheNew`, `ImageTransitionTests.AMidwayWipeProgramShowsTheNewImageOnTheLeftAndTheOldOnTheRight`, `ImageTransitionTests.AnInterruptedShaderTransitionStartsFromTheSnapshot`, `ImageTransitionTests.TheOldImageNeverShowsBesideANewOneOfAnotherAspect`
- **BRIDGE-IMAGE-082** — Each image of a `Shader` transition shall be drawn through the control's filters and effects (BRIDGE-IMAGE-045) and a `ShaderEffect` that does not sample its source; a source `ShaderEffect` shall be left out while a `Shader` transition runs.
  - Tests: `ImageTransitionTests.ColorFiltersApplyToBothImagesMidTransition`, `ImageTransitionTests.AShaderTransitionDrawsEachImageThroughTheShaderEffectUnlessItSamplesItsSource`
- **BRIDGE-IMAGE-083** — A `Shader` transition shall write `progress` into the copy of the uniform values its draw carries, never into the app's `Effect`, and while it runs and the control is attached, a change of one of the effect's uniforms shall redraw it with the new value.
  - Tests: `ImageTransitionTests.ATransitionUniformRedrawsAndProgressNeverReachesTheAppsEffect`
- **BRIDGE-IMAGE-084** — Where the backend does not draw the transition program (BRIDGE-BACKENDS-043), a `Shader` transition shall draw as `Crossfade` on the same timing (BRIDGE-IMAGE-040).
  - Tests: `ImageTransitionTests.WithoutShaderSupportAShaderTransitionDrawsAsACrossfade`, `ImageTransitionTests.AnUncompiledTransitionProgramDrawsAsACrossfade`
- **BRIDGE-IMAGE-085** — A `Shader` transition without an `Effect` whose program is a `Shader` declaring `uniform shader from;` and `uniform shader to;` shall throw `ArgumentException` when it begins: from `TransitionTo` before `Source` changes, and from setting `SourceTransition` to it, which leaves the property unchanged.
  - Tests: `ImageTransitionTests.AShaderTransitionWithoutATransitionProgramThrowsAndLeavesTheSourceUnchanged`

### ImageTransition values

- **BRIDGE-IMAGE-054** — `ImageTransition.Parse` shall accept a case-insensitive kind optionally followed by a duration in ms (invariant culture), eased with `Eases.InOutQuad`; the Avalonia XAML compiler shall use it for attributes and style setters, and the element form shall set the tuning.
  - Tests: `ImageTransitionTests.XamlGivesSourceTransitionAsAStringAStyleSetterOrAnElement`
- **BRIDGE-IMAGE-055** — When the string is empty, has more than two parts, or its first part is not the name of a defined kind (a number or a comma list included) or names `Shader`, which has no string form, `Parse` shall throw `FormatException`; a second part that is not a number shall also throw `FormatException`.
  - Tests: `ImageTransitionTests.ParseRejectsNumericUndefinedAndShaderKinds`
- **BRIDGE-IMAGE-056** (inherited) — `ImageTransition` shall compare by value.
  - Tests: `ImageTransitionTests.XamlGivesSourceTransitionAsAStringAStyleSetterOrAnElement`

### Accessibility

- **BRIDGE-IMAGE-087** — To automation, an image control shall have the role `Image`, and shall be a control and content element only while it has a name that is not blank, from `AutomationProperties.Name` or `AutomationProperties.LabeledBy`, one set or cleared later included. An `AutomationProperties.AccessibilityView` the app sets shall win.
  - Tests: `FilteredImageTests.OnlyANamedOneIsAnImageToAutomation`
- **BRIDGE-IMAGE-088** — Animated filters and a source transition shall raise no automation event, and a control in the middle of a transition shall be one image with no children.
  - Tests: `FilteredImageTests.AnimatedFiltersRaiseNoAutomationEvent`, `ImageTransitionTests.AutomationReadsOneNamedImageThroughATransition`

### Defaults

- **BRIDGE-IMAGE-057** — When none of the color filters and effects is set, `Brightness`, `Contrast` and `Saturate` shall be 1, `Pixelate` 1, and `Grayscale`, `Sepia`, `HueRotate`, `Tint`, `Duotone`, `Invert`, `Ripple` and `Dissolve` 0, so the control draws as `Image` does (Identity draws plain).
  - Tests: `FilteredImageTests.DefaultFiltersDrawExactlyAsImage`
- **BRIDGE-IMAGE-058** — When `TintColor`, `DuotoneShadow` or `DuotoneHighlight` is not set, it shall be white, black or white respectively.
  - Tests: `FilteredImageTests.AnUnsetTintColorIsWhiteAndAnUnsetDuotoneRunsFromBlackToWhite`
- **BRIDGE-IMAGE-059** — When `Stretch` or `StretchDirection` is not set, it shall be `Uniform` or `Both`, as `Image`'s own properties are.
  - Tests: `FilteredImageTests.AnUnsetStretchIsUniformInBothDirectionsAsImagesIs`
- **BRIDGE-IMAGE-060** (inherited) — When `RippleScale` is not set, the ripple noise shall have a feature size of 32 DIPs.
  - Tests: `FilteredImageTests.UnsetNoiseTuningDrawsAsItsDocumentedDefault`
- **BRIDGE-IMAGE-061** (inherited) — When `DissolveScale` is not set, the dissolve noise shall have a feature size of 24 DIPs.
  - Tests: `FilteredImageTests.UnsetNoiseTuningDrawsAsItsDocumentedDefault`
- **BRIDGE-IMAGE-062** (inherited) — When `DissolveSoftness` is not set, the dissolve edge shall be 0.1 wide.
  - Tests: `FilteredImageTests.UnsetNoiseTuningDrawsAsItsDocumentedDefault`
- **BRIDGE-IMAGE-063** (inherited) — When `Seed` is not set, the noise shall be seeded with 0.
  - Tests: `FilteredImageTests.UnsetNoiseTuningDrawsAsItsDocumentedDefault`
- **BRIDGE-IMAGE-064** (inherited) — When an `ImageTransition`'s `Kind`, or `TransitionTo`'s kind, is not given, the transition shall be a `Crossfade`.
  - Tests: `ImageTransitionTests.AnUnsetTransitionTuningPlaysAsItsDocumentedDefault`
- **BRIDGE-IMAGE-065** (inherited) — When `Angle` is not set, a `Wipe` shall sweep at 0°, left to right.
  - Tests: `ImageTransitionTests.AnUnsetTransitionTuningPlaysAsItsDocumentedDefault`
- **BRIDGE-IMAGE-066** (inherited) — When `Feather` is not set, a `Wipe`'s edge shall be 0.2 of the sweep wide.
  - Tests: `ImageTransitionTests.AnUnsetTransitionTuningPlaysAsItsDocumentedDefault`
- **BRIDGE-IMAGE-067** (inherited) — When `PeakPixelate` is not set, a `Pixelate` transition's blocks shall peak at 24 DIPs.
  - Tests: `ImageTransitionTests.AnUnsetTransitionTuningPlaysAsItsDocumentedDefault`
- **BRIDGE-IMAGE-068** (inherited) — When `PeakRipple` is not set, a `Ripple` transition's displacement shall peak at 20 DIPs.
  - Tests: `ImageTransitionTests.AnUnsetTransitionTuningPlaysAsItsDocumentedDefault`

## Invariants

- At rest (every property at identity, no transition running) the control draws exactly what `Image` draws.
- The internal transition progress is 1 whenever no transition is running; the outgoing image and its snapshot are held for the lifetime of the active transition animation and released on completion, revert, cancellation, or detach (never prematurely on `TransitionProgress >= 1` during overshoot).
- Each draw operation retains the raster or snapshot it draws, and the source image it samples, and the last holder disposes it, so the render thread never draws a disposed bitmap.

## Edge cases

- `Pixelate` at or below 1 and `Dissolve` at or below 0 are identity; a negative `Ripple` displaces the other way and is not identity.
- A `TransitionTo(null, …)` transitions to nothing: the outgoing image fades, wipes or dissolves away over an empty incoming.
- A `Source` change while a transition runs and `SourceTransition` is null does not start a new one: the running transition continues from its outgoing image to the new source.
- A `ShaderEffect` applies to both images during a transition, as the color filters do (BRIDGE-IMAGE-045), and a source effect samples each image through its own `content`, except during a `Shader` transition, which leaves a source effect out (BRIDGE-IMAGE-082); the snapshot an interrupted transition starts from already shows it, so it is not applied twice.
- A `Shader` transition from or to no image, or an image without a size (BRIDGE-IMAGE-086), binds only the other child, and the missing one samples as transparent. `from` and `to` are sampled past their placement by the effect's `TileMode`, so under the default `Clamp` an old image of another aspect extends its edges across the control; `Decal` leaves it transparent there, as `Crossfade` does.
- An `Effect` on a transition of another kind is ignored.
- Only `DrawingImage` invalidation is observed; another custom `IImage` re-rasterizes only when its key (image, source rect, size, scaling) changes.

## Threading and lifetime

- UI thread only: properties, transitions and `Render` run on the UI thread; a draw operation builds its filter chain on the UI thread, compiles it on the render thread the first time it draws, and owns the compiled chain, disposed with the operation.
- A transition is an ordinary `Animation` on the control (BRIDGE-HELPERS `Animate`) and follows its lifetime rules; detaching completes it.
- Each render takes a snapshot of the `ShaderEffect`'s uniform values on the UI thread, which the draw operation carries to the render thread. The control subscribes to the effect's `Changed` only while attached, and drops the subscription when the property changes, so an effect that outlives it does not hold it.
- A source effect's source images are made and swept on the UI thread; each draw operation retains its own and releases it when disposed, and the backend copies the pixels on the thread that renders (BRIDGE-SHADERS). A `Shader` transition's two images are source images too, kept and swept the same way.
- A `Shader` transition subscribes to its `Effect`'s `Changed` only while it runs and the control is attached, and drops the subscription when it is released. Its draw operation picks the program or the crossfade on the render thread, where the backend is known.

## Reduced motion

- Not affected directly: filters and transitions are ordinary property animations, so `ReduceAll` lands a transition at progress 1 at once and a `WhenReduced` alternative in a transition's `Builder` applies. The image recipes' reduced forms are BRIDGE-RECIPES's.
- A `ShaderEffect` applies under reduced motion; animations of its uniforms follow the engine's reduced-motion rules (BRIDGE-SHADERS).

## Allocation

- A running filter or effect tween holds the `double`-property budget on the managed side; native filters are created per render and are not budgeted.
  - Pinned by `BridgeAllocationTests.AnImageFilterTweenTicksWithinBudget`.
- A render with every filter amount at its default reads the nine amounts and builds no color matrix beyond the identity (BRIDGE-IMAGE-070); any other render composes nine matrices on the stack.
- A render with a source effect also allocates, per drawn image, the `content` child and its chain; the first draw of a source image allocates its pixel copy, and each draw operation's first draw its child (BRIDGE-BACKENDS Allocation).
- A render of a `Shader` transition allocates the `from` and `to` children with their chains, a copy of the effect's uniform values carrying `progress`, and the draw operation's layers; each image's pixels are copied once, as a source effect's are.

## Provenance

- No upstream counterpart. CSS `filter` chains are user-ordered; these properties compose in a fixed order so each can animate on its own.

## Decisions

- **Filters live on an `Image`-compatible base control.** A public abstract `PrestoImageBase : Control` re-exposes `Image`'s `Source`, `Stretch` and `StretchDirection` and draws through an unsealed `Render`; `FilteredImage`, `SpriteSheet` and `ImageSequence` derive from it, and each filter is a plain styled property that affects render. Reason: Avalonia seals `Image.Render`, `Visual.Effect` has no color-matrix effect and `IEffect` is not extensible; plain styled properties work with every Presto animation path without a composer, accessor kind or codec, matching `Image`'s surface makes swapping a rename, and frames get the filters too. Rejected: filter shorthands on arbitrary visuals (not expressible without shaders).
- **CSS filter names and semantics, plus Tint and Duotone.** The filters are the Filter Effects Level 1 set with its matrices and ranges, plus `Tint` (a monotone) and `Duotone`. Reason: an anime.js `filter: 'grayscale(1)'` ports one-to-one; Tint and Duotone are still affine, so they stay one matrix.
- **Filters compose into one matrix in a fixed order.** Brightness → Contrast → Saturate → Grayscale → Sepia → HueRotate → Tint → Duotone → Invert, whatever order they are set in. Reason: CSS chains are user-ordered but properties cannot be; a fixed order lets each filter animate on its own. Rejected: a CSS-syntax `Filter` string.
- **Saturate uses the `grayscale()` luminance weights.** `Saturate` uses 0.2126/0.7152/0.0722 rather than `feColorMatrix`'s rounded 0.213/0.715/0.072; `HueRotate` keeps the published matrix. Reason: so `Grayscale(a)` equals `Saturate(1 − a)` exactly.
- **Identity draws plain.** When every filter and effect is at identity, the image is drawn directly with no layer. Reason: effects are removed at rest.
- **Default filter amounts skip the matrix math.** Before composing, the control compares the nine filter amounts with their exact defaults (`Brightness`, `Contrast` and `Saturate` 1; `Grayscale`, `Sepia`, `HueRotate`, `Tint`, `Duotone` and `Invert` 0) and takes `ColorMatrix.Identity` when they all match; the three colors do not matter at amount 0. Reason: the effect is read on every render and by `IsFiltering`, and composing costs nine matrices, a `Sin`/`Cos` and eight 4×5 multiplications to arrive at the same bits. Rejected: a dirty flag across all 12 properties (more state for negligible gain over nine comparisons).
- **The draw interleaves the Skia lease with Avalonia's bitmap draw.** A custom draw operation leases the canvas to push the effect layer, releases it, draws through `ImmediateDrawingContext.DrawBitmap`, then leases again to restore. Reason: Avalonia's own sampling, interpolation mode and opacity apply to the bitmap, and ancestor opacity, clip and transforms still apply. Rejected: copying the bitmap into a cached `SKImage` drawn inside the lease (not needed; only a source effect copies, since its program samples an image child).
- **Source rects drawn from a `Bitmap` are converted to its pixels.** Avalonia's `DrawBitmap`, retained and immediate, hands the source rect to Skia as pixels with no DPI conversion, while the control computes it in DIPs, so a raster or snapshot made at 1.25 scaling drew from its top-left 80%. Every source rect drawn from a `Bitmap` (the bitmap and cropped-bitmap branches, plain or filtered, a raster, a snapshot) is scaled by the bitmap's DPI over 96. Rejected: copying into a 96-DPI bitmap as `VisualSnapshot` does, which costs a copy per raster.
- **The half-pixel inset leaves a sliver rather than nothing.** The inset is half a source pixel on each side, or less where that would leave under 1/256 of a pixel, which then starts at the part's middle. Reason: a sliver at a pixel's center samples that pixel, where a rect without a width draws nothing and, under a source program, has no surface to draw on. It starts at the middle rather than being centered on it because Skia's CPU raster truncates its filter weight to sixteenths, so a sample just short of a pixel's center takes a sixteenth of the pixel before it (measured: a magenta cell drew as `#EF0FEF`). Rejected: skipping the inset for thin parts, which brings the neighbors' colors back (BRIDGE-IMAGE-009).
- **An empty image is handled where the image is placed, not in the rasterizer or the compiler.** Reason: a destination without area has nothing to draw on any path, and one check there covers the raster, the shader child and their scales. Rejected: clamping the raster to 1 × 1 pixel, which avoids the exception but divides by a zero scale and samples a pixel that is not in the image.
- **Without filter layers, draw unfiltered.** When the backend does not support filter layers, the bitmap is drawn plainly. Reason: non-Skia backends and headless drawing must still show the image, and nothing should throw.
- **Native filters belong to each draw operation.** Each operation describes its effect as a filter chain (BRIDGE-BACKENDS), compiles it once, on its first draw, and disposes the compiled chain with itself, with no per-control cache. Reason: simplest ownership; the backend is known only once there is a context to draw into, and an operation that never draws has nothing to release. A cache is to be added only if per-frame native allocation shows up in measurement, and it has not. Rejected: compiling in the constructor, which would fix the backend before the context is known; compiling on every draw.
- **Non-bitmap sources are rasterized per draw and reference-counted.** A raster is keyed on image, source rect, destination size and scaling; rasters drawn in a render are kept, the rest dropped after it, and each draw operation retains its raster so the last holder disposes it. Reason: a transition's two images or a subclass's cells each keep their own raster instead of evicting one another every frame, and `Bitmap`'s ref-counted implementation is internal, so the render thread could otherwise draw a disposed raster. Rejected: one raster at the control's size.
- **Filters do not animate on the compositor.** `AnimateOnCompositor` naming one throws through the unknown-property path. Reason: filter values live in UI-thread render data.
- **The built-in filters, effects and transitions stay Skia built-ins; `ShaderEffect` is the shader path.** Dissolve, Pixelate, Ripple and the transitions use Skia's noise, displacement, matrix and blend filters. Reason: they need no program, and their output is pinned by tests. A user's own SkSL runs through `ShaderEffect`, and through `ImageTransition.Effect` for a swap. Rejected: rewriting the built-ins as SkSL programs.
- **Transitions take a program, rather than adding built-in kinds.** `ImageTransitionKind.Shader` runs the app's program with `from`, `to` and `progress`. Reason: the gallery's shader samples (Photo viewer, Shader lab) are where a handful of transitions (burn, swirl, ripple by distance) prove themselves first; kinds that earn it move into the library in a later change. Rejected: shipping a transition catalog now, ahead of any use.
- **A shader transition falls back to a crossfade.** Where the backend does not draw the program, the same draw operation draws the two images as `Crossfade` does, at the same progress. Reason: the swap must still happen where shaders are not supported, a crossfade is the neutral kind the others start from, and the backend is known only on the render thread, inside the operation. Rejected: drawing the new image at once, which loses the timing an app may await.
- **A shader transition without a program throws when it is set, not at the swap.** `TransitionTo` checks before `Source` changes, and `SourceTransition` checks in its coercion. Reason: a `SourceTransition` swap is often a binding update, where a throw would surface far from the line that made the mistake, and coercion runs before the value is stored, so the property keeps its old value, as `ShaderEffect`'s Blender check does. Rejected: throwing when a `Source` change begins the transition.
- **`progress` goes into the draw's copy of the values.** Each render copies the effect's snapshot and sets a declared `float progress` in the copy. Reason: an app's effect may be shared by several images or animated by the app, and writing `progress` into it would raise `Changed` every frame and leave the app's effect holding the transition's state. Rejected: setting `progress` on the effect each frame.
- **A shader transition's images carry the control's filters, and the `ShaderEffect` unless it samples its source.** Each child's chain is the image's own effect (BRIDGE-IMAGE-045), with a color filter or mask `ShaderEffect` last. Reason: a grade or mask then reads the same as in every other kind. A source effect would need its own `content` inside each child, which a chain cannot carry, so the filter compiler leaves it out (BRIDGE-SHADERS edge cases). Rejected: running the source effect over the transition's output, a second layer no sample asks for.
- **`Shader` is appended to `ImageTransitionKind` and has no string form.** Reason: the existing kinds keep their numbers, and a shader transition needs a program that a string cannot name. Rejected: parsing `"Shader"` into a transition that throws when it begins.
- **The host property is named `ShaderEffect`.** Reason: Avalonia's `Visual.Effect` (an `IEffect`) exists on every control and the bridge's `Blur` and `Shadow` shorthands write it, so a property named `Effect` would hide it. Rejected: `Effect`, the name the proposal first used.
- **`ShaderEffect` runs after the built-in filters.** Reason: a user's grade or mask applies to the image as the other properties left it, which is how the properties of a `FilteredImage` read. Rejected: a configurable position, which no sample asks for.
- **`content` is the filtered image.** A source effect's `content` is the image after the built-in filters and effects, which become the child's own chain. Reason: the image's properties read as one pipeline (`Grayscale`, then the user's effect), as `ShaderEffect` already runs after the built-in filters; an app wanting the raw bitmap leaves the built-in properties at identity. Rejected: the raw bitmap, which would make a grade vanish under a lens.
- **Source images are kept and swept as rasters are.** The control keeps one per bitmap and render scaling, marks those drawn in a render, drops the rest after it and all on detach, and each draw operation retains its own. Reason: the copy then survives every redraw of an animated uniform, a transition's two images each keep theirs, and the render thread never samples a released copy. Rejected: one source image per draw operation, which would copy the pixels every frame.
- **A `Blender` is rejected by the property's coercion.** A `ColorFilter` maps pixels as the `Matrix` element does and a `Shader` masks as `Dissolve` and `Wipe` do; a `Blender` combines two colors and has nothing to combine in a chain (it is for fills: `ShaderCanvas`, `Shine` and `CompositorScene.FillShader`, BRIDGE-SHADERS). Reason: coercion runs before the value is stored, so the throw reaches the line that set it and the property keeps its old value. Rejected: a changed handler, which runs after the value is stored; Avalonia's `validate` callback, whose `ArgumentException` cannot say why.
- **`size` is the layer's size, supplied by the filter compiler.** The Skia compiler sets a declared `float2 size` from the bounds the chain is compiled over, which for an image is its destination rect, as `p` is measured from its top left. Reason: the built-in elements' lengths are in that space too, and every filter-chain host gets the same rule with no code of its own. Rejected: leaving `size` to the user, whose value would lag layout.
- **Only `FilteredImage` hosts a `ShaderEffect`.** Reason: it is the filter-chain control the proposal names. Rejected: the base `PrestoImageBase`, for `SpriteSheet` and `ImageSequence` frames, which no sample asks for.
- **Each effect is also a standalone property.** `Dissolve`, `Pixelate` and `Ripple`, with their tuning, are properties of the image, not only transition kinds. Reason: a single image can be revealed or hidden through `Presence` without a second source.
- **One image-filter chain: color matrix, Ripple, Pixelate, Dissolve mask.** Stages at identity are skipped. Reason: the dissolve mask must be neither rippled nor pixelated; it was first drawn inside the layer and moved into the chain for that reason.
- **Pixelate samples nearest-neighbor from the destination's top-left.** It scales down and back up with nearest filtering over an input edge-extended by one block, cropped to the destination, with blocks in DIPs. Reason: each block is one sampled pixel rather than an average, edge extension keeps partial blocks opaque and inside the image, and image filters run in canvas-local space.
- **Ripple displaces by centered fractal noise.** The displacement scale is `Ripple` itself, not multiplied by render scaling, over an input edge-extended by `Ripple` DIPs and cropped to the destination. Reason: fractal noise is centered on 0.5, Skia already maps scale and noise through the canvas matrix, and edge extension and cropping keep the edges opaque and the ripple inside the image rect. Rejected: turbulence, which sums absolute noise and would shift the whole image.
- **Noise is seeded.** Reason: a dissolve is repeatable in tests and does not shimmer between frames.
- **Source swaps transition only when opted in.** `SourceTransition` plays on every `Source` change; without it, `Source` snaps. Reason: keeps `Image`'s default behavior.
- **`TransitionTo` returns the animation, and an interruption starts from the screen.** A change mid-transition snapshots the composite into a control-sized raster that becomes the outgoing image, drawn filling the control with no color filters, released on completion, revert or detach. Reason: the returned animation can be awaited, sequenced or reversed; starting from what is on screen avoids a jump, and the snapshot already shows the filters.
- **The incoming image draws over an opaque outgoing one.** Crossfade and Ripple draw the outgoing image opaque and the incoming at opacity `p`; Dissolve and Wipe mask the incoming over the outgoing; Pixelate switches images mid-way. Reason: an opaque pair never darkens mid-way (red → blue passes (128,0,128), not (64,0,128)). Rejected: fading both images symmetrically.
- **The control arranges to the incoming image.** Reason: the old image never shows beside a new one of another aspect, and Pixelate's mid-way switch cannot strand any of it; the cost is that a source of another aspect resizes the control when the transition starts. Rejected: resizing when it ends; watched on the slideshow with photos of two aspects, the early resize looks right.
- **Transition progress and the wipe stay internal.** Progress is an internal styled property (default 1) animated by an ordinary builder; the wipe is an internal field of the effect; noise tuning comes from the image, not `ImageTransition`. Reason: a user-set progress has no outgoing image to show, animating a styled property makes `Revert` return to 1 and release the outgoing image, and `MaskSweep` already wipes any element.
- **Subclasses draw through a protected `DrawImage`.** The overload taking an image and source rect is protected; the full overload stays `private protected`. Reason: the full overload exposes internal types.
- **`ImageTransition` has a string form through a static `Parse`.** A kind and an optional duration in ms, eased `InOutQuad`; a null `Builder` plays 600 ms. Reason: the Avalonia XAML compiler finds a static `Parse` for attributes and setters. Rejected: a type converter or markup extension.
- **`Parse` takes kind names only.** A number, an undefined name or a comma list throws `FormatException`. Reason: `Enum.TryParse` alone accepted them and an undefined value drew as `Crossfade`, hiding a typo.
- **A `Source` change mid-transition with `SourceTransition` null retargets the running transition.** It continues from its outgoing image to the new source rather than snapping. Reason: rapid source changes stay smooth. Rejected: snapping as BRIDGE-IMAGE-051 does at rest.
- **Exit ghosts do not carry pixel effects.** An exit cannot dissolve or pixelate; the documented route is to animate the live `FilteredImage`, await it, then remove it. Reason: the `Presence` exit ghost is a plain `Image` snapshot.
- **Tint defaults to white, Duotone to black and white.** An unset `TintColor` is white, and unset `DuotoneShadow` and `DuotoneHighlight` are black and white. Reason: a white tint is a plain monotone gray, and black-to-white duotone is the identity mapping of luminance.
- **Builder methods write the typed property key.** See BRIDGE-HELPERS.
- **`FilteredImage` cleanup hooks animation completion/cancellation, not `TransitionProgress >= 1`.** Release runs when the active transition animation ends (completes, is canceled or reverted: "One end callback ends an exit", BRIDGE-PRESENCE-EXIT), with `Render` clamping progress safely where Avalonia or Skia expect bounded ranges (`PushOpacity`, `Dissolve`, `Wipe`, and `Pixelate` block size). Reason: an overshooting ease (`Eases.OutBack`) or bouncy `Spring` crosses `TransitionProgress >= 1` mid-flight; releasing on the property change destroyed the outgoing image and snapped rendering before the animation settled. Rejected: releasing when `TransitionProgress >= 1` in `OnPropertyChanged`.
- **Offscreen draws dispose the operation when `operation.Rendered` is set.** `ImageEffectDrawOperation` records `Rendered` at the start of `Render` and makes `Dispose` idempotent; `PrestoImageBase.Draw` disposes it right after `context.Custom(operation)` whenever `Rendered` is true, replacing the control-local offscreen flag, and `Raster` carries a finalizer fallback suppressed when its reference count reaches zero. Reason: any external offscreen `RenderTargetBitmap` (such as a `Presence` exit ghost or `VisualSnapshot`) runs `Render` synchronously and never calls `Dispose`, whereas a control-local flag only covered `PrestoImageBase.Snapshot`. Rejected: keeping a control-local `_offscreen` flag or inspecting the `DrawingContext` concrete type.
- **An image the app does not name is left out of the automation tree.** Reason: only the app knows whether a picture carries meaning, and an image without a name tells a screen reader's user nothing but that it is there, once for every decorative picture. Rejected: showing every image, as Avalonia's `Image` does.

## Non-goals

- Filters on arbitrary visuals (BRIDGE-DISTORT draws a decorator's child through raster effects), a CSS-syntax `Filter` string, an image-level `Blur`, and transitions between content that is not an image.
- Pixel effects on `Presence` exit ghosts, which are plain snapshots.
- Compositor-thread animation of the filters.
- A public transition progress or a standalone wipe property (`MaskSweep` wipes any element).

## Open items

- BRIDGE-IMAGE-027 says a different `Seed` draws a different pattern, but `Seed` 0 (the default) and `Seed` 1 draw the same dissolve, pixel for pixel (found by `FilteredImageTests.UnsetNoiseTuningDrawsAsItsDocumentedDefault`, which therefore compares against 2); Skia's perlin noise likely maps a seed at or below 0 onto a positive one, so other pairs (such as -1 and 2) may collide too. Either the seed should be remapped before it reaches Skia or the requirement should say which seeds are distinct.
- On a trimmed WASM AOT Release publish in Chrome, at 60 frames a second, filters and pixel transitions draw as on Desktop, but a Dissolve or Ripple transition of a full-width photo drops to about 54 fps (frames up to 33 ms); on an Android phone they were checked by eye.
