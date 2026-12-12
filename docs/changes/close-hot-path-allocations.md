# Close hot-path allocations and eliminate idle churn

## Why

Presto tracks per-frame allocation budgets in `AllocationTests` and `BridgeAllocationTests`, yet several hot paths sit outside those tests and allocate continuously or keep the engine/render loop spinning while completely idle:
- **Additive tweens allocate on every frame.** `Renderer.Write` falls through to `tween._value = tween.ComposeValue(number)` for every additive tween even on normal renders (`!internalRender`), boxing every `double` and allocating `rgba(...)`/`StringBuilder` strings that `Additive.Update()` never reads. `Additive.Update()` also calls `Helpers.CloneNumbers` (allocating a `double[]`) per Color/Complex additive tween per frame and keeps calling `Renderer.Render` every frame forever once any additive tween has ever existed, even when `Lookups.Count == 0`. `AllocationTests.AdditivePassOfNumberTweensAllocatesNothing` missed both because it only tested `additive.Update()` on number tweens.
- **`Scope.Prune` thrashes at O(N) per `Register`.** Triggering on `(count & (count - 1)) == 0` runs a full prune on *every* registration whenever a scope holds `2^k - 1` active entries.
- **`Helpers.Round` calls `Math.Pow(10, 12)` in the inner tick loop** for every ticking timer and timeline child.
- **Idle wakeups drain battery/CPU.** `ParticleScene` runs an infinite timer calling `Invalidate()` every frame even with 0 systems and 0 formations; `ScrollContainer` wakes `_scrollTicker` (60/120 Hz) and `_dataTimer` (30 Hz) for 500 ms on every scroll offset change even when `_observers.Count == 0`.
- **Unnecessary per-frame / load-time work in bridge, Lottie, and DevTools.** `PrestoImageBase.ImageEffect` computes 9 `ColorMatrix` structs (with `Sin`/`Cos`) and 8 4×5 matrix multiplications on every render even when every filter is identity; `LottieComposition` parses and pre-decodes the full JSON + base64 images twice on load (plus `JsonDocument.Parse`), and `LottieVisualHandler.Show` rebuilds `_layerPaint`/`SKImageFilter` on every seek even when `Effect`/`Bounds` are unchanged; `Pager` invalidates arrange every frame when `Loop == true`; `Selection.Tracker` re-runs `Target()`/`Measure()` on every glide frame; and `DevTools` invalidates visuals, builds `FormattedText`, and runs regexes every frame even when the engine is frozen.

## What

1. **Zero-allocation additive hot path and faster `Helpers.Round` (`MonacoLabs.Presto`).**
   - In `Renderer.Write`, only compute `tween._value = tween.ComposeValue(number)` when `internalRender` is true; normal additive ticks write `_number`/`_numbers` with zero boxing or string allocations.
   - In `Additive.Update`, return immediately when `Lookups.Count == 0`; for Color/Complex lookup tweens, copy `lookupTween._fromNumbers` into a reused `lookupTween._toNumbers` buffer (`Array.Copy`) instead of `Helpers.CloneNumbers` every frame.
   - Replace `Math.Pow(10, decimals)` in `Helpers.Round` with a small precomputed powers-of-10 table (`0..15`), falling back to `Math.Pow` only outside the table.
2. **True amortized O(1) `Scope.Prune` (`MonacoLabs.Presto`).**
   - Track `_nextPrune` / `_nextOncePrune` thresholds (initialized to `32`, updated to `Math.Max(32, kept * 2)` after each prune) instead of `(count & (count - 1)) == 0`, eliminating repeated full scans at `2^k - 1` active entries.
3. **Eliminate idle ticking (`ParticleScene`, `ScrollContainer`).**
   - `ParticleScene` only runs its step timer while `_systems.Count > 0 || _formations.Count > 0`, pausing when empty and resuming when a system or formation is added.
   - `ScrollContainer` only wakes `_scrollTicker` / `_dataTimer` when `_observers.Count > 0` (offset-only features like `ScrollValue`, `Parallax`, and `ScrollCue` do not need the 500 ms observer ticker).
