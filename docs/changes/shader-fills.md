# Shader fills and render-thread uniforms

## Why

`shader-foundation.md` lets a shader grade or mask a layer the UI thread draws. The effects people reach shaders for, though, are usually generated surfaces, and they move all the time:
- mesh-gradient and aurora backgrounds,
- noise fields,
- holographic foil,
- glows that follow the pointer.

Animating such a surface's uniforms on the UI thread costs a redraw of its host every frame and stalls whenever the UI thread is busy. Presto already runs whole engines on the render thread in `CompositorScene` (BRIDGE-SCENES). The scene's engine ticks on the compositor clock, and its `OnRender` draws through a context the Skia backend can lease (BRIDGE-SCENES-035 already does so to blend). So a shader fill there can animate its uniforms with no UI-thread traffic.

BRIDGE-SHINE also blends only with plain alpha. Its non-goals ("Blend modes other than alpha" and "A noise or diffraction shader") waited on exactly this.

## What

**`ShaderCanvas`, a control filled by a shader** (new, `MonacoLabs.Presto.Controls`).
- **What it draws.** It fills its bounds with a `ShaderEffect` whose program is a `Shader`, on the render thread, through an internal `CompositorScene`.
- **Built-in uniforms.** The program may declare any of these, and the canvas supplies those it declares:
  - `float2 size`, in DIPs.
  - `float time`, in seconds since the canvas attached, on the compositor clock, wrapped at `TimeWrap` (default 3 600 s) to keep `float` precision.
  - `float2 pointer`, in DIPs, or (-1, -1) when the pointer is outside, passed on from the UI thread.
