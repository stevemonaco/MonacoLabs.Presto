---
id: BRIDGE-CONNECTED
title: Connected animations from XAML
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto.Avalonia/Connected.cs
  - MonacoLabs.Presto.Avalonia/ConnectedRole.cs
  - MonacoLabs.Presto.Avalonia/ItemContainers.cs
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

Six attached properties give MVVM navigation connected animations with no code-behind: `Key` marks elements in two views as the same thing, `Role` says which way an element flies, `Motion` says how it arrives, `MotionOut` how the flight out of it moves, `Anchor` makes an element enter alongside a keyed flight without flying, and `AnchorAround` makes everything in a container enter that way except what is flying. An element is *present* while it is attached and effectively visible, so a view that is hidden in place takes part as one that is removed does. Keyed elements record where they are drawn while present, prepare their key when they leave, and claim it when they arrive, as their role allows. Flights are shared-element layout transitions (BRIDGE-LAYOUT); anchored entrances are compositor animations (BRIDGE-THREAD).

## Requirements

### Presence

- **BRIDGE-CONNECTED-037** — A keyed element, an anchored element and an `AnchorAround` container shall be present while attached to the visual tree and effectively visible. It arrives when it becomes present and leaves when it stops being present, once each, in whatever order the visual tree reports its attachment and its visibility.
  - Tests: `ConnectedTests.AListAndAReaderThatStayInTheTreeFlyBothWaysWhicheverIsFlippedFirst`, `ConnectedTests.AHiddenElementIsNoSourceAndLeavesTheKeyToOthersEvenAsItDetaches`, `ConnectedTests.AnElementAttachedHiddenArrivesWhenFirstShown`, `ConnectedTests.AnEntranceIsRevertedWhenHiddenAndReplaysWhenShownAgain`, `ConnectedTests.AnExitOnHideViewLeavesWhenItsHeldHideEnds`
- **BRIDGE-CONNECTED-038** — An item container's own `IsVisible` shall not count towards presence, so a list that hides and shows a container makes nothing in it arrive or leave. While it is hidden, a keyed element in it shall be no flight source and shall not keep another element from preparing.
  - Tests: `ConnectedTests.AContainerItsListHidesAndShowsNeitherLeavesNorArrivesAndIsNoSourceMeanwhile`
- **BRIDGE-CONNECTED-039** — When a keyed element leaves because its list recycled or discarded its container while the list is present and still holds the item, it shall prepare nothing, whether it is the container or inside it.
  - Tests: `ConnectedTests.ARowScrolledOutAndBackStaysAtRest`, `ConnectedTests.ARowWhoseItemOrWholeListLeavesPreparesItsKey`
- **BRIDGE-CONNECTED-040** — When a keyed element arrives while the key's prepared entry is one it prepared itself, it shall discard that entry.
  - Tests: `ConnectedTests.AnElementShownAgainWithNoCounterpartDiscardsItsOwnEntryAndDoesNotFly`
- **BRIDGE-CONNECTED-041** — Only elements and prepared entries in a keyed element's own `TopLevel` shall count for it: an arriving element shall neither fly from nor discard those of another, and a leaving one shall prepare whatever another `TopLevel`'s elements hold.
  - Tests: `ConnectedTests.AKeyedElementFliesOnlyFromAnElementOrEntryOfItsOwnWindow`

### Arriving

- **BRIDGE-CONNECTED-001** — When an element with a `Key` whose `Role` is not `Source` becomes present while another present element whose `Role` is not `Destination` holds the same key, it shall fly from where that element is drawn now into its own slot.
  - Tests: `ConnectedTests.CoexistingViewsFlyFromTheLiveElementAndLeaveNothingPrepared`, `ConnectedTests.ADestinationFliesFromTheSourceAndShowsAtRestWhenRebuilt`, `ConnectedTests.AListAndAReaderThatStayInTheTreeFlyBothWaysWhicheverIsFlippedFirst`, `ConnectedTests.AnElementAttachedHiddenArrivesWhenFirstShown`
