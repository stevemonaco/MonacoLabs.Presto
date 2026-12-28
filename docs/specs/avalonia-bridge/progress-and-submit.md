---
id: BRIDGE-SUBMIT
title: Progress ring and submit button
package: MonacoLabs.Presto.Avalonia.Controls
namespaces:
  - MonacoLabs.Presto
  - MonacoLabs.Presto.Controls
sources:
  - MonacoLabs.Presto.Avalonia.Controls/Controls/ProgressRing.cs
  - MonacoLabs.Presto.Avalonia.Controls/SubmitButton.cs
  - MonacoLabs.Presto.Avalonia.Controls/SubmitState.cs
  - MonacoLabs.Presto.Avalonia.Controls/ChildHost.cs
types:
  - ProgressRing
  - SubmitButton
  - SubmitState
tests:
  - ProgressRingTests
  - SubmitButtonTests
upstream: []
depends:
  - CORE-PRESTO
  - CORE-REDUCED
  - BRIDGE-FOLLOW
  - BRIDGE-SHAPES
  - BRIDGE-CODECS
  - BRIDGE-RECIPES
  - CORE-SPRING
  - BRIDGE-TOKENS
---

# Progress ring and submit button

## Purpose

Two value-and-state prebuilts. `ProgressRing` is a determinate ring, whole or segmented, that draws its `Value` as it is and doubles as a hold-to-confirm control that raises `HoldStarted`, `HoldCanceled` and `Confirmed` and executes its `Command` when full; easing a value onto it is `Follow`'s job (`{presto:Follow}`, `Follow.Bind`, or `Follow.Draw` on a bare shape, all in BRIDGE-FOLLOW). `SubmitButton` is an attached recipe on any `Button` that collapses it to a spinner while work runs, draws a check or cross with `Recipes.DrawIn` (BRIDGE-RECIPES), and springs back to its own values.

## Requirements

### Progress ring: drawing

- **BRIDGE-SUBMIT-001** — The ring shall draw one track arc and one fill arc per segment, the fills over the tracks, stroked `Thickness` wide with round caps in `Track` and `Fill`.
  - Tests: `ProgressRingTests.ItDrawsItsValueAcrossItsSegments`
- **BRIDGE-SUBMIT-002** — The arcs shall run clockwise from the top on a circle of radius `(min(width, height) − Thickness) / 2` centered in the ring's arranged size.
  - Tests: `ProgressRingTests.ItDrawsItsValueAcrossItsSegments`
- **BRIDGE-SUBMIT-003** — With one segment, the arc shall be the whole circle with no gap; with several, each shall span `360° / Segments` less `Gap`, the gap clamped to the segment's span and split evenly at both ends.
  - Tests: `ProgressRingTests.ItDrawsItsValueAcrossItsSegments`
- **BRIDGE-SUBMIT-004** — Segment `i` of `n` shall draw the share `clamp(Value · n − i, 0, 1)` of its arc from its start, written through the shape's `"Draw"` dashes.
  - Tests: `ProgressRingTests.ItDrawsItsValueAcrossItsSegments`
- **BRIDGE-SUBMIT-005** — When `Value` changes, the ring shall redraw at once with no easing of its own.
  - Tests: `ProgressRingTests.AHoldFillsTheRingAndConfirmsAtOneThenRewindsOnRelease`
- **BRIDGE-SUBMIT-006** (inherited) — When `Segments`, `Fill` or `Track` changes, the ring shall rebuild its arcs; when `Gap` or `Thickness` changes, it shall reshape them on the next arrange.
  - Tests: `ProgressRingTests.ChangingSegmentsOrBrushesRebuildsTheArcsAndGapOrThicknessReshapesThemOnTheNextArrange`
- **BRIDGE-SUBMIT-007** (inherited) — When `Segments` is set to 0 or less, the setter shall throw `ArgumentException`.
  - Tests: `ProgressRingTests.ANonPositiveSegmentCountThrows`
- **BRIDGE-SUBMIT-008** (inherited) — The ring shall measure to zero and take the size it is arranged at.
  - Tests: `ProgressRingTests.ItMeasuresToZeroAndTakesTheSizeItIsArrangedAt`
