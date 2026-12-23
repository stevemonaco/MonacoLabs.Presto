# Bridge conveniences

## Why

Four backlog items each move a piece of sample code, or a missing convenience, into the bridge:
- **[BRIDGE-\*] `ThenOrCancel` for the bridge handles.** The core has `ThenOrCancel` (CORE-CALLBACKS-039 to 045). `ThreadedAnimation`, `CompositorAnimation`, `LayoutTransition`, `ContentSizeTransition` and `ParticleEffect` have only `Then`. Code awaiting one of them cannot tell an interruption from a completion. The first four hang on interruption, and `ParticleEffect.Then` completes either way.
- **[BRIDGE-SCROLL] A `Scroll.Progress` convenience.** The Scroll story's reading rail takes code-behind: `Follow.SetScaleX(RailFill, PrestoAvalonia.ScrollValue(Scroller, progress: true))`. A progress bar across the top of a long page is a common pattern, and it has no XAML spelling.
- **[BRIDGE-RECIPES] `Recipes.ArcFlight`.** The connected pages keep their photo flight in `Showcase/PhotoFlight.cs`: X and the scale ease out fast while Y eases in and out, so the path bends into an arc. Both pages print the file, and an app copies it.
- **[BRIDGE-HELPERS] `AfterFirstArrange`.** `ShowcasePage.AfterFirstArrange` runs code once a control has a real size. Eleven pages call it, among them ChatLog, GalleryFlip, Liquid, Kinetic poster, Particles and Warp studio, and an app that measures before it animates needs the same.

None of them changes timing or drawing. They target 0.7.0 beside the shader proposals.

## What

**`ThenOrCancel` on every bridge handle.**
- **The method.** `ThenOrCancel(CancellationToken cancellationToken = default)`, spelled as on `Timer`:
  - `ThreadedAnimation`, `CompositorAnimation`, `LayoutTransition` and `ContentSizeTransition` return `Task<TSelf>`.
  - `ParticleEffect` returns `Task`, as its `Then` does.
  - `ShaderAnimation` (`ShaderCanvas.Animate`, added by the shader work after this proposal was written) returns `Task`, as its `Then` does. What interrupts it is read from BRIDGE-SHADERS, as for the others; the BRIDGE-SHADERS spec takes its requirement and test.
- **When it completes.** The task completes when `Then` would. It is canceled when the handle is interrupted first, and a pause leaves it pending. The token cancels the wait, not the handle. As in the core, an interrupted wait stays canceled when the handle is revived, a later call gets a new task, and continuations never run inside a tick or a layout pass.
- **What interrupts each handle:**
  - `ThreadedAnimation`: whatever interrupts the live animation. It returns the core `Animation.ThenOrCancel`, or `CompositorAnimation.ThenOrCancel`, with the handle.
  - `CompositorAnimation`: `Cancel`, `Revert`, losing its last track (a takeover, `Presto.Remove`, or a UI-thread `Replace` after a move, BRIDGE-THREAD-083), and a scope discarding it before it completed.
  - `LayoutTransition`: `Cancel`, `Revert`, a new transition armed on the same control, a draggable's flight displacing it, and a later layout change that retargets the move in flight. A one-shot awaited before its first layout pass waits for that pass, as `Then` does, and a revert before the pass (`Confirm` answering false included) cancels the wait.
  - `ContentSizeTransition`: `Cancel`, `Revert`, and a new transition on the same host.
  - `ParticleEffect`: `Cancel`, `Revert`, a timeline undoing it, a later `Disintegrate` or `Assemble` on the same block, and its canvas detaching or taking another scene. `Complete()`, the last particle dying and its anchor ending the effect all complete the task, since each ends "as by `Complete`" (BRIDGE-PARTICLES).
- **What does not change.** Every `Then` and `GetAwaiter` keeps its behavior, `ParticleEffect.Then` included, which completes on cancel.

