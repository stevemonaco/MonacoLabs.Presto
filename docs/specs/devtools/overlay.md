---
id: DEVTOOLS-OVERLAY
title: Presto DevTools overlay
package: MonacoLabs.Presto.Avalonia.DevTools
namespaces:
  - MonacoLabs.Presto.DevTools
sources:
  - MonacoLabs.Presto.Avalonia.DevTools/PrestoDevTools.cs
  - MonacoLabs.Presto.Avalonia.DevTools/DevToolsMode.cs
  - MonacoLabs.Presto.Avalonia.DevTools/IDevToolsHost.cs
  - MonacoLabs.Presto.Avalonia.DevTools/DevToolsPanel.cs
  - MonacoLabs.Presto.Avalonia.DevTools/DevToolsOverlay.cs
  - MonacoLabs.Presto.Avalonia.DevTools/DevToolsWindow.cs
  - MonacoLabs.Presto.Avalonia.DevTools/DevToolsUi.cs
  - MonacoLabs.Presto.Avalonia.DevTools/TransportBar.cs
  - MonacoLabs.Presto.Avalonia.DevTools/OverlaySwitch.cs
  - MonacoLabs.Presto.Avalonia.DevTools/TickableList.cs
  - MonacoLabs.Presto.Avalonia.DevTools/TickableRow.cs
  - MonacoLabs.Presto.Avalonia.DevTools/TickableState.cs
  - MonacoLabs.Presto.Avalonia.DevTools/RenderThreadList.cs
  - MonacoLabs.Presto.Avalonia.DevTools/RootInspector.cs
  - MonacoLabs.Presto.Avalonia.DevTools/ScrubTrack.cs
  - MonacoLabs.Presto.Avalonia.DevTools/TweenTable.cs
  - MonacoLabs.Presto.Avalonia.DevTools/EaseThumbnail.cs
  - MonacoLabs.Presto.Avalonia.DevTools/Sparkline.cs
  - MonacoLabs.Presto.Avalonia.DevTools/SpringsPanel.cs
  - MonacoLabs.Presto.Avalonia.DevTools/TargetHighlighter.cs
  - MonacoLabs.Presto.Avalonia.DevTools/PickMode.cs
types:
  - PrestoDevTools
  - DevToolsMode
tests:
  - DevToolsShellTests
  - DevToolsListTests
  - DevToolsInspectorTests
  - DevToolsHighlightTests
  - DevToolsPageTests
upstream: []
depends:
  - CORE-DIAGNOSTICS
  - CORE-ENGINE
  - CORE-TIMER
  - CORE-TIMELINE
  - CORE-EASES
  - BRIDGE-HELPERS
  - BRIDGE-SCENES
---

# Presto DevTools overlay

## Purpose

An in-app inspector for what `Presto.Engine` runs, in its own package so a release app does not carry it. It docks a panel into a window's overlay layer, or on the desktop shows it in a window of its own, with a transport bar (freeze, step, time dilation, Avalonia's diagnostic overlays, frame stats), a tree of live and recently ended roots, an inspector with scrubbing and playback controls for the selected root, a tween table, target outlines and pick mode, and a springs page. Under the tree, a line counts the compositor scenes and render-thread Lottie views the window has on engines of their own, which DevTools names but does not control. It reads everything else through the core's diagnostics registry and introspection surface (CORE-DIAGNOSTICS) and the engine's time base (CORE-ENGINE), and that work from the bridge's internal list (BRIDGE-SCENES).

## Requirements

### Hosting

- **DEVTOOLS-OVERLAY-001** — In `DevToolsMode.Floating`, the default, `Open` shall add one overlay to the top level's `OverlayLayer`, and do nothing when DevTools is already open for it or the top level has no overlay layer.
  - Tests: `DevToolsShellTests.ToggleAddsAndRemovesTheOverlayAndDiagnostics`
- **DEVTOOLS-OVERLAY-002** — When the first overlay opens, `Presto.Engine.Diagnostics.Enabled` shall be set to true.
  - Tests: `DevToolsShellTests.ToggleAddsAndRemovesTheOverlayAndDiagnostics`
- **DEVTOOLS-OVERLAY-003** — When the last open overlay closes, the overlay shall disable the engine's diagnostics unless they were enabled before the first one opened, thaw the engine, set `TimeDilation` back to 1 and set `PrestoDiagnostics.CaptureCreationTrace` back to its value when the first overlay opened; while another top level still has one open, closing shall leave them as they are.
  - Tests: `DevToolsShellTests.ToggleAddsAndRemovesTheOverlayAndDiagnostics`, `DevToolsShellTests.DiagnosticsEnabledBeforeOpeningStayOnAndListWhatWasMadeEarlier`, `DevToolsShellTests.ClosingWhileFrozenAndDilatedRestoresTime`, `DevToolsShellTests.ClosingRestoresCaptureTracesAndTheRootSpeedsSetFromTheInspector`
- **DEVTOOLS-OVERLAY-004** — `Toggle` shall close the top level's overlay when it is open and open it otherwise; `Close` on a top level without one shall do nothing.
  - Tests: `DevToolsShellTests.ToggleAddsAndRemovesTheOverlayAndDiagnostics`
- **DEVTOOLS-OVERLAY-005** — `Attach` shall toggle the overlay whenever the gesture is pressed in the top level, handling the key event in the tunnel phase; the default gesture is Ctrl+Shift+F12, because F12 belongs to Avalonia DevTools.
  - Tests: `DevToolsShellTests.TheAttachedGestureTogglesTheOverlay`
- **DEVTOOLS-OVERLAY-006** (inherited) — When `Attach` is called again for a top level already attached, it shall do nothing, keeping the first gesture.
  - Tests: `DevToolsShellTests.ARepeatAttachKeepsTheFirstGesture`
