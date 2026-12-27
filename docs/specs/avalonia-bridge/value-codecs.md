---
id: BRIDGE-CODECS
title: Avalonia value codecs
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto.Avalonia/Values
  - MonacoLabs.Presto.Avalonia/ColorExtensions.cs
  - MonacoLabs.Presto.Avalonia/PrestoAvalonia.cs
types:
  - ColorExtensions
tests:
  - CodecTests
  - BrushCompositionTests
  - ShadowCompositionTests
  - TargetAdapterTests
  - TargetOwnerTests
  - BridgeAllocationTests
upstream:
  - src/core/colors.js
  - src/core/values.js
  - tests/suites/colors.test.js
depends:
  - CORE-VALUES
  - CORE-COLORS
  - CORE-TARGETS
  - CORE-COMPOSITION
  - BRIDGE-INIT
  - BRIDGE-TARGETS
  - BRIDGE-ACCORDION
---

# Avalonia value codecs

## Purpose

The codecs (CORE-TARGETS `IValueCodec`, `IReconcilingValueCodec`, `IAdditiveValueCodec`) that turn Avalonia value types into the channels a tween interpolates and back. `EnsureInitialized` registers them in `Presto.Codecs` by type (BRIDGE-INIT-004), and the property accessor picks one by the property's exact type (BRIDGE-TARGETS-018). `double`, `float`, `int` and `string` properties need no codec; the accessor writes them directly (BRIDGE-TARGETS-017). Value parsing and interpolation themselves are the core's (CORE-VALUES, CORE-COLORS). The pixel `GridLength` codec is specified with the pane that introduced it (BRIDGE-ACCORDION).

## Requirements

### Color

- **BRIDGE-CODECS-001** — A `Color` shall decode into the core's color channels: R, G, B as 0–255 numbers and A as 0–1.
  - Tests: `CodecTests.ColorTweensFromAHexStringAndFromATypedColor`
- **BRIDGE-CODECS-002** — A `Color` property shall accept a typed `Color` or any color string the core parses as its end value.
  - Tests: `CodecTests.ColorTweensFromAHexStringAndFromATypedColor`
- **BRIDGE-CODECS-003** — Each frame of a `Color` tween shall be written as the core's interpolated channels (premultiplied alpha, CORE-COLORS) converted by `ToAvalonia`.
  - Tests: `CodecTests.ColorTweensFromAHexStringAndFromATypedColor`
- **BRIDGE-CODECS-004** (inherited) — `ToAvalonia` shall round R, G and B and `A × 255` to the nearest integer and clamp each to 0–255; `ToPresto` shall widen the bytes and divide the alpha by 255.
  - Tests: `CodecTests.ColorsConvertBetweenPrestoAndAvaloniaChannels`

### Brushes

- **BRIDGE-CODECS-005** — An `ISolidColorBrush` shall decode as its color with the alpha multiplied by its `Opacity`, so a tween between two solid brushes is a color tween and an end brush's opacity interpolates.
  - Tests: `CodecTests.SolidColorBrushTweenWritesANewBrushAndLeavesTheOriginalUntouched`, `CodecTests.ASolidBrushesOpacityFoldsIntoItsAlpha`
- **BRIDGE-CODECS-006** — A string end value for a brush property shall be parsed by the core as a color and written as a solid brush.
  - Tests: `TargetAdapterTests.PropertiesWithACodecAnimateThroughIt`
- **BRIDGE-CODECS-007** — A solid brush tween shall create one `SolidColorBrush` on its first frame, write that same brush on every later frame with its color changed, and never modify the brush it started from.
  - Tests: `CodecTests.SolidColorBrushTweenWritesANewBrushAndLeavesTheOriginalUntouched`
- **BRIDGE-CODECS-008** — Every solid brush a brush tween writes shall have `Opacity` 1, its opacity carried in the color's alpha, so a solid brush with `Opacity` below 1 draws the same on the first frame and a plain color end value ends opaque.
  - Tests: `CodecTests.ASolidBrushesOpacityFoldsIntoItsAlpha`, `CodecTests.ASolidBrushesOpacityCarriesIntoAndOutOfAGradient`
