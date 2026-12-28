---
id: BRIDGE-SHADERS
title: Shaders (SkSL programs and effects)
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto.Shaders
sources:
  - MonacoLabs.Presto.Avalonia/Shaders
  - MonacoLabs.Presto.Avalonia.Skia/SkiaShaderCompiler.cs
  - MonacoLabs.Presto.Avalonia/Completion.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/ShaderCanvas.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/ShaderCanvasScene.cs
  - MonacoLabs.Presto.Avalonia.Controls/Shaders/ShaderAnimation.cs
types:
  - ShaderProgram
  - ShaderProgramKind
  - ShaderUniform
  - ShaderUniformType
  - ShaderEffect
  - ShaderTileMode
  - ShaderAnimation
  - ShaderCanvas
  - ShaderSupport
  - ShaderRenderer
tests:
  - ShaderProgramTests
  - ShaderEffectTests
  - RenderBackendTests
  - PrestoAvaloniaTests
  - ShaderCanvasTests
  - BridgeAllocationTests
  - ImageTransitionTests
  - ShaderSupportTests
  - GlassTests
upstream:
  - src/adapters/three/uniform.js
depends:
  - BRIDGE-BACKENDS
  - BRIDGE-TARGETS
  - BRIDGE-CODECS
  - BRIDGE-INIT
  - BRIDGE-SCENES
  - BRIDGE-REDUCED
  - CORE-CALLBACKS
  - CORE-SCOPE
---

# Shaders (SkSL programs and effects)

## Purpose

SkSL runtime effects as public data with no Skia types. A `ShaderProgram` is an immutable SkSL program of one kind, compiled when it is built. A `ShaderEffect` holds the values of its uniforms, set and animated by name. The Skia backend compiles programs and draws them as `Program` elements of a filter chain (BRIDGE-BACKENDS). A source program declares `uniform shader content;` and samples the source of the host it runs on as an image child, in DIPs, past the source's edges by the effect's `TileMode`; on a `Glass` that source is the live backdrop (BRIDGE-GLASS). A transition program declares `from` and `to` and mixes two images by `progress`. `ShaderCanvas` (`MonacoLabs.Presto.Controls`) is a control filled by a `Shader` program on the render thread through an internal `CompositorScene` (BRIDGE-SCENES), which supplies the built-in `size`, `time` and `pointer`, animates the uniforms there through `Animate`, whose handle is a `ShaderAnimation`, and drives them from `MotionValue`s through `Follow`.

## Requirements

### Building and loading

- **BRIDGE-SHADERS-001** — When a program is built through `Shader`, `ColorFilter` or `Blender`, it shall compile as that kind.
  - Tests: `ShaderProgramTests.EachKindCompilesAndIsReadFromTheSignatureOfItsMain`
- **BRIDGE-SHADERS-002** — `Load` shall read the asset's text and build the program as the factories do, its kind read from the signature of `main` with comments and whitespace ignored: one `float2` a shader, one `half4` or `float4` a color filter, two of them a blender.
  - Tests: `ShaderProgramTests.LoadReadsAnAssetAndItsKind`, `ShaderProgramTests.EachKindCompilesAndIsReadFromTheSignatureOfItsMain`
- **BRIDGE-SHADERS-003** — When `main`'s signature is none of the three, or the text has no `main`, `Load` shall throw `FormatException`.
  - Tests: `ShaderProgramTests.AnUnknownSignatureOfMainThrowsFormatException`
- **BRIDGE-SHADERS-055** — `Sksl` shall be the text the program was built from, and `Asset` the `Uri` that `Load` read, null for a program built from text.
  - Tests: `ShaderProgramTests.LoadReadsAnAssetAndItsKind`

### Compile errors

- **BRIDGE-SHADERS-004** — When Skia rejects a program, building it shall throw `FormatException` whose message carries Skia's errors.
  - Tests: `ShaderProgramTests.AProgramThatDoesNotCompileThrowsFormatExceptionWithSkiasErrors`
- **BRIDGE-SHADERS-005** — When a uniform has a type `ShaderUniformType` does not list, such as a matrix or an array, building the program shall throw `FormatException`.
  - Tests: `ShaderProgramTests.AUniformOfAnUnsupportedTypeThrowsFormatException`

### Compiling without a platform

- **BRIDGE-SHADERS-006** — A program built off the UI thread, or before Avalonia's platform is set up, shall compile.
  - Tests: `ShaderProgramTests.AProgramCompilesOffTheUiThreadWithoutAPlatform`

### No native library

- **BRIDGE-SHADERS-007** — Where the native Skia library cannot load, a program shall be built all the same, with its uniforms and children read from its text, and draw nothing.
  - Tests: `ShaderProgramTests.WithoutTheNativeLibraryAProgramKeepsItsDeclarationsAndDrawsNothing`, `RenderBackendTests.AChainDrawsItsOtherElementsWithoutAnUncompiledProgram`
- **BRIDGE-SHADERS-056** — Testing whether the native library loads shall leave no native object behind, so that a missing library never ends the process.
  - Tests: manual — the test process has the library: publish the NativeAOT probe against an Avalonia that does not bring it, delete `libSkiaSharp` from the output, and check that the probe runs to its last case.

### Support

- **BRIDGE-SHADERS-046** — `ShaderSupport.IsAvailable` shall be true where the platform draws shader programs (BRIDGE-BACKENDS-035), and false where the native library cannot load or before Avalonia's platform is set up; it may be read on any thread.
  - Tests: `ShaderSupportTests.ShadersAreAvailableOnTheSkiaPlatformButNotWithoutTheNativeLibrary`
- **BRIDGE-SHADERS-047** — `ShaderSupport.ProbeAsync(topLevel)` shall complete in the render pass of the top level's next rendered frame, with `Gpu` when its drawing context draws programs on a GPU, `Software` when it draws them into a CPU raster, and `None` when it cannot draw them or the native library cannot load; the probe shall draw nothing into the frame and its visual shall be gone once the task completes.
  - Tests: `ShaderSupportTests.AWindowDrawnIntoACpuRasterProbesAsSoftwareAndTheProbeVisualIsGoneAfter`, `ShaderSupportTests.WithoutTheNativeLibraryAWindowProbesAsNone`
