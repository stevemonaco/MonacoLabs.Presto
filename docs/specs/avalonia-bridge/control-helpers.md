---
id: BRIDGE-HELPERS
title: Control helpers, typed builder methods, scopes and WhenDetached
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto.Avalonia/PrestoAvalonia.cs
  - MonacoLabs.Presto.Avalonia/AnimateExtensions.cs
  - MonacoLabs.Presto.Avalonia/AnimationBuilderExtensions.cs
  - MonacoLabs.Presto.Avalonia/PropertyBuilderExtensions.cs
  - MonacoLabs.Presto.Avalonia/PrestoKeys.cs
  - MonacoLabs.Presto.Avalonia/ControlScope.cs
  - MonacoLabs.Presto.Avalonia/ArrangeWait.cs
  - MonacoLabs.Presto.Avalonia/WhenDetached.cs
  - MonacoLabs.Presto.Avalonia/Targets/DetachTracker.cs
types:
  - PrestoAvalonia
  - AnimateExtensions
  - AnimationBuilderExtensions
  - PropertyBuilderExtensions
  - PrestoKeys
  - WhenDetached
tests:
  - TargetUtilsTests
  - AnimationBuilderBridgeTests
  - PrestoKeysTests
  - PropertyNamingTests
  - AnimatableBridgeTests
  - ControlScopeTests
  - AfterArrangeTests
  - ScopePruningTests
  - WhenDetachedTests
  - HostHookTests
  - StaggerLayoutTests
  - TargetAdapterTests
upstream:
  - src/utils/target.js
  - src/scope/scope.js
  - tests/suites/utils.test.js
  - tests/suites/scope.test.js
depends:
  - CORE-PRESTO
  - CORE-UTILS
  - CORE-BUILDER
  - CORE-ANIMATABLE
  - CORE-SCOPE
  - CORE-STAGGER
  - CORE-TIMER
  - CORE-TIMELINE
  - BRIDGE-INIT
  - BRIDGE-TARGETS
---

# Control helpers, typed builder methods, scopes and WhenDetached

## Purpose

The everyday C# surface of the bridge: `control.Animate(...)` and the other `AnimateExtensions`, the typed builder methods (`.X(320)`, `.Blur(4)`), which are the documented typed spelling of property keys, `PrestoAvalonia`'s `Get`/`Set`/`Remove` that install the bridge first, `CreateScope`, whose scope reverts with a control, `AfterArrange` that runs code once a control has a current size, and `WhenDetached`, which pauses or reverts animations whose controls leave the visual tree. Each entry point installs the bridge (BRIDGE-INIT) and resolves properties through BRIDGE-TARGETS.

## Requirements

### Get, Set, Remove

- **BRIDGE-HELPERS-001** — `PrestoAvalonia.Get`, `Set` and both `Remove` overloads shall call `EnsureInitialized` and then do what the core `Presto.Get`, `Presto.Set` and `Presto.Remove` do (CORE-UTILS), so shorthand names resolve even before anything else has installed the bridge.
  - Tests: `TargetUtilsTests.GetReadsBackAComposedTransformShorthand`, `TargetUtilsTests.RemoveStopsAnAnimationFromWritingATarget`
- **BRIDGE-HELPERS-002** — `Get` with a unit shall return the value converted to that unit as a string (`"0.25turn"` for a `Rotate` of 90).
  - Tests: `TargetUtilsTests.GetReadsBackAComposedTransformShorthand`
- **BRIDGE-HELPERS-003** — The `AvaloniaProperty` overloads of `Get`, `Remove` and `GetAnimations` shall act on the property's encoded key (BRIDGE-TARGETS-007).
  - Tests: `TargetUtilsTests.GetResolvesATypedProperty`, `TargetUtilsTests.RemoveStopsAnAnimationFromWritingATarget`, `TargetAdapterTests.GetAnimationsFiltersByAvaloniaProperty`
- **BRIDGE-HELPERS-004** — `Set` shall write the values at once at `Animation` priority and return an `Animation` whose `Revert` uncovers the values underneath.
  - Tests: `TargetUtilsTests.SetWritesAtAnimationPriorityAndRevertUncoversTheLocalValue`
