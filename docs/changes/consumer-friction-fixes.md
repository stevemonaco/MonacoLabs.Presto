# Consumer friction fixes

## Why

Building Tempo and the Inbox page as an outside consumer would turned up seven places where Presto made the app work around it, or did something the app did not ask for. Each is a backlog line under "Tempo findings", "Inbox findings" or "Sample gallery":
- **[BRIDGE-MODAL]** A `Modal` opens with focus on its panel, and the content cannot name the element to focus. The Inbox reply needs a Tab or a click before the user can type.
- **[BRIDGE-SWIPE]** With `Dismiss` on and a command that cannot execute, a full swipe still slides the row out and hides it, while nothing runs. The gate that per-side commands added argued against exactly that.
- **[BRIDGE-PRESENCE-EXIT]** An exit batch orders its ghosts by their top-left corners (040). Tempo's Stats bars share a baseline but differ in height, so they collapse tallest first instead of left to right.
- **[BRIDGE-ATTACH]** `Animate.Watch` treats a binding's first value as seen (015). A session past a task's estimate adds a dot that is already filled, so Tempo's `DotPop` never plays for it.
- **[BRIDGE-PRESENCE]** A `Presence.Enter` that a `ContainerQuery` style sets on a new element plays nothing, while a `Presence.Exit` set the same way plays.
- **[SAMPLE]** On Kinetic poem, under reduced motion with the transport bar's Duration slider at 2x, earlier phrases stay on screen over later ones.
- **[SAMPLE]** Two `InboxPageTests` fail on every run in one git worktree, yet pass alone and in other copies of the same commit.

Most of these are 0.7.0 polish: none needs a new type, and two of the five library fixes are opt-in properties.

## What

**Modal: the content names its first focus.**
- **The flag.** `Modal.IsInitialFocus` (new attached `bool`) marks an element inside the content.
- **Opening.** On opening, focus goes to the first marked element, in tree order, that can take focus: focusable, enabled and effectively visible. With none, focus goes to the content's panel, as today.
- **Popups taking focus.** When a popup the modal closed takes focus away (BRIDGE-MODAL-046), focus goes back to the element that last had it inside the modal, or else to the same initial focus.
- **What does not change.** Tab cycling, focus returning to the opener and the panel as a tab stop.
- **Inbox.** The reply's `TextBox` sets the flag, so typing starts at once.

**Swipe: `Dismiss` no longer outruns its command.**
- **When a side commits.** A side commits when its command can execute. Otherwise it commits only when `Dismiss` is set and the side has no command at all (neither its own nor `Command`).
- **A command that cannot execute.** A full swipe on its side now settles as a release short of committing, with or without `Dismiss`, and its drag stops at the actions' width.
- **Dismiss alone still hides.** An element with `Dismiss` and no command, such as a tip swiped away, still slides out and hides.
- **Who is affected.** Toast's swipe command can always execute, and the Gestures, Inbox and Tempo rows behave as before whenever their commands can.

**Exit batches order their ghosts by line.**
- **Lines.** Two ghosts share a line when the vertical center of either lies between the other's top and bottom edges. Each line is measured against its topmost ghost.
- **The order.** Lines run top to bottom, and each runs in the attachment point's `FlowDirection`. Ties keep departure order.
- **Where it changes.** A list, a uniform grid or a wrap of equal heights orders as before. Bars on a baseline, and top-aligned cards of different heights, now leave left to right.
- **Tempo.** The Stats bars collapse in day order with no change to `BarCollapse`.

**`Animate.Watch` can play for an entering element's first value.**
- **The baseline.** `Animate.WatchFrom` (new attached `object?`) is the value an entering element is taken to have changed from.
- **When it plays.** At an element's first attach, if Presence would classify the arrival as an `Enter` (BRIDGE-PRESENCE-006, -010), `OnChanged` plays once if the element's `Watch` value then differs from `WatchFrom`.
- **When it does not.** A view's initial load, a list realizing rows as it scrolls, a move and any later attach still treat the first value as seen (015).
- **Matching text.** A string `WatchFrom` matches a non-string value whose invariant-culture text equals it, ignoring case, so `WatchFrom="False"` matches a `bool`.
- **Unchanged.** Unset, nothing changes. `DoOnChanged` already runs on the first value and is unaffected.
- **Tempo.** The session dot sets `WatchFrom="False"`, so a dot added already filled pops, and the dots shown with the list do not.

