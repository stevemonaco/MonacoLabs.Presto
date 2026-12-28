---
id: BRIDGE-SCENES
title: Compositor scenes
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto.Compositor
sources:
  - MonacoLabs.Presto.Avalonia/Compositor/CompositorCanvas.cs
  - MonacoLabs.Presto.Avalonia/Compositor/CompositorScene.cs
  - MonacoLabs.Presto.Avalonia/Compositor/CompositorSceneHandler.cs
  - MonacoLabs.Presto.Avalonia/Compositor/PushedBlend.cs
  - MonacoLabs.Presto.Avalonia/Compositor/RenderThreadWork.cs
  - MonacoLabs.Presto.Avalonia/Compositor/SceneDot.cs
  - MonacoLabs.Presto.Avalonia/Compositor/SceneLine.cs
  - MonacoLabs.Presto.Avalonia/Compositor/ScenePoint.cs
  - MonacoLabs.Presto.Avalonia/Compositor/SceneText.cs
types:
  - CompositorCanvas
  - CompositorScene
  - PushedBlend
  - SceneDot
  - SceneLine
  - ScenePoint
  - SceneText
tests:
  - CompositorSceneTests
  - CompositorMessagingTests
  - CompositorRenderTests
  - SceneTextTests
  - LifetimeHiddenTests
  - BridgeAllocationTests
  - CompositorPageTests
  - RenderThreadWorkTests
upstream: []
depends:
  - BRIDGE-INIT
  - BRIDGE-BACKENDS
  - BRIDGE-SHADERS
  - CORE-ENGINE
  - CORE-SCOPE
  - CORE-CALLBACKS
  - CORE-REDUCED
---

# Compositor scenes

## Purpose

A `CompositorCanvas` hosts a `CompositorScene` whose own Presto `Engine` is ticked by Avalonia's render loop and which draws with an `ImmediateDrawingContext`, so the whole Presto model (tweens, keyframes, springs, stagger, timelines, callbacks) keeps running while the UI thread is blocked. The scene's targets are plain objects it draws itself; it never writes an `AvaloniaProperty`. `SceneText` draws ASCII text there without allocating, `FillDots` draws thousands of dots in one call, `StrokeLines` hundreds of lines that taper and fade, and `FillShader` fills through a shader program (BRIDGE-SHADERS). Particle scenes (BRIDGE-PARTICLES) build on this.

## Requirements

### Canvas

- **BRIDGE-SCENES-001** — When a canvas attaches to the visual tree, it shall create a composition custom visual as its element child visual, sized to its bounds, and hand its `Scene`, if any, to the render thread.
  - Tests: `CompositorSceneTests.AttachCreatesTheChildVisualAndRunsOnAttachedOnTheSceneEngine`
- **BRIDGE-SCENES-002** — When the canvas's bounds change while attached, the scene's `Size` shall follow them.
  - Tests: `CompositorSceneTests.TheSceneRendersAtTheCanvasSizeAndFollowsItWhenItChanges`
- **BRIDGE-SCENES-003** (inherited) — When `Scene` changes while the canvas is attached, the old scene shall be detached as on detach and the new one, if not null, attached; when the new scene cannot be claimed (BRIDGE-SCENES-032), the swap shall throw and the previous scene shall stay attached and running.
  - Tests: `CompositorSceneTests.ReplacingTheSceneWhileAttachedDetachesTheOldOneAndAttachesTheNew`, `CompositorSceneTests.FailedSceneSwapLeavesPreviousSceneAttached`
- **BRIDGE-SCENES-004** — When the canvas detaches, the render thread shall revert the scene's `Scope`, pause its engine and drop its children, and the canvas shall remove its child visual.
  - Tests: `CompositorSceneTests.DetachRevertsTheSceneScopeAndEmptiesItsEngine`, `CompositorPageTests.ThePageRunsAndRevertsEverythingOnDetach`
- **BRIDGE-SCENES-005** — When a canvas attaches again, its scene shall get a new engine and scope and `OnAttached` shall run again.
  - Tests: `CompositorSceneTests.AttachingAgainGivesTheSceneANewEngineAndScope`
