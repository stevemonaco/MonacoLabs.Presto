# Bridge lifecycle fixes

## Why

A code review of 0.7.0-preview.1 claimed a set of lifecycle bugs in the bridge's event, frame and binding plumbing (its items 9 to 14). Each was checked against Avalonia 12.2.2 with a headless probe. These hold:

- **Snapping dies after the first touch scroll.** One finger scroll leaves the scroller's `ScrollContainer` believing a pointer is still down, for good. `ScrollSnap` never runs again on that scroller, by touch, wheel or mouse.
- **One user of a scroller can disturb the others.** The first observer, scroll value, parallax element or cue on a scroller creates the timers all of them share, inside its own scope and with its scope's defaults.
- **A window hidden with `Window.Hide()` keeps the engine running.** A tray app with an endless loop on its page ticks for as long as it sits in the tray.
- **`WhenDetached` loses track of some animations.** An animation restarted after it completed, or created inside a `DetachedFromVisualTree` handler, no longer pauses when its control leaves the tree. A loop then keeps the engine awake and the removed control alive.
- **A follow bound to a value that becomes `NaN` can stick there**, or keep the engine awake.
- **Two follows of one property on one control share their source**, so removing the upper one kills the lower one.

## What

**Scroll container**
1. A touch or pen scroll counts as a pressed pointer until the finger lifts, and no longer. The snap waits while the finger rests mid-scroll, and runs once the scroll and its inertia have settled.
2. The container's shared timers belong to no scope and take no app or scope defaults. Reverting one user's scope leaves a smoothed `Sync` converging and a pending resize refresh pending for the others. A default `Loop` or `Delay` no longer keeps the engine awake after a scroll.

**Hidden signal**

3. A window that is not visible counts as a minimized one does. When every window is minimized or hidden, `Presto.Engine.Hidden` is true, and the engine carries on without a jump when one is shown.

**`WhenDetached`**

4. A tracked animation or timeline that is restarted, reset or sought after it completed, or after a detach reverted it, follows its controls again.
5. An animation created while its control is being detached is counted as created on a detached control. It runs, resumes nothing by mistake, and pauses at the next detach.
6. Creating an animation from a callback the detach itself runs (`OnPause`) no longer makes the tracker skip another animation of the same control.

**Follow**

7. A follow shows a value at once when that value, the one before it or any channel of either is not finite, for every type it can ease.
8. Two follows of the same property on one control, such as a control template's `{presto:Follow}` under a `Follow.Bind` from code, each keep their own source. Disposing the upper one uncovers the lower one at its current value.

**What does not change**
- `ScrollContainer`'s public surface, its wake window and the snap's rules.
- `AvaloniaFrameSource`: which window it picks does not matter to delivery (see Decisions).
- An animation created on a detached control still runs until a later detach (BRIDGE-HELPERS-026).
- `PauseOnHidden = false` still opts out of the hidden signal.

## Decisions

**A touch scroll holds the pointer down through its scroll gesture.**
- The scroller listens for `PointerCaptureLost` on the direct route and drops that pointer. If a `ScrollGestureEvent` arrives while a pointer is pressed, the container also holds that gesture's id, and lets it go on the gesture's `ScrollGestureInertiaStarting` or `ScrollGestureEnded`. `PointerDown` is true while either is held. The last release restarts the snap wait, as today.
- Reason: `PointerCaptureLostEvent` is a direct event, and the container subscribes to it for tunnel and bubble, so its handler has never run. When the scroll recognizer takes the pointer, Avalonia sends the release to the recognizer alone: neither the scroller nor the `TopLevel` sees a `PointerReleased`, and the pointer stays in the set.
- Rejected: only correcting the route. The capture is lost as the scroll starts, not as the finger lifts, so the snap would start under a finger that rests for 150 ms.
- Rejected: clearing the set on the next press. A wheel scroll after a touch scroll would still not snap.
- The decision's text about a `PointerCaptureLost` handler on the `TopLevel` is dropped: the code has none, and none is needed. A capture that moves out of the scroller notifies the scroller, and one that stays inside sends its release through it.

**The container creates its timers outside any scope, with the library's own defaults.**
- The constructor sets the engine's current scope to null and its defaults to a new `PrestoDefaults` while it creates the four timers, and restores both in a `finally`. `PieceGhosts` and `Presence` already step out of the scope this way.
- Reason: the container's lifetime is that of its last user (BRIDGE-SCROLLOBSERVER-056), and it cancels the timers itself. The next scroll revives canceled ones, so the visible damage is a smoothed `Sync` that stops where it was, and thresholds measured for the old layout until the next resize.
- Rejected: passing `Delay = 0, Loop = 0` on each timer, which leaves playback rate, alternate, reversed and the default callbacks to leak in.

