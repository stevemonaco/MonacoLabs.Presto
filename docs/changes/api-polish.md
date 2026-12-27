# API polish before 1.0

## Why

A project review after 0.7.0 listed places where the public surface is uneven or its documentation is wrong. Each was checked against the code; these hold:

- **The two-thread handle can do less than what it wraps.** `control.Animate(…, AnimationThread.PreferCompositor)` returns a `ThreadedAnimation` with `Play`, `Pause`, `Resume`, `Cancel` and `Revert`. `Seek`, `Restart`, `Reverse`, `Alternate`, `Complete`, `Progress` and `Speed` exist on both `Animation` and `CompositorAnimation`, but a caller has to branch on `OnCompositor` to reach them.
- **A shader animation outlives its scope.** `ShaderCanvas.Animate` returns the only playback handle besides `ThreadedAnimation` that is not an `IRevertible`, and it registers with no scope. Reverting the scope that started it leaves it running.
- **`await` on two handles can resume inside the code that completed them.** `ShaderAnimation.Then` and `ParticleEffect.Then` create their task without asynchronous continuations, unlike every other handle (CORE-CALLBACKS-032).
- **"`UsePresto()` is optional" is not quite true.** Before the bridge is installed, a core call given a control and a plain `AnimationParams` does not install it:
  - `Presto.Animate(border, new AnimationParams { ["X"] = 100 })` throws and suggests `RegisterTarget<T>()`, which would not help.
  - The same call with `["Opacity"]` silently animates the CLR property through reflection, so it writes local values, which hide a style's even after `Revert`.
- **Shader types have no XAML prefix.** `MonacoLabs.Presto.Shaders` is the only namespace with public types that the bridge does not map to `presto:`.
- **The Android fling workaround runs on every platform.** `InertiaWake` runs a 16 ms timer while a touch scroll coasts on Windows, macOS, iOS and the browser too, where the bug it works around does not exist.
- **Docs.** Shipped XML docs cite plan documents deleted long ago (`COMPOSITOR-PLAN §4.4`), the four spec indexes show a tab where `types` should be, the bridge's package README misses most of 0.5 to 0.7, and nothing tells a `net11.0-browser` app that it must lift `SkiaSharp.Skottie` itself.

## What

**API**
1. `ThreadedAnimation` implements `IRevertible` and gains `Seek`, `Restart`, `Reverse`, `Alternate`, `Complete`, `CurrentTime`, `Progress`, `Speed`, `Began` and `Completed`, each delegating to the live animation.
2. `ShaderAnimation` implements `IRevertible`. `Revert` puts the uniforms it animated back to what they were and ends it. The handle registers with the scope it was created in.
3. `Then` on `ShaderAnimation` and `ParticleEffect` never resumes its awaiter inline.
4. `presto:` reaches the types in `MonacoLabs.Presto.Shaders`.
5. The error for an unknown member also says to initialize the UI bridge first. `PrestoAvalonia.GetAnimations(object, AvaloniaProperty)` installs the bridge, as its neighbors do.
6. `InertiaWake` is installed on Android only.

**Docs**

7. README, GUIDE and the package READMEs recommend `UsePresto()` and say which calls need it.
8. No XML doc or comment cites a deleted plan document.
9. The spec indexes, the bridge README and the Lottie package docs are corrected.

**What does not change**
- `LayoutTransition` and `ContentSizeTransition` keep their small surface. Layout decides when they run, so a seek or a restart has no meaning for them.
- `ParticleEffect.Then` still completes on cancel (BRIDGE-PARTICLES).
- The warp shorthands keep no typed builder methods (a BRIDGE-WARP non-goal), and `Glass`, `Shine` and `Distort` keep `Property(…)`, for the reason BRIDGE-GLASS gives: their properties would crowd every builder. `.Tint(…)` on a `Glass` already throws and names `PrestoImageBase.Tint`; only its doc comment changes.
- `Recipes` and `Prebuilt` stay as they are. `Recipes` already forwards every family; the ten recipes that exist only there act on a control rather than build an animation.
- `Recipes.PlayLottie` stays an extension member. An app on a C# version before 14 calls `LottieRecipes.PlayLottie`, and `net10.0` defaults to 14.
- `Presto.Adapters` and `Presto.Codecs` stay unsynchronized (see Decisions).

