# Harden frame pumps and solvers against hangs and NaNs

## Why

A quality and performance audit found several unbounded loops, division-by-zero / `NaN`-poisoning paths, and pump-stall defects in the frame sources and physics/easing solvers. None of these show up under happy-path headless tests, because they require out-of-range inputs (overshooting eases composed with `Bounce`, duplicate `Charset` characters, zero/negative parameters, large elapsed-time jumps after suspend/background), throwing frame callbacks, or a closed `TopLevel`. In production any one of them freezes the UI thread, wedges all animations permanently, or leaves an awaited `Settle()` task hanging forever.

## What

1. **`FramePacer` resists zero, negative and non-finite intervals.** `Record(double interval)` ignores non-finite and non-positive intervals (`!(interval > 0)`) and guards against sub-millisecond bursts that would drag `Interval` to `0`. `Frame(double now)` guards against non-finite `now` and guarantees `Math.Clamp` is never called with `min > max` or `interval <= 0`, so `_last` can never be poisoned to `NaN` or throw `ArgumentException`.
2. **`AvaloniaFrameSource` never wedges on a closed or stale `TopLevel`.** `FindTopLevel()` skips closed or detached windows and prefers a live, non-minimized window on classic desktop lifetimes instead of sticking to a minimized/closed `MainWindow`. If a `TopLevel` that holds an outstanding `RequestAnimationFrame` closes/detaches before firing the callback, `_requested` is cleared and the pump re-arms on another live `TopLevel` or the fallback `DispatcherTimer`.
3. **`StopwatchFrameSource` survives throwing callbacks without stalling.** `Pump.PostedFrame` resets `Volatile.Write(ref _posted, 0)` inside a `finally` block so an exception in `_onFrame()` never stalls the pump permanently while the background thread keeps spinning.
4. **Bounded solvers and eases.**
   - `Eases.Bounce` (and therefore `InBounce`, `OutBounce`, `InOutBounce`) clamps or short-circuits `t <= 0` / `t >= 1` (or caps the loop) so `t <= -1/11` (and `t >= 12/11` in `OutBounce`) never loops forever when composed with an overshooting ease or unclamped `MotionValue.Map`.
   - `WarpComposer.Step` clamps `elapsed = now - _stepped` to 100 ms (matching `ParticleFormation.Step`), so returning from a suspend, stall, or debugger pause never runs millions of 4 ms substeps synchronously on the UI thread; `Wave`, `Twist`, and Jelly `Excite` also guard `radius <= 0` against `NaN`/`Infinity`.
   - `InertiaSolver` validates `TimeConstant > 0` and `RestDelta > 0` (`ArgumentOutOfRangeException`), caps `Rebound`'s peak-search loop, guards `norm == 0` when `duration` underflows, and applies the `MaxSpringVelocity` shortcut only when already at the bound (`distance == 0`) instead of discarding the approach segment.
   - `SplitFlap` deduplicates `Charset` entries when indexing so duplicate characters cannot loop forever in `Next`, guards `FlipDuration <= 0` mid-flip so `while (progress >= 1)` cannot spin on `+Infinity` or stall on `NaN`, and handles a null `Charset` cleanly.
   - `TimerSettle` handles a zero-displacement small-velocity step that settles immediately on step 1 without raising `MotionValue.Changed` (so `TimerSettle.Task` always completes), and requires settled velocity (not merely `value == _target`) before ending an underdamped settle.

What does not change: normal frame-pacing cadence for monotonic positive intervals, normal ease/inertia/spring curves inside `[0, 1]` and valid parameter ranges, and the core timing model.

## Decisions

