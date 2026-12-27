# Timer control and numeric fixes

## Why

A code review of 0.7.0 reported playback controls that do nothing, callbacks that kill the timer they restart, and numbers that hang the engine. Each bug below was reproduced against the current build.

**Reversing goes wrong.**
- `Reverse()` and `Alternate()` do nothing on an infinite alternating timer whose iteration count at 1e12 ms is even, which every round duration (100, 500, 1000 ms) has. With an odd count it turns, but jumps when called during a backwards iteration (66.7 to 33.3 on a 0–100 tween).
- On a finite timer with a `LoopDelay` they jump: 30 becomes 70 on a two-loop tween with a 200 ms loop delay.

**A callback that moves its own timer breaks it.**
- `Complete()` in `OnUpdate`, behind a plain condition such as `CurrentTime > 100`, overflows the stack and ends the process.
- Behind a one-shot flag it fires `OnComplete` but leaves `Completed` false, so a later `Then()` never resolves.
- `Restart()` or `Seek(0)` in the last `OnUpdate` completes the timer at 0. A timeline is left paused at 0, neither playing nor completed.
- `Pause()`, `Cancel()` or `Revert()` from a callback that a `Seek` fires is undone: the seek resumes the timer, a canceled one included.

**`Resume()` on a canceled timer half works.** It plays with `Canceled` still true and outside composition, so a newer `Replace` animation of the same property does not stop it and it wins at the end.

**Numbers that never end.**
- A negative `Duration` never completes: without a delay the timer never plays and awaiting it hangs; with one it ticks forever.
- A negative `LoopDelay` never completes and ticks forever.
- A looped animation of zero duration and no delay writes its value but never completes, so awaiting it hangs.
- `ParticleSystem.Step(double.NaN)` leaves its particles alive for good, an infinite `Rate` hangs the step, and empty `Colors` throws from the first spawn, on the render thread in a scene.

**`DeltaTime` is negative for one update** after a `Restart` or a seek back (the [CORE-TIMER] line in the backlog), and also at the first update of a timer with a `Delay` (−12 with a 40 ms delay).

## What

1. `Alternate()`, `Reverse()` and `Play()` turn any timer round where it stands: the value on screen does not change, whatever `Loop`, `LoopDelay`, `Alternate` and the current iteration are.
2. When a callback moves the playhead of its own timer or timeline (`Seek`, `Restart`, `Reset`, `Complete`, `Revert`), the interrupted render stops there: it writes, fires and completes nothing more.
3. `Complete()` from the callbacks of the same `Complete()` does nothing.
4. `Pause`, `Cancel` and `Revert` from a callback stick during a seek, as they do during a tick, and `Pause` fires `OnPause`.
5. A seek of a playing timer to its end leaves it `Completed` and `Paused` at once, not one frame later.
6. `Resume()` revives a canceled timer that has not reached its end: it clears `Canceled` and composes its tweens again, as `Seek` does.
7. A `Duration` that is negative or NaN counts as 0. Every finite timer completes, whatever its `Loop` and `LoopDelay`.
8. `ParticleSystem` rejects a non-finite step, a non-finite `Rate` and empty `Colors` with a clear exception.
9. `DeltaTime` is 0 at the first update after the timer begins, after a `Restart` and after a seek back.

**What does not change**
- `DeltaTime` still trails by one frame (CORE-TIMER-078 and its decision).
- A callback that seeks its own timeline still ends the frame's child loop, as "Child loops survive a callback unlinking a sibling" (CORE-ENGINE) says. A nested `Engine.Step` from a callback ticks every timer once and stays as it is.
- `Resume()` on a timer that completed at its end still plays nothing.
- `Alternate()` on a finite alternating timer with an even iteration count still keeps its `Reversed` flag (CORE-TIMER-042).
- No public API is added.

## Decisions

**An infinite timer always flips its flag and mirrors its elapsed time.**
- `Reversed` flips and the playhead goes to `IterationDuration − elapsed` in the current iteration, whatever `Alternate` says.
- Reason: flipping the direction and mirroring the elapsed time cancel out on screen, on odd and even iterations and under a playback ease. The parity of the iterations that fit in 1e12 ms means nothing to a timer that never gets there.
- It seeks directly instead of through the `IterationProgress` setter, so an infinite timer no longer fires `OnPause` when turned round while playing. A finite one never did.
- Rejected: keeping upstream's parity rule and only choosing an odd count, which would still jump on odd iterations.