- **BRIDGE-SCENES-032** — When a canvas attaches with, or is given while attached, a scene another attached canvas holds, it shall throw `InvalidOperationException` and leave the scene with the first canvas, and the throwing canvas shall keep the scene it held.
  - Tests: `CompositorSceneTests.ASceneAttachedToOneCanvasCannotBeAttachedToAnother`, `CompositorSceneTests.FailedSceneSwapLeavesPreviousSceneAttached`
- **BRIDGE-SCENES-034** — When a scene is attached through another canvas before its former canvas's detach reaches the render thread, the render thread shall first detach it from its former handler as on detach (BRIDGE-SCENES-004), so the former scope's cleanups run and its engine's pending waits are canceled before `OnAttached` runs again, and the former canvas's late detach shall then do nothing.
  - Tests: `CompositorSceneTests.ASceneTransferredAheadOfItsFormerCanvasDetachIsRevertedFirst`
- **BRIDGE-SCENES-006** — `Post` on an attached canvas shall deliver the message to `OnMessage` on the render thread, in posting order, on the compositor frame after it was posted.
  - Tests: `CompositorMessagingTests.MessagesArriveInOrderIncludingTheOnesPostedBeforeAttach`
- **BRIDGE-SCENES-007** (inherited) — `Post` on a canvas outside the visual tree shall queue the message and send the queue, in order, right behind the attach message; replacing a scene while the canvas is outside the visual tree shall clear the queue, so messages posted for the old scene never reach the new one, while the first scene given to a canvas that had none shall keep the messages posted before it.
  - Tests: `CompositorMessagingTests.MessagesArriveInOrderIncludingTheOnesPostedBeforeAttach`, `CompositorMessagingTests.ReplacingDetachedSceneClearsQueuedMessages`, `CompositorMessagingTests.MessagesPostedBeforeTheFirstSceneIsSetReachIt`
- **BRIDGE-SCENES-008** — `Post` called off the UI thread shall fail a `Debug.Assert`.
  - Tests: `CompositorMessagingTests.PostingOffTheUIThreadFailsAnAssertion`
- **BRIDGE-SCENES-009** — `Invoke<TScene>` shall run the action against the live scene on the render thread when the scene is a `TScene`, do nothing otherwise, and never reach `OnMessage`.
  - Tests: `CompositorMessagingTests.InvokeReachesTheTypedSceneOnItsOwnEngine`
- **BRIDGE-SCENES-010** — While the app is hidden, the canvas shall set its scene engine's `Hidden`, so the engine pauses and later resumes where it was.
  - Tests: `LifetimeHiddenTests.ASceneEnginePausesWhileHiddenAndResumesWhereItWas`

### Scene engine

- **BRIDGE-SCENES-011** — `OnAttached` shall run on the render thread with the scene's engine as `Engine.Current` and its `Scope` current, so animations it creates register with both.
  - Tests: `CompositorSceneTests.AttachCreatesTheChildVisualAndRunsOnAttachedOnTheSceneEngine`
- **BRIDGE-SCENES-012** — The scene engine shall start with a copy of the main engine's own defaults, taken on the UI thread when the scene attaches and handed to the render thread; a `Scope`'s temporary defaults active at that moment are not copied.
  - Tests: `CompositorSceneTests.TheSceneEngineStartsFromACopyOfTheDefaultsTakenAtAttach`, `CompositorSceneTests.AttachingASceneInsideAScopeSnapshotsMainOwnDefaults`
- **BRIDGE-SCENES-013** — The scene engine's time shall be the compositor clock in milliseconds, advanced by the render loop whether or not the main engine ticks.
  - Tests: `CompositorSceneTests.TheSceneAdvancesWhileTheMainEngineNeverTicks`
- **BRIDGE-SCENES-014** — `OnMessage` and `Invoke` actions shall run under the scene's engine and scope, as `OnAttached` does.
  - Tests: `CompositorMessagingTests.InvokeReachesTheTypedSceneOnItsOwnEngine`
- **BRIDGE-SCENES-015** — When the scene engine runs out of children, the canvas shall stop requesting render-loop frames until the engine starts its frame source again.
  - Tests: `CompositorSceneTests.TheFrameSourceStopsRenewingOnceTheEngineIsIdle`