- **BRIDGE-CONNECTED-002** — When an element with a `Key` whose `Role` is not `Source` becomes present and no element it can fly from is, it shall fly from the key's prepared entry, consuming it.
  - Tests: `ConnectedTests.AContentSwapFliesTheArrivingElementFromWhereTheLeavingOneWasDrawn`, `ConnectedTests.AContentSwapFliesOutOfAScrolledList`, `ConnectedTests.ADestinationFliesFromTheSourceAndShowsAtRestWhenRebuilt`, `ConnectedTests.AListAndAReaderThatStayInTheTreeFlyBothWaysWhicheverIsFlippedFirst`
- **BRIDGE-CONNECTED-028** — When an element whose `Role` is `Source` becomes present, it shall not fly, shall start no entrance, and shall discard the key's prepared entry.
  - Tests: `ConnectedTests.ASourceNeverFliesInAndDropsAnyPreparedEntry`
- **BRIDGE-CONNECTED-003** — When neither exists, or the prepared entry is more than three seconds old, the arriving element shall not animate.
  - Tests: `ConnectedTests.AFirstLoadWithNothingPreparedAnimatesNothing`, `ConnectedTests.APreparedRectIsTakenWithinThreeSecondsAndExpiresAfter`
- **BRIDGE-CONNECTED-004** — A flight shall be a one-shot `PositionAndSize` shared-element transition with the arriving element's `Motion`, else the leaving element's `MotionOut`, else `DefaultMotion`; the leaving element's `Motion` shall never be used.
  - Tests: `ConnectedTests.AFlightTakesTheArrivingMotionThenTheLeavingMotionOutThenTheDefault`
- **BRIDGE-CONNECTED-005** — A flight shall follow BRIDGE-LAYOUT's builder rules, so a `Motion` or `MotionOut` the layout transition cannot honor on a keyed element throws `NotSupportedException` when it or `Key` is set, not when an element arrives.
  - Tests: `ConnectedTests.AMotionTheElementsRoleCannotCarryThrowsWhereItIsSet`, `ConnectedTests.AMotionOutAFlightCannotCarryThrowsWhereItIsSet`
- **BRIDGE-CONNECTED-006** — Setting or changing `Key` on an element that is already present shall re-register it without flying.
  - Tests: `ConnectedTests.ChangingTheKeyOfAnAttachedElementDoesNotFly`
- **BRIDGE-CONNECTED-029** — Changing `Role` on a present element shall not fly it, and shall apply to its next leave and to the next arrival.
  - Tests: `ConnectedTests.ChangingTheRoleOfAnAttachedElementDoesNotFlyItAndAppliesToItsNextLeaveAndTheNextArrival`
- **BRIDGE-CONNECTED-007** — When a keyed flight takes over an element that has `Animate.Layout`, the flight shall win its move and the layout property shall take over again once it lands (BRIDGE-DECLLAYOUT).
  - Tests: `AnimateLayoutAttachedTests.AConnectedFlightWinsItsMoveAndTheLayoutPropertyResumesAfterIt`

### Leaving

- **BRIDGE-CONNECTED-008** — While an element with a `Key` is present, it shall record its on-screen layout slot on every layout pass, so the pass that hides it does not overwrite the slot.
  - Tests: `ConnectedTests.AContentSwapFliesOutOfAScrolledList`, `ConnectedTests.AListAndAReaderThatStayInTheTreeFlyBothWaysWhicheverIsFlippedFirst`
