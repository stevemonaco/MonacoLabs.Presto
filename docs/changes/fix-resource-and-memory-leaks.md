# Fix native resource and managed memory leaks

## Why

A full audit across all four packages identified native Skia/bitmap leaks and unbounded managed reference retention that occur during normal app usage:
- Rendering `Distort` or `PrestoImageBase` into an external offscreen `RenderTargetBitmap` (such as a `Presence` exit ghost, `Recipes.ThemeReveal`, `VisualSnapshot.Render`, or nested `Distort`) leaks their ref-counted `WriteableBitmap`/`RenderTargetBitmap` and `SKPaint`/`SKImageFilter` forever, because Avalonia's offscreen `PlatformDrawingContext.Custom` executes synchronously and never calls `ICustomDrawOperation.Dispose()`.
- `SceneText` never disposes its up to 95 `IImmutableGlyphRunReference` (`SKTextBlob`) instances, `ParticleShape.Glyph(char)` allocates a fresh 95-glyph `SceneText` on every call for a single character, and `ParticleShape.FromGeometry` allocates a `RenderTargetBitmap` with no disposal path.
- Zero-duration animations (`Presto.Set` and `Duration = 0`) take the synchronous fast-path in `Timer.Resume()` and never run `DetachTweens()` or `Diagnostics.Ended()`, so `DetachTracker.Ended` stays `false` forever, leaking every `Set()` call in `TrackersProperty` on long-lived visuals, leaving zero-duration `Replace` tweens in `Engine.ReplaceLookups`, and keeping them live in `EngineDiagnostics`.
- Shared `MotionStates` resources (`MotionTracker`), detached `Presence` batch panels (`Presence.s_batches`), failed/aborted `Presence.ExitGhost`s, time-driven/tracked `MotionValue`s (`Spring`, `Lag`, `Trail`, `VelocityOf`), `ProgressRing`, `Marquee`, `SwipeTracker`, `Sheet`, `TextPath`, and `EngineDiagnostics` all retain strong references or native resources past the lifetime of the controls/values that created them.

## What