- **BRIDGE-SCENES-016** — When a scene tick throws, the exception shall be logged at `Error` in Avalonia's `Animations` area and later frames shall still run.
  - Tests: `CompositorSceneTests.AThrowingTickIsLoggedAndLaterFramesStillRun`
- **BRIDGE-SCENES-017** — When `OnAttached` throws, the animations it created before the throw shall keep running and the UI thread's `Engine.Current` shall be unchanged.
  - Tests: `CompositorMessagingTests.AThrowingOnAttachedLeavesTheAnimationItCreatedRunning`
- **BRIDGE-SCENES-018** — When `OnMessage` throws, later messages and later frames shall still be processed.
  - Tests: `CompositorMessagingTests.AThrowingOnMessageStopsNeitherLaterMessagesNorLaterFrames`

### Drawing

- **BRIDGE-SCENES-019** — After every frame in which the scene engine ticked, the scene shall be redrawn: `OnRender` runs with the canvas size, clipped to it, and with the scene's engine as `Engine.Current`, as `OnAttached`, `OnMessage` and `Invoke` do.
  - Tests: `CompositorRenderTests.AnAnimatingSceneRedrawsItselfEveryFrame`, `CompositorSceneTests.TheSceneRendersAtTheCanvasSizeAndFollowsItWhenItChanges`, `CompositorSceneTests.OnRenderSeesTheSceneEngineAsCurrent`
- **BRIDGE-SCENES-020** — While the scene engine is idle and nothing calls `Invalidate`, the scene's pixels shall stay unchanged.
  - Tests: `CompositorRenderTests.ASceneThatNeverInvalidatesLeavesThePixelsAlone`
- **BRIDGE-SCENES-021** — `Invalidate` shall redraw an idle scene once.
  - Tests: `CompositorRenderTests.InvalidateRedrawsAnIdleSceneAndNothingElseDoes`
- **BRIDGE-SCENES-022** — `Now`, `Size` and `Invalidate` before the scene first attaches, or once its canvas has detached it, shall throw `InvalidOperationException`, and in Debug fail an assertion when called off the scene engine's thread.
  - Tests: `CompositorSceneTests.TheHandlerMembersThrowBeforeAttachAndAfterDetach`
- **BRIDGE-SCENES-023** (inherited) — `Brush` shall return the same instance for the same color and opacity, with opacity clamped to 0..1 and rounded to 256 steps.
  - Tests: `CompositorRenderTests.TheBrushCacheReusesInstancesAndQuantizesOpacity`
- **BRIDGE-SCENES-024** — When the brush cache holds 1 024 brushes, the next new brush shall clear it first.
  - Tests: `CompositorSceneTests.TheBrushCacheNeverGrowsPastItsBoundAndHandsBackTheSameBrushForOneColor`
- **BRIDGE-SCENES-025** — Once the brush cache is warm, a scene frame that tweens and draws, without a blend, a `FillDots` (BRIDGE-SCENES-042), a `StrokeLines` (BRIDGE-SCENES-050) or a `Normal` `Glow` (BRIDGE-PARTICLES Allocation), shall allocate no more than 64 bytes per frame (median).
  - Tests: `BridgeAllocationTests.CompositorSceneFramesWithinBudget`
- **BRIDGE-SCENES-035** — `PushBlend(context, blend)` shall draw what follows, until the `PushedBlend` it returns is disposed, as one layer combined by `blend` (BRIDGE-PARTICLES) with what is under it, the controls beneath the canvas included; for `Normal`, and where the render backend does not support blending (BRIDGE-BACKENDS), it shall change nothing.
  - Tests: `CompositorRenderTests.ALineInsideAPushedBlendBlendsWithTheControlUnderTheCanvasAndOneAfterItDoesNot`, `CompositorRenderTests.WithoutBlendingAPushedBlendDrawsAsNormal`
