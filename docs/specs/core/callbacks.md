---
id: CORE-CALLBACKS
title: Callbacks and Then()
package: MonacoLabs.Presto
namespaces:
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto/Timer.cs
  - MonacoLabs.Presto/TimerParams.cs
  - MonacoLabs.Presto/Core/Renderer.cs
  - MonacoLabs.Presto/Animation.cs
  - MonacoLabs.Presto/AnimationParams.cs
  - MonacoLabs.Presto/Timeline.cs
  - MonacoLabs.Presto/TimelineParams.cs
  - MonacoLabs.Presto/PrestoDefaults.cs
  - MonacoLabs.Presto/DefaultsParams.cs
types: []
tests:
  - CallbacksTests
  - PromisesTests
  - TimelineCallbacksTests
  - AllocationTests
  - TimelinePlayheadTests
upstream:
  - src/core/render.js
  - src/timer/timer.js
  - tests/suites/callbacks.test.js
  - tests/suites/promises.test.js
depends:
  - CORE-TIMER
  - CORE-ENGINE
  - CORE-ANIMATION
  - CORE-TIMELINE
  - CORE-SCOPE
---

# Callbacks and Then()

## Purpose

Timers, animations and timelines report their progress through seven callbacks, `OnBegin`, `OnBeforeUpdate`, `OnRender`, `OnUpdate`, `OnLoop`, `OnPause` and `OnComplete`, and through `Then()`, the awaitable stand-in for upstream's promise. All of them fire from the tick (`Renderer`) or from a control on the timer (CORE-TIMER). This spec fixes when each fires, in what order, and when they are muted. Also specifies the callback properties of `TimerParams`, `AnimationParams`, `TimelineParams`, `PrestoDefaults`, `DefaultsParams` and `Timer`, and `Timer.Then`, `Timer.ThenOrCancel` and `Timer.GetAwaiter`.

## Requirements

### Assignment

- **CORE-CALLBACKS-001** — When a timer is constructed, each callback shall come from its parameters, or else from the defaults it inherits (its parent timeline's child defaults, otherwise its engine's `Defaults`) as they are at that moment.
  - Tests: `CallbacksTests.CallbacksComeFromTheParametersOrTheInheritedDefaultsAsTheyAreAtConstruction`
- **CORE-CALLBACKS-002** — When a callback property is assigned after creation, the timer shall use the new delegate from the next tick on.
  - Tests: `CallbacksTests.OnUpdateAssignedAfterCreationFiresOnTheNextTick`, `CallbacksTests.OnCompleteReplacedAfterCreationFiresTheNewCallback`
- **CORE-CALLBACKS-003** — Every callback shall receive the timer, animation or timeline it belongs to.
  - Tests: `PromisesTests.ThenOnTimer`, `TimingsTests.DelayShouldDelayTheStart`

### OnBegin

- **CORE-CALLBACKS-004** — When the playhead first moves past the delay, the timer shall fire `OnBegin` once, and fire it again only after the playhead has returned to the delay or before.
  - Tests: `CallbacksTests.OnBeginOnAnimation`, `CallbacksTests.OnBeginOnLoopedAnimation`
- **CORE-CALLBACKS-005** — A timeline child shall fire `OnBegin` and `OnComplete` only while its parent has begun and the playhead moves forwards.
  - Tests: `CallbacksTests.OnBeginOnTimeline`, `CallbacksTests.OnCompleteOnReversedTimelineShouldCompleteAndIgnoreChildren`

### OnBeforeUpdate, OnRender and OnUpdate

- **CORE-CALLBACKS-006** — On every tick that renders the timer with its playhead past the delay, the timer shall fire `OnBeforeUpdate` before writing its tweens and `OnUpdate` after.
  - Tests: `CallbacksTests.OnBeforeUpdateOnAnimation`, `CallbacksTests.OnUpdateOnAnimation`, `CallbacksTests.OnBeforeUpdateOnTimeline`, `CallbacksTests.OnUpdateOnTimeline`