- **`Blend`.** The fill is combined with what is under the canvas by `Blend` (BRIDGE-PARTICLES' `Blend`: `Normal`, `Add`, `Screen`, `Multiply`).
- **`Effect` and `Uniforms` from the UI thread.** `Effect` is set on the UI thread, and so are its values. A value changed there reaches the render thread on the next compositor frame, the latest value per uniform per frame.
- **`ShaderCanvas.Animate(builder)`.** It plays an animation of the effect's uniforms on the scene's engine, on the render thread, and returns a handle like `CompositorAnimation`'s: `Pause`, `Resume`, `Seek`, `Cancel`, `Then`.
- **Follow.** `Follow` on a uniform drives it from a `MotionValue` (pointer, tilt, scroll, parallax), posted per change, as the bridge's other followers are.
- **On the UI thread.** The UI-thread effect stays the source of truth: reading a uniform there returns its last set value, not the render thread's animated one, as the compositor counterparts already behave (BRIDGE-THREAD).
- **Without Skia.** Where the backend does not support shaders, the canvas draws its `Background`.
- **Reduced motion.** While `ReducedMotion` or `ReduceAll` is set on `Presto.Engine`, `time` stands at `ReducedTime` (default 0), so the canvas draws one still frame. The uniforms the app animates follow the reduced forms of their animations, as every other animation does. Turning reduced motion off resumes `time` from where it stopped.

**`CompositorScene.FillShader(context, effect, rect, blend)`**, protected, for scenes of the app's own:
- Fills a rectangle through a program whose uniforms the scene sets on the render thread.
- Returns false, drawing nothing, where shaders are not supported.

**`Shine`:**
- **`Shine.Blend`** (default `Normal`): `Screen`, `Add` and `Multiply` draw the band through the backend's blend over the card beneath it. Where blending is unsupported, it draws with plain alpha as today.
- **`Shine.Effect`.** A `ShaderEffect` replaces the gradient band with a program. Shine supplies `float position`, `float2 tilt` (the tilting control's lean, or 0) and `size`, so a diffraction foil reacts to the card's angle. `Data`, `RestOpacity` and `Position` keep their meaning.

**What does not change:**
- `CompositorCanvas` and the other members of `CompositorScene`.
- `Shine`'s default look and its UI-thread drawing when neither property is set.
- `Blend`'s members.

## Decisions

**A canvas control rather than a shader brush.**
- Reason: Avalonia's `IBrush` cannot carry an `SKShader` without private API, and a brush has no clock of its own.
- Rejected: a `ShaderBrush` via `[UnsafeAccessor]` into Avalonia.Skia's brush pipeline, which no other backend could ever implement.

**`ShaderCanvas` is built on an internal `CompositorScene`.**
- Reason: the scene already owns a render-thread engine, a scope, posting, the hidden signal and frame-on-demand drawing (BRIDGE-SCENES-015, 020), all of which a shader canvas needs.
- Rejected: a UI-thread `ICustomDrawOperation` that redraws per frame. Its frame time is the UI thread's.

**Time is in seconds and wrapped.**
- Reason: shader code conventionally takes seconds, and a `float` loses sub-frame precision after about a day of milliseconds.
- `TimeWrap` is public, so a program with a known period can wrap on it seamlessly.
- Rejected: milliseconds, Presto's unit everywhere else (ARCHITECTURE §4). Time here is a uniform's value, not an API argument.

**Animations created through `Animate` run on the scene's engine.**
- Reason: that is the zero-UI-traffic path this proposal exists for. It matches how `CompositorCanvas.Emit` hands its parameters to the scene.
- Rejected: posting each UI-thread frame's value, which is UI-bound again.

**Reduced motion stops `time`.**
- Reason: an ambient generated surface that moves on its own is exactly the motion reduced motion exists to remove, and `time` is the only uniform the app did not animate itself.
- `ReducedTime` lets a program pick a still frame that reads well.
- Rejected: keeping `time` running, as `Marquee` scrolls under reduced motion. A marquee's motion carries content that would otherwise be clipped; a shader's carries none.

**Program fills for particles are deferred.**
- A `ParticleShape` drawn through a program (one shader per system per frame, each particle varied through its transform and alpha) is a natural follow-on, but no sample asks for it. It goes to the backlog.

**The pointer is passed on, not hit-tested on the render thread.**
- Reason: input arrives on the UI thread, and a post per move is what `ParticleEffect.MoveTo` already does.

**Shine's blend goes through the backend's blend layer.**
- Reason: BRIDGE-BACKENDS-020 already blends anything drawn between a push and a pop, and a foil reads as foil only with `Screen` or `Add` over the art.
- Plain alpha stays the default and the fallback, so every head looks as it does today.

## Spec changes

**BRIDGE-SHADERS (from `shader-foundation.md`).** It gains `ShaderCanvas` in `types`, plus these requirements:
- **Fill.** The canvas fills its bounds with the program on the render thread.
- **Built-in uniforms.** It supplies `size`, `time` (wrapped at `TimeWrap`) and `pointer` only when they are declared.
- **UI-thread changes.** A UI-thread change arrives on the next compositor frame, the latest per uniform.
- **`Animate`.** It runs on the scene engine and its handle controls it.
- **`Follow`.** A followed uniform tracks its motion value.
- **Without Skia.** The canvas draws `Background`.
- **Hidden.** While the app is hidden, `time` stops and resumes where it was (BRIDGE-SCENES-010).
- **Reduced motion.** Under reduced motion `time` stands at `ReducedTime`, and it resumes from where it stopped when reduced motion is turned off.

**BRIDGE-SCENES:** a requirement that `FillShader` fills through the program and returns false, drawing nothing, where shaders are not supported.

**BRIDGE-SHINE:**
- **Added requirements:** `Blend` draws the band through the backend's blend and falls back to alpha. `Effect` replaces the band, with `position`, `tilt` and `size` supplied.
- **Decisions:** "`Shine` blends with plain alpha" becomes the fallback.
- **Non-goals:** both shader non-goals are struck.

**BRIDGE-THREAD:** `ShaderCanvas.Animate` is named as another render-thread animation handle beside `CompositorAnimation`.

## Tasks

1. **`FillShader`.** Add it and the backend's program fill on the leased canvas, with the effect from the foundation's cache. Tests: `RenderBackendTests` and `CompositorSceneTests`.
2. **`ShaderCanvas`.**
   - The internal scene, the built-in uniforms, the UI-to-render posting, and `Animate` with its handle.
   - Tests: new `ShaderCanvasTests` under the frozen compositor clock. Uniform values reach the scene on the next frame, `time` follows the compositor clock and wraps, animations play with the UI thread blocked, a hidden app stops time, and reduced motion holds `time` at `ReducedTime` and resumes it.
3. **`Follow` and the pointer.** A followed uniform and the pointer uniform. Tests: in `ShaderCanvasTests`.
4. **`Shine`.** Add `Blend` and `Effect`. Tests: `ShineTests`, covering a `Screen` band brightening the art beneath and a program band reading `tilt`.
5. **Allocation.** Measure a canvas frame's allocation, since building an `SKShader` copies its uniforms into a new `SKData` each frame. Reuse the built shader while no uniform changed, and record the budget in BRIDGE-SHADERS Allocation, beside BRIDGE-SCENES-025's.
6. **NativeAOT.** An AOT probe case for a `ShaderCanvas` with a render-thread animation.
7. **Docs.** Update the specs, `PublicAPI.Unshipped.txt`, GUIDE.md and CHANGELOG.
8. **Visual check on Desktop.** A noise-field `ShaderCanvas` at 60 fps and at 180 Hz with `--frame-pacing on`, which keeps animating while the UI thread is blocked. A `Shine` foil in `Screen` over the Foil cards art.

## Open questions

None.