- **BRIDGE-SUBMIT-009** (inherited) — The ring shall be hit anywhere in its bounds, its hole included.
  - Tests: `ProgressRingTests.AHoldFillsTheRingAndConfirmsAtOneThenRewindsOnRelease`
- **BRIDGE-SUBMIT-049** — The ring shall propagate `Thickness` directly to its arcs with no per-arc bindings, so replaced arcs are never retained when rebuilding and `Thickness` stays in sync across detach and re-attach.
  - Tests: `ProgressRingTests.RebuildingArcsDisposesPreviousThicknessBindingsSoOldPathsAreCollectable`

### Progress ring: hold to confirm

- **BRIDGE-SUBMIT-010** (inherited) — While `HoldDuration` is greater than 0, the ring shall be focusable; otherwise it shall not be, and it shall take no holds.
  - Tests: `ProgressRingTests.SpaceHoldsTheRingWhileFocused`
- **BRIDGE-SUBMIT-011** — When pressed with the left button (or touch) while `HoldDuration` is positive, the ring shall capture the pointer, handle the press and animate `Value` linearly to 1 over `HoldDuration × max(0, 1 − Value)`.
  - Tests: `ProgressRingTests.AHoldFillsTheRingAndConfirmsAtOneThenRewindsOnRelease`
- **BRIDGE-SUBMIT-012** — When Space or Enter goes down while the ring is focused, `HoldDuration` is positive and no hold stands, the ring shall start a hold and handle the key; a repeated key-down during a hold shall not restart it. A hold stands from its start until it is let go, confirmed or not.
  - Tests: `ProgressRingTests.SpaceHoldsTheRingWhileFocused`
- **BRIDGE-SUBMIT-013** — When a hold reaches 1, the ring shall raise `Confirmed` once.
  - Tests: `ProgressRingTests.AHoldFillsTheRingAndConfirmsAtOneThenRewindsOnRelease`