- **BRIDGE-CODECS-009** — A linear, radial or conic gradient shall decode into its kind, spread method, point units, opacity, geometry (linear start and end points; radial center, origin and both radii; conic center and angle) and its stops sorted by offset as `(offset, r, g, b, a)`.
  - Tests: `CodecTests.LinearGradientInterpolatesItsStopsAndPoints`, `CodecTests.RadialAndConicGradientsInterpolateTheirGeometry`
- **BRIDGE-CODECS-010** — A gradient tween shall interpolate the opacity, geometry, stop offsets and stop colors, and take the kind, spread method and units from the end value.
  - Tests: `CodecTests.LinearGradientInterpolatesItsStopsAndPoints`, `CodecTests.RadialAndConicGradientsInterpolateTheirGeometry`
- **BRIDGE-CODECS-011** — When the two ends are different kinds of gradient, the start shall take the end's geometry, so only the stops interpolate.
  - Tests: `CodecTests.AGradientTweenedToAnotherKindTakesTheEndGeometryAndInterpolatesItsStops`
- **BRIDGE-CODECS-012** — When the two gradients' stop offsets differ, both shall be resampled onto the union of their offsets, an offset that either holds more than once standing twice. Each stop shall be colored as its gradient is at that offset: interpolated between its neighbors with premultiplied alpha, or the nearest end stop's color beyond the ends; of two stops at one offset, the first shall take the gradient's first color there and the second its last.
  - Tests: `CodecTests.GradientsWithDifferentStopCountsInterpolateOnTheUnionOfTheirOffsets`, `CodecTests.AResampledStopBetweenTransparentAndOpaqueTakesTheOpaqueStopsColor`, `CodecTests.AHardEdgeSurvivesATweenToAndFromOtherOffsets`, `CodecTests.ThreeStopsAtOneOffsetKeepTheOuterTwo`
- **BRIDGE-CODECS-013** — When a solid brush tweens to a gradient, the solid end shall take the gradient's shape at opacity 1 with every stop in its own color and folded alpha, so it draws as the solid brush did.
  - Tests: `CodecTests.ASolidBrushTweensIntoAGradient`, `CodecTests.ASolidBrushesOpacityCarriesIntoAndOutOfAGradient`
- **BRIDGE-CODECS-014** — When a missing (`null`) brush tweens to a gradient, it shall start as that gradient with every stop at alpha 0.
  - Tests: `CodecTests.AMissingBrushFadesIntoAGradientInItsOwnColors`
- **BRIDGE-CODECS-015** — When a gradient tweens to a color or solid brush, every stop shall ease toward that color (with its folded alpha) and the gradient's opacity toward 1, in the gradient's shape, and the tween's final frame shall write a `SolidColorBrush` of that color.
  - Tests: `CodecTests.AGradientTweenedToAColorEndsOnASolidBrush`, `CodecTests.ASolidBrushesOpacityCarriesIntoAndOutOfAGradient`
- **BRIDGE-CODECS-016** — A gradient tween shall create one brush of the kind it draws and reuse it on later frames, growing or shrinking its `GradientStops` in place, and never modify the brush it started from.
  - Tests: `CodecTests.AGradientTweenReusesOneBrushAndLeavesTheOriginalUntouched`
- **BRIDGE-CODECS-017** — Every brush a codec creates shall have its opacity clamped to 0–1 and be recorded as owned by the tween's target (BRIDGE-TARGETS-024).
  - Tests: `TargetOwnerTests.ACodecCreatedBrushResolvesToItsVisual`
- **BRIDGE-CODECS-018** — A brush's `Transform`, `TransformOrigin` and `RelativeTransform` shall be taken from the end value and set on every brush the tween writes, solid or gradient, including the gradient frames of a run between a solid brush and a gradient.
  - Tests: `CodecTests.ABrushesTransformsAreTakenFromTheEndValue`, `CodecTests.ABrushesTransformsCarryThroughASolidToGradientRunAndBack`
- **BRIDGE-CODECS-036** — When a 0-stop gradient tweens to or from a solid color, the gradient shall synthesize a transparent stop in that color so the tween runs without throwing and a 0-stop gradient tweening to a solid color ends on a `SolidColorBrush` of that color; when neither end has color stops, a 0-stop gradient's final solid frame shall fall back to transparent.
  - Tests: `CodecTests.BrushCodecHandlesZeroStopGradientAndNullEndpoints`
