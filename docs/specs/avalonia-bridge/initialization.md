---
id: BRIDGE-INIT
title: Bridge initialization, frame source and hidden signal
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto.Avalonia/AvaloniaFrameSource.cs
  - MonacoLabs.Presto.Avalonia/AppBuilderExtensions.cs
  - MonacoLabs.Presto.Avalonia/PrestoAvalonia.cs
  - MonacoLabs.Presto.Avalonia/PrestoOptions.cs
  - MonacoLabs.Presto.Avalonia/Platform/ActivationHook.cs
  - MonacoLabs.Presto.Avalonia/Platform/AngleShaderCache.cs
  - MonacoLabs.Presto.Avalonia/Platform/FramePacer.cs
  - MonacoLabs.Presto.Avalonia/Platform/HiddenSignal.cs
  - MonacoLabs.Presto.Avalonia/Platform/IToolWindow.cs
  - MonacoLabs.Presto.Avalonia/Platform/InertiaWake.cs
  - MonacoLabs.Presto.Avalonia/Platform/RenderWarmUp.cs
  - MonacoLabs.Presto.Avalonia/Platform/ShaderCacheFiles.cs
types:
  - AppBuilderExtensions
  - AvaloniaFrameSource
  - PrestoOptions
tests:
  - AvaloniaFrameSourceTests
  - FramePacerTests
  - PrestoAvaloniaTests
  - LifetimeHiddenTests
  - LifetimeSpikeTests
  - InertiaWakeTests
  - AnimationBuilderBridgeTests
  - CodecTests
  - FollowTests
  - SelectionIndicatorTests
  - RippleTests
  - WhenDetachedTests
  - ShaderProgramTests
  - ShaderCacheTests
upstream:
  - src/engine/engine.js
  - tests/suites/engine.test.js
depends:
  - CORE-ENGINE
  - CORE-PRESTO
  - BRIDGE-TARGETS
  - BRIDGE-CODECS
  - BRIDGE-HELPERS
  - BRIDGE-THREAD
  - BRIDGE-SHADERS
  - BRIDGE-BACKENDS
---

# Bridge initialization, frame source and hidden signal

## Purpose

Installs the bridge into the core's statics: points `Presto.Engine` at an `AvaloniaFrameSource`, registers the Avalonia target adapter (BRIDGE-TARGETS) and value codecs (BRIDGE-CODECS), sets `Engine.Hidden` while the app cannot be seen, and hooks the detach tracker (BRIDGE-HELPERS). `UsePresto(configure)` can also name first-use work (`PrestoOptions`) to pay when the first window or view loads: the compositor warm-up (BRIDGE-THREAD), and one unseen frame through the built-in filters and named shader programs. It can also name a folder that keeps the shaders ANGLE compiles for later launches (experimental). The frame source is the bridge's `requestAnimationFrame`: it pumps the engine (CORE-ENGINE) from `TopLevel.RequestAnimationFrame`, or from a render-priority `DispatcherTimer` while no `TopLevel` can be found. On Android, while a touch scroll coasts, the bridge also runs the dispatcher's `Input`-priority jobs itself, working around an Avalonia dispatcher stall. Also specifies `PrestoAvalonia.EnsureInitialized`.

## Requirements

### EnsureInitialized

- **BRIDGE-INIT-001** — The first time `PrestoAvalonia.EnsureInitialized` is called, it shall set `Presto.Engine.FrameSource` to a new `AvaloniaFrameSource`, replacing whatever source the engine had.
  - Tests: `PrestoAvaloniaTests.EnsureInitializedInstallsOneAvaloniaFrameSource`
- **BRIDGE-INIT-002** — When `EnsureInitialized` has already run, a later call shall do nothing, leaving the installed frame source, adapters, codecs and hooks as they are.
  - Tests: `PrestoAvaloniaTests.EnsureInitializedInstallsOneAvaloniaFrameSource`
- **BRIDGE-INIT-003** — The first call shall append the `AvaloniaObjectTargetAdapter` to `Presto.Adapters`.
  - Tests: `AnimationBuilderBridgeTests.AnimatingAControlWithACoreOnlyBuilderInstallsTheBridge`
- **BRIDGE-INIT-004** — The first call shall register codecs in `Presto.Codecs` for `Color`, `IBrush`, `BoxShadows`, `Geometry`, `Thickness`, `CornerRadius`, `Point`, `Size`, `Rect`, `Vector`, `RelativePoint` and `GridLength`, overwriting any codec registered earlier for those types.
  - Tests: `CodecTests.GeometryStructsInterpolateEveryChannel`, `CodecTests.ColorTweensFromAHexStringAndFromATypedColor`
- **BRIDGE-INIT-005** — The first call shall install the hidden signal (BRIDGE-INIT-020 to BRIDGE-INIT-027).
  - Tests: `LifetimeHiddenTests.MinimizingTheOnlyWindowPausesAndRestoringResumesAtTheSameProgress`
- **BRIDGE-INIT-006** — The first call shall set the engine's internal timer-created and timer-revived hooks (CORE-TIMER-082) to the detach tracker, replacing any set before, so `WhenDetached` applies to animations created or revived afterwards (BRIDGE-HELPERS).
  - Tests: `WhenDetachedTests.ADetachedLoopPausesAndTheEngineIdles`, `WhenDetachedTests.ACompletedAnimationRestartedPausesAtTheNextDetach`