4. **Eliminate redundant per-frame and load-time work (`PrestoImageBase`, `Lottie`, `Pager`, `Selection`, `DevTools`).**
   - `PrestoImageBase`: add a fast property-equality check for all-identity filters before constructing `ColorMatrix` structs or calling `Math.Sin`/`Math.Cos`.
   - `LottieComposition` & `LottieVisualHandler`: run cheap `JsonDocument.Parse` metadata validation before calling Skottie, and cache the validated initial `SkottieAnimation` for one-time handoff (`Interlocked.Exchange`) to the first `LottiePlayerHandle`, avoiding double JSON parse and double base64 image decode; in `LottieVisualHandler.Show`, recreate `_layerPaint` only when `Effect` or `Bounds` changed.
   - `Pager`: in `Moved()`, call `_strip.InvalidateArrange()` only when the integer loop slot changes rather than on every animation/drag frame.
   - `Selection.Tracker`: avoid re-triggering full `LayoutUpdated → Place → Target → Measure` on every frame of `_glide` when only the indicator's animated offset/size changed.
   - `DevTools`: skip `InvalidateVisual()` and string/regex/`FormattedText` rebuilds in `TargetHighlighter`, `ScrubTrack`, `TweenTable`, `TickableRow`, `RootInspector`, and `SpringsPanel` when the observed engine time/state has not changed; cache label `FormattedText` in `ScrubTrack`.

What does not change: all observable rendering output, `LOTTIE-PLAYBACK-002` load-time validation, `Scope` pruning semantics, and public APIs.

## Decisions

- **Guard `ComposeValue` with `if (internalRender)` in `Renderer.Write`.** Grep across the core confirms `Tween._value` is read only during `Animation` construction for timeline sibling chaining (`internalRender == true`) and `TextScrambler` chaining; normal ticking of additive tweens never reads `_value`. Rejected: removing `_value` entirely (breaks timeline sibling chaining).
- **Hand off `LottieComposition`'s validated `SkottieAnimation` once to the first `LottiePlayerHandle`.** Preserves `LOTTIE-PLAYBACK-002` (invalid Lottie JSON still throws `FormatException` immediately at load time) while cutting load-time Skottie parsing and base64 image decoding in half for the common single-view case. Ownership transfers via `Interlocked.Exchange(ref _initial, null)` so `LottiePlayerHandle.Dispose()` deterministically frees it on detach. Rejected: deferring Skottie validation to first render (breaks `LOTTIE-PLAYBACK-002`).
- **Track growing prune thresholds per list in `Scope` (`Math.Max(32, kept * 2)`).** Guarantees amortized O(1) registration regardless of how many non-prunable revertibles stay active in the scope. Rejected: power-of-two bit test (degenerate at `2^k - 1`).
- **Pause `ParticleScene`'s timer when empty rather than skipping `Invalidate()` alone.** Stopping the timer lets the scene's `Engine` stop its render-thread frame source (`BRIDGE-SCENES-015`), eliminating both `OnAnimationFrameUpdate` and `OnRender` wakeups while idle. Rejected: keeping the infinite timer running without calling `Invalidate()` (still wakes the compositor every vsync).
- **Fast-path identity check in `PrestoImageBase.ImageEffect` before matrix math.** Checking the 9 filter properties against their exact defaults (`Brightness == 1`, `Contrast == 1`, `Saturate == 1`, `Grayscale == 0`, `Sepia == 0`, `HueRotate == 0`, `Tint == 0`, `Duotone == 0`, `Invert == 0`) avoids `Sin`/`Cos` and 8 matrix multiplications on every unfiltered `Render` while remaining bit-identical to `ColorMatrix.Identity`. Rejected: caching a dirty flag across all 12 properties (more state for negligible extra gain over 9 double comparisons).

## Spec changes