- **BRIDGE-CONNECTED-009** — When a keyed element whose `Role` is not `Destination` stops being present and no other present element holds its key, it shall prepare the key from its last recorded slot moved by its render-transform translation and its live transition's offset and scale, so leaving mid-flight flies the next arrival from where it was drawn.
  - Tests: `ConnectedTests.AContentSwapFliesTheArrivingElementFromWhereTheLeavingOneWasDrawn`, `ConnectedTests.LeavingMidFlightFliesTheNextArrivalFromWhereTheLeavingElementWasDrawn`, `ConnectedTests.AReaderOpenedFromAVirtualizedRowAndClosedMidFlightFliesBackFromWhereItWasDrawnAndLeavesNothingLive`, `ConnectedTests.ADestinationFliesFromTheSourceAndShowsAtRestWhenRebuilt`, `ConnectedTests.AListAndAReaderThatStayInTheTreeFlyBothWaysWhicheverIsFlippedFirst`, `ConnectedTests.ARowWhoseItemOrWholeListLeavesPreparesItsKey`, `ConnectedTests.AFlightInARightToLeftWindowStartsWhereTheElementWasDrawn`
- **BRIDGE-CONNECTED-027** — A key prepared by an element with `MotionOut` shall carry a copy of it, taken as the element leaves, to the arrival that claims the key.
  - Tests: `ConnectedTests.AFlightTakesTheArrivingMotionThenTheLeavingMotionOutThenTheDefault`, `ConnectedTests.ChangingTheMotionOutAfterTheElementLeftDoesNotChangeTheFlight`
- **BRIDGE-CONNECTED-010** — When another present element still holds the key, whatever its `Role`, a leaving keyed element shall prepare nothing.
  - Tests: `ConnectedTests.CoexistingViewsFlyFromTheLiveElementAndLeaveNothingPrepared`, `ConnectedTests.ADestinationFliesFromTheSourceAndShowsAtRestWhenRebuilt`, `ConnectedTests.AListAndAReaderThatStayInTheTreeFlyBothWaysWhicheverIsFlippedFirst`
- **BRIDGE-CONNECTED-011** (inherited) — When a keyed element stops being present before a layout pass since it arrived, it shall prepare nothing.
  - Tests: `ConnectedTests.AKeyedElementDetachedBeforeItsFirstLayoutPassPreparesNothing`
- **BRIDGE-CONNECTED-012** — Clearing `Key` shall unregister the element and stop recording and preparing.
  - Tests: `ConnectedTests.ClearingTheKeyStopsPreparing`

### Anchored entrances

- **BRIDGE-CONNECTED-013** — When a keyed flight starts, every present element anchored to that key in the flight's `TopLevel` shall play its entrance, and no other.
  - Tests: `ConnectedTests.AnAnchoredElementAttachedBeforeItsKeyedElementEntersWithTheFlight`, `ConnectedTests.AFlightPlaysOnlyTheEntrancesOfItsOwnWindow`
- **BRIDGE-CONNECTED-014** — When an anchored element becomes present while its key's last flight in its own `TopLevel` is still in flight, or as that flight lands in one frame as BRIDGE-CONNECTED-033 describes, it shall play its entrance.
  - Tests: `ConnectedTests.AnAnchoredElementAttachedAfterItsKeyedElementEntersWithTheFlight`, `ConnectedTests.AnEntranceIsRevertedWhenHiddenAndReplaysWhenShownAgain`, `ConnectedTests.UnderReducedMotionAnAnchorAndAContainersPartsFadeAroundAFlightThatLandsAtOnce`, `ConnectedTests.AnAnchorArrivingRightAfterAReducedFlightLandedEntersOnlyIfItMoved`, `ConnectedTests.AFlightPlaysOnlyTheEntrancesOfItsOwnWindow`
- **BRIDGE-CONNECTED-015** — When an anchored element becomes present with no flight in flight for its key in its own `TopLevel`, including a flight that did not move, it shall show normally.
  - Tests: `ConnectedTests.AnAnchoredElementAttachedWithNoLiveFlightShowsNormally`, `ConnectedTests.AnAnchoredElementAttachedAfterAFlightThatDidNotMoveShowsNormally`, `ConnectedTests.AnAnchorArrivingRightAfterAReducedFlightLandedEntersOnlyIfItMoved`, `ConnectedTests.AnAnchorOrAContainerThatArrivesAfterAReducedFlightLandedShowsNormally`