- **DEVTOOLS-OVERLAY-007** (inherited) — `Detach` shall close the top level's overlay and stop listening for its gesture.
  - Tests: `DevToolsShellTests.TheAttachedGestureTogglesTheOverlay`
- **DEVTOOLS-OVERLAY-008** — `UsePrestoDevTools` shall, after setup, enable the engine's diagnostics and call `Attach` with the given gesture on every `TopLevel` as it loads.
  - Tests: untested
- **DEVTOOLS-OVERLAY-009** — The gesture shall work when pressed by hand on the Desktop head.
  - Tests: manual — press Ctrl+Shift+F12 in `samples/PrestoGallery/PrestoGallery.Desktop`; DevTools input cannot send modifier chords.
- **DEVTOOLS-OVERLAY-060** — When a `TopLevel` closes or detaches, or the overlay is detached from the visual tree while open, `PrestoDevTools` shall close DevTools for that `TopLevel`, restoring its root speeds and—when it was the last open overlay—disabling diagnostics, thawing the engine, resetting `TimeDilation` to 1, and restoring `PrestoDiagnostics.CaptureCreationTrace`; the overlay shall detach once and leave its layer on the dispatcher's next turn.
  - Tests: `DevToolsShellTests.ClosingWindowWhileDevToolsIsOpenRestoresDiagnosticsAndEngineState`, `DevToolsShellTests.ClosingTheWindowDetachesTheOverlayOnceAndThenRemovesItFromItsLayer`

- **DEVTOOLS-OVERLAY-065** — While `PrestoDevTools.Mode` is `Window`, `Open` for a `Window` shall show the panel in a window of its own, with outlines and picks still acting on the inspected window, and `Open`, `Close` and `Toggle` on the DevTools window shall act on the inspected one.
  - Tests: `DevToolsShellTests.InWindowModeThePanelHasItsOwnWindowAndStillActsOnTheInspectedOne`
- **DEVTOOLS-OVERLAY-066** — `Open` for a top level that is not a `Window`, as on mobile and in the browser, shall use the floating overlay whatever `Mode` says, without a switch button.
  - Tests: manual — open DevTools in the gallery's Browser head; headless tests create only `Window` top levels.
- **DEVTOOLS-OVERLAY-067** — The switch button shall move the open panel between the overlay and its own window, set `Mode` to the new place, and keep the selection, filters and engine state; Collapse and Close shall show only in the overlay.
  - Tests: `DevToolsShellTests.TheSwitchButtonMovesThePanelBetweenTheWindowsAndKeepsTheEngineState`
- **DEVTOOLS-OVERLAY-068** — Closing the DevTools window shall close DevTools as `Close` does, and closing the inspected window shall close its DevTools window.
  - Tests: `DevToolsShellTests.ClosingEitherWindowClosesDevTools`
- **DEVTOOLS-OVERLAY-078** — `Open`, `Close`, `Toggle` and the attached gesture on a `PopupRoot` shall act on the top level that owns the popup, through any popups between them.
  - Tests: `DevToolsShellTests.TheGestureInsideAPopupTogglesTheOwningWindow`

### Panel

- **DEVTOOLS-OVERLAY-010** — The overlay shall fill its layer, dock its panel to the bottom at 260 px tall, resizable by dragging its top edge (capturing the pointer on left press and releasing on release) between 80 px and the layer's height, and follow the layer's size.
  - Tests: `DevToolsShellTests.ThePanelDocksAtTheBottomAndResizesFromItsTopEdgeWithinTheLayer`
- **DEVTOOLS-OVERLAY-011** — When Collapse is checked, the overlay shall hide everything below the transport bar and the resize grip, size the panel to its content, remove target outlines, and stop refreshing the hidden parts; unchecking shall restore the last height.
  - Tests: `DevToolsShellTests.CollapsingHidesAndStopsRefreshingTheBodyAndUncollapsingRestoresTheLastHeight`
- **DEVTOOLS-OVERLAY-012** (inherited) — The Close button shall close the overlay as `Close` does.
  - Tests: `DevToolsShellTests.TheCloseButtonClosesTheOverlay`
- **DEVTOOLS-OVERLAY-013** — The overlay shall refresh once per frame from `TopLevel.RequestAnimationFrame` and run no Presto animations, so it stays responsive while the engine is frozen and never lists itself.
  - Tests: `DevToolsShellTests.TheOverlayRespondsToInputWhileFrozen`
- **DEVTOOLS-OVERLAY-063** — While what a part shows is unchanged since its last refresh, as when the engine is frozen or idle, the overlay shall not repaint the scrub track or the target outlines or rebuild a row's value, iteration or time text, or the render-thread line or its entries, and the scrub track shall reuse each label's text until its root or foreground changes; a step, seek, scrub, selection change, moved target or a tween's from, current or to value changed in place shall show on the next refresh.
  - Tests: `DevToolsInspectorTests.FrozenDevToolsSkipsRedundantVisualInvalidations`, `DevToolsInspectorTests.TheTrackReusesItsLabelTextUntilTheForegroundChanges`, `DevToolsHighlightTests.AnAnimatableRetargetedWhileFrozenShowsItsNewTarget`, `DevToolsListTests.AnUnchangedRenderThreadLineIsNotRebuilt`
- **DEVTOOLS-OVERLAY-014** (inherited) — The overlay shall use a light and a dark palette for its background, border, text and buttons, following the theme variant.
  - Tests: `DevToolsShellTests.ThePaletteFollowsTheThemeVariant`

### Transport bar

- **DEVTOOLS-OVERLAY-015** — The Freeze toggle shall freeze the engine when it is thawed and thaw it when it is frozen, and show the engine's `Frozen` state.
  - Tests: `DevToolsShellTests.FreezeHoldsTimeAndStepMovesARunningTimerByOneFrame`, `DevToolsShellTests.TheOverlayRespondsToInputWhileFrozen`