**A Presence builder set before `Loaded` plays as if set at the attach.**
- **The new case.** When `Initial`, `Enter` or `Arrive` is set on a control that is attached but not yet loaded, and no arrival has played since that attach, Presence classifies and plays the arrival then, as it would have at the attach.
- **Batch and start values.** The arrival joins its layout pass's batch while that batch is open, and writes its start values before the next frame.
- **Where -003 still holds.** A builder set on a loaded control still plays nothing until the next arrival (BRIDGE-PRESENCE-003, now scoped to loaded controls).
- **The fix.** This makes a `ContainerQuery`'s `Enter` play, as its `Exit` already does.

**Kinetic poem keeps time at any duration.** Every phrase is gone by the next one's beat, under reduced motion and at any Duration setting. The fix lands where the cause is (Task 6): in core if `Timeline.Stretch` mis-scales a child, in the sample otherwise.

**InboxPageTests pass in any order.** The leak that makes them order-dependent is found and fixed, in the library if it is the library's (Task 7).

**What does not change:**
- `OnChanged`'s default skip of the first value, which pulsing counters rely on (BRIDGE-ATTACH Decisions).
- The swipe's commit point, axis lock, reveal and context request.
- Exit batching, timing and the stagger's positions (BRIDGE-PRESENCE-EXIT-055). Only the index order changes.
- The arrival classification rule itself (BRIDGE-PRESENCE-006–013).

## Decisions

**The content marks its initial focus with an attached flag.**
- Reason: the element belongs to the app's content, often behind a `UserControl` boundary that an element binding cannot cross, the reason `Modal.IsOrigin` is a flag too (BRIDGE-MODAL Decisions). A flag also reads in place in XAML.
- It is opt-in: a modal without one focuses its panel as before.
- Rejected:
  - An `InitialFocus` element property on `Modal`.
  - Focusing the first focusable element by default. That changes every modal, and can put focus on a destructive button.

**A marked element that cannot take focus is skipped.**
- Reason: a hidden or disabled field (a "Send" kept disabled until there is text) is a state, not an error.
- Rejected: throwing, or leaving focus nowhere.

**`Dismiss` commits only with a command that can execute, or with no command at all.**
- Reason: the gate's own reason is that a side that does nothing should stop at its actions instead of running the full width to a commit that runs nothing. A dismiss that hides the row while its item stays in the view model also leaves the view and the model disagreeing. So the current rule is a bug against its decision, not a default to keep.
- A side with no command keeps committing, since then hiding is the whole effect (BRIDGE-SWIPE-001, "Dismiss alone").
- Rejected:
  - An opt-in `Swipe.DismissRequiresCommand`, which leaves the broken case as the default.
  - Requiring a command for every dismiss, which breaks hide-only dismissal.

**Ghosts are ordered by line, not by top-left corner.**
- Reason: the decision that orders a batch by position does so because "where a ghost stands is what the reader sees". A reader sees bars on one baseline as one line, read left to right. Ordering by top edges made height decide the order, which no layout means.
- The center rule is symmetric, so bars on a baseline (a zero-height bar included) and top-aligned cards both form one line, while rows that touch do not.
- Measuring against each line's topmost ghost keeps a masonry layout from chaining into one line.
- Rejected:
  - Ordering by bottom edges, which reverses top-aligned cards of different heights.
  - An opt-in sort key (`Presence.ExitOrder`), which BRIDGE-PRESENCE-EXIT already rejects for ordering between batches. Here it would be a setting nobody knows to reach for, to fix a default that contradicts its own reason.
  - The items' former indices, which a `Reset` does not report.