- **BRIDGE-HELPERS-005** — `Remove` shall return the targets it removed tweens from and cancel animations left with no tweens, leaving the property at its last written value.
  - Tests: `TargetUtilsTests.RemoveStopsAnAnimationFromWritingATarget`

### Animate extensions

- **BRIDGE-HELPERS-006** — `target.Animate(parameters)` shall install the bridge and return `Presto.Animate(target, parameters)`, and a target-typed `new() { … }` argument shall bind to its `AvaloniaAnimationParams` overload.
  - Tests: `AnimationBuilderBridgeTests.TargetTypedParamsStillBindToTheParamsOverloads`, `TargetAdapterTests.NamedPropertiesAnimateToCompletion`
- **BRIDGE-HELPERS-007** — `target.Animate(builder)` shall install the bridge and animate a snapshot of the builder, even one built with core methods only.
  - Tests: `AnimationBuilderBridgeTests.AnimatingAControlWithACoreOnlyBuilderInstallsTheBridge`
- **BRIDGE-HELPERS-008** — `target.Animate(build)` shall animate exactly as the builder the lambda configures on a fresh `Presto.Build()`.
  - Tests: `AnimationBuilderBridgeTests.ALambdaAnimatesAsItsBuilderDoes`
- **BRIDGE-HELPERS-009** — `CreateAnimatable` shall install the bridge and return `Presto.CreateAnimatable(target, parameters)`.
  - Tests: `AnimatableBridgeTests.AnAnimatableDrivesTransformShorthandsAndABrush`
- **BRIDGE-HELPERS-010** (inherited) — The `Animatable` extensions `Set`, `Get` and `GetChannels` taking an `AvaloniaProperty` shall act on the property's encoded key, so a property declared by name is reached by its typed handle.
  - Tests: `PropertyNamingTests.AnAnimatableDeclaredByNameIsReadAndSetByHandle`

### Typed builder methods

- **BRIDGE-HELPERS-011** — Each named builder method shall add the property under the same key the string indexer uses, each one whose key `PrestoKeys` holds shall write that `PrestoKeys` key, and every overload of one name shall write that one key.
  - Tests: `AnimationBuilderBridgeTests.TypedMethodsWriteTheIndexerKeys`, `AnimationBuilderBridgeTests.EveryOverloadWritesTheSameKey`, `AnimationBuilderBridgeTests.EffectAndRevealOverloadsWriteTheSameKey`, `AnimationBuilderBridgeTests.ImageFilterOverloadsWriteTheSameKey`
- **BRIDGE-HELPERS-012** — The typed value overloads shall wrap their value as the indexer would (`TweenValue.Of`), `Background`/`Foreground`/`Fill`/`Stroke(Color)` as an immutable solid brush and `Draw(start, end)` as the invariant-culture string `"start end"`.
  - Tests: `AnimationBuilderBridgeTests.TypedValuesAreWrappedAsTheIndexerWouldWrapThem`, `AnimationBuilderBridgeTests.TypedEffectValuesAreWrappedAsTheIndexerWouldWrapThem`, `AnimationBuilderBridgeTests.BackgroundAnimatesToAColor`, `AnimationBuilderBridgeTests.FillAndStrokeAnimateAShapeAndTheRingsFill`
- **BRIDGE-HELPERS-013** — The image filter methods shall write the keys of the matching `PrestoImageBase` properties (BRIDGE-IMAGE).
  - Tests: `AnimationBuilderBridgeTests.ImageFilterMethodsWriteTheIndexerKeysAndValues`, `AnimationBuilderBridgeTests.AFilterMethodAnimatesEveryImageOnTheBase`
- **BRIDGE-HELPERS-014** — `Property(AvaloniaProperty, …)` shall write the property's encoded key, so it replaces a string-keyed tween of the same property.
  - Tests: `AnimationBuilderBridgeTests.ATypedPropertyReplacesAStringKeyedAnimationOfTheSameProperty`
