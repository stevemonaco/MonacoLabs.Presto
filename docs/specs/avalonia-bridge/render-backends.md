---
id: BRIDGE-BACKENDS
title: Render backends
package: MonacoLabs.Presto.Avalonia
namespaces: []
sources:
  - MonacoLabs.Presto.Avalonia/Rendering
types: []
tests:
  - RenderBackendTests
  - FilteredImageTests
  - DistortTests
  - GlyphOutlineTests
upstream: []
depends: []
---

# Render backends

## Purpose

The internal seam between the bridge's features and what draws them, for drawing Avalonia's own API cannot express. A feature describes what it draws as plain data and asks the backend of its drawing context to draw it, or asks the platform's backend for an outline as plain data; everything that names a SkiaSharp or Avalonia.Skia type is inside the Skia backend. BRIDGE-IMAGE and BRIDGE-DISTORT draw their filter layers through it, and BRIDGE-GLYPHS reads text and geometry outlines, for itself and for BRIDGE-SHAPES' morphs. It can also blend what is drawn, which no feature uses yet. It has no public types.

## Requirements

### Selection

- **BRIDGE-BACKENDS-001** — When the drawing context offers a Skia API lease, the Skia backend shall draw into it and report every feature supported.
  - Tests: `RenderBackendTests.AContextWithASkiaLeaseSelectsTheSkiaBackend`
- **BRIDGE-BACKENDS-002** — When the drawing context offers no Skia API lease, the neutral backend shall draw into it.
  - Tests: `RenderBackendTests.AContextWithoutASkiaLeaseSelectsTheNeutralBackendWhichBlendsOnlyBitmaps`
- **BRIDGE-BACKENDS-003** — The neutral backend of a drawing context shall report bitmap blending supported, and filter layers, blending of other drawings and outlines unsupported.
  - Tests: `RenderBackendTests.AContextWithoutASkiaLeaseSelectsTheNeutralBackendWhichBlendsOnlyBitmaps`
- **BRIDGE-BACKENDS-016** — When an outline is read, on the UI thread with no drawing context, the backend shall be the Skia one when Avalonia.Skia built the platform's geometries, and otherwise the neutral one, which shall report outlines unsupported.
  - Tests: `RenderBackendTests.AGeometrySkiaDidNotBuildSelectsTheNeutralBackendWhichReadsNoOutline`
- **BRIDGE-BACKENDS-004** — When the backend reports a feature unsupported, the caller shall take that feature's own fallback; for a filter layer, the bitmap unfiltered.
  - Tests: `FilteredImageTests.WithoutASkiaLeaseAFilteredDrawDrawsTheBitmapUnfilteredAndDoesNotThrow`, `DistortTests.WithoutASkiaLeaseTheSnapshotDrawsUnfiltered`

### Filter layers

- **BRIDGE-BACKENDS-005** — A filter layer shall apply its chain's elements in order, each to the previous one's output.
  - Tests: `DistortTests.TheEffectsApplyAsTurbulenceThenGooThenGlitch`, `FilteredImageTests.ColorFiltersApplyToThePixelsADissolveKeeps`
- **BRIDGE-BACKENDS-006** — A filter layer shall compile its chain once, on its first draw, whatever the number of draws, and release the compiled chain when it is disposed.
  - Tests: `RenderBackendTests.AFilterLayerCompilesOnceAndReleasesItsFilterWhenDisposed`
- **BRIDGE-BACKENDS-007** — The matrix element shall map every pixel's color through its 5×4 matrix, with offsets in 0..1 units.
  - Tests: `RenderBackendTests.AMatrixMapsTheColors`, `FilteredImageTests.InvertTurnsRedCyan`
- **BRIDGE-BACKENDS-008** — The displacement element shall move pixels by up to its amount through seeded fractal noise, moved along x by its shift, with the edges extended and the result cropped to the layer.
  - Tests: `RenderBackendTests.ADisplacementFraysTheEdgesWithinTheAmount`, `FilteredImageTests.RippleKeepsTheEdgesOpaque`
- **BRIDGE-BACKENDS-009** — The pixelate element shall draw uniform blocks from the layer's top left, each one nearest-sampled pixel, with the edges extended.
  - Tests: `RenderBackendTests.APixelationSamplesOnePixelPerBlock`, `FilteredImageTests.PixelateDrawsPartialEdgeBlocksOpaque`
