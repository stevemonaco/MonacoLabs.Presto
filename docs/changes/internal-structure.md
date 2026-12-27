# Internal structure of the bridge

## Why

A code quality review of the bridge found cleanup, press tracking and shared helpers written again in each feature, and a few files that hold too much. Checked against the code:

- **Cleanup that runs only on completion.** Text recipes, `MorphIcon`, `ThemeReveal` and `Pane` tied their cleanup to `OnComplete`, so a cancel, a revert or a muted `Complete` skipped it. The other proposals fix the first three, each with a run-once release of its own. `Pane` is still broken: after a canceled `Pane.Expand`, the splitter moves nothing and the column's `MinWidth` stays 0 (reproduced, in the backlog).
- **An end hook that forgets.** `Timer.WhenEnded` and `CompositorAnimation.WhenEnded` hold one callback, and a second call replaces the first without a word. No two callers clash today, but every cleanup now depends on it.
- **"Until this press ends", written by hand.** `Pager` and `ScrollContainer` each watch the window for the release, and both missed the ways a press ends without one.
- **Helpers in the wrong class.** `SubmitButton` and `SwipeTracker` add children through `Selection`; `Draggable`, `MorphSurface` and the text recipes take snapshots through `Presence`. Two places run `Popover`'s static constructor by reflection so that it records popups.
- **Files that are hard to find your way in.** `Presence.cs` has 2,222 lines, `Draggable.cs` 1,545 and `PrestoAvalonia.cs` 1,213.

This runs after the nine fix and polish proposals, which decide how each of these should behave.

## What

1. Every cleanup that must run however an animation ends goes through one helper. `Pane` uses it too, so a column is handed back after a cancel, a revert or a muted `Complete`.
2. In Debug, replacing a pending end callback with a different one fails an assertion.
3. `Pager` and `ScrollContainer` share one class that says when a press has ended.
4. Hosting a child in another control, taking a snapshot and finding an item's container each have a class of their own. `Popover` is installed by a call, as `HiddenSignal` is.
5. `Draggable` keeps one phase in place of three flags and a null check.
6. The three large files are split by subject.

**What does not change**
- The public API, and all behavior except `Pane`'s.
- **Attach and detach code.** Some eight trackers repeat the same few lines (subscribe, and attach at once when already in the tree). None of the confirmed bugs came from those lines, and what to do on a detach differs in each.
- **Features that really act on one control.** `ContentSizeTransition.ResizingBeside`, `ConnectorEnd.IsCarriedBy`, `StateLoan` and `ThreadChoice` stay direct calls. An interface would rename the dependency and hide who depends on whom. `LayoutTransition.MeasureDrawn` stays as well, since it reads the live transition.
- **Static registries.** Most are weak tables keyed by a control or a `TopLevel` already. The one with a confirmed cross-window bug, `Connected`'s, is already fixed (BRIDGE-CONNECTED, one flight per key and window). The arena is keyed by pointer because one mouse serves every window.
- **The branches on `Animation` or `CompositorAnimation`** in `StateDriver` and `PrestoPageTransition`. They do different things on purpose: a replaced page run cancels on the UI thread and pauses on the compositor, to keep the values the next one starts from.
- `MotionTracker.cs` and `CompositorAnimation.cs`, which are long but about one thing.

## Decisions

**One release helper, over the hook that exists.**
- `ReleaseWhenEnded(this Timer, Action<bool> release)`, internal to the bridge, runs `release` once, from `WhenEnded` or `OnComplete`, whichever comes first, and tells it whether the timer was reverted.
- Reason: this is what the text recipes do after `text-and-glyph-fixes.md`, and `OnComplete` is still needed for a recipe synced into another timeline.
- Rejected: a disposable bag that each control fills. The bugs were a missed way of ending, not a forgotten subscription.