**An entering element plays its first value through a baseline, `WatchFrom`.**
- Reason: "first value" mixes two cases, a value the view loaded with and a value an element arrived with into a live view. Only Presence's classification tells them apart, and only the app knows what an arriving value changed from. A dot added unfilled should not pop.
- Unset is off, while an explicit `{x:Null}` is a baseline of null.
- Rejected:
  - A `bool` that plays every entering element's first value, which pops a dot added empty.
  - Comparing with the type's default value, which is magic for `object`-typed values.
  - Changing 015, which counters rely on (BRIDGE-ATTACH Decisions).

**A string baseline matches by invariant text.**
- Reason: XAML gives an `object` property a string, and `WatchFrom="False"` is what anyone writes.
- Rejected: requiring `{x:False}` or `{x:Static}`, which reads as a trap. Matching through a type converter needs reflection.

**`WatchFrom` takes Presence's classification, not a rule of its own.**
- Animate calls Presence's internal classifier and has the list watched (`ItemChanges.For`) as Presence does.
- Reason: one rule for "arrived on its own" across the bridge (BRIDGE-PRESENCE Purpose). Without the list watch, a virtualized list's realizations would count as entering.

**A builder set before `Loaded` counts as set at the attach.**
- Reason: a style setter can land after the attach and still before the first frame, as a `ContainerQuery` does when its query first matches. Exit is read at the departure, so the same style made Exit play and Enter not. `Loaded` comes after the first render, so before it the arrival can still start unseen.
- Rejected:
  - Recording a classification on every attached control, which would add a tracker to every control in an app.
  - Classifying at `Loaded`, which shows one frame at rest (BRIDGE-PRESENCE Decisions, "Classification happens at attach").
  - Recording the limit, as `ContainerQuery` is Avalonia's own adaptive-layout tool and the Inbox and Tempo already use it.

**The order-dependent tests are reproduced at the path that fails, not by guessing the order.**
- Reason: xunit v3 orders tests by unique ID, and the ID hashes the assembly's path. So a worktree's path is a likely source of an order of its own, which explains failing on every run there and nowhere else.
- Rejected: marking the two tests as flaky, or isolating them in a collection of their own, which hides a leak the next consumer meets in a long-lived app.

## Spec changes

**BRIDGE-SWIPE:**
- **Changed:**
  - **024** — When a drag is released with `|x|` past half the element's width on a side that commits (its command can execute, or `Dismiss` is set and the side has no command, neither its own nor `Command`), the swipe shall commit by position alone, regardless of velocity.
  - **046** — When the command a side would run has `CanExecute` false at a release past half the width, the release shall settle as one short of committing, whether or not `Dismiss` is set.
- **Edge cases:**
  - "With `Dismiss` set, a side whose command cannot execute still slides the element out and hides it, running nothing" becomes: "With `Dismiss` set and no command on a side, a full swipe on it slides the element out and hides it, running nothing."
  - The "A side commits only with…" line follows 024.
- **Decisions:** "A side commits only when its command can execute or `Dismiss` is set" takes the wording and reason above.

**BRIDGE-MODAL:**
- **Changed:**
  - **011** — When it opens, the modal shall record the top level's focused element and move focus to the content's initial focus: the first element in the content, in visual tree order, with `Modal.IsInitialFocus` true that is focusable, enabled and effectively visible, or else the content's panel.
  - **046** — When a popup it closed moves focus out of the modal as it closes, at once or after its `Close`, the modal shall give focus back to the element inside it that last had it, or else to the content's initial focus (BRIDGE-MODAL-011).
- **Added:**
  - When `Modal.IsInitialFocus` is not set, it shall be false.
  - An element marked with `Modal.IsInitialFocus` outside an open modal's content shall be left alone.
- **Decisions:** both above.