- **BRIDGE-BACKENDS-010** — The dissolve element shall hide pixels where seeded fractal noise is below the threshold its amount sets, and all of them at 1.
  - Tests: `RenderBackendTests.ADissolveHidesPixelsByItsAmount`
- **BRIDGE-BACKENDS-011** — The wipe element shall hide what is ahead of a feathered linear edge at its angle.
  - Tests: `RenderBackendTests.AWipeHidesWhatIsAheadOfItsEdge`
- **BRIDGE-BACKENDS-012** — The blur element shall blur by its radius, converted to a sigma as `BlurEffect` converts its own.
  - Tests: `RenderBackendTests.ABlurSpreadsTheEdges`
- **BRIDGE-BACKENDS-013** — The band shift element shall move each of its horizontal bands along x by that band's offset.
  - Tests: `RenderBackendTests.ABandShiftMovesEachBandByItsOwnOffset`
- **BRIDGE-BACKENDS-014** — The channel offset element shall move red left and blue right of green by its shift and add the three back together.
  - Tests: `RenderBackendTests.AChannelOffsetSplitsRedLeftAndBlueRight`

### Blending

- **BRIDGE-BACKENDS-020** — Between the push and the pop of a blend, the Skia backend shall combine whatever is drawn with what is under it: over it for `Normal`, added and clamped at white for `Add`, brightened for `Screen` and darkened for `Multiply`. What is drawn after the pop shall not be blended.
  - Tests: `RenderBackendTests.ABlendCombinesAnyDrawingWithTheBackdropUntilItsPop`
- **BRIDGE-BACKENDS-021** — Between the push and the pop of a blend, the neutral backend shall combine each bitmap drawn with what is under it, to the same colors as BRIDGE-BACKENDS-020.
  - Tests: `RenderBackendTests.TheNeutralBackendsBlendCombinesABitmapWithTheBackdropUntilItsPop`

### Outlines

- **BRIDGE-BACKENDS-017** — Reading a geometry shall return its figures' segments in path order (move, line, quadratic, conic with its weight, cubic, close), curves kept, each with its points from its start to its end.
  - Tests: `RenderBackendTests.AGeometrysFiguresComeBackAsTheSameSegments`, `RenderBackendTests.AGeometryBuiltFromAnOutlineIsTheOneItsPathDataParsesTo`
- **BRIDGE-BACKENDS-018** — Reading a range of a text layout shall return the segments of the glyphs shaped for it, in the layout's coordinates (BRIDGE-GLYPHS-004, -005, -018).
  - Tests: `GlyphOutlineTests.AGraphemesOutlineInContextIsTheGlyphTheBlockDraws`, `GlyphOutlineTests.EmojiHasAnEmptyOutline`
- **BRIDGE-BACKENDS-019** — When the backend cannot read outlines, a text outline shall be empty, so an outline split makes a text piece of the character; a morph shall run as one figure; and `GlyphShards.Of` and `GlyphPoints.Sample` shall throw `ArgumentException`.
  - Tests: `RenderBackendTests.WithoutOutlinesATextOutlineIsEmptyAndItsPieceIsText`, `RenderBackendTests.WithoutOutlinesAMorphOfSeveralFiguresRunsAsOne`, `RenderBackendTests.WithoutOutlinesShardsAndPointsThrow`

### Isolation

- **BRIDGE-BACKENDS-015** — No source file of the bridge outside `Rendering/Skia/` shall name a SkiaSharp or Avalonia.Skia type, comments included.
  - Tests: `RenderBackendTests.OnlyTheSkiaBackendReferencesSkia`

## Invariants

- No member of the seam has a Skia type in its signature.
- The Skia canvas is leased only to push and only to pop a layer, never while Avalonia draws into it (BRIDGE-IMAGE Decisions).
- A draw queries its context for a backend once.

## Edge cases

- An empty chain draws a plain layer; the features draw without one when every effect is at identity.
- Asking a backend for a feature it does not support throws `NotSupportedException`; callers ask `Supports` first. The Skia backend chosen for reading outlines has no canvas, so it does not support filter layers or blending; neither does the neutral one chosen for that.
- On the Skia backend, drawings that overlap between one push and pop cover each other as usual and blend with the backdrop as one layer; on the neutral backend each bitmap also blends with the ones before it.
- When Avalonia no longer has `ImmediateDrawingContext.PlatformImpl`, or `PushRenderOptions` and `PopRenderOptions` on `IDrawingContextImpl`, the neutral backend's first blend throws `MissingMethodException`.