- **BRIDGE-INIT-007** — The bridge shall call `EnsureInitialized` itself from the `AvaloniaAnimationParams` and `AvaloniaAnimatableParams` constructors, every `AnimateExtensions` entry point, every `PropertyBuilderExtensions` method, the `PrestoAvalonia` factories, `PrestoAvalonia.GetAnimations`, the `Follow` / `FollowExtension` entry points (`Follow.Bind`, `Follow.*` attached shorthands, `FollowExtension.ProvideValue`, and `Follower`), and attaching a `Selection` indicator or enabling `Ripple` outside design mode, so no explicit setup is needed.
  - Tests: `AnimationBuilderBridgeTests.AnimatingAControlWithACoreOnlyBuilderInstallsTheBridge`, `PrestoAvaloniaTests.GetAnimationsInstallsTheBridge`, `FollowTests.FollowBindInitializesBridgeBeforeUsePresto`, `SelectionIndicatorTests.SelectionInitializesBridgeOnFirstUse`, `RippleTests.RippleInitializesBridgeOnFirstUse`
- **BRIDGE-INIT-008** (inherited) — `EnsureInitialized` shall configure only `Presto.Engine`; an `Engine` constructed by the application keeps the frame source it was given.
  - Tests: `PrestoAvaloniaTests.EnsureInitializedLeavesAnApplicationsOwnEngineOnItsFrameSource`
- **BRIDGE-INIT-009** — `UsePresto` shall register an `AfterSetup` callback that calls `EnsureInitialized`, and return the same `AppBuilder` for chaining.
  - Tests: manual — the Desktop, Browser and Android sample heads call it; check that a page animates on first show.

### Warm-up

- **BRIDGE-INIT-039** — `UsePresto(configure)` shall register an `AfterSetup` callback that calls `EnsureInitialized`, then `configure` with a new `PrestoOptions`, then arms the warm-ups it named, and return the same `AppBuilder`.
  - Tests: manual — headless tests cannot run `AfterSetup`; the arming it ends with is tested through `RenderWarmUp.Arm` (BRIDGE-INIT-040 to BRIDGE-INIT-042).
