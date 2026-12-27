---
id: BRIDGE-DISTORT
title: Raster distortion
package: MonacoLabs.Presto.Avalonia.Controls
namespaces:
  - MonacoLabs.Presto.Controls
sources:
  - MonacoLabs.Presto.Avalonia.Controls/Controls/Distort.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/DistortDrawOperation.cs
  - MonacoLabs.Presto.Avalonia/Rendering/Skia/SkiaFilterCompiler.cs
types:
  - Distort
tests:
  - DistortTests
  - RenderBackendTests
upstream: []
depends:
  - BRIDGE-BACKENDS
  - BRIDGE-IMAGE
  - BRIDGE-SHADERS
  - CORE-REDUCED
---

# Raster distortion

## Purpose

`Distort` is a `Decorator` that draws its child through three raster effects built from Skia's image filters, as BRIDGE-IMAGE's effects are: a noise `Turbulence` displacement that `TurbulencePhase` makes flow, a `Goo` that fuses nearby shapes like metaballs, and a `Glitch` of split color channels and shifted bands, followed by a `ShaderEffect` (BRIDGE-SHADERS), whose source program samples the distorted snapshot as its `content`. It works on any content but is aimed at display text. Each effect is a plain styled property, so every Presto animation path drives it.

## Requirements

### Drawing

- **BRIDGE-DISTORT-001** — While every effect is at identity, the control shall draw its child live, holding no snapshot and pushing no layer.
  - Tests: `DistortTests.AtIdentityTheChildDrawsLiveWithNoSnapshot`
- **BRIDGE-DISTORT-002** (inherited) — The effects shall be at identity when `Turbulence` is 0, `Goo` is at most 0, `Glitch` is 0 and `ShaderEffect` is null.
  - Tests: `DistortTests.AtIdentityTheChildDrawsLiveWithNoSnapshot`, `DistortTests.AnAnimatedEffectDrawsBetweenFramesAndRevertsToTheLocalValue`, `DistortTests.ClearingTheShaderEffectDrawsTheChildLiveAgain`
- **BRIDGE-DISTORT-003** — When an effect leaves identity, the control shall snapshot its child at the render scaling and draw the snapshot where the child is, through the effects, instead of the child.
  - Tests: `DistortTests.EachEffectDrawsASnapshotThatChangesPixelsInsteadOfTheChild`, `DistortTests.TheSnapshotIsTakenAtTheRenderScaling`
- **BRIDGE-DISTORT-004** — While the snapshot is drawn, the child shall keep its layout and its own property values.
  - Tests: `DistortTests.TheHiddenChildKeepsItsLayoutAndItsOwnValues`
- **BRIDGE-DISTORT-005** — The effects shall draw within the control's bounds, so its `Padding` is the room they have around the child.
  - Tests: `DistortTests.TheEffectsDrawInThePaddingButNeverOutsideTheBounds`
- **BRIDGE-DISTORT-006** — When the child or any of its visual descendants redraws while an effect is active, including through a transform changed in place, the control shall take a new snapshot within a frame, and it shall not take one while nothing in the child redraws.
  - Tests: `DistortTests.AChildThatRedrawsWhileActiveIsSnapshottedAgain`
- **BRIDGE-DISTORT-019** — The control shall never request an animation frame itself: it shall check the child's subtree for a redraw only after its window commits a composition batch, so a held effect costs no frames once nothing changes, and an animated effect is checked on each frame its animation draws.
  - Tests: `DistortTests.AHeldEffectStopsCheckingForRedrawsOnceNothingChanges`, `DistortTests.AnAnimatedEffectIsCheckedEveryFrame`, `DistortTests.AChildThatRedrawsWhileActiveIsSnapshottedAgain`
- **BRIDGE-DISTORT-007** — When every effect returns to identity, the control shall dispose the snapshot and draw the child live again.
  - Tests: `DistortTests.AnAnimatedEffectDrawsBetweenFramesAndRevertsToTheLocalValue`
- **BRIDGE-DISTORT-008** — When the control detaches from the visual tree, it shall dispose the snapshot.
  - Tests: `DistortTests.DetachingDropsTheSnapshot`
- **BRIDGE-DISTORT-009** (inherited) — When `Child` changes, the control shall dispose the snapshot and draw the previous child live again.
  - Tests: `DistortTests.ANewChildDropsTheSnapshotAndShowsThePreviousChildAgain`