- **BRIDGE-CODECS-037** — When a brush tween's endpoints cannot be decoded as a color or gradient (such as `null` to `null` or a non-color string), encoding a frame shall return a transparent `SolidColorBrush` without throwing.
  - Tests: `CodecTests.BrushCodecHandlesZeroStopGradientAndNullEndpoints`

### Additive and offset brushes

- **BRIDGE-CODECS-038** — When an `Additive` or `Offset` brush tween composes into its property's group, the brush codec shall put its values in the group's base shape (CORE-TARGETS-062), so the summed kind, spread method, units and stop offsets, and the transforms written, stay the base's.
  - Tests: `BrushCompositionTests.AColorOffsetBrightensEveryStopOfAGradientAndReturnsExactlyToIt`, `BrushCompositionTests.AGradientOffsetIsResampledOntoTheBasesStopsAndAddedStopByStop`, `BrushCompositionTests.ARetargetDuringAGradientOffsetEndsWithTheAmountOnTop`
- **BRIDGE-CODECS-039** — A color amount (a color string or solid brush) offset onto a gradient base shall add its channels to every stop's color and leave the base's geometry, stop offsets and opacity, so a keyframed amount ending at 0 returns exactly to the original gradient.
  - Tests: `BrushCompositionTests.AColorOffsetBrightensEveryStopOfAGradientAndReturnsExactlyToIt`
- **BRIDGE-CODECS-040** — A summed stop channel or opacity outside its range shall be clamped as it is written (BRIDGE-CODECS-004, -017), never in the sum.
  - Tests: `BrushCompositionTests.AColorOffsetBrightensEveryStopOfAGradientAndReturnsExactlyToIt`, `BrushCompositionTests.AGradientOffsetOntoASolidBrushGivesItTheGradientsShapeAndAddsItsStops`
- **BRIDGE-CODECS-041** — An `Additive` color onto a gradient base shall take the base's shape at opacity 1 with every stop in that color, so every stop and the opacity blend toward it and the run ends on a gradient of the base's kind in that one color, not a `SolidColorBrush`.
  - Tests: `BrushCompositionTests.AnAdditiveColorBlendsEveryStopOfAGradientTowardItAndEndsAsThatGradient`
- **BRIDGE-CODECS-042** — A gradient amount onto a gradient base shall be resampled onto the base's stop offsets, each stop colored as BRIDGE-CODECS-012 colors one, and added stop by stop; its geometry and opacity are amounts added to the base's, and a gradient amount of another kind adds no geometry. An `Additive` gradient value shall be resampled the same way and blend to its own geometry, or keep the base's when it is another kind.
  - Tests: `BrushCompositionTests.AGradientOffsetIsResampledOntoTheBasesStopsAndAddedStopByStop`, `BrushCompositionTests.AnAmountsHardEdgeStaysOnABaseWithTheSameEdge`, `BrushCompositionTests.ARetargetDuringAGradientOffsetEndsWithTheAmountOnTop`
- **BRIDGE-CODECS-043** — A color amount onto a solid base shall stay a color sum written into one `SolidColorBrush` at opacity 1 (BRIDGE-CODECS-007, -008).
  - Tests: `BrushCompositionTests.AColorOffsetOntoASolidBrushIsAColorSum`
- **BRIDGE-CODECS-044** — A gradient amount onto a solid base shall give the base the gradient's kind, spread method, units and stop offsets at opacity 1, every stop in the solid's color and no geometry, and then add the amount, so the amount's geometry places the gradient.
  - Tests: `BrushCompositionTests.AGradientOffsetOntoASolidBrushGivesItTheGradientsShapeAndAddsItsStops`
- **BRIDGE-CODECS-045** — An `Additive` gradient value onto a solid base shall give the base the gradient's kind, spread method, units and stop offsets at opacity 1, every stop in the solid's color and the value's geometry, so the live amounts in the group spread over its stops and the run ends on the gradient plus those amounts.
  - Tests: `BrushCompositionTests.AnAdditiveGradientOntoASolidBrushGivesTheBaseItsShapeAndEndsWithTheLiveAmountOnTop`

### Box shadows

