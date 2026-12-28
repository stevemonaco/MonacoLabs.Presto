---
id: CORE-SCOPE
title: Scope and defaults
package: MonacoLabs.Presto
namespaces:
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto/Scope.cs
  - MonacoLabs.Presto/ScopeParams.cs
  - MonacoLabs.Presto/PrestoDefaults.cs
  - MonacoLabs.Presto/DefaultsParams.cs
  - MonacoLabs.Presto/IRevertible.cs
  - MonacoLabs.Presto/IReleasable.cs
types:
  - Scope
  - ScopeParams
  - PrestoDefaults
  - DefaultsParams
  - IRevertible
tests:
  - ScopeTests
  - EnginesTests
  - TimelinesTests
  - EngineTests
  - EasesTests
  - KeyframesTests
  - OriginTests
  - ReducedMotionTests
  - ImmediateRenderTests
  - SpringMomentumTests
upstream:
  - src/scope/scope.js
  - src/core/globals.js
  - tests/suites/scope.test.js
depends:
  - CORE-ENGINE
  - CORE-TIMER
  - CORE-ANIMATION
  - CORE-TIMELINE
  - CORE-ANIMATABLE
  - CORE-MOTIONVALUE
  - CORE-UTILS
  - CORE-REDUCED
  - CORE-DIAGNOSTICS
---

# Scope and defaults

## Purpose

`PrestoDefaults` holds the parameter values every timer and animation falls back to; each engine owns one, and `DefaultsParams` overrides it per timeline. `Scope`, initially ported from anime.js `createScope`, is a lifetime that everything constructed while it is current registers with, so one `Revert` undoes it all, with its own defaults in force while it executes and constructors that `Refresh` re-runs. `IRevertible` is the contract a scope reverts through. Bridge scopes tied to a control's lifetime build on this (see BRIDGE-HELPERS).

## Requirements

### PrestoDefaults

- **CORE-SCOPE-001** — A new `PrestoDefaults` shall hold the values listed under Defaults, plus an `out(2)` ease, a 1000 ms duration and `Replace` composition.
  - Tests: `EasesTests.DefaultEaseIsOutTwo`, `ScopeTests.AppliesScopedDefaultsToChildrenCreatedInside`
- **CORE-SCOPE-002** — A timer shall take each setting its params leave null (callbacks, `Loop`, `LoopDelay`, `Reversed`, `Alternate`, `Autoplay`, `FrameRate`, `PlaybackRate`, a numeric `Delay`) from its parent timeline's child defaults, or else its engine's `Defaults`, read once at construction.
  - Tests: `TimelinesTests.DefaultParametersAreInheritedByChildren`
- **CORE-SCOPE-003** — A plain timer shall not take `Duration` from the defaults (it is infinite unless set), and shall fall back to a 0 delay when the default `Delay` is function-based.
  - Tests: `ScopeTests.APlainTimerTakesNoDurationAndNoFunctionBasedDelayFromTheDefaults`
- **CORE-SCOPE-004** — An animation shall additionally take `Duration`, `Delay`, `Ease`, `PlaybackEase`, `Composition`, `ImmediateRender`, `PreserveVelocity`, `Modifier` and `OnRender` from the same defaults when its params leave them null.
  - Tests: `ScopeTests.AppliesScopedDefaultsToChildrenCreatedInside`, `ImmediateRenderTests.AScopesDefaultsApplyToWhatItCreates`, `SpringMomentumTests.AScopesDefaultAppliesToWhatItCreates`
- **CORE-SCOPE-005** — Changing a `PrestoDefaults` member shall affect only timers constructed afterwards.
  - Tests: `ScopeTests.ChangingADefaultAffectsOnlyTimersCreatedAfterwards`
- **CORE-SCOPE-006** — When the engine's time unit changes, the engine shall rescale a numeric default `Duration` to the new unit (see CORE-ENGINE).
  - Tests: `EngineTests.ChangingTheTimeUnitShouldAffectDurationValues`