**`Scroll.ProgressFor`, a scroll progress bar in XAML.**
- **The property.** `Scroll.ProgressFor` is an attached `Control?` on any `Visual`. It names a `ScrollViewer`, or a control that templates one, as `CueFor` does: `<Border presto:Scroll.ProgressFor="{Binding #Page}" RenderTransformOrigin="0%,50%" />`.
- **What it writes.** It writes the scroller's progress, offset ÷ (extent − viewport) clamped to 0–1, and 0 when nothing scrolls (BRIDGE-FOLLOW-047). The axis is the scroller's: vertical, or horizontal when only that scrolls.
  - **On a `RangeBase`** (`ProgressBar`, `Slider`): its `Value`, as `Minimum` + progress × (`Maximum` − `Minimum`), with `SetCurrentValue`.
  - **On anything else:** its `ScaleX` render-transform shorthand, as the base layer `Follow.ScaleX` writes, so an animation of `ScaleX` overrides it while it holds it. The app sets `RenderTransformOrigin`, since a bar growing from its center is a design too.
- **When it writes.** Inside the scroller's offset, extent and viewport notifications, as edge cues are, so the bar never trails the content by a frame. It writes on the UI thread, opens no wake window and starts no timer.
- **Releasing.** Clearing or changing `ProgressFor`, or detaching the element, restores what it wrote over: the `Value` the bar had locally, else its style or default, or the user's `ScaleX`. It also releases the scroller's container.
- **What does not change.** `PrestoAvalonia.ScrollValue(scroller, progress: true)` stays the code spelling, for a readout or anything else a motion value feeds.

**`Recipes.ArcFlight`, the photo flight as a recipe.**
- **The recipe.** `Recipes.ArcFlight(double? duration = null, double? delay = null, EaseValue? ease = null, EaseValue? arc = null)` and `Layouts.ArcFlight` behind it, as `Reflow` is. It returns a layout motion that sets timing only:
  - `duration ?? Tokens.Long` and `delay`.
  - `ease ?? Tokens.Ease` for X and the size.
  - `arc ?? Eases.InOutCubic` as Y's own ease.
- **Where it is used.** Anywhere a layout motion goes: `Connected.Motion`, `PrestoAvalonia.AnimateSharedElement`, `Animate.Layout`, `AnimateLayout`. It passes the shared-element builder rules (timing, ease and per-axis eases only, BRIDGE-CONNECTED-005).
- **Reduced motion.** Duration and delay are 0, as `Reflow`'s are.
- **The XAML spelling.** `{presto:ArcFlight}` is a new `RecipeExtension` with no exit form. `{presto:ArcFlight 620}` sets the duration positionally, and `Arc="inOutCubic"` takes an ease string.
- **The sample.** `Showcase/PhotoFlight.cs` is deleted. The Connected XAML page sets `{presto:ArcFlight}` and the Connected nav page calls `Recipes.ArcFlight(HeroDuration * pace)`.

**`PrestoAvalonia.AfterArrange`, the lifted `AfterFirstArrange`.**
- **The method.** `PrestoAvalonia.AfterArrange(Control control, Action action)` returns an `IRevertible`. It runs `action` once, after the first layout pass following the call that leaves `control` with a nonzero width and height.
- **Getting a pass.** The call invalidates the control's arrange, so a pass comes even when nothing else is pending. A re-attached control keeps its old `Bounds`, so the size at the call proves nothing.
- **Scopes.** `action` runs inside the scope current at the call, so what it creates registers there. The wait itself registers with that scope, so a revert drops it unrun, and once it has run it counts as released, so a long-lived scope does not hold it.
- **Ending unrun.** The wait ends unrun when the control detaches from the visual tree before such a pass, or when the returned handle is reverted.
- **The sample.** `ShowcasePage.AfterFirstArrange` is deleted and every page calls `PrestoAvalonia.AfterArrange`. `ShowcasePage` already runs `OnAttached` inside its scope, so the pages keep their lifetime.

**What does not change:**
- Every existing member's behavior, `Connected.DefaultMotion` (500 ms, `OutQuint`) included.
- Trim and NativeAOT cleanliness. Nothing here reflects, binds by string path or generates code. The extension is compiled XAML, and the attached property is a typed `AttachedProperty<Control?>`.

## Decisions