- **BRIDGE-SCENES-036** — `FillShader(context, effect, rect, blend)` shall fill `rect` through the effect's program at the values the effect holds when it is called, its `p` in DIPs from the rect's top left, combined by `blend` with what is under it (BRIDGE-BACKENDS-029), and return true. Where the render backend does not draw the program (BRIDGE-BACKENDS-043), it shall draw nothing and return false; for a program that is not a `Shader` it shall throw `ArgumentException`, whatever the backend.
  - Tests: `CompositorRenderTests.FillShaderPaintsTheProgramOverTheCanvas`, `CompositorRenderTests.FillShaderDrawsNothingAndReturnsFalseWithoutShadersOrACompiledProgram`, `CompositorRenderTests.FillShaderThrowsForAProgramOfAnotherKind`
- **BRIDGE-SCENES-037** — `FillDots(context, dots, blend)` shall draw each `SceneDot` as a filled circle of its radius in DIPs around its center, in its color with the alpha multiplied by its opacity clamped to 0..1, in order, each combined by `blend` with what is under it, the dots before it and the controls beneath the canvas included.
  - Tests: `CompositorRenderTests.ALaterDotCoversTheOnesBeforeIt`, `CompositorRenderTests.ADotsOpacityMultipliesItsColorsAlpha`, `CompositorRenderTests.OverlappingDotsBlendWithEachOtherAndTheControlUnderTheCanvas`
- **BRIDGE-SCENES-038** — `FillDots` of an empty span shall draw nothing and ask for no render backend.
  - Tests: `CompositorRenderTests.NoDotsDrawNothingAndAskForNoBackend`
- **BRIDGE-SCENES-039** — A dot whose radius is 0 or less shall draw nothing.
  - Tests: `CompositorRenderTests.ADotWithoutARadiusDrawsNothing`
- **BRIDGE-SCENES-040** — Where the render backend does not support blending (BRIDGE-BACKENDS), `FillDots` shall draw the dots one at a time, in order, as `Normal`.
  - Tests: `CompositorRenderTests.WithoutBlendingDotsDrawOneAtATimeAsNormal`
- **BRIDGE-SCENES-041** — `SupportsBlending` shall be true until `PushBlend`, `FillDots`, `StrokeLines` or a `ParticleScene`'s own drawing (BRIDGE-PARTICLES-080) has drawn with a blend other than `Normal`, and from then on say whether the backend it last drew such a blend with supported it.
  - Tests: `CompositorRenderTests.WithoutBlendingDotsDrawOneAtATimeAsNormal`, `CompositorRenderTests.WithoutStrokesLinesDrawSegmentBySegmentAsNormal`, `CompositorRenderTests.WithoutBlendingAPushedBlendDrawsAsNormal`, `ParticleSceneTests.WithoutBlendingABlendedSystemDrawsAsNormal`
- **BRIDGE-SCENES-042** — A warm scene frame that tweens its dots and draws them with one `FillDots` shall allocate no more than 128 bytes (median) more than a frame that draws the same dots opaque from cached brushes.
  - Tests: `BridgeAllocationTests.ASceneThatFillsDotsDrawsWithinItsBudget`