**A finite timer mirrors around `Duration`.**
- Reason: `Duration` holds the loop delays that `IterationDuration × IterationCount` leaves out. Without a loop delay the result is unchanged.
- A flip inside a loop delay of a timer that does not alternate still changes the held value, since the gap holds an iteration's end forwards and its start backwards. This goes in the edge cases.

**A render notices moves, not renders.**
- An internal counter on the timer goes up in `Seek`, `Reset` and `Revert`. A render reads its own and its parent's before the callbacks, and stops when either has changed after one.
- Reason: everything the render still holds (the clamped time, whether the end was reached, the previous iteration) describes the playhead it had before. Counting only playhead controls leaves `Refresh`, `Stretch`, `Add` and the `Loop` setter in callbacks working as today: they render internally but do not move the playhead.
- Rejected: reading the end condition again after `OnUpdate`, which fixes `Restart` but not `Complete`, and still writes old values after `OnBegin` or `OnLoop`. Also deferring the control to the next frame, which would make `CurrentTime` stale right after `Seek`.

**A nested `Complete()` is ignored rather than documented.**
- Reason: `if (condition) timer.Complete()` in `OnUpdate` is the obvious way to end early, and the condition still holds in the update that `Complete` itself fires. A stack overflow cannot be caught.
- Rejected: muting `OnUpdate` during `Complete`, since the last update is where a value driven by `OnUpdate` reaches its end.

**A seek remembers that it will resume, and a pause clears it.**
- Reason: a seek marks the timer paused while it renders, so `Pause` from its callbacks saw nothing to do. `Complete` clears it without `OnPause` (CORE-TIMER-074).
- Rejected: leaving `Paused` false during a seek. A timeline tells an engine tick from a seek by it.

**`Resume` revives before the end only.**
- Reason: a canceled timer outside composition writes a property without anything able to stop it, and "a canceled timer is never linked into its engine" is an invariant. Reviving at the end would compose a finished animation over whatever plays there now.
- Rejected: making `Resume` on a canceled timer do nothing. It plays today, and `Loop` raised after completion then `Resume` is a sensible call.

**A negative duration counts as 0.**
- Reason: `Stretch` already treats 0 or less as a setter (CORE-TIMER-054), and a computed duration that slips below 0 means "at once".
- Rejected: throwing. A function-based duration would then throw from inside a build, for one target of many.

**The last iteration is counted, not divided out.**
- A finite timer at its end is in iteration `IterationCount − 1`, and before it never past that.
- Reason: dividing `Duration` by the iteration duration gives the wrong count when `LoopDelay` is negative or the duration is zero, and the timer then never completes. A negative `LoopDelay` keeps a meaning: iterations cut short, the last one whole.
- Rejected: rejecting a negative `LoopDelay`.

**Particle numbers are checked where they enter.**
- Colors and `Rate` throw in the constructor, the step in `Step`.
- Reason: the constructor already checks its other numbers (CORE-PARTICLES-046), and an exception there names the caller, where one from a scene's step comes from the render thread.
- `Step` also rejects positive infinity. It does not hang today, but it ends every particle and leaves the path's clock infinite.
- Rejected: capping the spawns of one long step. It would change the random draws of long finite steps, and no real step is long enough to matter.

**`DeltaTime` starts over when the playhead does.**
- Beginning resets its base to the playhead at that moment, and a seek back moves the base with it. This covers `Restart`, a delay and each pass of a timeline's child.
- A seek forward still counts as movement.
- Reason: extends "`DeltaTime` is measured on the timer's own playhead from the start". Whatever steps by it should not jump back.
- Rejected: clamping it at 0. A child in a timeline playing backwards has a rightly negative one.

## Spec changes

**CORE-TIMER** (`timer.md`)
- 006: "…clamped to ±1e12, and 1e-11 when that is not above 0 or is NaN."
- 016 stays. Add: "While a finite timer plays, its iteration index shall never pass `IterationCount − 1`, and at its end shall be that, so it completes whatever its `LoopDelay`."
- 041: "`Alternate()` shall flip the playback direction in place without changing the rendered value: a finite timer seeks to `Duration − CurrentTime`, an infinite one mirrors its elapsed time inside the current iteration, and both rebase their start time; it shall not resume a paused timer or fire `OnPause`."
- 042: add "finite" before "alternating timer".
- 037: add "a canceled timer short of its end shall first be revived, as `Seek` revives it".
- 039: "…and leave the timer playing or paused as it was, unless it reached its end or a callback paused, canceled or reverted it."
- 078: "A timer's `DeltaTime` shall be 0 at the first update after it begins, after a `Reset` or `Restart`, and after a seek back, and at every other update the time its playhead moved in the frame before."
- Add: "When `Duration` is negative or NaN, the timer shall play as one of zero duration."
- Add: "When `Complete` is called from a callback fired by the same `Complete`, it shall do nothing."
- Invariants: "`Completed` implies `Paused`…" and "A canceled timer is never linked…" now hold; keep them.
- Edge cases: a flip inside a loop delay (above).
- Provenance: `Alternate` on infinite and loop-delayed timers, `Resume` of a canceled timer, and the stopped render differ from upstream 4.5.0, which has all three bugs.
- Extend the "`DeltaTime` is measured…" decision.

