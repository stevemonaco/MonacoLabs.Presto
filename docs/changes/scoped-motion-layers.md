# Motion layers that stay under sheets and modals

## Why

Presto draws several things outside the element they belong to: exit ghosts, the leaving characters of `MorphText`, shards and particles go in the window's overlay layer, and `MorphGlyphs`' pieces go in its adorner layer. Avalonia places both layers above all of the window's content. `Sheet` and `Modal` are part of that content, so motion on the page behind them draws on top of them. Tempo shows each case (backlog, "Tempo findings"):

- A compact Settings `Sheet` over a running countdown flashes the changed digits every second, through the sheet.
- A row that leaves behind a `Modal` draws over its scrim, and stays sharp over a modal's blur.
- A `MorphGlyphs` *inside* the sheet draws its pieces about 87 DIPs off while the sheet slides in, as the window's adorner layer does not yet see the sheet's motion.

Any app with a sheet and live content behind it will meet the first one, and it looks like a rendering bug.

## What

Avalonia 12.2 can nest these layers. `OverlayLayer.GetOverlayLayer` and `AdornerLayer.GetAdornerLayer` return the layers of the nearest `VisualLayerManager` above an element, and `VisualLayerManager.EnableOverlayLayer` is public. Presto already asks for the layer from the element, so most of the work is to put a manager in the right places and make Presto correct when it finds one.

**Sheets and modals carry their own layers.** `Sheet` and `Modal` host their content in a `VisualLayerManager` with both layers on. A ghost, shard or morph inside a sheet is drawn in the sheet: it slides and fades with it, and is off by nothing while it moves.

**A page can carry its own too.** An app wraps what lies *behind* its overlays, and motion there stays there, under the scrim and inside the blur:

```xml
<Panel>
    <VisualLayerManager EnableOverlayLayer="True">
        <local:Pages />
    </VisualLayerManager>
    <presto:Sheet … />
    <presto:Modal … />
</Panel>
```

**Presto is correct in a nested layer.** Ghosts are placed in the coordinates of the layer they stand in, so a layer that is moved or scaled carries them along. Particle recipes keep the window's layer, whichever element they start from.

What does not change: an app that nests no manager and uses no `Sheet` or `Modal` draws as before. Avalonia's popups, flyouts and tooltips use a layer of their own (`PopupOverlayLayer`) and stay above everything.

## Decisions

- **Use Avalonia's `VisualLayerManager`, not a Presto control.** Reason: it already does this, is public, and Avalonia's own adorners (focus rectangles, validation) gain the same fix. Rejected: a `MotionLayer` control or a `Presence.Layer` property naming a panel, which would only cover Presto's visuals and need a lookup of their own.
- **`Sheet` and `Modal` nest one by themselves; a page does not.** Reason: they own the panel their content sits in, and content that moves is exactly where the window's layer is wrong. The page behind belongs to the app, and a control cannot wrap its siblings. Rejected: having an open sheet or modal move itself into the overlay layer, which breaks its place in the app's tree, its styles and its data context.
- **Particles stay on the window.** Reason: confetti from a button in a sheet should fall over the whole window, and the recipes share one scene per window (BRIDGE-PARTICLES-017). An app that wants them inside a layer has the `into` canvas of [particle-effects-in-any-canvas](particle-effects-in-any-canvas.md). This needs a fix: `ParticleOverlay` is kept per window, but takes its layer from the first anchor, so a first burst from inside a sheet would place the window's canvas there and lose it with the sheet.
- **Ghosts of a leaving sheet's content leave with it.** A ghost in a sheet's layer is clipped by the sheet and hidden when it closes, and its exit then ends at once. Reason: a row should not outlive the surface it was on. Rejected: handing the ghosts to the window's layer as the sheet closes.
- **A manager counts as a single-child wrapper to `Presence`.** Its layers are extra visual children, which would stop the walk that classifies an arrival (BRIDGE-PRESENCE-006). Reason: whether some earlier ghost created a layer must not decide whether an element plays `Initial` or `Enter`.

