---
id: BRIDGE-CONNECTED
title: Connected animations from XAML
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto.Avalonia/Connected.cs
  - MonacoLabs.Presto.Avalonia/ConnectedRole.cs
types:
  - Connected
  - ConnectedRole
tests:
  - ConnectedTests
  - AnimateLayoutAttachedTests
upstream: []
depends:
  - BRIDGE-LAYOUT
  - BRIDGE-THREAD
  - BRIDGE-DECLLAYOUT
  - BRIDGE-PRESENCE
  - CORE-BUILDER
  - CORE-DIAGNOSTICS
---

# Connected animations from XAML

## Purpose

Six attached properties give MVVM navigation connected animations with no code-behind: `Key` marks elements in two views as the same thing, `Role` says which way an element flies, `Motion` says how it arrives, `MotionOut` how the flight out of it moves, `Anchor` makes an element enter alongside a keyed flight without flying, and `AnchorAround` makes everything in a container enter that way except what is flying. Keyed elements record where they are drawn while attached, prepare their key when they leave, and claim it when they arrive, as their role allows. Flights are shared-element layout transitions (BRIDGE-LAYOUT); anchored entrances are compositor animations (BRIDGE-THREAD).

## Requirements

### Arriving

- **BRIDGE-CONNECTED-001** — When an element with a `Key` whose `Role` is not `Source` attaches while another attached element whose `Role` is not `Destination` holds the same key, it shall fly from where that element is drawn now into its own slot.
  - Tests: `ConnectedTests.CoexistingViewsFlyFromTheLiveElementAndLeaveNothingPrepared`, `ConnectedTests.ADestinationFliesFromTheSourceAndShowsAtRestWhenRebuilt`
- **BRIDGE-CONNECTED-002** — When an element with a `Key` whose `Role` is not `Source` attaches and no element it can fly from is attached, it shall fly from the key's prepared entry, consuming it.
  - Tests: `ConnectedTests.AContentSwapFliesTheArrivingElementFromWhereTheLeavingOneWasDrawn`, `ConnectedTests.AContentSwapFliesOutOfAScrolledList`, `ConnectedTests.ADestinationFliesFromTheSourceAndShowsAtRestWhenRebuilt`
- **BRIDGE-CONNECTED-028** — When an element whose `Role` is `Source` attaches, it shall not fly, shall start no entrance, and shall discard the key's prepared entry.
  - Tests: `ConnectedTests.ASourceNeverFliesInAndDropsAnyPreparedEntry`
- **BRIDGE-CONNECTED-003** — When neither exists, or the prepared entry is more than three seconds old, the arriving element shall not animate.
  - Tests: `ConnectedTests.AFirstLoadWithNothingPreparedAnimatesNothing`, `ConnectedTests.APreparedRectIsTakenWithinThreeSecondsAndExpiresAfter`
- **BRIDGE-CONNECTED-004** — A flight shall be a one-shot `PositionAndSize` shared-element transition with the arriving element's `Motion`, else the leaving element's `MotionOut`, else `DefaultMotion`; the leaving element's `Motion` shall never be used.
  - Tests: `ConnectedTests.AFlightTakesTheArrivingMotionThenTheLeavingMotionOutThenTheDefault`
- **BRIDGE-CONNECTED-005** — A flight shall follow BRIDGE-LAYOUT's builder rules, so a `Motion` or `MotionOut` the layout transition cannot honor on a keyed element throws `NotSupportedException` when it or `Key` is set, not when an element arrives.
  - Tests: `ConnectedTests.AMotionTheElementsRoleCannotCarryThrowsWhereItIsSet`, `ConnectedTests.AMotionOutAFlightCannotCarryThrowsWhereItIsSet`
- **BRIDGE-CONNECTED-006** — Setting or changing `Key` on an element that is already attached shall re-register it without flying.
  - Tests: `ConnectedTests.ChangingTheKeyOfAnAttachedElementDoesNotFly`