- **BRIDGE-HELPERS-015** — The methods shall work on every `PropertyBuilder<T>`, keyframe frames included, and each shall call `EnsureInitialized`.
  - Tests: `AnimationBuilderBridgeTests.ShorthandsChainOnKeyframeFrames`
- **BRIDGE-HELPERS-016** — `AnimationBuilderExtensions.WhenDetached` shall set the builder's host-lifetime slot, which `ToParams` carries into the parameters.
  - Tests: `WhenDetachedTests.TheBuilderOverrideWinsOverTheDefault`

### PrestoKeys

- **BRIDGE-HELPERS-034** — `PrestoKeys` shall hold one key for every shorthand `AvaloniaObjectTargetAdapter` resolves before the property registry (the transform, effect, clip, mask and warp shorthands, `Draw`, `ScrollX` and `ScrollY`), one for each of the `Text` and `Data` pseudo-properties the typed builder methods write, and nothing else (see PrestoKeys names shorthands and pseudo-properties).
  - Tests: `PrestoKeysTests.HoldsOneKeyPerShorthandAndPseudoPropertyAndNothingElse`
- **BRIDGE-HELPERS-035** — Each shorthand key shall resolve on a target of the type it applies to and canonicalize to its own name; `Text` and `Data` shall resolve on a `TextBlock` and a `Path` (see Text and Data keys resolve by name).
  - Tests: `PrestoKeysTests.EachShorthandKeyResolvesOnItsTargetAndCanonicalizesToItsOwnName`, `PrestoKeysTests.TextAndDataResolveOnATextBlockAndAPath`
- **BRIDGE-HELPERS-036** — `PrestoKeys.Of(property)` shall return the key BRIDGE-TARGETS-007 encodes, and reading any `PrestoKeys` member shall not install the bridge.
  - Tests: `PrestoKeysTests.OfReturnsTheEncodedName`, `PrestoKeysTests.AccessingTheKeysDoesNotInstallTheBridge`
- **BRIDGE-HELPERS-037** — Every `PrestoKeys` key except the warp shorthands shall have a typed builder method of the same name writing that key (see The key-to-method check is a reflection test).
  - Tests: `PrestoKeysTests.EveryKeyButTheWarpShorthandsHasATypedBuilderMethod`

### Stagger

- **BRIDGE-HELPERS-017** — `PrestoAvalonia.Stagger` shall return the core stagger with `AutoGrid` on and each target's coordinates measured as the center of its laid-out bounds in its top level's coordinates, or its topmost ancestor's when it has no top level.
  - Tests: `StaggerLayoutTests.ComputesAutoGridFromLaidOutControlPositions`, `StaggerLayoutTests.StaggersFromAnElementOutsideTheTargetsOrFromItsPointInTheWindow`
- **BRIDGE-HELPERS-018** (inherited) — Visuals with no layout yet shall all measure at the origin.
  - Tests: `StaggerLayoutTests.ControlsWithoutALayoutShareTheOrigin`
- **BRIDGE-HELPERS-040** — A `StaggerFrom.Target` visual shall be measured as a target is, whether or not it is one and in whichever branch of the window it stands, and a `StaggerFrom.Point` shall be in the top level's coordinates.
  - Tests: `StaggerLayoutTests.StaggersFromAnElementOutsideTheTargetsOrFromItsPointInTheWindow`
- **BRIDGE-HELPERS-041** — When the `StaggerFrom.Target` visual is not attached under a top level as the stagger measures, the stagger shall throw an `ArgumentException` naming it, even when it is one of the targets. An origin that is not a visual follows CORE-STAGGER-044.
  - Tests: `StaggerLayoutTests.AnOriginOutsideTheVisualTreeThrows`

### Control scopes

- **BRIDGE-HELPERS-019** — `PrestoAvalonia.CreateScope(root, parameters)` shall return a `Scope` (CORE-SCOPE) with `Root` set to the control, whose defaults apply to what is created inside it.
  - Tests: `ControlScopeTests.AppliesScopedDefaultsToAnimationsCreatedInside`