**`ThenOrCancel` on a bridge handle follows `Then`'s scope exactly.**
- It completes on the same event `Then` resolves on, and is canceled on the events that leave `Then` pending, so the two never disagree about what "finished" means.
- For a layout or content size transition, the scope is the move in flight at the call, so a retarget cancels the wait.
- Reason: a retarget cancels that move's mirror, which is a replacement, as composition replacement is in CORE-CALLBACKS-040.
- Rejected: following retargets until the control settles, which makes the wait unbounded under continuous layout changes and disagrees with `Then`.

**`ParticleEffect.Then` keeps completing on cancel.**
- `ThenOrCancel` is the one that tells the two apart.
- Reason: `Then` shipped completing on cancel, and the "`Then()` completes normally when the anchor ends the effect" decision depends on it. Code after `await Recipes.Confetti(submit)` must not throw.
- Rejected: changing `Then` to hang on cancel like the core's, which breaks every `await` on an effect that a page leaving cancels.

**An anchor or `Complete()` ending a particle effect completes `ThenOrCancel`, and a canvas leaving cancels it.**
- Reason: BRIDGE-PARTICLES already names the first two "as by `Complete`" and the canvas "as by `Cancel`", so the wait follows the words the spec uses.
- Rejected: canceling on an anchor's detach, which turns a user navigating away into an exception at an `await` whose code was meant to run then.

**The bridge handles cancel on their cancel path, as the core does.**
- Each keeps one pending task completion source, created on the first call, canceled where the handle's own cancel runs (`CompositorAnimation.Cancel` and `Revert`, `ParticleEffect`'s finish) and completed where `Then` resolves. `ThreadedAnimation`, `LayoutTransition` and `ContentSizeTransition` delegate to the animation that times them.
- Reason: "The cancel hook sits on the cancel path" (CORE-CALLBACKS), so a handle with no pending wait pays one field check and a cancel allocates nothing.
- Rejected: building it on the internal `WhenEnded`, whose single slot page transitions already use.

**`Scroll.ProgressFor` pushes into an element, named like `CueFor`.**
- Reason: a progress bar is an element that reads a scroller, which is what `CueFor` already expresses. It needs no code-behind and no motion value, and it costs nothing on scrollers nobody watches.
- Rejected:
  - A read-only `Scroll.Progress` attached `double` on the scroller for bindings to read. It would be computed for every scroller or need a second opt-in, and a `Border`'s `ScaleX` is not a property a binding can reach.
  - A new `MotionValue`, which `ScrollValue(progress: true)` already is.
  - The backlog's name `Scroll.Progress`, which reads as the value rather than the element that shows it.

**A `RangeBase` gets its `Value`, and anything else gets its `ScaleX`.**
- Reason: `ProgressBar` is the control an app reaches for first and has its own track and theme, while a plain `Border` scaled along X is what the gallery and most designs draw.
- Rejected:
  - A `Width` write, which runs layout on every scroll.
  - Choosing `ScaleY` from the element's shape, which guesses. A vertical bar is a vertical `ProgressBar`.

**`ProgressFor` writes on the UI thread, in the scroller's notifications.**
- Reason: Avalonia scrolls on the UI thread. The offset is a UI-thread property and the content moves at the next layout, so a bar written in the same notification moves in the same frame. While the UI thread is blocked the content cannot scroll, so a render-thread bar would gain nothing.
- Rejected: a compositor-driven bar, such as an expression animation over the presenter's offset, which adds a second clock for no gain.

**`ProgressFor` follows the scroll position under reduced motion.**
- Reason: as for edge cues, it is a reading of where the content is that moves only as fast as the user scrolls (BRIDGE-SCROLL "Edge cues follow scroll position, not time").

**`ProgressFor` and `Follow.ScaleX` on one element throw.**
- Setting the second throws `InvalidOperationException` naming both.
- Reason: both write `ScaleX`'s base layer, so one would silently overwrite the other. This matches `Follow.X` on a `Parallax.Depth` element (BRIDGE-PARALLAX-022).