- **BRIDGE-CONNECTED-029** — Changing `Role` on an attached element shall not fly it, and shall apply to its next leave and to the next arrival.
  - Tests: `ConnectedTests.ChangingTheRoleOfAnAttachedElementDoesNotFlyItAndAppliesToItsNextLeaveAndTheNextArrival`
- **BRIDGE-CONNECTED-007** — When a keyed flight takes over an element that has `Animate.Layout`, the flight shall win its move and the layout property shall take over again once it lands (BRIDGE-DECLLAYOUT).
  - Tests: `AnimateLayoutAttachedTests.AConnectedFlightWinsItsMoveAndTheLayoutPropertyResumesAfterIt`

### Leaving

- **BRIDGE-CONNECTED-008** — While an element with a `Key` is attached, it shall record its on-screen layout slot on every layout pass.
  - Tests: `ConnectedTests.AContentSwapFliesOutOfAScrolledList`
- **BRIDGE-CONNECTED-009** — When a keyed element whose `Role` is not `Destination` detaches and no other attached element holds its key, it shall prepare the key from its last recorded slot moved by its render-transform translation and its live transition's offset and scale, so leaving mid-flight flies the next arrival from where it was drawn.
  - Tests: `ConnectedTests.AContentSwapFliesTheArrivingElementFromWhereTheLeavingOneWasDrawn`, `ConnectedTests.LeavingMidFlightFliesTheNextArrivalFromWhereTheLeavingElementWasDrawn`, `ConnectedTests.AReaderOpenedFromAVirtualizedRowAndClosedMidFlightFliesBackFromWhereItWasDrawnAndLeavesNothingLive`, `ConnectedTests.ADestinationFliesFromTheSourceAndShowsAtRestWhenRebuilt`
- **BRIDGE-CONNECTED-027** — A key prepared by an element with `MotionOut` shall carry a copy of it, taken as the element leaves, to the arrival that claims the key.
  - Tests: `ConnectedTests.AFlightTakesTheArrivingMotionThenTheLeavingMotionOutThenTheDefault`, `ConnectedTests.ChangingTheMotionOutAfterTheElementLeftDoesNotChangeTheFlight`
- **BRIDGE-CONNECTED-010** — When another attached element still holds the key, whatever its `Role`, a detaching keyed element shall prepare nothing.
  - Tests: `ConnectedTests.CoexistingViewsFlyFromTheLiveElementAndLeaveNothingPrepared`, `ConnectedTests.ADestinationFliesFromTheSourceAndShowsAtRestWhenRebuilt`
- **BRIDGE-CONNECTED-011** (inherited) — When a keyed element detaches before it was ever laid out, it shall prepare nothing.
  - Tests: `ConnectedTests.AKeyedElementDetachedBeforeItsFirstLayoutPassPreparesNothing`
- **BRIDGE-CONNECTED-012** — Clearing `Key` shall unregister the element and stop recording and preparing.
  - Tests: `ConnectedTests.ClearingTheKeyStopsPreparing`

### Anchored entrances

- **BRIDGE-CONNECTED-013** — When a keyed flight starts, every attached element anchored to that key shall play its entrance.
  - Tests: `ConnectedTests.AnAnchoredElementAttachedBeforeItsKeyedElementEntersWithTheFlight`
- **BRIDGE-CONNECTED-014** — When an anchored element attaches while its key's last flight is still in flight, it shall play its entrance.
  - Tests: `ConnectedTests.AnAnchoredElementAttachedAfterItsKeyedElementEntersWithTheFlight`
- **BRIDGE-CONNECTED-015** — When an anchored element attaches with no flight in flight for its key, including a flight that did not move, it shall show normally.
  - Tests: `ConnectedTests.AnAnchoredElementAttachedWithNoLiveFlightShowsNormally`, `ConnectedTests.AnAnchoredElementAttachedAfterAFlightThatDidNotMoveShowsNormally`
