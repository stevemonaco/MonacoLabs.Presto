---
id: BRIDGE-TOAST
title: Toast host
package: MonacoLabs.Presto.Avalonia.Controls
namespaces:
  - MonacoLabs.Presto
  - MonacoLabs.Presto.Controls
sources:
  - MonacoLabs.Presto.Avalonia.Controls/Controls/ToastHost.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/Toast.cs
  - MonacoLabs.Presto.Avalonia.Controls/ShowToastExtension.cs
types:
  - Toast
  - ToastHost
  - ShowToastExtension
tests:
  - ToastHostTests
  - BuilderRecipePagesTests
  - MicroInteractionsPageTests
upstream: []
depends:
  - BRIDGE-PRESENCE
  - BRIDGE-SWIPE
  - BRIDGE-DECLLAYOUT
  - BRIDGE-HELPERS
  - BRIDGE-ATTACH
  - CORE-TIMER
  - CORE-ANIMATION
  - CORE-REDUCED
---

# Toast host

## Purpose

`ToastHost` is an `ItemsControl` that owns its items and shows a capped stack of toasts: `Show` adds one, which counts down and dismisses itself, holds while hovered or focused, and leaves on a horizontal swipe. The motion is the item template's (`Presence.Arrive`/`Exit`, BRIDGE-PRESENCE) and the host's `Animate.ItemLayout` restack (BRIDGE-DECLLAYOUT); the host adds the countdown, the cap and the swipe (BRIDGE-SWIPE). `Toast` is the handle `Show` returns. `{presto:ShowToast}` is a `CueAction` (BRIDGE-ATTACH) that shows a toast from XAML, and `ToastHost.DismissOnClick` lets a button in a toast dismiss it.

## Requirements

### Showing

- **BRIDGE-TOAST-001** — When `Show(content, duration)` is called, the host shall add `content` as the last item, built by `ItemTemplate`, and return a new `Toast` for it.
  - Tests: `ToastHostTests.ShowPlaysTheEntrance`, `ToastHostTests.DismissRemovesTheToastAndToastFindsItFromInside`
- **BRIDGE-TOAST-002** — When `Show` is called while `max(MaxCount, 1)` toasts are showing, the host shall dismiss the oldest toasts until there is room, before it adds the new one.
  - Tests: `ToastHostTests.PastMaxCountTheOldestLeavesAndTheRestRestack`, `ToastHostTests.MaxCountDefaultsToThreeAndAtMostZeroKeepsOne`, `BuilderRecipePagesTests.ToastStackTrimsToFourAndEveryToastExpires`
- **BRIDGE-TOAST-003** (inherited) — The host shall keep Fluent's `ItemsControl` theme through its style key.
  - Tests: `ToastHostTests.ItKeepsTheItemsControlTheme`
- **BRIDGE-TOAST-004** — The host shall set `ToastHost.Toast` on each item container, inherited, so `GetToast` on any element inside the toast returns its `Toast`, and null outside one.
  - Tests: `ToastHostTests.DismissRemovesTheToastAndToastFindsItFromInside`
- **BRIDGE-TOAST-005** — A toast's entrance shall be its template root's `Presence.Arrive`, and the rest of the stack shall restack through the host's `Animate.ItemLayout` when set.
  - Tests: `ToastHostTests.ShowPlaysTheEntrance`, `ToastHostTests.PastMaxCountTheOldestLeavesAndTheRestRestack`
- **BRIDGE-TOAST-020** — When `Items` is changed other than through `Show` and `Toast.Dismiss`, or `ItemsSource` is set, the host shall throw `InvalidOperationException`.
  - Tests: `ToastHostTests.ChangingItemsOrSettingItemsSourceThrows`
- **BRIDGE-TOAST-021** — When a toast's container is cleared, the toast shall drop its handlers on it; when a toast is prepared into a container, it shall first drop those on its previous one, so only its latest container holds and loads it.
  - Tests: `ToastHostTests.ARepreparedToastFollowsItsNewContainer`