- **CORE-CALLBACKS-007** — A timeline shall fire its own `OnBeforeUpdate` and `OnUpdate` before its children render on that tick.
  - Tests: `CallbacksTests.ATimelineFiresItsOwnUpdateCallbacksBeforeItsChildrenRender`
- **CORE-CALLBACKS-008** — An animation shall fire `OnRender` once on a tick on which, with its playhead past 0, at least one tween wrote a value to its target, after the writes and before `OnUpdate`.
  - Tests: `CallbacksTests.OnRenderOnAnimation`, `CallbacksTests.CallbacksOrderExecutionOnAnimation`
- **CORE-CALLBACKS-009** — A timeline shall fire `OnRender` after its children have rendered, on a tick on which any child rendered.
  - Tests: `CallbacksTests.OnRenderOnTimeline`
- **CORE-CALLBACKS-010** — When an animation is created with autoplay off and a tween with an explicit from value, it shall fire `OnRender` once during construction.
  - Tests: `CallbacksTests.OnRenderWithAutoplayFalse`
- **CORE-CALLBACKS-011** (inherited) — `OnRender` shall be fixed at construction; it has no public setter.
  - Tests: `CallbacksTests.OnRenderIsFixedAtConstruction`

### OnLoop

- **CORE-CALLBACKS-012** — When the playhead of a timer without children enters a new iteration, the timer shall fire `OnLoop` once.
  - Tests: `CallbacksTests.OnLoopOnAnimation`, `TimingsTests.RaisingLoopMidPlayExtendsDurationAndPlaysTheExtraIterations`
- **CORE-CALLBACKS-013** — When a timeline enters a new iteration, it shall first render the children the loop skipped to their end, firing their callbacks, then fire its `OnLoop`, then render its children for the new iteration.
  - Tests: `CallbacksTests.OnLoopOnTimeline`, `CallbacksTests.OnBeginAndOnCompleteOnLoopedTimeline`
- **CORE-CALLBACKS-014** — A zero-duration timer, animation or timeline shall never fire `OnLoop`.
  - Tests: `CallbacksTests.AllCallbacksButOnLoopTriggerOnZeroDurationAnimation`, `CallbacksTests.AllCallbacksButOnLoopTriggerOnZeroDurationTimeline`, `TimingsTests.AZeroDurationLoopedAnimationCompletes`

### OnPause

- **CORE-CALLBACKS-015** — When `Pause` pauses a playing timer, directly or through `Cancel`, `Revert`, `Scrub`, the `CurrentTime` setter or a replacing animation's composition, the timer shall fire `OnPause`.
  - Tests: `CallbacksTests.OnPauseOnTimer`, `CallbacksTests.OnPauseOnAnimationTweenOverride`, `CallbacksTests.OnPauseOnTimelineTweenOverride`
- **CORE-CALLBACKS-016** — The timer shall not fire `OnPause` when it is already paused, when it completes on its own, or when its engine pauses, freezes or hides.
  - Tests: `CallbacksTests.OnPauseOnTimer`, `CallbacksTests.OnPauseDoesNotFireWhenATimerCompletesOnItsOwn`, `EngineTimeTests.FreezingNeitherPausesNorFiresOnPause`

### OnComplete

- **CORE-CALLBACKS-017** — When the playhead reaches the end of the last iteration, the timer shall fire `OnComplete` once, and fire it again only after the playhead has moved back below the end.
  - Tests: `CallbacksTests.OnCompleteOnAnimation`, `CallbacksTests.OnCompleteOnLoopedAnimation`, `CallbacksTests.OnCompleteOnLoopedAlternateAnimation`
- **CORE-CALLBACKS-018** — A reversed timer shall fire `OnComplete` when its playhead reaches the end of its run, whatever direction the iterations played in.
  - Tests: `CallbacksTests.OnCompleteOnReversedAnimation`, `CallbacksTests.OnCompleteAfterCallingAnimationReverse`, `CallbacksTests.OnCompleteOnLoopedReversedAlternateAnimation`
- **CORE-CALLBACKS-019** — A timer whose `Loop` is infinite shall never fire `OnComplete`.
  - Tests: `TimingsTests.SettingLoopToInfiniteNeverCompletes`