1. **Offscreen custom draw disposal and ref-count safety nets (`Distort`, `PrestoImageBase`).**
   - `DistortDrawOperation` and `ImageEffectDrawOperation` record `Rendered` (the pattern `LottieDrawOperation` and `LottieView` already use). `Distort.Render` and `PrestoImageBase.Draw` dispose the operation immediately when `operation.Rendered` is true after `context.Custom(operation)`, releasing `_snapshot`/`raster` and `_layerPaint` on *any* offscreen `PlatformDrawingContext` (not only `PrestoImageBase`'s private `_offscreen` flag).
   - `Distort.Snapshot` and `PrestoImageBase.Raster` add a finalizer fallback (suppressed in `Release()` when the ref count hits 0) so even an abnormal path cannot permanently leak unmanaged bitmap memory.
2. **Disposable `SceneText` and cached/disposable `ParticleShape`.**
   - `SceneText` implements `IDisposable`, disposing all `IImmutableGlyphRunReference` entries in `_runs` (idempotent; `Draw` after disposal is a safe no-op or throws `ObjectDisposedException` — see Decisions).
   - `ParticleShape.Glyph(char)` shares one lazily created `SceneText(GlyphFontSize)` cache instead of allocating 95 glyph runs per call.
   - `ParticleShape` implements `IDisposable` and disposes `Image` only when `ParticleShape` owns it (created by `FromGeometry`), leaving caller-supplied `ParticleShape.Bitmap(image)` bitmaps untouched.
3. **Zero-duration `Timer.Resume()` completion cleanup.**
   - When `Timer.Resume()` takes the synchronous zero-duration path (`Duration <= Constants.MinValue && _delay <= Constants.MinValue && !_hasChildren`), once `Renderer.Tick` completes it, it calls `DetachTweens()` and `OwnerEngine.Diagnostics.Ended(this)` — matching what `Engine.Update()` does for normal timers on completion.
4. **Detach and error cleanup across the bridge and core.**
   - `MotionTracker`: unsubscribe `MotionStates.CollectionChanged` in `HandleDetached` and re-subscribe in `HandleAttached`, so a shared `StaticResource` `MotionStates` never keeps detached controls rooted.
   - `Presence.s_batches`: clear the batch entry if `key` detaches before `LayoutUpdated` fires.
   - `Presence.ExitGhost`: always dispose `WriteableBitmap` and invoke `_dismissed` in `Dismiss()` even if `_host` was already removed from `_overlay`; wrap `ExitGhost.Start()` and `VisualSnapshot.Render()` in `try/catch` cleanup so exceptions never leak bitmaps or wedge `PresenceMode.Wait`.
   - `MotionValue` lifetime: implement `IDisposable` (and `IRevertible`/`IReleasable`) on `MotionValue`. `Dispose()` detaches from all `_sources`, clears `_changed`, stops active stepping in `_engine._activeValues`, clears `_queued`, and marks the value disposed (idempotent). Time-driven/tracked values (`Spring`, `Lag`, `Trail`, `VelocityOf`) register with `Engine.Current.CurrentScope` so `Scope.Revert()` automatically disposes them.
   - Control and handler cleanup:
     - `ProgressRing.Build()`: track and dispose `GetObservable(ThicknessProperty)` subscriptions before clearing `VisualChildren` and on detach.
     - `Marquee`: clear `[!ContentProperty]` / `[!ContentTemplateProperty]` bindings on removed copy `ContentPresenter`s in `SetCopies` and pause `_speed` on detach.
     - `SwipeTracker`: subscribe to `DetachedFromVisualTree` to unhook `TopLevel` handlers (`HandleRootPressed`, `HandleRootKeyDown`) and mark `Release()` so a released tracker cannot win `GestureArena`.
     - `Sheet`: override `OnDetachedFromVisualTree` to close/release `_held` (`Flyout`) and remove `Animate.AddVisibilityHandler(_heldAt, ...)`.
     - `TextPath.Placer`: detach `_shape.PropertyChanged` and `_block.LayoutUpdated` when `_block` detaches from the visual tree and re-attach on re-attach.
     - `EngineDiagnostics`: periodically compact dead `WeakReference` entries in `_roots`/`_animatables` on `Register` (using a growing threshold) rather than only when `.Roots`/`.Animatables` is read, and remove the unnecessary `~EngineDiagnostics()` finalizer (the `Enabled` setter and `Register` already manage diagnostics state without needing every `Engine` on the finalizer queue).

What does not change: on-screen rendering of `Distort`, `PrestoImageBase`, `SceneText`, `ParticleShape`, `ProgressRing`, `Marquee`, `Swipe`, `Sheet`, and `TextPath`; `MotionValue` lazy evaluation for non-disposed values; and existing `Scope` pruning semantics.

## Decisions

- **Use `operation.Rendered` after `context.Custom(operation)` for offscreen disposal.** Matches `LottieView.Render` (`LottieView.cs:171`): Avalonia's immediate offscreen context executes `Render` inline inside `context.Custom(...)` and skips `Dispose()`, whereas the compositor defers `Render` and calls `Dispose()`. Checking `if (operation.Rendered) operation.Dispose()` handles every offscreen caller without needing a control-local `_offscreen` flag. Rejected: trying to inspect the `DrawingContext` concrete type via reflection or `[UnsafeAccessor]`.
- **`ParticleShape.Glyph(char)` shares a static `SceneText(GlyphFontSize)` cache.** `ParticleShape.Glyph` accepts only printable ASCII `'!'..'~'` at a fixed constant `GlyphFontSize = 32` in `Typeface.Default`, so one shared `SceneText` serves every glyph particle shape in the process with zero per-call native allocations. Rejected: a per-character `IImmutableGlyphRunReference` array (still caches the same 94 glyphs, adds extra code).
- **`ParticleShape.Dispose()` disposes only bitmaps it created (`FromGeometry`).** Callers passing an existing `Bitmap` to `ParticleShape.Bitmap(image)` retain ownership of that bitmap; `FromGeometry` allocates a new `RenderTargetBitmap` internally and marks `_ownsImage = true` so `Dispose()` frees it. Rejected: leaving `FromGeometry` undisposable.
- **`SceneText.Dispose()` makes subsequent `Draw` a no-op.** Disposing a `SceneText` from a scene's `OnDetached` / cleanup hook might race with a final render pass if called early; nulling `_runs[i]` after `Dispose()` makes `Draw` safely draw nothing instead of crashing the render thread. Rejected: throwing `ObjectDisposedException` on the render thread.
- **`MotionValue` implements `IDisposable` (and `IRevertible`/`IReleasable`) and registers time-driven values with the current `Scope`.** Adding `Dispose()` gives direct callers an explicit way to stop `Spring`/`Lag`/`Trail`/`VelocityOf` followers, and registering them with `Engine.Current.CurrentScope` means `ControlScope` / `CompositorScene.Scope` automatically cleans them up on detach/revert with zero extra boilerplate. Source and pure-combinator `MotionValue`s do not register with `Scope` unless tracked/time-driven, avoiding unnecessary scope overhead. Rejected: weak references from source `_dependents` to followers (forces weak-ref allocations per link and makes active springs subject to premature GC while still animating).
- **Zero-duration `Timer.Resume()` detaches tweens immediately after `Renderer.Tick`.** A zero-duration non-delayed childless timer completes synchronously inside `Resume()` and is never added to `Engine._head`, so `Engine.Update()` never gets a chance to run `DetachTweens()` / `Diagnostics.Ended()`. Calling both at the end of that branch restores parity with every other completed timer. Rejected: adding zero-duration timers to `Engine._head` just to prune them next frame (changes `IsScheduled` and wakes the frame pump unnecessarily).
- **Drop `~EngineDiagnostics()` finalizer and decrement active diagnostics count only via `Enabled = false` / `Dispose` or compact on register.** Check why `~EngineDiagnostics()` existed (if it decremented `PrestoDiagnostics.ActiveCount`, ensure an engine with `Enabled = true` that is GC'd is still accounted for — see Open questions / implementation note: if `PrestoDiagnostics` tracks active engines via a `ConditionalWeakTable` or weak list rather than an integer counter, no finalizer is needed at all).

## Spec changes

- **BRIDGE-DISTORT / BRIDGE-IMAGE:**
  - Add requirement: rendering `Distort` or `PrestoImageBase` into any external offscreen `RenderTargetBitmap` shall release the draw operation's retained snapshot/raster and native `SKPaint`/`SKImageFilter` immediately after the synchronous draw.
- **BRIDGE-SCENES / BRIDGE-PARTICLES:**
  - Update **BRIDGE-SCENES** (`SceneText`): `SceneText` shall implement `IDisposable`, disposing its cached `IImmutableGlyphRunReference` instances; `Draw` after disposal shall be a no-op. (Updates `PublicAPI.Unshipped.txt`.)
  - Update **BRIDGE-PARTICLES** (`ParticleShape`): `ParticleShape` shall implement `IDisposable`, disposing bitmaps created by `FromGeometry` while leaving bitmaps passed to `Bitmap(Bitmap)` owned by the caller; `ParticleShape.Glyph` shall share one cached `SceneText` at `GlyphFontSize` instead of rebuilding 95 glyph runs per call. (Updates `PublicAPI.Unshipped.txt`.)
- **CORE-TIMER / CORE-DIAGNOSTICS / BRIDGE-HELPERS:**
  - Update **CORE-TIMER** and **CORE-DIAGNOSTICS**: a zero-duration, zero-delay childless timer completing synchronously inside `Resume()` (including `Presto.Set`) shall detach its tweens and report completion to `EngineDiagnostics.Ended`.
  - Update **BRIDGE-HELPERS**: `DetachTracker` shall drop completed zero-duration / `Set()` animations instead of retaining them until visual detach.
- **BRIDGE-MOTION:**
  - Add requirement: detaching a control with `Motion.States` or `Motion.LocalStates` shall unsubscribe from `MotionStates.CollectionChanged` and re-subscribe on re-attach, so a shared `MotionStates` instance does not retain detached controls.
- **BRIDGE-PRESENCE / BRIDGE-PRESENCE-EXIT:**
  - Add requirement: a host detached before `LayoutUpdated` fires shall be removed from `Presence`'s pending arrival batch map.
  - Add requirement: `ExitGhost` shall dispose its snapshot `WriteableBitmap` and release any `PresenceMode.Wait` barrier even if its host was already removed from the overlay or if starting the exit animation throws.
- **CORE-MOTIONVALUE / CORE-SCOPE:**
  - Add requirement: `MotionValue` shall implement `IDisposable` and `IRevertible`; `Dispose()`/`Revert()` shall detach the value from its upstream sources, clear `Changed`, and stop stepping in the engine; time-driven values (`Spring`, `Lag`, `Trail`, `VelocityOf`) shall register with `Engine.Current.CurrentScope` when constructed. (Updates `PublicAPI.Unshipped.txt`.)
- **BRIDGE-SUBMIT / BRIDGE-MARQUEE / BRIDGE-SWIPE / BRIDGE-SHEET / BRIDGE-TEXTPATH / CORE-DIAGNOSTICS:**
  - Add cleanup requirements for `ProgressRing` rebuild bindings, `Marquee` trimmed copy bindings and detached `_speed` animation, `SwipeTracker` detach and `Release()` arena guard, `Sheet` detach flyout cleanup, `TextPath` detach unsubscription, and `EngineDiagnostics` bounded `WeakReference` list compaction without finalizer overhead.

## Tasks

1. **Offscreen custom-draw disposal in `Distort` and `PrestoImageBase`.**
   - Files: `MonacoLabs.Presto.Avalonia/Controls/Distort.cs`, `DistortDrawOperation.cs`, `PrestoImageBase.cs`, `ImageEffectDrawOperation.cs`, `VisualSnapshot.cs`.
   - Track `Rendered` on both draw operations; dispose inline when `operation.Rendered` after `context.Custom(...)`; add finalizer safety nets to `Snapshot`/`Raster`; dispose `WriteableBitmap` on exception in `VisualSnapshot.Render`.
   - Tests (`DistortTests`, `FilteredImageTests`): `RenderingDistortIntoAnOffscreenBitmapReleasesItsSnapshotRefCount`, `RenderingFilteredImageIntoAnOffscreenBitmapReleasesItsRasterRefCount`.
2. **Disposable `SceneText` and cached/disposable `ParticleShape`.**
   - Files: `MonacoLabs.Presto.Avalonia/Compositor/SceneText.cs`, `ParticleShape.cs`, `MonacoLabs.Presto.Avalonia/PublicAPI.Unshipped.txt`.
   - Implement `IDisposable` on `SceneText` and `ParticleShape`; share one `SceneText` cache in `ParticleShape.Glyph`; validate positive `Size` in `ParticleShape.FromGeometry`.
   - Tests (`SceneTextTests`, `ParticleSceneTests`): `DisposingSceneTextReleasesRunsAndDrawBecomesANoOp`, `ParticleShapeGlyphReusesASharedSceneText`, `DisposingFromGeometryShapeDisposesOwnedBitmapWithoutDisposingCallerBitmap`.
3. **Zero-duration `Timer.Resume()` cleanup.**
   - Files: `MonacoLabs.Presto/Timer.cs`, `MonacoLabs.Presto.Avalonia/Targets/DetachTracker.cs`.
   - Call `DetachTweens()` and `OwnerEngine.Diagnostics.Ended(this)` after synchronous zero-duration completion in `Timer.Resume()`.
   - Tests (`TimingsTests`, `EngineDiagnosticsTests`, `WhenDetachedTests`): `ZeroDurationAnimationAndSetDetachTweensAndEndInDiagnostics`, `RepeatedPrestoSetCallsDoNotAccumulateInDetachTracker`.
4. **`MotionValue` disposal and scope registration.**
   - Files: `MonacoLabs.Presto/MotionValue.cs`, `MonacoLabs.Presto/PublicAPI.Unshipped.txt`.
   - Implement `IDisposable`, `IRevertible`, `IReleasable`; detach from `_sources`, clear `_changed`, stop active stepping; register time-driven/tracked values with `CurrentScope`.
   - Tests (`MotionValueDynamicsTests`, `ScopeTests`): `DisposingASpringLagOrVelocityValueDetachesItFromItsSourceAndAllowsCollection`, `RevertingAScopeDisposesTimeDrivenMotionValuesCreatedInsideIt`.
5. **`MotionTracker` and `Presence` leaks.**
   - Files: `MonacoLabs.Presto.Avalonia/MotionTracker.cs`, `Presence.cs`.
   - Unsubscribe/resubscribe `MotionStates.CollectionChanged` on detach/attach; clean `s_batches` on detach; harden `ExitGhost.Dismiss`/`Start`.
   - Tests (`MotionStatesTests`, `PresenceTests`, `PresenceExitTests`): `DetachedControlWithSharedMotionStatesIsCollectable`, `PanelDetachedBeforeLayoutDoesNotLeakInPresenceBatches`, `ExitGhostDisposesBitmapWhenOverlayIsClearedBeforeDismiss`.
6. **Control, gesture, text-path, and diagnostics leaks.**
   - Files: `MonacoLabs.Presto.Avalonia/Controls/ProgressRing.cs`, `Marquee.cs`, `Sheet.cs`, `Gestures/SwipeTracker.cs`, `TextPath.cs`, `MonacoLabs.Presto/Diagnostics/EngineDiagnostics.cs`, `PrestoDiagnostics.cs`.
   - Dispose `ProgressRing` `ThicknessProperty` bindings on rebuild; clear `Marquee` bindings on removed copies and pause `_speed` on detach; unsubscribe `SwipeTracker` `TopLevel` handlers on detach and guard `Won()` after `Release()`; dismiss anchored `Sheet` flyout on detach; detach `TextPath.Placer` handlers on visual detach; compact `EngineDiagnostics` lists on `Register` and remove `~EngineDiagnostics()`.
   - Tests (`ProgressRingTests`, `MarqueeTests`, `SwipeTests`, `SheetTests`, `TextPathTests`, `EngineDiagnosticsTests`): one targeted leak/GC/lifecycle test per component.

## Open questions

None.