- **BRIDGE-TOAST-022** — `{presto:ShowToast}` shall provide a `CueAction` that, for a value that is not first, calls `Show(Content ?? value, Duration)` on its `ToastHost` target, with `Duration` 4000 when unset, and does nothing for a first value. It shall throw `InvalidOperationException` for a target that is not a `ToastHost`, or when both `Content` and the value are null.
  - Tests: `ToastHostTests.ShowToastShowsTheRaisedValueOrItsContent`, `ToastHostTests.ShowToastSkipsAFirstValueAndThrowsOffAHostOrWithNothingToShow`

### Countdown

- **BRIDGE-TOAST-006** — When a toast's container first loads, the toast shall start its countdown of `duration` ms; a later reload shall continue it from where it stood, on the element marked then.
  - Tests: `ToastHostTests.TheCountdownRunsTheBarDownAndDismissesTheToastWithItsExit`, `ToastHostTests.ADetachedToastHoldsItsCountdownAndFinishesItWhenBack`
- **BRIDGE-TOAST-007** — When an element inside the container has `ToastHost.Countdown` set, the countdown shall animate the named property or shorthand of the first such element from 1 to 0 linearly over the duration, and dismiss the toast on completion.
  - Tests: `ToastHostTests.TheCountdownRunsTheBarDownAndDismissesTheToastWithItsExit`, `MicroInteractionsPageTests.NotifyAddsAToastThatDismissesItselfWhenItsTimerRunsOut`
- **BRIDGE-TOAST-008** — When no element is marked with `ToastHost.Countdown`, the countdown shall be a plain timer of the duration that dismisses the toast on completion.
  - Tests: `ToastHostTests.WithoutAMarkedElementAPlainTimerDismissesTheToast`
- **BRIDGE-TOAST-009** — While the pointer is over the container or focus is within it, or while the container is detached, the countdown shall pause; it shall resume when all of them end.
  - Tests: `ToastHostTests.HoverOrFocusHoldsTheCountdownUntilItLeaves`, `ToastHostTests.ADetachedToastHoldsItsCountdownAndFinishesItWhenBack`, `MicroInteractionsPageTests.HoveringAToastHoldsItsCountdownUntilThePointerLeaves`
- **BRIDGE-TOAST-010** (inherited) — When the countdown starts while the pointer is already over the container or focus is within it, it shall start paused.
  - Tests: `ToastHostTests.ACountdownStartingWithFocusWithinStartsPaused`

### Dismissing

- **BRIDGE-TOAST-011** — When `Toast.Dismiss()` is called, the toast shall stop listening to its container, cancel its countdown and remove its item from the host at once, so its exit plays on a ghost.
  - Tests: `ToastHostTests.DismissRemovesTheToastAndToastFindsItFromInside`, `BuilderRecipePagesTests.ClosingAToastRemovesItAtOnceAndPlaysItsExitOnAGhost`
- **BRIDGE-TOAST-012** — When the countdown completes, the toast shall be dismissed with its exit.
  - Tests: `ToastHostTests.TheCountdownRunsTheBarDownAndDismissesTheToastWithItsExit`
- **BRIDGE-TOAST-013** (inherited) — A second `Dismiss()` on a toast already removed shall do nothing.
  - Tests: `ToastHostTests.ASecondDismissDoesNothing`
- **BRIDGE-TOAST-014** — The host shall put `Swipe.Dismiss` and a commit command on each container, so a horizontal swipe either way past half the toast's width slides it out.
  - Tests: `ToastHostTests.ASwipeSlidesTheToastOutAndDismissesItWithoutItsExit`, `MicroInteractionsPageTests.SwipingAToastPastHalfItsWidthSlidesItOutTowardsTheSwipeAndDismissesIt`
- **BRIDGE-TOAST-015** — When a swipe commits, the toast shall set its container's opacity to 0 and dismiss itself, so it leaves without playing its exit from its slot.
  - Tests: `ToastHostTests.ASwipeSlidesTheToastOutAndDismissesItWithoutItsExit`
- **BRIDGE-TOAST-023** — When a `Button` with `ToastHost.DismissOnClick` true raises `Click` inside a toast's container, the host shall dismiss that toast in the dispatcher's next job, leaving the click unhandled so the button's command runs first.
  - Tests: `ToastHostTests.DismissOnClickDismissesTheToastAndTheButtonsCommandStillRuns`