- **BRIDGE-CODECS-019** — `BoxShadows` shall decode into `(inset, offsetX, offsetY, blur, spread, r, g, b, a)` per shadow, and strings shall parse through `BoxShadows.Parse`, with `"none"` an empty list.
  - Tests: `CodecTests.BoxShadowStringsParseAndInterpolate`
- **BRIDGE-CODECS-020** (inherited) — When `BoxShadows.Parse` rejects a string, the codec shall decline it and leave the string to the core's parsing.
  - Tests: `CodecTests.AShadowStringBoxShadowsCannotParseIsLeftToTheCore`
- **BRIDGE-CODECS-021** — When the two ends have different numbers of shadows, the shorter list shall be padded with zero shadows in the other end's color at alpha 0, so a shadow grows or fades in its own color.
  - Tests: `CodecTests.AnAddedShadowGrowsInItsOwnColorFromNothing`, `CodecTests.ABorderWithoutAShadowTweensOneIn`
- **BRIDGE-CODECS-022** — Each shadow's `IsInset` shall come from the end value, and its blur shall be written no lower than 0.
  - Tests: `CodecTests.AShadowTakesItsInsetFromTheEndValue`
- **BRIDGE-CODECS-029** (inherited) — When a `BoxShadows` end is missing (an unset value the core reads as the number 0), it shall count as an empty list and be padded as BRIDGE-CODECS-021 says, so a control without a shadow tweens one in from nothing.
  - Tests: `CodecTests.ABorderWithoutAShadowTweensOneIn`

### Additive and offset shadows

- **BRIDGE-CODECS-046** — When an `Additive` or `Offset` `BoxShadows` tween composes into its property's group, the codec shall put its values in the group's base list (CORE-TARGETS-062), adding shadow by shadow: an amount's shadows add to the base's at the same index, and base shadows past the amount's end are left as they are.
  - Tests: `ShadowCompositionTests.AnOffsetShadowAddsShadowByShadowAndLeavesTheRestOfALongerListAlone`
- **BRIDGE-CODECS-047** — An amount with more shadows than the base shall grow the base with transparent black zero shadows, inset as the amount's are, so each grown shadow draws the amount itself, and a control without a shadow takes one from an `Offset`; an amount shall never change the inset of a shadow the base already has.
  - Tests: `ShadowCompositionTests.AnOffsetShadowOnABorderWithoutOneDrawsTheAmountAndKeepsItWhenItCompletes`, `ShadowCompositionTests.AnOffsetShadowNeverChangesAShadowsInsetButGivesAGrownShadowItsOwn`
- **BRIDGE-CODECS-048** — An `Additive` value with more shadows than the base shall grow the base as BRIDGE-CODECS-021 pads a list, so a new shadow grows in its own color under the group's live amounts, which add nothing to it; one with fewer shadows shall be padded with the base's extra shadows at alpha 0, so they fade out in their own color.
  - Tests: `ShadowCompositionTests.AnAdditiveListLongerThanTheBaseGrowsItsNewShadowInItsOwnColorUnderTheLiveAmount`, `ShadowCompositionTests.AnAdditiveListShorterThanTheBaseFadesTheExtraShadowsOutInTheirOwnColor`
### Structs and points

- **BRIDGE-CODECS-023** — `Thickness` (left, top, right, bottom), `CornerRadius` (top-left, top-right, bottom-right, bottom-left), `Point`, `Size`, `Rect` and `Vector` shall interpolate every component independently.
  - Tests: `CodecTests.GeometryStructsInterpolateEveryChannel`
- **BRIDGE-CODECS-024** — A single number given for one of those structs shall fill every component.
  - Tests: `CodecTests.ANumberFillsEveryChannelOfAGeometryStruct`
- **BRIDGE-CODECS-025** — A `RelativePoint` shall interpolate its two coordinates and be written in the end value's unit, without converting a start value written in the other unit. A string end value shall be read as `RelativePoint.Parse` reads it; one it rejects, or a relative value, shall be read by the core.
  - Tests: `CodecTests.RelativePointTweensItsCoordinatesAndTakesTheUnitOfItsEndValue`, `CodecTests.ARelativePointStringReadsAsXamlDoes`, `CodecTests.ANumberAfterARelativePointKeepsItsUnit`

### Geometry