**`ArcFlight` reads the tokens, with Y's arc ease fixed.**
- Duration is `Tokens.Long` and the travel ease `Tokens.Ease`, read at the call as every recipe does. `arc` defaults to `InOutCubic`, whatever the tokens.
- Reason: a flight across a view is the "large or deliberate move" `Long` is for, and the arc comes from the contrast between an ease-out travel and an in-out Y. Each token set's ease is out-shaped or linear, so the path bends under all three.
- Rejected:
  - `OutQuint` and 620 ms, the sample's values, which would ignore `Recipes.Tokens`. The sample states its own duration.
  - A parameter choosing which axis leads, since swapping `ease` and `arc` already does.

**`AfterArrange` waits for a pass after the call, not the control's first one.**
- It is renamed from `AfterFirstArrange` for that reason.
- Reason: a page re-attached keeps the `Bounds` of its last arrange, and calls come from every `OnAttached`, so only a pass after the call proves the size is current. The invalidation guarantees such a pass comes.
- Rejected:
  - `Loaded`, which fires for a control still sized 0 (a collapsed or hidden page) and never for a root detached before its job ran (BRIDGE-HELPERS "`ControlScope` reverts on detach").
  - Running at once when `Bounds` is nonzero, which acts on a stale size.

**`AfterArrange` ends unrun on detach, with or without a scope.**
- Reason: the action places things for the layout it was asked about. A page calls it again from its next `OnAttached`, so a wait that survived a detach would run twice on a return.
- Rejected: keeping the wait across a detach until a later attach's pass.

**`AfterArrange` returns `IRevertible`.**
- Reason: it is the interface scopes hold, so the handle a caller keeps and the one a scope reverts are the same.
- Rejected: `IDisposable`, a second way to stop the same wait.

## Spec changes

**CORE-CALLBACKS:** the "`ThenOrCancel` is a separate, opt-in method" decision gains a sentence: the bridge handles carry it too, with the same semantics, each in its own spec.

**BRIDGE-THREAD:**
- **Added requirements:**
  - `ThreadedAnimation.ThenOrCancel` shall return a task that completes with the handle when the live animation's `ThenOrCancel` completes, and is canceled when that one is.
  - `CompositorAnimation.ThenOrCancel` shall complete with the animation when `Then` would resolve. A pause shall leave it pending.
  - It shall be canceled when the animation is canceled, reverted, loses its last track or is discarded before it completed.
  - On a completed animation it shall return a completed task. On one canceled and not completed, it shall return a canceled task.
  - When the token is canceled first, the task shall be canceled and the animation keep playing.
  - A canceled task shall stay canceled when the animation starts again, and a later call shall return a new task.
  - Its continuations shall run asynchronously, never inside the commit or the mirror's tick.
  - A `Cancel` with no pending `ThenOrCancel` shall allocate nothing.
- **Edge case added:** before its first start, a compositor animation reads as finished, so `ThenOrCancel` completes at once, as `Then` does.
- **Decision added:** "`ThenOrCancel` on a bridge handle follows `Then`'s scope exactly", and the cancel-path hook.
- **Depends:** gains CORE-CALLBACKS.

**BRIDGE-LAYOUT:**
- **Added requirements:**
  - `ThenOrCancel` shall complete with the transition when the move in flight lands. It shall be canceled when that move is canceled, reverted, retargeted by a later layout change or displaced, or the transition is replaced on its control.
  - A one-shot awaited before its first layout pass shall wait for that pass and follow the move it starts. A revert before the pass shall cancel it, and a pass that moves nothing shall complete it.
  - With no move in flight and no first pass to wait for, it shall return a completed task.
  - The token, revival and asynchronous-continuation rules of BRIDGE-THREAD's `ThenOrCancel` apply.
- **Depends:** gains CORE-CALLBACKS.

**BRIDGE-CONTENTSIZE:**
- **Added requirements:**
  - `ThenOrCancel` shall complete with the transition when the resize in flight lands, and be canceled when it is canceled, reverted or replaced on its host. With no resize in flight, it shall return a completed task.
  - The token rule applies as in BRIDGE-THREAD.
- **Depends:** gains CORE-CALLBACKS.