## Threading and lifetime

- A chain is immutable data built on the UI thread. A backend is selected, and compiles, pushes and pops, on the thread that renders the context: the render thread, or the UI thread for an offscreen draw.
- A backend holds its context or that context's lease feature, so it lives no longer than one render. Outlines are read on the UI thread, through a backend without a context that is shared by every read; the Skia one caches a typeface per Avalonia glyph typeface (BRIDGE-GLYPHS).
- The compiled chain belongs to the draw operation's filter layer, which disposes it; each native stage is released once the next one holds its own reference to it.

## Reduced motion

- Not affected: the seam draws what the features ask for, and they apply the reduced form.

## Allocation

- Not budgeted. Each draw operation allocates its chain, and its first draw the native filters; each render allocates one backend, and each blend on Skia one paint. Reading an outline allocates its segments, and for text an empty geometry to select the backend by.

## Provenance

- No upstream counterpart.

## Decisions

- **The seam is internal for now.** Reason: its shape is only proven once a second real backend exists, and a public interface would freeze it early. It is written as if it were public (no Skia types in its signatures, documented members), so opening it for custom backends later is a visibility change. Rejected: a public `IPrestoRenderBackend` now.
- **Effects are described as data, compiled by the backend.** Reason: the filter chain is what differs between backends; the control logic (rasters, snapshots, transitions, progress) does not. Data also makes the chains testable without drawing. Rejected: backend-specific draw-operation subclasses per feature, which would duplicate the control logic per backend.
- **Glyph outlines cross the seam as Presto geometry.** An outline is an array of segments that keep their curves, in single precision as the renderer holds them. Reason: the contour classification, flattening and shard triangulation are pure geometry and already run on point arrays after flattening. Only reading the path needs Skia. Rejected: keeping `SKPath` in `GlyphContours`, which would tie the whole text pipeline to SkiaSharp; points flattened by the backend, since the public outline keeps its curves (BRIDGE-GLYPHS Decisions).
- **The Skia backend stays in the bridge assembly.** Reason: moving it to its own package (`MonacoLabs.Presto.Avalonia.Skia`) changes what apps reference and how the backend is registered under trimming and NativeAOT, which deserves its own decision once Avalonia.NSkia ships and its API is known. The seam makes that move mechanical: one folder, one registration point. Rejected: splitting the package now.
- **Selection is by drawing-context feature, not by platform.** Reason: the same app can draw through Skia on screen and through another implementation offscreen or in headless tests. The feature query is what Avalonia exposes per context. Rejected: one backend chosen for the platform at startup, which would be wrong for such a context.
- **An outline's backend is chosen by the assembly of a geometry's platform implementation.** A geometry is judged by its own, text by an empty geometry's. Reason: the read has no drawing context to query, and the implementation is what the Skia backend reads. Rejected: asking `AvaloniaLocator` for the render interface, which Avalonia marks as private API.
- **The bridge references `Avalonia.Skia`.** Reason: it provides the lease feature and SkiaSharp, Skia is the renderer on every head the repo ships, and every head already carries it.
- **Blending has a path on each backend, and no feature uses it yet.** Skia blends a layer of anything drawn, leased as filter layers are; the neutral backend sets `RenderOptions.BitmapBlendingMode`, which Avalonia applies to bitmaps only, so `Supports` tells `BitmapBlending` from `Blending`. Reason: the seam's shape has to hold for both before a feature builds on it. Which path particles and scenes take is decided by the measurements that work starts with.
- **The neutral blend reaches Avalonia's drawing context through `[UnsafeAccessor]`.** Reason: `ImmediateDrawingContext` has no `PushRenderOptions` in Avalonia 12.2; its `PlatformImpl` has one, but both are hidden from the reference assembly. The NativeAOT probe runs the accessors. Rejected: reporting bitmap blending unsupported, since the accessors work.
- **The glitch's bands are computed before the seam.** `Distort` seeds the band heights and offsets, and the chain carries the results. Reason: every backend then draws the same bands without repeating the random sequence. Rejected: passing the seed and strength.

## Non-goals

- A second real backend, custom backends supplied by an app, and a separate Skia package.
- Lottie, which is a separate Skia-only package: it leases the canvas itself and calls the Skia backend's filter compiler directly.

## Open items

- None.
