---
id: BRIDGE-SHINE
title: Shine (glints and foils)
package: MonacoLabs.Presto.Avalonia.Controls
namespaces:
  - MonacoLabs.Presto.Controls
sources:
  - MonacoLabs.Presto.Avalonia.Controls/Controls/Shine.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/ShineDrawOperation.cs
types:
  - Shine
tests:
  - ShineTests
  - BridgeAllocationTests
  - FoilCardsPageTests
upstream: []
depends:
  - BRIDGE-BACKENDS
  - BRIDGE-EFFECTS
  - BRIDGE-FOLLOW
  - BRIDGE-SHADERS
  - CORE-MOTIONVALUE
---

# Shine (glints and foils)

## Purpose

`Shine` is a control laid over other content that draws a band of a gradient, filling its own bounds or a shape, and moves it across with `Position`. A `MotionValue`, a tween by name or a tilted control (`TiltOf`, BRIDGE-EFFECTS) drives it. With its default stops it is a white glint; with translucent rainbow stops repeated it is a foil, and with opaque metal stops over line art it is gold ink. `Blend` combines it with the art beneath, and a `ShaderEffect` replaces the gradient with a program that can read the tilt.

## Requirements

### The band

- **BRIDGE-SHINE-001** — `Shine` shall draw `Stops` as a band `Band` wide, as a share of its extent along `Angle`, with what lies outside the band drawn as `SpreadMethod` says.
  - Tests: `ShineTests.PositionMovesTheBandFromOutsideOneEdgeToOutsideTheOther`, `ShineTests.TheAngleTurnsTheBand`, `ShineTests.ARepeatedBandCoversTheWholeShine`
- **BRIDGE-SHINE-002** — `Position` 0 shall put the band just outside the leading edge, 0.5 in the center and 1 just outside the trailing edge.
  - Tests: `ShineTests.PositionMovesTheBandFromOutsideOneEdgeToOutsideTheOther`
- **BRIDGE-SHINE-003** — `Shine` shall fill `Data`, or its bounds rounded by `CornerRadius` while `Data` is null, the band standing at the same place either way.
  - Tests: `ShineTests.CornersAndDataClipTheShine`, `ShineTests.TheBandStandsWhereItDoesWithoutDataWhateverTheShape`
- **BRIDGE-SHINE-004** — `Shine` shall not take part in hit testing or be a control element of the automation tree.
  - Tests: `ShineTests.ItTakesNoInputAndIsNoAutomationElement`

### Following a tilt

- **BRIDGE-SHINE-005** — While `TiltOf` is set and the shine is in the visual tree, `Position` shall follow that control's lean as a share of `Tilt.Strength`, projected onto `Angle`: 0.5 while it is flat, and at full tilt the band's center on the edge it leans to.
  - Tests: `ShineTests.TiltOfMovesTheBandWithTheLeanAndRestsItInTheCenter`, `ShineTests.InXamlItFollowsACardTiltedOverItsHost`, `FoilCardsPageTests.LeaningACardSlidesItsFoilsAndShowsItsGlint`
- **BRIDGE-SHINE-006** — While `TiltOf` is set, the band shall be drawn at opacity `RestOpacity + (1 − RestOpacity) × min(1, m)`, with `m` the length of the relative lean over both axes. Without `TiltOf`, `RestOpacity` shall have no effect.
  - Tests: `ShineTests.RestOpacityFadesTheShineInWithTheLean`, `ShineTests.WithoutTiltOfTheShineAlwaysShows`
- **BRIDGE-SHINE-007** — When the shine detaches or `TiltOf` is cleared, it shall stop following, and when it attaches again it shall follow again.
  - Tests: `ShineTests.TiltOfMovesTheBandWithTheLeanAndRestsItInTheCenter`, `ShineTests.TiltOfIsFollowedAgainAfterAReattach`

### Defaults