- **BRIDGE-SHADERS-048** — The probe shall draw through the top level's child visual while it has none, and otherwise through a host in its adorner layer, leaving the child visual in place; with neither, `ProbeAsync` shall throw `InvalidOperationException`, as it shall off the UI thread or for a top level with no compositor yet.
  - Tests: `ShaderSupportTests.ProbesOfOneWindowShareATaskAndATakenChildVisualProbesThroughTheAdornerLayer`
- **BRIDGE-SHADERS-049** — Probes of one top level shall share one probe until it completes, and canceling one probe's token shall end only that probe's wait.
  - Tests: `ShaderSupportTests.ProbesOfOneWindowShareATaskAndATakenChildVisualProbesThroughTheAdornerLayer`, `ShaderSupportTests.CancelingAProbeEndsOnlyItsOwnWait`
- **BRIDGE-SHADERS-054** — `ShaderSupport.CanDraw(program)` shall be true where `IsAvailable` is and the platform's backend draws the program (BRIDGE-BACKENDS-043), and false otherwise; it may be read on any thread.
  - Tests: `ShaderSupportTests.CanDrawAnswersForTheProgramAndThePlatform`

### Warm-up

- **BRIDGE-SHADERS-016** — A program that `CanDraw` is true for, named in `PrestoOptions.WarmUpShaders`, shall be drawn once, unseen, in the render pass of the first `TopLevel` loaded after `UsePresto(configure)`, leaving the window's pixels unchanged, and the warm-up visual shall be gone after that frame (BRIDGE-INIT-042).
  - Tests: `ShaderProgramTests.AWarmedProgramIsDrawnUnseenInTheFirstWindowsRenderPass`, `PrestoAvaloniaTests.TheWarmUpVisualDrawsInOneRenderedFrameAndIsGoneAfter`
- **BRIDGE-SHADERS-017** — In a window drawn on the GPU, that draw shall build the program's pipeline in the window's GPU context, so a host's first draw of the program afterwards builds none.
  - Tests: manual — headless draws on the CPU raster, where no pipeline can be seen; on Desktop under the JIT and NativeAOT, time a `FilteredImage.ShaderEffect`'s first frame with and without `WarmUpShaders` (measured, see Decisions); the Browser head was not timed.

### Uniforms

- **BRIDGE-SHADERS-008** — `Uniforms` shall list the uniforms the program declares outside comments, in declaration order, each with its name and its type: a `half` type as its `float` counterpart and a four-component `layout(color)` one as `Color`. Child shaders, color filters and blenders shall not be listed.
  - Tests: `ShaderProgramTests.UniformsListTheDeclaredNamesTypesAndOrder`

### Child shaders

- **BRIDGE-SHADERS-038** — A program's `uniform shader` children shall be read from its text outside comments, in declaration order, and listed in `Children` but not in `Uniforms`.
  - Tests: `ShaderProgramTests.ChildShadersAreReadButNotListedAsUniforms`
- **BRIDGE-SHADERS-039** — When Skia compiles other children than the text reads, a color filter or blender child included, building the program shall throw `FormatException`.
  - Tests: `ShaderProgramTests.AChildSkiaCompilesButTheTextDoesNotReadThrowsFormatException`

### Setting values

- **BRIDGE-SHADERS-009** — Setting a declared uniform through the indexer or `Set` shall store the value and raise `Changed` once per set. A `Color` shall be stored as its unpremultiplied channels from 0 to 1.
  - Tests: `ShaderEffectTests.SettingAUniformStoresItAndRaisesChangedOnce`
- **BRIDGE-SHADERS-010** — A number shall set a `float` or `int` uniform, a `Point` or `Vector` a `float2`, and a `Color` a `Color` or `float4` uniform. Floats shall set any uniform of as many components. An `int` uniform shall draw rounded.
  - Tests: `ShaderEffectTests.SettingAUniformStoresItAndRaisesChangedOnce`
- **BRIDGE-SHADERS-011** — Every uniform of a new effect shall be 0.
  - Tests: `ShaderEffectTests.AnimatingUniformsInterpolatesThroughTheCodecs`

### Bad values

- **BRIDGE-SHADERS-012** — Setting a name the program does not declare, or a value whose number of components is not the uniform's, shall throw `ArgumentException` and raise no `Changed`. So shall reading such a name through the indexer.
  - Tests: `ShaderEffectTests.AnUndeclaredNameOrAWrongTypeThrowsArgumentException`, `ShaderProgramTests.WithoutTheNativeLibraryAProgramKeepsItsDeclarationsAndDrawsNothing`

### Animating

- **BRIDGE-SHADERS-013** — An effect shall animate its uniforms by name: a `float` or `int` as a number, an `int` rounded; a `float2` through the `Point` codec; a `Color` through the `Color` codec. A `float3` or `float4` uniform is not animatable.
  - Tests: `ShaderEffectTests.AnimatingUniformsInterpolatesThroughTheCodecs`
- **BRIDGE-SHADERS-014** — When an effect's members were built before the bridge's codecs were registered, it shall animate through the codecs registered since.
  - Tests: `ShaderEffectTests.AnEffectWhoseMembersWereBuiltBeforeTheCodecsAnimatesThroughThem`

### The effect cache

- **BRIDGE-SHADERS-015** — Each program Skia compiled shall have one compiled effect, built when the program is built and shared by every thread and host. Changing a uniform shall never recompile it.
  - Tests: `ShaderProgramTests.EachProgramHasOneCompiledEffectSharedByEveryThread`

### Source effects

- **BRIDGE-SHADERS-040** — Where its host binds `content`, a source program's `content.eval(p)` shall sample the host's source with `p` in DIPs from the layer's top left, the coordinates `main` receives, at any render scaling and source DPI, after the elements that apply before the program.
  - Tests: `RenderBackendTests.ASourceProgramThatMirrorsContentDrawsAsTheFlippedBitmap`, `RenderBackendTests.AContentOfTwiceTheDpiSamplesAtTheSameDips`, `RenderBackendTests.AMatrixBeforeASourceProgramReachesContent`