- **DEVTOOLS-OVERLAY-016** — The Step button shall freeze the engine and advance it by one 1000/60 ms frame per click, repeating every 1000/60 ms after being held for 400 ms.
  - Tests: `DevToolsShellTests.FreezeHoldsTimeAndStepMovesARunningTimerByOneFrame`
- **DEVTOOLS-OVERLAY-017** — The dilation presets 0.1×, 0.25×, 0.5×, 1× and 2× shall set `Engine.TimeDilation`, and the preset equal to the current dilation shall show checked.
  - Tests: `DevToolsShellTests.ADilationPresetSetsTimeDilation`
- **DEVTOOLS-OVERLAY-018** — The bar shall show `Engine.Speed` read-only, so an app-set rate is not mistaken for the inspector's dilation.
  - Tests: `DevToolsShellTests.TheBarShowsTheEngineSpeedApartFromTheDilation`
- **DEVTOOLS-OVERLAY-019** — When the engine has run a frame since the last refresh, the bar shall show the frame's roots ticked, tweens rendered and springs stepped.
  - Tests: `DevToolsShellTests.EachNewEngineFrameUpdatesTheCounters`
- **DEVTOOLS-OVERLAY-020** (inherited) — While the engine is hidden and `PauseOnHidden` is on, the bar shall show "hidden · paused".
  - Tests: `DevToolsShellTests.TheBarShowsHiddenPausedOnlyWhileHiddenWithPauseOnHidden`
- **DEVTOOLS-OVERLAY-064** — When the overlay is narrower than 600 DIP, the bar shall abbreviate the counters and wrap its statistics onto further lines, so all of it stays visible, and the inspector shall be at most half the panel wide.
  - Tests: `DevToolsShellTests.ANarrowOverlayKeepsTheWholeBarInsideTheLayer`

- **DEVTOOLS-OVERLAY-069** — A frame statistic whose number of digits changes within its usual range shall move nothing else in the bar: numbers use tabular figures and hold a minimum width.
  - Tests: `DevToolsShellTests.ACounterThatChangesWidthMovesNothingInTheBar`

- **DEVTOOLS-OVERLAY-073** — Each frame statistic shall have a tooltip that says what it counts.
  - Tests: `DevToolsShellTests.EachFrameStatisticExplainsItselfInATooltip`
- **DEVTOOLS-OVERLAY-075** — The overlays button shall hide the diagnostic overlays Avalonia draws on the inspected top level when any is on, and otherwise show the ones last seen on, the frame rate at first; its drop-down shall switch the frame rate, dirty rects, layout graph and render graph one by one.
  - Tests: `DevToolsShellTests.TheOverlaysButtonHidesAndBringsBackTheChosenOverlays`
- **DEVTOOLS-OVERLAY-076** — The button and its drop-down shall show the top level's `RendererDiagnostics.DebugOverlays`, whoever set them.
  - Tests: `DevToolsShellTests.TheOverlaysButtonFollowsOverlaysSwitchedElsewhere`
- **DEVTOOLS-OVERLAY-077** — When DevTools closes, the top level shall get back the diagnostic overlays it had before the button or its drop-down changed them, unless something else has changed them since.
  - Tests: `DevToolsShellTests.ClosingRestoresTheOverlaysUnlessTheyWereSwitchedElsewhere`

### Tickable list

- **DEVTOOLS-OVERLAY-074** — While the list is empty it shall say that nothing is animating, or, when the inspected top level has render-thread work, that nothing is animating on the UI thread, or that the filters hide what is.
  - Tests: `DevToolsListTests.AnEmptyListSaysWhetherNothingRunsOrTheFiltersHideIt`, `DevToolsListTests.AnEmptyListSaysThatOnlyTheUIThreadIsIdleWhileThereIsRenderThreadWork`
- **DEVTOOLS-OVERLAY-070** — The search box, state filter and filter toggles shall be one height, 24 DIP, whatever theme the app uses.
  - Tests: `DevToolsShellTests.TheFilterBoxesShareOneHeight`
- **DEVTOOLS-OVERLAY-071** — An endlessly looping root's progress bar shall show the progress of its current iteration.
  - Tests: `DevToolsListTests.AnEndlessLoopsRowShowsTheProgressOfItsIteration`
- **DEVTOOLS-OVERLAY-021** — The list shall show every registered root that has not completed or been canceled, running, paused and unplayed alike, followed by the recently ended roots newest first, dimmed.
  - Tests: `DevToolsListTests.ListsRunningPausedAndUnplayedAnimations`, `DevToolsListTests.ACompletedRootMovesToTheDimmedRecentlyEndedSection`
- **DEVTOOLS-OVERLAY-022** — A root row shall show a kind glyph, the timer's id, or its kind and number when the app gave it none, an origin chip when it has one, its scope in the row's tooltip, a target summary, the distinct animated property names, its state, a progress bar and `iteration/count` (∞ for an infinite loop).
  - Tests: `DevToolsListTests.ListsRunningPausedAndUnplayedAnimations`, `DevToolsListTests.ARowIsNamedByItsGivenIdOrElseByItsKindAndNumber`
- **DEVTOOLS-OVERLAY-023** — A target shall be summarized by its `Name`, else as `Type[index]` within its parent panel, else by its type name; a timer with more than one target shall show "N targets".
  - Tests: `DevToolsListTests.ListsRunningPausedAndUnplayedAnimations`
- **DEVTOOLS-OVERLAY-024** — A root's state shall be completed, canceled, detached (paused because its control left the tree, see BRIDGE-HELPERS), paused, running once it has begun, delay while its current time is negative or it has an unstarted delay, and pending otherwise.
  - Tests: `DevToolsListTests.ListsRunningPausedAndUnplayedAnimations`, `DevToolsListTests.ALoopOnARemovedControlShowsDetachedUntilItIsReattached`, `DevToolsListTests.AUserPausedRowStaysPausedWhenItsControlIsRemoved`