- **BRIDGE-CONNECTED-016** — An entrance shall play on the compositor with the anchored element's `Motion`, or `DefaultAnchorMotion` when it has none, reverting any entrance it is already playing.
  - Tests: `ConnectedTests.MotionOnAnAnchoredElementOverridesTheDefaultEntrance`
- **BRIDGE-CONNECTED-017** — A `Motion` on an anchored element or an `AnchorAround` container that the compositor cannot carry shall throw `NotSupportedException` when `Motion`, `Anchor` or `AnchorAround` is set, not when the entrance plays.
  - Tests: `ConnectedTests.AMotionTheElementsRoleCannotCarryThrowsWhereItIsSet`
- **BRIDGE-CONNECTED-018** — Detaching an anchored element, or clearing its `Anchor`, shall revert its entrance and unregister it.
  - Tests: `ConnectedTests.DetachingAnAnchoredElementRevertsItsEntrance`
- **BRIDGE-CONNECTED-025** — The registry shall hold a key's last flight weakly, so an anchor left under the key does not keep the flight's control alive.
  - Tests: `ConnectedTests.AnAnchorLeftUnderTheKeyDoesNotKeepTheFlownElementAlive`

### Entering around a flight

- **BRIDGE-CONNECTED-030** — When a flight of its `AnchorAround` key is moving in the layout pass that follows its attach, a container shall play its `Motion`, or `DefaultAnchorMotion`, on its parts: its outermost descendants that hold no element a one-shot layout transition is moving, under any key. A flying element itself is neither a part nor searched for parts.
  - Tests: `ConnectedTests.AContainerEntersAllButTheBranchesThatFlyAsOneBatchInVisualTreeOrder`, `ConnectedTests.PartsWithNoMotionOnTheContainerPlayTheDefaultEntranceFromTheFirstFrame`
- **BRIDGE-CONNECTED-031** — The parts shall be the targets of one compositor animation, in visual-tree order, so a stagger or function value in `Motion` sees each part's place among them.
  - Tests: `ConnectedTests.AContainerEntersAllButTheBranchesThatFlyAsOneBatchInVisualTreeOrder`, `ConnectedTests.AStaggerCascadesTheParts`
- **BRIDGE-CONNECTED-032** — Parts shall be picked, content templated in that pass included, and drawn at their start values before the pass's first frame.
  - Tests: `ConnectedTests.PartsWithNoMotionOnTheContainerPlayTheDefaultEntranceFromTheFirstFrame`, `ConnectedTests.AContainerEntersAllButTheBranchesThatFlyAsOneBatchInVisualTreeOrder`
- **BRIDGE-CONNECTED-033** — When no flight of its key is moving in that pass, including one that did not move or that lands in one frame (BRIDGE-LAYOUT-015), the container shall show normally, and a later flight of the key shall not play it.
  - Tests: `ConnectedTests.AContainerWithNoFlightInFlightShowsNormallyAndARebuiltChildDoesNotReplayIt`, `ConnectedTests.AContainerWhoseFlightDidNotMoveShowsNormally`, `ConnectedTests.AContainerWhoseFlightIsInstantShowsNormally`
- **BRIDGE-CONNECTED-034** — Detaching the container, or clearing or changing `AnchorAround`, shall revert the batch.
  - Tests: `ConnectedTests.ClearingOrChangingAnchorAroundOrDetachingTheContainerRevertsTheBatch`, `ConnectedTests.AReaderOpenedFromAVirtualizedRowAndClosedMidFlightFliesBackFromWhereItWasDrawnAndLeavesNothingLive`
- **BRIDGE-CONNECTED-035** — When a part leaves the container, its entrance shall be reverted and the batch shall let go of it.
  - Tests: `ConnectedTests.APartThatLeavesMidBatchIsRevertedWhileTheOthersPlayOn`, `ConnectedTests.AFinishedBatchDoesNotKeepAPartThatLeftTheContainerAlive`