**BRIDGE-PARTICLES:**
- **Added requirements:**
  - `ThenOrCancel()` shall complete on the UI thread when the last system has finished, on `Complete()`, and when the anchor ends the effect. Under reduced motion, where nothing is emitted, it shall complete at once.
  - It shall be canceled by `Cancel()`, `Revert()`, a timeline undoing the effect, a later `Disintegrate` or `Assemble` on the same block, and the canvas detaching or taking another scene.
  - On an effect already ended, it shall return a completed or canceled task by how it ended.
  - When the token is canceled first, the task shall be canceled and the effect keep running.
- **Decisions added:** "`ParticleEffect.Then` keeps completing on cancel" and "An anchor or `Complete()` ending a particle effect completes `ThenOrCancel`, and a canvas leaving cancels it".

**BRIDGE-PAGES:** the "A host run ends with its animation's end callback" decision's rejection of `ThenOrCancel` drops "which compositor animations do not have". The reason it keeps: the end callback runs in the turn the animation ends, while `ThenOrCancel` resumes later.

**BRIDGE-SCROLL:**
- **New section "Progress (`Scroll.ProgressFor`)"**, with these requirements:
  - **What it writes.** While `ProgressFor` is set on an element attached to the visual tree, the bridge shall write the named scroller's progress on its axis, clamped to 0–1 and 0 when nothing scrolls: to a `RangeBase`'s `Value` with `SetCurrentValue` as `Minimum + p × (Maximum − Minimum)`, and to any other element's `ScaleX` shorthand as a base layer.
  - **Which scroller.** It shall find the scroller as `CueFor` does (BRIDGE-SCROLL-073).
  - **When it writes.** It shall write inside the scroller's offset, extent and viewport notifications, never trailing the content by a frame, and again at once when a `RangeBase`'s `Minimum` or `Maximum` changes.
  - **Under an animation.** An animation of the element's `ScaleX` shall override the written value while it holds it, and the latest progress shall show again after.
  - **Releasing.** When `ProgressFor` is cleared or changed, or the element detaches, the bridge shall restore the `Value` the element had locally, else clear it, or drop the `ScaleX` base layer, and release the scroller's container.
  - **Reduced motion.** The progress shall apply the same while `ReducedMotion` is set.
  - **Conflicts.** Setting `ProgressFor` on an element with `Follow.ScaleX` set, or the reverse, shall throw `InvalidOperationException`.
  - **Allocation.** A progress write shall allocate nothing per notification beyond the property change it raises.
- **Changed:**
  - 065: the design-mode list gains `ProgressFor`.
  - 078: `ProgressFor` is settable from XAML and styles.
- **Allocation section:** names `ProgressFor` beside parallax and cues as written in the notification with no timer.
- **Decisions added:** the four `ProgressFor` decisions above.
- **Sources:** gain `MonacoLabs.Presto.Avalonia/Events/ScrollProgress.cs`.
- **Tests:** gain the new `ScrollProgressTests`.
- **Depends:** gains BRIDGE-FOLLOW.

**BRIDGE-FOLLOW:** the `Follow.ScaleX` requirements gain the reverse of the `ProgressFor` conflict: setting `Follow.ScaleX` on an element with `Scroll.ProgressFor` throws.

**BRIDGE-RECIPES:**
- **Added requirements:**
  - `ArcFlight` shall set only timing, usable as a layout motion: `duration ?? Long`, `delay`, `ease ?? Ease` for every axis but Y, and `arc ?? InOutCubic` as Y's ease.
  - Reduced, its duration and delay shall be 0.
  - As a connected flight, its X shall lead its Y, so the element's path bends away from the straight line between its two slots.
- **Defaults:** 067 gains `ArcFlight` among the recipes using `Tokens.Ease`.
- **Decision added:** "`ArcFlight` reads the tokens, with Y's arc ease fixed".
- **Depends:** gains BRIDGE-LAYOUT.

**BRIDGE-MARKUP:**
- `types` gains `ArcFlightExtension` and `sources` its file.
- **Added requirement:** `{presto:ArcFlight}` shall provide `ArcFlight`, `{presto:ArcFlight 620}` shall set `Duration` positionally, and `Arc` shall parse as an ease.
- **Changed:** 006's list of extensions with no exit form gains `ArcFlight`.