- **DEVTOOLS-OVERLAY-025** (inherited) — A timeline child row shall show its parent's state whenever the parent is not running.
  - Tests: `DevToolsListTests.ATimelineChildRowShowsItsParentsStateWhileTheParentIsNotRunning`
- **DEVTOOLS-OVERLAY-026** — When a row that has children or tweens is expanded, the list shall show its child timers, each followed by its own expanded content, and then its tweens, indented one level deeper.
  - Tests: `DevToolsListTests.ATimelineExpandsToItsChildrenAndTheirTweens`
- **DEVTOOLS-OVERLAY-027** — A tween row shall show the property, its target, its values as `from → to, now current` and its progress through its own span.
  - Tests: `DevToolsListTests.ATimelineExpandsToItsChildrenAndTheirTweens`
- **DEVTOOLS-OVERLAY-028** — Displayed values shall round any number with four or more decimals to at most three.
  - Tests: `DevToolsInspectorTests.DisplayedValuesKeepAtMostThreeDecimals`
- **DEVTOOLS-OVERLAY-029** — The list shall keep one row object per timer or tween across refreshes, updated in place, and keep the selection until another row is selected or it is cleared, even when a filter hides its row or the row's root is no longer among the recently ended.
  - Tests: `DevToolsListTests.RefreshReusesRowObjects`, `DevToolsListTests.TheSelectedRootStaysInspectedAfterItLeavesTheList`
- **DEVTOOLS-OVERLAY-030** — While "Hide internal" is checked (the default), roots with an `Origin` shall be hidden.
  - Tests: `DevToolsListTests.BridgeOriginsAreHiddenUntilTheFilterIsOff`
- **DEVTOOLS-OVERLAY-031** — The state filter shall show only roots in the chosen state; "All states" shows every state.
  - Tests: `DevToolsListTests.TheStateFilterShowsOnlyRootsInTheChosenState`
- **DEVTOOLS-OVERLAY-032** — The search box shall show only roots whose id, target summary, scope or property names contain the text, ignoring case.
  - Tests: `DevToolsListTests.TheSearchFiltersByPropertyName`
- **DEVTOOLS-OVERLAY-033** — "Traces" shall set `PrestoDiagnostics.CaptureCreationTrace`, so roots created from then on record their creation stack, until the last overlay closes (DEVTOOLS-OVERLAY-003).
  - Tests: `DevToolsShellTests.ClosingRestoresCaptureTracesAndTheRootSpeedsSetFromTheInspector`
- **DEVTOOLS-OVERLAY-057** — A root shall show detached only while its pause came from its control leaving the tree, returning to running on reattach; a root the user paused before its control was removed shall stay paused.
  - Tests: `DevToolsListTests.ALoopOnARemovedControlShowsDetachedUntilItIsReattached`, `DevToolsListTests.AUserPausedRowStaysPausedWhenItsControlIsRemoved`

### Render-thread work

- **DEVTOOLS-OVERLAY-079** — While the inspected top level has work on the bridge's list of render-thread work (BRIDGE-SCENES, Listing render-thread work), a line under the tickable list shall count its scenes, those of `ShaderCanvas`es included, and its Lottie views, leaving out a kind with none, and say that freeze and speed do not affect them; without such work it shall be hidden. The filters and Pick shall not change it.
  - Tests: `DevToolsListTests.TheRenderThreadLineCountsTheScenesAndLottieViewsAndHidesWithoutAny`, `DevToolsListTests.AnEmptyListSaysThatOnlyTheUIThreadIsIdleWhileThereIsRenderThreadWork`
- **DEVTOOLS-OVERLAY-080** — Clicking the line shall open and close a read-only list, closed at first, with one entry per scene or view: the scene's type name or `LottieView`, and its host summarized as a target is (DEVTOOLS-OVERLAY-023).
  - Tests: `DevToolsListTests.TheRenderThreadLineOpensAListNamingEachEntryAndItsHost`
- **DEVTOOLS-OVERLAY-081** — Only the work of the inspected top level, and of the popups it owns, shall be counted and listed.
  - Tests: `DevToolsListTests.OnlyRenderThreadWorkOfTheInspectedWindowAndItsPopupsIsListed`
- **DEVTOOLS-OVERLAY-082** — While the pointer is over an entry, its host shall be outlined as a hovered row's targets are (DEVTOOLS-OVERLAY-049), until the pointer or the entry leaves; a host in a native popup shall get no outline.
  - Tests: `DevToolsHighlightTests.HoveringARenderThreadEntryOutlinesItsHostUntilThePointerOrTheEntryLeaves`, `DevToolsListTests.OnlyRenderThreadWorkOfTheInspectedWindowAndItsPopupsIsListed`
- **DEVTOOLS-OVERLAY-083** — The line shall wrap where the panel is too narrow for it, and the opened list shall be at most 80 DIP tall and scroll.
  - Tests: `DevToolsShellTests.ANarrowOverlayKeepsTheRenderThreadLineInsideTheLayer`

### Inspector

- **DEVTOOLS-OVERLAY-034** — The inspector shall act on the root of the selection: selecting a timeline child or a tween selects its root for the controls and highlights the child's or tween's span on the root's track; the inspector is hidden with no selection and holds no timer then.
  - Tests: `DevToolsInspectorTests.SelectingATimelineChildSeeksOnlyTheRoot`, `DevToolsInspectorTests.ClearingTheSelectionLetsGoOfTheRoot`, `DevToolsInspectorTests.SelectingARevivedRootAgainAfterClearingShowsItWholeAndStillRevived`