- **`FramePacer` ignores non-positive and non-finite intervals rather than throwing.** Clock jitter or duplicate `RequestAnimationFrame` callbacks in the same millisecond can happen on real platforms; skipping the sample keeps the existing interval estimate intact and falls back to `Math.Max(now, _last)`. Rejected: clamping to a tiny epsilon (corrupts the weighted-mean refresh estimate).
- **`AvaloniaFrameSource` tracks the `TopLevel` that holds the pending frame request and clears `_requested` if it closes.** On `Window.Closed` (or `TopLevel.Unloaded`), if that top level owns the outstanding request, `_requested` resets and `Pump()` re-runs against the remaining live windows or the fallback timer. On multi-window desktop lifetimes, `FindTopLevel` prefers `MainWindow` when open and not minimized, else the first open non-minimized window, else any open window. Rejected: a timeout timer on every frame (extra allocations and timers).
- **`Eases.Bounce` returns `0` for `t <= 0` and `1` for `t >= 1` (inside `Bounce` itself, before the loop).** The piecewise parabola is only defined on `[0, 1]` and its `b` loop diverges at `-1/11`; clamping the loop domain prevents hangs while keeping all `[0, 1]` samples bit-identical to upstream fixtures. Rejected: capping `b` at an arbitrary negative integer (still returns garbage below `-1/11`).
- **`WarpComposer.Step` clamps `elapsed` to 100 ms.** Matches `ParticleFormation.Step`'s existing 100 ms cap: a stall skips ahead visually instead of freezing the UI thread to simulate minutes of missed physics. Rejected: switching to an analytical closed-form solver (unneeded complexity for a damped spring per coordinate).
- **`InertiaSolver.Rebound` computes the peak analytically or caps iterations and validates `TimeConstant`/`RestDelta`.** `Impulse(s)` is a damped sinusoid/exponential whose peak has a closed-form time (or a bounded search up to `SolverDuration`), so the loop cannot diverge for small `BounceStiffness`; non-positive `TimeConstant` or `RestDelta` throws `ArgumentOutOfRangeException` at construction/resolve. Rejected: silently clamping invalid parameters (hides caller bugs, inconsistent with `Projectile.Friction` validation).
- **`SplitFlap` ignores duplicate characters in `Charset` (first occurrence wins) and treats `FlipDuration <= 0` mid-flip as instant snap.** Duplicate glyphs have no meaningful "next" step on a single-index flap wheel, and setting `FlipDuration <= 0` mid-flip should complete the flip immediately just as starting with `FlipDuration <= 0` does. Rejected: throwing on duplicate `Charset` characters (would break XAML strings with accidental repeats).
- **`TimerSettle` completes from spring settlement rather than raw equality `value == _target`.** Wiring completion to the spring's settled state (or checking `!_spring.IsAnimating` after stepping) guarantees both that small-velocity zero-displacement settles resolve on step 1 and that underdamped springs do not abort on an intermediate overshoot zero-crossing. Rejected: only special-casing `from == target` in the constructor (still misses underdamped crossings).

## Spec changes

- **BRIDGE-INIT:**
  - Add requirement (under Frame source): `FramePacer` shall ignore non-positive and non-finite callback intervals and never emit `NaN` or throw when consecutive wall-clock reads do not increase.
  - Change **BRIDGE-INIT-012** / **BRIDGE-INIT-013** / **BRIDGE-INIT-014**: `FindTopLevel` shall skip closed/detached top levels and prefer an open non-minimized window on a desktop lifetime; if the top level holding an outstanding frame request closes before delivering it, the source shall clear the pending request and re-arm on another live top level or the fallback timer.
  - Add decisions for non-positive intervals and closed-top-level recovery.
- **CORE-ENGINE:**
  - Add requirement for `StopwatchFrameSource`: an exception thrown by the frame callback on a `SynchronizationContext` shall propagate without wedging future posted frames.
- **CORE-EASES:**
  - Add requirement: `InBounce`, `OutBounce` and `InOutBounce` shall terminate for every finite `t`, including `t < 0` and `t > 1`.
  - Add the `Bounce` domain-guard decision.
- **BRIDGE-WARP:**
  - Add requirement: Jelly `Step` shall clamp elapsed time per tick to at most 100 ms; `Wave`, `Twist` and Jelly shall ignore or treat `WarpRadius <= 0` as no-op without producing `NaN` geometry coordinates.
  - Add the 100 ms substep clamp decision.
- **CORE-INERTIA:**
  - Add requirement: `Inertia.TimeConstant <= 0`, `Inertia.RestDelta <= 0`, or non-finite values shall throw `ArgumentOutOfRangeException`; `Rebound` shall terminate for any valid `BounceStiffness`; high-speed throws with `from != bound` shall preserve their approach segment before rebounding.
  - Add decision for validation and bounded rebound peak search.
- **BRIDGE-SPLITFLAP:**
  - Add requirement: duplicate characters in `Charset` shall be deduplicated (first occurrence kept); setting `Charset` to null shall behave as empty; lowering `FlipDuration` to `<= 0` mid-flip shall snap active cells to their targets on the next tick without hanging.
