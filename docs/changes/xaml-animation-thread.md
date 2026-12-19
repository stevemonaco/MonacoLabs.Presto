# A thread choice for XAML triggers and Presence arrivals

## Why

A compositor animation has no XAML spelling. BRIDGE-THREAD's decision "The thread is an argument on bridge entry points" keeps every XAML entry point on the UI thread except `PrestoPageTransition.Thread` and `LottieView.Playback`'s `Thread`, and lists "a thread mode on the other XAML entry points (`Animate.OnAttached`, `Presence`, recipes)" as a non-goal. BRIDGE-PRESENCE's "Lifecycle animations run on the UI thread" defers the compositor for arrivals with "Reason: not recorded."

Two apps have since worked around the gap:

- **Tempo**: the ambient backdrop drift is an `AnimateOnCompositor` call in `ShellView` code-behind, started on load and reverted on unload by hand.
- **Lucid** (an outside app) wrote two helpers. `CompositorAnimate.OnAttached` is `Animate.OnAttached` on the render thread, for a splash pulse that has to keep moving while startup holds the UI thread. `ItemArrivals.Arrive` is `Presence.Arrive` on the render thread, for item entrances that otherwise stall while content loads on the UI thread.

The reasons the decision gives are about the core and the params: the core stays Avalonia-free, `Presto.Animate` cannot act on a thread setting, and one handle cannot split mixed targets across threads. None of them rules out a bridge attached property that the bridge's own XAML entry points read and pass to `PrestoAvalonia.Animate(…, thread)`. The thread stays a bridge argument. XAML just gets a way to supply it.

The same investigation turned up two smaller costs on the render-thread path, folded in here: the compiler samples every track when any one track needs sampling, and the path's first use costs 16–24 ms (ReadyToRun) wherever it happens to fall.

## What

**`PrestoAvalonia.Thread`**, an inherited attached property of type `AnimationThread`, default `UIThread`. The `Animate` triggers (`OnAttached`, `OnTapped`, `OnChanged`, `OnCue`) and Presence arrivals (`Initial`, `Enter`, `Arrive`, `Reveal`) read it from their element when they play, and play through `PrestoAvalonia.Animate(element, parameters, thread)` instead of `Presto.Animate`. Because it is inherited, setting it on an `ItemsControl` covers its containers, and setting it on a `Window` covers the app:

```xml
<Border presto:PrestoAvalonia.Thread="PreferCompositor" presto:Animate.OnAttached="{x:Static motion:Splash.Pulse}" />
<ItemsControl presto:PrestoAvalonia.Thread="PreferCompositor" presto:Presence.Arrive="{x:Static motion:Cards.Rise}" />
```

Lucid's `CompositorAnimate.OnAttached` then becomes `Animate.OnAttached` with `PrestoAvalonia.Thread="PreferCompositor"`, its `ItemArrivals.Arrive` becomes `Presence.Arrive` set the same way, and Tempo's drift moves into `ShellView.axaml`.

**What carries over unchanged on the render thread.** An `OnAttached` animation still pauses while its element is hidden and resumes when it is shown, still replays when the flags change (Following a change, BRIDGE-REDUCED) and on its `ReplayOn` property, and a detach, a new value or `null` still reverts it. One-shot triggers still revert when they complete. A compositor handle can pause, resume and revert, so these rules hold as written. Each one gets a test on the compositor path.

**What stays on the UI thread.**
- Text reveals: a `TextBlock` with `TextReveal.Pieces` plays on its split pieces (`PieceTargets`), which are not compositor targets, whatever `Thread` says.
- Presence exits, hides and ghosts. A held exit polls base visibility through its `OnUpdate` (`Sync`) and ends on a cancel through `OnPause`, and the compositor carries neither callback. Moving exits needs that bookkeeping off the callbacks first, which is a backlog item, not part of this change.
- `Motion.*` states, which stay UI-thread by BRIDGE-MOTION's "Every state plays on the UI thread" (backlog `[BRIDGE-MOTION]`).
- A builder the compositor cannot carry, under `PreferCompositor`, falls back silently as it does today. In a Debug build the fallback logs once (see Decisions).

**Handover.** When a UI-thread animation takes over an element whose compositor arrival is still running (an exit, a UI-thread replay), the element first takes the arrival's mirror values, then the arrival reverts, as `PrestoPageTransition` does between its threads. Without that, the UI-thread animation reads its start values from the element's own properties, which the compositor never wrote, and jumps.

