---
id: BRIDGE-MOTION
title: Motion states and orchestration
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto.Avalonia/Motion.cs
  - MonacoLabs.Presto.Avalonia/MotionCondition.cs
  - MonacoLabs.Presto.Avalonia/MotionExtensions.cs
  - MonacoLabs.Presto.Avalonia/MotionOrder.cs
  - MonacoLabs.Presto.Avalonia/MotionState.cs
  - MonacoLabs.Presto.Avalonia/MotionStates.cs
  - MonacoLabs.Presto.Avalonia/MotionTracker.cs
  - MonacoLabs.Presto.Avalonia/StateDriver.cs
  - MonacoLabs.Presto.Avalonia/StateLoan.cs
  - MonacoLabs.Presto.Avalonia/StateTokensExtension.cs
types:
  - Motion
  - MotionState
  - MotionStates
  - MotionOrder
  - MotionExtensions
  - StateTokensExtension
tests:
  - MotionStateTests
  - MotionStateTokensTests
  - MotionConditionTests
  - MotionStateValidationTests
  - MotionThreadTests
  - MotionVisibilityTests
  - MotionPresenceTests
  - TriggerThreadTests
  - MotionPropagationTests
  - MotionOrchestrationTests
  - BridgeAllocationTests
  - WhenDetachedTests
  - EffectTests
  - RecipeTests
  - ReferencePagesTests
  - StorefrontPageTests
upstream: []
depends:
  - CORE-ANIMATION
  - CORE-BUILDER
  - CORE-COMPOSITION
  - CORE-KEYFRAMES
  - CORE-STAGGER
  - CORE-REDUCED
  - BRIDGE-TARGETS
  - BRIDGE-TRANSFORMS
  - BRIDGE-EFFECTS
  - BRIDGE-HELPERS
  - BRIDGE-THREAD
  - BRIDGE-ATTACH
---

# Motion states and orchestration

## Purpose

State motion for any `Control`: while a condition holds on an element (hover, press, focus, a class, a pseudo-class or a named `Motion.State` token), the properties its `AnimationBuilder` names go to its values, and when it stops holding they return to the next winning state's value or to rest. States layer by declaration order, an element's own `Motion.LocalStates` after the `Motion.States` a style may set. `{presto:StateTokens}` composes one `Motion.State` from the tokens of several bindings. A `Motion.State` set on an element also drives the states of descendants that set none, timed by `StaggerChildren`, `DelayChildren` and `Order`. It builds on core animations with replace composition (CORE-ANIMATION, CORE-COMPOSITION) and the bridge's property resolution and shorthands (BRIDGE-TARGETS, BRIDGE-TRANSFORMS, BRIDGE-EFFECTS). `Motion.Preference`, the app-wide motion preference on the same class, is specified by BRIDGE-REDUCED.

## Requirements

### Conditions

- **BRIDGE-MOTION-001** — A `When` shall be a run of ANDed tokens on the element itself: `:pseudo-class`, `.class`, and a bare name matched against `Motion.State` tokens.
  - Tests: `MotionConditionTests.AConditionSplitsIntoPseudoClassesClassesAndALeadingStateName`, `MotionConditionTests.EveryTokenMustHoldForAMatch`
- **BRIDGE-MOTION-002** — A bare name in a `When` shall match only `Motion.State` tokens, never a class of the same name.
  - Tests: `MotionConditionTests.ABareNameMatchesOnlyStateTokens`
- **BRIDGE-MOTION-003** — When a `When` is empty, contains whitespace, a combinator, a type name after the first token, a function such as `:nth-child(2)`, or a token with an empty or non-`[A-Za-z0-9_-]` name, parsing shall throw `ArgumentException` (parameter `when`) whose message points to `Motion.State` style setters.
  - Tests: `MotionConditionTests.SelectorPartsAreRejectedWithTheStateSetterEscapeHatch`
- **BRIDGE-MOTION-004** — The `:pointerover` and `:pressed` tokens shall match the tracker's synthesized hover and press, not the element's pseudo-classes of the same name.
  - Tests: `MotionConditionTests.PointeroverIsTheSynthesizedHoverRatherThanAClass`, `MotionStateTests.PressIsSynthesizedOnABorder`
- **BRIDGE-MOTION-005** — Every other `:pseudo-class` and `.class` token shall be read from the element's `Classes`, and any change to `Classes` shall re-evaluate the states.
  - Tests: `MotionStateTests.AClassAddedAndRemovedFromCodeEntersAndLeaves`, `MotionStateTests.CheckedOnAToggleButtonEnters`
- **BRIDGE-MOTION-006** — `Motion.State` tokens shall be the value's `ToString()` split on spaces, commas, tabs, CR and LF with empty parts dropped, so an enum matches by name and `"Error, Busy"` holds both tokens; a `null` value holds none.
  - Tests: `MotionStateTests.StateTokensMatchEnumNamesAndSeveralAtOnce`
- **BRIDGE-MOTION-007** — When a style setter on a descendant selector sets `Motion.State` on an element, its states shall enter while the selector matches and leave when the setter's value goes.
  - Tests: `MotionStateTests.ADescendantSelectorSettingStateDrivesTheChild`
- **BRIDGE-MOTION-066** — `StateTokens` shall provide a one-way `MultiBinding` whose value is the union of its bindings' tokens, joined by spaces, or `null` when there are none: a true `bool` contributes the last member name of its binding's path, read from a reflection binding's `Path` or a compiled binding's path text alike, a false `bool`, `null` or unset value contributes none, and any other value contributes its tokens as BRIDGE-MOTION-006 reads them.
  - Tests: `MotionStateTokensTests.AnEnumAndATrueFlagHoldBothStatesAndTheFlagGoingFalseLeavesOnlyItsState`, `MotionStateTokensTests.AFlagAndAnEnumValueWithTheSameNameGiveOneToken`, `MotionPropagationTests.FollowersOfAStateTokensSourceStaggerAsFromAPlainValue`
- **BRIDGE-MOTION-067** — When a `bool` binding of `StateTokens` has an empty path, its value shall contribute `True` or `False` as BRIDGE-MOTION-006 reads it.
  - Tests: `MotionStateTokensTests.ABoolBoundWithAnEmptyPathContributesTrue`
- **BRIDGE-MOTION-068** — When any one binding of `StateTokens` changes, `Motion.State` shall change once, so the tracker plays one transition.
  - Tests: `MotionStateTokensTests.OneSourceChangePlaysOneTransition`
- **BRIDGE-MOTION-069** — When `StateTokens` is set on any property but `Motion.State`, providing its value shall throw `InvalidOperationException` whose message names `Motion.State`.
  - Tests: `MotionStateTokensTests.SettingItOnAnotherPropertyThrowsNamingMotionState`

### Sugar, ordering and layering

- **BRIDGE-MOTION-008** — `Motion.Hover`, `Motion.Focus` and `Motion.Press` shall be states with `When` `:pointerover`, `:focus-visible` and `:pressed`, ordered Hover, Focus, Press, then `Motion.States` entries in declaration order, then `Motion.LocalStates` entries in declaration order, then code-added states in the order added.
  - Tests: `MotionStateTests.PressLayersOverHoverOnASharedScale`, `MotionStateTests.ACodeStateWinsOverADeclaredStateForASharedProperty`, `MotionStateTests.LocalStatesAddToAStylesStatesAndWinSharedProperties`, `MotionStateTests.ACodeStateWinsOverStatesAndLocalStates`
- **BRIDGE-MOTION-065** — Setting `Motion.LocalStates` shall add its states to those of `Motion.States`, whatever the priority of either value.
  - Tests: `MotionStateTests.LocalStatesAddToAStylesStatesAndWinSharedProperties`, `MotionStateTests.ClearingLocalStatesReturnsItsPropertiesToRestWhileStatesHold`
