---
id: BRIDGE-SKELETON
title: Skeletons
package: MonacoLabs.Presto.Avalonia.Controls
namespaces:
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto.Avalonia.Controls/Skeleton.cs
  - MonacoLabs.Presto.Avalonia.Controls/SkeletonSpan.cs
types:
  - Skeleton
tests:
  - SkeletonTests
upstream: []
depends:
  - BRIDGE-RECIPES
  - BRIDGE-THREAD
  - BRIDGE-REDUCED
  - CORE-COLORS
---

# Skeletons

## Purpose

The attached properties of `Skeleton` turn a layout of plain controls into a loading skeleton. A container with `IsActive` true is a span, and one band of light sweeps every `IsBone` control below it together, on the render thread, so the skeleton still moves while the UI thread parses the response it stands in for.

## Requirements

### The sweep

- **BRIDGE-SKELETON-001** — While a control's `IsActive` is true and it is attached, every attached descendant with `IsBone` true and no nearer active span shall sweep under one compositor animation, the `Sheen` recipe with its defaults (BRIDGE-RECIPES-132).
  - Tests: `SkeletonTests.OneAnimationOnTheCompositorSweepsEveryBoneOfTheSpanAndNoneOutsideIt`, `SkeletonTests.AStyleSetterMakesBones`
- **BRIDGE-SKELETON-002** — The band shall travel over the span's bounds, and each bone's gradient points shall be the band's in the bone's own coordinates, so that one band crosses the span at one speed and angle, also over a bone under a translated or scaled parent.
  - Tests: `SkeletonTests.EveryBoneShowsItsPartOfOneBandAlsoUnderATranslatedAndScaledParent`, `SkeletonTests.TheBandIsDrawnAcrossTheBonesAsOneLight`
- **BRIDGE-SKELETON-003** — A bone shall animate `Fill` when it is a `Shape`, otherwise `Background`.
  - Tests: `SkeletonTests.OneAnimationOnTheCompositorSweepsEveryBoneOfTheSpanAndNoneOutsideIt`
- **BRIDGE-SKELETON-004** — `Highlight`, when set on the span, shall be the highlight color; otherwise the highlight is each bone's own color raised by 0.06 in OKLCH lightness, clamped to the gamut.
  - Tests: `SkeletonTests.HighlightOverridesTheDerivedColor`
- **BRIDGE-SKELETON-005** — A bone whose fill is not a solid color brush shall sweep from gray (BRIDGE-RECIPES-133), a bone with neither `Background` nor `Fill` shall be left alone, and either shall log one warning per bone in Avalonia's `Animations` area.
  - Tests: `SkeletonTests.ABoneWithoutASolidFillSweepsFromGrayAndWarnsOnce`
- **BRIDGE-SKELETON-006** — While the UI thread is blocked, a span shall keep sweeping where the render loop has its own thread.
  - Tests: manual — sweep a span on Desktop and block the UI thread for 2 s: the band keeps crossing the bones

### Rebuilding

- **BRIDGE-SKELETON-007** — When a bone joins a running span, or layout changes the span's size or a bone's place in it, the span shall rebuild its animation over its current bones, each from its own brush, and continue from the same position within the period, with no frame of the bare bones between, also when every bone was replaced at once.
  - Tests: `SkeletonTests.ABoneAddedMidSweepJoinsInPhase`, `SkeletonTests.ReplacingEveryBoneInOnePassKeepsThePhase`, `SkeletonTests.AResizeRebuildsOnceAFrameAndKeepsThePhase`, `SkeletonTests.AMovedBoneRebuildsAndAResizedOneDoesNot`, `SkeletonTests.TheBandIsDrawnAcrossTheBonesAsOneLight`
- **BRIDGE-SKELETON-008** — The span shall rebuild at most once per frame; a change after that frame's rebuild shall be taken up by the next frame.
  - Tests: `SkeletonTests.TwoBonesJoiningInOneFrameCauseOneRebuild`, `SkeletonTests.AResizeRebuildsOnceAFrameAndKeepsThePhase`

### Leaving

- **BRIDGE-SKELETON-009** — When `IsActive` becomes false or the span detaches, every bone shall revert to its own brush at once (BRIDGE-THREAD-044), and the span shall sweep again when it is turned on or attached again.
  - Tests: `SkeletonTests.TurningTheSpanOffOrDetachingItRevertsEveryBoneAndItStartsAgain`