- **BRIDGE-SHINE-008** — When nothing is set, `Shine` shall be a soft white glint at `Position` 0.5, `Band` 0.4, `Angle` 20 and `RestOpacity` 0.
  - Tests: `ShineTests.TheDefaultIsAWhiteGlintInTheCenter`

### Blending and programs

- **BRIDGE-SHINE-009** — With `Blend` `Screen`, `Add` or `Multiply`, `Shine` shall draw the band through the backend's blend (BRIDGE-BACKENDS) over the content beneath it in the layer it draws into; where blending is unsupported it shall draw the band with plain alpha, as with `Normal`.
  - Tests: `ShineTests.AScreenBandBrightensTheArtBeneathMoreThanANormalOne`, `ShineTests.WithoutBlendingSupportABlendedBandDrawsAsNormal`
- **BRIDGE-SHINE-010** — A `ShaderEffect` shall replace the gradient band with its program (BRIDGE-SHADERS), filled over the same shape as BRIDGE-SHINE-003 with `Blend`, faded as BRIDGE-SHINE-006 says. Where they are declared, `float position` shall be `Position`, `float2 tilt` the relative lean of `TiltOf` ((0, 0) without it) and `float2 size` the shine's size, set on a copy of the effect's values so the app's effect is never written. A value set on the effect, or a change of the lean, shall redraw it.
  - Tests: `ShineTests.AProgramBandReadsTheLeanOfTiltOfAndFadesWithIt`, `ShineTests.PositionSizeAndTheEffectsOwnUniformsReachTheProgram`
- **BRIDGE-SHINE-011** — Where the backend does not draw the program (BRIDGE-BACKENDS-043), `Shine` shall draw the gradient band instead.
  - Tests: `ShineTests.AnUncompiledProgramFallsBackToTheGradientBand`
- **BRIDGE-SHINE-012** — Setting `ShaderEffect` to an effect whose program is not a `Shader` shall throw `ArgumentException` and leave the property unchanged.
  - Tests: `ShineTests.AProgramOfAnotherKindIsRejected`
- **BRIDGE-SHINE-013** — A blended or program shine shall draw `Data` from the platform geometry it builds on the UI thread each time it records its drawing, so a `Data` that nothing has drawn or measured before draws on the render thread.
  - Tests: `ShineTests.AShapeNothingDrewBeforeIsDrawnOffTheUIThread`
- **BRIDGE-SHINE-014** — A blended or program shine shall draw and redraw the whole of `Data`, also where it reaches past the shine's bounds.
  - Tests: `ShineTests.ABlendedOrProgramShineRedrawsItsDataPastItsBounds`, `ShineTests.ABlendedShineWithoutASizeDrawsItsData`

## Invariants

- A shine owns one brush, changed in place; its `Stops` are the caller's and are never modified.
- With `Blend` `Normal` and no `ShaderEffect`, the shine draws with Avalonia's own `DrawGeometry`/`DrawRectangle` and the brush changed in place; otherwise each change re-records a custom draw operation holding a snapshot of the brush, the uniforms and the platform geometry and bounds of `Data`, never the `Geometry` itself.

## Edge cases

- With `SpreadMethod` `Pad`, the default, the end stops fill the rest of the shine, so a band that should end needs transparent end stops.
- `RestOpacity` is clamped to 0–1, and a `Band` below 0 counts as 0.
- Clearing `TiltOf` leaves `Position` where the lean had put it.
- `Stops` can be shared by several shines.
- Under an `OpacityMask`, or any other property that makes Avalonia push a layer around the shine, such as `Opacity` below 1, the blend combines only within that layer, against transparent, so the band draws as with `Normal`. A blended stamp takes its shape from `Data`.

## Threading and lifetime

- UI thread only, except the custom draw operation, which draws on the render thread from a snapshot of the brush, the shape, its bounds and the uniforms taken on the UI thread. The shine listens to the followed control, and to its `ShaderEffect`'s `Changed`, only while it is in the visual tree.

## Reduced motion

