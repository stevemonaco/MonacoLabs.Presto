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
  - ParticleSceneTests
upstream: []
depends: []
---

# Render backends

## Purpose

The internal seam between the bridge's features and what draws them, for drawing Avalonia's own API cannot express. A feature describes what it draws as plain data and asks the backend of its drawing context to draw it, or asks the platform's backend for an outline as plain data; everything that names a SkiaSharp or Avalonia.Skia type is inside the Skia backend. BRIDGE-IMAGE and BRIDGE-DISTORT draw their filter layers through it, and BRIDGE-GLYPHS reads text and geometry outlines, for itself and for BRIDGE-SHAPES' morphs. BRIDGE-PARTICLES draws its blended particles through it, and BRIDGE-SCENES a scene's own blended drawing. It has no public types.

## Requirements

### Selection

- **BRIDGE-BACKENDS-001** — When the drawing context offers a Skia API lease, the Skia backend shall draw into it and report every feature supported.
  - Tests: `RenderBackendTests.AContextWithASkiaLeaseSelectsTheSkiaBackend`
- **BRIDGE-BACKENDS-002** — When the drawing context offers no Skia API lease, the neutral backend shall draw into it.
  - Tests: `RenderBackendTests.AContextWithoutASkiaLeaseSelectsTheNeutralBackendWhichSupportsNoFeature`
- **BRIDGE-BACKENDS-003** — The neutral backend shall report every feature unsupported: filter layers, blending and outlines.
  - Tests: `RenderBackendTests.AContextWithoutASkiaLeaseSelectsTheNeutralBackendWhichSupportsNoFeature`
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
- **BRIDGE-BACKENDS-022** — A fill shall draw rounded rectangles in order, each through its own transform, in its color at its opacity times the context's, and each combined by the blend with what is under it, the ones before it included. The Skia backend shall do it in one lease; the neutral backend does not support it.
  - Tests: `ParticleSceneTests.EveryShapeAddsEachParticleToTheOnesUnderIt`, `ParticleSceneTests.OverlappingParticlesBlendWithEachOtherAndTheControlUnderTheCanvas`, `ParticleSceneTests.ABlendedShapeKeepsItsRotationFlutterAndSize`
- **BRIDGE-BACKENDS-023** — The backend asked for by a caller that draws only bitmaps shall be the neutral one on every context, a Skia one included, so each bitmap also blends with the ones before it.
  - Tests: `RenderBackendTests.TheNeutralBackendsBlendCombinesABitmapWithTheBackdropUntilItsPop`, `ParticleSceneTests.EveryShapeAddsEachParticleToTheOnesUnderIt`

- **BRIDGE-BACKENDS-024** — A fill with a falloff above 0 shall draw the circle in its box, its alpha falling linearly to 0 at the edge over that outer part of the radius. The Skia backend shall cache one shader per color and falloff, and dispose all of them when a new one would exceed 1 024.
  - Tests: `ParticleSceneTests.AGlowFallsFromItsOpacityInTheCenterToNothingAtItsEdge`, `ParticleSceneTests.AFullGlowCacheDisposesItsShaders`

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
- The Skia canvas is leased only to push a layer, to pop one or to fill, never while Avalonia draws into it (BRIDGE-IMAGE Decisions).
- A draw queries its context for a backend once, again only for the backend that blends bitmaps, and once per `CompositorScene.PushBlend` of a blend other than `Normal`.

## Edge cases

- An empty chain draws a plain layer; the features draw without one when every effect is at identity.
- Asking a backend for a feature it does not support throws `NotSupportedException`; callers ask `Supports` first. The exception is a blend on the neutral backend of a drawing context, which applies to bitmaps although `Blending` is unsupported; a caller that draws only bitmaps pushes it without asking. The Skia backend chosen for reading outlines has no canvas, so it does not support filter layers or blending; neither does the neutral one chosen for that.
- On the Skia backend, drawings that overlap between one push and pop cover each other as usual and blend with the backdrop as one layer; on the neutral backend each bitmap also blends with the ones before it.
- A blend combines with whatever has been drawn into the surface it draws on: the controls beneath the canvas too, unless an ancestor is drawn into a layer of its own, as one with an `Effect` or an `OpacityMask` is, which then holds all there is to blend with.
- With `SkiaOptions.UseOpacitySaveLayer` set, Avalonia draws a bitmap's opacity through a layer of its own, so a bitmap drawn at an opacity under a bitmap blend is drawn as `Normal`.
- When Avalonia no longer has `ImmediateDrawingContext.PlatformImpl`, or `PushRenderOptions` and `PopRenderOptions` on `IDrawingContextImpl`, the neutral backend's first blend throws `MissingMethodException`.