- **CORE-COMPOSITION:** Add allocation requirement: ticking active additive number, color, and complex tweens through `Engine.Update()` shall allocate 0 bytes per tick.
- **CORE-SCOPE:** Update pruning note to state amortized O(1) threshold growth (`Math.Max(32, kept * 2)` after each prune).
- **BRIDGE-PARTICLES:** Update `ParticleScene` idle requirement: an attached `ParticleScene` with no live systems or formations shall let its engine sleep and shall not invalidate frames until work is added.
- **BRIDGE-SCROLLOBSERVER / BRIDGE-SCROLL:** `ScrollContainer` shall wake its observer ticker only when at least one `ScrollObserver` is registered.
- **BRIDGE-IMAGE:** Note the identity fast-path in `PrestoImageBase` allocation/decisions.
- **LOTTIE-PLAYBACK:** Record the single-parse handoff decision and `_layerPaint` caching when `Effect`/`Bounds` are unchanged.
- **BRIDGE-PAGER / BRIDGE-SELECTION / DEVTOOLS-OVERLAY:** Record the slot-change-only arrange invalidation in `Pager`, reduced layout churn during `Selection` glide, and dirty-checked DevTools refresh when frozen/idle.

## Tasks

1. **Additive zero-allocation tick & `Helpers.Round` lookup table.**
   - Files: `MonacoLabs.Presto/Core/Renderer.cs`, `Core/Additive.cs`, `Core/Helpers.cs`.
   - Guard `tween._value = tween.ComposeValue(number)` with `if (internalRender)`; early-out `Additive.Update()` on `Lookups.Count == 0`; reuse `_toNumbers` in-place; add powers-of-10 table in `Helpers.Round`.
   - Tests (`AllocationTests`): `AdditiveNumberColorAndComplexTweensTickWithoutAllocating` (full `BytesPerTick()` <= 0 for number, color, and complex additive tweens).
2. **`Scope.Prune` amortized threshold.**
   - Files: `MonacoLabs.Presto/Scope.cs`.
   - Replace power-of-two check with `_nextPrune` / `_nextOncePrune` updated to `Math.Max(32, kept * 2)` after each prune.
   - Tests (`ScopeTests`): `RegisteringAtPowerOfTwoBoundaryDoesNotPruneOnEveryCall`.
3. **Idle sleep for `ParticleScene` and `ScrollContainer`.**
   - Files: `MonacoLabs.Presto.Avalonia/Compositor/ParticleScene.cs`, `Events/ScrollContainer.cs`.
   - Pause/resume `ParticleScene`'s step timer based on live systems/formations; gate `ScrollContainer.WakeTicker` on `_observers.Count > 0`.
   - Tests (`ParticleSceneTests`, `ScrollObserverTests`): `EmptyParticleSceneStopsRequestingRenderFrames`, `ScrollingWithoutObserversDoesNotWakeTheEngine`.
4. **`PrestoImageBase` identity fast-path and `Lottie` parse/paint reuse.**
   - Files: `MonacoLabs.Presto.Avalonia/Controls/PrestoImageBase.cs`, `MonacoLabs.Presto.Avalonia.Lottie/LottieComposition.cs`, `LottiePlayerHandle.cs`, `LottieVisualHandler.cs`.
   - Add identity short-circuit before building `ColorMatrix`; validate JSON metadata first and hand off initial `SkottieAnimation` to first `LottiePlayerHandle`; reuse `_layerPaint` in `LottieVisualHandler.Show` when `Effect` and `Bounds` match.
   - Tests (`FilteredImageTests`, `LottieCompositionTests`, `LottieRenderThreadTests`): verify unchanged output, single initial Skottie build per loaded composition for first view, and reused `_layerPaint` across frame seeks.
5. **`Pager`, `Selection`, and `DevTools` churn reduction.**
   - Files: `MonacoLabs.Presto.Avalonia/Controls/Pager.cs`, `Selection.cs`, `MonacoLabs.Presto.Avalonia.DevTools/TargetHighlighter.cs`, `ScrubTrack.cs`, `TweenTable.cs`, `TickableRow.cs`, `RootInspector.cs`, `SpringsPanel.cs`.
   - Invalidate `Pager` arrange only on slot transitions; avoid redundant `Target()`/`Measure()` during `Selection` glide; cache `FormattedText` and skip unchanged updates when engine is frozen/idle in DevTools.
   - Tests (`PagerTests`, `SelectionTests`, `DevToolsTests`, `BridgeAllocationTests`): `LoopingPagerInvalidatesArrangeOnlyOnSlotBoundary`, `FrozenDevToolsSkipsRedundantVisualInvalidations`.

## Open questions

None.