- **DEVTOOLS-OVERLAY-035** (inherited) — The inspector shall show the root's name as its row does and `current / duration ms`, or for an infinitely looping root the time in its iteration, the iteration's duration and `loop n`.
  - Tests: `DevToolsInspectorTests.TheHeaderShowsTheRootsNameAndTimeAndAnEndlessLoopsTimeInItsIteration`
- **DEVTOOLS-OVERLAY-036** — Play, Pause, Reverse and Restart shall call the root's method of that name.
  - Tests: `DevToolsInspectorTests.ThePlaybackButtonsCallTheRootsMethods`
- **DEVTOOLS-OVERLAY-037** — Enter in the seek box shall seek the root to the invariant-culture number typed; Enter in the speed box shall set the root's `Speed` when the number is positive, and the box shows the root's speed when it is selected.
  - Tests: `DevToolsInspectorTests.EnterInTheSeekAndSpeedBoxesSeeksAndSetsAPositiveSpeedInInvariantCulture`
- **DEVTOOLS-OVERLAY-058** — When an overlay closes, each root whose `Speed` was set from its speed box shall get back the speed it had before the first such change.
  - Tests: `DevToolsShellTests.ClosingRestoresCaptureTracesAndTheRootSpeedsSetFromTheInspector`
- **DEVTOOLS-OVERLAY-038** — Revert… shall open a flyout whose confirm button reverts the root, so reverting is never one click from scrubbing.
  - Tests: `DevToolsInspectorTests.RevertAsksForConfirmationInAFlyout`
- **DEVTOOLS-OVERLAY-039** — When the root has a creation trace, the inspector shall show the first stack frame outside the `MonacoLabs.Presto` namespaces as `created at Type.Method (file:line)`, with the whole trace as its tooltip.
  - Tests: `DevToolsInspectorTests.TheCreationTraceShowsItsFirstAppFrameWithTheWholeTraceAsTooltip`
- **DEVTOOLS-OVERLAY-061** — When no root is selected, invoking the inspector's playback, seek, speed, revert or revive controls shall do nothing.
  - Tests: `DevToolsInspectorTests.ZeroWidthScrubTrackDoesNotSeekNaN`

### Scrubbing

- **DEVTOOLS-OVERLAY-040** — Pressing the track shall pause the root and seek it to the time under the pointer, dragging shall keep seeking that scrubbed root, mapping the pointer through the window the scrub began in, and releasing shall resume the originally scrubbed root only if it was playing when the scrub began, even if the selection changed or cleared mid-scrub; past the end of an infinitely looping root's iteration, the root shall rest on that iteration's last frame.
  - Tests: `DevToolsInspectorTests.ScrubbingAPlayingRootSeeksItAndResumesOnRelease`, `DevToolsInspectorTests.ScrubbingAPausedRootLeavesItPaused`, `DevToolsInspectorTests.ScrubbingAcrossSelectionChangeResumesOriginalRoot`, `DevToolsInspectorTests.DraggingTheTrackAcrossASelectionChangeKeepsTheScrubbedRootsTimeWindow`, `DevToolsInspectorTests.ScrubbingPastTheEndOfAnEndlessLoopRestsOnItsIterationsLastFrame`
- **DEVTOOLS-OVERLAY-062** — When the scrub track has non-positive width, scrubbing shall seek to the track window's start rather than `NaN`, and rendering a zero-width track or a zero-cycle root shall complete without dividing by zero or looping indefinitely.
  - Tests: `DevToolsInspectorTests.ZeroWidthScrubTrackDoesNotSeekNaN`
- **DEVTOOLS-OVERLAY-041** — Scrubbing shall seek only the root, never a timeline child on its own.
  - Tests: `DevToolsInspectorTests.SelectingATimelineChildSeeksOnlyTheRoot`
- **DEVTOOLS-OVERLAY-042** — The track shall span the root's delay through its duration, or only the current iteration for an infinitely looping root, and draw the delay, each iteration and loop delay, a timeline's child spans as a Gantt, each named by its given id or its target and properties, and its labels, the selection's span and the playhead.
  - Tests: `DevToolsInspectorTests.TheTrackSpansTheDelayThroughTheDuration`, `DevToolsInspectorTests.TheTrackOfAnEndlessLoopSpansOnlyTheCurrentIteration`, `DevToolsInspectorTests.TheTrackDrawsTheDelayIterationsGanttSelectionAndPlayhead`, `DevToolsInspectorTests.EachBarOfATimelinesTrackIsLabeledWithItsTargetAndPropertiesOrItsId`
- **DEVTOOLS-OVERLAY-043** — Drag-scrubbing the track and hover outlines shall work by hand on the Desktop head.
  - Tests: manual — drag the scrub track, and hover list rows and the entries of the opened render-thread line, in `samples/PrestoGallery/PrestoGallery.Desktop`; DevTools input cannot send drags or hover.

### Reviving ended roots

- **DEVTOOLS-OVERLAY-044** — While the selected root has completed or been canceled and has not been revived, the inspector shall disable its controls, refuse to scrub and show Revive.
  - Tests: `DevToolsInspectorTests.ScrubbingACompletedRootIsBlockedUntilReviveIsConfirmed`
- **DEVTOOLS-OVERLAY-045** — When Revive is clicked and a live root animates the same property of the same target with a newer tween, the inspector shall first warn, naming each such property and root id, and relabel the button "Revive anyway"; the next click shall revive.
  - Tests: `DevToolsInspectorTests.ScrubbingACompletedRootIsBlockedUntilReviveIsConfirmed`
- **DEVTOOLS-OVERLAY-046** — When Revive is clicked with no such conflict, the root shall be revived at once.
  - Tests: `DevToolsInspectorTests.ReviveWithoutAConflictRevivesAtOnce`

### Tween table