## Threading and lifetime

- A chain is immutable data built on the UI thread. A backend is selected, and compiles, pushes and pops, on the thread that renders the context: the render thread, or the UI thread for an offscreen draw.
- A backend holds its context or that context's lease feature, so it lives no longer than one render. Outlines are read on the UI thread, through a backend without a context that is shared by every read; the Skia one caches a typeface per Avalonia glyph typeface (BRIDGE-GLYPHS).
- The paint and the falloff shaders of the Skia backend's fills outlive the render: they are held per thread, so without a lock, and the next fills reuse them.
- The compiled chain belongs to the draw operation's filter layer, which disposes it; each native stage is released once the next one holds its own reference to it.

## Reduced motion

- Not affected: the seam draws what the features ask for, and they apply the reduced form.

## Allocation

- Not budgeted. Each draw operation allocates its chain, and its first draw the native filters; each render allocates one backend, plus one per pushed scene blend, and on Skia a lease per push, pop or fill and a paint per pushed blend. A fill allocates 112 bytes, backend included, whatever the number of rectangles (BRIDGE-PARTICLES-086). Reading an outline allocates its segments, and for text an empty geometry to select the backend by.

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
- **Blending has a path on each backend.** Skia blends a layer of anything drawn, leased as filter layers are; the neutral backend sets `RenderOptions.BitmapBlendingMode`, which Avalonia applies to bitmaps only, so it reports `Blending` unsupported. Rejected: a feature of its own for bitmap blending, which no caller would ask for.
- **Blended particles are filled on the leased Skia canvas, not drawn as blended sprites.** Measured in a custom visual over a colored control, 1 000 overlapping 16 DIP discs added in 16 colors, median of 120 frames in Release, recording plus a synchronous GPU flush:

  | Path | Desktop (Windows, OpenGL) | Browser (WASM Release publish, headless Edge, WebGL) |
  |---|---|---|
  | `Normal` ellipses, for reference | 0.8 ms | 1.3 ms |
  | Tinted 64 px sprites under `BitmapBlendingMode` | 3.9 ms | 4.1 ms |
  | One Skia lease, a paint with the blend mode | 0.7 ms | 1.1 ms |
  | One Skia layer per particle | 18 to 25 ms | 12 ms |

  All three blended paths gave the same pixels on both heads, combined with the control under the visual and with each other. Reason: the lease costs what normal drawing does, and one rounded rectangle is exactly a rect, a rounded rect, a circle or a streak at any size, where a sprite would need a texture per color and would distort a corner radius or a streak's ends as it stretches. So where both paths are available the lease wins. Rejected: sprites, although they allocate nothing per frame; one layer around a system, inside which its particles cover each other instead of adding up.
- **Falloff shaders are cached per color, opaque, on a circle of radius 1.** Reason: the paint's alpha gives each particle its opacity and the canvas its size, so a system needs one shader per color. They are held by the backend's thread rather than by a scene. Reason: a shader depends on nothing of the scene's, and the seam needs no member to build and release one. Rejected: a white shader tinted by a color filter, which needs a filter per color instead.
- **Bitmaps blend through `BitmapBlendingMode` on Skia too.** Reason: Avalonia's `Bitmap` does not give out its Skia image, the mode applies to each bitmap on its own, and a layer per bitmap is the slow path above. Glyph runs do not give theirs out either and take no bitmap blend, so each blended glyph is a layer clipped to the glyph, which holds for the few dozen glyphs a scene can draw anyway (BRIDGE-PARTICLES).
- **A backend that blends only bitmaps draws every particle as `Normal`.** Reason: one answer for the app, `ParticleScene.SupportsBlending`, instead of one per shape. Rejected: blending `Bitmap` particles there alone.
- **The neutral blend reaches Avalonia's drawing context through `[UnsafeAccessor]`.** Reason: `ImmediateDrawingContext` has no `PushRenderOptions` in Avalonia 12.2; its `PlatformImpl` has one, but both are hidden from the reference assembly. The NativeAOT probe runs the accessors. Rejected: no blend on the neutral backend, since the accessors work.
- **The glitch's bands are computed before the seam.** `Distort` seeds the band heights and offsets, and the chain carries the results. Reason: every backend then draws the same bands without repeating the random sequence. Rejected: passing the seed and strength.

## Non-goals

- A second real backend, custom backends supplied by an app, and a separate Skia package.
- Lottie, which is a separate Skia-only package: it leases the canvas itself and calls the Skia backend's filter compiler directly.

## Open items

- None.