- **BRIDGE-CODECS-026** — A `Geometry` shall decode into `max(⌈contour length × 0.33⌉, 2)` points spread evenly along its contour, rounded to 3 decimals; a path-data string end value is parsed by the core as its numbers.
  - Tests: `CodecTests.AGeometrySamplesEvenlySpacedPointsAlongItsContourAndAStringEndIsReadAsItsNumbers`
- **BRIDGE-CODECS-027** — Each frame of a `Geometry` tween shall be written as a new `StreamGeometry` through the interpolated points: one open polyline, unless the end value's template ends in `Z`, when a new figure starts at each coordinate pair whose preceding template holds `M` and every figure is closed with the nonzero fill rule (BRIDGE-SHAPES-022). A frame with fewer than two numbers shall be written as an empty geometry.
  - Tests: `ShapesTests.MorphWalksThePointsOntoTheDestinationGeometry`, `ShapesTests.MorphKeepsAHoleThroughoutAGlyphMorph`, `CodecTests.ANullGeometryTweenedToNoCoordinatesIsEmpty`
- **BRIDGE-CODECS-028** (inherited) — When two geometries decode into different point counts outside `MorphTo` (BRIDGE-SHAPES), the core's padding of the shorter value shall apply.
  - Tests: `CodecTests.GeometriesOfDifferentPointCountsPadTheShorterWithZeros`

### Fonts

- **BRIDGE-CODECS-030** — `FontWeight` and `FontStretch` properties shall interpolate numerically and write the value rounded to an integer and clamped to 1–1000 and 1–9 respectively.
  - Tests: `CodecTests.FontWeightInterpolatesAsARoundedNumber`, `CodecTests.FontWeightAndStretchAreClampedToTheirRanges`
- **BRIDGE-CODECS-031** — A string value shall parse as a member name (case-insensitive) or a number.
  - Tests: `CodecTests.FontWeightAndStretchParseNamesAndNumbers`
- **BRIDGE-CODECS-032** — Reading without the unit (`Presto.Get(target, property, false)`) shall return the current value as a `double`, and a relative value shall apply to that number.
  - Tests: `CodecTests.FontWeightReadsAsANumberSoRelativeValuesWork`

### Font variations

- **BRIDGE-CODECS-033** — A `FontVariationSettings` property shall interpolate each axis on each target, taking a `FontVariationSettings` or a string `FontVariationSettings.Parse` reads (`"none"` an empty set) as its end value; a string `Parse` rejects shall throw its `FormatException` from the `Animate` or `Set` call.
  - Tests: `CodecTests.FontVariationsWithTheSameAxesInterpolateEachAxis`, `CodecTests.AStringEndValueTweensAsTheParsedSettingsWould`, `CodecTests.SplitPiecesStaggerTheirOwnWeight`
- **BRIDGE-CODECS-034** — An axis one end does not set shall take, on the tween's first frame, that axis's default in the target's font (its `TextElement` font family, style, weight and stretch), or the other end's value when the font does not declare the axis; a missing (`null`) end sets no axes.
  - Tests: `CodecTests.AnAxisMissingFromOneEndTakesTheFontsDefault`
- **BRIDGE-CODECS-035** — Each written axis shall be rounded to whole units, or to a hundredth of its range for an axis the font declares over fewer than 10 units, and a frame whose rounded axes equal the last frame's shall write the same `FontVariationSettings` instance.
  - Tests: `CodecTests.WrittenAxesAreWholeUnitsAndAnUnchangedFrameRewritesTheSameSettings`

## Invariants

- A codec never modifies the value a tween started from; brushes are copied into a per-tween brush.
- Discrete fields (gradient kind, spread, units, brush transforms, shadow inset) are always read from the end value, except in an additive group, where the brush's come from the base (BRIDGE-CODECS-038) and an amount leaves each shadow's inset as the base has it (BRIDGE-CODECS-047).
- Both ends of a `FontVariationSettings` tween carry the same axes, in tag order, plus a progress channel from 0 to 1.

## Edge cases