- **CORE-SCOPE-007** — A new engine shall start from a `with` copy of `Presto.Defaults`, after which the two change independently.
  - Tests: `EnginesTests.DefaultsStartAsACopyOfTheMainEnginesAndThenDiverge`
- **CORE-SCOPE-008** — Percentage-based keyframes shall span the engine's default duration, not the parent timeline's merged one.
  - Tests: `KeyframesTests.PercentageKeyframesSpanTheEngineDefaultDurationAndNotTheParentTimelines`

### DefaultsParams

- **CORE-SCOPE-009** — When a timeline is given `Defaults`, it shall build its children's defaults once, at construction, as a copy of its engine's defaults with every non-null `DefaultsParams` member replacing the engine's value.
  - Tests: `TimelinesTests.DefaultParametersAreInheritedByChildren`
- **CORE-SCOPE-010** — When a timeline is given no `Defaults`, its children shall read the engine's defaults instance itself, as it stands when each child is added.
  - Tests: `ScopeTests.ATimelineWithoutDefaultsReadsTheEngineDefaultsAsEachChildIsAdded`
- **CORE-SCOPE-011** — A child's own params shall override the timeline's defaults member by member.
  - Tests: `TimelinesTests.DefaultParametersAreInheritedByChildren`
- **CORE-SCOPE-012** (inherited) — `DefaultsParams` shall carry no reduced-motion flags; the merged copy keeps the engine's flags, and animations read `ReduceAll` from their engine's defaults in any case (CORE-REDUCED).
  - Tests: `ScopeTests.TimelineDefaultsCarryNoReducedMotionFlagsAndKeepTheEngines`

### Scope creation

- **CORE-SCOPE-013** — A scope shall bind to `Engine.Current` at construction and register itself with that engine's current scope, if any.
  - Tests: `ScopeTests.RevertsNestedScopes`, `EnginesTests.ScopeExecuteMakesItsOwnEngineAmbientOutsideAMakeCurrentBlock`
- **CORE-SCOPE-014** — A scope shall keep `ScopeParams.Root` as given, null by default; the core never reads it.
  - Tests: `ScopeTests.KeepsTheRootItIsGiven`
- **CORE-SCOPE-015** — When `ScopeParams.Defaults` is set, the scope's `Defaults` shall be a `with` copy of its engine's defaults at construction, mutated by that action, leaving the engine's defaults unchanged.
  - Tests: `ScopeTests.AppliesScopedDefaultsToChildrenCreatedInside`, `ReducedMotionTests.AScopeKeepsItsOwnFlags`
- **CORE-SCOPE-016** — When `ScopeParams.Defaults` is null, the scope's `Defaults` shall be its engine's defaults instance itself, so changes through either are seen by both.
  - Tests: `ScopeTests.AScopeWithoutDefaultsSharesTheEngineInstance`

### Execute

- **CORE-SCOPE-017** — `Execute` shall run `callback` with this scope as its engine's current scope, the scope's `Defaults` as the engine's `Defaults` and its engine as `Engine.Current`, and return the callback's result.
  - Tests: `ScopeTests.AppliesScopedDefaultsToChildrenCreatedInside`, `EnginesTests.ScopeExecuteMakesItsOwnEngineAmbientOutsideAMakeCurrentBlock`
- **CORE-SCOPE-018** — `Execute` shall change only its own engine's current scope and defaults, leaving every other engine's alone.
  - Tests: `EnginesTests.ScopeExecuteSwapsOnlyItsOwnEnginesDefaults`
- **CORE-SCOPE-019** (inherited) — When `Execute` returns or throws, it shall restore the previous current scope, defaults and ambient engine, and let the exception propagate.
  - Tests: `ScopeTests.RestoresTheGlobalsWhenTheCallbackThrows`
- **CORE-SCOPE-020** — A nested `Execute` of another scope shall restore the outer scope as current when it ends.
  - Tests: `ScopeTests.ANestedExecuteRestoresTheOuterScope`

