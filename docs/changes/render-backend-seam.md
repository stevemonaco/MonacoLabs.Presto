# A render backend seam for custom drawing

## Why

The bridge draws some things Avalonia's drawing API cannot express, by reaching into SkiaSharp directly:

| Feature | What it needs from Skia | Where |
|---|---|---|
| Image effects and transitions (BRIDGE-IMAGE) | a layer with an image-filter chain: color matrix, fractal-noise displacement, pixelate, dissolve, edge clamp | `Controls/ImageEffectDrawOperation.cs`, `ColorMatrix.cs` |
| `Distort` (BRIDGE-DISTORT) | a filtered layer over a snapshot: turbulence displacement, blur with the goo matrix, split color channels and shifted bands | `Controls/DistortDrawOperation.cs` |
| Glyph outlines, points and shards (BRIDGE-GLYPHS) | glyph paths from an `SKTypeface`, `SKPath` iteration, and Avalonia.Skia internals through `[UnsafeAccessor]` | `Text/GlyphOutlines.cs`, `GlyphContours.cs`, `GlyphPoints.cs`, `GlyphShards.cs` |
| Lottie (separate package) | Skottie | `MonacoLabs.Presto.Avalonia.Lottie` |

Every SkiaSharp call sits inside the class that uses it, and the bridge references `Avalonia.Skia` because "Skia is the renderer on every head the repo ships" (BRIDGE-IMAGE Decisions). That assumption is getting weaker:

- Avalonia is moving off SkiaSharp to its own binding (Avalonia.NSkia). When it does, `ISkiaSharpApiLeaseFeature`, `Avalonia.Skia`'s internal `GeometryImpl.FillPath` and `SkiaTypeface` go away or change shape, and the bridge's direct SkiaSharp references break at the package level, not only in behavior.
- An Impeller backend, or any custom one, has no Skia at all.
- New work wants the same mechanism: [particle-blending](particle-blending.md) needs blend modes, and Shine already rejected screen and overlay blending because it "needs a custom Skia draw operation" (BRIDGE-SHINE Decisions).

The fix is not a second backend today. It is to put the Skia dependency behind one internal seam, so the next backend is an implementation of that seam rather than a hunt through every feature.

## What

**One internal seam.** `MonacoLabs.Presto.Rendering` holds the backend-neutral description of what the bridge draws, and the interface a backend implements:

- **Filter layers.** A `FilterChain` is plain data: color matrix, displacement (fractal noise or turbulence, frequency, seed, amount, shift), pixelate, dissolve, blur, edge clamp, channel offset and band shift. `backend.TryPushFilterLayer(context, bounds, chain)` and `Pop`.
- **Blend layers and blended draws.** `TryPushBlend(context, blend)` for the [particle-blending](particle-blending.md) work. The `Blend` enum is Presto's own (`Normal`, `Add`, `Screen`, `Multiply`).
- **Glyph outlines.** `TryReadOutline(textLayout, …)` returns figures as point arrays and contour kinds, not `SKPath`s, so `GlyphContours`, `GlyphPoints` and `GlyphShards` work on Presto data.
- **Capabilities.** `Supports(RenderFeature)` per context, so each feature's fallback is decided in one place. Today's fallback rules (BRIDGE-IMAGE-016's unfiltered draw, BRIDGE-GLYPHS-012's `ArgumentException`) become "when the backend does not support X".

**The Skia backend.** Everything that names a SkiaSharp or Avalonia.Skia type moves to `Rendering/Skia/`: it turns a `FilterChain` into `SKImageFilter`s, leases the canvas, and reads glyph paths. No file outside that folder references SkiaSharp. A test enforces the rule, in the style of `SpecTests`.

**A neutral backend.** When the drawing context offers no Skia lease (headless without Skia, a future renderer), the neutral backend answers `Supports` with what Avalonia's own API can do: plain draws, and bitmap blending through `PushRenderOptions(RenderOptions with { BitmapBlendingMode = … })`. Everything else is reported unsupported, so features take their spec'd fallback instead of each checking for a lease.

**Selection.** The backend is chosen per drawing context: Skia when `ISkiaSharpApiLeaseFeature` is present, neutral otherwise. Glyph outlines, which run on the UI thread without a drawing context, ask the platform's render interface. A later NSkia or Impeller backend adds one more check to that choice.

Behavior does not change: every feature draws the same pixels on the shipped heads. Lottie stays a separate Skia-only package.

## Decisions