## Spec changes

**ARCHITECTURE**: a project-wide decision, "Motion drawn outside its element uses the nearest layer", naming the exceptions (particles, DevTools, and carried drags if [carried-drags](carried-drags.md) lands).

**BRIDGE-PRESENCE-EXIT**
- -011 changed: the host is added to the overlay layer nearest the attachment point.
- Added: a ghost shall be placed, clipped and kept in step with a scroll in its layer's coordinates, so a render transform on or above the layer moves the ghost with it.
- Added: when a ghost's layer leaves the tree or is hidden, its exit shall complete and the ghost be dismissed (-047).
- -022 reworded for "no overlay layer above it or in its top level".

**BRIDGE-PRESENCE**
- -006 extended: the walk shall pass a `VisualLayerManager` by its `Child`, whatever layers it holds.

**BRIDGE-RECIPES**
- -076, -091 and -092: "the window's overlay layer" becomes "the nearest overlay layer". -041 already says "the surface's".
- The edge case on `MorphGlyphs` drawing over in-tree overlays is replaced by one saying how to avoid it.

**BRIDGE-PARTICLES**
- -017 clarified: the overlay is the top level's own, not one nested around the anchor.

**BRIDGE-SHEET**, **BRIDGE-MODAL**
- Added: the content shall be hosted under a `VisualLayerManager` with an adorner and an overlay layer, inside the part that moves.

## Tasks

1. **Check the premise first.** The lookup rules above were read from Avalonia 12.2.2's decompiled source, not run. In a headless test with a nested manager, check that a ghost and a morph land in the nested layer, that a sibling drawn after the manager covers them, and that a popup and a tooltip opened from inside still show above everything. If the last one fails, `Sheet` and `Modal` must not nest, and this proposal goes back to design.
2. **Layer coordinates.** `ExitGhost.Place` converts through the layer instead of subtracting an origin read once. The text ghosts and shards already use `TranslatePoint` to the layer. Tests: a ghost in a layer that is translated, scaled in a `Viewbox` or mid-slide stands on its element; a scroll moves it as before; existing ghost tests pass unchanged.
3. **Lifetime.** Tests: a layer that detaches or hides mid-exit dismisses its ghosts, disposes their bitmaps and releases a `PresenceMode.Wait`; a text morph under it completes (BRIDGE-RECIPES-096).
4. **Particles on the window.** `ParticleOverlay.For` takes the layer from the top level. Test: a first burst from inside a nested layer uses the window's, and still draws once that nested layer is gone.
5. **The classification walk.** Tests: content under a manager classifies the same before and after its layers exist, on load, on insert and on a second open.
6. **`Sheet` and `Modal`.** Tests: a row that leaves in an open sheet has its ghost inside it; the `Stepper` case, a `MorphGlyphs` during the slide-in, stays within 1 DIP of its block; focus trapping, dismissal, drags from inner scrollers, held exits and `Anchored` presentation pass their existing tests.
7. **Tempo.** Wrap the shell's pages, but not its sheets, toasts and modal. Visual check on Desktop in the compact layout: the countdown under the open Settings sheet, changing the focus minutes in it, swapping tag filters as the confirm dialog opens. DevTools screenshots are fine.
8. **Docs.** GUIDE, *Sheets and modals*: the wrapping pattern and when it is needed; the gallery shell does the same. CHANGELOG under Fixed.

Resolves the backlog's [BRIDGE-RECIPES] `MorphGlyphs` finding and [BRIDGE-PRESENCE-EXIT] ghost-layer finding. In the second, a leaving row still overlaps the rows easing into its gap; that half stays in the backlog.

## Open questions

- Settled by task 1: whether nesting is free of side effects for Avalonia's own popups, tooltips and text-selection handles.