- **BRIDGE-CONNECTED-016** — An entrance shall play on the compositor with the anchored element's `Motion`, or `DefaultAnchorMotion` when it has none, reverting any entrance it is already playing.
  - Tests: `ConnectedTests.MotionOnAnAnchoredElementOverridesTheDefaultEntrance`
- **BRIDGE-CONNECTED-017** — A `Motion` on an anchored element or an `AnchorAround` container that the compositor cannot carry shall throw `NotSupportedException` when `Motion`, `Anchor` or `AnchorAround` is set, not when the entrance plays.
  - Tests: `ConnectedTests.AMotionTheElementsRoleCannotCarryThrowsWhereItIsSet`
- **BRIDGE-CONNECTED-018** — When an anchored element stops being present, or its `Anchor` is cleared, it shall revert its entrance and unregister it.
  - Tests: `ConnectedTests.DetachingAnAnchoredElementRevertsItsEntrance`, `ConnectedTests.AnEntranceIsRevertedWhenHiddenAndReplaysWhenShownAgain`
- **BRIDGE-CONNECTED-025** — The registry shall hold a key's last flight in each `TopLevel` weakly, so an anchor left under the key does not keep the flight's control alive.
  - Tests: `ConnectedTests.AnAnchorLeftUnderTheKeyDoesNotKeepTheFlownElementAlive`

### Entering around a flight

- **BRIDGE-CONNECTED-030** — When a flight of its `AnchorAround` key in its own `TopLevel` is moving in the layout pass after it becomes present, a container shall play its `Motion`, or `DefaultAnchorMotion`, on its parts: its outermost visible descendants that hold no element a one-shot layout transition is moving, under any key. A flying element itself is neither a part nor searched for parts, and nor is a descendant that is not visible.
  - Tests: `ConnectedTests.AContainerEntersAllButTheBranchesThatFlyAsOneBatchInVisualTreeOrder`, `ConnectedTests.PartsWithNoMotionOnTheContainerPlayTheDefaultEntranceFromTheFirstFrame`, `ConnectedTests.AnEntranceIsRevertedWhenHiddenAndReplaysWhenShownAgain`, `ConnectedTests.ABatchLeavesTheSparePresenterOfATransitioningContentControlAloneForALaterSwap`, `ConnectedTests.AFlightPlaysOnlyTheEntrancesOfItsOwnWindow`
- **BRIDGE-CONNECTED-031** — The parts shall be the targets of one compositor animation, in visual-tree order, so a stagger or function value in `Motion` sees each part's place among them.
  - Tests: `ConnectedTests.AContainerEntersAllButTheBranchesThatFlyAsOneBatchInVisualTreeOrder`, `ConnectedTests.AStaggerCascadesTheParts`
- **BRIDGE-CONNECTED-032** — Parts shall be picked, content templated in that pass included, and drawn at their start values before the pass's first frame.
  - Tests: `ConnectedTests.PartsWithNoMotionOnTheContainerPlayTheDefaultEntranceFromTheFirstFrame`, `ConnectedTests.AContainerEntersAllButTheBranchesThatFlyAsOneBatchInVisualTreeOrder`
