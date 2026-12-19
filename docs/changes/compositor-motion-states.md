# Play Motion states on the render thread

## Why

BRIDGE-MOTION keeps every state on the UI thread, "left out unless a sample shows the need". The gallery has since shown it. When its tests ran with `PrestoAvalonia.Thread` defaulting to the compositor, the mixing warning (BRIDGE-THREAD-049) was logged 330 times, nearly all from cards whose entrance had moved to the render thread while their hover motion stayed behind. A UI-thread transform and a compositor transform on one element multiply, so a card hovered during its entrance is scaled twice.

That makes the one-line opt-in, `PrestoAvalonia.Thread="PreferCompositor"` on a `Window`, unsafe for any app that uses both `Presence` and `Motion`, which is most of them. Moving states closes the gap and also keeps hover and press feedback smooth while a view loads.

Backlog items:
- `[BRIDGE-MOTION]` Play transform- and opacity-only `Motion.*` states through the compositor.
- `[BRIDGE-MOTION]` Looping `Motion` states keep running while their element is hidden. On the compositor that would also keep the render loop awake.

## What

`Motion` states read `PrestoAvalonia.Thread` as triggers and arrivals do. Under `PreferCompositor`, an element whose states the compositor can carry plays all of them there; any other element plays all of them on the UI thread. Layering, return to rest, orchestration, reduced forms and the snap on attach behave the same on both.

Looping states pause while their element is not effectively visible and resume when it is, on either thread, as `Animate.OnAttached` already does (BRIDGE-ATTACH-032 to -035).

## Decisions

- **An element's states share one thread.** The tracker checks every state's motion, reduced form and `Leave` when its list is built, and uses the compositor only if all of them fit. Reason: states hand properties to each other, and a property handed between threads would be driven twice or jump. Rejected: choosing per state, which mixes threads on one property; choosing per property, which splits one builder into two animations with two clocks.
- **`Compositor` throws where a state is set, `PreferCompositor` notes the fallback once.** Reason: BRIDGE-MOTION already validates states at the setter, and the note is the one arrivals log.
- **A transition starts from the mirror.** An entering state takes the property from the running animation inside the compositor registry, so it starts where the element is drawn. Reason: this is BRIDGE-MOTION-015's "no jump" on the other thread.
- **At rest nothing is held.** When a return to rest completes, its tracks and holds are released and the composition properties are identity. Reason: BRIDGE-MOTION-019 promises no residue, and a local transform set later must apply.
- **Rest for an opacity or brush property is read from the base value as the return starts**, as now. The compositor hold sits at `Animation` priority, so the base is readable under it.
- **The thread is read when the state list is built and on attach.** A later change applies at the next rebuild. Reason: switching an element whose states are holding would need a handover for a setting that is written once.
- **Hidden loops pause, finite states do not.** Reason: a finite state ends by itself, and its end value must be there when the element shows again.
- **The library default stays `UIThread`.** Reason: the other costs in BRIDGE-THREAD's decision still stand. Task 7 repeats the trial, so that decision can be looked at again with numbers.

## Spec changes

**BRIDGE-MOTION**
- Decision "Every state plays on the UI thread" replaced by the first decision above.
- Added:
  - States shall play on the thread `PrestoAvalonia.Thread` asks for on the element when its state list is built; under `PreferCompositor`, all on the compositor when it can carry every state's motion, reduced form and `Leave`, and all on the UI thread otherwise.
  - Under `Compositor`, a state it cannot carry shall throw `NotSupportedException` where it is set.
  - On the compositor, a property changing winner shall start from where it is drawn.
  - When a return to rest ends on the compositor, no track, hold or composition transform shall remain.
  - While an element is not effectively visible, its looping states shall be paused, and shall resume when it is, unless something else paused them.
- -015, -016, -019, -034 to -038 and -049 to -057 are tested on both threads; their wording stands.

**BRIDGE-THREAD**: the non-goal about `Motion` states is struck, and -049's warning no longer fires for an element whose arrival and states share the compositor.

**BRIDGE-PRESENCE**: an edge case for a state that takes over a property of an arrival still running.

## Tasks

1. **Spike.** Hover in and out ten times a second on 50 cards on the compositor, measuring start cost and garbage per transition against the UI thread. BRIDGE-THREAD measured 19 µs against 12 µs for exact tracks and 88 µs against 15 µs for a sampled one. Record the result, and if sampled tracks dominate, cache compiled tracks per state and direction in task 3.
2. **Seam.** `MotionTracker` drives its animations through a small internal interface that a UI-thread `Animation` and a `CompositorAnimation` both fit. No behavior change.
3. **Compositor path.** Thread choice, entering, leaving, settling, attach snap, looping resume. Parameterize `MotionStateTests` over both threads.
4. **Orchestration.** `StaggerChildren`, `DelayChildren` and each `Order` across a source and followers that landed on different threads, where the end times come from the mirrors.
5. **With arrivals and layout.** Tests: a hover during a compositor entrance shows one scale, not two; a layout transition and a press on one element still follow the registry's one-owner rule.
6. **Hidden loops.** Both threads, with the engine idling while hidden.
7. **Trial.** Run `PrestoGallery.Tests` with `PreferCompositor` at the window, as the `PrestoAvalonia.Thread` change did, and record the failures and warnings beside its 23 and 330. The setter is not left on.
8. **Gallery and docs.** The States page gains a thread switch with Freeze UI thread. The guide's thread section drops its warning about hover motion. An AOT probe case, CHANGELOG.

## Open questions

None.