**A hidden window counts as minimized.**
- `HiddenSignal` counts a window as shown only when it `IsVisible` and is not minimized, and re-evaluates on every `Window.IsVisible` change as well.
- Reason: `Hide` leaves the window in the lifetime's `Windows` with its `WindowState` unchanged, so nothing the signal reads today changes. Nobody can see either window, and the reason for pausing is the same (CORE-ENGINE, "Hidden pauses the engine").
- Rejected: teaching `AvaloniaFrameSource` to skip hidden windows. `TopLevel.RequestAnimationFrame` queues on the global `MediaContext`, so a request made through a hidden window is delivered like any other. With the signal fixed, the source is stopped while every window is hidden.

**A revived root is tracked again through a core hook.**
- The engine gets an internal `TimerRevived` hook beside `TimerCreated`, raised for a root when `ReviveTimer` clears its canceled state. The bridge points it at the detach tracker. The tracker finds the root in its weak table, counts afresh which of its visuals are attached, and adds itself to the lists it was pruned from.
- Reason: ended trackers must leave the per-visual lists, or repeated animations of a long-lived control pile up (BRIDGE-HELPERS-039). The weak table still knows the root, so only the moment of revival is missing.
- `timer-and-numeric-fixes.md` makes `Resume` revive a canceled timer through `ReviveTimer` too, so land it first: the hook then covers `Resume` with no code of its own, and the added requirement names it.
- Rejected: keeping ended trackers in the lists; polling on `Resume`, which every pause and resume would pay for.

**A visual's attached state is kept with its trackers.**
- The attached value holds the tracker list and one attached flag, set by the shared handlers before they notify. A new tracker counts that flag instead of asking the visual. For a visual's first tracker, the flag starts true only when the visual is attached and its presentation source's root is still its ancestor.
- Reason: Avalonia raises `DetachedFromVisualTree` while `IsAttachedToVisualTree()` still says true, so a tracker added then counts an attachment whose end it never hears of. Its count stays one too high, and no later detach reaches zero. The root is no longer an ancestor at that moment, which tells the two apart.
- The notification runs over the trackers present when it began, and pruning waits until it ends.
- Rejected: a dispatcher post that recounts, which leaves the wrong count for a turn; counting on `Loaded`, which never comes for a control detached before its job runs.

**A follow that meets a value that is not finite shows it at once.**
- The check covers both ends and every decoded channel, not only a `double` being left.
- Reason: a spring towards `NaN` never settles, so the engine never idles. For `float`, and for the channel types, the poisoned animation is also kept and eases every later value from `NaN`. A `double` recovers at its next value, since leaving `NaN` already snaps.
- Rejected: easing the finite channels and snapping the others. A `Point` with one `NaN` has no position to move to.

**Follows of one property each claim a companion of their own.**
- `FollowBinding` claims, when it is subscribed, the first companion of the property that no live follow on the same target holds, and gives it back when disposed. The registry keeps one companion per property and position, created when first needed.
- Reason: the companion is bound at local value, so a second follow's source replaces the first's, and disposing it leaves the first with nothing.
- Rejected: a companion per binding, since registered properties are never released; throwing on a second follow, which would forbid overriding a template part from code.

## Spec changes

**BRIDGE-SCROLLOBSERVER** (`scroll-observer.md`)
- 048: "The snap shall not start while any pointer pressed on the scroller (scrollbars included) remains down, one whose press became a touch or pen scroll included; releasing the last of them, even outside the scroller, or losing its capture to anything but that scroll, shall clear the pressed state and restart the snap wait."
- Add: "When a touch or pen scroll ends, with inertia or without, the scroller's pressed state shall clear, and the snap shall run once the offset has settled."
- Add: "A container's timers shall register with no scope and take no default of the application's or a scope's, so reverting the scope its first user was created in shall leave the evaluation, the wake window and a pending refresh of the others running."
- Rewrite the decision "Pressed pointers are tracked per pointer…" as above. Add the decision on the timers.
- Edge cases: correct the line that names "`TopLevel` release/capture-loss handlers".

**BRIDGE-INIT** (`initialization.md`)
- 020: "While the classic desktop lifetime has at least one window and every one of them is `Minimized` or not visible (`Window.Hide`), the bridge shall hold `Presto.Engine.Hidden` true; an `IToolWindow`, such as the DevTools window, does not count."
- 021: re-evaluated on every `Window.WindowState` and `Window.IsVisible` change and, in a dispatcher post, on every window opened or closed.
- 012 stays. Add an edge case: a hidden window can hold the frame request, which is delivered all the same.
- Invariants and the provenance line: "minimized" becomes "minimized or hidden".
- Add the decision "A hidden window counts as minimized".

