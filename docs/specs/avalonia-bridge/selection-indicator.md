---
id: BRIDGE-SELECTION
title: Selection indicator
package: MonacoLabs.Presto.Avalonia.Controls
namespaces:
  - MonacoLabs.Presto
sources:
  - MonacoLabs.Presto.Avalonia.Controls/Selection.cs
  - MonacoLabs.Presto.Avalonia.Controls/SelectionIndicatorMode.cs
  - MonacoLabs.Presto.Avalonia.Controls/ChildHost.cs
  - MonacoLabs.Presto.Avalonia/Compositor/LayoutMotion.cs
types:
  - Selection
  - SelectionIndicatorMode
tests:
  - SelectionIndicatorTests
upstream: []
depends:
  - CORE-ANIMATION
  - CORE-BUILDER
  - CORE-SPRING
  - CORE-REDUCED
  - BRIDGE-INIT
  - BRIDGE-TOKENS
---

# Selection indicator

## Purpose

One indicator per list, a pill behind the selected item (`Fill`) or a bar along its edge (`Underline`), that glides to each new selection. It is set with attached properties on a `SelectingItemsControl` (`ListBox`, `TabStrip`, a `TabControl`'s headers) or a `TreeView`, and lives inside the list's `ItemsPresenter`, so it scrolls with the items and outlasts their virtualization. The glide is a plain core animation (CORE-ANIMATION) over the indicator's four edges; its timing defaults come from BRIDGE-TOKENS.

## Requirements

### Lifetime

- **BRIDGE-SELECTION-001** — When `Indicator` is set to a template, the list shall build the template once and track its selection with the built control as the indicator.
  - Tests: `SelectionIndicatorTests.FillCoversTheItem`
- **BRIDGE-SELECTION-002** (inherited) — When `Indicator` changes, the list shall cancel the old indicator's glide, remove it from the presenter and build the new template; a null template, or one whose `Build` returns null, shall leave no indicator.
  - Tests: `SelectionIndicatorTests.ReplacingTheTemplateSwapsTheIndicatorAndANullTemplateOrBuildLeavesNone`
- **BRIDGE-SELECTION-003** (inherited) — While in design mode, setting `Indicator` shall do nothing.
  - Tests: `SelectionIndicatorTests.InDesignModeSettingTheIndicatorDoesNothing`
- **BRIDGE-SELECTION-035** — When `Indicator` is set to a template that builds an indicator outside design mode, `Selection` shall ensure the bridge is initialized (`PrestoAvalonia.EnsureInitialized`, BRIDGE-INIT) before attaching its tracker.
  - Tests: `SelectionIndicatorTests.SelectionInitializesBridgeOnFirstUse`, `SelectionIndicatorTests.InDesignModeSettingTheIndicatorDoesNothing`
- **BRIDGE-SELECTION-004** — The indicator shall be a visual and logical child of the list's `ItemsPresenter`, inserted behind the items panel, and shall not be hit-testable.
  - Tests: `SelectionIndicatorTests.TheIndicatorLivesInThePresenterBehindThePanelAndIsNotHitTestable`
- **BRIDGE-SELECTION-005** — When the list's presenter is replaced or rebuilds its panel and drops the indicator, the indicator shall be re-inserted on the next `LayoutUpdated`.
  - Tests: `SelectionIndicatorTests.ANewPresenterOrPanelTakesTheIndicatorBackOnTheNextLayout`
- **BRIDGE-SELECTION-006** (inherited) — While the list has no presenter, the indicator shall not be placed.
  - Tests: `SelectionIndicatorTests.WithoutAPresenterTheIndicatorIsNotPlaced`
- **BRIDGE-SELECTION-007** (inherited) — When the list leaves the visual tree, it shall cancel the running glide and forget the indicator's placement, so the next placement snaps.
  - Tests: `SelectionIndicatorTests.LeavingTheTreeCancelsTheGlideAndTheNextPlacementSnaps`

### Placement

- **BRIDGE-SELECTION-008** — The indicator shall be placed on the selected container's rect, measured in the presenter's coordinates from the container's parent, so a render transform on the container does not move it, and under either `FlowDirection` of the presenter and its panel.
  - Tests: `SelectionIndicatorTests.FillCoversTheItem`, `SelectionIndicatorTests.ItCoversTheItemUnlessClippedUnderEitherFlowDirection`
- **BRIDGE-SELECTION-009** — On a `SelectingItemsControl`, the selected container shall be `ContainerFromIndex(SelectedIndex)`; on a `TreeView`, it shall be the selected item's `TreeViewItem`'s `PART_LayoutRoot` part, or the `TreeViewItem` itself when it has none.
  - Tests: `SelectionIndicatorTests.CollapsingATreeViewSectionHidesItAndExpandingPlacesItWithoutEasing`
- **BRIDGE-SELECTION-010** — In `Fill` mode, the indicator shall be arranged over the whole selected rect, inset by its own `Margin`.
  - Tests: `SelectionIndicatorTests.FillCoversTheItem`
- **BRIDGE-SELECTION-011** — In `Underline` mode in a horizontal list, the indicator shall be a bar along the item's bottom edge, as wide as the item and as tall as the indicator's desired height.
  - Tests: `SelectionIndicatorTests.AHorizontalListsUnderlineIsABarAlongTheItemsBottomEdge`
- **BRIDGE-SELECTION-012** — In `Underline` mode in a vertical list, the indicator shall be a bar along the item's left edge, as tall as the item and as wide as the indicator's desired width, with its `Margin` insetting it.
  - Tests: `SelectionIndicatorTests.AVerticalListsUnderlineRunsDownTheItemsLeftEdgeInsetByItsMargin`
- **BRIDGE-SELECTION-013** (inherited) — A list shall count as horizontal when its items panel is a `StackPanel`, `VirtualizingStackPanel` or `WrapPanel` with horizontal `Orientation`; every other panel shall count as vertical.
  - Tests: `SelectionIndicatorTests.AHorizontalListsUnderlineIsABarAlongTheItemsBottomEdge`, `SelectionIndicatorTests.AVerticalListsUnderlineRunsDownTheItemsLeftEdgeInsetByItsMargin`
- **BRIDGE-SELECTION-014** — The indicator shall be re-placed on every `LayoutUpdated` of the list, and a placement equal to the current one while the indicator is shown shall do nothing.
  - Tests: `SelectionIndicatorTests.ItSnapsWhenTheSelectedItemMovesOnAResize`

### Hiding

- **BRIDGE-SELECTION-015** — When nothing is selected, the indicator shall be hidden.
  - Tests: `SelectionIndicatorTests.ItHidesWhenNothingIsSelected`
- **BRIDGE-SELECTION-016** — While the selected container is not realized, the indicator shall be hidden.
  - Tests: `SelectionIndicatorTests.ItHidesWhenTheSelectedContainerIsVirtualizedAway`
- **BRIDGE-SELECTION-017** — While the selected container is not effectively visible, or its far (right or bottom) edge, in the coordinates of a clipping ancestor between it and the presenter, lies more than 0.5 DIP outside that ancestor, the indicator shall be hidden.
  - Tests: `SelectionIndicatorTests.CollapsingATreeViewSectionHidesItAndExpandingPlacesItWithoutEasing`, `SelectionIndicatorTests.ItCoversTheItemUnlessClippedUnderEitherFlowDirection`
- **BRIDGE-SELECTION-018** — When the indicator hides, its running glide shall be canceled.
  - Tests: `SelectionIndicatorTests.HidingCancelsTheRunningGlide`
- **BRIDGE-SELECTION-019** (inherited) — When a list's control is not a `SelectingItemsControl` or a `TreeView`, the indicator shall stay hidden.
  - Tests: `SelectionIndicatorTests.AListThatIsNeitherSelectingNorATreeKeepsTheIndicatorHidden`

### Glide and snap

- **BRIDGE-SELECTION-020** — When the list raises `SelectionChanged` as its own source and the indicator is already shown, the indicator shall glide from where it stands to the new item's rect.
  - Tests: `SelectionIndicatorTests.ItGlidesToANewSelectionOverTime`
- **BRIDGE-SELECTION-021** (inherited) — A `SelectionChanged` event bubbling from a nested selecting control shall be ignored.
  - Tests: `SelectionIndicatorTests.ASelectionChangeBubblingFromANestedListDoesNotMoveTheIndicator`
- **BRIDGE-SELECTION-022** — When the selected rect changes for any reason other than a selection change (a resize, a scroll into view, a `TreeView` section expanding), the indicator shall snap to it without easing, canceling any running glide.
  - Tests: `SelectionIndicatorTests.ItSnapsWhenTheSelectedItemMovesOnAResize`, `SelectionIndicatorTests.ItSnapsOntoASelectionScrolledIntoView`, `SelectionIndicatorTests.CollapsingATreeViewSectionHidesItAndExpandingPlacesItWithoutEasing`, `SelectionIndicatorTests.AResizeMidGlideLandsOnTheRowsNewRectAtOnce`
- **BRIDGE-SELECTION-023** (inherited) — When the indicator is hidden at a selection change, the next placement shall snap rather than glide.
  - Tests: `SelectionIndicatorTests.ASelectionMadeWhileHiddenSnaps`
- **BRIDGE-SELECTION-024** (inherited) — When a glide starts while another is running, the running glide shall be canceled and the new one shall start from the indicator's current edges.
  - Tests: `SelectionIndicatorTests.ANewGlideTakesOverFromWhereTheRunningOneHasGot`
- **BRIDGE-SELECTION-036** — Each frame of a glide shall arrange the indicator at the glide's current edges without invalidating layout.
  - Tests: `SelectionIndicatorTests.AGlideFrameMovesTheIndicatorWithoutInvalidatingLayout`
- **BRIDGE-SELECTION-025** — While `Motion` is null, the glide shall last `Recipes.Tokens.Medium` and ease with `Recipes.Tokens.Ease`, read at the selection change.
  - Tests: `SelectionIndicatorTests.ItGlidesToANewSelectionOverTime`
- **BRIDGE-SELECTION-026** — When `Motion` is set, the glide shall take its `Duration` (or `Presto.Defaults.Duration` when it has none), its `Delay` and its `Ease` (or `Tokens.Ease` when it has none).
  - Tests: `SelectionIndicatorTests.AMotionSetsTheGlidesDurationDelayAndEase`
- **BRIDGE-SELECTION-027** — When the glide's ease is a spring, the glide shall last the spring's settling duration instead of the motion's duration.
  - Tests: `SelectionIndicatorTests.ASpringGlideLastsTheSpringsSettlingDuration`
- **BRIDGE-SELECTION-028** — When `Motion` is set to a builder that animates any property, `X`, `Y` and `Scale` included, or sets anything a layout transition cannot honor (keyframes, loop, alternate, reversed, autoplay, frame rate, playback rate or ease, composition, modifier, id, priority, any callback, a per-target duration or delay), setting it shall throw `NotSupportedException`.
  - Tests: `SelectionIndicatorTests.AMotionWithMoreThanTimingAndEaseThrowsWhenSet`

### Stretch

- **BRIDGE-SELECTION-029** — While `Stretch` is true and the glide travels along the list's axis, the leading edge's progress shall be `sin(tπ/2)` and the trailing edge's `1 − cos(tπ/2)`, each then put through the glide's ease, so the indicator widens mid-glide and lands on the new item's rect.
  - Tests: `SelectionIndicatorTests.AStretchingIndicatorsLeadingEdgeRunsAheadOfItsTrailingEdge`
- **BRIDGE-SELECTION-030** — The leading edge shall be the edge facing the direction of travel (right or bottom when moving forward, left or top when moving back); the cross-axis edges shall use the plain ease.
  - Tests: `SelectionIndicatorTests.AStretchingIndicatorsLeadingEdgeRunsAheadOfItsTrailingEdge`
- **BRIDGE-SELECTION-031** (inherited) — When the glide's centers coincide along the list's axis, `Stretch` shall have no effect.
  - Tests: `SelectionIndicatorTests.StretchHasNoEffectWhenTheCentersCoincideAlongTheAxis`

### Reduced motion

- **BRIDGE-SELECTION-032** — While `Presto.Defaults.ReducedMotion` is true at a selection change, the indicator shall be placed on the new item at once.
  - Tests: `SelectionIndicatorTests.UnderReducedMotionANewSelectionIsPlacedAtOnce`

### Accessibility

- **BRIDGE-SELECTION-037** — The indicator and its layer shall add no element to the automation tree, at rest or as it glides, and the list's items and selection shall read as they do without it.
  - Tests: `SelectionIndicatorTests.TheIndicatorAddsNothingToTheAutomationTree`

### Defaults

- **BRIDGE-SELECTION-033** (inherited) — When `IndicatorMode` is not set, the indicator shall be placed in `Fill` mode.
  - Tests: `SelectionIndicatorTests.WithoutAModeTheIndicatorFillsTheItem`
- **BRIDGE-SELECTION-034** (inherited) — When `Stretch` is not set, every edge of the glide shall use the plain ease.
  - Tests: `SelectionIndicatorTests.WithoutStretchEveryEdgeGlidesOnThePlainEase`

## Invariants

- At most one indicator per list, and it is never one of the items panel's children.
- After every layout pass the indicator is either hidden or arranged at the selected container's current rect (or the glide's current frame towards it).
- Only a selection change animates; every other change of slot lands at once.