- **BRIDGE-MOTION-009** — For each property, the last active state in that order that names it shall be its winner; properties a state does not name are left to other states.
  - Tests: `MotionStateTests.PressLayersOverHoverOnASharedScale`, `MotionStateTests.ACodeStateWinsOverADeclaredStateForASharedProperty`
- **BRIDGE-MOTION-010** (inherited) — Property names shall be canonicalized per element before layering, so two spellings of one property share a winner.
  - Tests: `MotionStateTests.TwoSpellingsOfOnePropertyShareAWinner`
- **BRIDGE-MOTION-011** — When a property's winner changes to a state that has just become active, the tracker shall play that state's builder for the properties it takes, with its duration, delay, ease, per-property tween params, keyframes and loop.
  - Tests: `MotionStateTests.HoverEasesToTheTargetAndBackToRest`, `MotionStateTests.AKeyframedLoopingStateLoopsWhileActiveAndReturnsToRest`
- **BRIDGE-MOTION-012** — When a state stops holding, the properties it won shall return to the next winner's value, or to rest when no active state names them, timed by the leaving state's `Leave` if given, otherwise by its own `Motion` timing.
  - Tests: `MotionStateTests.TheReturnUsesLeaveTiming`, `MotionStateTests.PressLayersOverHoverOnASharedScale`
- **BRIDGE-MOTION-064** — When a property returns to rest and its rest value is a `Geometry`, the return shall morph to it as `PrestoAvalonia.MorphTo` does, figure by figure.
  - Tests: `MotionStateTests.AGeometryMorphedByAStateMorphsBackToRest`
- **BRIDGE-MOTION-013** — When a property returns to a lower state that is still active, its target shall be that state's final value (the last keyframe holding a `To`), played on the leaving state's timing rather than the lower state's builder; when that state loops or gives the property keyframes, its builder shall instead play again for the property from where it stands, resuming the loop or keyframes.
  - Tests: `MotionStateTests.PressLayersOverHoverOnASharedScale`, `MotionStateTests.ReturningToALowerLoopingStateResumesItsLoop`, `MotionStateTests.ReturningToALowerKeyframedStateReplaysItsKeyframes`
- **BRIDGE-MOTION-014** — Each transition shall play one animation per entering state and one per leaving state, covering only the properties whose winner changed.
  - Tests: `MotionStateTests.PressLayersOverHoverOnASharedScale`, `BridgeAllocationTests.AHoverAllocatesOnlyAtItsTransitions`
- **BRIDGE-MOTION-015** — State animations shall compose by `Composition.Replace`, so a property is taken over from where it stands with no jump.
  - Tests: `MotionStateTests.LeavingMidEnterReturnsFromTheCurrentValue`
- **BRIDGE-MOTION-016** — When a state takes a property or returns it while an animation of it has not yet begun (still in its delay), a staggered `Presence` arrival's included, that animation shall be removed from the property rather than left to start later.
  - Tests: `MotionOrchestrationTests.ReturningMidStaggerNeverStartsTheWaitingChildrenAndReturnsTheOthersFromWhereTheyStand`, `MotionPresenceTests.AHoverDuringTheEntranceDrawsOneScaleAndLeavesTheRestToTheArrival`
- **BRIDGE-MOTION-088** — A state's spring, and that of a return, shall start at the speed the property is moving at when it takes it over (CORE-COMPOSITION-062), whatever ease moved it, on either thread, as if its builder set `PreserveVelocity`.
  - Tests: `MotionStateTests.ASpringyHoverInterruptedByAPressAndItsReleaseKeepsItsSpeed`, `MotionStateTests.LeavingMidEnterReturnsWithTheSpeedItHad`, `MotionStateTests.AStateThatIsNotASpringHandsItsSpeedToOneThatIs`, `MotionThreadTests.AReducedFormThatIsNotASpringPlaysAsItWould`