- **The seam is internal for now.** Reason: its shape is only proven once a second real backend exists, and a public interface would freeze it early. It is written as if it were public (no Skia types in its signatures, documented members), so opening it for custom backends later is a visibility change. Rejected: a public `IPrestoRenderBackend` now.
- **Effects are described as data, compiled by the backend.** Reason: the filter chain is what differs between backends; the control logic (rasters, snapshots, transitions, progress) does not. Data also makes the chains testable without drawing. Rejected: backend-specific draw-operation subclasses per feature, which would duplicate the control logic per backend.
- **Glyph outlines cross the seam as Presto geometry.** Reason: the contour classification, flattening and shard triangulation are pure geometry and already run on point arrays after flattening. Only reading the path needs Skia. Rejected: keeping `SKPath` in `GlyphContours`, which would tie the whole text pipeline to SkiaSharp.
- **The Skia backend stays in the bridge assembly in this change.** Reason: moving it to its own package (`MonacoLabs.Presto.Avalonia.Skia`) changes what apps reference and how the backend is registered under trimming and NativeAOT, which deserves its own decision once Avalonia.NSkia ships and its API is known. This change makes that move mechanical: one folder, one registration point. Rejected: splitting the package now.
- **Selection is by drawing-context feature, not by platform.** Reason: the same app can draw through Skia on screen and through another implementation offscreen or in headless tests. The feature query is what Avalonia exposes per context.

## Spec changes

**New spec `docs/specs/avalonia-bridge/render-backends.md` (BRIDGE-BACKENDS)**, owning no public type at first (the seam is internal):
- Requirements: backend selection per context; the Skia backend compiles each `FilterChain` element into the same filters as today (pixel tests carried over from BRIDGE-IMAGE and BRIDGE-DISTORT); the neutral backend reports only plain drawing and bitmap blending; `Supports` decides each fallback; no SkiaSharp reference outside `Rendering/Skia/`.
- Decisions: the four above.

**BRIDGE-IMAGE**: -016 restated as "when the backend does not support filter layers". The Decision "The bridge references `Avalonia.Skia`" moves to BRIDGE-BACKENDS. "Native filters belong to each draw operation" is kept, applied to the Skia backend's compiled chain.

**BRIDGE-DISTORT**: -010 restated as "when the backend does not support filter layers".

**BRIDGE-GLYPHS**: -005, -012, -015 and the edge case on missing Avalonia.Skia members restated through the backend ("when the backend cannot read outlines"); the Decision "Outlines are read through SkiaSharp" becomes "Outlines are read through the render backend; the Skia backend reads them as follows…".

**BRIDGE-SHINE**: the non-goal "Blend modes other than alpha" gets a note that it is unblocked by BRIDGE-BACKENDS. It stays a non-goal until someone asks for it.

**ARCHITECTURE**: a project-wide decision on the render seam and the Skia isolation rule; the provenance appendix is unaffected.

## Tasks

1. **Isolation test first.** A test listing the files that reference `SkiaSharp` or `Avalonia.Skia`, failing on any outside `Rendering/Skia/`. It starts with an allow-list of today's files that shrinks with each task.
2. **`FilterChain` and the Skia compiler.** Move `CreateFilter`, `Displace`, `Pixelate`, `Clamp` and `Dissolve` behind the seam. `ImageEffectDrawOperation` builds a chain and asks the backend. Tests: the existing BRIDGE-IMAGE pixel tests pass unchanged; a chain round-trip test per element.
3. **`Distort`.** Same move. Tests: existing BRIDGE-DISTORT tests unchanged.
4. **Glyph outlines.** `TryReadOutline` in the Skia backend; `GlyphContours`, `GlyphPoints` and `GlyphShards` take Presto figures. Tests: existing BRIDGE-GLYPHS tests unchanged, including the simulation and variable-font ones.
5. **Neutral backend and selection.** Tests: a context without the lease selects neutral; each feature takes its fallback; bitmap blending reports supported.
6. **Remove the allow-list.** The isolation test passes with only `Rendering/Skia/`.
7. **Verification.** AOT probe and the gallery's AOT smoke run; visual check on Desktop and the Browser head of Image effects, Ripple, Distort, Glyph lab, Kinetic poster and Particle type, compared frame by frame with the release build.
8. **Docs.** ARCHITECTURE decision; the guide's *Render thread* note that suggests "reach for the Skia lease feature" for path drawing says the seam is internal and the lease remains the app's own escape hatch; CHANGELOG under Changed (no API change).

## Open questions

- None for this change. Splitting the package and opening the seam are follow-ups, recorded in BACKLOG under BRIDGE-BACKENDS when this lands.