- **BRIDGE-SKELETON-010** — When a bone detaches or its `IsBone` becomes false, it shall revert alone, the others sweeping on undisturbed.
  - Tests: `SkeletonTests.ABoneThatLeavesRevertsAloneWithoutTouchingItsNeighbors`
- **BRIDGE-SKELETON-011** — When a span inside another turns on, it shall take over the bones below it, and when it turns off, they shall join the outer span in phase.
  - Tests: `SkeletonTests.ABoneBelongsToItsNearestActiveSpan`

### Accessibility

- **BRIDGE-SKELETON-013** — Neither the bones, when they are plain borders or shapes, nor the light crossing them shall add an element to the automation tree.
  - Tests: `SkeletonTests.TheBonesAndTheirLightAddNothingToTheAutomationTree`

## Invariants

- A span's animation belongs to no scope, not even one that is running while the span is turned on or laid out. Tests: `SkeletonTests.AScopeItIsTurnedOnInDoesNotRevertIt`
- A detached span holds no static reference, handler or animation. Tests: `SkeletonTests.ADetachedSpanCanBeCollected`

## Edge cases

- A place is read when layout runs: a render transform that changes between layout passes leaves the bones under it a little off until the next one.
- A bone under a parent scaled unevenly or skewed shows the band leaning by a different angle.
- Scrolling bones inside a span moves them in it, so it rebuilds each frame; put the span on the scrolled content to avoid that.
- A bone's own brush changed while it sweeps shows at the next rebuild.
- An `ItemsControl` that lays bones out is still an empty, unnamed list in the automation tree; the app takes it out with `AutomationProperties.AccessibilityView="Raw"`.
- A resized bone needs no rebuild, as the points do not depend on its size.
- Under reduced motion, a bone whose own `Presence.Exit` took its opacity while the span stayed active does not pulse again until the next rebuild; fade the bones' layout instead.

## Threading and lifetime

UI thread only; the sweep plays on the render thread (BRIDGE-THREAD). The animation lives from the first layout pass after the span is turned on and attached until it is turned off or detached.

## Reduced motion

- **BRIDGE-SKELETON-012** — While `ReducedMotion` is set, the span shall play the `Loading` opacity pulse (BRIDGE-RECIPES-030) on all its bones in phase, and when the flag changes it shall switch form, starting that form anew.
  - Tests: `SkeletonTests.ReducedMotionPulsesTheBonesInPhaseAndTheFormFollowsTheFlag`

## Allocation

Not on the tick path: a span compares its bones' places after each layout pass, and a rebuild compiles one mirror and one brush per bone.

## Provenance

No upstream counterpart.

## Decisions

- **The span owns one sweep, rebuilt at its current phase.** A rebuild makes a paused animation, seeks it to where the old one stood (BRIDGE-THREAD-034) and plays it. Reason: the phase comes from one animation, not from attach times, so bones that arrive late cannot drift. Rejected: phasing each bone's own sheen with a per-target delay, where a bone one frame late waits a whole period and resizes go stale.
- **A rebuild runs as a layout pass ends.** Turning a span or bone on asks for a pass. Reason: every place is known by then, and brushes set there are drawn in the same frame. Rejected: rebuilding just before the commit, where a new brush is drawn a frame late and the mirror loses that frame each time.
- **A leaving bone does not rebuild the sweep.** Reason: the others' points do not depend on it, and it needs its own brush back before anything else animates it.
- **The sweep never falls back to the UI thread.** It always plays through the compositor. Reason: `Sheen` and its reduced form have a counterpart there for every bone, where `PreferCompositor` would take a whole span to the UI thread for one bone with an image brush.
- **There is no skeleton-to-content presenter.** The swap is `Presence.ExitOnHide` on the skeleton and `Presence.EnterOnShow` on the content, both bound to one flag. Reason: a presenter would have to choose a choreography that apps want to own. Rejected: an `IsLoading` presenter control.
- **`Skeleton` has its own spec.** Reason: the span is lifecycle and phase machinery with its own tests, while `Sheen` is a builder like the other `Loading` recipes. Rejected: adding it to BRIDGE-RECIPES.

## Non-goals

- Drawing bones, or deriving them from the content they stand in for: an app lays out its own.

## Open items

None.