- **BRIDGE-MOTION-089** — It shall start from rest instead when the builder that times the transition (the state's `Motion`, or its `Leave` for a return) sets `PreserveVelocity` to false, and when the transition has a delay, its own or one from its source's orchestration.
  - Tests: `MotionThreadTests.ASpringyStateStartsFromRestWhen`

### Rest

- **BRIDGE-MOTION-017** — For an `AvaloniaProperty`, rest shall be its base value (below `Animation` priority), read as the return starts, or its styled default when nothing is set, so a local value, style or binding changed mid-state is honored.
  - Tests: `MotionStateTests.RestFollowsALocalValueChangedMidHover`
- **BRIDGE-MOTION-018** — For a transform, effect, clip, mask or warp shorthand, rest shall be the shorthand's identity.
  - Tests: `MotionStateTests.HoverEasesToTheTargetAndBackToRest`, `EffectTests.AHoverBlurReturnsToRestAndRemovesTheEffect`
- **BRIDGE-MOTION-019** — When a return to rest completes while it still drives a property, the tracker shall revert that property's animation-priority value, leaving no animation, no residual render transform and no residual effect, a zero-duration return included.
  - Tests: `MotionStateTests.HoverEasesToTheTargetAndBackToRest`, `MotionStateTests.RestFollowsALocalValueChangedMidHover`, `MotionStateTests.AZeroDurationReturnToRestSettles`, `MotionStateTests.AGeometryMorphedByAStateReturnsToRestAtOnceWithAZeroDurationLeave`, `EffectTests.AHoverBlurReturnsToRestAndRemovesTheEffect`
- **BRIDGE-MOTION-020** — When a state's `Motion` names a property that has no resolvable `AvaloniaProperty` and is not a shorthand, so it has no rest, setting the state (the attached property, a `MotionStates` change or a code-added state) shall throw `NotSupportedException`.
  - Tests: `MotionStateTests.AStatePropertyWithNoRestThrowsWhenTheStateIsSet`

### Validation

- **BRIDGE-MOTION-021** — When a state's `Motion` has a relative value (`+=`, `-=`, `*=`) in a property, tween `From`/`To` or keyframe, validation shall throw `NotSupportedException`.
  - Tests: `MotionStateValidationTests.ARelativeValueThrows`
- **BRIDGE-MOTION-022** — When a state's `Motion` has a tween with `From` but no `To`, validation shall throw `NotSupportedException`.
  - Tests: `MotionStateValidationTests.AFromWithoutAToThrows`
- **BRIDGE-MOTION-023** — Absolute values, from-to tweens, value arrays and keyframes shall be accepted in a state's `Motion`.
  - Tests: `MotionStateValidationTests.AbsoluteAndKeyframedValuesAreAccepted`
- **BRIDGE-MOTION-024** — When a `Leave` has keyframes, or gives a property anything but a per-property ease, duration or delay (a value, `To`, `From`, `Composition`, `Modifier` or `TextModifier`), validation shall throw `NotSupportedException`; animation-level duration, delay and ease are accepted, and a per-property delay holds that property's return.
  - Tests: `MotionStateValidationTests.ALeaveThatGivesAPropertyAValueThrows`, `MotionStateValidationTests.ALeaveWithOnlyTimingIsAccepted`, `MotionStateTests.ALeavePerPropertyDelayHoldsThatPropertyBeforeItReturns`
- **BRIDGE-MOTION-025** (inherited) — Conditions shall be parsed and states validated when `Hover`, `Press`, `Focus`, `States` or `LocalStates` is set or a `MotionStates` list changes (or the code state is added), so an invalid state throws from the setter, attached or not.
  - Tests: `MotionStateTests.SettingTheAttachedPropertyValidatesTheState`

### Hover

- **BRIDGE-MOTION-026** (inherited) — The tracker shall listen for hover only while some state's `When` contains `:pointerover`, and shall start hovered when the pointer is already over the element.
  - Tests: `MotionStateTests.AHoverStateSetWhileThePointerIsAlreadyOverStartsHovered`
- **BRIDGE-MOTION-027** (inherited) — When the pointer exits an element while it is still inside the element's layout slot (its `Bounds` in the parent, ignoring render transforms), hover shall hold until the pointer leaves that slot or the top level.
  - Tests: `MotionStateTests.AHoverLiftingTheElementFromUnderThePointerHoldsUntilThePointerLeavesItsSlot`

### Press

- **BRIDGE-MOTION-028** — While some state's `When` contains `:pressed`, the tracker shall synthesize press for any element from `PointerPressed` with a left-button press kind (mouse, touch or pen), seen on tunnel and bubble with handled events included, without adding a `:pressed` class.
  - Tests: `MotionStateTests.PressIsSynthesizedOnABorder`, `MotionStateTests.AButtonsOwnHandledPressStillCounts`
- **BRIDGE-MOTION-029** — A right-button press shall not count as press.
  - Tests: `MotionStateTests.ARightButtonPressDoesNotCount`
- **BRIDGE-MOTION-030** — Press shall end on `PointerReleased` whose initial button was left, or on `PointerCaptureLost` (a touch that becomes a scroll).
  - Tests: `MotionStateTests.PressIsSynthesizedOnABorder`, `MotionStateTests.CaptureLossEndsThePress`

### Focus

- **BRIDGE-MOTION-031** — `Motion.Focus` and `WhileFocused` shall play on keyboard focus (`:focus-visible`) and not on a pointer click.
  - Tests: `MotionStateTests.FocusSugarPlaysOnKeyboardFocusButNotOnAClick`, `StorefrontPageTests.KeyboardFocusGlowsACard`
- **BRIDGE-MOTION-032** — A state with `When=":focus"` shall play on both keyboard focus and a click.
  - Tests: `MotionStateTests.AFocusConditionPlaysOnKeyboardFocusAndOnAClick`

### Attach, detach and lifetime

- **BRIDGE-MOTION-033** (inherited) — While the element is detached, condition changes shall play nothing.
  - Tests: `MotionStateTests.AConditionChangeWhileDetachedPlaysNothing`
- **BRIDGE-MOTION-034** — When the element attaches, the states that hold shall be applied instantly at their final values, in the first frame that draws the element, with no animation left running.
  - Tests: `MotionStateTests.AReattachedElementSnapsToItsActiveStates`, `MotionThreadTests.AStateThatHoldsAtTheAttachIsDrawnInTheFirstFrameAndPlaysNothing`, `MotionStateTests.AMorphingStateActiveAtAttachSnapsToItsShape`, `MotionPropagationTests.AChildAddedUnderAnOpenParentArrivesSnapped`
- **BRIDGE-MOTION-079** — When the element attaches with a `Presence` arrival, the states that hold shall keep the properties they name and the arrival shall play the others, whichever of the two was set first.
  - Tests: `MotionPresenceTests.AStateThatHoldsAsTheElementArrivesKeepsItsPropertiesFromTheArrival`, `MotionPresenceTests.AStateThatHoldsOnTheUIThreadAtTheAttachTakesTheArrivalThereInTheSameTurn`
- **BRIDGE-MOTION-035** (inherited) — When a state that holds at attach loops, it shall also be played from the snapped value, so it keeps looping.
  - Tests: `MotionStateTests.ALoopingStateActiveAtAttachKeepsLooping`
- **BRIDGE-MOTION-036** — When the element detaches, every state animation shall be canceled and its properties reverted; the definitions stay.
  - Tests: `MotionStateTests.DetachRevertsEveryStateAnimation`, `MotionPropagationTests.DetachingTheParentRevertsTheChildren`, `MotionVisibilityTests.DetachingWhileHiddenRevertsTheLoop`
- **BRIDGE-MOTION-037** — On the UI thread, state animations shall run with `HostLifetime = WhenDetached.Continue`; a compositor one has no use for a lifetime, as its mirror targets a scratch object. Either way detach handling is left to the tracker.
  - Tests: `WhenDetachedTests.AMotionStateAnimationIsLeftToMotion`
- **BRIDGE-MOTION-038** — When `Hover`, `Press`, `Focus`, `States` and `LocalStates` are all cleared and no code state remains, the tracker shall be released, canceling and reverting its animations at once.
  - Tests: `MotionStateTests.ClearingEveryStatePropertyReleasesTheTrackerAndRevertsAtOnce`
- **BRIDGE-MOTION-039** (inherited) — When one of those properties changes while others remain, or the `States` or `LocalStates` list raises a collection change, the tracker shall rebuild its state list and animate properties to their new winners or to rest.
  - Tests: `MotionStateTests.ClearingLocalStatesReturnsItsPropertiesToRestWhileStatesHold`, `MotionStateTests.AStatesListChangeRebuildsAndAnimatesToTheNewWinners`
- **BRIDGE-MOTION-040** — In design mode, setting `Hover`, `Press`, `Focus`, `States` or `LocalStates`, or adding a code state (`While*`), shall create no tracker; the code state's handle does nothing when disposed.
  - Tests: `MotionStateTests.NothingIsTrackedInDesignMode`
- **BRIDGE-MOTION-041** — One `MotionStates` list shared by a style across controls, through `States` or `LocalStates`, shall keep separate runtime state per control.
  - Tests: `MotionStateTests.AStyleSharedStatesListKeepsSeparateStatePerControl`
- **BRIDGE-MOTION-070** — When an element with `States` or `LocalStates` detaches from the visual tree, the tracker shall unsubscribe from `MotionStates.CollectionChanged` so a shared `MotionStates` does not retain detached controls; when the element attaches again, the tracker shall re-subscribe and rebuild its state entries before snapping active states (BRIDGE-MOTION-034/035).
  - Tests: `MotionStateTests.DetachedControlWithSharedMotionStatesIsCollectable`

### Code API

- **BRIDGE-MOTION-042** — `WhileHover`, `WhilePressed` and `WhileFocused` shall add a state with `When` `:pointerover`, `:pressed` and `:focus-visible`; `While` adds one with the given `When`; the `Action<AnimationBuilder>` overloads build the builder with `Presto.Build` and behave as the builder overloads.
  - Tests: `MotionStateTests.WhileHoverPlaysOnHoverAndMatchesItsBuilderTwin`, `EffectTests.AHoverBlurReturnsToRestAndRemovesTheEffect`
- **BRIDGE-MOTION-043** — A code-added state shall sit after every declared state and win the properties it shares with them, and shall survive a rebuild of the declared states.
  - Tests: `MotionStateTests.ACodeStateWinsOverADeclaredStateForASharedProperty`
- **BRIDGE-MOTION-044** — Disposing the returned handle shall remove the state, returning its properties like any state that stops matching; a second dispose shall do nothing.
  - Tests: `MotionStateTests.DisposingMidStateReturnsToRest`

### Propagation

- **BRIDGE-MOTION-045** — An element with states that does not set `Motion.State` shall read its state tokens from the nearest visual ancestor that sets it, re-resolved on attach and whenever any element's `Motion.State` changes.
  - Tests: `MotionPropagationTests.AParentStatePlaysTheChildrensStatesAndClearingItReturnsThemToRest`, `MotionPropagationTests.AGrandchildFollowsThroughAnElementWithoutMotion`, `MotionPropagationTests.ItemsOfAnItemsControlFollowThroughTheirContainers`
- **BRIDGE-MOTION-046** — An element that sets its own `Motion.State` shall read only its own tokens, and its descendants shall follow it instead of the outer source.
  - Tests: `MotionPropagationTests.AChildsOwnStateWinsAndItsChildrenFollowIt`
- **BRIDGE-MOTION-047** — A follower's class and pseudo-class tokens shall come from the follower itself, never from its source.
  - Tests: `MotionPropagationTests.AChildsClassesAndPseudoClassesComeFromItself`
- **BRIDGE-MOTION-048** — When a source's `Motion.State` is cleared, its followers shall return to rest (or to their new source's states) on the source's orchestration timing.
  - Tests: `MotionPropagationTests.AParentStatePlaysTheChildrensStatesAndClearingItReturnsThemToRest`, `MotionOrchestrationTests.ClearingTheParentStateStaggersTheChildrenBackToRest`

### Orchestration