- **BRIDGE-CONNECTED-033** — When no flight of its key in its own `TopLevel` is moving in that pass, including one that did not move or that lands in one frame (BRIDGE-LAYOUT-015), the container shall show normally, and a later flight of the key shall not play it. A flight that lands in one frame because the reduced form of its builder has no duration and no delay shall count as moving in that pass, for a container and for an anchored element (BRIDGE-CONNECTED-014), when its source and slot differ.
  - Tests: `ConnectedTests.AContainerWithNoFlightInFlightShowsNormallyAndARebuiltChildDoesNotReplayIt`, `ConnectedTests.AContainerWhoseFlightDidNotMoveShowsNormally`, `ConnectedTests.AContainerWhoseFlightIsInstantShowsNormally`, `ConnectedTests.UnderReducedMotionAnAnchorAndAContainersPartsFadeAroundAFlightThatLandsAtOnce`, `ConnectedTests.AnAnchorOrAContainerThatArrivesAfterAReducedFlightLandedShowsNormally`, `ConnectedTests.AReducedFormWithADurationFliesAndThePartsEnterAroundIt`, `ConnectedTests.AFlightPlaysOnlyTheEntrancesOfItsOwnWindow`
- **BRIDGE-CONNECTED-034** — When the container stops being present, or its `AnchorAround` is cleared or changed, the batch shall be reverted and the container shall drop its handlers on the parts.
  - Tests: `ConnectedTests.ClearingOrChangingAnchorAroundOrDetachingTheContainerRevertsTheBatch`, `ConnectedTests.AReaderOpenedFromAVirtualizedRowAndClosedMidFlightFliesBackFromWhereItWasDrawnAndLeavesNothingLive`, `ConnectedTests.AnEntranceIsRevertedWhenHiddenAndReplaysWhenShownAgain`, `ConnectedTests.AContainerShownInPlaceAgainKeepsOneHandlerPerPart`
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
- **BRIDGE-CONNECTED-023** — When `DefaultMotion` is not set, a flight shall last 500 ms with `OutQuint`, and under reduced motion have no duration.
  - Tests: `ConnectedTests.AnUnsetDefaultMotionLasts500MsWithOutQuint`, `ConnectedTests.UnderReducedMotionTheDefaultFlightIsInstantAndTheDefaultEntranceAShortFade`
- **BRIDGE-CONNECTED-024** — When `DefaultAnchorMotion` is not set, an entrance shall rise from `Y` 24 and fade in from `Opacity` 0 over 400 ms after a 150 ms delay with `OutQuart`, and under reduced motion only fade in from `Opacity` 0 over `Tokens.Short` with no delay.
  - Tests: `ConnectedTests.AnUnsetDefaultAnchorMotionRisesAndFadesInAfterADelayWithOutQuart`, `ConnectedTests.UnderReducedMotionTheDefaultFlightIsInstantAndTheDefaultEntranceAShortFade`

## Invariants

- A key's registry entry lists only present elements and anchors (weak references), and is removed once it lists none.
- At most one entrance per anchored element, and one batch per container, is live at a time.

## Edge cases

- A `ContentControl` swap detaches the old view before attaching the new one, so the prepared path is taken; a `TransitioningContentControl` attaches the new view first, so the live-element path is taken.
- Two views that stay in the tree, one hidden and the other shown in the same turn, fly in either order: when the arriving view is shown first the live-element path is taken, and when the leaving view is hidden first the prepared path is.
- A view with `Presence.ExitOnHide` is present until its held hide ends, so a counterpart shown meanwhile takes the live-element path.
- Two elements arriving with one key: each arrival flies from another present element holding the key that is not a `Destination`, the first one found.
- A view with a `Destination` that is rebuilt shows it at rest, in either host: the old one prepares nothing, and the new one does not fly from it while both are present.
- A `Source` that leaves beside its live destination, as in a `TransitioningContentControl`, prepares nothing (BRIDGE-CONNECTED-010), so a destination rebuilt within three seconds does not fly from it.
- A descendant of a part with a `Presence` arrival or an `Anchor` of its own plays it inside the part's entrance, so two fades multiply.
- Any other animation running on a part as the batch starts, such as an `Animate.OnAttached` fade, is not reverted: the batch takes over the composition properties both animate (BRIDGE-THREAD-046), and a from-only value ends where that animation stood. A `Motion` that states its end values avoids it.
- A keyed element whose flight did not move is an ordinary part, or part of one. One whose flight reduced motion made instant is not: it shows in its slot at once while the parts fade.
- A `TransitioningContentControl` keeps its spare presenter hidden, so a batch leaves it alone and a swap during the batch shows the next page at its own opacity.
- A recycled list container whose `Key` binding changes re-registers without flying (BRIDGE-CONNECTED-006).
- A flight is clipped by its ancestors, and Avalonia's themes clip a `ListBoxItem`, so an element flying into a row shows only inside the row unless the container's `ClipToBounds` is off.
- A list that rebuilds its rows in place while it holds the same items, as after a sort that replaces its source, prepares none of them.

