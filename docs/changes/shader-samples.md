# Shader samples

## Why

Shaders are a new feature avenue, built in `shader-foundation.md`, `shader-fills.md` and `shader-source-effects.md`. A feature without a gallery page is undemonstrated and, more to the point, unexercised. The samples are where the API's friction shows up (ARCHITECTURE §5: "Demos never quietly grow the library"). They are also where candidate built-in transitions prove themselves before any of them graduates into the library (`shader-source-effects.md`, "Transitions take a program, rather than adding built-in kinds").

This proposal is implemented after the three library proposals; each page task names the proposal it needs.

## What

**One reference page.**
- **Shaders** (`Pages/ShadersPage.axaml`, `--page shaders`) shows one feature per card:
  - a `ColorFilter` grade and a `Shader` mask on a `FilteredImage`,
  - a uniform animated by name,
  - a `ShaderCanvas` with `time`, `size` and `pointer`, plus `ShaderCanvas.Animate`,
  - a source lens on `Distort`,
  - an `ImageTransitionKind.Shader` swap,
  - the fallback: a notice when a program is not compiled (`ShaderProgram.IsCompiled`) or draws through its fallback.
- **Code.** In the reference pages' indexer form, with its printed code.

**Showcase pages and upgrades:**
- **Shader lab** (new, `Showcase/Pages/ShaderLabPage`):
  - **Editor.** A SkSL editor that recompiles after a pause in typing. Compile errors are shown under the editor with the line they name, and the last good program keeps drawing.
  - **Uniform controls.** Each uniform the program declares gets a control, built from `ShaderProgram.Uniforms`: a slider for `float`, an XY pad for `float2`, a color swatch for `layout(color)`.
  - **Scrubbing.** `progress` can be scrubbed on a transport bar, or played on a timeline.
  - **Presets.** Noise field, plasma, CRT scanlines, chromatic split, swirl, ripple and burn.
  - **Copy as C#.** It prints the `ShaderProgram` and `ShaderEffect` code that reproduces the current state.
- **Aurora** (new, `Showcase/Pages/AuroraPage`), a landing-page hero:
  - A full-bleed mesh-gradient `ShaderCanvas` on the render thread, its colors from `Palette.cs`.
  - A glow that follows the pointer through `Follow`.
  - The title arrives with an existing text reveal.
  - A "Block the UI thread for 2 s" button shows the background still moving.
- **Foil cards** (upgrade): a holographic diffraction foil through `Shine.Effect` with `Blend="Screen"`, driven by each card's tilt, beside the existing gradient foil for comparison.
- **Photo viewer** (upgrade):
  - **Transition picker.** A picker of in-sample shader transitions: burn, swirl, directional warp, ripple from the tap point and glitch.
  - **Burn-away delete.** Deleting a photo burns it away: a shader transition to transparent with an ember edge, and `Recipes.Sparkles` along the edge, launched from the page.
- **Liquid** (upgrade): a heat-haze card. A `Distort.Effect` source effect rises over a hot plate, and a click drops a water ring whose radius is a uniform animated outward.

**What does not change:**
- The Kinetic poster stays free of effect code of its own (ARCHITECTURE §5).
- No shader enters the library through these pages. A transition that earns a built-in kind is a later change proposal.

## Decisions

**The shaders are written for the gallery, not ported.**
- Reason: Shadertoy content defaults to CC BY-NC-SA 3.0, which the MIT gallery cannot ship, and the gl-transitions collection licenses file by file.
- Rejected: porting either, even with attribution.
- Shaders that copy a well-known look are written from the idea, not the source.

**SkSL lives in `.sksl` assets loaded with `ShaderProgram.Load`, and the page shows that asset as its code.**
- Reason: the code shown is the code that ran (ARCHITECTURE §5, "Printed code is the code that ran"), and the snippet generator needs no third region syntax.
- Rejected: SkSL in C# string literals, which the lab's presets could not share with the other pages.

**The lab keeps drawing the last good program on an error.**
- Reason: a half-typed line must not blank the canvas.
- This exercises the `FormatException` path on every keystroke pause, which is the friction a user meets first.

**Aurora's colors come from `Palette.cs` through uniforms.**
- Reason: a compositor scene cannot read `StaticResource` (ARCHITECTURE §5, "One dark look"), and uniforms are the only way in.

**Aurora stays out of the README reel for now.**
- Reason: the reel is re-cut on its own schedule (`samples/PrestoGallery/reel/`), and the page should first prove itself on Browser and Android (task 9).

**Every page states its fallback.**
- Where shaders are not supported, each card shows what it draws instead (an unfiltered image, a crossfade, the canvas `Background`) and a one-line notice.
- Reason: the Browser head on a software renderer and any future non-Skia backend should read as the documented fallback, not as a bug.

## Spec changes

None in the library specs. ARCHITECTURE §5 (Gallery) gains these decisions, and the GUIDE Platforms table gains a Shaders row once task 9 has run.

## Tasks

1. **Assets.** Add `Assets/Shaders/` with the presets and transitions, plus a sample test that every asset compiles (needs `shader-foundation.md`).
2. **Shaders reference page.** Its `GalleryPage` entry, `ShadersPageTests`, and `PhoneLayoutTests` at 360 DIP (needs all three library proposals).
3. **Shader lab.**
   - `ShaderLabPageTests`: an error keeps the last program and shows the line; a declared uniform gets a control of its type; and the copied C# compiles (`SnippetCompileTests`).
   - Visual check on Desktop.
4. **Aurora.**
   - `AuroraPageTests`: the canvas animates while the UI thread is blocked (headless, under the frozen clock); reduced motion follows the `shader-fills.md` decision.
   - Visual check at 60 fps and 180 Hz.
5. **Foil cards.** Extend `FoilCardsPageTests` (the shine program reads the tilt). Visual check in both blends.
6. **Photo viewer.** Extend `PhotoViewerPageTests`: each transition ends on the new photo, a burn-away delete removes the photo and ends its particles, and reduced motion plays the crossfade. Visual check.
7. **Liquid.** Extend `LiquidPageTests`: the ring's radius animates from the click point. Visual check.
8. **NativeAOT smoke.** `samples/PrestoGallery/aot-smoke.ps1` over a NativeAOT publish, with every new page opened.
9. **Browser head.** In a WASM AOT Release publish in Chrome, step through each new or upgraded page on WebGL and on the software renderer. Note the first-draw hitch per program (feeds the warm-up open question in `shader-foundation.md`). Record differences in the GUIDE Platforms table.
10. **Findings.** Record every friction point the pages hit as a backlog line, not a page workaround. Record each Photo viewer transition that reads well on Browser and Android as a backlog candidate for a built-in `ImageTransitionKind`.

## Open questions

None.