- **BRIDGE-MOTION-049** — On a source's state change, only followers whose winners change shall be timed; they shall be ordered by layout-slot origin under the source (top to bottom, then left to right, tree order breaking ties, render transforms ignored).
  - Tests: `MotionOrchestrationTests.TheStaggerFollowsWhereChildrenAreLaidOutRatherThanTreeOrder`, `MotionOrchestrationTests.AChildWithItsOwnStateIsLeftOutOfTheStagger`
- **BRIDGE-MOTION-050** — When `StaggerChildren` is non-zero, each follower's state animations shall be delayed by the core `Stagger(StaggerChildren, From = StaggerFrom, Total = followers)` value for its index.
  - Tests: `MotionOrchestrationTests.StaggerChildrenBeginsEachChildItsAmountAfterThePrevious`, `MotionOrchestrationTests.StaggerFromLastReversesTheOrder`
- **BRIDGE-MOTION-086** — When `StaggerFrom` is set to a `StaggerFrom.Target` or a `StaggerFrom.Point`, as a local value or by a style, it shall throw an `ArgumentException` as the value is applied.
  - Tests: `MotionOrchestrationTests.StaggerFromRejectsAnElementOrAPointHoweverItIsSet`
- **BRIDGE-MOTION-051** — `DelayChildren` shall be added to every follower's delay, on top of the state's own delay (a function value evaluated for the follower) and the stagger offset, a zero-duration animation or return included (CORE-ANIMATION-066).
  - Tests: `MotionOrchestrationTests.DelayChildrenShiftsEveryChild`, `MotionOrchestrationTests.AZeroDurationReturnWaitsOutDelayChildren`, `MotionOrchestrationTests.AFunctionDelayAddsToTheStaggerAndDelayChildren`
- **BRIDGE-MOTION-052** — With `Order = Together`, the source's own state animations shall start with no added delay, alongside its followers.
  - Tests: `MotionOrchestrationTests.TogetherStartsTheParentAtOnceAlongsideItsDelayedChildren`
- **BRIDGE-MOTION-053** — With `Order = BeforeChildren`, the end of the source's own state animations (delay plus duration) shall be added to every follower's delay.
  - Tests: `MotionOrchestrationTests.BeforeChildrenStartsTheChildrenWhenTheParentsOwnAnimationEnds`, `MotionOrchestrationTests.AParentsSpringEndsWhenItSettles`, `ReferencePagesTests.TheStatesMenuStaggersItsItemsInAfterThePanelAndClosesToRest`
- **BRIDGE-MOTION-054** — With `Order = AfterChildren`, the source's own state animations shall be delayed until the last follower's animation ends.
  - Tests: `MotionOrchestrationTests.AfterChildrenStartsTheParentWhenTheLastChildEnds`
- **BRIDGE-MOTION-055** — When the source's state changes again mid-stagger, followers still waiting shall never start their old animation, and the others shall return from where they stand.
  - Tests: `MotionOrchestrationTests.ReturningMidStaggerNeverStartsTheWaitingChildrenAndReturnsTheOthersFromWhereTheyStand`
- **BRIDGE-MOTION-080** — The source and each follower shall be timed as above whichever threads they play on, the same or not, a compositor animation ending when its mirror does, a spring's settling time included, that of the thrown spring where it keeps a speed (BRIDGE-MOTION-088).
  - Tests: `MotionOrchestrationTests.StaggerChildrenBeginsEachChildItsAmountAfterThePrevious`, `MotionOrchestrationTests.AParentsSpringEndsWhenItSettles`, `MotionOrchestrationTests.AParentsSpringThatKeptItsSpeedEndsWhenItSettles`, `MotionOrchestrationTests.AfterChildrenStartsTheParentWhenTheLastChildEnds`, `MotionOrchestrationTests.AZeroDurationReturnWaitsOutDelayChildren`, `MotionPropagationTests.AParentStatePlaysTheChildrensStatesAndClearingItReturnsThemToRest`

### Thread

- **BRIDGE-MOTION-071** — An element's states shall play on the thread `PrestoAvalonia.Thread` (BRIDGE-THREAD-073) asks for on it when its state list is built (a property set, a list change or a code-added state) and when it attaches: under `PreferCompositor`, all on the compositor when it can carry every state's motion, `WhenReduced` form and `Leave` and can bring each property to its rest value, and all on the UI thread otherwise. What the tracker replaces itself does not count: `Keyframes`, `Composition` and `WhenDetached`. While any of them combines with an arrival or trigger on the UI thread, they shall all play there (BRIDGE-THREAD-086), whichever of the two was set or started first.
  - Tests: `MotionThreadTests.StatesPlayOnTheThreadTheirElementAsksFor`, `MotionThreadTests.OneStateTheCompositorCannotCarryMovesEveryStateToTheUIThreadAndIsNotedOnce`, `MotionThreadTests.ABaseBrushTheCompositorCannotReachWhenTheStateIsSetKeepsTheUIThread`, `MotionThreadTests.AStateAddedFromCodeOrAThreadSetLaterMovesTheHeldStatesAtTheNextRebuild`, `ReferencePagesTests.TheRenderThreadSwitchMovesTheStagesStatesToTheCompositorWhereTheyReturnToRest`, `MotionPresenceTests.AHoverDuringAUIThreadEntranceDrawsWhatTheUIThreadDraws`, `MotionPresenceTests.AUIThreadArrivalTakesAStateMidwayAlongAndGivesItBack`, `MotionPresenceTests.AStateThatDoesNotCombineJoinsTheArrivalWithTheRestOfItsList`, `MotionPresenceTests.AnEntranceAndAHoverThatDoNotCombineKeepTheirOwnThreads`
- **BRIDGE-MOTION-072** — Under `Compositor`, a state the compositor cannot carry shall throw `NotSupportedException` naming what it lacks where the state is set, or at the attach when the thread is only inherited then. A declared list that throws shall play nothing; a code-added state that throws shall leave the other states as they were.
  - Tests: `MotionThreadTests.AStrictThreadThrowsWhereTheStateIsSet`, `MotionThreadTests.AStrictThreadInheritedAtTheAttachThrowsThere`, `MotionThreadTests.AStrictThreadThrowsForACodeStateAndLeavesTheOthersPlaying`
- **BRIDGE-MOTION-073** — In a Debug build, a list `PreferCompositor` plays on the UI thread shall log the BRIDGE-ATTACH-051 warning with the origin `Motion`, once per builder and reason, for its first state the compositor cannot carry. Joining an arrival, exit or trigger on the UI thread is no fallback and shall log none.
  - Tests: `MotionThreadTests.OneStateTheCompositorCannotCarryMovesEveryStateToTheUIThreadAndIsNotedOnce`, `MotionPresenceTests.AHoverDuringAUIThreadEntranceDrawsWhatTheUIThreadDraws`
- **BRIDGE-MOTION-074** — On the compositor, a property changing winner or returning to rest shall start from where it is drawn, by a layout transition's move (BRIDGE-LAYOUT) too. On the UI thread it shall also start there when it takes the property from an arrival, held exit or trigger that moves from the compositor for it (BRIDGE-THREAD-087).
  - Tests: `MotionThreadTests.AWinnerChangeStartsWhereTheElementIsDrawn`, `MotionStateTests.LeavingMidEnterReturnsFromTheCurrentValue`, `MotionPresenceTests.AStateAndALayoutMoveTakeTheTranslationFromEachOther`, `MotionPresenceTests.AHoverOnTheUIThreadTakesTheCompositorEntranceAlong`, `MotionPresenceTests.ACompositorHeldExitJoinsAStateOnTheUIThread`
- **BRIDGE-MOTION-075** — When a return to rest ends on the compositor, no track, hold, composition transform or `CenterPoint` shall remain for the properties it returned, so the element's own values apply, while a property the same `Leave` handed to a lower state shall stay held.
  - Tests: `MotionThreadTests.AFinishedReturnLeavesNothingAndTheElementsOwnValuesApply`, `MotionThreadTests.AReturnOfSomePropertiesLeavesTheLowerStatesHeld`
