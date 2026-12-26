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
- **Your own program.** `Glass.Effect` takes a source `ShaderEffect` whose `content` is the backdrop, for looks the built-in one does not cover.

Where shaders do not draw, or the backdrop cannot be read, `Glass` is a frosted panel: `BackdropBlur` where it works, and the tint alone where it does not.

Under reduced motion nothing changes by itself: glass moves only when something animates it.

A Demo page, `--page glass`: a player bar over a scrolling photo wall, a lens to drag across text, a toolbar whose buttons merge and part, and a slider for each property.

## Decisions

- **Refraction is computed from the panel's own shape.** A signed distance to the rounded rectangle gives the bevel's height, the height gives a normal, and the normal bends the sample point. Reason: it follows any size and corner radius with no texture, and it is how the Codrops cards work. Rejected: a displacement image per size.
- **Merging is a smooth minimum of those distances.** Reason: the bevel then runs correctly around the joined outline. Rejected: `Distort.Goo`, which blurs and thresholds pixels and leaves no edge to light.
- **A decorator with named properties, not a shorthand on any `Visual`.** Reason: it has its own drawing, a fallback and a group, and eight shorthands would crowd every builder. Rejected: extending `BackdropBlur`.
- **No glass over glass.** Where two overlap outside a group, the upper one bends what is drawn beneath, the lower panel included, and nothing more is promised. Reason: each level is another copy of the surface.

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
6. `Glass.Effect`.
7. The Glass page, its tests, and a look at it on Desktop in both themes, wide and at 360 DIPs.
8. GUIDE with its Platforms table, `PublicAPI.Unshipped.txt`, the NativeAOT probe and ARCHITECTURE section 5.

## Open questions

- Does a public path exist to a correct backdrop, or does Avalonia need to accept a custom backdrop effect? If it is the second, file the issue and park this proposal.
- Is text on glass legible over any backdrop? Look at it in task 4; a minimum `Tint` by default may be the answer.