- **BRIDGE-SHADERS-041** — Sampling `content` outside the source shall give the nearest edge pixel while `TileMode` is `Clamp`, the default, and transparency while it is `Decal`.
  - Tests: `RenderBackendTests.SamplingPastTheLeftEdgeFollowsTheTileMode`
- **BRIDGE-SHADERS-042** — Setting `TileMode` to a new value shall raise `Changed` once and renew the effect's snapshot, and a host's element shall carry it.
  - Tests: `ShaderEffectTests.TileModeRaisesChangedOnceAndReachesTheElement`

- **BRIDGE-SHADERS-050** — On a `Glass`, `content` shall be what is drawn behind the control, sampled as BRIDGE-SHADERS-040 and BRIDGE-SHADERS-041 say, `p` in DIPs from the glass's top left (BRIDGE-GLASS-015).
  - Tests: `GlassTests.AShaderEffectReplacesTheLookAndKeepsTheCornersAndTheFrost`, `GlassTests.PastTheBackdropAShaderEffectsTileModeApplies`

### Transition programs

- **BRIDGE-SHADERS-044** — A transition program, a `Shader` that declares `uniform shader from;` and `uniform shader to;` and no other child, shall receive the outgoing image as `from` and the incoming one as `to`, each sampled in DIPs as `content` is (BRIDGE-SHADERS-040, BRIDGE-SHADERS-041), and a declared `float progress` running from 0 to 1 over the transition (BRIDGE-IMAGE-081).
  - Tests: `ImageTransitionTests.ProgressZeroDrawsTheOldImageAndOneTheNew`, `ImageTransitionTests.AMidwayWipeProgramShowsTheNewImageOnTheLeftAndTheOldOnTheRight`

### Source images

- **BRIDGE-SHADERS-043** — A source image, which a host keeps per bitmap and render scaling, shall be copied once however many layers draw it, and its copy released when its last holder lets go.
  - Tests: `RenderBackendTests.TwoLayersOverOneSourceImageMakeOneCopyReleasedWithItsLastHolder`

### Shader canvas

- **BRIDGE-SHADERS-018** — While attached, a `ShaderCanvas` shall fill its bounds on the render thread through its `ShaderEffect`'s program, at the values of the effect's render-thread copy, combined by `Blend` with what is under it (BRIDGE-SCENES-036).
  - Tests: `ShaderCanvasTests.AUniformSetOnTheUIThreadReachesTheSceneOnTheNextFrameWithItsLatestValue`, `ShaderCanvasTests.TheFillCombinesWithWhatIsUnderItByItsBlendAndAChangedBlendShowsOnTheNextFrames`
- **BRIDGE-SHADERS-019** — When the program declares `float2 size`, the canvas shall set it before each draw to its size in DIPs, following its bounds.
  - Tests: `ShaderCanvasTests.SizeFollowsTheBounds`
- **BRIDGE-SHADERS-020** — When the program declares `float time`, the canvas shall set it before each draw to the seconds since the canvas attached, on the scene engine's clock, modulo `TimeWrap`, and a timer on the scene engine that never ends shall keep frames coming.
  - Tests: `ShaderCanvasTests.TimeFollowsTheCompositorClockInSecondsAndWrapsAtTimeWrap`
- **BRIDGE-SHADERS-021** — A value set on the UI thread's effect while the canvas is attached shall reach the render-thread copy on the next compositor frame, every value set before that frame's render pass in one message carrying the latest value of each uniform. Reading the UI thread's effect shall return its last set value, never the render thread's animated one.
  - Tests: `ShaderCanvasTests.AUniformSetOnTheUIThreadReachesTheSceneOnTheNextFrameWithItsLatestValue`, `ShaderCanvasTests.AnAnimationAdvancesWhileTheMainEngineNeverTicks`
- **BRIDGE-SHADERS-022** — When `ShaderEffect` changes while attached, the render thread shall take the new program and its values, and every animation of the old copy shall end as by `Cancel`.
  - Tests: `ShaderCanvasTests.SwappingTheEffectSendsItsProgramAndValuesAndEndsTheAnimation`
- **BRIDGE-SHADERS-023** — When `ShaderEffect` is set to an effect whose program is not a `Shader`, it shall throw `ArgumentException` and leave the property unchanged.
  - Tests: `ShaderCanvasTests.AnEffectOfAnotherKindThrowsArgumentExceptionAndLeavesThePropertyUnchanged`
- **BRIDGE-SHADERS-024** — Where the canvas cannot draw its program (the render backend does not draw it) or has no effect, it shall fill its bounds with `Background`, a change of which reaches the render thread on the next compositor frame.
  - Tests: `ShaderCanvasTests.WithoutShaderSupportTheCanvasDrawsItsBackground`
- **BRIDGE-SHADERS-025** — While its program declares no `time` and no animation of it runs, the canvas shall request no render-loop frames, and redraw only when a change from the UI thread arrives (BRIDGE-SCENES-015, BRIDGE-SCENES-020).
  - Tests: `ShaderCanvasTests.ACanvasWhoseProgramHasNoTimeStopsRequestingFramesOnceIdle`

### Animating a canvas

- **BRIDGE-SHADERS-026** — `ShaderCanvas.Animate(builder)` shall play the builder with the render-thread copy as its target, on the scene engine under the scene's scope, so it advances while the main engine never ticks; called before the canvas attaches, it shall start once it does.
  - Tests: `ShaderCanvasTests.AnAnimationAdvancesWhileTheMainEngineNeverTicks`, `ShaderCanvasTests.AnAnimationStartedBeforeTheCanvasIsShownPlaysOnceItIs`
- **BRIDGE-SHADERS-027** — `ShaderAnimation.Pause`, `Resume`, `Seek` and `Cancel` shall reach the animation on the next compositor frame and redraw the canvas. `Then` shall complete with the handle on the UI thread once the animation completes, after running its callback there, or at once when it already has, and stay pending, its callback never run, after `Cancel`, `Revert`, a detach or an effect swap, a completion that had not yet reached the UI thread included. Once the handle was canceled or reverted, the canvas detached or swapped its effect, or a later animation of the same uniform replaced this one, these controls shall do nothing.
  - Tests: `ShaderCanvasTests.TheHandlePausesSeeksCancelsAndResolvesThenOnTheUIThread`, `ShaderCanvasTests.SwappingTheEffectSendsItsProgramAndValuesAndEndsTheAnimation`, `ShaderCanvasTests.ThenRunsItsCallbackAndGivesTheHandle`, `ShaderCanvasTests.ACompletionThatArrivesAfterTheEndIsIgnored`, `ShaderCanvasTests.ResumingAReplacedAnimationDoesNotReviveIt`