**BRIDGE-HELPERS** (`control-helpers.md`)
- Add: "When a tracked root that was canceled (completed, or reverted by a detach) is revived by `Restart`, `Reset` or `Seek`, it shall follow its visuals again under the mode it was created with, counting those attached at that moment."
- Add: "An animation created from a `DetachedFromVisualTree` handler of its visual, or from a callback the detach runs, shall pause or revert at the visual's next detach."
- Add: "Creating or ending an animation of a visual while its detach or attach is being handled shall not keep the visual's other roots from being paused, reverted or resumed."
- Extend the decision "Detach tracking hangs off the control" with the attached flag and the revive hook.

**BRIDGE-FOLLOW** (`follow.md`)
- 011: add "or either has a channel that is not finite" to what shows at once.
- 009 stays, as the `AnimateInitial` case of the same rule.
- 015: "one per animated property" becomes "one per animated property and per follow of it live on the target".
- Add: "When a follow is disposed over another follow of the same property on the same target, the property shall show the other's current value, and the other shall go on following its source."
- Update the decision "The wrapped binding resolves on a hidden companion property of the target".

## Tasks

Tasks 1, 2, 3 and 4 share no source, test or spec file and can run at once.

1. **Scroll container** (`Events/ScrollContainer.cs`, `scroll-observer.md`).
   - `ScrollSnapTests.ATouchScrollThatEndsLetsTheSnapRun`: `TouchBegin`, `TouchMove` past the start distance, `TouchEnd`; `PointerDown` is false, and a later offset change snaps. Theory over a lift in motion (inertia) and one after a rest over 200 ms (no inertia).
   - `ScrollSnapTests.TheSnapWaitsWhileAFingerRestsMidScroll`: no snap until the lift.
   - `ScrollSnapTests.LosingTheCaptureClearsThePressedPointer`: `pointer.Capture(null)`.
   - `ScrollObserverTests.RevertingTheScopeOfTheFirstObserverLeavesASmoothedSyncConverging`.
   - `ScrollObserverTests.RevertingTheScopeOfTheFirstObserverKeepsThePendingRefresh`: resize the content, revert, and the other observer's `OffsetStart` follows the layout.
   - `ScrollObserverTests.TheEngineIdlesAfterAScrollWhateverTheDefaults`: theory over a scope's defaults and `Presto.Defaults`, with `Loop` and `Delay` set.
2. **Hidden windows** (`Platform/HiddenSignal.cs`, `initialization.md`).
   - `LifetimeHiddenTests.HidingTheOnlyWindowPausesAndShowingResumesAtTheSameProgress`.
   - `LifetimeHiddenTests.AHiddenMainWindowBesideAShownOneKeepsTicking`.
   - `LifetimeHiddenTests.OneWindowHiddenAndTheOtherMinimizedPauses`.
3. **Detach tracking** (`Targets/DetachTracker.cs`, `PrestoAvalonia.cs`, core `Engine.cs` and `Timer.cs`, `control-helpers.md`; `EngineTestBase` and `BridgeTestBase` reset and reinstall the new hook beside `TimerCreated`).
   - `WhenDetachedTests.ACompletedAnimationRestartedPausesAtTheNextDetach`: theory over what pruned it, a later animation of the control or a reattach.
   - `WhenDetachedTests.ACompletedTimelineRestartedPausesAtTheNextDetach`.
   - `WhenDetachedTests.ARevertedAnimationRestartedRevertsAtTheNextDetach`: `WhenDetached.Revert`.
   - `WhenDetachedTests.AnAnimationCreatedInADetachHandlerPausesAtTheNextDetach`: theory over a handler added before and after the tracker's, with and without an earlier animation, and over the control itself or its parent being removed.
   - `WhenDetachedTests.AnAnimationCreatedFromOnPauseLeavesTheOthersPaused`: a canceled animation first in the list, the creating one second, a loop third.
   - `WhenDetachedTests.RepeatedPrestoSetCallsDoNotAccumulateInDetachTracker` and `AControlDetachedForGoodIsCollectedWithItsAnimation` stay green.
4. **Follow** (`Bindings/Follower.cs`, `Bindings/FollowBinding.cs`, `Bindings/CompanionProperties.cs`, `follow.md`).
   - `FollowerTests.AValueThatIsNotFiniteShowsAtOnceAndTheNextOneEases`: theory over `double`, `float` and `Point`, with `NaN` and infinity; the engine idles after it, and two finite values later the follow eases again.
   - `FollowBindingTests.DisposingAFollowUncoversTheOneBelowIt`: a template-priority follow under a `Follow.Bind`, whose source changes while it is covered.
   - `FollowBindingTests.RebindingAPropertyKeepsTheNewSource`: the first handle disposed after the second bind.
5. **Changelog and hand checks.** `CHANGELOG.md` entries for the touch snap, hidden windows and `WhenDetached`.
   - On a touch screen, on a page with a snapping scroller: fling, let it settle, then scroll with the wheel; both snap, and a finger resting mid-scroll does not start one.
   - On Desktop: hide a window with a running loop and see the process idle, then show it again without a jump.

## Open questions

None.