- **CORE-CALLBACKS-020** — A timeline shall fire `OnComplete` after its children and its `OnRender`, once its time has reached its duration and every child has completed or it is running backwards.
  - Tests: `CallbacksTests.OnCompleteOnTimeline`, `CallbacksTests.OnCompleteOnTimelineWithAnimationsOfTheSameDurationAsTheTimeline`, `CallbacksTests.OnCompleteOnTimelineAfterCallingReverse`
- **CORE-CALLBACKS-021** — A zero-duration timeline child shall fire `OnComplete` when the parent, having begun, plays forwards past it, and again when the parent plays backwards over it after it completed.
  - Tests: `TimelineCallbacksTests.CallCallbacks`, `TimelineCallbacksTests.CallCallbacksMultipleTimesViaSeek`, `TimelineCallbacksTests.SeekDoesNotRefireACallItDoesNotCross`

### Order and muting

- **CORE-CALLBACKS-022** — Within one tick of an animation, callbacks shall fire in the order `OnBegin`, `OnLoop`, `OnBeforeUpdate`, `OnRender`, `OnUpdate`, `OnComplete`.
  - Tests: `CallbacksTests.CallbacksOrderExecutionOnAnimation`
- **CORE-CALLBACKS-023** — When a zero-duration timer, animation or timeline plays, it shall fire `OnBegin`, `OnBeforeUpdate`, `OnRender` (when it wrote), `OnUpdate` and `OnComplete` once each, synchronously, in the order of CORE-CALLBACKS-022 for a timer or animation; a timeline fires `OnUpdate` before its `OnRender` (CORE-CALLBACKS-007, -009).
  - Tests: `CallbacksTests.AllCallbacksButOnLoopTriggerOnZeroDurationAnimation`, `CallbacksTests.AllCallbacksButOnLoopTriggerOnZeroDurationTimeline`
- **CORE-CALLBACKS-024** — While a render is muted (`Seek` with `muteCallbacks`, `Complete(true)`, `Reset`, `Revert`, and the initial render of `Init`), no tick callback shall fire, but `Began` and `Completed` shall still update.
  - Tests: `CallbacksTests.MutedRendersFireNoCallbacksButStillUpdateBeganAndCompleted`
- **CORE-CALLBACKS-025** — A callback shall be able to pause, seek, reverse or alternate its own timer, and create other timers, from inside the tick.
  - Tests: `TimingsTests.DelayShouldDelayTheStart`, `ControlsTests.AlternateTheDirectionOfAnAnimation`, `EngineTests.InitialOffsetPositionShouldBeProperlyCalculatedOnColdStart`
- **CORE-CALLBACKS-046** — When a callback moves the playhead of its timer, or of the timeline it plays in, the render that fired it shall write, fire and complete nothing more; an `OnComplete` that has fired shall still complete `Then` (CORE-CALLBACKS-027).
  - Tests: `CallbacksTests.RestartingInTheLastUpdatePlaysAgain`, `CallbacksTests.SeekingInOnBeginOrOnLoopWritesNothingMoreInThatRender`, `CallbacksTests.RestartingATimelineInItsUpdateFiresNoOnLoop`, `CallbacksTests.CompletingInAnUpdateCompletesOnce`, `CallbacksTests.RestartingInOnCompleteStillResolvesThen`, `CallbacksTests.AChangeInACallbackThatIsNoMoveLetsTheRenderGoOn`, `TimelinePlayheadTests.ACallbackThatMovesThePlayheadOnThePointsTickIsNotPaused`
- **CORE-CALLBACKS-026** — Callbacks shall run synchronously on the thread that ticks the timer's engine.
  - Tests: `CallbacksTests.CallbacksRunSynchronouslyOnTheThreadThatTicksTheEngine`

### Then and await

- **CORE-CALLBACKS-027** — When `Then(callback)` is called on a timer that has not completed, it shall return a task that completes with the timer the next time the timer fires `OnComplete` unmuted, invoking `callback` synchronously just before.
  - Tests: `PromisesTests.ThenOnTimer`, `PromisesTests.ThenOnAnimation`, `PromisesTests.ThenOnTimeline`, `PromisesTests.AZeroDurationTimelineChildResolvesItsWaits`, `PromisesTests.AZeroDurationChildCompletedByABackwardsLoopResolvesItsWaits`, `EngineHiddenTests.AnAnimationStartedBeforeHidingCompletesAfterShowing`