- **BRIDGE-HELPERS-020** — When the root raises `DetachedFromVisualTree`, the scope shall revert everything created inside it, including for a root detached before its `Loaded` ran.
  - Tests: `ControlScopeTests.RevertsWhatWasCreatedInsideWhenTheRootIsDetached`, `ControlScopeTests.RevertsARootDetachedBeforeItEverLoads`
- **BRIDGE-HELPERS-021** (inherited) — Once the scope is reverted, by hand, by its detach or by an enclosing scope reverting it, it shall stop listening, so a later detach does nothing.
  - Tests: `ControlScopeTests.RevertingByHandMakesTheDetachANoOp`, `ControlScopeTests.RevertingAnEnclosingScopeMakesTheDetachANoOp`

### AfterArrange

- **BRIDGE-HELPERS-042** — `PrestoAvalonia.AfterArrange` shall run its action once, after the first layout pass following the call in which the control has a nonzero width and height, never at the call itself, and shall invalidate the control's arrange so such a pass comes (see AfterArrange waits for a pass after the call, not the control's first one).
  - Tests: `AfterArrangeTests.RunsAfterTheFirstPassThatGivesTheControlASize`, `AfterArrangeTests.WaitsForAPassEvenWhenTheControlKeepsItsOldBounds`
- **BRIDGE-HELPERS-043** — The action shall run inside the scope current at the call, so what it creates registers there, and the wait shall register with that scope, a revert dropping it unrun.
  - Tests: `AfterArrangeTests.RunsInsideTheScopeCurrentAtTheCallAndARevertDropsIt`
- **BRIDGE-HELPERS-044** — When the control detaches from the visual tree before such a pass, or the returned handle is reverted, the action shall not run, and the wait shall stop listening for layout and detach (see AfterArrange ends unrun on detach, with or without a scope).
  - Tests: `AfterArrangeTests.NeverRunsOnceTheControlDetaches`, `AfterArrangeTests.RevertingTheHandleStopsTheWait`
- **BRIDGE-HELPERS-045** — Once the action has run, the wait shall count as released, so its scope drops it at its next prune.
  - Tests: `ScopePruningTests.AnAfterArrangeThatRanIsDroppedFromItsScope`

### WhenDetached

- **BRIDGE-HELPERS-022** — When an animation or timeline is created on `Presto.Engine`, its mode shall be its own `WhenDetached` (params or builder, inherited by its reduced form), else `PrestoAvalonia.WhenDetached` read at that moment, which defaults to `Pause`.
  - Tests: `WhenDetachedTests.TheParamsOverrideWinsOverTheDefault`, `WhenDetachedTests.TheBuilderOverrideWinsOverTheDefault`, `WhenDetachedTests.TheReducedFormKeepsTheOverride`
- **BRIDGE-HELPERS-023** — Under `Continue`, an animation shall keep playing when its visuals leave the tree.
  - Tests: `WhenDetachedTests.ContinueKeepsPlaying`
- **BRIDGE-HELPERS-024** — When an animation has a target that maps to no visual (BRIDGE-TARGETS-024), it, and a timeline holding it, shall continue for good, resuming if the tracker had paused it.
  - Tests: `WhenDetachedTests.AVisualAndAPlainObjectTogetherContinue`, `WhenDetachedTests.ATimelineWithAPlainObjectChildContinues`, `WhenDetachedTests.AnAnimationOnABrushTheBridgeMadeFollowsItsVisual`
- **BRIDGE-HELPERS-025** — Under `Pause`, when the last attached visual of a tracked root leaves the tree, the root shall pause unless already paused, and leave the engine so the engine can idle.
  - Tests: `WhenDetachedTests.ADetachedLoopPausesAndTheEngineIdles`
- **BRIDGE-HELPERS-026** — Only a transition from attached to detached shall count, so an animation created before its control attaches runs until a later detach.
  - Tests: `WhenDetachedTests.AnAnimationCreatedBeforeAttachKeepsRunningAndPausesOnALaterDetach`
- **BRIDGE-HELPERS-027** — When a visual of a root the tracker paused is attached again, the root shall resume from the same progress, and an awaited `Then` completes afterwards.
  - Tests: `WhenDetachedTests.ReattachingResumesAtTheSameProgress`, `WhenDetachedTests.AnAwaitedThenCompletesAfterReattach`