- **CORE-MOTIONVALUE:**
  - Add requirement (under `Timer.Settle`): `Settle` with `from == target` and any velocity (including below the rest threshold) shall always resolve its task; an underdamped settle spring shall resolve only when the spring settles, not on an intermediate crossing of the target.

## Tasks

1. **`FramePacer` and `AvaloniaFrameSource` hardening.**
   - Files: `MonacoLabs.Presto.Avalonia/Platform/FramePacer.cs`, `MonacoLabs.Presto.Avalonia/AvaloniaFrameSource.cs`.
   - Guard `interval <= 0` / `!double.IsFinite(interval)` in `FramePacer.Record` and `Frame`; guard closed/minimized `TopLevel`s and clear `_requested` when the requested `TopLevel` closes.
   - Tests (`FramePacerTests`, `AvaloniaFrameSourceTests`): `ZeroAndNegativeIntervalsDoNotPoisonFrameTimeOrThrow`, `ClosingTheRequestedTopLevelReArmsThePumpOnAnotherWindowOrFallback`, `MultiWindowDesktopPrefersAnOpenNonMinimizedWindow`.
2. **`StopwatchFrameSource` exception safety.**
   - Files: `MonacoLabs.Presto/StopwatchFrameSource.cs`.
   - Wrap `_onFrame()` in `PostedFrame` with `try/finally` so `_posted` always resets.
   - Tests (`EngineTests` or `StopwatchFrameSourceTests`): `AThrowingCallbackOnASynchronizationContextDoesNotStallSubsequentFrames`.
3. **`Eases.Bounce` domain guard.**
   - Files: `MonacoLabs.Presto/Eases.cs`.
   - Upstream: read `tools/anime/src/easings/eases/index.js` first; confirm `[0, 1]` fixture parity stays within `1e-6`.
   - Tests (`EasesTests`): `BounceEasesTerminateForOutOfRangeInputs` (`-1`, `-0.1`, `-1.0 / 11.0`, `1.1`, `2.0` on `InBounce`, `OutBounce`, `InOutBounce`).
4. **`InertiaSolver` validation, bounded rebound and approach preservation.**
   - Files: `MonacoLabs.Presto/Inertia.cs`, `MonacoLabs.Presto/Core/InertiaSolver.cs`.
   - Validate `TimeConstant` and `RestDelta`; compute/cap rebound peak search; guard `norm == 0`; preserve approach segment when `from != bound` at high velocity.
   - Tests (`InertiaTests`): `InvalidTimeConstantOrRestDeltaThrows`, `VeryLowBounceStiffnessDoesNotHang`, `HighVelocityApproachPreservesTravelTimeBeforeRebound`.
5. **`TimerSettle` resolution reliability.**
   - Files: `MonacoLabs.Presto/Core/TimerSettle.cs`, `MonacoLabs.Presto/MotionValue.cs`.
   - Ensure `TimerSettle` finishes when the spring settles (including immediate step-1 settlement at `from == target` with small velocity) and does not terminate early on an underdamped zero-crossing.
   - Tests (`SettleTests`): `SettleAtTargetWithSmallVelocityResolves`, `UnderdampedSettleDoesNotAbortOnFirstTargetCrossing`.
6. **`WarpComposer` substep clamp and zero-radius guard.**
   - Files: `MonacoLabs.Presto.Avalonia/Text/WarpComposer.cs`.
   - Clamp `elapsed` to 100 ms in `Step()`; guard `radius <= 0` in `Wave`, `Twist`, and Jelly `Excite`.
   - Tests (`TextWarpTests`): `JellySurvivesALargeTimeJumpWithoutHanging`, `ZeroWarpRadiusProducesFiniteGeometry`.
7. **`SplitFlap` duplicate charset and mid-flip duration guards.**
   - Files: `MonacoLabs.Presto.Avalonia/Controls/SplitFlap.cs`.
   - Deduplicate `_glyphs` on indexing, handle null `Charset`, and snap active cells when `FlipDuration <= 0` mid-flip.
   - Tests (`SplitFlapTests`): `DuplicateCharsetCharactersDoNotHang`, `NullCharsetDoesNotThrow`, `ZeroFlipDurationMidFlipSnapsWithoutHanging`.

## Open questions

None.