## Threading and lifetime

- UI thread only. Presence is one flag per element, kept from its attach, detach and effective-visibility events (the internal event BRIDGE-ATTACH-032 uses); the recorded slot is cleared as the element leaves.
- The static registry keeps the key's last flight in each `TopLevel`, both held weakly (BRIDGE-CONNECTED-025), until the key has no present element or anchor left; a live flight is kept alive by its control.
- Each keyed element measures itself on every layout pass, one parent walk: fine for a page or a list of dozens, while a virtualizing list of thousands should key only what it needs.

## Reduced motion

- A flight follows its builder's reduced form, read when the flight is created (BRIDGE-LAYOUT-042); an entrance, a container's batch included, follows its builder's reduced form on the compositor (BRIDGE-THREAD-051). The default flight lands at once and the default entrance becomes a short fade (BRIDGE-CONNECTED-023, -024). Entrances still play around a flight that its reduced form made instant (BRIDGE-CONNECTED-033).

## Allocation

- Not on the tick path. Each layout pass of a keyed element walks its parents and stores a `Rect`; each arrival allocates a transition and walks up from each other element under its key to its `TopLevel`. A container walks its visual tree once, in the layout pass after it arrives. An element leaving a list looks its item up in the list once.

## Provenance

- No upstream counterpart: the model is the Windows Community Toolkit's `Connected.Key` and `Connected.AnchorElement`, which splits the feature into the same separate properties.

## Decisions