- **BRIDGE-HELPERS-028** — Reattaching shall not resume a root the user paused, and a user resume while detached shall resume it.
  - Tests: `WhenDetachedTests.AUserPauseBeforeDetachIsNotResumedOnReattach`, `WhenDetachedTests.AUserResumeWhileDetachedResumes`
- **BRIDGE-HELPERS-029** — Under `Revert`, when the last attached visual leaves the tree, the root shall revert, writing back the values underneath, every child of a timeline included.
  - Tests: `WhenDetachedTests.RevertWritesTheBaseValuesBack`, `WhenDetachedTests.RevertLeavesAPropertyStillInItsDelayAlone`, `WhenDetachedTests.RevertRevertsEveryChild`
- **BRIDGE-HELPERS-030** — A root timeline shall gather the visuals of the child animations added to it and pause or revert only once every one has detached; a child never pauses on its own.
  - Tests: `WhenDetachedTests.ATimelinePausesOnlyOnceEveryChildsVisualHasDetachedAndResumesOnReattach`
- **BRIDGE-HELPERS-031** — A control detached for good shall be collectable together with its paused animation, under every composition mode.
  - Tests: `WhenDetachedTests.AControlDetachedForGoodIsCollectedWithItsAnimation`
- **BRIDGE-HELPERS-038** — A tracker pause shall park the root's additive entries (CORE-COMPOSITION-042) and a tracker resume shall unpark them before resuming, so an additive animation resumes its composed value from the same progress, and one completed while detached shows its final value on reattach.
  - Tests: `WhenDetachedTests.ReattachingResumesTheAdditiveValueAtTheSameProgress`, `WhenDetachedTests.AnAdditiveAnimationCompletedWhileDetachedShowsItsFinalValueOnReattach`
- **BRIDGE-HELPERS-032** — Presence, Motion, page transitions and layout transitions shall manage their own lifetime and not be paused by the tracker (see Features that manage their own lifetimes pass `WhenDetached.Continue`).
  - Tests: `WhenDetachedTests.AnExitGhostRunsToCompletionWhenItsWindowCloses`, `WhenDetachedTests.APresenceEnterOnADetachingControlIsRevertedByPresenceNotHeldPaused`, `WhenDetachedTests.AMotionStateAnimationIsLeftToMotion`, `WhenDetachedTests.APageTransitionFinishesWhenItsPagesDetach`, `WhenDetachedTests.ALayoutTransitionFinishesWhenItsControlDetaches`
- **BRIDGE-HELPERS-033** (inherited) — An animation already completed when created (a `Set`) shall not be tracked.
  - Tests: `WhenDetachedTests.ASetIsNotTracked`
- **BRIDGE-HELPERS-039** — Completed zero-duration animations, including repeated `Presto.Set` calls and paused-then-resumed zero-duration animations, shall be skipped or dropped as ended by `DetachTracker` rather than accumulating on a long-lived visual until detach.
  - Tests: `WhenDetachedTests.RepeatedPrestoSetCallsDoNotAccumulateInDetachTracker`
- **BRIDGE-HELPERS-046** — When a tracked root that was canceled (completed, canceled by hand, or reverted by a detach) is revived by `Restart`, `Reset`, `Seek` or `Resume` (CORE-TIMER-082), it shall follow its visuals again under the mode it was created with, counting those attached at that moment.
  - Tests: `WhenDetachedTests.ACompletedAnimationRestartedPausesAtTheNextDetach`, `WhenDetachedTests.ACompletedTimelineRestartedPausesAtTheNextDetach`, `WhenDetachedTests.ARevertedAnimationRestartedRevertsAtTheNextDetach`, `HostHookTests.TimerRevivedFiresOnceForARevivedRootAndNotForItsChildren`