- **BRIDGE-DISTORT-010** (inherited) — When the backend does not support filter layers (BRIDGE-BACKENDS), the control shall draw the snapshot unfiltered and not throw.
  - Tests: `DistortTests.WithoutASkiaLeaseTheSnapshotDrawsUnfiltered`
- **BRIDGE-DISTORT-021** — When the control renders into an offscreen `RenderTargetBitmap` or snapshot, it shall dispose the draw operation immediately after the synchronous draw so the retained snapshot and native filters are released.
  - Tests: `DistortTests.RenderingDistortIntoAnOffscreenBitmapReleasesItsSnapshotRefCount`

### Effects

- **BRIDGE-DISTORT-011** — The effects shall apply in the order Turbulence → Goo → Glitch, each stage skipped at its identity value.
  - Tests: `DistortTests.TheEffectsApplyAsTurbulenceThenGooThenGlitch`, `DistortTests.EachEffectAtItsIdentityIsSkipped`, `RenderBackendTests.ADistortIsATurbulenceGooAndGlitchChain`, `RenderBackendTests.ADistortLeavesOutTheStagesAtIdentity`
- **BRIDGE-DISTORT-012** — `Turbulence` shall displace pixels by up to `Turbulence` DIPs through fractal noise of feature size `TurbulenceScale`, seeded with 0 and moved `TurbulencePhase × TurbulenceScale` DIPs along x, with the edges extended as BRIDGE-IMAGE's `Ripple` extends them.
  - Tests: `DistortTests.EachEffectDrawsASnapshotThatChangesPixelsInsteadOfTheChild`
- **BRIDGE-DISTORT-013** — `Goo` shall blur by a radius of `Goo` DIPs, converted to a sigma as `BlurEffect` converts its radius, and then map alpha to `19·a − 9`, so shapes closer than about the radius fuse with hard edges.
  - Tests: `DistortTests.EachEffectDrawsASnapshotThatChangesPixelsInsteadOfTheChild`
- **BRIDGE-DISTORT-014** — `Glitch` shall cut the bounds into 8 horizontal bands of heights seeded by its value, shift each band by a seeded offset within ±`Glitch` DIPs, then draw red shifted `Glitch` DIPs left and blue `Glitch` DIPs right of green, added together.
  - Tests: `DistortTests.EachEffectDrawsASnapshotThatChangesPixelsInsteadOfTheChild`
- **BRIDGE-DISTORT-015** (inherited) — A `TurbulenceScale` below 1e-3 shall be treated as 1e-3.
  - Tests: `DistortTests.ATurbulenceScaleBelowAThousandthIsAThousandth`

### Shader effect

- **BRIDGE-DISTORT-022** — `ShaderEffect` shall apply to the snapshot after the distortions, as BRIDGE-IMAGE-072 applies `FilteredImage.ShaderEffect`, its `p` in DIPs from the control's top left and a declared `float2 size` the control's size. The property is `FilteredImage.ShaderEffectProperty` added to this owner, so it rejects a `Blender` as BRIDGE-IMAGE-073 says.
  - Tests: `DistortTests.AShaderEffectTakesTheSnapshotAndFiltersIt`, `DistortTests.AShaderMaskHidesTheLeftHalfOfTheControl`, `RenderBackendTests.ADistortIsATurbulenceGooAndGlitchChain`
- **BRIDGE-DISTORT-023** — While `ShaderEffect` is set, the control shall draw the snapshot as for an active effect, retaking it and hit-testing as BRIDGE-DISTORT-006, 019 and the hit-test decision say; when it is cleared with every distortion at identity, the control shall draw the child live again.
  - Tests: `DistortTests.AShaderEffectTakesTheSnapshotAndFiltersIt`, `DistortTests.ClearingTheShaderEffectDrawsTheChildLiveAgain`
- **BRIDGE-DISTORT-024** — While the control is attached, a change of a uniform of its `ShaderEffect` shall redraw the snapshot with the new value, without retaking it.
  - Tests: `DistortTests.AChangedUniformRedrawsTheSnapshotWithoutRetakingIt`