- **BRIDGE-SHADERS-045** — `ShaderAnimation.ThenOrCancel` shall complete with the handle on the UI thread when `Then` would, and be canceled by `Cancel` or `Revert`, by a later `Animate` of the same uniform replacing it, and by the canvas detaching or swapping its effect first. An effect swap before the canvas attaches shall cancel it too. Called after either, it shall return a completed or canceled task by how the animation ended. When the token is canceled first, the task shall be canceled and the animation keep playing. Its continuations shall run asynchronously.
  - Tests: `ShaderCanvasTests.ThenOrCancelCompletesWhenTheAnimationCompletes`, `ShaderCanvasTests.ThenRunsItsCallbackAndGivesTheHandle`, `ShaderCanvasTests.ThenOrCancelIsCanceledByCancelADetachOrAnEffectSwap`, `ShaderCanvasTests.ASwapBeforeTheAttachCancelsAQueuedAnimation`, `ShaderCanvasTests.ACompletionThatArrivesAfterTheEndIsIgnored`, `ShaderCanvasTests.RevertPutsTheUniformsBackAndEndsTheHandle`
- **BRIDGE-SHADERS-051** — When `ShaderAnimation.Revert` is called, the uniforms the animation wrote shall return, on the next compositor frame, to the values they had before it, and the handle shall end as by `Cancel`. A completed, canceled or replaced animation shall be reverted too. After an earlier `Revert`, a detach or an effect swap, it shall do nothing.
  - Tests: `ShaderCanvasTests.RevertPutsTheUniformsBackAndEndsTheHandle`, `ShaderCanvasTests.RevertBeforeTheCanvasIsShownLeavesTheUniforms`, `ShaderCanvasTests.RevertAfterADetachOrAnEffectSwapDoesNothing`, `ShaderCanvasTests.RevertingTheScopeRevertsItsShaderAnimation`
- **BRIDGE-SHADERS-052** — A `ShaderAnimation` created while a scope is current shall be reverted with that scope, and shall count as released (CORE-SCOPE-048) once it was reverted or the canvas detached or swapped its effect.
  - Tests: `ShaderCanvasTests.RevertingTheScopeRevertsItsShaderAnimation`, `ShaderCanvasTests.AScopeDropsRevertedAndDetachedShaderAnimations`
- **BRIDGE-SHADERS-053** — `ShaderAnimation.Then` and `await` shall run their continuations asynchronously, so none resumes inside the dispatcher job that completes them; an `await` made on the UI thread shall resume there.
  - Tests: `ShaderCanvasTests.ThenNeverResumesInline`, `ShaderCanvasTests.TheHandlePausesSeeksCancelsAndResolvesThenOnTheUIThread`
- **BRIDGE-SHADERS-028** — The builder shall play the form that `Presto.Engine`'s `ReducedMotion` picks when `Animate` is called, whatever the flag when it starts.
  - Tests: `ShaderCanvasTests.AnimatePlaysTheReducedFormByTheFlagWhenItIsCalled`

### Hidden and reduced motion

- **BRIDGE-SHADERS-029** — While the app is hidden, `time` shall stop, and resume where it was when the app is shown (BRIDGE-SCENES-010).
  - Tests: `ShaderCanvasTests.AHiddenAppStopsTimeAndResumesItWhereItWas`
- **BRIDGE-SHADERS-030** — While `ReducedMotion` or `ReduceAll` is set on `Presto.Engine`'s own defaults, `time` shall stand at `ReducedTime`, and turning both off shall resume it from where it stopped.
  - Tests: `ShaderCanvasTests.ReducedMotionHoldsTimeAtReducedTimeAndResumesFromWhereItStopped`

### Pointer and followed values

- **BRIDGE-SHADERS-031** — When the program declares `float2 pointer`, the canvas shall set it before each draw to the pointer's position in its DIPs while the pointer is within its bounds, and to (-1, -1) before the first move, while the pointer is outside its bounds and after it leaves the top level. Moves shall be read on the canvas's `TopLevel` by a tunnel handler that also sees handled events, so a control laid over the canvas does not hide them, and a move that changes the value shall reach the render thread in the per-frame message of BRIDGE-SHADERS-021, which carries the latest position.
  - Tests: `ShaderCanvasTests.PointerReadsThePositionOverTheCanvasUnderAControlLaidOverItAndMinusOneOutside`
- **BRIDGE-SHADERS-032** — When the program declares no `float2 pointer`, a `pointer` of another type included, the canvas shall not set it.
  - Tests: `ShaderCanvasTests.AProgramWhosePointerIsNotAFloat2IsNotGivenOne`
- **BRIDGE-SHADERS-033** — While the canvas is attached, `Follow(uniform, value)` and `Follow(uniform, x, y)` shall set the uniform, on the UI thread's effect that was `ShaderEffect` when it was called, to the motion value (a `float2` to the pair) when following starts and on each `Changed` of a followed value, so the render-thread copy takes it on the next compositor frame (BRIDGE-SHADERS-021).
  - Tests: `ShaderCanvasTests.AFollowedUniformTracksItsMotionValueOnTheNextCompositorFrame`
- **BRIDGE-SHADERS-034** — Disposing the result of `Follow` shall stop following. Detaching the canvas shall suspend it, and reattaching shall resume it from the value the motion value holds then.
  - Tests: `ShaderCanvasTests.DisposingStopsFollowingAndDetachingSuspendsItUntilTheCanvasReattaches`
- **BRIDGE-SHADERS-035** — `Follow` of a name the program does not declare with one component, or two for the two-value form, shall throw `ArgumentException`. Without a `ShaderEffect`, `Follow` shall throw `InvalidOperationException`.
  - Tests: `ShaderCanvasTests.FollowingAnUndeclaredNameOrTheWrongNumberOfComponentsThrowsArgumentException`