**The end hook keeps one callback and asserts.**
- Setting a different callback while one is pending is a `[Conditional("DEBUG")]` assertion. Setting the same one again is allowed, as `PopoverRun` does when a close turns back.
- `CompositorAnimation`'s mirror makes a new callback each time it moves to the UI thread; it keeps one instead.
- Reason: nothing needs two, and the danger is losing one unnoticed. The suites run in Debug, so they check every path they cover.
- Rejected: a list of callbacks. A mirror that moves back and forth would pile them up, and each animation would carry the list.

**A `Pane` that is cut short stays where it is.**
- Canceled, the column gets its current width as a local value. `MinWidth` and the content's margin return to normal if the column is at least that wide; otherwise `MinWidth` stays 0 until the next completed expand.
- Reverted, the width, `MinWidth`, margin and `IsCollapsed` are as before the call. A muted `Complete` ends as a completed run does.
- A run that a later `Pane` call has replaced releases nothing, since the column belongs to the later one.
- Reason: a cancel elsewhere leaves the value where it stands, and restoring `MinWidth` at once would make a half-open column jump.
- Rejected: finishing the move on cancel, which `Complete` is for.

**A press watch reports how the press ended.**
- `PressWatch` listens for the release at the top level (tunnel, handled events too) and for `PointerCaptureLost` on its owner by the direct route, stops on either, and says which it was.
- Reason: `ScrollContainer`'s bug was a direct event subscribed to by the wrong route. That detail should be written once. `Pager` ends its hold on both; `ScrollContainer` goes on holding when the capture went to a scroll gesture.
- Rejected: using it in `Transformable`, `Draggable` and the arena. They hold the capture themselves or decide who gets it, so losing it means something else there.

**The moved helpers.**
- `ChildHost`: the two `[UnsafeAccessor]`s for a control's child collections, with `Add`, `Insert` and `Remove` that keep the visual and logical lists in step and add a child once. Used by `Selection`, `SubmitButton` and `SwipeTracker`.
- `Snapshots`: `Presence.Snapshot` and `ImageOf`.
- `ItemContainers`: `Presence.OwnerOfItem`, `ItemContainerOf` and `ContainerLeftWith`.
- `Popover.Install()` replaces both `RunClassConstructor` calls and registers its handlers once.
- Reason: none of these is about the class it sits in. `SubmitButton`'s duplicate logical child is a mistake `SwipeTracker` already guards against.

**`Draggable` has a phase.**
- `DragPhase { Idle, Pending, Grabbed, Dragging, Released }` replaces `_grabbed`, `_dragged` and `_released`; the pending pointer stays as data of `Pending`.
- Reason: these exclude each other, and `Reset`, `Disable`, `Grab` and `Release` each clear them by hand today.
- The other flags (`_enabled`, `_manual`, `_updated`, `_hovering`, `_shared`, `_scrollLocked`, `_cursorTaken`, `_reverted`) can each hold in several phases and stay.
- Rejected: enums in `Sheet`, `Pager`, `PullToRefresh`, `Ripple`, `ProgressRing` and `Transformable`, which have one to five flags, mostly independent.

**Partial classes for the splits, except for the carried copy.**
- Named as `RecipesGlyphs.cs` is, in the same folder. Code moves without being changed, in commits of its own.
- `Draggable`'s carried copy becomes the class `CarriedCopy`, since it has its own fields and its own end.
- Reason: the parts of `Presence` and `Draggable` share most of their state, so classes would pass it back and forth.

## Spec changes

**BRIDGE-ACCORDION** (`accordion-and-pane.md`)
- 023, reword the end: "…when an expand completes, with its callbacks muted or not, it shall restore the remembered `MinWidth`; a completed collapse leaves it at 0."
- 025, add: "A muted completion shall do the same."
- Add: "When a `Pane` animation is canceled, the column's `Width` shall be set to its current width as a local pixel value and the animation shall no longer hold it; `MinWidth` and the content's margin shall be restored if that width is at least the remembered `MinWidth`."
- Add: "When a `Pane` animation is reverted, the column's `Width` and `MinWidth`, the content's margin and `IsCollapsed` shall be as before the call."
- Add: "When a `Pane` call replaces one still running on the column, the replaced one shall change nothing more."
- Invariant on `MinWidth`: add "or after a run canceled below it".
- Decision on `Pane`: add the cut-short rule.

