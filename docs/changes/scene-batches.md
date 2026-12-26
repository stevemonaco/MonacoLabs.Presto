# Scene batches

## Why

A `CompositorScene` draws one item per call. That suits a cube or fifty dots, but not a globe with thousands of land dots and a hundred arcs, a network graph or a star map. The bridge already has the fast path for dots: `IRenderBackend.Fill` draws a span of rounded rectangles in one Skia lease, and 1 000 blended 16 DIP discs cost 0.7 ms against 18 to 25 ms with a layer each (BRIDGE-BACKENDS Decisions). Only `ParticleScene` can reach it. Lines have no such path, and a scene can only draw straight ones, one `DrawLine` at a time.

The [Live orders](live-orders-globe.md) page needs both.

## What

Two protected methods on `CompositorScene`, beside `PushBlend` and `FillShader`:

- **`FillDots(context, dots, blend)`** draws a `ReadOnlySpan<SceneDot>` in order. A dot is a center, a radius, a color and an opacity.
- **`StrokeLines(context, points, lines, blend)`** draws polylines. `points` is one span of `ScenePoint` for all of them, each point a position, a width and an opacity; a `SceneLine` names its range of points and its color. Width and opacity run evenly between points, so one line can taper to nothing: a comet's tail, an arc that fades as it passes behind a globe.

Both take spans over arrays the scene keeps, so a warm frame allocates only what `Fill` does today. Without a Skia lease both still draw, one item at a time and as `Normal`.

What does not change: scenes still have no path or geometry drawing, and no Skia type appears in the API.

## Decisions

- **Two shapes, not a general batch.** Reason: dots and tapering lines cover globes, graphs, trails and star fields, and each maps to one lease. Rejected: public vertices or a mesh, which hands triangulation and antialiasing to the app; exposing `RoundedFill`, whose transform per item is more than a dot needs.
- **A line carries width and opacity per point.** Reason: a trail is the common case, and faking one with segments of constant width shows its joints. Rejected: a gradient brush per line, which needs a shader each.
- **It falls back instead of returning false.** `FillShader` returns false because what stands in for a shader is the scene's choice; a dot has an obvious plain form. The scene can read whether blending is supported, as `ParticleScene.SupportsBlending` says.

## Spec changes

- **BRIDGE-SCENES**: new requirements for `FillDots`, `StrokeLines`, the empty span, a line of fewer than two points (draws nothing), the fallback, and the allocation of a warm frame. New types `SceneDot`, `ScenePoint` and `SceneLine`. The non-goal on path drawing gains "beyond `StrokeLines`".
- **BRIDGE-BACKENDS**: one new requirement, a stroke feature drawn in one lease. BRIDGE-BACKENDS-022 already covers the dots.

## Tasks

1. **Spike the stroke.** Compare a triangle strip through `DrawVertices` with a filled outline per line, at 100 lines of 48 points: time per frame, antialiasing at 1 DIP wide, and what a translucent line does where it crosses itself. Record the numbers in BRIDGE-BACKENDS. This settles the first open question.
2. `FillDots` over `Fill`, with render tests for order, opacity, blend and the fallback.
3. The stroke in the seam and `StrokeLines`, with render tests for a taper, a fade, two lines in one call and the fallback.
4. An allocation test beside `BridgeAllocationTests.CompositorSceneFramesWithinBudget`, the NativeAOT probe, `PublicAPI.Unshipped.txt` and a paragraph in GUIDE's compositor section.
5. Measure 6 000 dots and 100 lines a frame on Desktop (Release) and Browser, and record both.

## Open questions

- Can a triangle strip be antialiased well enough at 1 to 2 DIPs, or does each line need a filled outline? Task 1 answers it.
- Should `ParticleScene` trails move onto the new stroke? Proposed: not in this change; look again once the numbers are in.