- **BRIDGE-HELPERS-047** — An animation created from a `DetachedFromVisualTree` handler of its visual or of an ancestor, or from a callback the detach runs, shall pause or revert at the visual's next detach.
  - Tests: `WhenDetachedTests.AnAnimationCreatedInADetachHandlerPausesAtTheNextDetach`, `WhenDetachedTests.AnAnimationCreatedInTheDetachHandlerOfAParentPausesAtTheNextDetach`, `WhenDetachedTests.AnAnimationCreatedAsItsWindowClosesPausesAtTheNextDetach`, `WhenDetachedTests.AnAnimationCreatedFromOnPauseLeavesTheOthersPaused`
- **BRIDGE-HELPERS-048** — Creating or ending an animation of a visual while its detach or attach is being handled shall not keep the visual's other roots from being paused, reverted or resumed.
  - Tests: `WhenDetachedTests.AnAnimationCreatedFromOnPauseLeavesTheOthersPaused`

## Invariants

- Every public entry point here, except `PrestoKeys`, installs the bridge before it resolves anything.
- A tracked root is paused by the tracker only while none of its visual targets is attached.

## Edge cases

- A scope from `CreateScope` reverts at most once on its own: reattaching the root does not re-arm it, and a root that never attaches never reverts automatically.
- `AfterArrange` on a control not yet in the visual tree waits for the first sized pass after it attaches; until it attaches, only a revert ends the wait.
- `PrestoAvalonia.Set` has no builder overload; a builder is applied with `Presto.Set` or with a zero-duration animation.
- Changing `PrestoAvalonia.WhenDetached` affects only animations created afterwards.
- A user `Resume` while detached (BRIDGE-HELPERS-028) leaves the root's additive entries parked, so its additive values are not written until the tracker's resume on reattach, or until it completes (CORE-COMPOSITION-043); the target draws nothing meanwhile.
- A root revived while none of its visuals is attached runs until a later detach, as one created there does (BRIDGE-HELPERS-026), and reattaching resumes nothing.
- `Stagger` measures a non-visual target as no coordinates, which leaves it to the core's handling.
- A `StaggerFrom.Target` in another top level, such as a popup with a window of its own, is measured in that one's coordinates.

## Threading and lifetime

- UI thread only. Detach trackers hang off each visual in an attached value and are dropped once their roots end, until a revival brings them back; the root-to-tracker table is weak.
- Only `Presto.Engine` has the tracker hook; animations on other engines are not tracked.

## Reduced motion

- A reduced form keeps the `WhenDetached` override (BRIDGE-HELPERS-022). Otherwise not affected: the helpers pass parameters to the core, which picks reduced forms (CORE-REDUCED).

## Allocation

- Not on the tick path. Tracking costs one tracker per root and one attached list per visual, at creation.

## Provenance

- `WhenDetached` has no upstream counterpart: upstream animations keep running on removed elements, but here a loop on a removed control would keep the engine awake and the control alive (see Animations pause when their controls leave the tree).
- Upstream `utils.get`/`set`/`remove` take DOM targets; these take Avalonia objects, typed properties and the bridge's shorthands.

## Decisions