### Accessibility

- **BRIDGE-SHADERS-057** — Neither a `ShaderCanvas` nor the canvas inside it shall be a control element to automation.
  - Tests: `ShaderCanvasTests.NeitherItNorItsInnerCanvasIsAnAutomationElement`

### Allocation

- **BRIDGE-SHADERS-036** — A draw whose built-in uniforms hold the values they held at the last draw shall leave the copy's snapshot as it was, so the backend reuses the shader it last built (BRIDGE-BACKENDS-032).
  - Tests: `ShaderCanvasTests.ARedrawWhoseUniformsDidNotChangeKeepsTheSnapshotTheShaderWasBuiltFrom`
- **BRIDGE-SHADERS-037** — A warm `ShaderCanvas` frame, whose program declares `time` and `size` while an `Animate` animation of another uniform runs, shall allocate no more than 576 bytes (median) more than a frame of a scene that fills the same window with a cached brush (BRIDGE-SCENES-025).
  - Tests: `BridgeAllocationTests.AShaderCanvasFrameWithinBudget`

## Invariants

- No public type of the feature names a Skia type (BRIDGE-BACKENDS-015); the compiled effect lives only in `MonacoLabs.Presto.Avalonia.Skia`.
- A program never changes after it is built, and neither does its compiled effect.
- An effect holds a value for each uniform its program declares, of that uniform's number of components, and nothing else.
- A `ShaderCanvas`'s effect is written only on the UI thread, and its render-thread copy only on the render thread.

## Edge cases

- Headless tests draw only into a CPU raster, so a probe's `Gpu` (BRIDGE-SHADERS-047) is checked by hand on the Desktop head, where the gallery's Shaders page shows the renderer its window probed.
- A program without uniforms has an empty `Uniforms`, and its effect has no members.
- A factory builds the kind it is named for, whatever `main` reads. Skia rejects a mismatched `main` with a `FormatException`; a program built where Skia cannot load is not checked.
- Several uniforms in one declaration (`uniform float2 a, b;`) are listed in their order.
- A `float2` animates from and to `Point` values; the `Point` codec does not decode a `Vector` end value, so a `Vector` is set through `Set(string, Vector)` only.
- `ShaderCanvas.Animate` without a `ShaderEffect` throws `InvalidOperationException`, and a `TimeWrap` of 0 or less throws `ArgumentException`.
- A value that a UI-thread animation sets reaches a `ShaderCanvas` a frame later than one set from an event handler: the main engine ticks inside the render pass, after that pass's changes were sent. `Animate` is the way to animate a canvas.
- Each attach builds a new scene, so `time` starts again from 0 and the animations of the last attach have ended. A swap keeps `time` running while the new program declares it.
- An `Animate` queued before the canvas attached does not play when `ShaderEffect` was swapped before the attach, nor when it was swapped away and back, and the `ReduceAll` it plays under is the flag at the attach.
- An animation's original value can pass to a later one of the same uniform when the scene's scope prunes (CORE-SCOPE-024), as in any scope, so `Revert` of the later one alone then returns the uniform to the older value.
- `Follow` keeps writing the effect it was given after `ShaderEffect` is swapped, so it no longer reaches the canvas; a follower for the new effect is made after the swap.
- The copy takes `pointer` when it draws, so with nothing else to redraw, the copy holds a new position a compositor frame after the message that carried it, as the drawn pixels of any uniform do.
- Touch drives `pointer` only as its pointer events report it: the canvas has no rule of its own for a touch that is not pressed.
- Only a host that knows a child's name binds it: `content` for a source effect or the backdrop of a `Glass`, `from` and `to` for a transition. A program with a child no host binds throws nothing: a fill (`FillProgram`, `CompositorScene.FillShader`, `Shine.ShaderEffect`) draws nothing, so a `ShaderCanvas` shows its `Background` (BRIDGE-SHADERS-024), and a mask, a color filter or the warm-up leaves it out, as BRIDGE-BACKENDS-027 and -031 do for unbuildable programs.
- `CanDraw` stays true of a program that the GPU driver rejects, and of one whose children the host does not bind.

## Threading and lifetime

- A program can be built on any thread. Its compiled effect is held in a process-wide, thread-safe weak table keyed by the program, so it is shared by the UI and render threads and released with the program.
- An effect is set and animated on the UI thread. A host takes an immutable snapshot of its values there, which the render thread draws from. An effect a `CompositorScene` owns is instead set and animated on the render thread, from the scene's own code, and drawn there through `FillShader` (BRIDGE-SCENES-036).
- A source image is made on the UI thread by its host and retained there by each draw operation; the backend copies its pixels on the thread that renders, at the first draw, and the last reference releases the copy on whichever thread disposes it. An offscreen draw on the UI thread (`FilteredImage.Snapshot()`, a `Distort` inside a `VisualSnapshot` or `RenderTargetBitmap`) and the render thread may race for the first copy; only one copy is kept and the other is released at once.
- `ShaderCanvas` is used on the UI thread. Each attach builds its internal scene there, from the effect's snapshot and the canvas's properties, and hands it to the render thread untouched (BRIDGE-SCENES); from then on the UI thread reaches it only through `CompositorCanvas.Invoke`, with snapshots, property changes, reduced-motion flags, swaps and handle controls. `ShaderAnimation.Then` and `ThenOrCancel` complete through `PostToUI`.
- A `ShaderAnimation` is held by the scope it was created in until it is reverted or the canvas detaches or swaps its effect. One that completed or was replaced stays, as its original values are still needed.

## Reduced motion

- A `ShaderEffect`'s uniforms animate as any target does, and the animation applies the reduced form.
- A `ShaderCanvas` holds `time` at `ReducedTime` while `ReducedMotion` or `ReduceAll` is set on `Presto.Engine`, and its `Animate` plays the form `ReducedMotion` picks when it is called (BRIDGE-SHADERS-028, BRIDGE-SHADERS-030). Unlike an app's scene, its internal scene follows the flags while attached (see The shader canvas's scene follows the flags).

## Allocation