- **BRIDGE-MOTION-076** — When a state on the compositor takes only some channels of a composition property (`X` or `Y` of `Translation`; `Scale`, `ScaleX` or `ScaleY` of `Scale`), its animation shall bring the others to rest with it, and a looping one shall put them at rest at once, without their speed.
  - Tests: `MotionThreadTests.AStateTakingPartOfACompositionPropertyBringsTheRestOfItToRest`, `MotionThreadTests.ALoopingSpringyStateStillsTheChannelItTakesAlong`, `MotionThreadTests.AListSwapToAnotherPartOfACompositionPropertyReturnsTheOldPart`, `MotionPresenceTests.AHoverTakingOneChannelOfTheArrivalsMoveLeavesNothingStuckAndDoesNotJump`
- **BRIDGE-MOTION-077** — When a rebuild changes the thread while states hold or return, every property they move shall go on from where it is drawn to its new winner or to rest. While one the compositor cannot carry still has to return, the element shall stay on the UI thread.
  - Tests: `MotionThreadTests.ARebuildThatChangesTheThreadGoesOnFromWhereTheElementIsDrawn`, `MotionThreadTests.AThreadChangeDuringAReturnInSlowMotionEndsAtRest`, `MotionThreadTests.AnUncarriablePropertyLeftByARemovedStateReturnsOnTheUIThread`
- **BRIDGE-MOTION-078** — When the base value of a brush property has become a brush that cannot be tweened to (an image, visual or drawing brush) by the time it returns to rest, the base shall show at once, on either thread, without throwing.
  - Tests: `MotionThreadTests.ABaseBrushThatCannotBeTweenedIsShownAtOnce`, `MotionThreadTests.ABaseBrushThatCannotBeTweenedIsShownAtOnceWhenItsStateIsReplacedByOneForTheOtherThread`
- **BRIDGE-MOTION-087** — When a brush property's drawn value is a brush that cannot be tweened from (an image, visual or drawing brush) as its state is entered, the state's brush shall show at once, on either thread, without throwing, while the state's other properties tween; a looping state shall hold that brush.
  - Tests: `MotionThreadTests.EnteringABrushStateOverABaseThatCannotBeTweenedShowsItsBrushAtOnce`, `MotionThreadTests.ALoopingBrushStateEnteredOverABaseThatCannotBeTweenedHoldsItsBrush`
- **BRIDGE-MOTION-081** — When a layout transition takes `Translation` from a state on the compositor, the state's animation shall neither settle nor revert the move, and the state's next transition shall play as usual; a state on `Scale` shall play beside a `Position` move.
  - Tests: `MotionPresenceTests.AStateAndALayoutMoveTakeTheTranslationFromEachOther`, `MotionPresenceTests.APressOnScaleRunsBesideALayoutMove`
- **BRIDGE-MOTION-085** — States which joined a UI-thread arrival or trigger shall go back to their own thread when it ends at the element's base transform, or when it is reverted, unless an exit or another one still needs them. One that ends elsewhere, or leaves an opacity or brush the states animate off its base value, shall keep them on the UI thread until it is reverted. An arrival that moved there for the states (BRIDGE-THREAD-087) counts as one they joined.
  - Tests: `MotionPresenceTests.AHoverInAndOutDuringAUIThreadEntranceLeavesTheNextOneToTheCompositor`, `MotionPresenceTests.AUIThreadArrivalTakesAStateMidwayAlongAndGivesItBack`, `MotionPresenceTests.AnEntranceThatEndsAwayFromTheBaseKeepsTheStatesUntilItIsReverted`, `MotionPresenceTests.AnElementTakenOutDuringAUIThreadEntranceLeavesNothingBehind`, `MotionPresenceTests.AStateWhosePropertyAUIThreadArrivalTookGetsItBackAsItReturns`, `MotionPresenceTests.ACompletedArrivalThatRestsAwayFromTheBaseMovesWithAStateItCombinesWith`, `TriggerThreadTests.AStateJoinsATriggerOnTheUIThreadAndGoesBackWhenItEnds`, `TriggerThreadTests.ALoopAndAHeldStateThatOnlyATapKeptOnTheUIThreadBothReturn`

### Visibility

- **BRIDGE-MOTION-082** — While an element is not effectively visible (as BRIDGE-ATTACH-032 reads it), its looping states shall be paused, and shall resume where they stood when it is, unless something else paused them. One entered, resumed, replayed or attached meanwhile shall start paused.
  - Tests: `MotionVisibilityTests.HidingTheElementOrAnAncestorPausesTheLoopAndShowingResumesItFromItsPhase`, `MotionVisibilityTests.ALoopStartedWhileHiddenWaitsUntilShown`, `MotionVisibilityTests.ShowingDoesNotResumeAPauseMadeElsewhere`, `MotionVisibilityTests.ShowingDoesNotReviveALoopCanceledWhileHidden`
- **BRIDGE-MOTION-083** — Visibility shall not pause an animation that ends: a finite state, the finite form of a builder whose other form loops, or a return, which shall reach rest while hidden and stay there once shown.
  - Tests: `MotionVisibilityTests.AFiniteStateFinishesWhileHidden`, `MotionVisibilityTests.OnlyAFormThatLoopsPauses`, `MotionVisibilityTests.LeavingALoopWhileHiddenReachesRestAndStaysThere`
- **BRIDGE-MOTION-084** — The tracker shall watch visibility only while either form of some state loops forever.
  - Tests: `MotionVisibilityTests.VisibilityIsWatchedOnlyWhileAStateCanLoop`

### Reduced motion and diagnostics

- **BRIDGE-MOTION-056** — A state shall play its builder's `WhenReduced` form while `PrestoDefaults.ReducedMotion` is set, re-reading a state whose values were read under the other setting at its next transition, and, when the flags change while the state is held or playing and Following a change (BRIDGE-REDUCED) asks for a replay, playing the new form for the properties it holds from where they stand, including when the form it holds moves nothing.
  - Tests: `RecipeTests.TogglingReducedMotionTakesEffectAtTheNextTransition`, `RecipeTests.AnInteractionWorksAsAHoverStateAndReturnsToRest`, `StorefrontPageTests.WithReducedMotionOnAHoveredCardDoesNotMove`, `MotionStateTests.AHeldLoopingStateReplaysInItsNewFormWhenTheFlagFlips`, `MotionStateTests.AHeldFiniteStateKeepsItsValuesUntilLeft`, `MotionStateTests.AHeldLoopWhoseReducedFormIsEmptyLoopsOnceTheFlagClears`
- **BRIDGE-MOTION-057** — Under `ReduceAll`, every state animation, follower delays and staggers included, shall land at once.
  - Tests: `MotionOrchestrationTests.UnderReduceAllEveryChildLandsAtOnce`
- **BRIDGE-MOTION-058** — State animations shall be created under the diagnostics origin `"Motion"`.
  - Tests: `MotionStateTests.StateAnimationsCarryTheMotionOrigin`

### Defaults

- **BRIDGE-MOTION-059** (inherited) — When a `MotionState`'s `When` is not set, it shall be empty, so validating the state throws `ArgumentException`.
  - Tests: `MotionConditionTests.SelectorPartsAreRejectedWithTheStateSetterEscapeHatch`
- **BRIDGE-MOTION-060** (inherited) — When `StaggerChildren` is not set, followers shall not be staggered.
  - Tests: `MotionOrchestrationTests.ByDefaultTheParentPlaysTogetherAndChildrenGetNoDelayOrStagger`
- **BRIDGE-MOTION-061** — When `StaggerFrom` is not set, the stagger shall run from the first follower, as the core `Stagger` does (CORE-STAGGER).
  - Tests: `MotionOrchestrationTests.StaggerChildrenBeginsEachChildItsAmountAfterThePrevious`
