# Shader foundation

## Why

Since 0.6.0, all custom drawing goes through one internal render seam (BRIDGE-BACKENDS), with Skia behind it in `Rendering/Skia/`. That seam makes SkSL runtime effects a contained addition. Until now, several specs ruled shaders out:
- BRIDGE-IMAGE and BRIDGE-DISTORT name SkSL shaders as a non-goal, "until built-ins prove insufficient".
- BRIDGE-EFFECTS rules out shader and pixel transitions.
- BRIDGE-SHINE rules out a noise or diffraction shader.

Those non-goals are now lifted. Shaders become a feature avenue of their own, and this proposal lays the foundation the next three proposals build on: `shader-fills.md`, `shader-source-effects.md` and `shader-samples.md`. anime.js 4.5 ships a uniform adapter for three.js (`src/adapters/three/uniform.js`), listed as not ported in the ARCHITECTURE appendix. Shader uniforms that animate by name are Presto's counterpart.

What the SkiaSharp API offers was checked by decompiling 3.119.4 (Desktop, Android, iOS) and 4.151.2 (`net11.0-browser`):
- **The same API in both.** `SKRuntimeEffect.CreateShader`, `CreateColorFilter` and `CreateBlender`, each taking `(sksl, out errors)`, plus `SKRuntimeEffectUniforms`, `SKRuntimeEffectChildren` and the `SKRuntime*Builder` types.
- **WASM support.** The WASM native library links `SkRuntimeEffect`.
- **No runtime-shader image filter in either version.** `sk_imagefilter_new_runtime_shader` is not bound.

So a program that only generates color, maps a pixel's color or combines two inputs fits the existing filter chain. A program that samples its source at other coordinates needs that source as an image (`shader-source-effects.md`).

## What

**A program and its uniforms, as public data with no Skia types.**
- **`ShaderProgram`** (new, `MonacoLabs.Presto.Shaders`) is an immutable SkSL program with a kind:
  - `Shader`, `half4 main(float2 p)`: generates color.
  - `ColorFilter`, `half4 main(half4 c)`: maps each pixel's color.
  - `Blender`, `half4 main(half4 src, half4 dst)`: combines two colors.
- **Creating one.** `ShaderProgram.Shader(sksl)`, `.ColorFilter(sksl)` and `.Blender(sksl)` build one, and `ShaderProgram.Load(Uri)` reads an `avares://` `.sksl` asset; the kind comes from the signature of its `main`.
- **Compiling.** A program compiles when it is built, on any thread, through the Skia backend's compiler. Compiling needs only the native SkiaSharp library, which the bridge already ships through Avalonia.Skia, not a set-up platform, so a `static readonly` program in a type initializer compiles too. A program that does not compile throws `FormatException` carrying Skia's error text. Where the native library cannot be loaded, the program is kept uncompiled: `IsCompiled` is false and it draws nothing.
- **Drawing.** Whether a compiled program draws is decided per drawing context, as every other feature of the seam is (BRIDGE-BACKENDS selection). A context without a Skia lease takes the host's fallback.
- **Uniforms.** `ShaderProgram.Uniforms` lists the uniforms the program declares: name, type (`float`, `float2`–`float4`, `int`, or a `layout(color)` color) and the order they come in.
- **`ShaderEffect`** (new) is a program plus a mutable set of uniform values:
  - **Setting values.** By name: `effect["progress"] = 0.5`, `effect.Set("center", new Point(…))`, `effect.Set("tint", Colors.Orange)`.
  - **Animating values.** By name like any other target, through the existing double, point, vector and color codecs: `Presto.Animate(effect, b => b.Property("progress", 1))`.
  - **Redrawing.** A change raises `Changed`, which its host turns into a redraw.
  - **Wrong names and types.** A name the program does not declare, or a value of the wrong type, throws `ArgumentException`, unless the program is uncompiled; then the value is stored and nothing is drawn.