**BRIDGE-HELPERS:**
- **Purpose** names `AfterArrange`.
- **New section "AfterArrange"**, with these requirements:
  - **Running.** `PrestoAvalonia.AfterArrange` shall run its action once, after the first layout pass following the call in which the control has a nonzero width and height, and invalidate the control's arrange so such a pass comes.
  - **Scopes.** The action shall run inside the scope current at the call, and the wait shall register with that scope, a revert dropping it unrun.
  - **Ending unrun.** When the control detaches from the visual tree before such a pass, or the returned handle is reverted, the action shall not run.
  - **Released.** Once the action has run, the wait shall count as released to its scope.
- **Decisions added:** the three `AfterArrange` decisions above.
- **Tests:** gain the new `AfterArrangeTests`.

## Tasks

1. **`ThenOrCancel` on the compositor and threaded handles.**
   - Add the pending source to `CompositorAnimation`, canceled in `Cancel`, `Revert` and `Discard` and completed in `OnTargetComplete`. Reset the canceled state on revival. Add `ThreadedAnimation.ThenOrCancel`.
   - Tests: new `CompositorAnimationTests.ThenOrCancelCompletesWhenTheMirrorCompletes`, `ThenOrCancelIsCanceledByCancelRevertAndATakeover`, `ThenOrCancelOnACompletedOrCanceledAnimationReturnsAtOnce`, `TheTokenCancelsTheWaitButNotTheAnimation` and `ARestartedAnimationKeepsItsCanceledTaskAndGivesANewOne`.
   - Tests: new `ThreadMoveTests.AMovedAnimationReplacedOnTheUIThreadCancelsItsThenOrCancel`, `AnimationThreadTests.ThenOrCancelResolvesWithTheHandleOnEitherThread` and `AnimationThreadTests.ThenOrCancelIsCanceledWhenTheLiveAnimationIsCanceled`.
   - Tests: new `BridgeAllocationTests.CancelingACompositorAnimationWithoutAPendingThenOrCancelAllocatesNothing`.