### Reduced motion

- **BRIDGE-TOAST-016** — While `ReducedMotion` is set when a countdown starts or continues on a new element, the marked element shall animate `Opacity` from 1, or from where it stood, to 0.35 instead of its named property, which stays at its resting value, and the toast shall still dismiss itself at the end.
  - Tests: `ToastHostTests.UnderReducedMotionTheToastArrivesInPlaceAndTheBarFadesInsteadOfShrinking`, `ToastHostTests.ADetachedToastHoldsItsCountdownAndFinishesItWhenBack`, `BuilderRecipePagesTests.ToastCountdownFadesInsteadOfShrinkingUnderReducedMotionAndStillExpires`
- **BRIDGE-TOAST-017** — The entrance, exit and restack shall take their own builders' reduced forms; the host adds none.
  - Tests: `ToastHostTests.UnderReducedMotionTheToastArrivesInPlaceAndTheBarFadesInsteadOfShrinking`

### Accessibility

- **BRIDGE-TOAST-024** — The host's automation peer shall have the `List` role and, unless the app sets `AutomationProperties.LiveSetting`, a `Polite` live setting.
  - Tests: `ToastHostTests.ItsPeerIsAListAndAPoliteLiveRegionUnlessTheAppSetsAnother`
- **BRIDGE-TOAST-025** — When a toast's container first loads and the host has a peer, the peer shall take the toast's text as its name and raise one change of its name, also when the text equals the last one; a reload shall raise none.
  - Tests: `ToastHostTests.EachToastIsAnnouncedOnceAsTheHostsNameAlsoWhenItsTextRepeats`, `ToastHostTests.AReattachedHostAnnouncesNothingAgain`
- **BRIDGE-TOAST-026** — When several toasts load in the same dispatcher job, the peer shall raise one change to a name holding all their texts, oldest first, on lines of their own.
  - Tests: `ToastHostTests.ToastsShownTogetherAreAnnouncedInOneName`