- **BRIDGE-MOTION-062** (inherited) — When `DelayChildren` is not set, followers shall get no added delay.
  - Tests: `MotionOrchestrationTests.ByDefaultTheParentPlaysTogetherAndChildrenGetNoDelayOrStagger`
- **BRIDGE-MOTION-063** (inherited) — When `Order` is not set, it shall be `Together`.
  - Tests: `MotionOrchestrationTests.ByDefaultTheParentPlaysTogetherAndChildrenGetNoDelayOrStagger`

## Invariants

- At most one tracker per element, held in a private attached property; all runtime state lives there, never in `MotionState` or `MotionStates`.
- The tracker acts only on condition changes (classes, synthesized hover/press, `Motion.State`, list changes, attach/detach, and visibility for a looping state), never per frame; an idle or settled hover allocates nothing per tick.
- After a return to rest settles, the element carries no Presto animation and no animation-priority value for the returned properties.
- Each property has at most one winner; a transition never plays an animation for a property whose winner did not change.

## Edge cases

- Rebuilding the state list recreates every entry, so properties of states still holding replay their enter animation from where they stand to the same target (no visible change).
- A property uncovered by a leaving state goes to the lower state's final value, unless the lower state loops or keyframes it, which then plays again from where the property stands.
- A follower whose state does not change is not counted in the stagger, so stagger indices skip unaffected children.
- With no followers, `AfterChildren` plays the source at once; `BeforeChildren` with no own states adds nothing.
- Clearing a source's `Motion.State` releases followers through the same orchestration walk, so they return on its stagger.
- On the compositor a transition takes its properties over when it is created, delay included, and holds them where they stand until the delay ends (BRIDGE-THREAD-024). On the UI thread the animation it replaces plays on until then. So a property retargeted with a delay mid-flight, by `Leave` or a stagger, pauses on the compositor and keeps moving on the UI thread; both then go to the same value.
- A follower on the UI thread begins up to a frame before one on the compositor with the same delay, which counts from the commit that carries it (BRIDGE-THREAD-072).
- A state that took a property from a `Presence` arrival returns it to rest, the element's base, even where the arrival ended elsewhere.
- An arrival that starts after a state has taken hold (a show, a scroll reveal, an entrance held by `Wait`) takes the properties both name, which stay where it ends until the state next changes. States that joined it on the UI thread get them back as they return to the compositor.
- States that join an arrival or return from it play on from where they stand as after a rebuild: one in mid-transition takes its whole duration again, and a looping or keyframed one starts over.
- A property whose states change threads mid-flight passes through a stand, so its spring starts from rest; so does one a state takes from an animation of the other thread or from a layout transition (`MotionThreadTests.ASpringyStateStartsFromRestWhen`).
- Two state changes in one frame, such as one class removed and another added, start the second spring from rest, as the first has not begun (CORE-COMPOSITION, Edge cases). One `Motion.State` change is one transition and keeps the speed.
- On the UI thread the first frame after a takeover is up to 12 ms further along, the head start of CORE-TIMER-037, so a fast property makes one longer step there; on the compositor it does not.
- A looping state that takes a moving property over with a spring repeats the thrown spring in every iteration, as a replay does (CORE-COMPOSITION, Edge cases).
- A layout transition that takes `Translation` from a state starts from the element's slot, so a held lift is dropped at once and is back only when the state is next entered.
- While its states are on the compositor, an element's `Opacity`, transform shorthands and `Presto.GetAnimations` do not show them (BRIDGE-THREAD, Edge cases).
- A state that stays on the UI thread for a removed one's sake (BRIDGE-MOTION-077) moves to the compositor at the next rebuild or attach. Disposing a code-added state is not a rebuild, so it never moves the others.
- A `Leave` counts for the thread by every setting it has, although only its timing plays.
- Press stays on while the pointer is dragged off the element, until release or capture loss.
- A `StateTokens` flag and an enum value with the same name give one token.
- `StateTokens` as a style `Setter` value throws (BRIDGE-MOTION-069), since its target is the setter, not `Motion.State`; set it on the element.

## Threading and lifetime

- UI thread only, like every bridge type; animations run on the element's engine (`Presto.Engine` via `Presto.Animate`), or on the compositor with their mirrors on that engine (BRIDGE-MOTION-071).
- The tracker subscribes to the element's `Classes`, attach/detach and, only while needed, pointer and top-level events and `IsEffectivelyVisibleChanged` (through BRIDGE-ATTACH's `UnsafeAccessor`); `MotionStates.CollectionChanged` is subscribed only while the element is attached to the visual tree, so a shared `MotionStates` does not keep detached controls alive. `Release` unsubscribes them all. The element's attached property keeps the tracker alive; the tracker holds the element strongly.
- A code-added handle keeps its state until disposed; it does not hold the tracker beyond the element.

## Reduced motion

- Per builder: `WhenReduced` forms are honored, read at each transition. Without one, `ReduceAll` collapses state animations, including orchestration delays, so they land at once (CORE-REDUCED). Only a form that loops pauses while hidden (BRIDGE-MOTION-083).

## Allocation

