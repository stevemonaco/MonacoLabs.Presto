# Shader effects that sample their source

## Why

`shader-foundation.md` covers programs that map a pixel's color or mask a layer. The effects that make shaders worth having, though, read their source at other coordinates:
- lenses, swirls and ripples,
- heat haze,
- chromatic splits by distance,
- page curls,
- every "gl-transitions"-style image transition that mixes two images by a progress value.

Skia's `SkImageFilters::RuntimeShader` would hand the layer to a program as a child, but SkiaSharp binds it in neither 3.119.4 nor 4.151.2. So the program needs the source as an image shader child. `FilteredImage` and `Distort` already hold that source as a bitmap: the image's own, and the snapshot's `WriteableBitmap`.

This also answers BRIDGE-EFFECTS' "No shader or pixel transitions" and BRIDGE-IMAGE's "transitions between arbitrary content" in part: any two images, with any transition a program can describe.

## What

**Source children:**
- **`content`.** A `ShaderEffect` whose `Shader` program declares `uniform shader content;` is a source effect. On `FilteredImage.Effect` it samples the image, after the built-in filters. On `Distort.Effect` it samples the child's snapshot. `content.eval(p)` takes `p` in DIPs, the coordinates `main` receives.
- **What `content` holds.** On `FilteredImage`, `content` is the image after the built-in filters, so a grade and a lens compose.
- **Edges.** Sampling outside the source clamps to its edge (`TileMode`, default `Clamp`; `Decal` gives transparency), as the built-in displacement extends the edges (BRIDGE-BACKENDS-008).

**Shader transitions:**
- **`ImageTransitionKind.Shader`** with `ImageTransition.Effect` swaps a `FilteredImage`'s source through a program that declares `uniform shader from; uniform shader to; uniform float progress;`. Each child is one image as the control would draw it, the effect properties included. `progress` runs from 0 to 1 on the transition's timing.
- **Other uniforms.** A transition's own uniforms (an angle, a seed, a tint) are set on its effect as on any other.
- **Without shader support.** Where the backend does not support shaders, the transition plays as a `Crossfade` on the same timing.

**Getting the source:**
- **Image sources.** For a bitmap source, the backend builds an `SKImage` from the bitmap's pixels, copied once per bitmap and render scaling, and cached as long as the draw operation's filter layer holds it.
- **`Distort`.** The snapshot's `WriteableBitmap` is copied the same way, once per snapshot (its existing retain and dispose counting covers the lifetime).
- **Non-bitmap sources.** A `DrawingImage` is rasterized once per size, as BRIDGE-IMAGE already does for filtering.

**What does not change:**
- The built-in transition kinds and their tuning, and `ImageTransition.Parse`: a shader transition has no string form, since it needs a program.
- `Distort`'s snapshot rules (when it is taken, refreshed and released).
- That filters run on the UI thread (BRIDGE-IMAGE).

## Decisions

**The source reaches the program as an image shader child, not through a runtime image filter.**
- Reason: SkiaSharp binds no runtime image filter. An image child is public API in both milestones and is how Skia's own filter is built underneath.
- Rejected: a native shim binding `sk_imagefilter_new_runtime_shader`, which would ship native code per head, WASM included.

**Pixels are copied into an `SKImage`, not reached through Avalonia's internals.**
- `Bitmap.CopyPixels` and `WriteableBitmap.Lock` are public, and the copy happens once per source, not per frame.
- Reason: `Bitmap` does not give out its Skia image (BRIDGE-BACKENDS Decisions). An `[UnsafeAccessor]` into Avalonia.Skia's immutable bitmap would save the copy, but would add a private name per bitmap type. Task 5 measures the copy before this is final.
- Rejected for now: the accessor. It comes back only if the measurement shows the copy costs more than a frame for a full-screen photo on Browser or Android.

**Coordinates are DIPs, with the image mapped by a local matrix.**
- Reason: a program then reads the same at any render scaling and source size, as the built-in elements' lengths do (BRIDGE-BACKENDS).
- The program never sees pixels.

**`content` is the filtered image.**
- Reason: the image's properties read as one pipeline (`Grayscale`, then the user's effect), as `Effect` already runs after the built-in filters in `shader-foundation.md`. An app wanting the raw bitmap leaves the built-in properties at identity.
- Rejected: the raw bitmap, which would make a grade vanish under a lens.

**Only `Clamp` and `Decal` tile modes.**
- Reason: they are the two edge behaviors the samples need (extended edges, and transparency past them).
- `Repeat` and `Mirror` are a backlog line, added when a sample asks.

**A shader transition falls back to a crossfade.**
- Reason: the swap must still happen where shaders are not supported, and a crossfade is the neutral kind the others start from.
- Rejected: drawing the new image at once, which loses the timing an app may await.

**Transitions take a program, rather than adding built-in kinds.**
- Reason: the samples (`shader-samples.md`) are where a handful of transitions (burn, swirl, ripple by distance) prove themselves first. Kinds that earn it move into the library in a later change.
- Rejected: shipping a transition catalog now, ahead of any use.

## Spec changes

**BRIDGE-SHADERS:**
- **Source effects.** A program that declares `content` samples the host's source in DIPs. Sampling outside the source follows `TileMode`.
- **Transition programs.** A transition program receives `from`, `to` and `progress`.
- **Source images.** Each source image is copied once per bitmap and scaling.

**BRIDGE-IMAGE:**
- **Added requirements:**
  - `ImageTransitionKind.Shader` plays its effect between the old and new image over the timing.
  - Without shader support it plays as `Crossfade`.
  - Without an `Effect` it throws `ArgumentException` when the transition begins.
- **Non-goals:** "transitions between arbitrary content" is narrowed to content that is not an image.

**BRIDGE-DISTORT:**
- **Added requirements:** a source effect samples the snapshot, and the snapshot's copy is released with the snapshot.

**BRIDGE-BACKENDS:**
- **Added requirements:** a `Program` element with an image child builds that child from the source's pixels once per filter layer, and releases it with the layer.
- **Allocation:** updated.

**BRIDGE-EFFECTS:** the "No shader or pixel transitions" non-goal is struck, pointing to BRIDGE-IMAGE and BRIDGE-SHADERS.

## Tasks

1. **Backend image child.** The pixel copy, the DIP local matrix, `TileMode` and its release with the layer. Tests: `RenderBackendTests`, with a program that mirrors `content` horizontally compared with a flipped bitmap, and `Clamp` against `Decal` at the edge.
2. **`FilteredImage` source effects.** Tests: `FilteredImageTests`, with a lens program magnifying the center, applied after `Grayscale`.
3. **`Distort` source effects.** Tests: `DistortTests`, with a program offsetting the snapshot, its copy made once while the effect animates, and released when the snapshot is.
4. **`ImageTransitionKind.Shader`.** Tests: `FilteredImageTests`, with `progress` 0 and 1 drawing the old and new image, a mid-way wipe program, the crossfade fallback on the neutral backend, and the missing effect throwing.
5. **Measure the pixel copy** on Desktop, Browser (WASM AOT Release) and Android for a 2 048 px photo, and record the numbers in the copy decision in BRIDGE-SHADERS.
6. **NativeAOT.** An AOT probe case for a source effect and a shader transition.
7. **Docs.** Update the specs, `PublicAPI.Unshipped.txt`, GUIDE.md (Image effects and Shaders sections) and CHANGELOG.
8. **Visual check on Desktop.** A lens following the pointer over a photo, and a shader transition on the Image effects slideshow, scrubbed and at full speed.

## Open questions

None.
