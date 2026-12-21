# List changes from markup

## Why

Removing a row from a list is the most common animated change in an app: the row folds away and the others close the gap. Presto has the parts (`Presence.Exit`, `Animate.ItemLayout`, staggers), but both samples that do it, Inbox and Activity feed, still need C# or a template trick. The backlog records five gaps:

- **No recipe folds a row up.** Each page builds its own `ScaleY(0).Opacity(0)`, matches it to `{presto:Reflow}` by hand and sets `RenderTransformOrigin="50%,0%"` on the row. Without that origin, the row folds into its middle and leaves a gap above.
- **The row that fills the bottom appears at once.** In a virtualized list, a removal realizes a new row at the bottom. It stands in its final slot from the first frame, under rows still easing up. Inbox hides this with `CacheLength`.
- **A bulk exit cannot start from a particular row in XAML.** `StaggerFrom.Target` has no text form, so Inbox archives from a click handler that swaps a `DynamicResource` around the command.
- **That target must be the right element.** Passing the item's container, the natural choice, throws, since only the element that leaves a ghost has a place (BRIDGE-PRESENCE-EXIT-056).
- **A `Panel` in a container's template silences `Presence.Enter`.** An inserted row's content classifies as `Initial` because the walk stops at the unloaded panel (BRIDGE-PRESENCE-007).

## What

After this change, the whole choreography is markup:

```xml
<ListBox ItemsSource="{Binding Messages}" presto:Animate.ItemLayout="{presto:Reflow}">
  <ListBox.ItemTemplate>
    <DataTemplate x:DataType="local:MessageViewModel">
      <Border presto:Presence.Enter="{presto:Fold}"
              presto:Presence.Exit="{presto:Fold Stagger=30, FromOrigin=True}"
              presto:Presence.IsOrigin="{Binding IsLastPicked}" />
    </DataTemplate>
  </ListBox.ItemTemplate>
</ListBox>
```

**`Recipes.Fold` and `FoldOut`, `{presto:Fold}`.** The element unfolds from an edge as it arrives and folds into it as it leaves, fading as it goes. The edge is the top unless `Edge` says otherwise. Duration and ease are those of `Reflow`, so the two stay in step by default. The element needs no `RenderTransformOrigin`.

**Rows realized by a removal ease in with the others.** When a change to the items makes the list realize a row it already had, that row starts as far from its slot as its neighbor moved, and eases with it.

**`Presence.IsOrigin` and `FromOrigin`.** An element marked `IsOrigin` is where a batch's stagger starts when its recipe asks for `FromOrigin`. With no marked element in the batch, the stagger starts from the first.

**A container counts as its content.** A `StaggerFrom.Target` that is the item container around a leaving element is where that element's ghost stands.

**A container's template does not decide the moment.** `Presence` classifies an item's content by the list, whatever panels the container's template holds.

What does not change: scrolling still eases nothing, an added row is still its `Presence.Enter`'s business, and recipes keep their defaults.

## Decisions

- **`Fold` moves the element instead of setting its origin.** It animates `ScaleY` together with a `Y` offset of the element's height times the distance between its origin and the edge. Both are linear in the same eased progress, so the edge stays exactly still. Reason: a recipe cannot set `RenderTransformOrigin`, and the compositor cannot animate it (the `KenBurns`-style loops already say so), while scale and translation both run there. Rejected: a documented requirement to set the origin, which is the mistake this removes.
- **The name is `Fold`, with an exit form `FoldOut`.** Reason: it follows `Scale`/`ScaleOut` and `Blur`/`BlurOut`. Rejected: `Collapse`, which in Avalonia suggests `IsVisible` or an `Expander` and reads badly for an entrance.
- **`FoldOut` lasts `Medium`, where other exits last `Short`.** Reason: it exists to match the reflow beside it. A shorter fold would leave a gap for the rows to close, a longer one would overlap them.
- **A realized row borrows its neighbor's move.** The neighbor is the nearest container before it that was realized in the previous pass, or else the nearest after it. Reason: in a removal, everything below the gap moves by the same distance, so the neighbor's move is exactly where the new row would have come from, and no size of an unrealized row has to be guessed. Rejected: starting every new row one viewport down, which moves faster than its neighbors; asking for a larger `CacheLength`, which costs rows on every list to help one case.
- **The origin is a flag on the element.** Reason: the view model knows which item is the origin, and a flag binds in the item template. `Modal.IsOrigin` set the pattern. Rejected: a text form for `StaggerFrom.Target`, since markup cannot name a row in a list; taking the pressed element, since a bulk action is usually pressed on a toolbar.
- **`FromOrigin` is a separate property of the extensions.** Reason: `StaggerFrom` is a core type, and an origin found through an attached property exists only in the bridge. Setting both throws.
- **The walk skips a container's template only.** It goes from the content straight to its item container, and applies its usual rule from there. Reason: the container's template is the theme's business, and Semi's and an app's own should classify alike. A panel in the *item* template still groups what is inside it, as now.