- **CORE-CALLBACKS-028** — When `Then(callback)` is called on a completed timer, it shall invoke `callback` synchronously and return an already completed task.
  - Tests: `PromisesTests.ThenOnAnAlreadyCompletedTimerResolvesImmediately`
- **CORE-CALLBACKS-029** — The `Then` callbacks shall run after `OnComplete`.
  - Tests: `PromisesTests.ThenCallbacksRunAfterOnComplete`
- **CORE-CALLBACKS-030** (inherited) — When `Then` is called several times before completion, every call shall return the same task and every callback shall run, in registration order.
  - Tests: `PromisesTests.SeveralThenCallsShareOneTaskAndRunEveryCallbackInOrder`
- **CORE-CALLBACKS-031** — Once a timer has resolved, a `Then` after `Restart` shall return a new task that completes at the next completion.
  - Tests: `PromisesTests.ARestartedTimerResolvesANewThen`
- **CORE-CALLBACKS-032** — The task shall run its continuations asynchronously, so an `await` never resumes inside the tick.
  - Tests: `PromisesTests.ThenContinuationsNeverRunInsideTheTick`
- **CORE-CALLBACKS-033** — Awaiting a timer, animation or timeline directly shall behave as awaiting `Then()`.
  - Tests: `PromisesTests.AwaitATimer`, `PromisesTests.AwaitAnAnimation`
- **CORE-CALLBACKS-034** — A completion reached with callbacks muted, a `Cancel` (including one by composition replacing every tween) and a `Revert` shall leave a pending `Then` task incomplete.
  - Tests: `PromisesTests.CancelRevertAndAMutedCompleteLeaveAPendingThenIncomplete`, `PromisesTests.AnAnimationReplacedByCompositionLeavesItsThenIncomplete`
- **CORE-CALLBACKS-038** — When a `Then` callback throws, the task shall still complete with the timer, and the exception shall escape the tick as any callback's does.
  - Tests: `PromisesTests.AThrowingThenCallbackStillCompletesTheTask`
- **CORE-CALLBACKS-035** — On the default frame pump, `Then` shall resolve without any manual ticking.
  - Tests: `PromisesTests.ThenResolvesOnTheDefaultFramePump`

### ThenOrCancel

- **CORE-CALLBACKS-039** — When `ThenOrCancel` is called on a timer that has not completed, it shall return a task that completes with the timer when `Then` would resolve; a `Pause` leaves it pending.
  - Tests: `PromisesTests.ThenOrCancelCompletesWhenTheTimerCompletes`