- No per-frame work of its own; a list with a looping state adds one visibility handler, and a paused loop leaves the engine and the render loop idle. Transitions allocate their animations and small grouping dictionaries; the settled and idle states allocate nothing per tick (`BridgeAllocationTests.AHoverAllocatesOnlyAtItsTransitions`). Keeping a speed allocates at the takeover only: a tick of the thrown spring costs what any transform tween's does on the UI thread, and nothing on the compositor (`BridgeAllocationTests.ASpringyHoverInterruptedMidFlightTicksWithinBudget`).
- What a transition costs on the compositor, measured by hovering 50 cards in and out ten times a second with `PrestoAvalonia.Animate(card, builder, thread)` (Release, headless, fully warmed up, without the render thread's own work). The last column reuses the compiled tracks of each card's two directions:

  | Start, per transition | `UIThread` | `Compositor` | `Compositor`, cached tracks |
  |---|---:|---:|---:|
  | exact `Y`, `Opacity` | 1.0 µs, 2.8 KB | 3.4 µs, 9.3 KB | 2.2 µs, 8.2 KB |
  | sampled `X`, `Y` | 0.9 µs, 2.7 KB | 10 µs, 39 KB | 3.9 µs, 23 KB |
  | sampled `Opacity`, `OutBack` | 0.7 µs, 2.1 KB | 6.2 µs, 29 KB | 2.6 µs, 14 KB |
  | exact, interrupted mid-flight | 1.1 µs, 2.8 KB | 3.6 µs, 9.3 KB | 3.7 µs, 9.2 KB |
  | sampled `X`, `Y`, interrupted mid-flight | 0.9 µs, 2.7 KB | 10 µs, 39 KB | 11 µs, 39 KB |

  The six frames after a start then cost about 1 µs and 1 KB on the UI thread, and 0.3 µs and at most 0.1 KB for the mirror. The start times are below those in BRIDGE-THREAD's `UIThread` default decision.
- Sampling dominates a sampled start, but no per-state track cache is needed. The 1000 sampled transitions a second above take about 10 ms and 39 MB, 1% of the UI thread, and a real pointer makes a few a second. A cache would save 6 µs and 16 KB per settled transition, nothing for an interrupted one, whose seed is new each time, and would keep each element's compiled tracks alive.

## Provenance

- No upstream counterpart. The model follows Framer Motion's `whileHover`/`whileTap`/`whileFocus` and variants.

## Decisions

- **One static class, `Motion`, named for its meaning.** State motion is `Motion` (like `Presence` and `Connected`) with builder sugar `Hover`/`Press`/`Focus`, a `States` list of `MotionState { When, Motion, Leave }` and a `State` object whose tokens match named conditions; prebuilts stay on `Recipes`. Reason: named after the meaning, and `Motion` collides with nothing in Avalonia. Rejected: a Framer-style `While.Hover`; `Interact`.
- **Keep `Motion`; document the shadowing.** In C#, an enclosing namespace's members beat types brought in by `using`, so any app namespace named `Motion`, `Presence` or `Connected` shadows the Presto type and no library-side alias or `global using` can win; the guide's State motion section names the rule and the fix, an alias such as `using PrestoMotion = MonacoLabs.Presto.Motion;`. Tempo keeps its `Motion/` folder and its test alias as the documented consumer case. Reason: the pitfall is the language's, not the name's. Rejected: renaming `Motion` (it breaks every XAML use, and the same rule would hit whatever name replaces it); renaming Tempo's folder (it hides the pitfall instead of documenting it).
- **Conditions are ANDed tokens, not a selector engine.** A `When` is `:pseudo-class`, `.class` and a leading bare `Motion.State` name on the element itself; descendant, child and template parts throw. Reason: Presto parses no selectors. Rejected: a selector engine.
- **Selector reach goes through style setters on `Motion.State`.** "Hover the card, animate the arrow" is a style setter on the arrow's `Motion.State`; when the selector stops matching, the setter's value goes and the state leaves. Reason: Avalonia styles already give full selector power.
- **Sugar has a fixed order and focus means `:focus-visible`.** `Hover`, `Focus` and `Press` map to `:pointerover`, `:focus-visible` and a synthesized `:pressed`, ordered Hover < Focus < Press before the `States` and `LocalStates` entries, so press wins over hover; `When=":focus"` covers focus from any input, and focus is read from `Classes` like every pseudo-class. Reason: a mouse click should not play the focus motion.
- **`LocalStates` is a second list, ordered after `States`.** Reason: Avalonia gives a property one effective value, so a style's list and a local one can only both apply if they are separate properties, and putting the local list later matches local-over-style precedence. Rejected: reading `States` at both style and local priority (Avalonia has no public API for a value below the winning priority); `MotionStates.BasedOn` pointing at a resource list, which handles chains but makes the app move every style's list into a named resource first.
- **The name says intent, not a rule.** `LocalStates` may still be set from a style; then two styles setting it collide one level up, just as two styles setting `States` do. Reason: the common case is one themed list plus one local list, and that is what the name describes. Rejected: throwing when `LocalStates` comes from a style, which would block a legitimate second style layer.
- **Compose tokens in a markup extension, not in the tracker.** `{presto:StateTokens}` takes several bindings and provides one `MultiBinding` for `Motion.State`. Reason: `Motion.State` stays one value, so the propagation model (a follower reads its nearest source's one value) and orchestration need no change, and the extension uses only standard `MultiBinding` machinery. Rejected: a second token property such as `Motion.Flags`, since every propagation and orchestration rule would need a two-source version; a collection of `MotionToken { Name, When={Binding} }` items, since items in an attached list get no `DataContext` or name scope; a union of tokens from every ancestor that sets `Motion.State`, which breaks BRIDGE-MOTION-046 (an inner state scopes its subtree).
- **A true `bool` is named by its binding path's last member.** Reason: the flag needs a name, and the path already gives one, so `{Binding IsRunning}` reads as `When="IsRunning"` with nothing to repeat. A compiled binding's name comes from `CompiledBindingPath.ToString()`, public API with no reflection, so compiled and reflection bindings work alike and the extension stays trim- and AOT-clean. Rejected: a positional `Names="_ Running"` parameter (two lists to keep in step); asking the app for `{Binding IsRunning, Converter=…}` per flag (the converter boilerplate this removes); requiring reflection bindings, which the compiled path's text made unnecessary. A bool bound with an empty path (`{Binding}`) falls back to BRIDGE-MOTION-006 and contributes `True` or `False`.
- **Two to four bindings.** Reason: XAML positional arguments bind to constructors, and four covers every case seen; more is a sign the view model should expose an enum. Rejected: a `params` constructor, which the XAML compiler does not bind positionally.
- **Press is synthesized for every element.** The tracker keeps its own pressed flag from a left-button (or touch or pen) `PointerPressed`, seen with handled events, until a left release or capture loss, and `:pressed` reads only that flag. Reason: only `Button` and its subclasses set `:pressed`, and a Button that handles its own press must still count; a touch that becomes a scroll ends the press.
- **Entering uses the state's timing; leaving uses `Leave`, which only times.** A property leaving a state goes to the next winner or rest on the leaving state's `Leave` builder, else its own timing, and a value in `Leave` throws; per-property eases, durations and delays are timing, so they are accepted. Reason: not recorded; it mirrors `LayoutMotion`'s timing-only rule. The per-property delay had been rejected though the tracker applied it and the doc promised it.
- **A return to a looping or keyframed lower state resumes it.** A property handed back to a lower state that loops or keyframes it plays that state's builder again from where it stands, instead of landing on its final value on the leaving timing. Reason: a busy wobble under a hover lift should keep wobbling once the hover ends, as it does when the element arrives in that state (BRIDGE-MOTION-035). Rejected: landing on the final value, which froze the loop.
- **Hover is synthesized, not read from `:pointerover`.** The tracker keeps its own hover flag from `PointerEntered`/`PointerExited`, held while the pointer stays in the element's layout slot, and ignores `:pointerover` in `Classes`. Reason: a hover that lifts the element would otherwise flicker at its edge as the pointer falls out of the moved bounds. Rejected: `IsPointerOverProperty`, the original design's source.
- **A geometry returns to rest through `MorphTo`.** Reason: `Leave` cannot give a value, and a geometry tweened plainly is resampled as one open polyline, which drew a two-figure icon (Tempo's skip glyph) as one blob until the settle uncovered the real shape, so a hover morph went out as a morph and came back as a pop.
- **Rest is the base value, read as the property returns.** For an `AvaloniaProperty` rest is its value below `Animation` priority (its default when unset), and the tracker reverts its animation-priority value once the return completes; a shorthand's rest is its identity. Reason: a binding, style or local value changed mid-state is honored, and the revert does not snap because the values are already equal. Rejected: capturing rest before the first activation.
- **Values in a state are absolute.** Relative values and from-only tweens throw in a state. Reason: a relative value would accumulate on every re-entry, and a from-only tween is meaningless as a target.
- **A property with no rest throws when the state is set.** The tracker checks each property's rest as it reads a state. Reason: the return used to find the gap only when it started, throwing from an input or class-change handler with no caller to catch it.
- **Arrival snaps; detach reverts.** On attach the holding states are applied with `Presto.Set`; detach cancels and reverts every state animation while the definitions stay. Reason: a recycled container or a view shown again arrives in its state instead of replaying it. Rejected: an opt-in to animate initial states.
- **Shared `MotionStates` subscriptions live only while attached.** The tracker validates a `MotionStates` list synchronously when set (BRIDGE-MOTION-025), but subscribes to its `CollectionChanged` only while the control is attached to the visual tree, rebuilding its entries on attach before snapping active states. Reason: a style or `StaticResource` `MotionStates` outlives the controls that share it, so keeping `CollectionChanged` subscribed after detach rooted every detached control forever. Rejected: weak event wrappers per control, which add per-subscription indirection and allocation when visual-tree attach/detach already bounds active lifetime.
- **State animations compose by replace.** Each transition plays one animation per entering and per leaving state, covering only the properties whose winner changed, from where they stand. Reason: a hover during an entrance goes straight to the lift while the entrance keeps its other properties, the look the recipes are designed around.
- **Off for `Animate`, on for `Motion` states.** A state's builder and its `Leave` count as setting `PreserveVelocity` unless they say otherwise, while `Animate` leaves it off (CORE-ANIMATION). Reason: a state has no handle whose `Duration` or `Then` anyone reads, and it is interrupted all the time, where a stop shows as a hitch. Rejected: on everywhere, which changes existing animations silently; off everywhere, which leaves the hitch in the most common case; a `MotionState.PreserveVelocity` option, since the builder has the setting. Accepted: a springy state looks different from before when it is interrupted, and `PrestoDefaults.PreserveVelocity` cannot turn it off for states.
- **An element's states share one thread.** The tracker checks every state's motion, reduced form and `Leave` when its list is built, and uses the compositor only if all of them fit. Reason: states hand properties to each other, and a property handed between threads would be driven twice or jump. Rejected: choosing per state, which mixes threads on one property; choosing per property, which splits one builder into two animations with two clocks; keeping every state on the UI thread (the earlier position), which multiplied a hover's transform with that of an arrival on the compositor.
- **`Compositor` throws where a state is set, `PreferCompositor` notes the fallback once.** Reason: states are already validated at the setter, and the note is the one arrivals log.
- **A transition starts from the mirror.** An entering state takes the property from the running animation inside the compositor registry, so it starts where the element is drawn. Reason: this is BRIDGE-MOTION-015's "no jump" on the other thread.
- **A layout move is taken over from a stand.** A state moving `X` or `Y` first stands the element, on the compositor, where the layout transition has it. Reason: a transition has no mirror animation the registry can seed from, so the state began at the slot and the element jumped there. Rejected: seeding every compositor animation from the move, since one that animates `X` alone would leave `Y` stuck mid-way; states bring it to rest (BRIDGE-MOTION-076).
- **States handle an attach and a detach after `Presence`.** The tracker subscribes again behind a lifecycle tracker created later, and ignores the style setters an element loses as it leaves the logical tree. Reason: the order used to follow the order the properties were set in, so an arrival could take a held state's properties, and the states were reverted before the exit's snapshot, whose ghost then popped to rest.
- **States lend the element's own properties to an exit.** While `Presence` or `PrestoAvalonia.AnimateExit` snapshots the element, or `Presence` plays an exit on it on the UI thread, states on the compositor stand still on its own properties, and a transition meanwhile plays on the UI thread; they then move back as a rebuild does. Reason: both read the element, which the compositor never writes, and a compositor state beside a UI-thread exit would multiply with it. Rejected: reverting the states, which would lose the ones that still hold when the element is shown again.
- **States come back as a rebuild does.** States that joined an arrival or trigger on the UI thread return to the compositor when it ends, as they do after an exit; if it ended away from the base, they stay until it is reverted. Reason: the value it holds would multiply with them again. An opacity or brush it holds would show once the states let go of theirs, so it counts too. What borrows the states is kept on the element (`StateLoan`), one entry each. Reason: one ending cannot take them back from another, and an arrival can start before the element has states. Rejected: leaving them on the UI thread until the next attach, which would take every later hover off the render thread.
- **At rest nothing is held.** When a return to rest completes, its tracks and holds are released and the composition properties are identity, for the returned properties alone. Reason: BRIDGE-MOTION-019 promises no residue, and a local transform set later must apply.
- **Rest for an opacity or brush property is the base value on the compositor too, read as the return starts.** The compositor hold sits at `Animation` priority, so the base is readable under it. Reason: the return reads the value a binding, style or local value has set meanwhile.
- **An undecodable brush snaps, entering or returning.** A return to a base that has become an image, visual or drawing brush shows the base at once and releases the property; a state entered while such a brush is drawn plays its own brush as a from-to of that one value, so its timing, `End`, orchestration (BRIDGE-MOTION-080) and settling stay as they are while its other properties tween, and a loop holds it. Releasing a property on the UI thread also drops its tween, as releasing a compositor track does, so one still playing or looping cannot write it again. `PreferCompositor` still falls back for a base it cannot decode when the list is built. Reason: both start in an input handler, with no caller to catch the codec's throw; a composition brush has no tile kind, and a fade from transparent would punch a hole through to the backdrop. Rejected: fading from transparent; drawing the image as a composition brush; dropping the fallback, which would put every later transition of such an element through the snap.
- **The thread is read when the state list is built and on attach.** A later change applies at the next rebuild. Reason: switching an element whose states are holding needs a handover, for a setting that is written once. A rebuild does that handover in both directions: the element stands where it is drawn, and every property plays again from there, a return cut short included.
- **States that move different parts of one composition property stay on the UI thread.** With `X` in one state and `Y` in another, the compositor cannot carry the list, and the reason names the property and the channels; the forms of one state count as states of their own. Reason: the registry hands over a whole composition property, while states win per channel, so the second state would freeze the first's channel. Rejected: one animation per composition property fed by several states, since each state has its own clock, ease and loop.
- **A state brings the channels it takes along to rest.** An animation that is not a state's, such as an arrival still moving `X`, loses the whole `Translation` to a state moving `Y`. The state carries `X` to rest on its own timing; a loop would carry it back and forth, so there it lands at once. Reason: the channel would otherwise freeze mid-way and jump when the state settles.
- **A state's brush keyframes stay on the UI thread.** Reason: a composition brush draws one kind for the whole run (BRIDGE-THREAD-065), and whether keyframes do depends on the brush the state is entered from, so a list that passed the check could still throw from an input handler.
- **Hidden loops pause, finite states do not.** Effective visibility and "resume only what was paused here" are BRIDGE-ATTACH's, and the form that plays decides. Reason: a loop nobody sees keeps the engine, and on the compositor the render loop, awake; a finite state ends by itself, and its end value must be there when the element shows again. Rejected: pausing every state, which would show an element mid-transition.
- **The tracker holds its animations behind an internal `StateDriver`, which releases one property at a time.** Reason: one `Leave` animation can take some properties to rest while it hands others to a lower state that keeps holding them, so reverting the whole animation would drop both; and the tracker's layering and settling read the same on either thread. Rejected: widening the public `ThreadedAnimation`.
- **The tracker re-reads a state when the reduced flag has flipped.** A state whose values were read under the other setting is re-read at its next transition; a state already held keeps its values until left. Reason: a held finite state rests, so its next transition is soon enough; a looping one is replayed, see BRIDGE-REDUCED.
- **`Motion.State` propagates by explicit resolution.** A tracker without its own `Motion.State` reads the nearest visual ancestor's, re-resolved on attach and whenever an element sets or clears it; a source's change walks its descendants; classes still come from the follower, and a follower attached under an open source arrives snapped. Reason: one state on a parent then drives its subtree, as Framer Motion variants and Compose `updateTransition` do, where `Motion.States` was per element. Rejected: Avalonia property inheritance.
- **Orchestration times only followers whose winners change, by layout position.** Followers are ordered by layout-slot origin with render transforms ignored and delayed by `DelayChildren` plus the core `Stagger(StaggerChildren, From = StaggerFrom)`; `BeforeChildren` and `AfterChildren` sequence the source; `StaggerFrom` is a property of its own; under `ReduceAll` all land at once. A state animation still in its delay when retargeted is removed, not trimmed. A function-valued state delay is evaluated for the element before the orchestration delay is added. Reason: replace composition trims only begun tweens, so returning mid-stagger must never start a waiting child.
- **`Motion.StaggerFrom` rejects positional origins.** The property's coercion throws. Reason: followers are ordered, not placed, so an element or a point has no meaning there, and a setting without a meaning is rejected, not dropped. Rejected: the property's `validate` callback, which Avalonia does not run for a style setter.
- **Design mode tracks nothing.** The attached properties and `While*` both skip the tracker in design mode, and `While*` returns a handle that does nothing. Reason: the previewer should show controls at rest, not run their state machinery.
- **Features that manage their own lifetimes pass `WhenDetached.Continue`.** See BRIDGE-HELPERS.
- **Reduced motion is an app-set flag with a per-builder alternative.** See CORE-REDUCED.

## Non-goals

- No selector engine: descendant, child, template and functional selector parts are rejected; selector reach goes through style setters on `Motion.State`.
- No opt-in to animate the states that already hold at attach.
- One-shot triggers (`Animate.OnTapped`, `Animate.OnChanged`) are not states; see BRIDGE-ATTACH.
- Relative and from-only values in a state.

## Open items

- BRIDGE-MOTION-026: only the start-hovered half is pinned; that hover is listened for only while some `When` contains `:pointerover` is not observable without reaching into the tracker.