- **BRIDGE-DISTORT-025** — When the `ShaderEffect`'s program is a source program (`uniform shader content;`, BRIDGE-SHADERS-040), the control shall fill its bounds through it instead of drawing the snapshot, its `content` the snapshot after the distortions, placed where the child is and sampled with `p` in DIPs from the control's top left, and past the snapshot's edge following the effect's `TileMode` (BRIDGE-SHADERS-041).
  - Tests: `DistortTests.ASourceEffectSamplesTheSnapshotPastItsEdgeByTheTileMode`, `DistortTests.AnAnimatedSourceUniformCopiesTheSnapshotOnceWithoutRetakingIt`, `DistortTests.UnderReducedMotionASourceEffectSamplesTheUndistortedSnapshot`
- **BRIDGE-DISTORT-026** — The backend's copy of a snapshot's pixels for a source effect shall be made at most once per snapshot, however many draws sample it, and released with the snapshot: when it is retaken after the child redraws, and on a draw at identity, a `Child` change or a detach, once the last draw operation holding it lets go.
  - Tests: `DistortTests.AnAnimatedSourceUniformCopiesTheSnapshotOnceWithoutRetakingIt`, `DistortTests.AChildRedrawRetakesTheSnapshotWithOneNewCopyAndReleasesTheOld`, `DistortTests.TheCopyIsReleasedWithTheSnapshot`

### Animating the properties

- **BRIDGE-DISTORT-016** — Every effect and its tuning shall be an ordinary styled property that affects render, so `Animate`, builders, `Motion` states, bindings, style setters and `Revert` work on it unchanged.
  - Tests: `DistortTests.AnAnimatedEffectDrawsBetweenFramesAndRevertsToTheLocalValue`

### Defaults

- **BRIDGE-DISTORT-017** — When not set, `Turbulence`, `TurbulencePhase`, `Goo` and `Glitch` shall be 0 and `TurbulenceScale` 32 DIPs.
  - Tests: `DistortTests.TheDefaultsAreIdentityWithA32DipTurbulenceScale`

### Reduced motion

- **BRIDGE-DISTORT-018** — While `ReducedMotion` is set, read at each draw, the three distortions shall draw as at identity: with no `ShaderEffect`, the child live with no snapshot; with one, the snapshot through the `ShaderEffect` alone, a source effect's `content` the undistorted snapshot.
  - Tests: `DistortTests.UnderReducedMotionEveryEffectDrawsAsIdentity`, `DistortTests.UnderReducedMotionAShaderEffectStillAppliesWithoutTheDistortions`, `DistortTests.UnderReducedMotionASourceEffectSamplesTheUndistortedSnapshot`
- **BRIDGE-DISTORT-020** — When the flags change, the control shall redraw.
  - Tests: `DistortTests.AFlagChangeRedrawsAtOnce`

## Invariants

- The control holds a snapshot exactly while it draws one: from the first draw with an effect active until a draw at identity, a `Child` change or a detach.
- While a snapshot is held, the child's composition visual is scaled to nothing, and its previous scale is restored when the snapshot is released.
- Each draw operation retains the snapshot it draws, and the last holder disposes it, so the render thread never draws a disposed bitmap.

## Edge cases

- A negative `Turbulence` displaces the other way and is not identity; a negative `Glitch` mirrors the shifts and is not identity; a negative `Goo` is identity.
- The snapshot covers the child's bounds, so anything the child draws outside them (a render transform or overflow) is cut off while an effect is active.
- A new snapshot is taken from the frame after the child redraws, so for that frame the previous snapshot shows.
- A compositor animation of the child's scale (`AnimateOnCompositor`) conflicts with the hiding while an effect is active.
- Under a source effect the distortions reach only as far as the snapshot's rect, since `content` is the snapshot drawn through them at its own size; past it `TileMode` applies, so the padding shows what the program samples there.
- When Avalonia no longer has `CompositionDrawListVisual.DrawList` or `Compositor.AfterCommit`, the first active effect throws `MissingMethodException`.

## Threading and lifetime