- Setting a value writes into the effect's own storage and allocates nothing. The first snapshot after a change allocates the snapshot; a program's member table is built once, by its first effect.
- A `ShaderCanvas` change allocates, on the UI thread, the effect's snapshot and one message per compositor frame, which also carries the pointer; each `Animate` allocates its handle, params and message, and each `Follow` its follower.
- On the render thread, the canvas writes a built-in uniform only when its value changed (BRIDGE-SHADERS-036). A frame whose values changed, as every frame does while `time` is declared or an animation runs, allocates a new snapshot, and in SkiaSharp the copied `SKData` and the new `SKShader`: 392 bytes for a program of three uniforms, on top of the fill's backend and lease (120, BRIDGE-BACKENDS Allocation). The backend refills one uniform buffer per program and thread, which SkiaSharp copies into each shader, and the snapshot is one array of the exact size. BRIDGE-SHADERS-037's budget was measured as a median of 512 bytes on a Ryzen 9 9950X, Windows 11, in the Debug net10.0 headless suite; the canvas adds nothing to the same fill from a scene of the app's own.

## Provenance

- Adapted from `src/adapters/three/uniform.js`; the rest of the three.js adapter is not ported. Upstream, each three.js uniform node is a target of its own, animated through `value`, `color` or one axis at a time. Here one effect holds every uniform of a program, each animated under its own name, and a `float2` as a whole `Point`. Reason: an SkSL program's uniforms are set together on one effect, and a name is how SkSL addresses them.

## Decisions