- **BRIDGE-CONNECTED-036** — The batch shall replace a part's own `Presence` arrival and `Anchor` entrance, reverting them as it starts, so the part comes to rest at its own values.
  - Tests: `ConnectedTests.TheBatchReplacesThePresenceArrivalOfAPart`, `ConnectedTests.TheBatchReplacesTheEntranceOfAnAnchoredPart`

### Defaults and environment

- **BRIDGE-CONNECTED-019** — `DefaultMotion` and `DefaultAnchorMotion` getters shall return a clone, so chaining on one leaves the default unchanged; their setters shall replace the default for later arrivals.
  - Tests: `ConnectedTests.ChainingOnADefaultLeavesTheDefaultUnchanged`
- **BRIDGE-CONNECTED-020** — All six properties shall work from compiled XAML with bindings and `x:Static` values.
  - Tests: `ConnectedTests.ACompiledXamlViewFliesItsKeyedElementAndEntersItsAnchoredOne`
- **BRIDGE-CONNECTED-021** — In design mode, setting any of the properties shall do nothing.
  - Tests: `ConnectedTests.DoesNothingInDesignMode`
- **BRIDGE-CONNECTED-022** — Flights and entrances shall register with the ambient scope when there is one and carry the diagnostics origin `"Connected"`.
  - Tests: `ConnectedTests.FlightsAndEntrancesRegisterWithTheAmbientScope`, `ConnectedTests.AFlightAndItsEntrancesCarryTheConnectedOrigin`

### Defaults

- **BRIDGE-CONNECTED-026** — When `Role` is not set, it shall be `Both`: the element flies in and gives its place away.
  - Tests: `ConnectedTests.AnUnsetRoleIsBoth`
- **BRIDGE-CONNECTED-023** — When `DefaultMotion` is not set, a flight shall last 500 ms with `OutQuint`.
  - Tests: `ConnectedTests.AnUnsetDefaultMotionLasts500MsWithOutQuint`
- **BRIDGE-CONNECTED-024** — When `DefaultAnchorMotion` is not set, an entrance shall rise from `Y` 24 and fade in from `Opacity` 0 over 400 ms after a 150 ms delay with `OutQuart`.
  - Tests: `ConnectedTests.AnUnsetDefaultAnchorMotionRisesAndFadesInAfterADelayWithOutQuart`

## Invariants

- A key's registry entry lists only attached elements and anchors (weak references), and is removed once it lists none.
- At most one entrance per anchored element, and one batch per container, is live at a time.

## Edge cases

- A `ContentControl` swap detaches the old view before attaching the new one, so the prepared path is taken; a `TransitioningContentControl` attaches the new view first, so the live-element path is taken.
- Two attached elements arriving with one key: each arrival flies from another attached element holding the key that is not a `Destination`, the first one found.
- A view with a `Destination` that is rebuilt shows it at rest, in either host: the old one prepares nothing, and the new one does not fly from it while both are attached.
- A `Source` that detaches beside its live destination, as in a `TransitioningContentControl`, prepares nothing (BRIDGE-CONNECTED-010), so a destination rebuilt within three seconds does not fly from it.
- A descendant of a part with a `Presence` arrival or an `Anchor` of its own plays it inside the part's entrance, so two fades multiply.
- Any other animation running on a part as the batch starts, such as an `Animate.OnAttached` fade, is not reverted: the batch takes over the composition properties both animate (BRIDGE-THREAD-046), and a from-only value ends where that animation stood. A `Motion` that states its end values avoids it.
- A keyed element whose flight did not move is an ordinary part, or part of one.
- A recycled list container whose `Key` binding changes re-registers without flying (BRIDGE-CONNECTED-006).

## Threading and lifetime