### Registration

- **CORE-SCOPE-021** — Every timer, animation, animatable, scope, and time-driven or velocity-tracked `MotionValue` (`Spring`, `Lag`, `Trail`, `VelocityOf`) constructed while a scope is its engine's current scope shall register with it.
  - Tests: `ScopeTests.RevertsEverythingCreatedInside`, `ScopeTests.RevertsNestedScopes`, `ScopeTests.RevertingAScopeDisposesTimeDrivenMotionValuesCreatedInsideIt`
- **CORE-SCOPE-022** — `Register` shall record a timer's scope in its diagnostics when diagnostics are enabled (CORE-DIAGNOSTICS).
  - Tests: `OriginTests.TheScopeIsRecorded`
- **CORE-SCOPE-023** — While `AddOnce` or `KeepTime` executes, registrations shall go to the scope's once-list, which `Refresh` does not revert; exiting `AddOnce` or `KeepTime` shall restore the previous registration list, and `Add` and `Refresh` shall register into the regular list while they run and restore the previous list on exit.
  - Tests: `ScopeTests.AnimationsAfterAddOnceAreRevertedOnRefresh`, `ScopeTests.KeepTimeRestoresOnceAndRunsInsideExecute`
- **CORE-SCOPE-054** — A registration shall prune its list only when the list's count reaches its threshold, which starts at 32, becomes the larger of 32 and twice the entries kept after each prune, and returns to 32 when `Revert` or `Refresh` clears the list.
  - Tests: `ScopeTests.RegisteringAtPowerOfTwoBoundaryDoesNotPruneOnEveryCall`, `ScopeTests.CompletedAnimationsStayRegistered`, `ScopeTests.ClearingAListReturnsItsPruneThresholdToTheFirst`
- **CORE-SCOPE-024** — When a prune runs, the scope shall drop each canceled root animation, completed or not, with no bridge revert hook, whose every captured original value it can hand to a later registered animation of the same target and property, and hand them over.
  - Tests: `ScopeTests.ReplacedAnimationsDoNotAccumulateAndRevertStillRestoresTheOriginal`, `ScopeTests.ReAnimatingATargetThatFinishesEachTimeStaysBounded`
- **CORE-SCOPE-056** — An original captured for a property `ImmediateRender` false kept from being written shall need no handover, and an animation still waiting shall restore an original handed to it.
  - Tests: `ImmediateRenderTests.AScopeLeavesAPropertyAloneThatNoAnimationWrote`, `ImmediateRenderTests.AScopeRestoresTheOriginalAWaitingAnimationInheritedFromAPrunedOne`
- **CORE-SCOPE-025** — Pruning shall keep a completed animation that holds an original no later animation can take, so its targets are still restored on revert.
  - Tests: `ScopeTests.CompletedAnimationsStayRegistered`
- **CORE-SCOPE-048** — A registered entry shall be released when reverting it again would restore nothing: a timer reverted and not revived since, a canceled and paused timer with no tweens, no children, no revert hook and no scrub or settle running, an animatable after its `Revert`, a `MotionValue` after its `Dispose`, a nested scope reverted with nothing registered or added since, or a library revertible after its own `Revert` and until it is used again (a compositor animation driving its visual again, `Enable`, a re-split).
  - Tests: `ScopeTests.RevertedTimersArePrunedAndNotRevertedAgain`, `ScopeTests.AReusedPrunedNestedScopeIsRevertedByItsParent`, `ScopeTests.RevertingAScopeDisposesTimeDrivenMotionValuesCreatedInsideIt`
- **CORE-SCOPE-049** — `Revert` and `Refresh` shall skip released entries.
  - Tests: `ScopeTests.RevertDoesNotRewriteAValueSetAfterTheAnimationsOwnRevert`, `ScopeTests.RevertedTimersArePrunedAndNotRevertedAgain`
