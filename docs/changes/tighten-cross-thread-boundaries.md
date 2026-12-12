# Tighten cross-thread boundaries and multi-engine safety

## Why

Presto's threading model is single-threaded per engine with no locks, but the Avalonia bridge runs **multiple engines concurrently**: `Presto.Engine` on the UI thread, and dedicated render-thread engines inside `CompositorSceneHandler` and `LottieVisualHandler`, plus `RippleHandler` running ease delegates on the render thread. A review of those boundaries found five real cross-thread hazards:
- `CompositorSceneHandler.OnRender` does not call `using (_engine.MakeCurrent())` (unlike `Attach`, `Dispatch`, and `OnAnimationFrameUpdate`), so any `OnRender` code touching `Engine.Current` or `Presto.*` silently hits UI-thread `Presto.Engine`.
- `CompositorSceneHandler.Attach` and `LottieVisualHandler.Play` construct `new Engine(this)` **on the render thread**, which reads mutable UI-thread `Presto.Defaults` (`Presto.Engine.Defaults` — temporarily swapped by `Scope.Execute` on the UI thread), racing with UI mutations and risking capturing a transient scope's defaults.
- `Ripple.Tracker.Show` resolves `tokens.Ease.Resolve(...)` and sends the delegate to `RippleHandler` on the render thread; when `Recipes.Tokens.Ease` is a `Spring`, that sends `Spring.Ease` (which mutates `Completed` and invokes `OnComplete`) instead of `Spring.PureEase`.
- `Cue<T>.Add`/`Remove` replace `_subscriptions` non-atomically without CAS, losing observers or leaking disposed subscriptions when subscribed/disposed from different threads.
- `Presto.Delay(duration, cancellationToken)` registers `Timer.Cancel()` directly on `CancellationToken.Register`, which runs on a ThreadPool thread whenever `CancellationTokenSource.CancelAfter` fires — violating engine thread affinity and risking linked-list corruption in Release; its `ContinueWith` also allocates a closure and queues a ThreadPool item on every cancelable delay.
- `CompositorCanvas` synchronously clears `scene.Canvas = null` after posting async `DetachMessage`, allowing another canvas to claim and attach the same `CompositorScene` while Handler A's delayed `Detach()` and `OnRender()` are still pending on the render thread.

## What

1. **`CompositorSceneHandler.OnRender` runs under `_engine.MakeCurrent()`.**
   - Wrap `scene.Render(drawingContext)` in `using (_engine.MakeCurrent())` when `_engine` is non-null, giving `OnRender` the same ambient engine guarantee as `OnAttached`, `OnMessage`, `Invoke`, and `OnAnimationFrameUpdate`.
2. **UI-thread defaults snapshot for render-thread engines.**
   - Snapshot `Presto.Engine.OwnDefaults with { }` on the UI thread when creating `CompositorSceneHandler.AttachMessage` and `LottieVisualHandler.PlayMessage` (or `AttachVisual`), and construct the render-thread engine via the existing internal `Engine(IFrameSource, PrestoDefaults)` constructor. Neither handler ever reads `Presto.Defaults` from the render thread, and `Scope.Execute` on the UI thread can never leak a temporary scope's defaults into a render-thread engine.
   - Make `Globals.Precision`, `Globals.TimeScale`, and `Globals.TickThreshold` volatile-safe (or read through `Volatile.Read` / written via `Volatile.Write`) so render-thread reads never observe torn values.
3. **`Ripple` sends pure ease delegates to the render thread.**
   - In `Ripple.Tracker.Show`, extract `spring?.PureEase ?? ease` (matching `CompositorCompiler.Pure`) before posting `RippleHandler.Press` to the render thread so stateful `Spring` instances are never mutated off the UI thread.
4. **Lock-free thread-safe `Cue<T>` subscriptions.**
   - Update `Cue<T>.Add` and `Cue<T>.Remove` to use an `Interlocked.CompareExchange` loop over `_subscriptions` (matching standard .NET event-backing semantics) while preserving zero-allocation `Raise` for 0 or 1 subscribers.