## Spec changes

**BRIDGE-RECIPES**
- Added: `Fold(edge, …)` shall animate `ScaleY` (or `ScaleX` for `Left` and `Right`) from 0 and `Opacity` from 0, with an offset that keeps `edge` (default `Top`) still at every progress, whatever the element's `RenderTransformOrigin`; `FoldOut` shall animate to them. Both last `Tokens.Medium` with `Tokens.Ease`, `Reflow`'s defaults.
- -020 covers `FoldOut`'s reduced form; `Fold`'s is the entrance fade.
- Added: both shall pass `CanAnimateOnCompositor`.

**BRIDGE-MARKUP**
- Added: `{presto:Fold}` shall provide `Fold` or `FoldOut`, with `Edge`.
- Added: with `FromOrigin`, the delay shall stagger from the batch's `Presence.IsOrigin` element; without `Stagger`, or together with `StaggerFrom`, `ProvideValue` shall throw `InvalidOperationException`.
- New type owned: `FoldExtension`.

**BRIDGE-PRESENCE**
- Added: `Presence.IsOrigin` on a member of an arrival or exit batch, read as the member arrives or leaves, shall make it the batch's origin; with several, the last in batch order shall win; with none, the first member shall be the origin.
- -006 and -007 changed: from (in) an item container's template, the walk shall continue at the container itself.

**BRIDGE-PRESENCE-EXIT**
- -056 extended: an origin that is the item container of an element that leaves in the batch shall also be where that element's ghost stands.

**BRIDGE-DECLLAYOUT**
- Added: when a layout pass with an item change pending realizes a container for an item that was already in the list, and a container realized in the pass before it has moved, the new container shall ease from its slot offset by that move, with the list's `ItemLayout`.
- -013 restricted to containers that rule does not cover. -018 and -019 unchanged: a scrolled or anchored pass eases nothing.

## Tasks

1. **`Fold` and `FoldOut`.** Tests: the chosen edge stays within 0.1 DIP throughout, on both threads, with a centered and with a top origin; a ghost folds the same; reduced forms only fade; with `Reflow` below it, the gap between the folding row and the next stays under 1 DIP at every sampled progress.
2. **`{presto:Fold}`.** Tests: entrance and exit forms, `Edge`, use in a style `Setter` with `Out`.
3. **Rows realized by a change.** Tests: removing one row, several rows and rows of two heights each bring the new bottom rows up with their neighbors; removing at the end of the list, where the offset is clamped and rows realize at the top; a recycled container starts from its new place, not its old one; a wheel scroll and an anchored insert still ease nothing; a pass with no surviving neighbor only records.
4. **`IsOrigin`, `FromOrigin` and container origins.** Tests: an exit batch spreads from the marked row in both directions; the mark is read when the row leaves, though the view model clears it in the same command; no mark starts at the first; a container as `StaggerFrom.Target` no longer throws; both properties set throws.
5. **The walk.** Tests: an inserted row under a container template with a `Panel` and with a `Grid` plays `Enter`; an initial load is still `Initial`; a realized row is still a realization; the existing `PresenceLifecycleTests` pass unchanged.
6. **AOT probe.** Add `{presto:Fold}` and `Presence.IsOrigin` in compiled XAML.
7. **Samples.** Inbox: `{presto:Fold}` in place of `InboxMotion.Collapse`, no `ArchiveOutward` handler, no `CacheLength`. Activity feed uses `{presto:Fold}` for its exit. Visual check on Desktop, with rows removed from the top, middle and end and in bulk, at `--motion full` and `reduced`.
8. **Docs.** GUIDE: a "Rows that come and go" example in *Lifecycle animations* that puts the parts together, and the recipe table. `PublicAPI.Unshipped.txt`, `llms.txt`, CHANGELOG.

Resolves these Inbox findings in the backlog: the folding recipe, the row realized at the bottom, both `StaggerFrom.Target` lines and the `Panel` in a container template.

## Open questions

None.