- **BRIDGE-INIT-040** — When the first `TopLevel` after the arming raises `Loaded` (a window on a classic desktop lifetime, the view's top level on a single-view one), the bridge shall run there, once, each warm-up the options named: `WarmUpCompositor()` as `PrestoAvalonia.WarmUpCompositor` on that `TopLevel`, and `WarmUpFilters()` and `WarmUpShaders(...)` through one warm-up visual (BRIDGE-INIT-042). A `TopLevel` loaded later shall run nothing.
  - Tests: `PrestoAvaloniaTests.ArmedWarmUpsRunOnceWhenTheFirstTopLevelLoads`
- **BRIDGE-INIT-041** — When the options name nothing, `UsePresto(configure)` shall do what `UsePresto()` does: it arms nothing, and no `TopLevel` gets a warm-up visual.
  - Tests: `PrestoAvaloniaTests.OptionsNamingNothingRunNothingAndAddNoVisual`
- **BRIDGE-INIT-042** — The warm-up visual shall be a 1×1 composition custom visual set as the `TopLevel`'s element child visual. In the first frame that renders it, it shall draw, through the backend's warm-up (BRIDGE-BACKENDS-028) and never into the window: one layer through each named color filter or shader program that `ShaderSupport.CanDraw` is true for, as a `Program` element, and one through each built-in filter element when filters are named. Programs it is false for shall be skipped, and blenders, since no host draws one yet. It shall be removed once the batch that added it has rendered. With nothing left to draw no visual shall be added.
  - Tests: `PrestoAvaloniaTests.TheWarmUpVisualDrawsInOneRenderedFrameAndIsGoneAfter`, `ShaderProgramTests.AWarmedProgramIsDrawnUnseenInTheFirstWindowsRenderPass`

### Shader cache

- **BRIDGE-INIT-043** — When the options name a folder with `CacheShaders` and Avalonia draws through ANGLE, `UsePresto(configure)` shall register a cache in that folder with the EGL display of the GPU context Avalonia has, and with that of each context that replaces it after a device loss, so ANGLE loads a program compiled in an earlier launch instead of compiling it. With another renderer, or on another platform, it shall do nothing.
  - Tests: `ShaderCacheTests.AttachingToACompositorThatDoesNotDrawThroughAngleDoesNothing`
- **BRIDGE-INIT-044** — The cache shall keep one file per program, holding ANGLE's value and its checksum, and shall load the folder into memory off the UI and render threads when it is registered. A lookup shall answer from memory, and from the file only while the folder is loading.
  - Tests: `ShaderCacheTests.AShaderIsReadBackByTheNextLaunch`, `ShaderCacheTests.OnceLoadedAShaderIsReadFromMemory`, `ShaderCacheTests.AShaderIsReadBackBeforeItIsWritten`
- **BRIDGE-INIT-045** — A new value shall be written on the thread pool to a file of its own and moved over the old one, so no process reads half a file.
  - Tests: `ShaderCacheTests.AShaderWrittenAgainReplacesTheOldOne`
- **BRIDGE-INIT-046** — A file that is damaged or cannot be read shall count as absent, and one that cannot be written shall be dropped, without an exception.
  - Tests: `ShaderCacheTests.ACutShortFileIsAMiss`, `ShaderCacheTests.AChangedFileIsAMiss`, `ShaderCacheTests.AFolderThatCannotBeMadeCachesNothingAndDoesNotThrow`
- **BRIDGE-INIT-047** — When the cache's files take more than 8 MB as it loads, it shall delete the oldest written ones over that, and never a file that is not its own.
  - Tests: `ShaderCacheTests.ALaunchDeletesTheOldestShadersOverTheLimitAndNoOtherFile`
- **BRIDGE-INIT-048** — `CacheShaders` shall throw `ArgumentException` for an empty folder name, and shall name no warm-up (BRIDGE-INIT-041).
  - Tests: `ShaderCacheTests.CacheShadersNeedsAFolderAndAddsNoWarmUp`

### Frame source

- **BRIDGE-INIT-010** — `Now` shall return the later of the milliseconds elapsed since the source was constructed, read from its `TimeProvider` (the system clock by default), and the last frame time, so it is valid outside a frame callback; while a frame callback runs, it shall return that frame's time.
  - Tests: `AvaloniaFrameSourceTests.NowFollowsTheTimeProvider`, `AvaloniaFrameSourceTests.NowInsideATopLevelFrameIsThePacedFrameTime`
- **BRIDGE-INIT-011** (inherited) — When `Start` is called while already started, the source shall ignore the call and keep the first callback.
  - Tests: `AvaloniaFrameSourceTests.StartingWhileStartedKeepsTheFirstCallback`
- **BRIDGE-INIT-012** — When the source needs a frame, it shall skip closed or detached top levels and take a live `TopLevel` from the application lifetime: on a classic desktop lifetime, `MainWindow` when open and not minimized, else the first open non-minimized window in `Windows`, else any open window in `Windows`; on a single-view lifetime, the live top level of `MainView`.
  - Tests: `AvaloniaFrameSourceTests.MultiWindowDesktopPrefersAnOpenNonMinimizedWindow`
- **BRIDGE-INIT-013** — When the lifetime yields no live `TopLevel` (no lifetime, an activity lifetime, no open window yet), the source shall use the live `TopLevel` of the last `Visual` the target adapter resolved a property on, and when that visual has no live `TopLevel` (detached or in a closed top level), the last live `TopLevel` it found that way, forgetting a remembered `TopLevel` once it is closed or detached; it holds both weakly.
  - Tests: `AvaloniaFrameSourceTests.FramesComeFromTheTopLevelOfAnAnimatedControl`, `AvaloniaFrameSourceTests.ADetachedAnimatedVisualKeepsThePumpOnTheLastTopLevel`, `AvaloniaFrameSourceTests.ClosingTheRequestedTopLevelReArmsThePumpOnAnotherWindowOrFallback`
- **BRIDGE-INIT-014** — While started with a `TopLevel`, the source shall call `RequestAnimationFrame` once, invoke the callback when it fires, and request the next frame after the callback returns, re-resolving the `TopLevel` each time; if the `TopLevel` holding an outstanding frame request closes or detaches before delivering it, the source shall clear and invalidate the pending request, forget that `TopLevel` if remembered, and immediately re-arm on another live `TopLevel` or fall back to the timer without delivering duplicate frames.
  - Tests: `AvaloniaFrameSourceTests.FramesComeFromTheTopLevelOfAnAnimatedControl`, `AvaloniaFrameSourceTests.ClosingTheRequestedTopLevelReArmsThePumpOnAnotherWindowOrFallback`
- **BRIDGE-INIT-015** (inherited) — When `Start` follows a `Stop` while a frame request is still outstanding, the source shall reuse that request instead of adding a second, so each frame invokes the callback at most once.
  - Tests: `AvaloniaFrameSourceTests.RestartingReusesTheFrameAlreadyRequested`
- **BRIDGE-INIT-016** — While no `TopLevel` can be found, the source shall pump from a `DispatcherTimer` on `Dispatcher.UIThread` at `DispatcherPriority.Render` with a 1000/60 ms interval.
  - Tests: `AvaloniaFrameSourceTests.StartFallsBackToADispatcherTimerWhenNoTopLevelExists`
- **BRIDGE-INIT-017** — When a `TopLevel` can be found after a fallback frame, the source shall stop the timer and continue from `RequestAnimationFrame`.
  - Tests: `AvaloniaFrameSourceTests.TheFallbackTimerHandsThePumpOverOnceAnAnimatedVisualHasATopLevel`
- **BRIDGE-INIT-018** — After `Stop`, including a `Stop` from inside the callback, the source shall invoke the callback no more and shall stop the fallback timer.
  - Tests: `AvaloniaFrameSourceTests.FramesComeFromTheTopLevelOfAnAnimatedControl`, `AvaloniaFrameSourceTests.StartFallsBackToADispatcherTimerWhenNoTopLevelExists`
- **BRIDGE-INIT-019** (inherited) — When the frame callback throws, the exception shall propagate to the dispatcher, and unless the source was stopped it shall re-arm the pump from a `Render`-priority dispatcher post, on either delivery path.
  - Tests: `AvaloniaFrameSourceTests.AThrowingFrameCallbackDoesNotRetireTheTopLevelPump`, `AvaloniaFrameSourceTests.AThrowingFrameCallbackDoesNotRetireTheFallbackTimer`
- **BRIDGE-INIT-032** — While `Paced` is set and a `TopLevel` delivers frames, once the refresh interval is settled, each frame's time shall be the previous frame time plus the time elapsed since it in refresh intervals, rounded to the nearest whole number and at least one, kept no earlier than the wall clock at the callback, no more than one interval after it, and never below the previous frame time.
  - Tests: `FramePacerTests.AJitteredCadenceSettlesToEvenDeltasOfItsMean`, `FramePacerTests.ASkippedCallbackAdvancesTwoIntervals`, `FramePacerTests.AFasterCadenceNeverLeadsTheWallClockByMoreThanAnInterval`, `FramePacerTests.FrameTimesNeverPrecedeTheWallClockOrDecrease`
- **BRIDGE-INIT-033** — The refresh interval shall be the weighted mean of the last 32 recorded callback intervals, the m-th oldest of c weighing m(c + 1 − m), and shall be settled once 8 intervals are recorded; until then each frame's time shall be the later of the wall clock and the previous frame time.
  - Tests: `FramePacerTests.AJitteredCadenceSettlesToEvenDeltasOfItsMean`, `FramePacerTests.FrameTimesNeverPrecedeTheWallClockOrDecrease`
- **BRIDGE-INIT-034** — Once the interval is settled, a callback interval more than 1.5 times the estimate shall not be recorded, except the 8th such interval in a row, which shall clear the window and be recorded as its first.
  - Tests: `FramePacerTests.ASkippedCallbackAdvancesTwoIntervals`, `FramePacerTests.ASlowerSustainedCadenceIsAdoptedWithin32Frames`
- **BRIDGE-INIT-035** — On the first frame after `Start` (including a `Start` after `Stop`) or after `Paced` is set again, and on a callback more than 4 intervals after the previous frame time, the frame time shall be the later of the wall clock and the previous frame time; the interval spanning a restart shall not be recorded, and the estimate shall be kept.
  - Tests: `FramePacerTests.AGapRestartsAtTheWallClock`, `FramePacerTests.FrameTimesNeverPrecedeTheWallClockOrDecrease`, `AvaloniaFrameSourceTests.StartingAfterAStopRestartsTheGridAtTheWallClock`, `AvaloniaFrameSourceTests.SettingPacedAgainRestartsTheGridAtTheWallClock`
- **BRIDGE-INIT-036** — `Paced` shall default to true; while it is false, each `TopLevel` frame's time shall be the later of the wall clock at the callback and the previous frame time.
  - Tests: `AvaloniaFrameSourceTests.NowInsideATopLevelFrameIsThePacedFrameTime`, `AvaloniaFrameSourceTests.UnpacedFramesReportTheWallClock`
- **BRIDGE-INIT-037** — Frames from the fallback timer shall not be paced, whatever `Paced` says: each frame's time shall be the later of the wall clock at the callback and the previous frame time.
  - Tests: `AvaloniaFrameSourceTests.TheFallbackTimerReportsTheWallClock`
- **BRIDGE-INIT-038** — `FramePacer` shall ignore non-positive, sub-millisecond burst (below 0.5 ms), and non-finite callback intervals and shall never emit `NaN`, emit non-finite values, or throw when consecutive wall-clock reads do not increase or are non-finite.
  - Tests: `FramePacerTests.ZeroAndNegativeIntervalsDoNotPoisonFrameTimeOrThrow`

### Hidden signal

- **BRIDGE-INIT-020** — While the classic desktop lifetime has at least one window and every one of them is `Minimized` or not visible (`Window.Hide`), the bridge shall hold `Presto.Engine.Hidden` true; an `IToolWindow`, such as the DevTools window, does not count.
  - Tests: `LifetimeHiddenTests.MinimizingTheOnlyWindowPausesAndRestoringResumesAtTheSameProgress`, `LifetimeHiddenTests.OneOfTwoWindowsMinimizedKeepsTicking`, `LifetimeHiddenTests.AHiddenMainWindowBesideAShownOneKeepsTicking`, `LifetimeHiddenTests.OneWindowHiddenAndTheOtherMinimizedPauses`, `LifetimeHiddenTests.AToolWindowLeftOpenDoesNotKeepTheEngineTicking`
- **BRIDGE-INIT-021** — The bridge shall re-evaluate the minimized or hidden state on every `Window.WindowState` and `Window.IsVisible` change and, in a dispatcher post, on every window opened or closed.
  - Tests: `LifetimeHiddenTests.MinimizingTheOnlyWindowPausesAndRestoringResumesAtTheSameProgress`, `LifetimeHiddenTests.HidingTheOnlyWindowPausesAndShowingResumesAtTheSameProgress`
- **BRIDGE-INIT-022** (inherited) — With no desktop lifetime, or one with no windows, the bridge shall treat the app as neither minimized nor hidden.
  - Tests: `LifetimeHiddenTests.NoLifetimeOrOneWithNoWindowsIsNotMinimized`
- **BRIDGE-INIT-023** — When the application's `IActivatableLifetime` raises a `Background` deactivation, the bridge shall treat the app as backgrounded until a `Background` activation.
  - Tests: `LifetimeHiddenTests.BackgroundingPausesAndForegroundingResumesAtTheSameProgress`
- **BRIDGE-INIT-024** — The bridge shall ignore activations and deactivations of any kind other than `Background` (`File`, `OpenUri`).
  - Tests: `LifetimeHiddenTests.FileAndOpenUriActivationsChangeNothing`
- **BRIDGE-INIT-025** — `Hidden` shall be true while the app is minimized or hidden, or backgrounded, and false only once both have cleared.
  - Tests: `LifetimeHiddenTests.MinimizedAndBackgroundedStaysHiddenUntilBothClear`
- **BRIDGE-INIT-026** — The bridge shall write `Presto.Engine.Hidden` only when the combined state changes, so a `Background` activation while nothing is hidden changes nothing.
  - Tests: `LifetimeHiddenTests.AnInitialBackgroundActivationWithNothingHiddenChangesNothing`
- **BRIDGE-INIT-027** — The bridge shall read the minimized or hidden state once when the signal is installed, and look up the application's `IActivatableLifetime` then and again on every `EnsureInitialized` call, frame-source `Start` and reduced-motion read or refresh (BRIDGE-REDUCED-008) until it finds one, and subscribe to that one once.
  - Tests: `LifetimeHiddenTests.ALifetimeFoundAfterInstallIsHookedOnceFromTheNextEntryPoint`
- **BRIDGE-INIT-028** — What `Hidden` does to timers (pause, resume without a jump, no effect without `PauseOnHidden`) shall be the core engine's behavior (CORE-ENGINE).
  - Tests: `LifetimeHiddenTests.WithoutPauseOnHiddenAMinimizedWindowKeepsTicking`, `LifetimeHiddenTests.AThenStartedBeforeHidingCompletesAfterShowing`
- **BRIDGE-INIT-029** — When the hidden state changes, an attached `CompositorCanvas` shall forward it to its scene's engine (BRIDGE-SCENES).
  - Tests: `LifetimeHiddenTests.ASceneEnginePausesWhileHiddenAndResumesWhereItWas`, `LifetimeHiddenTests.ACanvasDetachedWhileHiddenIsCollectable`

### Inertia wake

- **BRIDGE-INIT-030** — On Android, from a `ScrollGestureInertiaStarting` event until every gesture that started coasting has raised `ScrollGestureEnded` with its id, the bridge shall run a `DispatcherPriority.Default` `DispatcherTimer` every 16 ms that runs the dispatcher's jobs of `Input` priority and above (`Dispatcher.RunJobs(DispatcherPriority.Input)`).
  - Tests: `InertiaWakeTests.ACoastingScrollWakesTheUIThreadUntilItsGestureEnds`, `InertiaWakeTests.OverlappingGesturesWakeUntilTheLastEnds`, `InertiaWakeTests.TheBridgeInstallsTheWakeOnAndroidOnly`
- **BRIDGE-INIT-031** — On Android, ten seconds after the last inertia start, the bridge shall stop the timer and forget the coasting gestures, even if no ended event arrived.
  - Tests: manual — ten seconds of real time; the cap only guards a gesture Avalonia never ends.

## Invariants

- At most one frame request is outstanding per source, and at most one of the two delivery paths (request or timer) is live.
- `Now` is monotonic and independent of whether frames are being delivered.
- Frame times never decrease and never precede the wall clock at their callback.
- After `EnsureInitialized`, `Presto.Engine.Hidden` equals "minimized or hidden, or backgrounded" as last observed.

## Edge cases

- A core call given a control and a plain `AnimationParams` does not install the bridge. Before it is installed, a shorthand such as `X` throws (CORE-TARGETS-021), and a CLR property such as `Opacity` is animated through reflection, so it writes local values, which hide a style's even after `Revert`.
- Android's activity lifetime publishes no view, so the timer pumps until the first visual is animated (BRIDGE-INIT-013).
- When the first `TopLevel` already has an element child visual of the app's, the filter and shader warm-ups are skipped; the compositor warm-up still runs.
- On a context without a Skia lease the warm-up visual draws nothing, and is still removed after its frame.
- A launch after the first can still compile a few programs: a program differs by how it is drawn (opacity, a rounded clip, an antialiased edge), and the freezes of a cold launch skip some of those states.
- When Avalonia's internals that lead to the GPU context have changed, the cache is off and nothing else is affected.
- A minimized Win32 window keeps delivering animation frames (`LifetimeSpikeTests.AMinimizedHeadlessWindowStillDeliversAnimationFrames` shows the headless equivalent); stopping them is the core's job once `Hidden` is set.
- A hidden window can hold the frame request, which is delivered all the same: requests queue on the global `MediaContext`, not on the window.
- A closing window stops being visible while the lifetime still lists it, so closing the last shown window holds `Hidden` true until the re-evaluation posted for the close.
- The `TimeSpan` passed by `RequestAnimationFrame` is ignored; frame time is the paced or wall-clock time described above. That `TimeSpan` was measured to equal the dispatch time, not the refresh, so it carries the same jitter.
- A frame source constructed by the app pumps from the same last-animated visual and last top level as the installed one, since both are static.

## Threading and lifetime

- UI thread only: the pump, the timer and the hidden-signal handlers run on `Dispatcher.UIThread`, and the source has no locks.
- The last animated visual and the last top level are held through `WeakReference`s, so the source never keeps a control or window alive.
- The hidden signal's class handlers are static and live for the process. The warm-up's `Loaded` class handler is disposed when it runs.
- ANGLE calls the cache on the render thread, under a lock of its own; the cache's files are read and written on the thread pool. A program compiled just before the process ends may not be saved.
- The warm-up visual draws on the render thread, from chains built on the UI thread; it is removed on the UI thread.

## Reduced motion

- Not affected: initialization does not read or set reduced motion (see BRIDGE-REDUCED for following the OS setting).

## Allocation

- The frame-request, close, and detach delegates are cached at construction, and the frame-request delegate is replaced only when an armed `TopLevel` closes or detaches mid-request; a steady-state frame allocates nothing in the source. The fallback timer and its handler are allocated once per fallback period. The pacer's interval window is a fixed array allocated once per source, and pacing a frame allocates nothing (`BridgeAllocationTests.PacingAFrameAllocatesNothing`).

## Provenance

- Upstream ticks from `requestAnimationFrame` in a browser and `setImmediate` elsewhere; here `TopLevel.RequestAnimationFrame` with a `DispatcherTimer` fallback, since `RequestAnimationFrame` is the host's equivalent and needs a `TopLevel` that may not exist yet.
- Upstream's `visibilitychange` listener becomes the hidden signal, driven by minimized or hidden windows and `Background` activations, because a desktop minimize is visible only through `WindowState`, a hide only through `IsVisible`, and mobile or Browser backgrounding only through `ActivationKind.Background` (see CORE-ENGINE for what `Hidden` does).

## Decisions

- **The frame source is `RequestAnimationFrame`, with a timer fallback.** `AvaloniaFrameSource` re-requests `TopLevel.RequestAnimationFrame` each frame while the engine has children, from any live `TopLevel`, and pumps from a render-priority `DispatcherTimer` while none exists; it is installed on first use, or by `UsePresto()`. Reason: `RequestAnimationFrame` ticks in step with the host's rendering, once per drawn frame, the timer covers the time before a `TopLevel` exists, and any `TopLevel` works because the request is a one-shot on the global `MediaContext`. Frame time on the `RequestAnimationFrame` path is paced to the refresh interval (below), because the callbacks themselves are dispatched unevenly (3.7, 5.8 and 6.6 ms apart in a cycle on a 180 Hz monitor); render-thread animation (`AnimateOnCompositor`, layout transitions, `CompositorCanvas`) runs on the compositor clock and is unaffected.
- **Without a lifetime `TopLevel`, the pump takes one from an animated visual.** On Android (and wherever the lifetime yields none) the frame source resolves its `TopLevel` from a visual the bridge animates, the last one a property was resolved on; the timer pumps until then. The handover is tested through a seeded visual. Once found, that `TopLevel` is kept for when the last animated visual is detached. Reason: `IActivityApplicationLifetime` publishes only a `MainViewFactory` (`MainView` stays null) and `ISingleTopLevelApplicationLifetime` is `[PrivateApi]`; lifetime interfaces are `[NotClientImplementable]`, so a test cannot fake one. The kept `TopLevel` is needed because an animated visual is often detached (a measuring `TextBlock`, a page navigated away from), and on Android the 60 Hz render-priority fallback timer keeps the main looper from going idle, which is the only time Avalonia runs `Input`-priority jobs: touch scroll inertia stalled until it was kept.
- **The bridge runs `Input`-priority jobs while a touch scroll coasts.** `InertiaWake` runs `Dispatcher.RunJobs(DispatcherPriority.Input)` from a 16 ms `Default`-priority `DispatcherTimer` between a scroll gesture's inertia start and its end. Reason: in Avalonia 12.1 each inertia step is an `Input`-priority job, and the Android dispatcher runs those only while `MessageQueue.IsIdle` holds; on the Android 16 test device that is false from the UI thread whenever any message is queued, even a timer due later, so a fling stalled (11 of 18 adb flings on Activity feed) while any `DispatcherTimer` was armed, and renders fell to `Input` priority after Avalonia's one-second starvation guard. A `Default` timer runs above that check. It lives in the bridge because every Android app on Presto hits it, and it only runs while a gesture coasts. Other platforms do not have the stall and do not install it; `EnsureInitialized` checks the platform where it installs the class, so the class stays testable on Windows. Rejected: re-requesting animation frames (renders starve with the inertia step) and waking the looper from another thread (the woken dispatcher still skips `Input` jobs). Remove once Avalonia checks pending input reliably.
- **The bridge is not installed by a module initializer.** It is installed by `UsePresto()` or on first use (BRIDGE-INIT-007). Reason: an app that only calls the core may not have loaded the bridge's assembly, so the initializer would not run in the case that needs it; where it did run, it would touch the dispatcher before `AppBuilder` has chosen a platform. Rejected: having the core look for the bridge by name, which breaks "Core knows nothing about Avalonia" and is a trimming hazard.
- **The registries stay unsynchronized.** `Presto.Adapters` and `Presto.Codecs` are populated before any animation starts (CORE-TARGETS), without locks. Every library path that reads them off the UI thread goes through a `CompositorCanvas`, whose constructor installs the bridge on the UI thread, and a scene reaches the render thread as a message sent after that. Reason: a lock or a concurrent dictionary would sit on the path that resolves every tween, to protect against a write the contract already rules out. Rejected: `ConcurrentDictionary`; a copy-on-write list.
- **The activation lifetime is looked up again from the entry points until found.** One hook, shared by the hidden signal and the reduced-motion refresh, retries the `IActivatableLifetime` lookup from `EnsureInitialized`, the frame source's `Start` and each reduced-motion read or refresh, and stops once it has subscribed. Reason: `Application.Current` is bound later by `AppBuilder`, so bridge use from a static initializer, `Program.Main` or the `App` constructor found no lifetime and never heard `Background` (de)activations; the retry costs a null check and one feature lookup. Rejected: a dispatcher post at install, which would race headless and static use, where no dispatcher turn may follow before the app is bound.
- **Pacing lives in `AvaloniaFrameSource`, not the engine.** Reason: the jitter comes from the host's dispatch; the core frame sources deliver exact times, and the ported timing tests drive the engine through `ManualFrameSource`, so the timing model is untouched. `Now` is pinned to the frame time while the callback runs, so the engine's tick and anything created inside the frame see one time even as the wall clock advances. Rejected: smoothing in `Engine.Update` (changes every frame source and the ported timing path); the `RequestAnimationFrame` `TimeSpan` (measured: it is the dispatch time); the compositor clock (render thread only).
- **Pacing can be turned off.** `AvaloniaFrameSource.Paced` is true by default; the fallback timer is never paced, since it follows no display. Reason: a visual A/B comparison needs the raw dispatch time, and an app that measures its own frame timing can opt out. Rejected: an environment variable (not discoverable, untestable).
- **Frame time sits on a grid of the refresh interval and never lags the wall clock.** Each frame takes `previous + n × interval`, where `n` is the elapsed time in intervals rounded to the nearest whole number and at least 1, kept at or after the callback's wall clock and at most one interval ahead of it. Reason: once the grid's phase settles at the latest callback arrival, deltas are exact multiples of the interval. The lower bound keeps frame time at or after the dispatch, so `Now` can be `max(wall, last frame time)` and stay monotonic. The upper bound stops an estimate that still trails a faster refresh rate (a window moved from a 60 Hz to a 180 Hz monitor) from running frame time ahead of the wall clock: with `n` at least 1, every frame would advance by the old, longer interval until the window caught up. Rejected: rounding to the nearest grid point (frame time could fall behind a `Now` read between frames, breaking monotonicity); a low-pass filter on deltas (still uneven and always lagging).
- **The interval is a weighted mean of the last 32 callback intervals, skipping outliers.** Of the c intervals recorded, the m-th oldest weighs m(c + 1 − m), which makes the estimate the least-squares slope of the callback times. Once 8 intervals have been seen, an interval more than 1.5 times the estimate (a dropped frame or a hitch) is left out; before that, frames are not paced and every interval counts. Reason: the jitter averages out over a few cycles, and a window of 32 adapts within a fraction of a second when a window moves to a monitor with another refresh rate. The weighting damps the bias of a window holding a partial jitter cycle: the weighted mean is within 0.005 ms of the measured 180 Hz rate once full. Rejected: a plain mean (over a partial jitter cycle it is biased by up to 0.04 ms, which the grid turns into per-frame errors of about 0.1 ms); the OS refresh rate (not exposed per monitor through Avalonia, and wrong under variable refresh); a median (needs a sort per frame).
- **A sustained slower cadence replaces the window.** When 8 intervals in a row are outliers, the window is cleared and refills from the 8th, so the pacer settles on the new rate 16 frames after it changes. Reason: a move from 180 Hz to 60 Hz makes every new interval 3 times the estimate, so the outlier rule alone would reject them forever; an isolated hitch or a few dropped frames never reach 8 in a row.
- **A gap restarts the grid.** When the pump restarts, or a callback arrives more than 4 intervals after the last frame, frame time is the wall clock, and the estimate is kept. Reason: real elapsed time must count, never be squeezed into one interval, and the refresh rate is unlikely to change over an idle pause.
- **Non-positive, sub-millisecond burst, and non-finite intervals are ignored by the pacer.** `FramePacer` ignores callback intervals that are non-finite or below 0.5 ms, returns the last finite frame time (or 0) without mutating state when a wall-clock read is non-finite, never moves its previous wall-clock sample backwards on a clock step-back, and falls back to `max(now, last)` whenever the interval estimate is not positive and finite. Reason: duplicate same-millisecond callbacks, clock jitter, or bogus timestamps otherwise drag the weighted interval estimate to zero or negative, causing division-by-zero `NaN`s or `ArgumentException` from `Math.Clamp` with `min > max`; a 0.5 ms floor (2000 Hz) sits well below 60–240+ Hz displays while blocking burst duplicates. Rejected: clamping recorded intervals to a minimum positive value (a burst of duplicates would still bias the refresh-rate estimate downwards).
- **The source skips dead top levels and recovers when an armed top level closes.** `AvaloniaFrameSource` checks `PlatformImpl is not null` and visual-tree attachment before selecting any `TopLevel`, prefers an open non-minimized window on desktop lifetimes (exercised in headless tests via an internal desktop-window seam), and tracks the `TopLevel` holding an outstanding `RequestAnimationFrame` via cached `Closed` and `DetachedFromVisualTree` handlers. When the armed `TopLevel` closes or detaches, the source invalidates the pending request generation (so any late callback still queued on the compositor is ignored instead of double-delivering frames), forgets that `TopLevel` if remembered, and immediately re-arms on another live `TopLevel` or the fallback timer. Reason: closing a window while a frame request is in flight otherwise drops the callback and leaves `_requested` permanently true, wedging the engine; selecting a closed or minimized main window when another open window exists similarly stalls or drops frames. Rejected: polling a watchdog timer alongside `RequestAnimationFrame` (allocates and wakes the UI thread even when healthy, and only recovers after a timeout rather than immediately).
- **Warm-up is an option of `UsePresto`, run on the first window's real render pass.** Reason: every app already calls `UsePresto`, and a program's GPU pipeline is built only by a draw in the window's own GPU context, so an offscreen render on the CPU raster warms nothing. Folding the compositor and filter warm-ups in gives one place to pay first-use costs behind a splash. Rejected: `ShaderProgram.WarmUp(TopLevel)` alone, which every app would have to time by hand; warming every program automatically, which pays for programs an app may never draw.
- **The first `TopLevel` is found by a `Loaded` class handler.** Reason: `Loaded` is raised by a window and by a single-view top level alike, once its composition visual exists, and the class handler is the one hook that needs no lifetime; the lifetime gives no view on Android (BRIDGE-INIT-013). Rejected: the lifetime's `MainWindow` or `MainView`, which is not set when `AfterSetup` runs and differs per lifetime.
- **The warm-up visual is opaque and draws into a scratch surface.** Reason: Avalonia skips a visual at opacity 0.003 or less before calling its handler, so a visual at opacity 0 never draws, and anything drawn into the window shows. The scratch surface is made on the window's GPU context during its render pass, where the filters' intermediate layers are drawn anyway. Rejected: a visual at opacity 0 (never drawn); drawing into the window and clearing it after, which leaves the GPU backend free to drop a draw the clear covers.
- **The warm-up visual is the `TopLevel`'s element child visual, and stands aside for the app's.** Reason: it is the only place a composition visual joins a control's subtree without Avalonia's renderer rebuilding the child list over it. An app's own child visual on its first window is rare, and replacing it, even for a frame, would lose it. Rejected: wrapping the app's visual in a container for the frame, which costs more code than the case is worth.
- **Compiled shaders are cached in ANGLE, through `EGL_ANDROID_blob_cache`.** Reason: the freezes when a shader page opens are ANGLE compiling each program Skia makes, from HLSL to D3D11 bytecode, and Skia's own cache option is not in SkiaSharp. Measured on one machine (Desktop, Release, Arc B580), worst gap between frames as each page opens, without the cache and on the third launch with it: Lantern lake 164 to 39 ms, Shaders 160 to 50, Shader lab 115 to 13, Foil cards 355 to 93. ANGLE's key holds its version, the GPU and the driver's version, so a changed driver misses instead of loading a wrong program. Rejected: warming more programs, which moves the wait to startup and misses the states a page draws in; shipping the bytecode with the app, since it differs per GPU and driver.
- **`CacheShaders` is experimental (`PRESTO001`), and takes the folder from the app.** Reason: it reaches the GPU context through Avalonia's internals, and Avalonia plans an option of its own (AvaloniaUI/Avalonia#21443), which would replace it. Only the app knows a folder that is its own and that its installer clears. Rejected: a default folder named after the process, which two apps can share.
- **The cache is held in memory.** Reason: read on the render thread, a file the last launch wrote took up to 12 ms (a virus scanner reads it first) and a missing one cost an exception. The folder of a run through the gallery's shader pages is under 1 MB. Rejected: reading each file when ANGLE asks.
- **Bridge builder extensions self-initialize.** See BRIDGE-HELPERS.
- **Hidden pauses the engine.** See CORE-ENGINE.
- **A hidden window counts as minimized.** `HiddenSignal` counts a window as shown only when it `IsVisible` and is not minimized. Reason: `Window.Hide` leaves the window in the lifetime's `Windows` with its `WindowState` unchanged, so an app in the tray kept a looping engine ticking; nobody can see either window, and the reason for pausing is the same. Rejected: teaching `AvaloniaFrameSource` to skip hidden windows, since a request made through one is delivered like any other, and the source is stopped while every window is hidden.
- **Wall-clock reads take a `TimeProvider`.** See CORE-ENGINE.

## Non-goals

- No per-window or per-`TopLevel` engines: one engine is pumped from any one live `TopLevel`.
- No configurable fallback rate.

## Open items

- `UsePresto` and `UsePresto(configure)` have no test (BRIDGE-INIT-009, BRIDGE-INIT-039, BRIDGE-INIT-043): headless tests cannot run `AfterSetup`. The warm-ups `UsePresto(configure)` arms are tested through `RenderWarmUp.Arm`.
- That ANGLE uses the cache (BRIDGE-INIT-043) is checked by hand, since the headless platform draws without ANGLE: start the gallery's Desktop head on Windows with `--page lantern-lake` a few times. `%LOCALAPPDATA%/PrestoGallery/ShaderCache` fills, and the page opens with a shorter freeze than with `--shader-cache off`.
- The single-view `ApplicationLifetime` branch of BRIDGE-INIT-012 and the open/close re-evaluation of the hidden signal are untested: the headless platform has no application lifetime (multi-window desktop selection in BRIDGE-INIT-012 is tested through an internal seam).