- UI thread only: properties, snapshots and `Render` run on the UI thread; the draw operation builds its filter chain on the UI thread, compiles it on the render thread the first time it draws, and owns the compiled chain, disposed with the operation.
- While a snapshot is held, the control checks the child's subtree for redraws after each commit of its window's compositor, on the UI thread, and stops when the snapshot is released.
- While attached, the control is registered for its engine's `ReducedMotionChanged` signal (BRIDGE-REDUCED).
- The control subscribes to its `ShaderEffect`'s `Changed` only while attached, and drops the subscription when the property changes. Each draw carries a snapshot of the uniform values taken on the UI thread.
- Each snapshot owns one source holder (BRIDGE-SHADERS-043) over its bitmap, created with it. A source effect's first draw makes the holder's pixel copy on the thread that renders, and the copy is released with the snapshot, by whichever of the control and its draw operations lets go last, possibly on the render thread.

## Reduced motion

- The three distortions draw as identity, while a `ShaderEffect` still applies (BRIDGE-DISTORT-018); the property values themselves are untouched, so they apply again once `ReducedMotion` is cleared, which redraws the control (BRIDGE-DISTORT-020).

## Allocation

- Not budgeted. Each draw with an effect active creates native filters, as BRIDGE-IMAGE's do; each redraw of the child allocates a new snapshot bitmap; each redraw check walks the child's subtree. Under a source effect, the first draw of each snapshot allocates its pixel copy, and each draw operation's first draw its `content` child (BRIDGE-BACKENDS Allocation).

## Provenance

- No upstream counterpart. anime.js leaves raster effects to CSS and SVG filters; `Goo` is the classic SVG goo filter.

## Decisions