- **BRIDGE-TOAST-027** — A toast's text shall be what its template shows, one line per text: an element's `AutomationProperties.Name` when set (its root's included), else the name of a peer with the `Text` role. Buttons, invisible elements and those with `AccessibilityView.Raw` are left out with all they hold. A toast without text is not announced.
  - Tests: `ToastHostTests.ATemplatedToastsTextIsItsRootsNameOrWhatItShowsWithoutItsButtons`, `ToastHostTests.EachToastIsAnnouncedOnceAsTheHostsNameAlsoWhenItsTextRepeats`
- **BRIDGE-TOAST-028** — When a toast leaves, the peer shall raise nothing; once none shows, its name shall be the one the app gave the host.
  - Tests: `ToastHostTests.ADismissalAnnouncesNothingAndTheLastOneGivesTheHostItsOwnNameBack`

### Defaults

- **BRIDGE-TOAST-018** — When `MaxCount` is not set, it shall be 3.
  - Tests: `ToastHostTests.MaxCountDefaultsToThreeAndAtMostZeroKeepsOne`
- **BRIDGE-TOAST-019** — When `Show` is called without a `duration`, the countdown shall last 4000 ms.
  - Tests: `ToastHostTests.TheCountdownDefaultsToFourSeconds`

## Invariants

- The host's `Items` and its list of live toasts are in the same order and of the same length: item `i` belongs to toast `i`.
- At most `max(MaxCount, 1)` toasts show after any `Show`.

## Edge cases

- `MaxCount` 0 or negative behaves as 1.
- Lowering `MaxCount` does not trim the stack; the next `Show` does.
- `Dismiss()` before the container loads removes the item and no countdown ever starts.
- A duration of 0 dismisses the toast on the first tick after it loads.
- A toast whose template's root is itself a `Button` has no text.
- On Windows, Avalonia listens to a peer only once a client has reached it in the tree, so a toast shown before that raises no live region event.

## Threading and lifetime

- UI thread only. A `Toast` holds its host, container and countdown; once dismissed it drops its container handlers and is unreferenced by the host. The countdown is a regular engine animation or timer, held by the `Toast`, since `Presto.GetAnimations` omits paused animations (BRIDGE-HELPERS).

## Reduced motion

- Read when each countdown starts: the bar fades its opacity to 35 % instead of moving; the template's builders supply their own reduced forms (BRIDGE-TOAST-016–017). A swipe follows BRIDGE-SWIPE's reduced rule.

## Allocation

- One timer or animation per toast. Not on the tick path otherwise.

## Provenance

- No upstream counterpart.

## Decisions

- **`ToastHost` owns its items and trims instead of queueing.** It is an `ItemsControl` filled only through `Show`, which dismisses the oldest toasts past `MaxCount` before adding; the motion is the item template's `Presence` and the host's `Animate.ItemLayout`, and the swipe is `Swipe` on the container. Reason: a cap trimmed inside the collection's own `CollectionChanged` cannot change it there, so the host must add the items itself; no page waits for a toast, so trimming is enough. Rejected: a queue; a host over a view-model collection.
- **Changes the host did not make throw.** Changing `Items` directly or setting `ItemsSource` throws `InvalidOperationException`, and a re-prepared container's toast drops its handlers on the old container before attaching to the new one. Reason: item `i` must belong to toast `i`, and a change the host did not make desyncs the two silently, so preparing a container indexes past the toast list; a toast attached twice would double its handlers. Rejected: ignoring outside changes; supporting `ItemsSource`.
- **Toast time stops off screen.** The container's `DetachedFromVisualTree` pauses either kind of countdown. On `Loaded`, when the marked element is no longer the one being animated, the old animation is canceled and a new one, sought to where it stood, runs the new element. The countdown animation opts out of `PrestoAvalonia.WhenDetached`, so only the toast pauses and resumes it. Reason: `ContentPresenter` rebuilds its child each time it is attached to a logical tree, so the bar the countdown animated is gone for good and nothing would resume it; a toast nobody can see has not been read. An app-wide `WhenDetached.Revert` would rewind the countdown to full. Rejected: letting both kinds run out off screen; restarting the countdown, which BRIDGE-TOAST-006 rules out.
- **`GetAnimations` omitting paused animations is documented, not fixed.** See BRIDGE-HELPERS.
- **`{presto:ShowToast}` skips a first watched value.** Reason: a toast marks a moment, and a first value under `DoOnChanged` is the state the view starts in, not a change. A cue never passes a first value.
- **`DismissOnClick` is a class handler on `Button.Click` that leaves the click unhandled.** Reason: an Undo button needs both the dismiss and its bound command, and `Button` runs its command only when `Click` stays unhandled; a class handler needs no per-button subscription and no reflection. The dismiss is posted to the dispatcher because `Button` reads its `Command` and `CommandParameter` after raising `Click`, and removing the container first unbinds a command bound through the toast's ancestors, so it never runs. Rejected: a `Toast.DismissCommand` the template binds, which takes the button's only command slot.
- **A toast is announced by its host.** The host's peer is a polite live region that takes the newest toast's text as its name. Reason: Avalonia's Windows backend raises the live region event when the name of an element with a live setting changes, and a new element that arrives named changes nothing. Rejected: a live setting on each toast.
- **Toasts that load together share one announcement.** Reason: a client reads the name after the event, so with one event each it could read the second toast's text twice and lose the first.
- **A toast's text is what its template shows, without its buttons.** It is read once the container has loaded. Reason: the content is often a view model, whose `ToString()` is a type name, and the template builds its text only when measured; a button's label is an action rather than the message, and is still in the tree. The texts are joined by line breaks, as punctuation would be wrong in some languages. Rejected: `ToString()`; requiring every template to name its root.
- **A dismissal is silent.** The host's name goes back to the app's without an event. Reason: the toast has been announced already, and an event would read out the host's own name. While other toasts show, the name stays the last announcement.

## Non-goals

- No queue: toasts past the cap are trimmed, not deferred.
- No `ItemsSource` support; the host owns its `Items`.
- No animation properties of its own; the motion is the template's.

## Open items

- Starting paused under an existing hover (010) is tested only through focus: a toast that appears under a still pointer is not `IsPointerOver` until Avalonia re-hit-tests after a render, so its countdown runs a frame or two before the hover pauses it.
