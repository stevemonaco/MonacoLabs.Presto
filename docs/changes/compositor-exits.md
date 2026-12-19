# Play exits on the render thread

## Why

`PrestoAvalonia.Thread` put arrivals on the render thread because entrances are what stall while a view loads. Exits stall just as visibly: the old content fades while the new view is being built, which is exactly when the UI thread is busiest. They stayed behind because a held exit polls its element through `OnUpdate` and ends a cancel through `OnPause`, and the compositor carries neither (BRIDGE-PRESENCE, "Arrivals take `PrestoAvalonia.Thread`; exits stay on the UI thread"). The decision defers the work rather than rejecting it.

Backlog items:
- `[BRIDGE-PRESENCE]` Play `Presence` exits on the compositor, once the poll and the cancel are off the animation's callbacks.
- `[BRIDGE-PRESENCE]` Share sampled compositor tracks across an arrival batch. Each arrival compiles alone, at up to 63 KB and 88 µs with a sampled track, so 40 rows with `OutBack` cost about 3.5 ms and 2.5 MB in one frame.

## What

Under `PrestoAvalonia.Thread="PreferCompositor"`, departure ghosts, held hides and `AnimateExit` play on the render thread when the compositor can carry their builder, and fall back to the UI thread when it cannot, with the same Debug note arrivals log. Nothing changes under the default `UIThread`, and every rule about when an exit plays, what the ghost looks like and what `Wait` holds stays as it is.

Two pieces of bookkeeping move off the animation:

- **The end of an exit** becomes one internal callback that runs once whether the animation completes, is canceled, is reverted or loses its last track to another owner. UI-thread and compositor exits both report through it.
- **The poll of a held element's base `IsVisible`** becomes a watcher owned by `Presence`, running each engine frame while a hide is held.

**A batch compiles once.** Members of an arrival or exit batch that share a builder share compiled tracks wherever their values and timing agree, differing only in delay.

## Decisions

- **One end callback, owned by the exit, replaces `OnComplete` and `OnPause`.** Reason: each exit site wraps both callbacks and checks `Canceled` by hand, three times today, and the compositor has no pause callback to wrap. The builder's own `OnComplete` still runs first. Rejected: adding `OnPause` to `CompositorAnimationParams`, a public surface for an internal need.
- **The visibility watcher runs on the engine, per held hide.** Reason: nothing reports a base change under a hold, so something must poll. A UI thread too busy to poll is also too busy to have shown the element again. Rejected: a dispatcher timer like `Popover`'s, which would notice a re-show up to 30 ms late in the middle of a fade.
- **A hide that is shown again reverses on its own thread.** `CompositorAnimation.Reverse` recompiles from the mirror, so BRIDGE-PRESENCE-039 holds as written.
- **The element takes the arrival's place only when the threads differ.** An exit on the compositor starting over a compositor arrival is an ordinary handover inside the registry, read from the mirror. The ghost's snapshot still needs the element to stand where it was drawn (BRIDGE-PRESENCE-064).
- **Ghosts animate one by one, sharing tracks.** Reason: each ghost is dismissed when its own exit ends, and an element attaching again cancels only its own. Rejected: one compositor animation over the whole batch, which holds every ghost until the last ends.
- **Tracks are shared through a cache that lives as long as the batch job.** Its key is the builder instance, the resolved values and the timing without the delay. Function values and per-target starts compile alone, as they do within one animation today (BRIDGE-THREAD-025). Reason: no lifetime to manage, and no stale hit when a builder changes. Rejected: a cache on the builder.
- **Text exits stay on the UI thread**, as text arrivals do. Reason: a split block leaves as up to 256 ghosts, and the recipes for them blur and mask.
- **`Popover.Close` is not part of this.** Reason: its presenter often sits in a native popup with its own lifetime; once exits have settled it can adopt the same end callback.

## Spec changes

**BRIDGE-PRESENCE-EXIT**
- Added: an exit shall play on the thread `PrestoAvalonia.Thread` asks for on the leaving element, read as it leaves; a split block's piece ghosts shall play on the UI thread.
- Added: a ghost shall be dismissed, its bitmaps disposed and its `Wait` released once, however its exit ends, on either thread.
- Added: a batch's members shall share compiled tracks when their values and timing agree.
- -020, -032 and -047 gain tests on the compositor path; their wording stands.

**BRIDGE-PRESENCE**
- -038 changed: while a held exit plays, `Presence` shall read the base `IsVisible` on every engine frame.
- -062 loses its exit exclusion. The non-goal "A thread choice for exits" and the matching half of the thread decision are struck.

**BRIDGE-THREAD**: the non-goal narrows to `Motion` states, unless `compositor-motion-states.md` has removed it already. -025 extends sharing from one animation's targets to a batch's.

**BRIDGE-HELPERS**: `AnimateExit` follows the control's thread and returns a `ThreadedAnimation?`. This is a breaking return type: a caller that only keeps, cancels or awaits it recompiles unchanged.

## Tasks

1. **End callback.** An internal end notification on `Animation` and `CompositorAnimation`, adopted by `ExitGhost`, `Hide` and the page transition. No behavior change; the existing suites are the proof.
2. **Visibility watcher.** Replaces `Hide`'s `OnUpdate` wrapper. Tests: `PresenceVisibilityTests` unchanged, and the watcher stops with the hold, so the engine idles.
3. **Held hides on the compositor.** Parameterize `PresenceVisibilityTests` over both threads: hide, show again mid-way, hide again, detach mid-hold, `ReduceAll`.
4. **Ghosts on the compositor.** Parameterize the ghost, batch, `Wait` and scope tests. New: a rendered frame of a ghost whose element had a render transform, mid-exit, matches the UI-thread one, since the ghost's own `MatrixTransform` has to compose with the composition transform in the same order.
5. **Shared tracks.** The batch cache for arrivals and exits. Tests: 40 rows with a sampled ease compile once; a function value compiles alone; an allocation budget recorded in BRIDGE-THREAD's Allocation section.
6. **`AnimateExit`.** The thread, the return type, `PublicAPI.Unshipped.txt`, and the callers in the gallery.
7. **Gallery.** The Compositor page's arriving list gains "Clear" under Freeze UI thread: the rows keep leaving while the thread is blocked. Visual check on Desktop.
8. **AOT and docs.** A probe case for a compositor ghost, the guide's thread section, CHANGELOG.

## Open questions

None.