- **A program is SkSL text, not a node graph or a list of built-in effects.** Reason: SkSL is what both Skia milestones compile, it runs on GPU and CPU raster alike, and every effect a user can describe stays one string. Rejected: a C# effect DSL compiled to SkSL, which would freeze a vocabulary before any sample has proven it.
- **The program holds the SkSL text; each backend holds what it compiled from it.** Reason: Avalonia's own Skia bindings (NSkia) compile the same text into another type of effect, so a compiled effect belongs to a renderer and not to the program or its text. Rejected for now: a `ShaderSource` type per renderer, held by the program; it would be internal, so any release can add it, and with one renderer its shape would be a guess.
- **SkSL is not translated.** A renderer that does not run SkSL needs its own hand-written source for the same uniforms and children, and until one exists a host shows its fallback there. Reason: a translator per renderer would tie each one to the subset of SkSL it can express, and Presto would have to maintain them all.
- **`Source` becomes `Sksl` and may be null.** Reason: a later program may have no SkSL. Nothing can build one yet, but saying so now avoids changing the annotation after 1.0. Rejected: keeping the name `Source`, as a program for several renderers has no one source.
- **Public types carry no Skia types.** `ShaderProgram` holds the text, kind, declared uniforms and children, and the asset it was loaded from, none of them a renderer's type. Reason: this keeps BRIDGE-BACKENDS-015 and the decision that the seam can be opened to other backends later without a break. Rejected: exposing `SKRuntimeEffect`, or an `SKShader` property, on a control.
- **Compile when the program is built, whatever the platform.** Every render backend provider there is then compiles it, Skia's always among them (BRIDGE-BACKENDS Decisions). Reason: an error surfaces on the line that wrote the program, not on some later frame on the render thread where no caller can catch it (BRIDGE-SCENES-016 would only log it). Compiling needs only the native library, not a drawing context or a set-up platform, so a program can be a `static readonly` field. Rejected: compiling lazily at first draw; compiling through the platform backend chosen as for outlines (BRIDGE-BACKENDS-016), which does not exist before `AfterSetup`.
- **The library is tested for through `SkiaSharpVersion.CheckNativeLibraryCompatible`.** Reason: it finds a missing or mismatched library without creating a native object. Compiling a program to find out left a half-built `SKString`, whose finalizer threw and ended the process at a later garbage collection.
- **A program compiles wherever the library loads, also where the platform does not draw it.** Reason: compiling is what reports an SkSL error to the developer (BRIDGE-BACKENDS Decisions say when Avalonia draws with other bindings).
- **A program draws nothing, rather than throwing, where the native library cannot load.** Reason: a shader is decoration, and an app must still run, as the neutral backend's other fallbacks let it.
- **`CanDraw` replaces `IsCompiled`.** It answers for the renderer the platform uses, as `IsAvailable` does, and is false before Avalonia's platform is set up; in a draw, a host asks the backend of its drawing context instead (BRIDGE-BACKENDS-043). Reason: "compiled" could be true of a program that draws nothing on the renderer in use. Rejected: keeping `IsCompiled` beside it, a second and wrong answer to the same question; making `IsCompiled` depend on the platform, since a program is built before there is one and a property that changes later is a trap.
- **Support is a process answer, for shaders and for one program, and a per-window probe, not a per-host query.** `ShaderSupport.IsAvailable` answers synchronously from the platform (BRIDGE-BACKENDS-035): its renderer is Avalonia.Skia's, on SkiaSharp, and the native library loads, so every context the platform makes draws the programs that compiled, and `CanDraw` answers whether one did. Whether a window draws them on a GPU or a CPU raster needs its drawing context, so `ProbeAsync` draws an empty visual into the window's next frame and reads the backend there, through the child visual slot the warm-up uses (BRIDGE-INIT Decisions) or, when that is taken, an adorner host. Reason: an app picks a static look before it builds a shader, and a software renderer draws every program but at a cost per pixel an app may not want for a full-window effect, so both answers matter before the first draw; each host still takes its own fallback per context (BRIDGE-SHADERS-024), since selection stays per drawing context (BRIDGE-BACKENDS Decisions). Earlier no query was offered, because every head the repo ships draws through Skia; it was added when an app asked how to tell. Rejected: a `SupportsShaders` per host, as `ParticleScene.SupportsBlending` is (it answers only after a host draws, too late to choose what to build); asking `Compositor.TryGetRenderInterfaceFeature` for a GPU feature (Avalonia.Skia lists only interop features there, which not every GPU backend offers); a probe that also checks programs on the GPU, which BACKLOG tracks as reporting GPU-side rejections.
- **Compile errors throw `FormatException`.** Reason: a program is text that failed to parse, as a bad ease string or `ImageTransition.Parse` input is. Rejected: a public `ShaderCompileException`, which would add a type for one message.
- **Uniforms are read from the text and checked against what Skia compiled.** The text gives the types, which Skia's effect does not expose, and the compiled effect's names must match them. Reason: a misspelled uniform otherwise animates nothing, silently, and a program lists its uniforms where Skia cannot load, too.
- **Only a program makes a `ShaderUniform`.** It has `init` properties and an internal constructor. Reason: it describes what a program declares, so an app only reads one, comparing its `Name` and `Type`; and a member added to a positional record changes its constructor and `Deconstruct`, which breaks. Rejected: a public constructor, whose only use was a value to compare `Uniforms` with.
- **Effects always validate.** Names and sizes are checked against the program's declarations on every renderer. Reason: the declarations are read from the text whether or not anything compiled, so a misspelled uniform fails the same way everywhere; it used to throw where Skia loads and be stored silently elsewhere. Rejected: validating only where the program draws, as the same code would then throw on one renderer and not on another.
- **A value fits a uniform by its number of components.** A number fits `float` and `int`, a point or vector `float2`, a color `Color` and `float4`, and the general `Set(string, params ReadOnlySpan<float>)` any uniform of that size. Reason: the general setter is the only way to set a `float3` or a plain `float4`, which have no Avalonia type, and the component count is what the uniform buffer checks. Rejected: a typed setter per SkSL type.
- **Uniforms animate through `IMemberTarget`.** The names are the program's own, read once into a member table per program. Reason: library types animate through typed member tables, never reflection (ARCHITECTURE §4, trim and NativeAOT). Rejected: one attached property per uniform, which needs a property per name.
- **`WarmUpShaders` is opt-in, and what it saves was measured.** On a Ryzen 9 9950X with an Arc B580 at 60 Hz, Windows 11, Desktop Release, a `FilteredImage` with the Image effects page's grade program was added 4 s after load, behind a plain `FilteredImage` already drawn, three runs each. Its first five frames had gaps of at most 31.7 ms with or without the warm-up, against a steady median of 15.5–16.4 ms, and neither mode was ahead under the JIT or NativeAOT, so a color filter's pipeline fits within that noise. What the warm-up did save was the synchronous cost of the program's first `ShaderEffect` (its member table), which fell from 8.6–9.7 ms to 0.7–0.8 ms under the JIT and from 0.4 ms to 0.1–0.2 ms under NativeAOT. Browser: manual — the WASM head was not timed. Reason: a program's first draw is cheap where it was measured, so warming every program by default would pay for programs an app may never draw.
- **The effect cache is process-wide, thread-safe and weak.** Reason: a program built on the UI thread is drawn by the render thread and by offscreen draws on the UI thread, and an `SKRuntimeEffect` is immutable and can be shared. Keyed weakly by the program, it releases the effect with the program. Rejected: per-thread caches like the falloff shaders' (BRIDGE-BACKENDS-024), which would compile each program twice; a strong cache, which would keep every program ever built.
- **A canvas control rather than a shader brush.** Reason: Avalonia's `IBrush` cannot carry an `SKShader` without private API, and a brush has no clock of its own. Rejected: a `ShaderBrush` through `[UnsafeAccessor]` into Avalonia.Skia's brush pipeline, which no other backend could ever implement.
- **`ShaderCanvas` is built on an internal `CompositorScene`.** Reason: the scene already owns a render-thread engine, a scope, posting, the hidden signal and frame-on-demand drawing (BRIDGE-SCENES-015, 020), all of which the canvas needs, and it never names a Skia type. Rejected: a UI-thread `ICustomDrawOperation` redrawn every frame, whose frame time is the UI thread's.
- **Time is in seconds and wrapped.** Reason: shader code conventionally takes seconds, and a `float` loses sub-frame precision after about a day of milliseconds. `TimeWrap` is public, so a program with a known period can wrap on it seamlessly. Rejected: milliseconds, Presto's unit everywhere else (ARCHITECTURE §4); time here is a uniform's value, not an API argument.
- **`Animate` runs on the scene engine.** Reason: that is the path with no UI-thread traffic per frame, as `CompositorCanvas.Emit` hands its parameters to its scene. Rejected: posting each UI-thread frame's value, which is bound to the UI thread again.
- **Reduced motion stops `time`.** Reason: an ambient generated surface that moves on its own is exactly the motion reduced motion exists to remove, and `time` is the only uniform the app did not animate itself; `ReducedTime` lets a program pick a still frame that reads well. Rejected: keeping `time` running as `Marquee` scrolls, whose motion carries content that would otherwise be clipped; a shader's carries none.
- **The shader canvas's scene follows the flags.** The canvas listens to `Presto.Engine.ReducedMotionChanged` while attached and posts both flags to its scene, which writes them into its engine's own defaults. Reason: holding `time` is the canvas's own reduced form, which an app cannot apply from outside, and the flags reach the render thread as a message, as every other UI-thread change does, so no engine is touched from two threads. An app's scene has no control to listen for it and keeps its snapshot (BRIDGE-REDUCED, Compositor scenes keep their snapshot). Rejected: re-reading the flags only at attach, which would leave a shown canvas moving after the user asked for less motion.
- **`Animate` picks its form on the UI thread.** The builder is resolved against `Presto.Engine` when `Animate` is called, and its reduced alternative dropped, before it is handed to the scene. Reason: the form then follows the UI thread's flag at the call, as BRIDGE-REDUCED-013 asks of the bridge's triggers, even for a call queued before the canvas attached. `ReduceAll` still applies on the scene engine, whose flags arrive in order with the call.
- **A change is sent from a dispatcher job above render priority.** The first change after a send posts one job at `DispatcherPriority.Normal`, which sends the snapshot of every value then. Reason: the job runs ahead of the render pass, so the values reach the next compositor frame. Rejected: `Compositor.RequestCompositionUpdate`, since a handler message sent from such a callback rides the commit after (Avalonia queues the visual's own callback behind those already running), a frame late; the top level's animation frame, which needs a `TopLevel` and is as late for values set during one.
- **Each attach builds a new scene from the canvas.** Reason: a scene is handed over untouched at attach (BRIDGE-SCENES), so the effect's snapshot and the properties travel with it, and the `Animate` calls queued before the show follow on a scene that already holds the effect. Rejected: posting the state once attached, which lands behind those queued calls.
- **The pointer is passed on, not hit-tested on the render thread.** The canvas reads moves on the UI thread and sends the latest position in the per-frame message that carries uniform changes. Reason: input arrives on the UI thread, and a post per move is what `ParticleEffect.MoveTo` already does; riding the uniform message costs no extra message per frame.
- **The pointer is read on the top level, tunneling and with handled events too, only while the program declares it.** Reason: a canvas is usually a background under other controls, which take the pointer events before it does, so its own `PointerMoved` would go quiet under them; the top level's tunnel sees every move first, as the pointer proximity values do (BRIDGE-FOLLOW-064). Rejected: the canvas's own events; `PrestoAvalonia.PointerOffsetValue`, whose 0 while the pointer is absent cannot be told from a position and whose touch counts only while pressed.
- **`Follow` writes the UI thread's effect.** Each followed change is set on the effect as a set from code is, and reaches the render thread in the per-frame message. Reason: the UI thread's effect stays the source of truth (BRIDGE-SHADERS-021), and that message carries a snapshot of every value, so a followed value kept only on the render copy would be overwritten by the next UI-thread change of any other uniform. Rejected: posting each change straight to the render copy, which also leaves the UI thread's effect reading a value the canvas no longer draws.
- **`ShaderAnimation.Then` stays pending after `Cancel`.** Reason: the handle mirrors `Timer` and `CompositorAnimation`, whose `Then` resolves only on completion. Rejected: resolving on cancel as `ParticleEffect` does, which has no end state to wait for.
- **`ShaderAnimation.Revert` restores the render thread's copy.** It runs `Animation.Revert` on the canvas's copy of the effect and ends the handle as `Cancel` does; the UI thread's effect was never written by the animation, so it needs nothing. It reaches a replaced animation, which the other controls leave alone, since a scope reverts newest first and the oldest original must be written last. Reason: a control's scope should undo what the control started, whichever thread it runs on. Rejected: `Revert` as an alias of `Cancel`, which would leave the uniforms where they stood.
- **The canvas counts swaps whether or not it is attached, and the scene compares the count.** The count moves on every change of `ShaderEffect` and on each detach. The scene is given it on attach and on each swap, and plays an `Animate` only when it was asked for at the scene's count. Reason: the handles of a canvas not yet shown end with a swap as those of a shown one do. Rejected: comparing effects, which misses a swap away and back and would play an animation whose handle has been canceled.
- **A late completion is dropped on the UI thread, and a replaced animation is not revived.** A completion the render thread had posted does nothing once the handle ended or the canvas's count moved on. The render thread ignores the controls of an animation canceled there, since a later animation of the same uniform cancels it before its handle hears of it, and `Timer.Resume` and `Timer.Seek` would revive it. Reason: the UI thread is where the app canceled, so its order is the one the app sees, and a revived animation keeps frames coming and, after a `Seek`, writes over the one that replaced it. One that completed can still be sought.
- **The source reaches the program as an image shader child, not through a runtime image filter.** Reason: SkiaSharp binds no runtime image filter in 3.119.4 or 4.151.2. An image child is public API in both milestones and is how Skia's own filter is built underneath. Rejected: a native shim binding `sk_imagefilter_new_runtime_shader`, which would ship native code per head, WASM included.
- **Pixels are copied into an `SKImage`, not reached through Avalonia's internals.** `Bitmap.CopyPixels` into a buffer of the copy's format is public, and the copy is made once per source image, not per frame. Reason: `Bitmap` does not give out its Skia image (BRIDGE-BACKENDS Decisions), and an `[UnsafeAccessor]` into Avalonia.Skia's immutable bitmap, which would save the copy, adds a private name per bitmap type. Measured on a Ryzen 9 9950X with an Arc B580, Windows 11, in a Release (JIT) Desktop build: a `FilteredImage` source lens over 2 048 px JPEGs (2 048 × 1 092 to 1 379) swapped every 1.5 s, a `Stopwatch` around the holder's first copy, three runs. Every copy ran on the render thread. The first copy of a run took 20.4–21.6 ms (JIT included), and the 29 after it 7.3–16.7 ms, median 12.8 ms: under a 60 Hz frame on Desktop, paid once per source image. Browser and Android are not timed (see Open items); the accessor comes back only if the copy costs more than a frame for a full-screen photo there.
- **Children's coordinates are DIPs, the image mapped by a local matrix.** Reason: a program then reads the same at any render scaling and source size, as the built-in elements' lengths do (BRIDGE-BACKENDS), and never sees pixels.
- **Only the `Clamp` and `Decal` tile modes.** Reason: they are the two edge behaviors the samples need, extended edges and transparency past them. `Repeat` and `Mirror` wait for a sample that asks.
- **Only `uniform shader` children are read, and another kind throws.** Reason: a host binds images, which only a shader child takes, and a color filter or blender child no host could ever bind would otherwise draw nothing, silently. Skia's compiled children are checked against the names read, as its uniforms are.

## Non-goals

- Matrix and array uniforms.
- Child shaders other than the names a host binds (`content`, and `from` and `to`), child shaders set from C#, and color filter or blender children.
- A second backend's shader compiler.
- Translating one shading language into another.

## Open items

- The NativeAOT path of `ShaderCanvas` (the effect's member table, the scene engine, `Animate` and the program fill) is pinned by the AOT probe's `shader-canvas` case (`tests/MonacoLabs.Presto.AotProbe`), not by the suites, and that of source effects and transition programs by its `shader-source` and `shader-transition` cases.
- A `float2` uniform does not animate to a `Vector` end value, though the change proposal named a vector codec beside the double, point and color ones: its member is a `Point` accessor, and the `Point` codec does not decode a `Vector`. A `Vector` is set through `Set(string, Vector)` only.
- The Browser (WASM) head was not timed: a program's first draw with and without `WarmUpShaders` (BRIDGE-SHADERS-017), and the first `ShaderEffect`'s member-table build.
- The source image's pixel copy for a 2 048 px photo is timed on Desktop only (see the copy decision). Browser (WASM AOT Release) and Android are manual and not yet timed, since neither head can be driven here; the copy decision stands until they are.
