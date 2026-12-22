---
id: BRIDGE-SHINE
title: Shine (glints and foils)
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto.Controls
sources:
  - MonacoLabs.Presto.Avalonia/Controls/Shine.cs
types:
  - Shine
tests:
  - ShineTests
  - BridgeAllocationTests
  - FoilCardsPageTests
upstream: []
depends:
  - BRIDGE-EFFECTS
  - BRIDGE-FOLLOW
  - CORE-MOTIONVALUE
---

# Shine (glints and foils)

## Purpose

`Shine` is a control laid over other content that draws a band of a gradient, filling its own bounds or a shape, and moves it across with `Position`. A `MotionValue`, a tween by name or a tilted control (`TiltOf`, BRIDGE-EFFECTS) drives it. With its default stops it is a white glint; with translucent rainbow stops repeated it is a foil, and with opaque metal stops over line art it is gold ink.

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

## Invariants

- A shine owns one brush, changed in place; its `Stops` are the caller's and are never modified.

## Edge cases

- With `SpreadMethod` `Pad`, the default, the end stops fill the rest of the shine, so a band that should end needs transparent end stops.
- `RestOpacity` is clamped to 0–1, and a `Band` below 0 counts as 0.
- Clearing `TiltOf` leaves `Position` where the lean had put it.
- `Stops` can be shared by several shines.

## Threading and lifetime

- UI thread only. The shine listens to the followed control only while it is in the visual tree.

## Reduced motion

- `Tilt` keeps a control flat under reduced motion, so a shine following it stays in its center at `RestOpacity`: a glint never shows and a foil stays still. A `Position` the app sets is drawn as given.
  - Pinned by `ShineTests.UnderReducedMotionTiltOfLeavesTheShineAtRest`.

## Allocation

- A moving shine costs the property changes of `Position` and of the brush's two ends, 304 bytes a frame (`BridgeAllocationTests.AMovingShineTicksWithinBudget`).

## Provenance

- No upstream counterpart.

## Decisions

- **`Shine` is a control, not an attached property or a recipe.** Reason: it draws a layer of its own between a card's art and its text, so it needs a place in the tree, and its position is state to drive rather than a timed animation. Rejected: extending `Shimmer`, whose `MaskSweep` hides and reveals the element itself.
- **The band moves by the gradient's start and end points.** Reason: Skia clamps stop offsets to 0–1, as `MaskSweep` found (BRIDGE-EFFECTS), and one brush changed in place does not re-record the control's drawing.
- **The shape is filled, not clipped.** Reason: a detailed `Data`, such as a card's whole line art, is cheaper to fill than to clip a rectangle to, and its edges are smoother. A stamped pattern is an ordinary `OpacityMask` on the shine.
- **`SpreadMethod` is exposed.** Reason: a glint is one band, while a foil covers the whole card with the band repeated; without it a foil would need stops for every repeat.
- **Full tilt rests the band on the edge rather than past it.** Reason: the pointer is at that edge, so light that had already left the card would go out just where the eye is. `Position` 0 and 1 stay outside, for a sweep that enters and leaves.
- **`RestOpacity` fades the shine by how far the card leans, and defaults to 0.** Reason: the default stops are a glint, which should not sit across a flat card, while a foil sets 1. Using both axes keeps the shine visible when the card leans across the band's direction, where `Position` stays at 0.5. It applies only with `TiltOf`, since a `Position` the app drives has no resting place. Rejected: a bool, which would make a glint pop in rather than fade; leaving it to the stops, which cannot depend on the tilt.
- **`Shine` blends with plain alpha.** Reason: it needs only Avalonia's own drawing, so it works on every head. Rejected for now: screen or overlay blending, which looks more like real foil but needs a custom Skia draw operation.

## Non-goals

- Blend modes other than alpha. BRIDGE-BACKENDS makes them possible; they stay a non-goal until something asks for them.
- A noise or diffraction shader.

## Open items

None.