**CORE-CALLBACKS** (`callbacks.md`)
- Add: "When a callback moves the playhead of its timer, or of the timeline it plays in, the render that fired it shall write, fire and complete nothing more."
- Delete the edge case "`Complete()` on a playing timer fires `OnComplete` and then `OnPause`"; CORE-TIMER-074 says otherwise and is tested.

**CORE-ANIMATION** (`animation.md`)
- Add: "When a tween's duration is negative or NaN, it shall count as 0."

**CORE-PARTICLES** (`particles.md`)
- 046: also throws `ArgumentOutOfRangeException` when `Rate` is not finite, and `ArgumentException` when `Colors` is empty.
- 047: "…for a `dt` that is negative or not finite; a `dt` of 0 is valid."

## Tasks

Tasks 1 to 4 share `Timer.cs`, `Renderer.cs`, `timer.md` and their tests, so they are one item. Task 5 stands alone.

1. **Turning round** (`Timer.Alternate`). `ControlsTests`:
   - `AlternatingAnInfiniteTimerKeepsTheRenderedValue`: a theory over `Alternate`, durations 300 and 1000, `LoopDelay` 0 and 500, and an even and an odd iteration.
   - `ReversingAnInfiniteAlternatingTimerPlaysBackwards`.
   - `AlternatingALoopedTimerWithALoopDelayKeepsTheRenderedValue`: `Loop` 1 and 2.
   - `AlternatingAPlayingInfiniteTimerFiresNoOnPause`.
2. **Moves from callbacks** (`Renderer.Render`, `Renderer.Tick`, `Timer.SeekTime`, `Reset`, `Revert`, `Complete`, `PauseTimer`). `CallbacksTests`:
   - `RestartingInTheLastUpdatePlaysAgain`, for a timer, an animation and a timeline, with `Restart` and `Seek(0)`: no `OnComplete` until the second end.
   - `SeekingInOnBeginOrOnLoopWritesNothingMoreInThatRender`.
   - `RestartingATimelineInItsUpdateFiresNoOnLoop`.
   - `CompletingInAnUpdateCompletesOnce`: an unguarded condition; `Completed` true, one `OnComplete`, a later `Then` resolved; also a child completing its timeline.
   - `PausingCancelingOrRevertingInASeeksCallbackSticks`.
   - `SeekingAPlayingTimerToItsEndLeavesItPaused`.
   - `AllocationTests` stay green.
3. **Resume revives** (`Timer.Resume`).
   - `ControlsTests.ResumingACanceledTimerRevivesIt`.
   - `CompositionTests.AResumedAnimationGivesWayToANewerReplace`.
   - `TimingsTests.RaisingLoopAfterCompletionAndResumingPlaysTheExtraIterations`: not canceled while it plays.
4. **Durations, iterations and `DeltaTime`** (`Timer` constructor, `UpdateDuration`, `Animation` constructor, `Renderer.Render`). `TimingsTests`:
   - `ANegativeOrNaNDurationPlaysAsZero`: timer and animation, with and without a delay and a loop.
   - `ANegativeLoopDelayStillCompletes`: −30, −100 and −200 on 100 ms.
   - `AZeroDurationLoopedAnimationCompletes`.
   - `DeltaTimeIsNeverNegativeAfterARestartASeekBackOrADelay`.
5. **Particles** (`ParticleSystem` constructor and `Step`). `ParticleSystemTests`:
   - `ANonFiniteStepThrows`, `ANonFiniteRateThrows`, `EmptyColorsThrow`.
6. **CHANGELOG** entries. The two that change visible behavior are `Resume` clearing `Canceled` and the turn of infinite alternating timers. Remove the [CORE-TIMER] `DeltaTime` line from the backlog.

## Open questions

None.