- **BRIDGE-SUBMIT-014** — When the input that started the hold is let go (the pointer's capture is lost, or the key goes up), or the ring loses focus, is disabled, stops being effectively visible or detaches, the ring shall stop the hold and rewind `Value` to what it was when the hold began over `Tokens.Short` on `Tokens.Ease`, whether or not it confirmed; when it stops being effectively visible or detaches, the rewind shall land at once.
  - Tests: `ProgressRingTests.AHoldFillsTheRingAndConfirmsAtOneThenRewindsOnRelease`, `ProgressRingTests.ReleasingBeforeOneRewindsWithoutConfirming`, `ProgressRingTests.AHoldEndsWhenTheRingLosesFocusIsDisabledHiddenOrDetached`, `ProgressRingTests.AHoldStartedHandlerThatMovesFocusCancelsTheHold`
- **BRIDGE-SUBMIT-050** — While a hold stands, a press or a key-down shall start no other hold, and letting go of an input that did not start it shall not end it.
  - Tests: `ProgressRingTests.ASecondInputDuringAHoldStartsNothing`
- **BRIDGE-SUBMIT-015** (inherited) — When the rewind lands, its animation shall be reverted, so `Value` ends on its own value.
  - Tests: `ProgressRingTests.ReleasingBeforeOneRewindsWithoutConfirming`
- **BRIDGE-SUBMIT-016** — Releasing before the ring is full shall not raise `Confirmed`.
  - Tests: `ProgressRingTests.ReleasingBeforeOneRewindsWithoutConfirming`
- **BRIDGE-SUBMIT-017** — While `Presto.Defaults.ReducedMotion` is true, a hold shall still fill over its full time, and the rewind shall land at once.
  - Tests: `ProgressRingTests.ReleasingBeforeOneRewindsWithoutConfirming`
- **BRIDGE-SUBMIT-043** — When a hold starts, the ring shall raise `HoldStarted` once, before `Value` begins to move.
  - Tests: `ProgressRingTests.AHoldRaisesHoldStartedOnceByPointerAndByKey`
- **BRIDGE-SUBMIT-044** — When a hold stops before `Value` reaches 1, the ring shall raise `HoldCanceled` once as its rewind starts; a hold that raised `Confirmed` shall raise no `HoldCanceled` when let go.
  - Tests: `ProgressRingTests.ReleasingShortRaisesHoldCanceledOnceAndAConfirmedReleaseRaisesNone`, `ProgressRingTests.AHoldEndsWhenTheRingLosesFocusIsDisabledHiddenOrDetached`, `ProgressRingTests.ACommandThatDisablesTheRingAsItConfirmsRaisesNoHoldCanceled`
- **BRIDGE-SUBMIT-045** — When a hold reaches 1, the ring shall raise `Confirmed` and then, if `Command.CanExecute(CommandParameter)` is true, execute `Command` with `CommandParameter`.
  - Tests: `ProgressRingTests.AConfirmedHoldExecutesTheCommandAfterConfirmed`
- **BRIDGE-SUBMIT-046** — While `Command` is set and `CanExecute(CommandParameter)` is false, the ring shall be disabled and take no holds; it shall query again on `CanExecuteChanged` and when `Command` or `CommandParameter` changes.
  - Tests: `ProgressRingTests.ACommandThatCannotExecuteDisablesTheRingAndFollowsCanExecuteChanged`

### Progress ring: accessibility

- **BRIDGE-SUBMIT-052** — While `HoldDuration` is 0, the ring shall be a `ProgressBar` to automation, a read-only range from 0 to 1 whose value is `Value` clamped to it; setting the range shall throw `InvalidOperationException`.
  - Tests: `ProgressRingTests.ToAutomationItIsAReadOnlyRangeFromZeroToOne`
- **BRIDGE-SUBMIT-053** — While `HoldDuration` is greater than 0, the ring shall be a `Button` to automation that offers neither Invoke nor a range and reports no value; a change of `HoldDuration` shall change what the same peer offers.
  - Tests: `ProgressRingTests.ToAutomationARingHeldToConfirmIsAButtonWithNeitherInvokeNorRange`, `ProgressRingTests.AHoldReportsNoValueToAutomation`
- **BRIDGE-SUBMIT-054** — When `Value` changes, the ring shall report the value it has one second of engine time later to automation, once for all the changes in that second and not at all when it is back at the value last reported.
  - Tests: `ProgressRingTests.AFollowedValueIsReportedToAutomationOnceAndNotPerFrame`, `ProgressRingTests.AValueThatNeverRestsIsReportedToAutomationOnceASecond`

### Submit button: state

- **BRIDGE-SUBMIT-018** — When `State` first changes on a button, the button shall get a layer holding a spinner (a three-quarter arc) and a mark, both 20 × 20, stroked 2.5 DIPs with round caps and joins in the button's `Foreground`, centered and not hit-testable.
  - Tests: `SubmitButtonTests.RunShowsBusyThenTheOutcomeThenSpringsBack`
- **BRIDGE-SUBMIT-019** — The layer shall be appended as a visual and logical child of the button, re-appended at each collapse if a re-template dropped it and as soon as a template is applied while the button is collapsed, with the new content hidden, and arranged at the button's bounds whenever they change; each children list shall hold it once.
  - Tests: `SubmitButtonTests.TheLayerIsAChildOfTheButtonArrangedAtItsBoundsAndReHostedAfterARetemplate`, `SubmitButtonTests.ARetemplateWhileBusyKeepsTheSpinner`
- **BRIDGE-SUBMIT-020** — When the state becomes `Busy`, `Succeeded` or `Failed` while the button is not collapsed, the button shall record its width, corner radius and background, animate `Width` from its width to its height and `CornerRadius` to half its height over `Tokens.Medium` on `Tokens.Ease`, and fade its presenter's content to 0 over the shorter of that and `Tokens.Short`.
  - Tests: `SubmitButtonTests.RunShowsBusyThenTheOutcomeThenSpringsBack`
- **BRIDGE-SUBMIT-021** — When the state becomes `Busy`, the mark shall be erased, the spinner shall fade in over `Tokens.Short` and spin with `Recipes.Spinner()` unless it already spins.
  - Tests: `SubmitButtonTests.RunShowsBusyThenTheOutcomeThenSpringsBack`
- **BRIDGE-SUBMIT-022** — When the state leaves `Busy`, the spinner shall pause, fade out over `Tokens.Short` and then have its spin reverted.
  - Tests: `SubmitButtonTests.RunShowsBusyThenTheOutcomeThenSpringsBack`
- **BRIDGE-SUBMIT-023** — When the state becomes `Succeeded` or `Failed`, the mark shall become `Draws.Check` or `Draws.Cross` and draw in from nothing with `Recipes.DrawIn()`.
  - Tests: `SubmitButtonTests.RunShowsBusyThenTheOutcomeThenSpringsBack`
- **BRIDGE-SUBMIT-024** — When the state becomes `Succeeded` with a `SuccessBrush`, or `Failed` with a `FailureBrush`, the button's `Background` shall animate to that brush over `Tokens.Medium`; with no brush, the background shall be left alone.
  - Tests: `SubmitButtonTests.RunShowsBusyThenTheOutcomeThenSpringsBack`
- **BRIDGE-SUBMIT-025** — When the state becomes `Idle` while collapsed, the mark shall erase with `Recipes.DrawOut` over `Tokens.Short`, the content shall fade back to 1 over `Tokens.Medium`, and `Width`, `CornerRadius` and (when tinted) `Background` shall return to their recorded values on `Springs.Gentle`.
  - Tests: `SubmitButtonTests.RunShowsBusyThenTheOutcomeThenSpringsBack`
- **BRIDGE-SUBMIT-026** — When the expand and the content fade land, their animations shall be reverted, so the button ends on its own local or styled width, corner radius, background and content opacity.
  - Tests: `SubmitButtonTests.RunShowsBusyThenTheOutcomeThenSpringsBack`
- **BRIDGE-SUBMIT-027** (inherited) — When the state becomes `Idle` while not collapsed, the button shall not change size.
  - Tests: `SubmitButtonTests.IdleBeforeTheFirstLayoutLeavesTheButtonAlone`
- **BRIDGE-SUBMIT-028** (inherited) — When the state moves between `Succeeded` and `Failed`, or from either back to `Busy`, the button shall stay collapsed and swap the mark or spinner without re-collapsing.
  - Tests: `SubmitButtonTests.MovingBetweenOutcomesAndBackToBusyStaysCollapsedAndSwapsTheMark`
- **BRIDGE-SUBMIT-051** — When `State` leaves `Idle` before the button has been arranged with a size, the button shall collapse at once when it first is, showing the state it has then; back at `Idle` before that, it shall change nothing.
  - Tests: `SubmitButtonTests.BusyBeforeTheFirstLayoutShowsCollapsed`, `SubmitButtonTests.IdleBeforeTheFirstLayoutLeavesTheButtonAlone`

### Submit button: Run

- **BRIDGE-SUBMIT-029** (inherited) — `Run` shall set `State` to `Busy` with `SetCurrentValue`, so a binding on it survives, and await `work` without rethrowing its fault or cancellation.
  - Tests: `SubmitButtonTests.AFaultedRunFailsWithoutThrowing`
- **BRIDGE-SUBMIT-030** — When `work` ends, `Run` shall set `Succeeded` if it ran to completion and is not a `Task<bool>` returning false, and `Failed` otherwise.
  - Tests: `SubmitButtonTests.RunShowsBusyThenTheOutcomeThenSpringsBack`, `SubmitButtonTests.AFaultedRunFailsWithoutThrowing`
- **BRIDGE-SUBMIT-031** — `Run` shall hold the outcome for `Tokens.Medium + Tokens.Long` of engine time with `Presto.Delay`, then set `Idle` and return whether the work succeeded.
  - Tests: `SubmitButtonTests.RunShowsBusyThenTheOutcomeThenSpringsBack`, `SubmitButtonTests.AFaultedRunFailsWithoutThrowing`
- **BRIDGE-SUBMIT-047** — When `Run` is called on a button while an earlier `Run` on it is in progress, the earlier run shall stop writing `State`, and still await its work, hold and return its own outcome.
  - Tests: `SubmitButtonTests.ASecondRunTakesTheButtonOverAndTheFirstStillReturnsItsOutcome`

### Submit button: reduced motion

- **BRIDGE-SUBMIT-032** — While `Presto.Defaults.ReducedMotion` is true at a state change, the collapse, spinner fade, tint, content fade and expand shall land at once, and the spinner shall not spin.
  - Tests: `SubmitButtonTests.ReducedStatesSwapWithoutMotion`
- **BRIDGE-SUBMIT-033** — While `Presto.Defaults.ReducedMotion` is true, the mark shall be drawn in on its first frame, as `Recipes.DrawIn` does under the flag.
  - Tests: `SubmitButtonTests.ReducedStatesSwapWithoutMotion`

### Submit button: accessibility

- **BRIDGE-SUBMIT-055** — In every state the button shall keep the name, role, Invoke and content it has in the automation tree while `Idle`, and the spinner and the mark shall add no element.
  - Tests: `SubmitButtonTests.InEveryStateItIsTheSameButtonToAutomation`

### Defaults

- **BRIDGE-SUBMIT-034** (inherited) — When `Value` is not set, the ring shall draw no fill.
  - Tests: `ProgressRingTests.ByDefaultItDrawsNoFillOverOneWholeFaintTrackFourDipsWide`
- **BRIDGE-SUBMIT-035** (inherited) — When `Segments` is not set, the ring shall draw one whole arc.
  - Tests: `ProgressRingTests.ByDefaultItDrawsNoFillOverOneWholeFaintTrackFourDipsWide`
- **BRIDGE-SUBMIT-036** (inherited) — When `Gap` is not set, the gap between segments shall be 6°.
  - Tests: `ProgressRingTests.ByDefaultItDrawsNoFillOverOneWholeFaintTrackFourDipsWide`
- **BRIDGE-SUBMIT-037** (inherited) — When `Thickness` is not set, the arcs shall be stroked 4 DIPs wide.
  - Tests: `ProgressRingTests.ByDefaultItDrawsNoFillOverOneWholeFaintTrackFourDipsWide`
- **BRIDGE-SUBMIT-038** (inherited) — When `Fill` is not set, the fill arcs shall be opaque white.
  - Tests: `ProgressRingTests.ByDefaultItDrawsNoFillOverOneWholeFaintTrackFourDipsWide`
- **BRIDGE-SUBMIT-039** (inherited) — When `Track` is not set, the track arcs shall be white at 40 % opacity (`#66FFFFFF`).
  - Tests: `ProgressRingTests.ByDefaultItDrawsNoFillOverOneWholeFaintTrackFourDipsWide`
- **BRIDGE-SUBMIT-040** (inherited) — When `HoldDuration` is not set, it shall be 0 and the ring shall take no holds.
  - Tests: `ProgressRingTests.WithoutAHoldDurationItTakesNoHolds`
- **BRIDGE-SUBMIT-048** — When `Command` and `CommandParameter` are not set, they shall be null and the ring shall take holds as it did without them.
  - Tests: `ProgressRingTests.WithoutACommandTheRingIsEnabledAndAHoldConfirms`
- **BRIDGE-SUBMIT-041** (inherited) — When `SubmitButton.State` is not set, the button shall be `Idle`.
  - Tests: `SubmitButtonTests.AnUnsetStateIsIdleAndLeavesTheButtonAlone`
- **BRIDGE-SUBMIT-042** (inherited) — When a binding to `SubmitButton.State` names no mode, it shall bind two-way.
  - Tests: `SubmitButtonTests.ABindingWithNoModeWritesTheStateBack`

## Invariants

- A ring's fills never draw more than their arcs, whatever `Value` is.
- A submit button that returns to `Idle` from a collapse ends on its own values, not on recorded copies of them.
- One submit layer per button, created on the first state change.

## Edge cases

- `Value` outside 0–1 is not clamped as a property; each segment's share is.
- A hold started at `Value` 1 or above takes 0 ms and confirms at once.
- A key-up of Space or Enter with no hold running does nothing.
- The width a collapse records is the button's rendered width, so a button mid-layout-animation expands back towards that frame's width before reverting.
- A faulted `work` passed to `Run` stays unobserved unless the caller observes it.

## Threading and lifetime

- UI thread only. The ring's hold and rewind are bridge animations on the ring's `Value`; the ring subscribes to its `Command`'s `CanExecuteChanged` only while attached to the visual tree and propagates `Thickness` directly to its arcs with no per-arc bindings (so replaced arcs are never retained and detach/reattach keeps `Thickness` in sync); the submit button's parts and its latest run's token live in private attached properties on the button for its lifetime. `Run`'s continuations resume on the caller's synchronization context.

## Reduced motion

- Ring: the drawing is immediate anyway; a hold keeps its full time (the wait is the confirmation), the rewind lands at once. Easing a bound value is `Follow`'s and snaps there (BRIDGE-FOLLOW).
- Submit button: read at each state change, every state shows at once and the spinner stands still. `Run`'s outcome hold keeps its length.

## Allocation

- The ring redraws by writing dash arrays on `Value` changes; its geometry is rebuilt only when the arranged size, `Segments`, `Gap` or `Thickness` change. An automation peer, made only when a client asks for one, allocates one event at most once a second as `Value` changes, and nothing per change. The submit button allocates its animations per state change, off the tick path.

## Provenance

- No upstream counterpart.

## Decisions

- **The ring draws its value as it is.** `ProgressRing` has no easing of its own; easing comes from `{presto:Follow}`, `Follow.Bind` or `Follow.Draw` (BRIDGE-FOLLOW). Reason: those already snap under reduced motion and draw a `MotionValue` unsmoothed, while easing every change in the ring would lag a value driven each frame.
- **A hold keeps its time under reduced motion.** Reason: the hold's wait is the confirmation.
- **The submit button is an attached form.** `SubmitButton.State` (Idle/Busy/Succeeded/Failed) on any `Button`, set by a view model or by `SubmitButton.Run(button, work)`, with the spinner and mark in a layer appended to the button's visual and logical children and arranged at its bounds. Reason: a view model binds the state, a handler awaits `Run`, and the button keeps its own template and content, so no content needs a part. Rejected: a templated control or a builder chain.
- **The outcome is drawn in, not morphed.** A check or a cross is drawn with `Recipes.DrawIn` after the spinner fades. Reason: the spinner's arc stops at whatever angle the wait left it, and a cross is two strokes. Rejected: a `MorphTo` of the spinner's arc.
- **The expand reverts when it lands.** Collapsing and expanding animate `Width`, `CornerRadius` and, with a success or failure brush, `Background`, and the expand's animations are reverted on landing. Reason: the button ends on its own local or styled values.
- **The expand does not overshoot.** It lands on `Springs.Gentle`. Reason: a matter of taste; a submit button that settles without a bounce reads as calm. An overshoot would no longer wobble the label, since animated sizes snap to four device pixels (BRIDGE-TARGETS-033), except by one device pixel at scalings that put its centering on a half-pixel tie, such as 125%. Rejected: `Springs.Bouncy`.
- **Run reports success unless the work failed.** The outcome is success unless the task faulted, was canceled or returned false, and it is shown for `Tokens.Medium + Tokens.Long`. Reason: not recorded.
- **The ring executes `Command` after raising `Confirmed`.** Same order as `Button`, which raises `Click` before its command. Reason: a handler that animates the confirm runs before the view model reacts to it. Rejected: a command that replaces the event.
- **A command that cannot execute disables the ring.** While `Command.CanExecute(CommandParameter)` is false, the ring's `IsEffectivelyEnabled` is false, so it takes no presses, keys or focus; it re-queries on `CanExecuteChanged`, subscribed only while attached. Reason: Avalonia's `Button` behaves this way, and a hold that fills to a confirmation that does nothing reads as broken. Rejected: holding normally and skipping the command at 1.
- **`HoldStarted` and `HoldCanceled` are plain CLR events, like `Confirmed`.** Reason: all three describe one control's hold and are handled on that control; a routed event would bubble to ancestors that have no reason to handle it. Rejected: routed events, and an `IsHolding` property (a "was pressed since it opened" check is a latch over an event, not a state).
- **`HoldCanceled` fires only for a hold that ends short.** It is raised as the rewind starts, before `Value` moves back. Reason: an early release is the moment to react, and a release after `Confirmed` is not a cancel. Rejected: a `HoldEnded` with a confirmed flag, which every handler would have to filter.
- **A hold ends when the ring stops being the thing held.** Losing focus, being disabled, not being effectively visible and detaching all let go of it, a pointer's hold as well as a key's, so an app that moves focus in `HoldStarted` cancels the hold. Off screen the rewind lands at once, since the animations of a detached control pause. Reason: Avalonia's `Button` drops its press on `LostFocus`, and Avalonia clears focus on a disabled, hidden or detached element and when the window is deactivated, which covers mouse and keys; a touch focuses only on release, so a touch hold needs the other three. Rejected: checking the state only as the hold confirms, which leaves the ring filled and a hold standing.
- **The first input owns the hold.** While a hold stands, another press is still captured and handled, and another key handled, but starts nothing, and the key's release does not end a pointer's hold, nor the reverse. Reason: a second input would restart the fill from the middle, rewind to the wrong value and, after a confirmation, confirm again with no wait. Rejected: a pointer press during a key hold starting a new hold, as it did.
- **A submit button collapses once it has a size.** A state set while the button's bounds are empty shows on the first `Bounds` change that gives it a size, its collapse at duration 0. Reason: a bound `State` can be `Busy` as the page loads, when the width to come back to is still 0, and there is nothing on screen to move from. Rejected: collapsing at once, which records that 0 and leaves the button 0 wide until it is idle.
- **A re-template re-hosts the layer at once.** A template applied while the button is collapsed gets the layer appended and its content hidden, once the presenter has built it. The layer is added to each children list only when it is not in it, since a re-template clears the visual children but not the logical ones. Reason: a theme change mid-work would otherwise lose the spinner and show the label in the collapsed circle. Rejected: re-hosting only at the next collapse, and adding to both lists together, which leaves a logical duplicate each round.
- **The latest `Run` owns the button.** Each run takes a token, and a run whose token is stale writes no `State`; it still awaits its work, holds for its outcome and returns its own result. Reason: the work has already started when `Run` is called, so refusing the second run would lose its outcome, and with no guard the first run's late `Idle` collapses the second's spinner. Rejected: throwing `InvalidOperationException` (the caller's task is already running); queueing the second run (the button would show a stale outcome first).
- **The outcome hold runs on engine time.** `Run` waits with `Presto.Delay`, while `work` keeps whatever clock the caller gave it. Reason: the hold is a beat between the mark drawing in and the expand, so it scales with the animations around it under the engine's speed or a DevTools slow-motion. Rejected: `Task.Delay`, which would leave the hold at full length while the animations slow.
- **The ring propagates `Thickness` directly to its arcs with no per-arc bindings.** Each arc sets `StrokeThickness = Thickness` when built, and `OnPropertyChanged` updates `StrokeThickness` on every child arc when `ThicknessProperty` changes. Reason: Avalonia's property observable roots subscribers on the ring, so per-arc `GetObservable(ThicknessProperty)` bindings would retain replaced `Path`s unless tracked and disposed across rebuild, detach, and re-attach; direct propagation keeps unattached, rebuilt, and detached/re-attached rings in sync with no subscriptions or tracking state. Rejected: per-arc observable bindings with manual disposal tracking (extra machinery for a property `OnPropertyChanged` already handles); binding only while attached (breaks unattached `Arrange` behavior).
- **A ring held to confirm offers no Invoke.** It is confirmed by holding Space or Enter, and the app says so in `AutomationProperties.HelpText`. Reason: the hold exists to prevent accidents (Tempo clears all data with it), and an Invoke would confirm at once. Rejected: an Invoke that confirms, and one that starts a hold, which would finish it unattended.
- **A ring reports its value at most once a second.** The first change starts a second of engine time, and the value at its end is reported; reading the range always gives the current value. Reason: `Value` changes on every frame while it is followed, which would flood a screen reader, and a followed jump usually lands within the second, so it is heard once, at its end. Rejected: reporting each change, as Avalonia's `ProgressBar` does; reporting once the value rests, which leaves a ring that follows a steadily moving value, such as Tempo's Focus ring, silent until it stops.

## Non-goals

- An indeterminate ring (use `Recipes.Spinner` on a shape), a start offset other than the top, or counter-clockwise drawing.
- Easing `Value` inside the ring (see Decisions: the ring draws its value as it is).
- A templated submit control or a morph from the spinner arc into the mark (see Decisions).

## Open items

None.