## Edge cases

- A `VirtualizingStackPanel` keeps a `ListBox`'s selected container realized as its tab-once element, so scrolling the selection away hides the indicator only once that element moves elsewhere.
- A `TreeView`'s selected row is resolved once per selection change and reused for later layouts until the next one.
- `Underline` thickness is the indicator's `DesiredSize` measured at infinity, so a margin on the thickness axis adds to it.
- The clip check looks only at the container's far edges, so a container clipped at its near (left or top) edge still shows the indicator.
- A placement made while handling `LayoutUpdated` lands in the following layout pass.

## Threading and lifetime

- UI thread only. The tracker hooks the list's `SelectionChanged`, `LayoutUpdated` and `DetachedFromVisualTree` and unhooks them when `Indicator` changes; the glide runs on `Engine.Current`.

## Reduced motion

- Read at each selection change: the indicator lands on the new item at once. Snaps are unaffected (they never animate).

## Allocation

- Not on the tick path beyond the glide's own animation, whose frames arrange the indicator alone and queue no layout pass (BRIDGE-SELECTION-036); a placement allocates nothing on the steady `LayoutUpdated` path except the `TreeView` part lookup after a selection change.

## Provenance

- No upstream counterpart.

## Decisions

- **One indicator per list, in the items presenter.** `Selection.Indicator` builds one indicator, inserted behind the panel as a child of the list's `ItemsPresenter` through `UnsafeAccessor` and re-inserted when the panel rebuilds, placed from the selected container's slot on every `LayoutUpdated`; only a selection change glides, any other slot change snaps, and it hides while the container is unrealized, not effectively visible or clipped by an ancestor. Reason: it scrolls with the items and outlives recycled containers; the panel's children belong to the item generator by index, and child visuals or adorners would draw over the items. Rejected: a `Connected` key on a per-item element shown only when selected, which needs a per-item hide, pays an element per item and loses its source on recycle.
- **`Stretch` follows Material's elastic tab indicator.** The leading edge runs ahead and the trailing edge follows on the elastic interpolator. Reason: not recorded. Rejected: the earlier two-step reach-and-contract stretch.
- **`Motion` takes timing and ease only, validated where it is set.** A builder with any property, the layout parser's ease-only `X`, `Y` and `Scale` included, or any other setting throws `NotSupportedException` when assigned; the default glide reads the current `Recipes.Tokens`, so a replaced token set changes it. Reason: the glide has no per-axis eases to give those properties, so accepting and ignoring them hid the mistake, and an exception from the `SelectionChanged` handler points nowhere near it. `Animate.Layout` and `Connected` keep their per-axis eases.
- **The clip check is the far edge, with 0.5 DIP tolerance.** The indicator hides only when the container's right or bottom edge lies more than 0.5 DIP outside a clipping ancestor below the presenter. Reason: a folding section clips from its far edge, which is what the check exists for, and the tolerance absorbs layout rounding; a container clipped at its near edge still shows the indicator. The edge is that of the container's mapped box, since the far corner of a mirrored container is a near one in its ancestor.
- **A glide frame arranges the indicator directly.** The glide's render calls `Arrange` on the indicator with the current edges instead of invalidating its layer. Reason: an invalidated layer queued a layout pass per frame, whose `LayoutUpdated` looked the selected row up, walked its clipping ancestors and translated its rect only to find it unmoved; an arrange outside a pass applies the indicator's `Margin` and bounds as one inside does, and a pass with any other cause still re-places the indicator, so a resize or scroll during a glide snaps as before. Rejected: keeping the invalidation and skipping the placement while gliding, which misses a resize during the glide.
- **`Selection.Indicator` self-initializes the bridge.** When `HandleIndicatorChanged` builds an indicator outside design mode, it calls `PrestoAvalonia.EnsureInitialized()` before attaching the tracker. Reason: `Selection` drives glides through `Presto.Animate`, so attaching `Selection.Indicator` before `UsePresto()` otherwise lacks the bridge frame source and hooks.
- **Hosting a child has a class of its own.** `ChildHost` adds a control to another's visual and logical children, checking each list on its own, and takes it out of both; `Selection`, `SubmitButton` and `SwipeTracker` go through it. Reason: a re-applied template clears the visual children but not the logical ones, so a layer added again without the check would become a second logical child.

## Non-goals

- A per-item `Connected` element shown only while selected (see Decisions: one indicator per list, in the items presenter).
- Squash or differing per-edge durations (the Liquid sample's pill stays sample code).
- Selection inside lists that are neither `SelectingItemsControl` nor `TreeView`.

## Open items

- BRIDGE-SELECTION-004 calls the indicator a child of the `ItemsPresenter`, but it is the child of a private layer that is the presenter's child (behind the panel, not hit-testable); the requirement's wording should say which.