## Decisions

**`ThreadedAnimation` delegates; it does not become a base type.**
- Each new member is a two-way delegation like the five that exist. The handle does not register with a scope, since the live animation already has.
- `IRevertible.Revert` is implemented explicitly, as `Revert` returns the handle.
- Reason: the members already behave alike on both sides, and this removes the branch at every call site.
- Rejected: a common playback interface over all handles. `LayoutTransition`, `ContentSizeTransition` and `ParticleEffect` could not implement most of it, and nothing in the library takes "any handle".

**`ShaderAnimation.Revert` restores the render thread's copy.**
- It runs `Animation.Revert` on the canvas's copy of the effect, then ends the handle as `Cancel` does. The effect on the UI thread was never written by the animation, so it needs nothing.
- A completed animation can still be reverted, as a completed `Animation` can.
- After a detach or an effect swap it does nothing, as the handle's other controls do.
- Reason: a control's scope should undo what the control started, whichever thread it runs on.
- Rejected: `Revert` as an alias of `Cancel`, which would leave the uniforms where they stood.

**The bridge is not installed by a module initializer.**
- Reason: an app that only calls the core may not have loaded the bridge's assembly, so the initializer would not run in the case that needs it. Where it did run, it would touch the dispatcher before `AppBuilder` has chosen a platform.
- Rejected: having the core look for the bridge by name, which breaks "Core knows nothing about Avalonia" and is a trimming hazard.

**The error names "the UI bridge", not Avalonia.**
- Reason: the core never names Avalonia. The message says that the bridge that provides the target's properties may not have been initialized.

**The registries stay unsynchronized.**
- Their documented rule is to populate them before any animation starts. Every library path that reads them off the UI thread goes through a `CompositorCanvas`, whose constructor installs the bridge on the UI thread, and a scene reaches the render thread as a message sent after that.
- Reason: a lock or a concurrent dictionary would sit on the path that resolves every tween, to protect against a write that the contract already rules out.
- Rejected: `ConcurrentDictionary` and a copy-on-write list.

**`InertiaWake` checks the platform where it is installed.**
- `EnsureInitialized` calls `InertiaWake.Install()` only when `OperatingSystem.IsAndroid()`; the tests call `Install` themselves.
- Reason: the class stays testable on Windows without a platform override.

## Spec changes

**BRIDGE-THREAD** (`animation-thread.md`)
- Reword 008: `ThreadedAnimation.Play`, `Pause`, `Resume`, `Restart`, `Reverse`, `Alternate`, `Seek`, `Complete`, `Cancel` and `Revert` shall delegate to the live animation and return the handle.
- Add: `ThreadedAnimation.CurrentTime`, `Progress`, `Speed`, `Began` and `Completed` shall read the live animation's, and setting `Progress` or `Speed` shall set it.
- Add: `ThreadedAnimation` shall be an `IRevertible` that registers with no scope of its own.

**BRIDGE-SHADERS** (`shaders.md`)
- Add: when `ShaderAnimation.Revert` is called, the uniforms the animation wrote shall return, on the next compositor frame, to the values they had before it, and the handle shall end as by `Cancel`.
- Add: a `ShaderAnimation` created while a scope is current shall be reverted with that scope.
- Add: `Then` and `await` shall run their continuations asynchronously.

**BRIDGE-PARTICLES** (`particles.md`)
- Extend 106: `Then` too shall run its continuations asynchronously.

**CORE-TARGETS** (`targets.md`)
- Reword 021: the message shall name trimming and NativeAOT, `Presto.RegisterTarget<T>()`, and a UI bridge that has not been initialized.