**The first hosts: what fits the filter chain today.**
- **`FilteredImage.Effect` and `Distort.Effect`** take a `ShaderEffect` whose program is a `ColorFilter`, or a `Shader` used as a mask (its alpha keeps the layer's pixels). It is applied after the built-in filters, as the last element of the layer's chain.
- **Which programs fit.** A `ColorFilter` maps each pixel, like the `Matrix` element. A `Shader` multiplies the layer's alpha, like `Dissolve` and `Wipe` do. A `Blender` is not accepted by these hosts and throws `ArgumentException`; it is for fills (`shader-fills.md`).
- **Where the program's coordinate is measured.** `p` is in DIPs from the host's top left, as the built-in elements' lengths are. The host supplies `float2 size` (its bounds in DIPs) to any program that declares it.

**The seam.**
- **A new feature and element.** `RenderFeature.Shaders` is added, plus `FilterElement.Program(ShaderProgram, uniform values, mode)`, which the Skia filter compiler builds with `SKImageFilter.CreateColorFilter` or `CreateShader` plus `CreateBlendMode(DstIn)`.
- **One effect per program.** A cache holds one `SKRuntimeEffect` per program, shared by the UI and render threads. Building it once costs milliseconds; changing a uniform never recompiles.
- **Without shader support.** The neutral backend reports `Shaders` unsupported, so the layer draws without that element (BRIDGE-BACKENDS-004).

**Warming up through `UsePresto`:**
- **The overload.** `UsePresto(Action<PrestoOptions> configure)` is added beside today's `UsePresto()`. `configure` runs in the same `AfterSetup` callback as `EnsureInitialized`, so assets can be loaded and programs built inside it.
- **What it can warm.** `PrestoOptions` names the first-use work to pay before the first interaction:
  - `WarmUpShaders(params ShaderProgram[])`: each program's GPU pipeline.
  - `WarmUpFilters()`: the built-in filter chains, which covers the BRIDGE-DISTORT first-frame item.
  - `WarmUpCompositor()`: what `PrestoAvalonia.WarmUpCompositor` does today.
- **How shaders and filters warm.** When the first `TopLevel` attaches, the bridge adds a 1×1 composition custom visual to it at opacity 0. For one frame that visual draws each named program, and each built-in filter element, through the real render pass and the window's GPU context. Then it removes itself.
- **What does not change.** `PrestoAvalonia.WarmUpCompositor(Visual)` stays for apps that warm a particular window.

**What does not change:**
- The built-in filters and transitions, their identities and their output.
- Whether filters run on the UI thread (BRIDGE-IMAGE). Uniforms animate there; the render thread is `shader-fills.md`.
- That the seam is internal (BRIDGE-BACKENDS Decisions). `ShaderProgram` is data, which the existing Skia backend compiles; it is not a second backend.

## Decisions

**A program is SkSL text, not a node graph or a list of built-in effects.**
- Reason: SkSL is what both Skia milestones compile, it runs on GPU and CPU raster alike, and every effect a user can describe stays one string.
- Rejected: a C# effect DSL compiled to SkSL, which would freeze a vocabulary before any sample has proven it.

**Public types carry no Skia types.**
- `ShaderProgram` holds the text, kind and declared uniforms. The backend holds the compiled effect.
- Reason: this keeps BRIDGE-BACKENDS-015 and the decision that the seam can be opened to other backends later without a break.
- Rejected: exposing `SKRuntimeEffect`, or an `SKShader` property, on a control.

**Compile when the program is built, through the Skia compiler directly.**
- Reason: an error surfaces on the line that wrote the program, not on some later frame on the render thread where no caller can catch it (BRIDGE-SCENES-016 would only log it).
- Compiling needs no drawing context and no set-up platform, so a program can be a `static readonly` field.
- Rejected:
  - Compiling lazily at first draw.
  - Compiling through the platform backend chosen as for outlines (BRIDGE-BACKENDS-016), which does not exist before `AfterSetup`.
- Uncompiled, rather than throwing, where the native library cannot load. Reason: a shader is decoration, and an app must still run, as the neutral backend's other fallbacks let it.

**Support is per drawing context, with no per-host query.**
- `ShaderProgram.IsCompiled` says whether the program can draw anywhere. Each host takes its own fallback per context.
- Reason: selection is per drawing context (BRIDGE-BACKENDS Decisions), so a per-host answer could change between a window and an offscreen render. Every head the repo ships draws through Skia, so `IsCompiled` is the only answer an app can act on.
- Rejected: a `SupportsShaders` per host, as `ParticleScene.SupportsBlending` is. That one exists because blending is unsupported on a real head's bitmap path, and nothing like that holds for shaders.

**Warm-up is an option of `UsePresto`, run on the first window's real render pass.**
- Reason: every app already calls `UsePresto`, and the GPU pipeline of a program is built only by a draw in the window's own context, so an offscreen render (CPU raster) warms nothing.
- Folding the compositor and filter warm-ups in gives one place to pay first-use costs behind a splash. The filter warm-up also answers the BRIDGE-DISTORT first-frame backlog item.
- Rejected:
  - `ShaderProgram.WarmUp(TopLevel)` alone, which every app would have to time by hand.
  - Warming every program automatically, which pays for programs an app may never draw.

**Compile errors throw `FormatException`.**
- Reason: a program is text that failed to parse, as a bad ease string or `ImageTransition.Parse` input is.
- Rejected: a public `ShaderCompileException`, which would add a type for one message.

**Uniforms are validated against the compiled program.**
- Reason: a misspelled uniform otherwise animates nothing, silently.
- Values are stored whatever the backend, so the same code runs where the program is uncompiled.

**Uniforms animate through `IMemberTarget`.**
- The names are the program's own, read once at compile time into a member table.
- Reason: library types animate through typed member tables, never reflection (ARCHITECTURE §4, trim and NativeAOT).
- Rejected: one attached property per uniform, which needs a property per name.

**The effect cache is process-wide and locked.**
- Reason: a program built on the UI thread is drawn by the render thread and by offscreen draws on the UI thread; an `SKRuntimeEffect` is immutable and can be shared.
- Rejected: per-thread caches like the glow shaders' (BRIDGE-BACKENDS-024), which would compile each program twice.

**`Effect` runs after the built-in filters.**
- Reason: a user's grade or mask applies to the image as the other properties left it, which is what the property order of a `FilteredImage` reads like.
- Rejected: a configurable position, which no sample asks for.

## Spec changes

**New spec `docs/specs/avalonia-bridge/shaders.md` (BRIDGE-SHADERS), draft.** It owns `ShaderProgram`, `ShaderProgramKind`, `ShaderUniform`, `ShaderUniformType` and `ShaderEffect`, and depends on BRIDGE-BACKENDS, BRIDGE-TARGETS, BRIDGE-CODECS and BRIDGE-INIT. Requirements:
- **Building and loading.** Building a program of each kind compiles it, and the kind is read from `main`'s signature; `Load` reads an asset as the factories read text.
- **Compile errors.** A program that does not compile throws `FormatException` with Skia's errors.
- **Compiling without a platform.** A program built before Avalonia's platform is set up, or off the UI thread, compiles.
- **No native library.** Where the native library cannot load, a program is uncompiled: `IsCompiled` is false, it draws nothing and stores every value.
- **Warm-up.** A program named in `PrestoOptions.WarmUpShaders` is drawn once, unseen, in the first `TopLevel`'s render pass, and the warm-up visual is gone after that frame.
- **Uniforms.** `Uniforms` lists the declared uniforms in order, with their types.
- **Setting values.** Setting a declared uniform stores it and raises `Changed` once per set.
- **Bad values.** An undeclared name, or a value of the wrong type, throws `ArgumentException`.
- **Animating.** A `ShaderEffect` animates its uniforms by name through the double, point, vector and color codecs.
- **The effect cache.** One compiled effect per program is shared by every thread and host.

**BRIDGE-BACKENDS:**
- **Added requirements:**
  - The Skia backend reports `Shaders` supported where it has a lease, and builds a `Program` element as a color filter or an alpha mask over the layer.
  - The neutral backend reports `Shaders` unsupported.
  - A chain whose `Program` the backend cannot build draws the rest of the chain.
- **Changed:** 003 (the neutral backend's list of unsupported features gains `Shaders`).
- **Non-goals:** "A second real backend" stays.

**BRIDGE-IMAGE:**
- **Added requirements:** `FilteredImage.Effect` applies after the built-in filters. A `Blender` program throws `ArgumentException`. A changed uniform redraws the image.
- **Struck:** the "Effects and transitions are built from Skia built-ins, not shaders" decision gives way to one recording why built-ins stay the defaults (they need no program and are pinned by tests).
- **Non-goals:** SkSL shaders are removed.

**BRIDGE-DISTORT:**
- **Added requirements:** `Distort.Effect` applies to the snapshot as `FilteredImage.Effect` does. The snapshot is drawn while an effect is set, as for a non-identity effect.
- **Changed decision:** "Raster distortion uses Skia built-in filters" now names `Effect` as the shader path.
- **Non-goals:** SkSL shaders are removed.

**BRIDGE-EFFECTS:** the "No shader or pixel transitions" non-goal now points to BRIDGE-SHADERS and `shader-source-effects.md`.

**BRIDGE-INIT:** it gains `PrestoOptions` in `types`, plus these requirements:
- **The overload.** `UsePresto(configure)` runs `configure` in the same `AfterSetup` callback, after `EnsureInitialized`.
- **What runs.** `WarmUpCompositor()`, `WarmUpFilters()` and `WarmUpShaders(...)` each run once, at the first `TopLevel`'s attach.
- **With nothing named.** With no warm-up named, `UsePresto(configure)` behaves as `UsePresto()`.

**BRIDGE-DISTORT:** the first-frame backlog item is closed by `WarmUpFilters`, measured under the JIT and NativeAOT.

**ARCHITECTURE:**
- §2.2 gains a Shaders bullet.
- The provenance appendix maps `adapters/three/uniform.js` to `ShaderEffect`, adapted.

## Tasks

1. **Seam.** Add `RenderFeature.Shaders`, `FilterElement.Program` and the Skia compiler cases (color filter, alpha mask), plus the process-wide effect cache in `Rendering/Skia/`. Tests: `RenderBackendTests`, including that a program compiles once across hosts, and that the neutral backend draws the chain without it.
2. **Data types.** Add `ShaderProgram` (with `Uniforms`, the kind detection, `Load` and `FormatException` errors) and `ShaderEffect` (indexer, `Set`, `Changed`, `IMemberTarget` table). Tests: new `ShaderProgramTests` and `ShaderEffectTests`, including animating a `float`, a `float2` from a `Point`, and a color.
3. **Hosts.** Add `FilteredImage.Effect` and `Distort.Effect`. Tests: a `ColorFilter` that inverts, compared pixel for pixel with the `Invert` property, and a `Shader` mask hiding the left half. Extend `FilteredImageTests` and `DistortTests`.
4. **Warm-up.**
   - Add `UsePresto(Action<PrestoOptions>)`, `PrestoOptions` and the warm-up visual.
   - Tests: `PrestoAvaloniaTests` (the options run once, at the first attach), and a `ShaderProgramTests` case that a warmed program draws without a new pipeline. Where the headless renderer cannot observe the pipeline, it is a manual check.
   - Measure on Desktop (JIT and NativeAOT) and Browser: the Kinetic poster's Melt first frame, and a program's first draw, with and without the warm-up.
5. **NativeAOT.** Add an AOT probe case that compiles a program, animates a uniform, draws it offscreen and runs the warm-up.
6. **Docs.** Write the spec, update BRIDGE-BACKENDS, BRIDGE-IMAGE, BRIDGE-DISTORT, BRIDGE-EFFECTS and BRIDGE-INIT, add `PublicAPI.Unshipped.txt` entries, a GUIDE.md "Shaders" section, a CHANGELOG entry and an `llms.txt` line.
7. **Visual check.** A temporary color-grade effect on the Image effects page on Desktop, before `shader-samples.md` replaces it with the reference page.

## Open questions

None.