- **CORE-SCOPE-050** — When a prune runs, the scope shall drop every released entry.
  - Tests: `ScopeTests.RevertedTimersArePrunedAndNotRevertedAgain`
- **CORE-SCOPE-051** — When a prune runs, the scope shall drop a canceled timeline together with its child animations when each child is registered after it and is released or can hand over its originals.
  - Tests: `ScopeTests.ReplayedTimelinesInsideAScopeStayBounded`
- **CORE-SCOPE-052** — When a timer or scope dropped by a prune is revived (`Reset`, `Seek`, `Restart`, `Resume` or `Play`) or used again (`Register`, `Add`, `AddOnce`, `KeepTime`), or a library revertible dropped by a prune is used again (a compositor animation driving its visual again, `Enable`, a splitter's `Refresh`), it shall register again with the scope that dropped it, unless that scope has since cleared the list by `Revert` or `Refresh`.
  - Tests: `ScopeTests.ARevivedPrunedTimerIsRevertedByItsScope`, `ScopeTests.AReusedPrunedNestedScopeIsRevertedByItsParent`, `ScopePruningTests.ABridgeRevertibleRevivedAfterAPruneIsRevertedByItsScope`, `ScopePruningTests.ABridgeRevertibleRevivedAfterItsScopeRevertedIsNotTakenBack`
- **CORE-SCOPE-053** — An `IRevertible` from outside the library shall never be released.
  - Tests: `ScopeTests.ARevertibleFromOutsideTheLibraryIsNeverPruned`

### Constructors and methods

- **CORE-SCOPE-026** — `Add(constructor)` shall store the constructor, run it at once inside `Execute`, keep any cleanup it returns, and return the scope.
  - Tests: `ScopeTests.RevertsEverythingCreatedInside`, `ScopeTests.RefreshRevertsThenReRunsTheConstructors`
- **CORE-SCOPE-027** — `Add(name, method)` shall store in `Methods[name]` a wrapper that runs `method` inside `Execute`, replacing any method of that name.
  - Tests: `ScopeTests.RunsMethodsInsideTheScope`
- **CORE-SCOPE-028** — `AddOnce` shall run its constructor inside `Execute` the first time its position is reached and skip it on every later pass, positions being counted from 0 per `Refresh`.
  - Tests: `ScopeTests.AddOnceRunsOnceAcrossRefreshes`
- **CORE-SCOPE-029** — A cleanup returned by an `AddOnce` constructor shall run on `Revert` only.
  - Tests: `ScopeTests.AddOnceCleanupsAndTimersAreLeftByRefreshAndUndoneByRevert`
- **CORE-SCOPE-030** — `KeepTime` shall, the first time its position is reached, wrap `constructor` with `Utils.KeepTime`, run it inside `Execute` and return its timer; on later passes it shall call the stored wrapper inside `Execute`, which reverts the previous timer and hands its iteration and progress to the new one.
  - Tests: `ScopeTests.KeepTimeKeepsThePlaybackPositionAcrossARefresh`, `ScopeTests.KeepTimeRestoresOnceAndRunsInsideExecute`

### Refresh and revert

- **CORE-SCOPE-031** — `Refresh` shall, inside `Execute`, revert the registered revertibles newest first, run the stored cleanups newest first, clear both, then re-run every `Add` constructor in order, keeping their new cleanups.
  - Tests: `ScopeTests.RefreshRevertsThenReRunsTheConstructors`
- **CORE-SCOPE-032** — `Refresh` shall leave once-registered revertibles and once cleanups in place.
  - Tests: `ScopeTests.AddOnceCleanupsAndTimersAreLeftByRefreshAndUndoneByRevert`
- **CORE-SCOPE-033** — `Revert` shall revert the revertibles newest first, run the cleanups newest first, then do the same for the once-lists, and return the scope.
  - Tests: `ScopeTests.RevertsEverythingCreatedInside`
- **CORE-SCOPE-034** — `Revert` shall then clear every list, the stored constructors, the once position, `Methods` and `Data`, so a later `Refresh` re-runs nothing.
  - Tests: `ScopeTests.RevertClearsTheConstructorsMethodsAndData`
- **CORE-SCOPE-035** — Reverting a scope shall revert the scopes registered with it, and through them what they created.
  - Tests: `ScopeTests.RevertsNestedScopes`
- **CORE-SCOPE-036** — A scope shall stay usable after `Revert`: later `Add` calls register and run as on a new scope.
  - Tests: `ScopeTests.AReusedPrunedNestedScopeIsRevertedByItsParent`, `ScopeTests.AScopeStaysUsableAfterRevert`
- **CORE-SCOPE-037** — The scope shall revert any `IRevertible` passed to `Register`, not only the core types.
  - Tests: `ScopeTests.RevertsAnyRegisteredRevertible`

### Defaults

- **CORE-SCOPE-038** — When `PlaybackRate` is not set, a new `PrestoDefaults` shall hold 1.
  - Tests: `ScopeTests.ANewPrestoDefaultsHoldsThePlainTimerChoices`
- **CORE-SCOPE-039** — When `FrameRate` is not set, a new `PrestoDefaults` shall hold 240.
  - Tests: `ClockTests.FpsHigherThanDefaultFrameRateRaisesDefault`
- **CORE-SCOPE-040** — When `Loop` is not set, a new `PrestoDefaults` shall hold 0 (one iteration).
  - Tests: `ScopeTests.ANewPrestoDefaultsHoldsThePlainTimerChoices`
- **CORE-SCOPE-041** — When `Reversed` and `Alternate` are not set, a new `PrestoDefaults` shall hold false for both.
  - Tests: `ScopeTests.ANewPrestoDefaultsHoldsThePlainTimerChoices`
- **CORE-SCOPE-042** — When `Autoplay` is not set, a new `PrestoDefaults` shall hold true.
  - Tests: `ScopeTests.ANewPrestoDefaultsHoldsThePlainTimerChoices`
- **CORE-SCOPE-055** — When `ImmediateRender` is not set, a new `PrestoDefaults` shall hold true.
  - Tests: `ScopeTests.ANewPrestoDefaultsHoldsThePlainTimerChoices`
- **CORE-SCOPE-057** — When `PreserveVelocity` is not set, a new `PrestoDefaults` shall hold false.
  - Tests: `ScopeTests.ANewPrestoDefaultsHoldsThePlainTimerChoices`
- **CORE-SCOPE-043** — When `Delay` and `LoopDelay` are not set, a new `PrestoDefaults` shall hold 0 for both.
  - Tests: `ScopeTests.ANewPrestoDefaultsHoldsThePlainTimerChoices`
- **CORE-SCOPE-044** — When `PlaybackEase` is not set, a new `PrestoDefaults` shall hold null, so playback is not eased.
  - Tests: `ScopeTests.ANewPrestoDefaultsHoldsThePlainTimerChoices`
- **CORE-SCOPE-045** — When `Modifier` is not set, a new `PrestoDefaults` shall hold the identity function.
  - Tests: `ScopeTests.ANewPrestoDefaultsHoldsThePlainTimerChoices`
- **CORE-SCOPE-046** — When the callbacks are not set, a new `PrestoDefaults` shall hold null for each.
  - Tests: `ScopeTests.ANewPrestoDefaultsHoldsThePlainTimerChoices`
- **CORE-SCOPE-047** — When `parameters` is not given, the `Scope` constructor shall behave as with an empty `ScopeParams`.
  - Tests: `ScopeTests.AScopeWithoutParametersBehavesAsWithEmptyParams`

## Invariants

- Outside `Execute`, an engine's current scope and defaults are what they were before the outermost `Execute` began.
- A registered revertible is reverted at most once per `Revert` or `Refresh` pass, newest first.

## Edge cases

- A scope created inside another scope's `Execute` but on a different engine registers with that engine's current scope, not the outer one.
- Calling `Methods[name]` after `Revert` throws `KeyNotFoundException`: the dictionary has been cleared.
- `AddOnce` and `KeepTime` positions are counted by call order; a refresh that reaches them in a different order pairs them with the wrong stored constructors.
- `Execute` with a scope whose `Defaults` share the engine's instance swaps nothing observable.

## Threading and lifetime

- A scope and its engine share one thread; `Execute`, `Refresh` and `Revert` must run on it (CORE-THREADING).
- A scope holds what it must restore until `Revert`: a completed animation whose original no later animation takes over is held even when its targets are gone for good; create such animations outside the scope, or revert them when their target leaves (a host may do this on detach, BRIDGE-HELPERS). It is not released by the engine.
- A dropped timer, scope or library revertible holds a reference to the scope that dropped it until it registers again; a library revertible holds it through a weak side table, so the reference never keeps the revertible alive.
- A scope's defaults raise no change signal; only an engine's own instance does (CORE-REDUCED).

## Reduced motion

- Not affected directly. `ReducedMotion` and `ReduceAll` are `PrestoDefaults` members, so a scope with its own defaults has its own flags (CORE-REDUCED).

## Allocation

- Not on the tick path. Registration is amortized constant time; a list is pruned first at 32 entries, then each time it reaches `Math.Max(32, kept * 2)`, `kept` being what the last prune left (CORE-SCOPE-054). Re-registration adds a null check to reviving and resuming a timer.

## Provenance

- `Execute` restores the scope, defaults and ambient engine in a `finally`; upstream restores them only on return. Reason: a throwing callback would otherwise leave the scope's defaults and current scope installed on the engine.
- Media queries, `matches` and the `handleEvent` refresh are DOM-specific and not ported; the root is stored but not resolved from a selector or ref.
- Registration prunes released entries, and canceled animations and timelines, completed or not, whose originals later animations take over; upstream lets the list grow and reverts reverted entries again. Reason: retargeting repeatedly inside a scope (a live feed, hover in and out) grew its list without bound (Prune by released, not by finished).
- `Methods` take no arguments; upstream's take any. Reason not recorded.
- Cleanups receive no scope argument. Reason not recorded.
- `AddOnce`, `KeepTime`, `Add` and `Refresh` save and restore the once-registration flag in a `finally` block, and `KeepTime` runs its stored wrapper inside `Execute` on repeat passes; upstream leaves `this.once = true` after `addOnce`/`keepTime` until the next `add` and calls repeat `keepTime` wrappers outside `execute` (see "Once-registration is scoped to `AddOnce` and `KeepTime`").
- `Revert` returns the scope and is virtual, so a host scope can extend it.

## Decisions

- **The default ease is `out(2)`.** `PrestoDefaults.Ease` starts as `Eases.Out(2)`, not linear. Kept from upstream; no other reason recorded.
- **Timeline defaults: explicit ones are snapshotted, engine ones are read live.** A timeline given `Defaults` merges them over a copy of its engine's defaults at construction; one without reads the engine's defaults instance as each child is added (CORE-SCOPE-009, 010). Reason: explicit defaults are a value passed in, and engine defaults are global settings every animation reads when it is built.
- **A new `PrestoDefaults` holds the timer's plain choices.** Its timing values are the ones CORE-TIMER's "Unset timer parameters are the plain choices" gives, the modifier is the identity and no callback is set (CORE-SCOPE-038 to 047); `ImmediateRender` is true and `PreserveVelocity` false for the reasons CORE-ANIMATION gives. Reason: an unchanged engine then adds nothing to a call, so only the parameters a call sets change it.

- **Prune by released, not by finished.** An entry leaves the scope when reverting it would restore nothing, not when it completes. A canceled plain timer counts only once paused and with no bridge revert hook, scrub or settle left, since reverting it would end those. Reason: a completed animation still holds the original values `Revert` must write back (CORE-SCOPE-025), so pruning finished work would break the scope's one promise. Rejected: pruning completed animations outright; capping the list and reverting the oldest.
- **`Revert` skips released entries even when no prune has dropped them yet.** Reason: otherwise a scope's result would depend on whether its count had reached a prune threshold. Reverting an already reverted animation only writes stale originals over values the app has set since. Rejected: keeping upstream's re-revert, which makes the pruned and unpruned paths differ.
- **Each list prunes at a threshold that grows with what it keeps.** The regular list and the once-list each prune on reaching their own threshold, 32 at first and `Math.Max(32, kept * 2)` after each prune; clearing a list resets its threshold to 32 (CORE-SCOPE-054). Reason: registration is then amortized constant time however many entries that cannot be pruned stay active, and a reused scope prunes where a new one would instead of waiting to regrow to its old size. Rejected: pruning at every power-of-two count, which with `2^k - 1` entries kept ran a full prune on every registration.
- **The handover prune extends to completed animations.** Revert runs newest first, so the oldest original of a property is the one left written, whether the completed animation reverts itself or hands its original to its successor. Only root animations hand over; a timeline's children go with their timeline, and only when every child is registered after it. An animation with a bridge revert hook is never handed over, because its revert does more than write values. Reason: repeated retargeting that lets each animation finish (hover in, hover out) grew the list exactly as superseded retargeting did before CORE-SCOPE-024.
- **A dropped entry that comes back registers again with the scope that dropped it.** A timer or scope keeps a reference to the scope that dropped it and the list generation it was dropped from; `Revert` and `Refresh` start a new generation, so entries they cleared are not re-registered, as before. Resuming counts as reviving, since `Play` after a cancel resumes without a reset. Reason: any reverted timer can be revived (`Restart` after `Revert`), and a scope can be reused after `Revert` (CORE-SCOPE-036); without re-registration the parent's `Revert` would silently miss it.
- **Revived library revertibles rejoin through one hook.** `MarkPruned` keeps the prune mark of every revertible without a mark field of its own (anything but a timer or scope) in a static `ConditionalWeakTable`; an internal `Scope.Revived(IRevertible)` looks the mark up and calls `Rejoin`, and each revive site (`CompositorAnimation`, `TextSplitter.Refresh`, `Draggable.Enable`, `Transformable.Enable`) calls it on one line. The generation rule applies unchanged, so a scope reverted or refreshed in between doesn't take the revertible back; `LayoutTransition` keeps its displacement rule (`Rearm`). Reason: without it a revertible reused after its `Revert` and a prune escaped its scope's `Revert`; a side table costs no field and covers every type, future ones included, and the lookup allocates nothing. Rejected: a `PruneMark` field in every bridge type; leaving revived bridge revertibles out of their scope, as before.
- **Once-registration is scoped to `AddOnce` and `KeepTime`.** `AddOnce` and `KeepTime` route registrations to the once-list only while they execute, restoring the previous flag in a `finally` block; `Add` and `Refresh` force regular registration while they run and restore the previous flag on exit, and repeat `KeepTime` passes run inside `Execute` (CORE-SCOPE-023, 030). Reason: leaving the once flag set after `AddOnce`/`KeepTime` caused subsequent animations created in the same `Add` callback or via `Execute` to silently leak into the once-list and survive `Refresh`, and skipping `Execute` on repeat `KeepTime` passes dropped scoped defaults and registration. Rejected: upstream's sticky `this.once` flag and unwrapped repeat `keepTime` call.
- **"Released" is internal to the library.** Core and bridge revertibles report it through an internal interface; an `IRevertible` from outside the library is never released and stays until `Revert` (CORE-SCOPE-053). Reason: no consumer has asked, and a default interface member can add it later without a break. Rejected: a public `IRevertible.IsReleased` now.

## Non-goals

- Scopes do not auto-revert; tying one to a control's lifetime is the bridge's job (Explicit control scoping, BRIDGE-HELPERS).

## Open items

- None.