- **DEVTOOLS-OVERLAY-047** — The tween table shall list one row per tween of the selected timer and its descendants, each with property, from, current and to values in columns of their own, ease name (`custom` when unnamed), an ease curve thumbnail with the current progress, span in root-iteration ms and composition, and highlight the selected tween.
  - Tests: `DevToolsInspectorTests.TheTweenTableShowsLiveValuesAndTheEaseName`
- **DEVTOOLS-OVERLAY-059** — The tween table shall refresh the from → current → to values only of rows inside its scroll viewport; a row out of view keeps its last values until it is scrolled back in.
  - Tests: `DevToolsInspectorTests.OnlyTweenRowsInViewTakeValueSnapshots`
- **DEVTOOLS-OVERLAY-048** — While a tween is overridden, its row shall show "overridden by #id" naming the newer live root, or `#?` when none is found.
  - Tests: `DevToolsInspectorTests.TheOverriddenMarkerNamesTheNewerRoot`

### Target highlighting and pick

- **DEVTOOLS-OVERLAY-049** — The overlay shall outline, in top-level coordinates, the transformed bounds of each visual the hovered row and the selected row animate (a timer's: those of all its tweens), and the host of the hovered render-thread entry (DEVTOOLS-OVERLAY-082), each visual once, the hovered ones first.
  - Tests: `DevToolsHighlightTests.TheOutlineMatchesTheTargetsTransformedBoundsInTopLevelCoordinates`
- **DEVTOOLS-OVERLAY-050** — The highlighter shall sit in the top level's `AdornerLayer` only while there is an outline, and leave it when the pointer leaves the rows and entries, the panel collapses or the overlay closes.
  - Tests: `DevToolsHighlightTests.HoveringARowAddsTheAdornerAndLeavingRemovesIt`
- **DEVTOOLS-OVERLAY-051** — Targets that do not resolve to a visual shall get no outline.
  - Tests: `DevToolsHighlightTests.TargetsThatDoNotResolveToAVisualGetNoOutline`
- **DEVTOOLS-OVERLAY-052** — While Pick is on, the next press on an app control outside the overlay shall be consumed, pick that control, and turn Pick off; presses inside the overlay are not consumed.
  - Tests: `DevToolsHighlightTests.PickModeFiltersTheListToTheClickedControlsAnimationsIncludingPausedOnes`
- **DEVTOOLS-OVERLAY-053** — While a control is picked, the list shall show only roots with a tween whose target resolves to that control or a descendant, paused and unplayed roots included, and a clear button naming the pick shall drop it.
  - Tests: `DevToolsHighlightTests.PickModeFiltersTheListToTheClickedControlsAnimationsIncludingPausedOnes`

### Springs page

- **DEVTOOLS-OVERLAY-072** — The springs shall be on a page of their own, chosen by buttons beside the filters, whose Springs button shows how many are listed; the animation list, its filters and the inspector show only on the Animations page, which is the one first shown.
  - Tests: `DevToolsHighlightTests.TheSpringsPageReplacesTheListAndItsButtonCountsTheSprings`
- **DEVTOOLS-OVERLAY-054** — The springs panel shall list each moving motion value, labeled "Motion value (spring)" when it follows a spring and "Motion value (velocity)" otherwise, with its value and spring target, and each registered animatable property as `target.property` with its current and target values, each with a speed sparkline.
  - Tests: `DevToolsHighlightTests.TheSpringsPanelListsAnActiveSpring`
- **DEVTOOLS-OVERLAY-055** (inherited) — The springs panel shall drop rows that are no longer active and hide while it has none.
  - Tests: `DevToolsHighlightTests.TheSpringsPanelDropsSettledRowsAndHidesWhenEmpty`
- **DEVTOOLS-OVERLAY-056** — Freeze and dilation shall hold during a Draggable or Transformable drag by hand.
  - Tests: manual — freeze and dilate during a drag in `samples/PrestoGallery/PrestoGallery.Desktop`; the tests drive it headlessly only.

## Invariants

- The overlay only reads `Presto.Engine` and calls public timer and engine methods; it never touches another engine, those of the render-thread work it lists included.
- After the last overlay closes, the engine is thawed, undilated and has diagnostics back as they were before the first opened, and `CaptureCreationTrace` and every root speed set from an inspector are back to their earlier values, whatever the overlay did while open.
- Every refresh rebuilds the visible rows from the registry and drops rows not seen in it.

## Edge cases

- Diagnostics discover only what is in the engine list when enabled: unless the app enabled them earlier, as `UsePrestoDevTools` does, a paused or unplayed root created before the overlay opened appears only once it plays, and an `Animatable` never.
- Compositor-played transitions appear as rows that go from pending to canceled and ignore freeze and dilation; render-thread Lottie playback and compositor scenes ignore both too, and are only named under the list (DEVTOOLS-OVERLAY-079).
- A root with an `Origin` that the app also wants to inspect needs "Hide internal" unchecked.
- Reviving lasts for the root last revived: selecting another root and back keeps it revived, but resets the conflict warning.
- Where popups are drawn in the overlay layer (Browser, mobile), the gesture pressed inside a `Flyout` or `ContextMenu` does nothing, since the event ends at the popup.
- In a trimmed or AOT app a frame without method metadata is skipped, so the created at line may be missing (DEVTOOLS-OVERLAY-039).
- A from or to changed in place with time standing still (`Refresh`, or `Animatable.Set` twice while frozen) shows on the next refresh, since a tween's text is keyed on its values and not on time (DEVTOOLS-OVERLAY-063).

## Threading and lifetime

- UI thread only, on the overlay's own animation frames. Open overlays and attached gestures are kept per `TopLevel` in weak tables; the hosts of render-thread work are held weakly; one static count across top levels decides when diagnostics turn off.
- Closing does not restore a root it paused, seeked or reverted. The speeds to restore are held weakly per root, so changing a speed does not keep the root alive.

## Reduced motion

- Not affected: the overlay runs no animations, and it shows the engine's roots as they are, reduced or not.

## Allocation

- Not on the Presto tick path: the overlay polls after the engine's frame. Rows are reused, and a refresh formats strings and takes snapshots only for rows whose observed values changed, among the tween table's rows in view, the expanded tween rows and the springs; an unchanged row formats nothing, the render-thread line is rebuilt only when the inspected top level's entries change, the scrub track and the target outlines repaint only when what they draw changed, and the track's label text is cached per label (DEVTOOLS-OVERLAY-063). Target summaries and property lists are recomputed only when a timer's shape changes.

## Provenance

- No upstream counterpart: anime.js 4.5.0 has no inspector.

## Decisions

- **The inspector is purely additive.** Everything DevTools needs is an addition modeled on GSAP's GSDevTools and the Chrome Animations panel; it changes no engine semantics and no existing test moves. Reason: inspecting must not change what is inspected, so an app behaves the same with the overlay attached.
- **DevTools is a separate package.** The overlay is `MonacoLabs.Presto.Avalonia.DevTools`, its headless tests live in the bridge test project, and the diagnostics it reads stay in the core. Reason: a release app does not carry the overlay.
- **The overlay never observes or freezes itself.** It lives in the window's `OverlayLayer` or in a window of its own, with highlights in the `AdornerLayer`, and runs no Presto animations; opening it enables diagnostics, and closing it disables them and thaws and undilates the engine. Reason: freezing the main engine must leave the overlay responsive, and closing must leave nothing slowed.
- **The default toggle is Ctrl+Shift+F12.** It is configurable through `PrestoDevTools.Attach`. Reason: F12 belongs to Avalonia DevTools.
- **Slow motion is dilation; `Speed` is read-only; controls act on roots.** The transport's presets set time dilation and show engine `Speed` read-only; the inspector's controls always act on the root, so a timeline child is selectable and highlighted on its parent's track but never seeked on its own; scrubbing pauses and seeks the root and restores the previous play state on release. Reason: an app-set rate must not be mistaken for the inspector's, and the timing model does not cleanly support seeking a timeline child on its own.
- **An ended root needs an explicit revive; revert is not one click away.** A recently ended root can be scrubbed only after Revive, which first warns when it would override a live tween; revert sits behind a confirmation. Reason: `Seek` on an ended timer revives it, re-composing its tweens and possibly overriding a newer animation, and reverting is destructive to app state.
- **Targets map back to visuals through `TargetOwner`.** Bridge-made brushes and composer-owned transforms map to their visual, split-text pieces resolve to themselves, and anything else (plain objects, view models) gets no outline, only a type name; pick mode searches the registry. Reason: highlighting and pick mode need a visual, and the registry includes paused and pending animations, unlike `Presto.GetAnimations`.
- **Non-Presto motion is out of scope.** Avalonia `Transitions` and `Animation`s are not made to obey freeze or dilation; `FramePlayer` and `LottieView.Play`/`PlaySegment` tween on the main engine and obey both, while a render-thread `LottieView.Playback` does not (see Freezing scenes stays out). Reason: not recorded.
- **Closing restores the settings the overlay changed, not the edits made with it.** The last close sets `CaptureCreationTrace` back to its value at the first open, and each close sets the root speeds its inspector changed back to their first values; pauses, seeks and reverts stay. Reason: a trace or speed setting left behind is invisible once the overlay is gone and keeps the app slower or costlier than before, while a seek or revert is a visible, deliberate edit of app state.
- **`PrestoDevTools` hooks overlay detach to guarantee `Close(top)`.** `DevToolsOverlay` stores its close callback and invokes it from `OnDetachedFromVisualTree` after unhooking its layer and hiding the highlighter. Reason: a `Window` closing, a single-view `TopLevel` unloading, or manual overlay removal previously bypassed `PrestoDevTools.Close`, leaking the open count and leaving diagnostics enabled or the engine frozen/dilated; because `Close` removes the `TopLevel` from the open table before removing the overlay from the layer, the detach callback is idempotent for explicit closes. A close that starts from the detach restores everything at once but posts the removal of the overlay from its layer to the dispatcher, since removing a visual from inside its own detach runs that detach a second time.
- **The tween table snapshots only the rows in view.** Reason: `GetFrom`, `GetCurrent` and `GetTo` allocate and a timeline can have hundreds of tweens; the list snapshots only the tween rows of expanded timers, and the table, which has no expansion, limits itself to what can be seen.
- **The overlay compares what it polls instead of stopping the poll.** Each part keeps the values it last showed (a tween row a hash of its from, current and to numbers, a timer row its iteration and count, the header its time and duration, a spring its value and target, the scrub track a hash of everything it draws, the highlighter its outline rectangles) and formats or repaints only when they differ. Reason: the overlay polls every frame by design (DEVTOOLS-OVERLAY-013), which is what keeps it responsive while the engine is frozen, so the saving has to come from the refresh doing nothing when nothing moved; the outlines are compared as rectangles, not by engine time, because layout can move a target while the engine is frozen. A tween's values are keyed on a hash of its numbers, computed by the bridge's `TweenStamp` without allocating, because the public snapshots allocate. Rejected: refreshing only on new engine frames, which misses seeks, scrubs and layout while frozen; keying a tween on its parent's iteration time, which `Animatable.Set` resets to 0 on every retarget, so a second `Set` with time standing still, or one per pointer move during a drag, left the old target showing.
- **The tickable list's cells are compiled bindings, not reflection bindings.** Each cell binds a `TickableRow` property through `CompiledBinding.Create`, and the creation frame is read through `DiagnosticMethodInfo`. Reason: the package is trimmable and AOT-compatible, and a reflection `Binding` by name loses its property under trimming. Rejected: writing the cells from `TickableRow.PropertyChanged`, which needs a handler per cell.
- **A scrub keeps the window it began in.** The window is frozen on press, and past the end of an infinitely looping root's iteration the time is capped just below the iteration's end (`Math.BitDecrement`), so the root rests on its last frame. Reason: the track follows an infinite root's current iteration, whose end is the next one's start, so a scrub past the end wrapped into the next iteration at 0 and the window moved on with every drag.
- **One panel, two hosts.** `DevToolsPanel` holds everything shown and knows the top level it inspects, and an `IDevToolsHost`, the overlay or the window, holds the panel; the switch moves the same panel. Floating is the default because it works on every platform, and a window is offered only when the inspected top level is a `Window`. The DevTools window has no owner, since an owned window stays above its owner and would cover what it inspects, and it implements the bridge's `IToolWindow`, so minimizing the app still counts as hidden (BRIDGE-INIT-020). Rejected: a second panel built for the window, which would lose the selection and filters on every switch.
- **The panel brings its own button and progress bar themes.** Buttons and progress bars use control themes built in `DevToolsUi`, and the text and combo boxes keep the app's theme with a fixed height. Reason: with the app's theme the same padding and font gave a squashed drop-down and an unfilled progress bar under Fluent 2.
- **Recording starts with the app, not with the panel.** `UsePrestoDevTools` enables diagnostics at setup and the last close leaves them on, so the panel lists animations made paused or unplayed before it opened, which is how a page usually makes the ones its buttons play. Cost: the registry's per-root objects for the whole session, and up to 32 ended roots held strongly; both only in an app that references DevTools. `Attach` alone does not enable them, so an app that attaches by hand sets `Presto.Engine.Diagnostics.Enabled` itself.
- **The springs have a page, not a strip under the list.** Reason: the strip came and went as springs moved, which shifted the list above it, and it took room from it for rows most sessions never need; the button's count keeps them noticeable. Rejected: removing them, since a motion value is not a timer and shows nowhere else.
- **The panel explains its words where they stand.** Statistics, column titles, row glyphs and the scrub track have tooltips, and a timer without an id is named by its kind and number. Reason: "root", "tween" and a bare generated number mean something only to a reader of the engine.
- **A narrow bar flows onto more lines.** The transport bar lays its controls out in lines, wrapping where the width runs out, and under 600 DIP abbreviates the counters; the inspector takes at most half the panel there instead of 560 DIP. Reason: on a phone the one-line bar ran past the window and the inspector left no room for the list.
- **The bar shows no frame time.** It counts what ran in the last frame and leaves timing to `FrameStats.UpdateDuration`. Reason: the figure and its sparkline changed on every frame while anything ran, showed mostly noise, and covered only Presto's own update, not layout or rendering, so they rarely explained a stutter. Rejected: a warning shown only after a slow frame, which needs a threshold and state of its own for the same partial measure.
- **Avalonia's overlays are switched from the bar.** The switch reads and writes the inspected top level's `RendererDiagnostics.DebugOverlays` and keeps no state of its own but the last set shown, so it agrees with Avalonia's DevTools and an app's own switches. Reason: they show whether a stutter comes from layout, rendering or repainting too much, which Presto's own counters cannot. A docked panel's repaints count in them, which the tooltip says. Rejected: the gallery's union of dirty rects, which Avalonia reads only as a window is created.
- **A popup stands for the top level that owns it.** `InspectedBy` follows `PopupRoot.ParentTopLevel` up, through nested popups, before it looks up the open panel. Reason: a `PopupRoot` has no overlay layer, so DevTools can never be shown in one, but its key handler still marks the gesture handled; a `Flyout` or `ContextMenu` popup is not in the window's visual tree, so the key event ends at the popup and never reaches the window's own handler. A `ComboBox`'s popup is in its template, so there the window sees the key first. Rejected: not attaching to `PopupRoot`, which would no longer swallow the keystroke but would still do nothing in a flyout.
- **The selected root outlives its row.** The list drops an ended root once 32 others have ended after it, but the inspector keeps showing it until another row is selected, the selection is cleared or DevTools closes. Reason: in a busy app 32 animations end within a second or two, and losing the root being read would make ended roots useless. The cost is one root and its targets held while DevTools is open; closing DevTools releases the whole panel. Rejected: dropping the selection with the row.
- **Entries say what is attached, not what is moving.** A scene is listed while its canvas is attached, and a Lottie view while its render-thread playback runs, which the UI thread knows. Reason: whether a scene's engine is awake is known only on the render thread, and an idle scene is worth seeing too. Rejected: reading each engine's statistics across threads. Why the hosts report themselves is in BRIDGE-SCENES (The hosts report themselves; the panel does not search the visual tree).
- **Freezing scenes stays out.** Freeze, step and dilation act on `Presto.Engine` alone, and the render-thread line says so. Reason: a scene's engine belongs to the render thread and is reached only through messages, a freeze across threads would not stop both at the same instant, and scenes that follow the pointer would stop answering. Rejected: sending freeze and speed to each scene as messages, for those reasons.
- **Each engine owns its time base, and dilation is separate from `Speed`.** See CORE-ENGINE.
- **Animations pause when their controls leave the tree.** See BRIDGE-HELPERS.

## Non-goals

- Controlling render-thread engines and compositor scenes (see Freezing scenes stays out).
- Avalonia `Transitions`/`Animation`s, which do not obey freeze or dilation (see Non-Presto motion is out of scope).
- Plugging into the `avdt` tool.
- Break on event, loop a range, copy as code and frame history, left for a later version.

## Open items

- Untested: `UsePrestoDevTools` (DEVTOOLS-OVERLAY-008), whose `TopLevel` loaded class handler cannot be removed, so an in-suite test would attach every later window of the run.