- UI thread only. Arrival is visual-tree attachment, leaving is detachment; the recorded slot is cleared on detach.
- The static registry keeps the key's last flight weakly (BRIDGE-CONNECTED-025) until the key has no attached element or anchor left; a live flight is kept alive by its control.
- Each keyed element measures itself on every layout pass, one parent walk: fine for a page or a list of dozens, while a virtualizing list of thousands should key only what it needs.

## Reduced motion

- A flight follows its builder's reduced form, read when the flight is created (BRIDGE-LAYOUT-042); an entrance, a container's batch included, follows its builder's reduced form on the compositor (BRIDGE-THREAD-051). A flight reduced to an instant one plays no entrance around it (BRIDGE-CONNECTED-033), so its reduced form needs a duration if the container should still fade.

## Allocation

- Not on the tick path. Each layout pass of a keyed element walks its parents and stores a `Rect`; each arrival allocates a transition. A container walks its visual tree once, in the layout pass after its attach.

## Provenance

- No upstream counterpart: the model is the Windows Community Toolkit's `Connected.Key` and `Connected.AnchorElement`, which splits the feature into the same separate properties.

## Decisions

- **Direction is a property of the element.** `Role` says whether an element flies in, gives its place away, or both, and is read when it is needed. Reason: the two views know which end they are, and a role needs no state that outlives a view. Rejected: `Connected.Once`, which has to remember process-wide that a key has flown and needs a reset for sign-out and tests; a longer or shorter preparation lifetime, which guesses.
- **A source that attaches discards the prepared entry.** Reason: it is now the place to fly from. An older entry would outlive it, since it prepares nothing when it leaves beside its destination, and would fly that destination when it is rebuilt.
- **`AnchorAround` splits the container at its flying branches.** Going down from the container, a child that holds no flying element enters whole, and one that holds one is entered into, whatever key it flies under. Reason: opacity on an ancestor would fade the flight, and the parts are exactly what an app would have marked by hand; a title bar with a flying wordmark must split although the container names the ring's key. Rejected: cutting the flight out of its ancestors by lifting it into the overlay, which stays a non-goal.
- **The parts are one batch.** They are the targets of one compositor animation in visual-tree order. Reason: a handoff that fades eleven things at once looks like one fade, and a stagger cascades them with the order already there.
- **Parts are picked in the layout pass after the attach, before the first draw.** A flight that has yet to handle that pass handles it then, so the answer does not depend on which of them hears of the pass first. Reason: a keyed element attaches after its container, and templated content only during the pass's measure, so on attach neither the flights nor the parts are known; start values written in the pass leave no frame with a part at rest. Rejected: picking them on attach.
- **The batch reverts a part's own entrance.** Reason: a from-only value ends where the part stands, which an arrival that has just begun has set to its start, so taking over only the shared properties left a fading part transparent for good. Rejected: skipping such parts, which leaves gaps in the cascade.
- **A part that leaves is let go.** Reason: the container keeps its batch, to revert it, for as long as it is attached, which for an app's shell is the app's life, and a page swapped out of it would stay alive with it.
- **Separate attached properties.** `Key` (which element is the same thing in both views), `Motion` (how this element arrives) and `Anchor` (arrive with a keyed flight without flying) are separate attached properties on a static class. Reason: each answers a different question on a different element and binds differently (`Key` per item, `Motion` a shared recipe through style setters, `Anchor` on an element with no counterpart); the Windows Community Toolkit splits it the same way. Rejected: one combined value (`{local:Connected Key=…, Motion=…}`), which loses per-property bindings and style setters and still does not cover anchors.
- **The arriving `Motion` wins, then the leaving `MotionOut`, then `DefaultMotion`.** The leaving element's `Motion` is never used. Reason: on a round trip each side's `Motion` shapes the flight into it, while a splash that hands over once is the side that knows how its flight moves; a separate property gives the leaving side a voice only when it asks for one. Rejected: falling back to the leaving element's `Motion`.
- **A prepared entry carries its `MotionOut`.** The builder is copied as the element leaves, and its reduced form is still read when the flight is created. Reason: in a `ContentControl` swap the leaving element is gone when the arriving one attaches.
- **A flight's origin is `"Connected"`.** A layout transition keeps the diagnostics origin it was created under and gives it to its mirror, which a later layout pass creates (BRIDGE-LAYOUT-051). Reason: a flight then reads like its entrances, and DevTools names every layout transition by what started it.
- **`Motion` means "how this element arrives" in both roles.** On a keyed element it is a layout-transition builder under the shared-element builder rules (timing, ease and per-axis eases only); on an anchored element, or a container whose parts play it, it is a compositor entrance, so it carries values. Reason: one meaning for the property in both roles.
- **Defaults are static, settable builders handed out as copies.** `DefaultMotion` (500 ms, `OutQuint`) and `DefaultAnchorMotion` (rise 24 px and fade in over 400 ms after 150 ms, `OutQuart`) are snapshotted on every use, and their getters return a clone so chaining on one leaves the default unchanged. Reason: not recorded for the values; the clone stands in for freezing builders (see CORE-BUILDER).
- **The anchor entrance is from-only.** `DefaultAnchorMotion` states only start values (earlier from/to values; replaced when entrances became from-only). See BRIDGE-RECIPES.
- **Keyed flights are always `PositionAndSize`.** There is no property for the mode. Reason: no sample needs another mode yet.
- **Arrival is attachment; a key change is not an arrival.** A keyed element arrives when it attaches to the visual tree, as `Animate.OnAttached` does; setting or changing `Key` while attached re-registers it without flying. Reason: a recycled list container whose binding changes must not fly.
- **Leaving elements record their slot every layout pass and prepare on detach.** The slot is moved by the render-transform translation and the live transition's offset and scale, and nothing is prepared while another attached element holds the key; the per-pass parent walk is documented, with the advice that a virtualizing list of thousands keys only what it needs. Reason: a spike showed a detaching element can no longer be measured in the window, and a `ContentControl` swap detaches the old view before the new one attaches; reading the live translation lets a mid-flight leaver fly from where it was drawn, and skipping when another holder exists avoids an entry that would fly the next unrelated arrival.
- **Claim order: live element, then prepared entry, then nothing.** Reason: covers both coexisting (`TransitioningContentControl`) and swapping navigation, while a first load or a list scrolling items into view animates nothing.
- **Anchors enter only while their key's flight is live.** A starting flight plays the entrance of every attached anchor on its key, and an anchor attaching during its key's flight enters too; otherwise it shows normally, and detaching reverts its entrance. Reason: covers both attach orders within one swap without timing heuristics, and lets late-built content join a flight.
- **Design mode does nothing, and flights register with the ambient scope.** Reason: consistency with `Animate.OnAttached` and other animations.
- **`Motion` is validated where it is set, for the role the element has.** Setting `Motion`, `MotionOut`, `Key`, `Anchor` or `AnchorAround` reads the motion under the layout-transition rules on a keyed element and the compositor's on an anchored one or an `AnchorAround` container, and throws `NotSupportedException` there; a `Motion` on an element with none of these is not read. Reason: an exception from the attach handler points nowhere near the mistake; this matches `Animate.Layout`.
- **The registry holds the last flight weakly.** Reason: a strong reference kept the flight's control alive for as long as an anchor stayed registered under the key, while a flight that is still live is already kept by its control.
- **Shared-element sources are measured on screen.** See BRIDGE-LAYOUT.
- **Keyed shared elements store a rect, return null when unprepared, and expire.** See BRIDGE-LAYOUT.
- **A one-shot flight or code transition wins its move.** See BRIDGE-DECLLAYOUT.

## Non-goals

- A mode property for flights (always `PositionAndSize`), cross-fading dissimilar elements, and lifting a flight above clipping ancestors.

## Open items

None.