**BRIDGE-INIT** (`initialization.md`)
- Extend 007 with `PrestoAvalonia.GetAnimations`.
- Reword 030 and 031 to start "On Android, …", and add to the `InertiaWake` decision that other platforms do not install it.
- Add an edge case: a core call given a control and a plain `AnimationParams` does not install the bridge; before it is installed a shorthand throws, and a CLR property is animated through reflection.

**BRIDGE-MARKUP** (`markup-extensions.md`)
- Add: every bridge namespace that holds a public type shall be mapped to the `presto` XAML namespace.

## Tasks

1. **`ThreadedAnimation` parity** (`ThreadedAnimation.cs`, `PublicAPI.Unshipped.txt`, `animation-thread.md`). In `AnimationThreadTests`, on both threads each:
   - `TheHandleSeeksRestartsReversesAndCompletesTheLiveAnimation`
   - `TheHandleReadsTheLiveAnimationsProgressAndSpeed`
   - `RevertingAScopeRevertsTheLiveAnimationOnce`
2. **Shader and particle handles** (`MonacoLabs.Presto.Avalonia.Controls/Shaders/ShaderAnimation.cs`, `MonacoLabs.Presto.Avalonia.Controls/Controls/ShaderCanvas.cs`, `ParticleEffect.cs`, `shaders.md`, `particles.md`, `PublicAPI.Unshipped.txt`). Do this after `codec-and-rendering-fixes.md`, which changes how the same handle ends.
   - `ShaderCanvasTests.RevertPutsTheUniformsBackAndEndsTheHandle`, running and completed
   - `ShaderCanvasTests.RevertingTheScopeRevertsItsShaderAnimation`
   - `ShaderCanvasTests.ThenNeverResumesInline` and the same for `ParticleEffect`
3. **First use** (`Targets/ObjectTargetAdapter.cs`, `PrestoAvalonia.cs`, `Platform/InertiaWake.cs`, `Properties/AssemblyInfo.cs`, `PropertyBuilderExtensions.cs` for the `Tint` doc, and their specs).
   - Extend `ObjectTargetAdapterTests.UnknownMemberThrows` with the bridge hint.
   - `PrestoAvaloniaTests.GetAnimationsInstallsTheBridge`
   - `InertiaWakeTests` call `InertiaWake.Install()` themselves; add `TheBridgeInstallsTheWakeOnAndroidOnly`.
   - A test that every namespace of the bridge's exported types has an `XmlnsDefinition`, and a XAML case that reads a `presto:` shader enum through `x:Static`.
4. **Stale references.** Replace each plan citation with the spec id that holds the content, or delete it: `Animation.cs`, `InertiaSolver.cs`, `PrestoAvalonia.cs` (two), `CompositorAnimationParams.cs`, `CompositorCompiler.cs` (three), `CompositorProperty.cs`, `CompositorScratch.cs`, `LayoutAnimateMode.cs`, `LayoutTransition.cs`, `ClipComposer.cs`, `MaskComposer.cs`, `ScrollWriter.cs`, `TransformMath.cs`, `HiddenSignal.cs`. Done when a search of the four libraries for `-PLAN` and `MOTION-KIT` finds nothing.
5. **Docs.**
   - The four `docs/specs/*/index.md`: line 3 reads "Find a type's spec by its `types` list".
   - `README.md` and `GUIDE.md` (Avalonia setup): recommend `UsePresto()`; name the core calls that do not install the bridge.
   - `MonacoLabs.Presto.Avalonia/README.md`: name shaders and `Glass`, `MorphSurface`, `Connector`, `AnimatedText`, `Parallax` and `Skeleton` in the feature paragraph.
   - `MonacoLabs.Presto.Avalonia.Lottie/README.md` and GUIDE's Lottie section: a `net11.0-browser` app references `SkiaSharp.Skottie` 4.151.2 itself, because Avalonia's browser assets use SkiaSharp 4 (ARCHITECTURE §5 has the reason).
   - CHANGELOG entries for the API and the first-use message.

## Open questions

None.