- **Raster distortion uses Skia built-in filters, as image effects do; `ShaderEffect` is the shader path.** Reason: turbulence, displacement, blur and color matrix cover liquid, goo and glitch with no program, as BRIDGE-IMAGE's built-ins do, and a user's own SkSL runs through `ShaderEffect`, as on `FilteredImage`. `Distort` is a decorator rather than filters on arbitrary visuals because a draw operation cannot render child visuals, so it draws a snapshot while active.
- **Identity draws the child live.** Reason: at rest the content stays crisp and costs nothing, as BRIDGE-IMAGE's identity draws plain.
- **The child is hidden by scaling its composition visual to nothing.** Reason: the child keeps its layout and every property a user or Presto may animate (`Opacity`, `Clip`, `OpacityMask`, `RenderTransform`), and Avalonia re-syncs every other composition property from the control whenever it redraws, which would show the child again. Rejected: writing the child's `Opacity`, `OpacityMask` or `Clip` (conflicts with animations at the same priority), and moving it out of the visual tree (a detach completes its animations).
- **A redraw is detected through the composition draw lists of the child's subtree.** Each render of a visual replaces its draw list, read through `[UnsafeAccessor]` as the Skia backend reads Avalonia.Skia's path (BRIDGE-BACKENDS), and compared after each commit while a snapshot is held (see the next decision). Reason: Avalonia raises no event when a visual is invalidated, and Presto changes transforms and brushes in place, which raises no property change. Rejected: property-change subscriptions (miss in-place changes) and a snapshot every frame.
- **The redraw check runs after each commit, not on a frame request.** The control subscribes, through `[UnsafeAccessor]`, to the compositor's internal `AfterCommit`, which runs on the UI thread after every batch and so after every redraw. Reason: a redraw always ends in a commit, while a frame request every frame kept a static `Distort` rendering at the display rate with nothing changing. Rejected: polling through `TopLevel.RequestAnimationFrame` (the earlier design), and stopping the poll after idle frames, which misses a later redraw.
- **A distorted child is hit-tested over the control's bounds.** While an effect is active, the draw operation reports a hit anywhere in the control's bounds, and the child, scaled to nothing, is not hit. Reason: displaced, blurred and shifted pixels no longer sit where the child's layout is, so the bounds are the only stable hit area; the control is aimed at display text, which takes no input.
- **The snapshot is drawn at the render scaling through `VisualSnapshot`.** Reason: a 96-DPI bitmap at device resolution draws one pixel per device pixel, so text stays sharp on scaled displays.
- **The filters cover the control's bounds, not the child's.** Reason: displacement, blur and glitch need room around the child; `Padding` gives it.
- **`Turbulence` reuses image effects' `Ripple` displacement.** Fractal noise, edge extension and a crop to the bounds, seeded with 0. Reason: one displacement implementation; fractal noise is centered so the content does not drift. Rejected: a `Seed` property, which nothing asked for.
- **`TurbulencePhase` moves the noise along x in multiples of `TurbulenceScale`.** Reason: Skia's fractal noise has no time axis, translating it makes the distortion flow along a line of text, and scale units tie the speed to the feature size.
- **`Goo` is a blur radius followed by the SVG goo threshold.** The radius converts as `BlurEffect`'s does, and alpha maps to `19·a − 9`. Reason: the well-known metaball look, with a radius that reads like Avalonia's own blur.
- **`Glitch` is seeded by its own value.** Reason: no extra property; a held strength holds still and an animated one flickers, which is what a glitch does. Rejected: a `GlitchSeed` property.
- **Reduced motion draws the distortions as identity, but not a `ShaderEffect`.** Reason: distortion is a large, continuous motion, which is what reduced motion opts out of; a grade or mask is not motion, and animations of its uniforms already follow the engine's reduced-motion rules. Rejected: dropping the `ShaderEffect` too, which would change a still picture's colors under reduced motion.
- **An app warms the first effect with `UsePresto(o => o.WarmUpFilters())`, not the control itself.** The first effect in a process builds its filters' GPU work on the render thread, which no offscreen draw warms (BRIDGE-INIT). Measured on the Kinetic poster's Melt (`--page kinetic-poster`, Melt pressed 4 s after load), as the longest gap between frame callbacks in the first five frames, three runs each, on a Ryzen 9 9950X with an Arc B580 at 60 Hz, Windows 11, Desktop Release: under the JIT 55–59 ms without the warm-up and 21–26 ms with it; under NativeAOT 52–55 ms without and 13–26 ms with it. The gallery's `--warm-up on` turns it on. Browser: manual — the WASM head was not timed. Reason: the cost is per process, not per control, so it belongs with the startup work every app already runs; the AOT numbers show it is native Skia work, not JIT. Rejected: warming each `Distort` when it attaches, which pays per control and still draws offscreen.
- **A source effect's `content` is the distorted snapshot, placed where the child is.** The turbulence, goo and glitch become the child's own chain, and the child is drawn at the snapshot's rect. Reason: the control reads as one pipeline, as BRIDGE-IMAGE's `content` is the filtered image, and the child's rect keeps `p` and the snapshot in the same DIPs, so `content.eval(p)` draws the child where it is laid out. Rejected: the raw snapshot, which would make the distortions vanish under a source effect.
- **The snapshot owns its source holder.** Reason: a `Distort` draws one bitmap, so one holder created with the snapshot gives one copy per snapshot, and the snapshot's existing reference counting releases it with the bitmap. Rejected: a per-bitmap list swept after each render, as BRIDGE-IMAGE keeps for its several images.
- **Offscreen draws dispose the operation when `operation.Rendered` is set.** `DistortDrawOperation` records `Rendered` at the start of `Render` and makes `Dispose` idempotent; `Distort.Render` disposes it right after `context.Custom(operation)` whenever `Rendered` is true, and `Snapshot` carries a finalizer fallback suppressed when its reference count reaches zero. Reason: Avalonia's immediate offscreen `DrawingContext` (`RenderTargetBitmap`, `VisualSnapshot`, `Presence` exit ghosts, `Recipes.ThemeReveal`, nested `Distort`) runs `Render` synchronously and never calls `Dispose`, which otherwise leaks the retained snapshot bitmap and native Skia paint/filters; the compositor defers `Render` and disposes the operation itself. Rejected: inspecting the `DrawingContext` concrete type via reflection or `[UnsafeAccessor]`.

## Non-goals

- Filters on arbitrary visuals without a decorator, and compositor-thread animation of the effects.

## Open items

- The Browser (WASM) head was not timed for the filter warm-up: Melt's first frame gap with and without `WarmUpFilters()`.
- A brush changed in place in the child (a `SolidColorBrush.Color` write) updates the compositor's brush without redrawing the child, so no draw list changes and the snapshot keeps the old color while an effect is active. The per-frame check missed it too: `AChildThatRedrawsWhileActiveIsSnapshottedAgain` passed only because that check's first run saw the child's first draw, and now replaces the brush instead.
- On the Desktop Liquid type page and in the Kinetic poster's Melt act, `Turbulence` frays the edges of display text into hard one-pixel serrations rather than a smooth ripple: the displacement samples the snapshot unfiltered and the second noise octave adds fine roughness. Filtered sampling or a single octave would read more like liquid.