- **BRIDGE-SCENES-043** — `StrokeLines(context, points, lines, blend)` shall draw each `SceneLine` in order through its range of `points`, straight from point to point, in its color, its width in DIPs and its opacity (clamped to 0..1, multiplying the color's alpha) running evenly from each point's to the next one's, each line combined by `blend` with what is under it, the lines before it and the controls beneath the canvas included.
  - Tests: `CompositorRenderTests.ALineTapersFromItsWidthAtOneEndToNothingAtTheOther`, `CompositorRenderTests.ALineFadesFromOpaqueToNothing`, `CompositorRenderTests.LinesDrawInOrderAndBlendWithEachOtherAndTheControlUnderTheCanvas`
- **BRIDGE-SCENES-044** — A translucent line shall cover itself again where it crosses itself or bends tighter than half its width; at any other turn it shall cover each pixel once. A sharp turn shall be rounded to half the line's width.
  - Tests: `CompositorRenderTests.ATranslucentLineCoversItselfAgainWhereItCrossesItselfButNotAtItsTurns`
- **BRIDGE-SCENES-045** — Neighboring points at one position shall draw as the first of them alone.
  - Tests: `CompositorRenderTests.PointsAtOnePlaceDrawAsOne`
- **BRIDGE-SCENES-046** — `StrokeLines` with no lines shall draw nothing and ask for no render backend.
  - Tests: `CompositorRenderTests.NoLinesDrawNothingAndAskForNoBackend`
- **BRIDGE-SCENES-047** — A line of fewer than two points, or whose points are all at one position, shall draw nothing.
  - Tests: `CompositorRenderTests.ALineOfFewerThanTwoPointsDrawsNothing`
- **BRIDGE-SCENES-048** — When the range of any line is not inside `points`, `StrokeLines` shall throw `ArgumentOutOfRangeException` before it draws anything, whatever the backend.
  - Tests: `CompositorRenderTests.ALineOutsideThePointsThrowsBeforeAnythingIsDrawn`
- **BRIDGE-SCENES-049** — Where the render backend does not support blending (BRIDGE-BACKENDS), `StrokeLines` shall draw each segment as a straight line of the mean width and opacity of its ends, in order, as `Normal`, leaving out the ones without a width.
  - Tests: `CompositorRenderTests.WithoutStrokesLinesDrawSegmentBySegmentAsNormal`
- **BRIDGE-SCENES-050** — A warm scene frame that draws its lines with one `StrokeLines` shall allocate no more than 208 bytes (median) more than a frame that draws none of them, whatever the number of lines.
  - Tests: `BridgeAllocationTests.ASceneThatStrokesLinesDrawsWithinItsBudgetWhateverTheirNumber`

### Reaching the UI thread

- **BRIDGE-SCENES-026** — `PostToUI` shall run its action on the UI thread through the dispatcher, never inline on the render thread.
  - Tests: `CompositorMessagingTests.PostToUIRunsItsActionOnTheUIThread`
- **BRIDGE-SCENES-027** — `Then()` on a timer the scene created shall complete its continuations on the thread pool.
  - Tests: `CompositorMessagingTests.ASceneTimersThenCompletesOnTheThreadPool`

### Listing render-thread work

- **BRIDGE-SCENES-051** — While a canvas is attached and holds a scene, the bridge's internal list of render-thread work shall hold one entry for it, naming the canvas as host and the type of the scene.
  - Tests: `RenderThreadWorkTests.ACanvasIsListedOnceWhileItIsAttachedWithAScene`
- **BRIDGE-SCENES-052** — When `Scene` changes on an attached canvas, its entry shall name the new scene, or go when the new value is null; when the new scene cannot be claimed (BRIDGE-SCENES-032), the entry shall keep naming the scene held.
  - Tests: `RenderThreadWorkTests.ALiveCanvasIsListedWithTheSceneItWasLastGiven`, `RenderThreadWorkTests.ARejectedSceneIsNotListed`
- **BRIDGE-SCENES-053** — While a `ShaderCanvas` is attached, the list shall name it, not the canvas inside it, as the host of its scene.
  - Tests: `RenderThreadWorkTests.AShaderCanvasIsListedAsTheHostOfItsScene`
- **BRIDGE-SCENES-054** — The list shall keep no host alive, and shall drop the entry of one that has been collected.
  - Tests: `RenderThreadWorkTests.AListedHostIsNotKeptAliveAndItsEntryGoesWithIt`, `RenderThreadWorkTests.ARemovedCanvasIsCollected`
- **BRIDGE-SCENES-055** — The list's version shall move whenever its entries change, and only then.
  - Tests: `RenderThreadWorkTests.TheVersionMovesOnlyWhenTheListChanges`, `RenderThreadWorkTests.AListedHostIsNotKeptAliveAndItsEntryGoesWithIt`

### Scene text

- **BRIDGE-SCENES-028** — `SceneText` shall build one immutable glyph run per character U+0020..U+007E of the default typeface at the given font size, with `Height` the typeface's line spacing at that size.
  - Tests: `SceneTextTests.GlyphsLandInsideTheMeasuredBoxAndAnEmptyStringLeavesItUntouched`
- **BRIDGE-SCENES-029** (inherited) — `Measure` shall sum each character's own advance, counting characters outside U+0020..U+007E as zero.
  - Tests: `SceneTextTests.GlyphsLandInsideTheMeasuredBoxAndAnEmptyStringLeavesItUntouched`
- **BRIDGE-SCENES-030** — `Draw` shall draw each character with the box's top-left at `origin`, advancing by its own width with no kerning or shaping, skip characters outside the range without advancing, and draw nothing for an empty string.
  - Tests: `SceneTextTests.GlyphsLandInsideTheMeasuredBoxAndAnEmptyStringLeavesItUntouched`, `SceneTextTests.TheReadoutFollowsTheStringTheSceneHolds`
- **BRIDGE-SCENES-033** — `SceneText` shall implement `IDisposable`, idempotently disposing its cached `IImmutableGlyphRunReference` instances so that subsequent `Draw` calls draw nothing without throwing; a dispose from any thread shall wait for a `Draw` in flight.
  - Tests: `SceneTextTests.DisposingSceneTextReleasesRunsAndDrawBecomesANoOp`

### Defaults

- **BRIDGE-SCENES-031** (inherited) — When `Brush` is called without an opacity, the brush shall be fully opaque (opacity 1).
  - Tests: `CompositorRenderTests.ABrushWithoutAnOpacityIsFullyOpaque`

## Invariants

- After attach the scene belongs to the render thread: `OnAttached`, `OnMessage`, `OnRender` and every callback of what they create run there, and none touches an `AvaloniaObject` except through `PostToUI`.
- The UI thread reaches an attached scene only through `Post` and `Invoke`.
- One engine and one scope per attachment; detaching leaves the engine with no children.
- A scene is attached to at most one canvas at a time.

## Edge cases

- A canvas attached with `Scene` null drops messages it receives; messages are queued only while the canvas itself is outside the visual tree.
- A canvas without a composition visual on attach (no compositor) does nothing and queues posts.
- Messages posted to a canvas outside the visual tree before its `Scene` is first set stay queued for that scene: a canvas configured before its scene is assigned, as XAML and object initializers do in either order, loses nothing.
- After a rejected swap the `Scene` property names the rejected scene while the canvas keeps running the previous one: setting `Scene` back to the previous scene changes nothing, any other value swaps as usual, and detaching releases the previous scene. If the canvas later attaches again it attaches what `Scene` names.
- The effects of a `ParticleScene` complete when its canvas detaches or is given another scene (BRIDGE-PARTICLES-076).
- Drawings that overlap inside one `PushBlend` cover each other as usual, and only their layer blends; for two beams to add up where they cross, give each its own push. The layer is as large as the clip, so a scene with many pushes should clip each.
- A line ends flat, half a device pixel past its first and last point. Where it is thinner than a device pixel it stays a pixel wide and fades instead.
- After detach, `Scene.Engine` and `Scope` still name the reverted engine and scope until the next attach.
- A plain object a scene animates by name is reached by reflection; in a trimmed or NativeAOT app its type is passed to `Presto.RegisterTarget<T>()` (CORE-TARGETS).

## Threading and lifetime

- The scene is constructed on the UI thread (in code or XAML) and handed over untouched at attach, together with a copy of the main engine's own defaults taken on the UI thread; the compositor's batch queue publishes both, and the render thread never reads `Presto.Defaults`.
- The render loop drives frames only while the engine has children; idle scenes cost nothing.
- Survives a blocked UI thread wherever the render loop has its own thread; Browser and headless render on the UI thread, a documented limitation (see BRIDGE-THREAD). Freeze-proofing is checked by hand on the sample's Compositor page with the gallery's freeze (Settings, or Ctrl+Shift+U).
- The list of render-thread work (BRIDGE-SCENES-051) belongs to the UI thread, where its hosts report themselves; it holds a weak reference to the host and only the type name of the scene, and nothing reads a scene's engine for it.
- `SceneText` is built on the UI thread (the scene's constructor) and drawn only from the render thread; it may be disposed from either.

## Reduced motion

- Not affected by the bridge: the scene engine starts from the copy of the main engine's own `PrestoDefaults`, `ReducedMotion` included, that the canvas takes on the UI thread at attach, and the scene's animations follow the core rules (CORE-REDUCED) on that copy. A later change of the main engine's flag does not reach an attached scene, whose engine ticks off the UI thread (see Compositor scenes keep their snapshot, BRIDGE-REDUCED).

## Allocation

- A frame is the core tick plus `OnRender`; with brushes from `Brush` and text from `SceneText` it allocates nothing beyond the budget of BRIDGE-SCENES-025. `Post` allocates per message; `Invoke` allocates a wrapper delegate. A `PushBlend` other than `Normal` allocates its backend, paint and leases, but no wrapper: `PushedBlend` is a struct. A `FillDots` allocates 120 bytes, its backend and a lease, whatever the number of dots, once the buffer the scene keeps has grown to them; its fallback allocates only brushes the cache does not hold. A `StrokeLines` allocates 200 bytes whatever the number of lines and points: the same 120, and the 80 of the managed wrapper around the vertices, whose native copy grows with the points; the thread keeps the buffers they are built in. Its fallback allocates a pen per segment. A `FillShader` allocates its backend and a lease, and rebuilds the program's shader only after a value of the effect changed (BRIDGE-BACKENDS-032).

## Provenance

- No upstream counterpart: anime.js has one engine on the page's main thread. A scene owns a second engine because that is the only way Presto's full model survives a stalled UI thread.

## Decisions

- **Render-thread work is a separate API named "Compositor", and a scene owns its engine.** `CompositorCanvas` and `CompositorScene` are explicit types; the UI thread never ticks a scene, the render thread never writes an `AvaloniaProperty`, and the scene engine is ambient while its code runs. Reason: "compositor" is Avalonia's own term; a scene engine is the only path where the full Presto model survives a stalled UI thread, and an ambient engine lets scene code call `Presto.Animate` exactly as UI-thread code does. Rejected: `RenderThread*` names; `Composition*` names, since the core already uses `Composition` for replace/overlap/additive.
- **An idle scene stops requesting frames.** The handler renews its render-loop registration only while the engine has children, and invalidates once after a frame in which the engine ticked. Reason: an idle scene costs nothing and lets the render loop sleep, as the UI-thread frame source does.
- **The scene tick is wrapped in a try/catch that logs.** Reason: Avalonia does not catch exceptions from the animation-frame callback, so one would take the render thread down; message and render exceptions Avalonia already catches.
- **Scenes draw with `ImmediateDrawingContext`; path drawing is the app's own business.** Scenes cache immutable brushes and pens, and a scene that needs more than the polylines of `StrokeLines` leases Skia itself through the lease feature. Reason: `ImmediateDrawingContext` has no geometry drawing, and the bridge keeps Skia behind its internal render seam (BRIDGE-BACKENDS), so a scene's API names no Skia type.
- **`PushBlend` blends a layer.** Reason: a layer takes anything Avalonia can draw, and a scene pushes a blend around a few beams or flashes. Particles, which have to add up among themselves by the thousand, take another path (BRIDGE-BACKENDS Decisions).
- **`FillShader` reports whether it drew instead of drawing a fallback.** Reason: what stands in for a shader is the scene's own choice (a `ShaderCanvas` draws its `Background`), as `ParticleScene` chooses for blending. The kind is checked before the backend, so a wrong program fails on every head alike. Rejected: falling back to a plain fill of some color, which the scene would have to name anyway.
- **Two shapes, not a general batch.** `FillDots` draws circles and `StrokeLines` polylines, and nothing else. Reason: dots and tapering lines cover globes, graphs, trails and star fields, and a span of either maps to one lease. Rejected: public vertices or a mesh, which hands triangulation and antialiasing to the app; exposing the render seam's rounded fill, whose transform per item is more than a dot needs.
- **A line carries width and opacity per point.** All lines share one span of points, and a `SceneLine` names its range and its color. Reason: a trail is the common case, and faking one with segments of constant width shows its joints. Rejected: a gradient brush per line, which needs a shader each and runs straight across a line that bends.
- **A line's range is checked before anything is drawn.** Reason: a wrong range fails the same way on every head, instead of after some of the lines on one and none on another. Rejected: clipping the range, which hides the mistake.
- **`FillDots` and `StrokeLines` fall back instead of returning false.** Reason: `FillShader` returns false because what stands in for a shader is the scene's choice, while a dot and a line have an obvious plain form. A scene that wants another look without blending reads `SupportsBlending`, which every scene has for that, not only a `ParticleScene`; why it starts true is in BRIDGE-PARTICLES Decisions. Rejected: a result to check on every call.
- **After attach a scene belongs to the render thread.** The UI thread reaches it only through `Post` and `Invoke`, the scene reaches back with `PostToUI`, callbacks must not touch controls, and `Then()` on a scene timer completes on the thread pool; a scene built on the UI thread (in XAML) is handed over untouched at attach. Reason: the render thread has no synchronization context, and handing over at attach is safe because the composition batch queue publishes the object.
- **The scene engine's defaults are snapshotted on the UI thread at attach.** `Presto.Engine.OwnDefaults with { }` is taken in the canvas and sent with the attach message. Reason: it satisfies "taken when the scene attaches" literally, never reads `Presto.Engine.Defaults` from the render thread, and cannot capture an active `Scope`'s temporary defaults. Rejected: locking around `Presto.Defaults`, which breaks the lock-free design.
- **Browser's blocked-UI-thread limitation is documented, not worked around.** See BRIDGE-THREAD.
- **Hidden pauses the engine.** See CORE-ENGINE.
- **Only a replaced scene's queued messages are dropped.** The queue of a canvas outside the visual tree is cleared when `Scene` changes from one scene to another, not when it is first set. Reason: the queue exists so a canvas can be configured before it is shown, and a `Post` written ahead of the `Scene` assignment is still meant for that scene; clearing on the first assignment silently dropped it (the gallery's particle count cap on Browser).
- **A scene has one canvas at a time.** A canvas claims its scene on the UI thread when it attaches it and gives it up on detach, and a second attached canvas taking the scene throws; on detach the handler lets go of the scene, so `Now`, `Size` and `Invalidate` throw as they do before the first attach. Reason: the scene holds a single handler, so a second attach overwrote the one the first canvas's callbacks read, and a stray callback after detach read a dead handler instead of failing. Rejected: rendering one scene on two canvases, which would need one engine per canvas and so per-canvas scene state.
- **Claim the new scene before detaching the old one, and let an attach detach the scene's former handler.** The canvas tracks the scene it holds rather than reading `Scene`, and a handler attaching a scene another handler still holds runs that handler's detach first, on the render thread both share. Reason: a rejected swap leaves the previous scene intact; the styled property has already changed when the swap is rejected, so only the tracked scene says what to release. Detaching the former handler from the attach gives a transferred scene the same order whichever message arrives first: its old scope reverts, so cleanups run and `Presto.Delay` and `ThenOrCancel` waits on the old engine are canceled instead of hanging, before the new engine writes anything. Rejected: having the late detach skip the revert, which left the old scope's cleanups unrun and its waits pending forever; reverting late, which writes the old tweens' start values over what the new engine is animating; blocking the UI thread until the render thread has processed the detach (deadlock and stall risk); writing the previous scene back into `Scene` after a rejected swap, which re-enters the change handler.
- **`SceneText.Dispose()` makes subsequent `Draw` a no-op.** `Dispose` and `Draw` take the same lock, held across the whole draw, and disposing clears each cached glyph-run slot. Reason: a `SceneText` is disposed on the UI thread, or from a scene's cleanup hook, while the render thread may be drawing it, so drawing nothing afterwards avoids crashing the render thread while still freeing native glyph runs; the lock is uncontended outside that race and allocates nothing. Rejected: throwing `ObjectDisposedException` on the render thread; swapping each slot with `Interlocked` while `Draw` reads it into a local, which still let a run be disposed between that read and the draw.
- **The hosts report themselves; the panel does not search the visual tree.** `CompositorCanvas` and `LottieView` (LOTTIE-PLAYBACK-105) add themselves to an internal list of weak references in the bridge when they attach, or when playback starts, and leave it when that ends. Reason: the DevTools panel refreshes every frame, and walking a large tree that often would disturb what it measures; DevTools also need not refer to the Lottie package.

## Non-goals

- Path or geometry drawing in the bridge beyond `StrokeLines`: `ImmediateDrawingContext` has none, and the render seam is internal (a scene may lease Skia itself).
- A design-mode or previewer placeholder for the canvas.
- Text beyond printable ASCII, kerning or shaping in `SceneText`.

## Open items

None.