- A brush whose shape the codec does not know (an image or visual brush) is not decoded; the property then falls to the core's handling of an undecodable value. When endpoints decode to neither a color nor a gradient (such as `null` to `null` or a non-color string), encoding writes a transparent `SolidColorBrush` (BRIDGE-CODECS-037).
- A 0-stop gradient reconciled with a solid color gets one transparent stop in that color so the color is retained across the tween; two 0-stop gradients or a 0-stop gradient with `null` remain 0-stop and fall back to transparent on a final solid frame (BRIDGE-CODECS-036).
- A gradient eased to a solid brush is a gradient on every frame but the last.
- A solid base an additive gradient amount grew stays a gradient once the amounts are gone, drawing the solid's color in every stop on whatever geometry they left (none when they end at 0).
- `Size` and `Rect` components are written as interpolated, so an overshooting ease can produce a negative size.
- On Avalonia 12.2's Skia backend a `TextBlock` draws the default instance's glyph shapes at the instance's advances, so animating its `FontVariations` changes its spacing but not its weight; split outline pieces draw the instance (BRIDGE-TEXT-063).
- A `RelativePoint` from a relative start to an absolute end tweens the raw numbers (0.5 → 100 px passes through 50 px).

## Threading and lifetime

- UI thread only. Per-tween brushes, and a variations tween's resolved axes and last settings, live in `ConditionalWeakTable`s keyed by the tween, so they go with it.
- A compositor animation on a brush property samples these brush codecs through its mirror (BRIDGE-THREAD), so a change to brush reconciliation or interpolation also changes what the compositor draws.

## Reduced motion

- Not affected: codecs encode whatever the (possibly reduced) tween computes.

## Allocation

- `Color`, the structs and the font enums box one value per frame. A brush tween mutates its reused brush; pinned by `BridgeAllocationTests.BrushTweenTicksWithinBudget`. Reshaping additive and offset brushes allocates only when a tween composes, and an `Offset` onto a gradient costs a frame no more than a gradient tween recoloring as many stops (`BridgeAllocationTests.AColorOffsetOntoAGradientBrushTicksWithinAGradientTweensBudget`). `BoxShadows` and `Geometry` allocate a new value every frame. A `FontVariationSettings` tween allocates a new settings value only on a frame whose rounded axes change.

## Provenance

- Upstream interpolates CSS strings and pads mismatched numbers by position; here gradients, box-shadow lists and paths are reconciled by codec (`IReconcilingValueCodec`, CORE-TARGETS), because padding by position is wrong for colors and offsets when the two ends differ in shape.
- Color interpolation uses premultiplied alpha, because upstream's straight alpha shows a transparent color's RGB mid-fade (CORE-COLORS); gradient stop resampling does too, while gradient and shadow color slots lerp as plain channels.

## Decisions