**All bridge specs**: `sources` lists gain the new files. No other requirement changes.

## Tasks

Task 2 shares no file with tasks 1 and 3. Task 3 follows task 1, as both edit `RecipesGlyphs.cs`. Tasks 4 and 5 come after all three, in that order.

1. **Release helper and `Pane`** (new `ReleaseWhenEnded` in the bridge; `Pane.cs`, `Recipes.cs`, `RecipesGlyphs.cs`, `Shapes/IconMorph.cs`, `Prebuilt/Reveals.cs`; core `Timer.cs`; `Compositor/CompositorAnimation.cs`; `accordion-and-pane.md`).
   - `CollapsiblePaneTests.ACanceledRunHandsTheColumnToTheSplitter`: collapse and expand, above and below the minimum width.
   - `CollapsiblePaneTests.ARevertedRunRestoresTheColumn`
   - `CollapsiblePaneTests.AMutedCompleteStillHandsTheColumnBack`
   - `CollapsiblePaneTests.ARunReplacedByAnotherLeavesTheColumnToIt`
   - `CallbacksTests.ReplacingAPendingEndCallbackAsserts`, and that setting the same one again does not.
   - The recipe, morph and reveal tests of the earlier proposals stay green.
2. **Press watch** (new `Gestures/PressWatch.cs`; `MonacoLabs.Presto.Avalonia.Controls/Controls/Pager.cs`, `Events/ScrollContainer.cs`).
   - `PressWatchTests.EndsOnceOnAReleaseOrALostCapture`: released over the owner, outside it and handled; capture lost to nothing and to another element; and no handler left on the top level afterwards.
   - The pager and snap tests of the earlier proposals stay green.
3. **Moved helpers** (new `ChildHost.cs`, `Snapshots.cs`, `ItemContainers.cs`; their callers; `Popover.Install`).
   - `ChildHostTests.AddingTwiceKeepsOneEntryInEachList`
   - Done when a search for `Selection.LogicalChildren`, `Presence.Snapshot` and `RunClassConstructor` finds nothing in the bridge.
4. **`Draggable`'s phase** (`Draggables/Draggable.cs`). The draggable, reorder, swipe and pager tests stay green, with no test changed.
5. **File splits**, one commit per file, moves only:
   - `Presence.cs` keeps the attached properties and their handlers. `PresenceArrivals.cs` gets classification and batches, `PresenceTracker.cs` and `PresenceTrackerExit.cs` the tracker, and `PresenceGhosts.cs` the ghosts.
   - `Draggable.cs` keeps the public members. `DraggableInput.cs` gets presses, moves and the cursor, `DraggableThrow.cs` releases, snapping and returns, `DraggableZones.cs` drop zones and auto-scroll, and `CarriedCopy.cs` the copy.
   - `PrestoAvalonia.cs` keeps initialization and property access. `PrestoAvaloniaAnimate.cs`, `PrestoAvaloniaLayout.cs`, `PrestoAvaloniaShapes.cs` (with text), `PrestoAvaloniaScroll.cs`, `PrestoAvaloniaValues.cs` and `PrestoAvaloniaMotion.cs` (reduced motion) get the rest.
   - The specs' `sources` lists follow, and `BridgeAllocationTests` stay green.
6. **CHANGELOG**: the `Pane` fix. Remove its line from the backlog.
7. **Look at it on Desktop**: a draggable with a carried copy and drop zones, and a pane collapsed and expanded in quick succession.

## Open questions

None.