5. **Safer `Presto.Delay` cancellation cleanup and affinity.**
   - Replace `wait.ContinueWith(_ => registration.Dispose(), TaskScheduler.Default)` with state-passing `TaskContinuationOptions.ExecuteSynchronously` disposal (no closure, no ThreadPool hop).
   - When `SynchronizationContext.Current` is captured (or via an optional engine-thread marshal when called from a context like Avalonia's UI thread), marshal the `CancellationToken` callback back onto that context so `CancellationTokenSource.CancelAfter(...)` cancels the timer on the engine's thread rather than a ThreadPool thread; document the no-context fallback clearly.
6. **`CompositorScene` cross-canvas transfer safety.**
   - Guard `CompositorSceneHandler.Detach()` and `OnRender()` against out-of-order cross-canvas attachment by checking `ReferenceEquals(_scene?.Handler, this)` before reverting/rendering, and clear `_queued` if `CompositorCanvas.Scene` changes while detached. Only detach the old scene in `CompositorCanvas.OnPropertyChanged` after `Claim(newScene)` succeeds so a failed `Claim` does not leave the canvas half-detached.

What does not change: single-threaded-per-engine lock-free ticking, `Engine.MakeCurrent()` semantics, `CORE-THREADING`'s non-goals (no locks in `Engine.Update` or `Renderer.Tick`), and `BRIDGE-SCENES-012` ("starts with a copy of `Presto.Defaults` taken when the scene attaches").

## Decisions

- **Snapshot `Presto.Engine.OwnDefaults with { }` on the UI thread when attaching a render-thread engine.** Taking the snapshot in `CompositorCanvas` / `LottieView` (on the UI thread) both satisfies `BRIDGE-SCENES-012` literally ("taken when the scene attaches") and avoids reading `Presto.Engine.Defaults` from the render thread or accidentally capturing an active `Scope`'s temporary defaults. Rejected: locking around `Presto.Defaults` (breaks the lock-free design).
- **Use `spring?.PureEase ?? ease` in `Ripple`.** Matches `CompositorCompiler.Pure` (`BRIDGE-THREAD`): render-thread easing must never mutate UI-thread `Spring.Completed` or fire `Spring.OnComplete` off the UI thread. Rejected: cloning the `Spring` per press (allocates a full spring solver per tap).
- **Use `Interlocked.CompareExchange` on `Cue<T>._subscriptions`.** Makes `Subscribe`/`Dispose` safe across threads (e.g. view-model background threads raising or subscribing cues) with zero extra allocations and zero impact on `AllocationTests.RaisingACueWithNoneOrOneSubscriberAllocatesNothing`. Rejected: taking a `lock` on every `Raise` (hurts hot-path single-threaded raises).
- **Marshal `Presto.Delay` token cancellation through `SynchronizationContext.Current` when present.** `CancellationToken.Register(..., useSynchronizationContext: true)` marshals `CancelAfter`'s ThreadPool callback back to the engine's `SynchronizationContext` (such as Avalonia's `AvaloniaSynchronizationContext` on `Dispatcher.UIThread`) automatically; when no `SynchronizationContext` is present (headless/manual-clock tests), cancellation still runs inline as today. Rejected: adding a dispatcher abstraction into core `Engine` (core stays UI-framework-agnostic).
- **Validate `Claim(newScene)` before detaching the old scene in `CompositorCanvas`, and check handler ownership in `CompositorSceneHandler.Detach`/`OnRender`.** Ensures a rejected scene swap leaves the previous scene intact, and prevents a delayed `DetachMessage` from Handler A from calling `scope.Revert()` or `OnRender()` after Handler B has already attached the scene. Rejected: blocking the UI thread waiting for the render thread to process `DetachMessage` (risks deadlocks and stalls UI).

## Spec changes

- **BRIDGE-SCENES:**
  - Update **BRIDGE-SCENES-012**: clarify that the copy of `Presto.Engine.OwnDefaults` is snapshotted on the UI thread at attach time and handed to the render thread.
  - Update **BRIDGE-SCENES-019**: `OnRender` shall run with the scene's engine as `Engine.Current`, matching `OnAttached`, `OnMessage` and `Invoke`.
  - Update **BRIDGE-SCENES-003** / **BRIDGE-SCENES-007** / **BRIDGE-SCENES-032**: replacing `Scene` while detached clears queued messages meant for the old scene; a throwing `Claim` on a `Scene` swap leaves the previous scene attached; an out-of-order `Detach` on a former handler does not revert or render a scene already attached to a new handler.
- **LOTTIE-PLAYBACK:**
  - Add requirement: render-thread Lottie playback shall snapshot engine defaults on the UI thread rather than reading `Presto.Defaults` on the render thread.
- **BRIDGE-RIPPLE:**
  - Add requirement: when `Recipes.Tokens.Ease` is a `Spring`, the render-thread ripple shall evaluate `Spring.PureEase` without mutating `Spring.Completed` or invoking `Spring.OnComplete` on the render thread.
- **CORE-CUE:**
  - Add requirement: concurrent `Subscribe` and subscription `Dispose` on `Cue<T>` shall be thread-safe without losing updates, while keeping `Raise` allocation-free for 0 or 1 subscribers.
- **CORE-PRESTO / CORE-THREADING:**
  - Update `Presto.Delay`: when constructed on a thread with a `SynchronizationContext`, `CancellationToken` cancellation shall marshal `Timer.Cancel()` back to that context; cancellation cleanup shall dispose its registration synchronously without queuing a ThreadPool continuation.

## Tasks

1. **`CompositorSceneHandler` ambient engine, UI-thread defaults snapshot, and transfer safety.**
   - Files: `MonacoLabs.Presto.Avalonia/Compositor/CompositorCanvas.cs`, `CompositorScene.cs`, `CompositorSceneHandler.cs`, `MonacoLabs.Presto/Core/Globals.cs`, `Engine.cs`.
   - Wrap `OnRender` in `using (engine.MakeCurrent())`; pass `Presto.Engine.OwnDefaults with { }` in `AttachMessage`; clear `_queued` on detached `Scene` swap; validate `Claim(newScene)` before detaching old scene; guard stale handler in `Detach`/`OnRender`.
   - Tests (`CompositorSceneTests`, `CompositorMessagingTests`): `OnRenderSeesTheSceneEngineAsCurrent`, `AttachingASceneInsideAScopeSnapshotsMainOwnDefaults`, `ReplacingDetachedSceneClearsQueuedMessages`, `FailedSceneSwapLeavesPreviousSceneAttached`.
2. **Lottie render-thread defaults snapshot.**
   - Files: `MonacoLabs.Presto.Avalonia.Lottie/LottieView.cs`, `LottieVisualHandler.cs`.
   - Snapshot `Presto.Engine.OwnDefaults with { }` on the UI thread into `PlayMessage` (or `AttachVisual`) and pass it to `new Engine(this, defaults)`.
   - Tests (`LottieRenderThreadTests`): `RenderThreadPlaybackUsesDefaultsSnapshottedOnTheUIThread`.
3. **`Ripple` pure ease on render thread.**
   - Files: `MonacoLabs.Presto.Avalonia/Ripple.cs`.
   - Resolve `var ease = tokens.Ease.Resolve(_host, 0, 1, out var spring);` and pass `spring?.PureEase ?? ease` to `RippleHandler`.
   - Tests (`RippleTests`): `SpringTokenEaseDoesNotMutateSpringOrInvokeOnCompleteOnRenderThread`.
4. **Thread-safe `Cue<T>` subscriptions.**
   - Files: `MonacoLabs.Presto/CueOfT.cs`.
   - Switch `Add`/`Remove` to `Interlocked.CompareExchange` loops over `_subscriptions`.
   - Tests (`CueTests`, `AllocationTests`): `ConcurrentSubscribeAndDisposeDoNotLoseObservers` (and verify `RaisingACueWithNoneOrOneSubscriberAllocatesNothing` stays 0 bytes).
5. **`Presto.Delay` cancellation marshaling and lightweight disposal.**
   - Files: `MonacoLabs.Presto/Presto.cs`.
   - Register cancellation with `useSynchronizationContext: true` when `SynchronizationContext.Current != null`, and dispose the registration with state-passing `TaskContinuationOptions.ExecuteSynchronously`.
   - Tests (`PrestoDelayTests`): `CancelAfterMarshalsCancellationToTheCapturedSynchronizationContext`.

## Open questions

None.
