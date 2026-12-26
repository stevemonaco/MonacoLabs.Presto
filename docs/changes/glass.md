# Glass

## Why

Glass that bends what is behind it is the material of the moment. Apple made it a system look, and the web copies it with shaders: [Aceternity](https://ui.aceternity.com/components) and [React Bits](https://reactbits.dev/c/components) both ship one, and a [Codrops grid](https://tympanus.net/codrops/2026/09/08/building-an-infinite-liquid-glass-grid-with-three-js-webgpu-and-tsl/) shows the full recipe: refraction, a beveled edge, color fringing and a lit rim.

The web has a handicap here, because a page's shader cannot normally read the live page behind it. The Codrops cards refract their own video, and the [demo that bends light around real controls](https://aiuxplayground.com/playground/liquid-dom-showcase) needs an experimental browser flag. A Presto app draws everything on one surface, so live refraction of real controls is within reach.

Today Presto can only blur a backdrop. `BackdropBlur` drives Avalonia's `BackdropEffect`, which takes a blur or a drop shadow and no shader, and `Distort` and `FilteredImage` programs sample only their own child or image.

## What

A decorator, `Glass`, whose background is what lies behind it, bent through a rounded slab.

- **Look.** `Thickness` and `Bevel` set how far the edge bends light, `Dispersion` the color fringe, `Frost` the blur, `Tint` a color over it, and `Rim` the lit edge with its `LightAngle`. All are plain numbers and colors, animated by name like any property.
- **Content.** The child is drawn on top, unbent and fully interactive.
- **Merging.** Glass panels in one `GlassGroup` that come close flow into one shape and part again.
- **Your own program.** `Glass.ShaderEffect` takes a source `ShaderEffect` whose `content` is the backdrop, for looks the built-in one does not cover.

Where shaders do not draw, or the backdrop cannot be read, `Glass` is a frosted panel: `BackdropBlur` where it works, and the tint alone where it does not.

Under reduced motion nothing changes by itself: glass moves only when something animates it.

A Demo page, `--page glass`: a player bar over a scrolling photo wall, a lens to drag across text, a toolbar whose buttons merge and part, and a slider for each property.

## Decisions

In the draft spec, [BRIDGE-GLASS](../specs/avalonia-bridge/glass.md), with the spike's.

## Spec changes

- A new spec, `avalonia-bridge/glass.md` (BRIDGE-GLASS), drafted after the spike.
- **BRIDGE-BACKENDS**: a new feature, reading the drawn surface within some bounds as an image child, unsupported on the neutral backend.
- **BRIDGE-SHADERS**: the backdrop joins the hosts that bind `content`.

## Tasks

1. **Spike reading the backdrop. The change stops here if it fails.** Draw a control that snapshots the leased surface under itself and bends it, over a scrolling list, and answer three things:
   - *Is the picture right when only part of the window redraws?* Beneath the glass, pixels outside the redrawn area hold last frame's glass, which would be bent again. Avalonia solves this for `BackdropEffect` by tracking what lies under it, so the first thing to try is a `BackdropEffect` blur on the same visual, with the glass sampling its result.
   - *What happens inside a layer?* Under an ancestor with opacity, an effect or a mask, the surface does not hold the backdrop; Avalonia has an `IsBackdropSamplingSafe` check for the same reason.
   - *What does it cost?* The comparison is `BackdropBlur`: 1.24 ms average and 4.5 ms peak for a 420×132 card (BRIDGE-EFFECTS). Measure one and four panels on Desktop and in the Browser head.
2. The draft spec, with the spike's numbers in its Decisions.
3. The seam's backdrop read, with render tests on a raster surface.
4. The glass program and `Glass`, with tests for the uniforms, the fallback, hit testing of the child and corner radii.
5. `GlassGroup`, with tests for panels joining, parting and leaving mid-merge.
6. `Glass.ShaderEffect` (first proposed as `Glass.Effect`, which would hide `Visual.Effect`).
7. The Glass page, its tests, and a look at it on Desktop in both themes, wide and at 360 DIPs.
8. GUIDE with its Platforms table, `PublicAPI.Unshipped.txt`, the NativeAOT probe and ARCHITECTURE section 5.

## Open questions

- ~~Does a public path exist to a correct backdrop, or does Avalonia need to accept a custom backdrop effect?~~ Settled by the spike: a path exists. The picture needs public API only; telling whether a layer is open needs one `[UnsafeAccessor]`. No issue is needed.
- ~~Is text on glass legible over any backdrop?~~ Settled: not with the default tint, and no default could promise it for both light and dark text; the tints that do are in BRIDGE-GLASS's Decisions.

## Spike findings

**PASSED**: a custom draw can bend a correct backdrop. An invisible child with a volatile `BackdropEffect` makes the compositor redraw everything under the glass whenever any of it changes, the draw copies that region of the leased surface, and four panels cost 0.6 ms on Desktop, 1.5 ms with frost.

Tried on Avalonia 12.2.2 with throwaway code, since removed: a headless comparison on the Skia raster, and a scrolling list under the glass in the gallery's Desktop and Browser heads.

### The path

1. **Marker (UI thread).** The glass has a visual child of its own, arranged over its whole bounds, that never draws:

   ```csharp
   new Control
   {
       Opacity = 0, IsHitTestVisible = false,
       BackdropEffect = new BlurEffect { Radius = 1 },
       BackdropEffectCache = new VolatileBackdropEffectCache(),
   }
   ```

   Avalonia's volatile pass adds the marker's whole pixel bounds to the dirty region as soon as a dirty rect touches them, and the render walk then skips it for its opacity, so it draws nothing. All of it is public API. The radius must be above 0 and the cache mode explicit: the pass skips a sampling radius of 0, and a blur is retained by default.
2. **Copy (render thread, in `ICustomDrawOperation.Render`).** Map the bounds through `SkCanvas.TotalMatrix`, round out, clamp left and top to 0, and copy only that region. The local matrix maps the copy back to DIPs, whatever the scaling or rotation:

   ```csharp
   var matrix = canvas.TotalMatrix;
   var device = SKRectI.Ceiling(matrix.MapRect(rect), true); // outwards; then clamp Left and Top to 0, return if empty
   using var image = lease.SkSurface.Snapshot(device);
   matrix.TryInvert(out var toLocal);
   using var content = image.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp, new SKSamplingOptions(SKFilterMode.Linear),
       toLocal.PreConcat(SKMatrix.CreateTranslation(device.Left, device.Top)));
   ```

3. **Bend.** `content` is an ordinary child of an SkSL shader program, so `Glass.ShaderEffect` binds it the same way. The paint's alpha is `lease.CurrentOpacity`.
4. **Frost.** Draw the copy through `SKImageFilter.CreateBlur` (mirror tile mode, cropped to the copy) into an `SKSurface` made on `lease.GrContext`, or a raster one without it, and use that surface's snapshot as `content`. The sigma is in device pixels, so it is multiplied by the matrix's scale.

**Sampling limit.** The program clamps its sample points to the bounds, half a DIP in. Pixels outside them are not redrawn and may hold old content.

**Fallback rule**, decided on each draw:

- No lease, or `lease.SkSurface` is null (a `VisualBrush` records without a surface): the tint alone.
- A layer is open: `IDrawingContextImplWithBackdropSupport.IsBackdropSamplingSafe` is false. The tint, over a blur of what the layer itself holds (`SaveLayer` with an `SKCanvasSaveLayerRec.Backdrop` blur, as Avalonia's volatile path does). The interface is visible but the member is not, so it takes an `[UnsafeAccessor]` on `get_IsBackdropSamplingSafe`, over the `get_PlatformImpl` accessor `ShineDrawOperation` already has. Read it before leasing.

### Question 1: partial redraws

Right in every case tried. Each scenario ran 6 steps, and each incrementally redrawn frame was compared with a full redraw of the same state, at scales 1, 1.25 and 1.5, with `UseRegionDirtyRectClipping` on and off. Differing pixels at scale 1, regions on:

| Scenario | Plain copy, no marker | Marker |
| --- | --- | --- |
| Content changes under the glass | 432 | 0 |
| Content partly under it | 400 | 0 |
| Content under the lower of two overlapping glasses | 644 | 0 |
| Content under the upper one | 492 | 0 |
| Two changes at once | 702 | 0 |
| Content beside it; the list beneath scrolls | 0 | 0 |
| The glass moves, is rotated, moves by its composition `Translation` and `Scale`, is resized, has a property or its child changed | 0 | 0 |
| A parent scales; the glass is partly outside the window; both glasses are in a `BitmapCache` | 0 | 0 |

- At scale 1.25 with regions off, up to 12 pixels of text on one row at the glass's edge differ. The same pixels differ with Avalonia's own volatile effect and no custom draw, so this is Avalonia clipping text at the edge of the dirty region.
- On the GPU the surface was read back after a partial and after a full redraw, 12 steps of a box passing two overlapping panels. Without the marker up to 1 813 pixels differed on Desktop and 1 817 in the browser. With it none did on Desktop with regions on; with regions off and in the browser, 1 or 2 pixels differed by 1 of 255.
- Looked at on Desktop over the scrolling list, one clear and one frosted panel overlapping: the text bends at the edge and the child stays sharp.

### Question 2: layers

| Around the glass | `IsBackdropSamplingSafe` | What the copied region holds |
| --- | --- | --- |
| Ancestor or own `Opacity` | true | The backdrop. Avalonia multiplies opacity into each draw and opens no layer |
| `Opacity` under `RequiresFullOpacityHandling` on an outer visual | false | The window without the ancestor's own content |
| Ancestor `Effect` or `OpacityMask` | false | The same: a filled card with the effect is missing from its own glass |
| The glass's own `Effect` or `OpacityMask` | false | The right backdrop, but the draw cannot tell this case from the one above |
| `BitmapCache` on an ancestor or on the glass | true | The cache's own surface: what the cached subtree drew under the glass, else transparent |
| `RenderTargetBitmap.Render` of the glass | true | The bitmap's own surface |
| `VisualBrush` of the glass | false | No surface |

- `SkiaOptions.UseOpacitySaveLayer` opens a layer per opacity as well. That is from the source, not tried.
- A cache needs no rule of its own: transparent `content` leaves the tint and rim, and the picture never shows old pixels.
- A volatile `BackdropEffect` blur in a layer blurs only what that layer already holds, and draws nothing where it is empty. Avalonia's README says it reads through open layers; it did not here. So the fallback cannot show the window behind the layer either.

### Question 3: cost

Ryzen 9 9950X, Intel Arc B580, Windows 11, high performance power plan, scale 1, 420×132 panels over a list that moves every frame. Milliseconds from a synchronous flush before the panels to one after them, so recording is included. Medians of 121 frames in Release, as the range over the second and third of three rounds; the last column also reads one pixel at each end, which waits for the GPU in a browser too.

| Drawn | Desktop, 1200×900, OpenGL: 1 panel | 4 panels | Browser, 4 panels, with the read |
| --- | --- | --- | --- |
| Nothing (the two flushes) | 0.27 | | 0.8 |
| `BackdropBlur` 16, as the shorthand sets it (retained) | 0.73 to 0.91 | 1.78 to 1.89 | 1.5 to 1.6 |
| The same, volatile | 0.61 to 0.74 | 1.34 to 1.40 | 1.4 |
| **Glass** | 0.39 to 0.42 | 0.56 to 0.62 | 1.0 |
| **Glass, frost 16** | 0.73 to 0.80 | 1.29 to 1.54 | 1.6 |

- One panel in the browser, with the read: glass 0.8 to 0.9, glass with frost 1.0, `BackdropBlur` 1.0. The browser is a WASM AOT Release publish in headless Edge, WebGL on D3D11, whose timer steps by 0.1 ms.
- Longest frame of any round on Desktop, flushes only: glass 0.52 for one panel and 6.74 for four (one frame, in the first round), with frost 2.38 and 1.78; `BackdropBlur` 1.04 and 3.62.
- The 1.24 ms average and 4.5 ms peak in BRIDGE-EFFECTS are whole frames of a Debug build, so they do not compare with this table. `BackdropBlur` was measured again for that reason.
- Four frosted panels leave about nine tenths of a 60 Hz frame. Not in the numbers: redrawing what lies under a panel, which a small change beneath it now causes for its whole bounds. Phones, higher scalings and a software-rendered browser were not measured.

### Tried and rejected

- **A volatile blur of radius 0 as the marker.** The volatile pass skips it, and the picture was as wrong as with no marker.
- **The marker's effect on the glass itself.** A blur of radius 0.001 and a transparent drop shadow offset by 1 both give the right picture, but both draw: 1.24 to 1.41 and 1.27 to 1.39 ms for four panels, against 0.56 to 0.62. The blur also softens the pixels the glass then copies.
- **Sampling the result of a `BackdropEffect` blur on the same visual**, the first idea above. Right when volatile, and 1.53 to 1.69 ms for four panels against 1.29 to 1.54 for the glass's own frost. It blurs the whole rectangle, outside the rounded corners too. Wrong when retained, up to 3 146 differing pixels, since only part of the bounds is redrawn.
- **`SaveLayer` with a displacement filter as its backdrop, one per color channel.** Right with the marker and needs no surface read, but costs 1.72 to 1.85 ms for four panels, reads only the innermost layer, and gives `Glass.ShaderEffect` no `content` to sample.
- **Copying the whole surface.** The same picture, at 0.75 to 0.79 ms for four panels in a 1200×900 window, and the copy grows with the window.

### Known limits

- Glass with an `Effect` or `OpacityMask` of its own takes the fallback; a shadow has to be drawn some other way.
- Anything that redraws on the glass, such as a blinking caret in its child, redraws everything under its bounds.
- The path rests on how Avalonia's volatile pass treats a visual that is not drawn, which no API promises. A render test comparing a partial with a full redraw has to pin it.