- **Direction is a property of the element.** `Role` says whether an element flies in, gives its place away, or both, and is read when it is needed. Reason: the two views know which end they are, and a role needs no state that outlives a view. Rejected: `Connected.Once`, which has to remember process-wide that a key has flown and needs a reset for sign-out and tests; a longer or shorter preparation lifetime, which guesses.
- **A source that arrives discards the prepared entry.** Reason: it is now the place to fly from. An older entry would outlive it, since it prepares nothing when it leaves beside its destination, and would fly that destination when it is rebuilt.
- **`AnchorAround` splits the container at its flying branches.** Going down from the container, a child that holds no flying element enters whole, and one that holds one is entered into, whatever key it flies under. Reason: opacity on an ancestor would fade the flight, and the parts are exactly what an app would have marked by hand; a title bar with a flying wordmark must split although the container names the ring's key. Rejected: cutting the flight out of its ancestors by lifting it into the overlay, which stays a non-goal.
- **The parts are one batch.** They are the targets of one compositor animation in visual-tree order. Reason: a handoff that fades eleven things at once looks like one fade, and a stagger cascades them with the order already there.
- **Parts are picked in the layout pass after the container arrives, before the first draw.** A flight that has yet to handle that pass handles it then, so the answer does not depend on which of them hears of the pass first. Reason: a keyed element attaches after its container, and templated content only during the pass's measure, so on attach neither the flights nor the parts are known; start values written in the pass leave no frame with a part at rest. Rejected: picking them on attach.
- **The batch reverts a part's own entrance.** Reason: a from-only value ends where the part stands, which an arrival that has just begun has set to its start, so taking over only the shared properties left a fading part transparent for good. Rejected: skipping such parts, which leaves gaps in the cascade.
- **A part that leaves is let go.** Reason: the container keeps its batch, to revert it, for as long as it is attached, which for an app's shell is the app's life, and a page swapped out of it would stay alive with it.
- **Separate attached properties.** `Key` (which element is the same thing in both views), `Motion` (how this element arrives) and `Anchor` (arrive with a keyed flight without flying) are separate attached properties on a static class. Reason: each answers a different question on a different element and binds differently (`Key` per item, `Motion` a shared recipe through style setters, `Anchor` on an element with no counterpart); the Windows Community Toolkit splits it the same way. Rejected: one combined value (`{local:Connected Key=…, Motion=…}`), which loses per-property bindings and style setters and still does not cover anchors.
- **The arriving `Motion` wins, then the leaving `MotionOut`, then `DefaultMotion`.** The leaving element's `Motion` is never used. Reason: on a round trip each side's `Motion` shapes the flight into it, while a splash that hands over once is the side that knows how its flight moves; a separate property gives the leaving side a voice only when it asks for one. Rejected: falling back to the leaving element's `Motion`.
- **A prepared entry carries its `MotionOut`.** The builder is copied as the element leaves, and its reduced form is still read when the flight is created. Reason: in a `ContentControl` swap the leaving element is gone when the arriving one attaches.
- **A flight's origin is `"Connected"`.** A layout transition keeps the diagnostics origin it was created under and gives it to its mirror, which a later layout pass creates (BRIDGE-LAYOUT-051). Reason: a flight then reads like its entrances, and DevTools names every layout transition by what started it.
- **`Motion` means "how this element arrives" in both roles.** On a keyed element it is a layout-transition builder under the shared-element builder rules (timing, ease and per-axis eases only); on an anchored element, or a container whose parts play it, it is a compositor entrance, so it carries values. Reason: one meaning for the property in both roles.
- **Defaults are static, settable builders handed out as copies.** `DefaultMotion` (500 ms, `OutQuint`) and `DefaultAnchorMotion` (rise 24 px and fade in over 400 ms after 150 ms, `OutQuart`), each with a reduced form, are snapshotted on every use, and their getters return a clone so chaining on one leaves the default unchanged. Reason: not recorded for the values; the clone stands in for freezing builders (see CORE-BUILDER).
- **A reduced flight is instant, and the entrances fade.** The default flight has no duration under reduced motion, the default entrance is a short fade, and entrances play around the flight although it lands in one frame. Reason: the travel is what reduced motion asks to remove, and the fade keeps the change of view readable. Rejected: a reduced flight long enough for its container to fade around it, which keeps the travel only to satisfy the rule; crossfading the flown element, a non-goal.
- **A flight that did not move still plays nothing around it.** Reason: a flight made instant by reduced motion had somewhere to go, while one between identical slots did not, so there is no change of view to soften. A flight instant for any other reason, such as a plain `Duration(0)`, plays nothing either: the app asked for no motion.
- **The anchor entrance is from-only.** `DefaultAnchorMotion` states only start values (earlier from/to values; replaced when entrances became from-only). See BRIDGE-RECIPES.
- **Keyed flights are always `PositionAndSize`.** There is no property for the mode. Reason: no sample needs another mode yet.
- **Effective visibility counts as presence.** A keyed element, an anchor or an `AnchorAround` container arrives when it becomes attached and effectively visible, and leaves when it stops being either; setting or changing `Key` while present re-registers it without flying. Reason: to the user a covered view and a removed one are the same navigation, and which of the two an app uses is a matter of keeping state, such as a list's scroll offset; `Animate.OnAttached` and `Motion` already follow effective visibility (BRIDGE-ATTACH-032). A key change is no arrival because a recycled list container whose binding changes must not fly. Rejected: an opt-in `Connected.IsActive`, one more thing to bind that always repeats `IsVisible`; taking the list out by clearing a host's `Template`, which rebuilds every row on each return.
- **An element never flies from an entry it prepared itself.** The entry carries a token of the element that prepared it, not the element, so the prepared table still keeps no control alive. Reason: hiding a view and showing it again with no counterpart in between is not a handoff, and a tab page shown again after a resize would fly from its old slot.
- **A flight stays in its `TopLevel`.** A live element and a prepared entry count only for elements in the `TopLevel` they are in or were prepared in. Reason: a drawn rect is in its own window's coordinates, so a flight between windows starts from a place that means nothing in the other. Rejected: dropping a window's entries when it closes, which still lets two open windows fly between each other.
- **The list's own hiding of a container is not leaving.** Only visibility at or above the list, or on an element inside the row, counts. Reason: a panel hides containers with `IsVisible` as it recycles them, which says nothing about the item.
- **The scrolling fix is on the leaving side.** A row whose container is recycled while its item is still in the list prepares nothing. Reason: when a row leaves, the list can say whether its item is still there. Rejected: ignoring the entry on the arriving side, where a row realized by `ScrollIntoView` as the reader closes looks the same as one realized by a wheel, and the first should fly. Accepted: a row realized by hand within three seconds of the reader closing, when no row was there to receive the flight, still flies from the reader.
- **Elements record their slot every layout pass and prepare as they leave.** The slot is moved by the render-transform translation and the live transition's offset and scale, and nothing is prepared while another present element holds the key; the per-pass parent walk is documented, with the advice that a virtualizing list of thousands keys only what it needs. Reason: a spike showed a detaching element can no longer be measured in the window, and a `ContentControl` swap detaches the old view before the new one attaches; reading the live translation lets a mid-flight leaver fly from where it was drawn, and skipping when another holder exists avoids an entry that would fly the next unrelated arrival.
- **Claim order: live element, then prepared entry, then nothing.** Reason: covers both coexisting (`TransitioningContentControl`) and swapping navigation, while a first load or a list scrolling items into view animates nothing.
- **Anchors enter only while their key's flight is live.** A starting flight plays the entrance of every present anchor on its key, and an anchor arriving during its key's flight enters too; otherwise it shows normally, and leaving reverts its entrance. Reason: covers both orders within one swap without timing heuristics, and lets late-built content join a flight.
- **Design mode does nothing, and flights register with the ambient scope.** Reason: consistency with `Animate.OnAttached` and other animations.
- **`Motion` is validated where it is set, for the role the element has.** Setting `Motion`, `MotionOut`, `Key`, `Anchor` or `AnchorAround` reads the motion under the layout-transition rules on a keyed element and the compositor's on an anchored one or an `AnchorAround` container, and throws `NotSupportedException` there; a `Motion` on an element with none of these is not read. Reason: an exception from the attach handler points nowhere near the mistake; this matches `Animate.Layout`.
- **The registry holds the last flight weakly.** Reason: a strong reference kept the flight's control alive for as long as an anchor stayed registered under the key, while a flight that is still live is already kept by its control.
- **Connected's registry keeps one flight per key and window.** Anchors play, and arriving anchors and containers look for a flight, only in the flight's `TopLevel`. The table holds the `TopLevel` weakly too. Reason: a flight stays in its `TopLevel`, and an entrance belongs to a flight. Rejected: only filtering the anchors by window, since a second window's flight would still replace the first one's record.
- **Shared-element sources are measured on screen.** See BRIDGE-LAYOUT.
- **Keyed shared elements store a rect, return null when unprepared, and expire.** See BRIDGE-LAYOUT.
- **A one-shot flight or code transition wins its move.** See BRIDGE-DECLLAYOUT.

## Non-goals

- A mode property for flights (always `PositionAndSize`), cross-fading dissimilar elements, and lifting a flight above clipping ancestors.

## Open items

- A flight between two views of different `FlowDirection`s starts in the wrong place: a layout transition measures a slot by adding up layout offsets, which ignores that one of them is mirrored (seen headless with a left-to-right view in a right-to-left window).