- `Tilt` keeps a control flat under reduced motion, so a shine following it stays in its center at `RestOpacity`: a glint never shows and a foil stays still. A `Position` the app sets is drawn as given.
  - Pinned by `ShineTests.UnderReducedMotionTiltOfLeavesTheShineAtRest`.
- A program shine likewise stays at rest: its `tilt` is (0, 0) and its `position` 0.5 while the followed control is held flat.

## Allocation

- A moving shine costs the property changes of `Position` and of the brush's two ends, 304 bytes a frame (`BridgeAllocationTests.AMovingShineTicksWithinBudget`).
- A blended or program shine also re-records each change: a draw operation, an immutable copy of the brush and, with a program, a copy of the uniforms. It is not budgeted.

## Provenance

- No upstream counterpart.

## Decisions

- **`Shine` is a control, not an attached property or a recipe.** Reason: it draws a layer of its own between a card's art and its text, so it needs a place in the tree, and its position is state to drive rather than a timed animation. Rejected: extending `Shimmer`, whose `MaskSweep` hides and reveals the element itself.
- **The band moves by the gradient's start and end points.** Reason: Skia clamps stop offsets to 0–1, as `MaskSweep` found (BRIDGE-EFFECTS), and one brush changed in place does not re-record the control's drawing.
- **The shape is filled, not clipped.** Reason: a detailed `Data`, such as a card's whole line art, is cheaper to fill than to clip a rectangle to, and its edges are smoother. A stamped pattern is an ordinary `OpacityMask` on the shine with `Blend` `Normal`, and `Data` with any other blend, whose layer the mask would confine.
- **`SpreadMethod` is exposed.** Reason: a glint is one band, while a foil covers the whole card with the band repeated; without it a foil would need stops for every repeat.
- **Full tilt rests the band on the edge rather than past it.** Reason: the pointer is at that edge, so light that had already left the card would go out just where the eye is. `Position` 0 and 1 stay outside, for a sweep that enters and leaves.
- **`RestOpacity` fades the shine by how far the card leans, and defaults to 0.** Reason: the default stops are a glint, which should not sit across a flat card, while a foil sets 1. Using both axes keeps the shine visible when the card leans across the band's direction, where `Position` stays at 0.5. It applies only with `TiltOf`, since a `Position` the app drives has no resting place. Rejected: a bool, which would make a glint pop in rather than fade; leaving it to the stops, which cannot depend on the tilt.
- **`Shine` blends with plain alpha by default and as the fallback.** Reason: it needs only Avalonia's own drawing, so it works on every head, and `Normal` keeps the default path, its brush changed in place, as cheap as it was. Rejected: making `Screen` the default, which would change every existing foil's look.
- **`Blend` goes through the backend's blend layer.** Reason: BRIDGE-BACKENDS-020 already blends anything drawn between a push and a pop, and a foil reads as foil only with `Screen` or `Add` over the art. The band inside the layer is drawn by the platform's own drawing context, reached with `[UnsafeAccessor]`, since `ImmediateDrawingContext` draws no geometry.
- **A program shine supplies `position`, `tilt` and `size` on a copy of the effect's values.** Reason: one effect can serve several shines, each at its own lean, and the app's values stay what it set. Rejected: writing them into the effect, which would raise `Changed` for every shine and fight an app that animates the same names.
- **Only a `Shader` program is accepted.** Reason: the band is generated, not filtered; there is nothing beneath it within the shine for a color filter to map.
- **The draw operation holds the platform geometry of `Data`, as Avalonia's own `DrawGeometry` records it.** Reason: a `Geometry` builds its platform geometry on first use and reads its properties to do so, which throws off the UI thread; an operation holding the `Geometry` drew only when something else had built it first, and otherwise failed every frame, which stops the whole window from presenting while the shine is visible.
- **The draw operation redraws `Data`'s render bounds, not its `Bounds`.** Reason: they are what `DrawGeometry` redraws for a `Normal` shine, and `Bounds` leaves out curves without a stroke, which are still filled.

## Non-goals

None.

## Open items

None.