- **CORE-CALLBACKS-040** — When the timer is canceled before that (`Cancel`, `Revert`, `Complete(true)`, replacement by composition, or its parent's cancel), the task shall complete as canceled.
  - Tests: `PromisesTests.ThenOrCancelIsCanceledByCancelRevertAndAMutedComplete`, `PromisesTests.ThenOrCancelIsCanceledWhenCompositionReplacesTheAnimation`, `PromisesTests.ThenOrCancelIsCanceledWhenTheParentTimelineIsReverted`
- **CORE-CALLBACKS-041** — When `ThenOrCancel` is called on a completed timer, it shall return an already completed task; on a canceled, uncompleted timer, an already canceled one.
  - Tests: `PromisesTests.ThenOrCancelOnACompletedOrCanceledTimerReturnsAtOnce`
- **CORE-CALLBACKS-042** — When the token is canceled first, the task shall complete as canceled and the timer shall keep playing.
  - Tests: `PromisesTests.TheTokenCancelsTheWaitButNotTheTimer`
- **CORE-CALLBACKS-043** — A canceled task shall stay canceled when the timer is revived; a later call shall return a new task.
  - Tests: `PromisesTests.ARevivedTimerKeepsItsCanceledTaskAndGivesANewOne`
- **CORE-CALLBACKS-044** — The task shall run its continuations asynchronously, and `Animation.ThenOrCancel` shall complete with the animation.
  - Tests: `PromisesTests.ThenOrCancelResumesOutsideTheTick`, `PromisesTests.ThenOrCancelCompletesWhenTheTimerCompletes`
- **CORE-CALLBACKS-045** — A `Cancel` with no pending `ThenOrCancel` shall allocate nothing.
  - Tests: `AllocationTests.CancelWithoutAPendingThenOrCancelAllocatesNothing`
- **CORE-CALLBACKS-047** — A `ThenOrCancel` pending when `OnComplete` fires shall complete once the callback returns or throws, also when the callback cancels, reverts, restarts or replaces the timer; one called after a restart in the callback shall wait for the next completion.
  - Tests: `PromisesTests.ThenOrCancelCompletesWhateverOnCompleteDoesToTheTimer`, `PromisesTests.ThenOrCancelAfterARestartInOnCompleteWaitsForTheNextRun`

### Defaults

- **CORE-CALLBACKS-036** — When a callback is set neither in the parameters nor in the inherited defaults, the timer shall fire nothing for it.
  - Tests: `CallbacksTests.UnsetCallbacksFireNothing`
- **CORE-CALLBACKS-037** — When `Then` is called without a callback, it shall only return the task.
  - Tests: `PromisesTests.AwaitATimer`

## Invariants

- `OnBegin` and `OnComplete` alternate with the playhead crossing the start and the end; neither fires twice for one crossing.
- `OnBeforeUpdate` and `OnUpdate` fire in pairs, unless a callback between them moves the playhead (CORE-CALLBACKS-046).
- At most one `Then` task is pending per timer, and it is cleared when it completes.

## Edge cases

- Setting `CurrentTime` on a playing timer fires `OnPause`, because the setter pauses, seeks and resumes.
- `OnRender` does not fire on a frame that writes only at time 0 or when every tween was skipped.
- A timer canceled by its engine after completing still reports `Completed`, so a later `Then` resolves at once.
- An exception from a callback escapes the tick; one from a `Then` callback skips the `Then` callbacks registered after it, and one from `OnComplete` leaves a pending `Then` incomplete, though `ThenOrCancel` completes.
- A timeline's `OnUpdate` sees its children in last frame's state, since they render after it.

## Threading and lifetime

- Callbacks run on the engine's tick thread (CORE-THREADING). `Then` and `ThenOrCancel` continuations are queued, never inline: awaiting from a thread with a synchronization context resumes there, otherwise on the thread pool.
- A pending `Then` task holds the timer only through the timer's own field; a timer dropped while pending leaves its awaiters waiting forever.

## Reduced motion

- Not affected: reduced forms fire the same callbacks; a form collapsed by `ReduceAll` completes at once and fires them synchronously (CORE-REDUCED).

## Allocation

- Firing callbacks allocates nothing beyond what the delegates do.
- `Then` allocates one `TaskCompletionSource` per pending completion, and `Task.FromResult` for a completed timer.
- `ThenOrCancel` allocates one task completion source per pending wait, shared by every call until the timer completes or is canceled, plus a `WaitAsync` task and its token registration per call given a token; a `Cancel` with none pending allocates nothing.

## Provenance

- `Then` returns a `Task<Timer>` with asynchronous continuations, and `GetAwaiter` makes timers awaitable, standing in for upstream's thenable so C# callers can `await` (see "Every timer is awaitable" and "`Then()` completes asynchronously").
- Several `Then` calls before completion share one task and all run their callbacks; upstream overwrites its resolver on each call, so only the last promise resolves. This follows from keeping one pending task per timer; no decision records it.
- A zero-duration child of a timeline resolves `Then` when it fires `OnComplete`, like any other timer; upstream fires the callback without resolving the promise, so an `await` on such a child never resumed.
- Callbacks are null when unset, not upstream's `noop`, since a nullable delegate needs no placeholder; nothing fires either way.

## Decisions

- **Every timer is awaitable.** Every `Timer` has `GetAwaiter` as well as `Then()`, and `Animation` narrows both to itself. Reason: `Then` gives a task to chain or store, `await timer` reads as waiting for it to finish, and the narrowing on `Animation` keeps the awaited result typed without a cast.
- **A render notices moves, not renders.** An internal counter on the timer goes up in `Seek`, `Reset` and `Revert`, and so in `Restart` and `Complete`; a render reads its own and its parent's before the callbacks, and stops when either has changed after one. Reason: everything the render still holds (the clamped time, whether the end was reached, the previous iteration) describes the playhead it had before. Counting only playhead controls leaves `Refresh`, `Stretch`, `Add` and the `Loop` setter in callbacks working, since they render internally but do not move the playhead. Rejected: reading the end condition again after `OnUpdate`, which fixes `Restart` but not `Complete` and still writes old values after `OnBegin` or `OnLoop`; deferring the control to the next frame, which would make `CurrentTime` stale right after `Seek`.
- **An interrupted timer never resolves `Then`.** `Cancel`, `Revert` and a muted completion leave the pending task incomplete, as upstream's promise does. Reason: under `Replace` composition, interruption is routine, and the code after an `await` (hide the panel once it has faded out) is usually wrong once a newer animation owns the target; leaving it unrun keeps the screen right, as Flutter's `TickerFuture` does. Rejected: completing normally (runs that code anyway); a canceled task (every `await` in an `async void` handler would crash on a double-click). Code that must not hang uses `ThenOrCancel`.
- **A throwing `Then` callback still completes the task.** `Finish` sets the result in a `finally`. Reason: every caller shares one task, so faulting it with one caller's exception would throw at everyone's `await`, and leaving it incomplete hung them all.
- **`ThenOrCancel` is a separate, opt-in method.** Reason: `Then` keeps hanging on interruption (above), so code that must not hang asks for cancellation by name, as Flutter's `TickerFuture.orCancel` does. Rejected: `Then(CancellationToken)`, which reads as "cancel my wait" and hides that interruption also cancels; a `ThenOptions` record, too heavy for one flag; a `Task<bool>` "ended" wait, which never throws but cannot join `Task.WhenAll` failure handling or `OperationCanceledException` filters. The bridge handles carry it too, with the same semantics, each in its own spec.
- **The token cancels the wait, not the timer.** Reason: the waiter owns its wait, and the timer belongs to whoever created it.
- **`ThenOrCancel` takes no callback.** Reason: `Then(callback)` exists for work that must run inside the tick, and this variant is for awaiting; a callback would raise the question of whether it runs on interruption.
- **An interruption ends the wait for good.** Once canceled, the task stays canceled even if the timer is revived, and a new call gives a new task; a paused timer keeps the task pending, so pass a token to bound that wait. Reason: a revived timer is a new run, and pause is not an interruption.
- **The variant is spelled `ThenOrCancel(CancellationToken cancellationToken = default)`.** Reason: it names Flutter's idiom and sits beside `Then` in completion lists. Rejected: `OrCancel()`, `Finished()`, `Then(ThenOptions)`.
- **The cancel hook sits on the cancel path.** `DetachTweens`, which every cancel goes through, cancels the pending wait, and `Finish` completes it. Reason: the render tick stays untouched, and a timer with no pending wait pays one field check.
- **`Finish` takes the pending wait off the timer before `OnComplete`.** Reason: the timer has completed by then, but a callback that reverted it, or started the next animation of the same property, canceled the wait. A wait asked for in the callback belongs to the run it starts. Rejected: a flag that keeps `DetachTweens` from canceling during the callback, which would end a restarted run's wait at once; completing the wait before `OnComplete`, which could resume an awaiter on another thread while the callback still runs.
- **`Then()` completes asynchronously.** The task is created with `RunContinuationsAsynchronously`, so an `await` never resumes inside the tick, and awaiting a non-UI engine's timer resumes on the thread pool. Reason: not recorded; implied, continuations must not run inside a tick.

## Non-goals

- No events or multicast subscription beyond the delegate itself (a caller can combine delegates).
- No cancellation of a pending `Then`; `ThenOrCancel` is the cancelable wait.

## Open items

None.