2. **`ThenOrCancel` on the layout handles.**
   - Add `LayoutTransition.ThenOrCancel` (the first-pass wait, then the mirror's `ThenOrCancel`, canceled on a revert before the pass) and `ContentSizeTransition.ThenOrCancel`.
   - Tests: new `LayoutTransitionTests.ThenOrCancelCompletesWhenTheMoveLands`, `ThenOrCancelIsCanceledByARetargetCancelOrRevert` and `ThenOrCancelOnAFreshFlightWaitsForItsMoveOrIsCanceledByARevertFirst`.
   - Tests: new `ContentSizeTests.ThenOrCancelCompletesWhenTheResizeLandsAndIsCanceledByCancel`.
3. **`ThenOrCancel` on `ParticleEffect`.**
   - Record why the effect finished: cancel, or complete for `Complete`, the last particle and the anchor. Complete or cancel a second source to match, leaving `_done` as it is.
   - Tests: new `ParticleRecipeTests.ThenOrCancelCompletesWhenTheLastParticleDiesOrOnComplete`, `ParticleRecipeTests.ThenOrCancelIsCanceledByCancelRevertAndADetachedCanvas` and `ParticleFormationTests.ASecondDisintegrateCancelsTheFirstsThenOrCancel`.
   - Existing `ParticleRecipeTests.CancelClearsAndCompletesAtOnce` stays green, pinning that `Then` is unchanged.
4. **`Scroll.ProgressFor`.**
   - Add the attached property and an internal `Events/ScrollProgress.cs` on the scroller's `ScrollContainer`, reusing `ScrollCue.ScrollerOf`. Write through the `ScaleX` base layer `Follow` uses, and add the `Follow.ScaleX` conflict check in both directions.
   - Tests: new `ScrollProgressTests` (a `ProgressBar`'s `Value` across its range, a `Border`'s `ScaleX`, the horizontal-only axis, a templated `ListBox` scroller, an extent change, release restoring the local value, a `ScaleX` animation overriding and handing back, reduced motion, XAML and styles, the `Follow.ScaleX` conflict).
   - Tests: new `BridgeAllocationTests.AScrollProgressBarAddsOnlyItsPropertyChangeToAnOffsetWrite`.
5. **`Recipes.ArcFlight` and `{presto:ArcFlight}`.**
   - Add `Layouts.ArcFlight`, `Recipes.ArcFlight` and `ArcFlightExtension`.
   - Tests: new `RecipeTests.ArcFlightTakesItsTimingFromTheTokensAndEasesYApart`, `RecipeTests.ReducedArcFlightMovesInstantly`, `RecipeMarkupTests.ArcFlightTakesItsDurationPositionallyAndParsesItsArc` and `ConnectedTests.AnArcFlightLeadsWithXAndPassesTheSharedElementRules`.
   - Extend `RecipeTests.WithoutAnEaseTheseRecipesUseTheTokenEase`.
6. **`PrestoAvalonia.AfterArrange`.**
   - Add the method and its internal wait (`IRevertible`, released once run).
   - Tests: new `AfterArrangeTests`, with:
     - `RunsAfterTheFirstPassThatGivesTheControlASize`
     - `WaitsForAPassEvenWhenTheControlKeepsItsOldBounds`
     - `NeverRunsOnceTheControlDetaches`
     - `RunsInsideTheScopeCurrentAtTheCallAndARevertDropsIt`
     - `RevertingTheHandleStopsTheWait`
   - Tests: new `ScopePruningTests.AnAfterArrangeThatRanIsDroppedFromItsScope`.
7. **Samples.**
   - Delete `Showcase/PhotoFlight.cs`. `ConnectedXamlPage.axaml` sets `{presto:ArcFlight}`, and `ConnectedNavPage` calls `Recipes.ArcFlight(HeroDuration * pace)`. Drop the `ConnectedXamlArc` snippet from both code panels and update `ConnectedXamlPageTests.ThePagePrintsItsSnippets`.
   - On the Scroll story, set `presto:Scroll.ProgressFor="{Binding #Scroller}"` on `RailFill`, remove `Follow.SetScaleX(RailFill, progress)` from the `ScrollStoryRail` snippet and keep `progress` for `RailText`. `ScrollStoryPageTests.ScrollingHalfwayFillsHalfTheRail` stays green.
   - Delete `ShowcasePage.AfterFirstArrange` and change every caller to `PrestoAvalonia.AfterArrange`. Delete `ShowcaseKitTests.AfterFirstArrangeRunsOnceTheControlHasASizeAndNotForADetachedPage`, which `AfterArrangeTests` replaces, and update the stub in `SnippetCompileTests`.
   - Run `PrestoGallery.Tests`, covering `ChatLogPageTests`, `GalleryFlipPageTests`, `LiquidPageTests`, `KineticPoemPageTests`, `KineticPosterPageTests`, `WarpStudioPageTests` and `ConnectedNavPageTests` among them.
8. **Docs.**
   - Update the specs as listed above.
   - Add `PublicAPI.Unshipped.txt` entries for the bridge: five `ThenOrCancel`, `Scroll.ProgressForProperty`, `GetProgressFor`, `SetProgressFor`, `Recipes.ArcFlight`, `Layouts.ArcFlight`, `ArcFlightExtension` and its members, and `PrestoAvalonia.AfterArrange`.
   - Update GUIDE.md:
     - In Playback control, `ThenOrCancel` beside `Then`. The core's is not in the guide yet either.
     - "Choosing the thread", the particle effect list and the layout transition sections name it.
     - The scroll section gains a `ProgressFor` example.
     - Connected animations from XAML shows `{presto:ArcFlight}`, and the recipe table's `Layouts` row lists `ArcFlight`.
     - Scope gains `AfterArrange`.
   - Add CHANGELOG `[Unreleased]` "Added" entries for the four.
9. **Visual check on Desktop.**
   - The Connected XAML and Connected nav pages (`--page` with their slugs from `--list-pages`): the photo still flies on an arc, compared against a build from before the change.
   - The Scroll story: the rail fills with the scroll, in step with the content and the percentage, under `--motion full` and `--motion reduced`.
   - ChatLog, GalleryFlip and Liquid open in place and on a return to the page.

## Open questions

None.