- **Animations pause when their controls leave the tree.** An animation or timeline on `Presto.Engine` is `Continue`, `Pause` or `Revert` when every visual it animates has left the visual tree; the bridge default `PrestoAvalonia.WhenDetached` is `Pause`, resuming from the same progress when one returns, and `Revert` is opt-in auto-scoping. Params and builder overrides win and a reduced form keeps the override; only an attached-to-detached transition counts, and a root the user paused stays paused. Earlier, scoping was explicit only (`CreateScope`); replaced because SwiftUI, Compose and Flutter tie an animation to its view's lifetime and users expect the same. Rejected: `Continue` as the default (a loop on a dropped control kept ticking, the engine never idled and its child list kept the control alive); `Revert` as the default (detaches are often brief, such as a reparent, tab switch or recycling, and reverting loses progress irreversibly).
- **Detach tracking hangs off the control; `TargetOwner` always records.** Trackers live in an attached value on each watched visual, beside the visual's attached flag, with one shared attach/detach handler pair, the root-to-tracker table is weak, and `TargetOwner.Record` runs always, so bridge-made brushes and transforms follow their visual. Reason: a paused animation leaves the engine list, so a static table would leak a control that never returns; recording measured about 90 bytes and 110 ns once per created target, never per frame, so a second, diagnostics-only path was not worth it. A tracker pause also parks the root's additive entries and a tracker resume unparks them first (BRIDGE-HELPERS-038). Reason: the additive lookups hold their targets strongly, so a paused `Composition.Additive` loop kept its control alive; a detached control draws nothing, so parking cannot change what is drawn. A user pause never parks.
- **A visual's attached state is kept with its trackers.** The attached value holds the tracker list and one attached flag, which the shared handlers set before they notify, and a new tracker counts that flag. When the flag still says attached but the visual has left the tree, a detach handler that runs before the shared one is creating the tracker, so the detach is applied to the others first and the shared handler's later call does nothing. For a visual's first tracker the flag starts true only when the visual is attached, the root of its presentation source is still its ancestor, and that root is itself attached. Reason: Avalonia raises `DetachedFromVisualTree` while `IsAttachedToVisualTree()` still says true, so a tracker added then counted an attachment whose end it never heard of, and no later detach reached zero. A removal has cut the visual off from the root by then, and a closing window, whose parent chain is intact, has detached the root first. A notification runs over the trackers present when it began, and pruning waits until it ends, since a removal during the walk skipped a tracker. Rejected: a dispatcher post that recounts, which leaves the wrong count for a turn; counting on `Loaded`, which never comes for a control detached before its job runs.
- **A revived root is tracked again through a core hook.** The bridge points the engine's timer-revived hook (CORE-TIMER-082) at the detach tracker, which finds the root in its weak table and adds itself back to the lists it was pruned from. An ended tracker goes on counting in the lists that still hold it and gives its count up when it is pruned, so a revival never counts a visual twice. Reason: ended trackers must leave the per-visual lists, or repeated animations of a long-lived control pile up (BRIDGE-HELPERS-039); the weak table still knows the root, so only the moment of revival was missing. Rejected: keeping ended trackers in the lists; polling on `Resume`, which every pause and resume would pay for.
- **Timelines pause as a whole.** A root timeline gathers its children's visuals and pauses once all have detached, resuming when any returns; a child never pauses alone, and a non-visual target makes its root continue for good. Reason: not recorded.
- **Features that manage their own lifetimes pass `WhenDetached.Continue`.** Presence (ghosts included), Motion and page transitions pass it themselves; Connected and the compositor mirrors animate a plain scratch object, which the tracker never pauses. Reason: those features already decide when their animations end.
- **A scope from `CreateScope` reverts on detach, not `Unloaded`.** `PrestoAvalonia.CreateScope(control)` reverts when the root detaches from the visual tree, with no `AutoRevert` parameter. Reason: `Unloaded` never fires for a root detached before its `Loaded` job runs. Rejected: reverting on `Unloaded`.
- **`CreateScope` returns `Scope`.** Reason: the internal `ControlScope` only adds an override, so an app has nothing to reach through it.
- **AfterArrange waits for a pass after the call, not the control's first one.** It is named `AfterArrange`, not `AfterFirstArrange`, for that reason, and the call invalidates the control's arrange so such a pass comes even when nothing else is pending. Reason: a re-attached control keeps the `Bounds` of its last arrange, and calls come from every `OnAttached`, so only a pass after the call proves the size is current. Rejected: `Loaded`, which fires for a control still sized 0 (a collapsed or hidden page) and never for a root detached before its job ran (see A scope from `CreateScope` reverts on detach, not `Unloaded`); running at once when `Bounds` is nonzero, which acts on a stale size.
- **AfterArrange ends unrun on detach, with or without a scope.** Reason: the action places things for the layout it was asked about, and a page calls it again from its next `OnAttached`, so a wait that survived a detach would run twice on a return. Rejected: keeping the wait across a detach until a later attach's pass.
- **AfterArrange returns `IRevertible`.** Reason: it is the interface scopes hold, so the handle a caller keeps and the one a scope reverts are the same. Rejected: `IDisposable`, a second way to stop the same wait.
- **Bridge builder extensions self-initialize.** Every typed builder method and `control.Animate(builder)` calls `PrestoAvalonia.EnsureInitialized()`, as `AvaloniaAnimationParams`' constructor does. Reason: a builder naming a shorthand, or using only core `Property(PropertyKey, …)`, must work on a control without `UsePresto()`. `PrestoKeys` access does not install the bridge: a key is only a name, and the API it is passed to installs it.
- **Typed methods cover the most-used properties.** They cover the eight transform shorthands, `Opacity`, `Width`, `Height`, `Background`, `Foreground`, `Fill`, `Stroke`, `CornerRadius`, `BorderThickness`, `Margin`, `Padding` and the `Draw`/`Text`/`Data` pseudo-properties; everything else is `Property(SomeControl.SomeProperty, …)`. Reason: chosen by string-key frequency across the samples; the typed `AvaloniaProperty` overload is refactor-safe, so the list need not grow to cover every control. `Fill` and `Stroke` take `Background`'s overloads and write the plain names, which resolve on every `Shape` and on `ProgressRing.Fill`. Reason: they are the shape paints, used by name about as often in the samples as `Foreground`, and a typed `AvaloniaProperty` overload would bind to one owner type and miss the ring. Rejected: `Track` or other control-specific brushes (use `Property(ProgressRing.TrackProperty, …)`).
- **The key-to-method check is a reflection test.** For each `PrestoKeys` field, `PropertyBuilderExtensions` must declare a method of that name whose `TweenValue` overload writes that key; the warp shorthands are an explicit exemption, citing BRIDGE-WARP's non-goal. Reason: a new shorthand fails it until it gets a method or a reasoned exemption. Rejected: a source generator for the methods (too heavy for about 40 names); checking method names only (a misspelled key would pass).
- **Builder methods write the typed property key.** The image filter methods write the `PrestoImageBase.*Property` key rather than a name, and `TintColor`, `DuotoneShadow` and `DuotoneHighlight` also take a `Color`. Reason: the key resolves on every subclass, as the `AvaloniaAnimationParams` indexer does; the `Color` overloads mirror `ShadowColor`. Rejected: resolving to the `FilteredImage` properties by name.
- **`PrestoKeys` names shorthands and pseudo-properties.** It holds the shorthands, `Text` and `Data`, and no names for real properties such as `Opacity`, `Background` or the image filters. Reason: real properties are already typed and refactor-safe through their `AvaloniaProperty` fields (`PrestoKeys.Of` where a key value is needed), so mirroring them would add a second typed spelling. Rejected: `PrestoKeys.Opacity` and friends.
- **Text and Data keys resolve by name.** `PrestoKeys.Text` and `PrestoKeys.Data` are the plain names the builder's `Text` and `Data` methods write, which resolve through the registry on a `TextBlock` or `Path` and canonicalize to the encoded property, not to their own name. Reason: the keys must stay byte-identical to what the builder already writes, so swapping a method for its key changes nothing.
- **`GetAnimations` omitting paused animations is documented, not fixed.** Reason: the toast host, which keeps each countdown on its `Toast`, removed the only workaround that needed paused animations listed.
- **The builder is the documented, typed spelling; the indexer stays beside it.** See CORE-BUILDER.
- **Core names only what core knows.** See CORE-BUILDER.
- **Params overloads keep priority over builder overloads.** See CORE-BUILDER.
- **Lambdas are `Action<AnimationBuilder>`.** See CORE-BUILDER.
- **Auto grids measure through a coordinates provider.** See CORE-STAGGER.
- **Positions are the top level's, not the visual root's.** Reason: a `StaggerFrom.Point` usually comes from a pointer position in the window, and the visual root is a host around the window that drawn decorations can inset it in.
- **A detached stagger origin throws.** Reason: it would measure at its own corner and stagger from the window's top left, which hides the mistake. Detached targets still share one place (BRIDGE-HELPERS-018), so they start together.
- **Zero-duration `Resume()` detaches tweens immediately.** See CORE-TIMER.

## Non-goals

- No analyzer for indexer keys.
- No automatic scoping by `Animate` beyond `WhenDetached` (see A scope from `CreateScope` reverts on detach, not `Unloaded`).

## Open items

None.