**Compiler sampling.** When some tracks compile exactly and others need sampling, only the sampled tracks are read at the 100 sample points. Exact tracks are read at the two ends only. The compiled output does not change. Earlier measurement put the waste at about 0.5 ms of Lucid's DealIn steady-state compile.

**Warm-up.** An optional call that runs the render-thread path's first-use work (compiler, codec, composition animation and expression setup) without drawing anything, so an app can pay the 16–24 ms during a splash rather than on its first animated interaction. Lucid's splash does this today only because its splash animation happens to run on the compositor.

## Decisions

- **The thread is an inherited bridge attached property, read when the trigger plays.** `PrestoAvalonia.Thread` lives in the bridge, so the core never sees it, and it is passed as the `thread` argument of `PrestoAvalonia.Animate`, so `Presto.Animate` and the params stay thread-free. It is read at play time rather than when the trigger property is set, so a change takes effect at the next play, and a running animation keeps the thread it started on. Reason: this answers each objection behind "The thread is an argument on bridge entry points" (core, params, mixed targets: one trigger has one target), and inheritance makes a list's arrivals, or a whole app, opt in with one setter. Rejected: a `Thread` setting on `AnimationBuilder` or `AnimationParams`, which that decision already rejects. Also rejected: a separate `CompositorAnimate.OnAttached` set of properties, Lucid's shape, which doubles every trigger property and has no answer for Presence.
- **`PrestoAvalonia` owns the property.** Both `Animate` triggers and `Presence` read it, and `PrestoAvalonia.Animate(…, thread)` is what it feeds, so it sits beside that argument. Reason: on `Animate` it would look like a trigger setting that `Presence` happens to borrow. Rejected: `Animate.Thread`; the core's `Presto` class, which cannot hold an Avalonia property.
- **The default stays `UIThread`.** The `PreferCompositor` check is not the reason: it costs 1.6 µs and 656 B per start. The measurements (headless, Release, one warm target, median, without the render thread's own work):

  | Start | exact tracks (`Y`, `Opacity`) | with a sampled track (`X`, `Y`, `Opacity`, `OutBack`) |
  |---|---:|---:|
  | `UIThread` | 12 µs, 5.6 KB | 15 µs, 6.6 KB |
  | `Compositor` | 19 µs, 9.2 KB | 88 µs, 63 KB |
  | `PreferCompositor` | 20 µs, 10 KB | 97 µs, 63 KB |

  The reasons against defaulting to it are:
  - A start that needs sampling costs about six times a UI-thread one and allocates about ten times as much, which a long list of arrivals multiplies.
  - Reads stop matching the screen. `Presto.Get`, a binding or a test reading a control's transform or opacity sees the UI-side value, not what is drawn (a BRIDGE-THREAD non-goal).
  - A UI-thread shorthand and a compositor transform on one element multiply, with only a Debug warning (BRIDGE-THREAD-049). For example, a `Motion` hover scale on an element whose `OnAttached` pulse has moved to the compositor would compound with it.
  - Compositor animations start at the next commit, not at creation.
  - Browser gains nothing, since its render loop is the UI thread.
  - Every existing app would change behavior on upgrade with nothing in its XAML saying so.

  Reason: since the property is inherited, one setter on the `Window` gives an app the `PreferCompositor` default with those trade-offs accepted. Flipping the library default should wait until the gallery has run with that setter at its root (a task below). Rejected: defaulting to `PreferCompositor` now.
- **`Compositor` on a trigger throws at play time.** `PrestoAvalonia.Thread="Compositor"` with a builder the compositor cannot carry throws `NotSupportedException` when the trigger plays, as an invalid builder already throws from `Presto.Animate` at play time (BRIDGE-ATTACH edge cases). Reason: the forced mode exists to fail loudly. The silent mode is `PreferCompositor`.
- **A Debug-build note when a XAML animation falls back.** Under `PreferCompositor`, a trigger or arrival that falls back logs one Avalonia `Animations` warning naming the origin (`Animate` or `Presence`), the element type and the reason `CanAnimateOnCompositor` gives (or that a target or brush does not fit). It logs once per builder instance and reason, so a list of a hundred arrivals logs once. Reason: code that calls `PrestoAvalonia.Animate` can inspect `ThreadedAnimation.OnCompositor`, but XAML has no handle to inspect, so an app has no way to learn that a declared render-thread animation runs on the UI thread. Uses the same channel as BRIDGE-THREAD-049. Rejected: a Release-build log, which would be noise in apps that choose `PreferCompositor` knowing it falls back. Also rejected: a CORE-DIAGNOSTICS counter, which the core cannot attribute to a thread.
- **Presence keeps one handle per element, with its batch index.** A compositor arrival is created per element with the batch's index and targets, as the UI-thread `new Animation(control, …, index, allTargets)` is today, through an internal `CompositorAnimation` constructor that takes them. Reason: each element's tracker keeps its own revertible for revert-on-departure, `Presto.Remove(element)` and visibility holds, and staggers resolve exactly as they do on the UI thread. Rejected: Lucid's `ItemArrivals` shape, which collects the batch and starts one compositor animation over all of it once layout finishes. It shares sampled tracks across uniform targets (BRIDGE-THREAD-025), but it delays every arrival by a pass and makes one element's departure revert a whole batch's handle. Cost: per-element creation loses track sharing. Sharing a compiled-track cache across a batch is a follow-up if the compile shows in a profile.
- **Presence drops `HostLifetime` on the compositor path.** Arrivals set `HostLifetime = WhenDetached.Continue`, which `CanAnimateOnCompositor` rejects (BRIDGE-THREAD-012), so as the code stands today every arrival would fall back. The compositor path leaves it unset. Reason: a compositor animation's mirror targets a scratch object and is never paused or reverted on detach, which is what `Continue` asks for.
- **Exact tracks are not sampled.** When a compile mixes exact and sampled tracks, only the sampled ones are read at the intermediate points. Reason: an exact track uses only its first and last samples (`CompositorCompiler.Compile`), so the other 99 reads and their arrays were discarded work. Whether the mirror's seek can skip rendering exact tweens is an open question, because the seek is core timing.

## Spec changes

**BRIDGE-THREAD** (`animation-thread.md`)
- Decision "The thread is an argument on bridge entry points": XAML entry points read the inherited `PrestoAvalonia.Thread` and pass it as the argument. The `Animate` triggers and Presence arrivals join `PrestoPageTransition.Thread` and `LottieView.Playback`'s `Thread` as XAML entry points that take a thread. The rejection of a params or builder setting stands.
- Non-goal "A thread mode on the other XAML entry points" struck. It is replaced by: "A thread mode for Presence exits and `Motion` states: they stay on the UI thread." Recipes are builders and take the thread of whatever plays them.
- Added: "`PrestoAvalonia.Thread` shall be inherited, and shall default to `UIThread`." It is an attached property on `PrestoAvalonia` (a type BRIDGE-HELPERS owns), specified here beside the `thread` argument it supplies.
- Added: "When the compositor animation compiles tracks of which some are exact (BRIDGE-THREAD-016) and some sampled, it shall read only the sampled tracks at the intermediate sample points." Tests: the existing exact and sampled compile tests unchanged, plus an allocation budget.
- Added (warm-up): "`PrestoAvalonia.WarmUpCompositor(…)` shall run the render-thread path's first-use work without starting an animation on any visual that is drawn." Exact shape is an open question.

**BRIDGE-ATTACH** (`xaml-attach.md`)
- BRIDGE-ATTACH-029 changed: "Trigger animations shall run on the thread `PrestoAvalonia.Thread` resolves to on the element when the trigger plays, through `PrestoAvalonia.Animate`; a text reveal on pieces (-024) shall run on the UI thread whatever the thread."
- Added:
  - "A change of `PrestoAvalonia.Thread` shall take effect at the trigger's next play and leave a running animation on its thread."
  - "Under `PreferCompositor`, an `OnAttached` animation on the compositor shall pause while hidden, resume when shown, replay on a flag change and on its `ReplayOn` property, and revert on detach, a new value and `null`, as -003, -007, -008, -032 to -035, -037 and -046 require." (The existing tests, parameterized over the thread.)
  - "Under `PreferCompositor`, one-shot triggers on the compositor shall revert when they complete and restart on a new tap, change or raise." (The same, for -011, -012, -017, -018, -041.)
  - "With `Compositor`, a builder the compositor cannot carry shall throw `NotSupportedException` when the trigger plays."
  - "In a Debug build, a trigger animation that `PreferCompositor` runs on the UI thread shall log one `Animations` warning per builder and reason, naming the origin, the element type and the reason."
- Decision "The thread is an argument on bridge entry points" rewritten to point at the new BRIDGE-THREAD wording. Non-goal "A thread choice for trigger animations" struck.

**BRIDGE-PRESENCE** (`presence.md`)
- Decision "Lifecycle animations run on the UI thread" replaced: arrivals take `PrestoAvalonia.Thread`, exits stay on the UI thread (with the reason: `Sync` and the cancel path ride the exit's `OnUpdate` and `OnPause`). Non-goal "A thread choice for lifecycle animations" narrowed to exits.
- Added:
  - "An arrival shall play on the thread `PrestoAvalonia.Thread` resolves to on the element, with its batch index and targets, so a stagger resolves as on the UI thread."
  - "A compositor arrival shall be reverted on departure, by `Presto.Remove` and by a replay, as a UI-thread one is."
  - "When a UI-thread exit or replay takes over an element whose compositor arrival is running, the element shall first take the arrival's mirror values."
  - "A text reveal arrival shall play on the UI thread."
  - The Debug fallback note, origin `Presence`.

**BRIDGE-PRESENCE-EXIT** (`presence-exit.md`): an edge case recording that a ghost of an element mid compositor arrival draws it at the arrival's mirror values. If that cannot be done in this change, record that it draws the element at rest and leave a backlog line.

## Tasks

1. **Spec drafts.** The wording above, in the three specs, before code.
2. **`PrestoAvalonia.Thread` and the triggers.** The property, inheritance, play-time read, `Trigger.Play` through `PrestoAvalonia.Animate`, and `FollowVisibility`/`Stop` handling a `ThreadedAnimation`. Tests: `AnimateAttachedTests` for -003, -007, -008, -011, -012, -032 to -035, -037, -046 parameterized over `UIThread`/`PreferCompositor`, each asserting the thread it got; inheritance from an ancestor; a change taking effect at the next play; `Compositor` throwing at play; a text reveal staying on the UI thread.
3. **Fallback note.** The Debug-build `Animations` warning, once per builder and reason. Tests: one warning for many elements sharing a builder; none in `UIThread` mode; none when the compositor is used.
4. **Presence arrivals.** An internal `CompositorAnimation` constructor taking the batch index and targets; `Arrive` choosing the thread and dropping `HostLifetime` on the compositor path; the handover seeding from the arrival's mirror before a UI-thread exit or replay. Tests: a staggered list's compositor arrivals land with the same delays as UI-thread ones; departure, `Presto.Remove` and replay revert a compositor arrival; an exit interrupting a compositor arrival starts from the mirror's values with no jump; a text reveal arrival stays on the UI thread; the ghost edge case.
5. **Compiler sampling.** Read only sampled tracks at the intermediate points. Tests: `CompositorCompileTests` unchanged; an allocation budget for a compile mixing one exact and one sampled track; a before and after measurement on a DealIn-like card (exact `Y`, sampled `Rotate` with an overshooting ease) recorded in the spec's Allocation section.
6. **Warm-up.** The API settled by the open question, with a test that it draws nothing and that a first compile after it is cheaper than a cold one (a coarse ratio, not a time).
7. **Gallery.** On the Compositor page, a XAML lane (`OnAttached` with `PrestoAvalonia.Thread` under the three modes) beside the code lanes, and a Presence list arriving on the render thread under Freeze UI thread. Visual check on the Desktop sample: the render-thread lane and list keep moving while the UI thread is frozen.
8. **Gallery-wide trial.** Run the gallery with `PrestoAvalonia.Thread="PreferCompositor"` on its main window. Run `PrestoGallery.Tests` and step through the pages, recording what breaks or looks different (reads that no longer match the screen, compounding transforms, fallback notes). The record goes in BRIDGE-THREAD's Decisions as evidence for or against flipping the default. The setter is not left on.
9. **Tempo.** Replace `ShellView`'s `AnimateOnCompositor` drift and its hand-written load and unload with `Animate.OnAttached` and `PrestoAvalonia.Thread` in `ShellView.axaml`. The `SoftwareRendering` launch option needs a XAML-side answer (a binding to `Thread`, or leaving the drift off). Tempo tests and a visual check.
10. **AOT and docs.** `PublicAPI.Unshipped.txt`; an AOT probe case playing an `OnAttached` trigger on the compositor; a GUIDE section on choosing the thread from XAML; `llms.txt`. Close: add backlog lines for compositor exits and a batch-wide track cache.

## Open questions

- **Warm-up shape.** It needs a compositor: `PrestoAvalonia.WarmUpCompositor(TopLevel)`, a `Visual` overload, or an opt-in on `UsePresto` that warms up when the first top level opens?
- **Mirror seek.** Can the mirror's seek skip rendering exact tweens at the intermediate points (a core change to how `Seek` renders), or is reading only the sampled tracks enough of the 0.5 ms?