- **A brush tween writes a brush of its own.** A solid or gradient tween creates one brush per tween, reuses it on every frame (a gradient's stops rewritten in place) and never modifies the brush it started from; earlier the solid codec was to animate the brush's own color and copy it only when frozen or shared, replaced because the code always copies. Reason: the brush animated from is often immutable or shared.
- **Solid brush opacity folds into alpha.** A solid brush decodes as its color with alpha × `Opacity` and is written with `Opacity` 1; a solid end shaped as a gradient takes opacity 1 with the folded alpha in its stops, so both ends of solid↔gradient draw as their brushes do. Reason: it stays inside the `Color` kind, so premultiplied and color-space interpolation keep working, an end brush's opacity interpolates without a side channel, and it is pixel-identical for a solid brush (as `Prebuilt/Tints` already does). Rejected: keeping the source `Opacity` WPF-style or lerping it beside the channels, both needing a side channel the codec's `Encode` does not have; keeping the gradient's opacity on the shaped solid end and dividing the alpha by it, which cannot reach a solid alpha above the gradient's opacity.
- **Gradients are reconciled, not padded.** A solid end takes the gradient's shape in its own color; a missing brush starts as the gradient with every stop at alpha 0; a gradient tweened to a color ends by writing a `SolidColorBrush`; stops are resampled onto the union of both offsets, hard edges kept ("Two stops per shared offset, taken from each side of the edge"); a kind mismatch snaps the geometry to the end's; a unit mismatch lerps raw numbers in the end's units. Reason: alpha-0 stops fade a missing brush in without a dark fringe, resampling colors each offset as its gradient draws it, geometry does not convert between kinds, ending on a solid brush keeps the property on the brush type it was aimed at, and units follow the `RelativePoint` codec. Rejected: zero-padding stops.
- **Two stops per shared offset, taken from each side of the edge.** The union holds an offset twice when either gradient does, and never more than twice: the first stop takes the gradient's color arriving at the offset (its first stop there) and the second the color leaving it (its last), and a gradient with no edge there gives both the same interpolated color. Resampling a value onto an additive base uses the same rule over the base's offsets, every stop after the first at an offset taking the leaving color. Reason: a gradient has at most two visible colors at one offset, so two stops hold any edge, and an edge fades in or out in place. Rejected: writing the end value's own brush on the last frame (the edge would pop in on that frame, and a tween away from a hard edge would still lose it on its first).
- **Additive and offset brushes compose in the base's shape.** The brush codec is an `IAdditiveValueCodec`: a color amount spreads over every stop, a gradient amount is resampled onto the base's offsets, an amount's kind, spread, units and offsets are zeroed so the sum keeps the base's, and its geometry and opacity are amounts added as written (none for a gradient of another kind, whose geometry means something else). An `Additive` value takes the base's kind, spread, units and offsets and blends everything else, so an `Additive` color draws a gradient in that color rather than ending on a `SolidColorBrush`. Only a gradient value onto a solid base changes the base's shape: the solid takes the gradient's shape in its own color, with no geometry under an amount, since a solid has none for the amount's to add to, and with an `Additive` value's own geometry. Summed channels are clamped on write, as every color and opacity already is, so overshooting amounts add up and come back exactly. Reason: Lantern lake's tap and gust brighten a gradient body and must return to the exact gradient, and an additive group has one shape (CORE-COMPOSITION "Additive values take the base's shape when they compose"), so a group whose kind or units changed mid-sum would draw fractional kinds and snap to a solid brush. Rejected: resampling a gradient amount onto the union of the offsets as BRIDGE-CODECS-012 does (it changes the base's shape, and the live amounts and deltas in it carry zeroed offsets, so they cannot be resampled onto the new stops); ignoring an amount's geometry and opacity (they are channels of the amount like any other, and a color amount already leaves them alone); writing a `SolidColorBrush` when an `Additive` color ends (the group's other amounts still sit on every stop); clamping amounts, or the base as an amount joins it (a channel an amount pushed past its range and later takes back would not return to the original).
- **0-stop gradients and undecodable brush endpoints degrade safely.** A 0-stop gradient reconciled with a solid color synthesizes one alpha-0 stop in that color so the target color is preserved through interpolation and on the final `SolidColorBrush`, while encoding guards stop-slice length and falls back to a transparent `SolidColorBrush` when neither end has stops or `DrawnKind` is null (BRIDGE-CODECS-036, 037). Reason: an empty `GradientStops` collection or `null`-to-`null` tween previously threw out-of-range or null-dereference exceptions during encoding. Rejected: throwing on 0-stop gradients or `null` endpoints, which would break dynamic bindings whose brush starts unset or empty.
- **No gradient strings.** Strings are not parsed as gradients, so a gradient end value is a brush instance. Reason: Avalonia's `Brush.Parse` reads colors only.
- **Brush transforms are discrete, from the end value.** `Transform`, `TransformOrigin` and `RelativeTransform` (Avalonia 12.2) travel in the end's `DecomposedValue.Discrete` and are set on the written brush, compared by reference so a frame raises no change. Reason: it is the rule for every other field the codec cannot reconcile, and dropping a transform changes the look on the first frame (a gradient rotated through `RelativeTransform` snapped unrotated). `TransformOrigin` goes with them because a transform without its origin draws elsewhere. Rejected: keeping BRIDGE-CODECS-018 as it was (transforms dropped, for a reason never recorded).
- **Shadows are padded with transparent counterparts.** The shorter `BoxShadows` list gains zero shadows (as CSS pads) in the other end's color at alpha 0; inset is discrete and taken from the end value; strings are claimed through `BoxShadows.Parse`. Reason: a shadow added or dropped fades instead of flashing black.
- **Additive and offset shadows compose shadow by shadow.** The shadow codec is an `IAdditiveValueCodec`: an amount adds at each index, a longer amount grows the base with transparent black zero shadows, and an amount's inset is zeroed except where it grows the list. An `Additive` value is padded and grows the base as BRIDGE-CODECS-021 pads a tween's ends. Reason: the core cut a longer amount to the base's length, so an `Offset` shadow on a control without one drew nothing, and summed inset flags turned an outer shadow inset. A grown shadow is transparent black so that every sum there is exactly the group's amounts, whatever color a later amount or keyframe brings. Rejected: spreading a one-shadow amount over every shadow, as a color amount spreads over a gradient's stops (a list's shadows are separate layers, not one brush, and when a later value grows a one-shadow list the live amounts would jump onto the new shadows); growing the base in the amount's color at alpha 0 as BRIDGE-CODECS-021 does (a later amount of another color would add to it), which costs a colored amount a darker mid-fade on a grown shadow, as straight channels do.
- **`RelativePoint` strings go through `RelativePoint.Parse`.** The codec claims a string as the font codecs do and leaves one that `Parse` rejects to the core, so `"50%,50%"` is the center and `"0.5,0.5"` is half a DIP. A relative point's own template carries a marker unit `Parse` rejects, because a timeline hands an end value to the property's next child as text and bare numbers would come back absolute. Reason: the same text would otherwise mean one thing in a XAML attribute and another in an animation of the same property. Rejected: dividing by 100 where the core finds a `%` and leaving the rest relative, which keeps `"100,100"` at 10 000%.
- **No `Matrix` codec until a property needs one.** Reason: the transform shorthands go through the bridge's own transform composition.
- **Bridge bool properties other than `IsVisible` keep `Midpoint`.** `IsHitTestVisible`, `IsEnabled` and the rest flip at the midpoint; a tween wanting hit-testing off for its whole run sets `Discrete = FalseThroughout`. Reason: not recorded.
- **The `GridLength` codec is pixel-only.** See BRIDGE-ACCORDION.
- **The font codecs step through static faces.** `FontWeight` and `FontStretch` round on write, and reading without the unit returns the number. Reason: an in-between `FontWeight` resolves to the nearest face the family has, and a variable font's weight is reached through `FontVariations` (BRIDGE-CODECS-033) instead; a numeric read lets relative values (`"+=200"`) work.
- **Variable-font axes missing from one end take the font's default.** The ends are reconciled to the union of their axes, and an axis one end lacks is resolved against the target's font on the tween's first frame, as `IReconcilingValueCodec.Reconcile` has no target; a trailing progress channel places such an axis on that frame. Reason: an axis left unset draws the font's default, and Avalonia's own interpolation snaps at the midpoint whenever the two ends name different axes, so `wght` alone animating towards `wght, wdth` jumped. Rejected: Avalonia's discrete fallback; a core change giving `Reconcile` the target.
- **Variable-font frames are quantized.** Written axes are rounded to whole units (a hundredth of the range for an axis spanning fewer than 10, such as `ital`), and an unchanged frame rewrites the last settings. Reason: `GlyphTypeface` caches one clone per normalized position (1/16384 steps) and never evicts them, so a long loop sweeping an axis accumulated clones; whole `wght` or `wdth` units are invisible steps. Revisit if Avalonia adds the eviction its source comment mentions.- **The plain read keeps the enum.** The plain `Presto.Get` keeps returning the enum, as every codec-backed property returns its own type; the number comes from the unit-less read. Rejected: special-casing the two enums in `AvaloniaPropertyAccessor`.
- **A weight change is allowed to reflow its neighbors.** Characters change width as they thicken, so a weight wave "breathes" along the line. Reason: that is the look of the effect on the web. Rejected: a `SplitTextParams` mode pinning each slot at its rest width, a splitter mode for one demo.
- **The font codecs reconcile only to claim names.** They implement `IReconcilingValueCodec` with an empty `Reconcile` because `TryParse` is the core's only hook for a string end value; numbers and relative strings still take the core's numeric path. Reason: one generic codec covers both enums without a core change.
- **Colors interpolate with premultiplied alpha.** See CORE-COLORS.
- **Codecs can reconcile ends of different shapes.** See CORE-TARGETS.

## Non-goals

- No `Matrix` codec (the transform shorthands cover transforms, BRIDGE-TRANSFORMS).
- No conversion between relative and absolute units.
- No color-space selection per tween (see CORE-COLORS).

## Open items

- Interpolate a brush's `Transform` and `RelativeTransform` when both ends carry one of the same shape (BRIDGE-CODECS-018 takes them whole from the end value).