**BRIDGE-PRESENCE-EXIT:**
- **Changed:**
  - **040** — Each member's exit shall resolve function values and `Presto.Stagger` with its index in the batch and with the batch's ghosts as its targets. The batch is ordered by ghost position, line by line:
    - Two ghosts share a line when the vertical center of either lies between the other's top and bottom edges, each line measured against its topmost ghost.
    - Lines run top to bottom, each in the attachment point's `FlowDirection`.
    - Ties keep departure order.
- **Decisions:** "Members are ordered by their ghosts' positions, not by departure order" gains the line rule and the reason above.

**BRIDGE-ATTACH:**
- **Changed:**
  - **015** — When `OnChanged` is set before `Watch` has a value, `Animate` shall treat the first `Watch` value (such as a binding's initial value) as seen and play nothing for it, unless `WatchFrom` makes it play (below).
  - **031** — gains `WatchFrom` in its list, unset by default.
- **Added:**
  - **Entering with `WatchFrom`.** When `WatchFrom` is set and `OnChanged` is set, and the visual's first attach classifies as an `Enter` (BRIDGE-PRESENCE-006, -010), `Animate` shall play `OnChanged` once if the `Watch` value at that attach, or its first value later in the same layout pass, differs from `WatchFrom`. It shall play as for a change (-017, -018).
  - **Other attaches.** An attach that classifies as `Initial`, a realization or a move, and every attach after the first, shall leave the first value seen as -015 says, whatever `WatchFrom` is.
  - **Matching.** `WatchFrom` and the `Watch` value shall match when they are equal. A string `WatchFrom` shall also match a non-string value whose invariant-culture text equals it, ignoring case.
  - **Null and unset.** An explicit null `WatchFrom` shall be a baseline of null. Cleared, it shall make nothing play.
- **Decisions:** the three `WatchFrom` decisions above.

**BRIDGE-PRESENCE:**
- **Changed:**
  - **003** — Setting a builder on a control that is attached and loaded (`Control.IsLoaded`), with no arrival running, shall play nothing until the control's next arrival or show.
  - **005** — `Presence` shall classify an arrival once: when the control attaches, or, for an arrival builder first set between the attach and `Loaded`, when that builder is set; never at `Loaded`.
- **Added:**
  - When `Initial`, `Enter` or `Arrive` is set on a control that is attached and not yet loaded, and no arrival has played since that attach, `Presence` shall play the arrival its classification calls for (BRIDGE-PRESENCE-014), as if the builder had been set at the attach. It shall join the batch of its layout pass while that batch is open (-020) and write its start values before the next frame (-015).
- **Edge cases:** a builder whose setter lands after the first render but before `Loaded` draws the element at rest for that frame.
- **Decisions:** "A builder set before `Loaded` counts as set at the attach."

**CORE-TIMELINE, only if Task 6 finds the cause in core.** -035 gains a requirement naming the child it now stretches, for example: "`Stretch` shall scale the offset of every child, a child of `Constants.MinValue` duration included, by the same factor, even when the child's stretched duration rounds to its current one." CORE-TIMER-055 is reworded to match.

**BRIDGE-GESTURES, only if Task 7 finds an arena leak.** Added: "When the top level of an open arena closes, or its pressed element leaves the visual tree before the press ends, the arena shall close and tell each member `Lost`."

## Tasks

1. **Swipe gate.**
   - Change `SwipeTracker.Commits` to the new rule, and update the spec.
   - Tests in `SwipeTests`:
     - Extend `ASideWhoseCommandCannotExecuteSpringsBackInsteadOfCommitting` with `Dismiss` on: the row springs back, stays visible and its range stops at the actions' width.
     - Add `ADismissWithNoCommandStillSlidesTheRowOutAndHidesIt` (new).
     - `ToastHostTests` stays green unchanged.
2. **Modal initial focus.**
   - Add `Modal.IsInitialFocus`, and use it at the opening and in `KeepFocus`.
   - Tests in `ModalTests`:
     - `TheMarkedElementTakesFocusAsItOpensAndTheOpenerGetsItBack` (new).
     - `AMarkedElementThatCannotTakeFocusLeavesFocusOnThePanel` (new).
     - Extend `APopupThatTakesFocusBackAsItClosesLeavesItWhereItWasInside` with a marked element and no last-focused element.
     - `FocusMovesIntoItAndReturnsToTheOpener` stays green unchanged.
   - Inbox: set `presto:Modal.IsInitialFocus="True"` on the reply's `TextBox`. Test: `InboxPageTests.TheReplyOpensWithItsTextBoxFocused` (new), where text input after the open lands in `Draft`.
3. **Exit order by line.**
   - Replace `ExitGhost.InPosition` with a sort by top, a sweep into lines, then a sort by `FlowDirection` within each line. A comparison alone cannot express it, since "same line" is not transitive. It is off the tick path, once per batch.
   - Tests in `PresenceExitBatchTests`:
     - `BarsOfDifferentHeightsOnOneBaselineLeaveLeftToRight` (new), with a zero-height bar.
     - `TopAlignedCardsOfDifferentHeightsLeaveLeftToRight` (new).
     - `ARightToLeftLineLeavesRightToLeft` (new).
     - `ClearingAListBottomUpStaggersTheGhostsTopRowFirst` and `AGridStaggerOverAClearedUniformGridDelaysByCellDistance` stay green unchanged.
   - Tempo:
     - Reword `BarCollapse`'s summary to "in day order".
     - Test: `StatsViewTests.ReplacedBarsCollapseInDayOrder` (new), where the ghosts' delays rise left to right.
4. **`Animate.WatchFrom`.**
   - Add the property. At the first attach, read the classification through `Presence.ClassifyArrival`, after `ItemChanges.For` on the owning list, as `Presence.Tracker.HandleAttached` does.
   - Tests in `AnimateAttachedTests`:
     - `WatchFromPlaysAnEnteringRowsFirstValueWhenItDiffers` (new).
     - `WatchFromLeavesTheFirstValueOfTheInitialLoadAndOfARealizedRowSeen` (new).
     - `AStringWatchFromMatchesABoolByItsText` (new).
     - `OnChangedSkipsTheInitialBindingAndPlaysOnEachLaterChange` stays green unchanged.
   - Tempo:
     - Set `presto:Animate.WatchFrom="False"` on the session dot in `Styles/Tempo.axaml`.
     - Tests: `TasksViewTests.ASessionPastTheEstimateAddsADotThatPops` (new), and `TasksViewTests.TheDotsShownWithTheListDoNotPop` (new).
5. **Presence builders set before `Loaded`.**
   - First, pin down when a `ContainerQuery`'s setters land on a new element, relative to its attach, first measure and first render, in a headless test. Record that in the edge case.
   - Then, in `Presence.HandleChanged` for the arrival builders (tracker creation included), classify and play when the control is attached, not loaded and has played no arrival since the attach.
   - Tests in `PresenceLifecycleTests`:
     - `AnEnterAContainerQuerySetsOnANewRowPlaysAsItArrives` (new), including that no frame draws the row at rest when the setter lands in layout.
     - `ABuilderSetBeforeLoadedJoinsItsPassesBatch` (new).
     - `ABuilderSetOnAnAttachedElementPlaysNothingUntilItsNextArrival` stays green, set after `Loaded`.
     - `PresenceArrivalBatchTests` stays green unchanged.
6. **Kinetic poem at any duration.**
   - **Reproduce first.** Add `KineticPoemPageTests.UnderReducedMotionEveryPhraseIsGoneByTheNextOnesBeatAtAnyDuration` (new). Under `ReducedMotion.On()`, drive the transport bar's Duration slider from 1 to 2 in the slider's own small steps, as a drag does, then to 0.5. At each label's beat, assert that only that phrase shows, as `EachSeekButtonShowsItsPhraseAndHidesTheOthers` does.
   - **The first lead.** `Timer.Stretch` returns early when the stretched duration normalizes to the current one. A child of `Constants.MinValue` duration therefore keeps its offset whenever a small slider step's factor rounds its duration back to 1e-11. Under reduced motion more children are such setters: the emptied reduced forms of the X stretch and of `Wave`. The others go on stretching around them.
   - **The second lead.** The bar's `CurrentTime` rescale after a stretch may not re-render a child whose window the stretch moved past the playhead. That ties to the CORE-TIMELINE backlog item on undrawn from values.
   - **The fix.** It lands where the test points:
     - In core: CORE-TIMELINE-035 and CORE-TIMER-055 as drafted above, with `ControlsTests.StretchATimelineInSmallStepsScalesASetterChildsOffset` (new) beside `ControlsTests.StretchATimeline`.
     - Otherwise in `TransportBar` or the page.
7. **InboxPageTests order dependence.**
   - **Reproduce.** Run the gallery suite from a worktree under `.claude/worktrees/`, using `tests/PrestoGallery.Tests/bin/Debug/net11.0/PrestoGallery.Tests.exe --report-xunit`, until the two tests fail. Read the order from the report, then bisect the tests that ran before them with `--filter-method` sets at that same path.
   - **Hypothesis.** A predecessor leaves process-wide state that a Compact page's next armed press meets. Both failures are Compact pages whose press the gesture arena arbitrates: a touch on a `Draggable` avatar inside a `Swipe` row, and a click on a menu item over a picked row.
   - **The likeliest leak.** `GestureArena.s_open`, which closes only on a release, a capture loss or a win. A test that closes its window with a press still armed leaves the arena open: its root handlers, its watched element and any touch-hold timer stay alive. That timer then fires `Win` into the next test on the engine clock. `ACompactPageClosedMidFlightEndsAtRest` and the drag tests that end on Escape are the first suspects.
   - **Other candidates.** The static tables of `OpenPopups`, `DropZones` and `Presence`'s pending batches, and any `Presto.Defaults` or `Recipes.Tokens` value a page changes and leaves set.
   - **The fix.**
     - Library state: fix it in the library, with the BRIDGE-GESTURES requirement drafted above and a `GestureArenaTests` case where closing the window mid-press leaves no arena and fires no hold.
     - Test-only state: fix it in `SceneHarness.Close`, by releasing every pressed pointer before the window closes.
   - **Done when** both tests pass at the failing path and alone, and the backlog line goes.
8. **Docs.**
   - Update BRIDGE-SWIPE, BRIDGE-MODAL, BRIDGE-PRESENCE-EXIT, BRIDGE-ATTACH and BRIDGE-PRESENCE, plus CORE-TIMELINE and BRIDGE-GESTURES where Tasks 6 and 7 call for them.
   - Add `PublicAPI.Unshipped.txt` entries for `Modal.IsInitialFocusProperty`, `Modal.GetIsInitialFocus`/`SetIsInitialFocus`, `Animate.WatchFromProperty` and `Animate.GetWatchFrom`/`SetWatchFrom`.
   - GUIDE.md:
     - Modal: the initial focus.
     - `OnChanged`: the `WatchFrom` paragraph beside the counter example.
     - Swipe: the `Dismiss` rule.
     - Presence: builders from styles.
   - CHANGELOG: list the swipe gate, the exit order and late builders as behavior changes, plus the two new properties.
   - `llms.txt`: add lines for the two properties.
9. **Visual check, Desktop.**
   - Gallery Inbox: open a message, press Reply and type at once. Then swipe a row whose command cannot execute: the Snoozed folder's leading side, if its command is disabled there, or a temporary disabled command.
   - Tempo (`-- --skip-intro`): finish a session past a task's estimate and watch the new dot pop. On Stats, clear and restore the sample data and watch the bars collapse left to right.
   - Gallery Kinetic poem: `--page kinetic-poem --motion reduced`, with Duration dragged to 2x, plays every phrase in turn.
   - Gallery Adaptive sheet or Inbox: resize across a query's breakpoint and add a row whose `Enter` the query sets.

## Open questions

None.
