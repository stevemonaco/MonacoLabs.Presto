# Stagger from an element, a point or the end of a list, in XAML too

## Why

The most natural stagger in a UI starts at what the user touched: the other cards scatter away from the one that opened, a grid fills outward from today. Presto cannot say that yet, for three separate reasons the backlog lists:

- `[CORE-STAGGER]` A stagger origin is a named end, an index or a normalized grid position, never an element or a point.
- `[BRIDGE-PRESENCE]` (twice) An arrival batch does not know its total while it arrives (BRIDGE-PRESENCE-022), so `Center`, `Last`, grids and ranges come out wrong on an initial load. Exit batches know theirs, so a list can leave from its center but not enter from it. Tempo's heatmap computes each cell's distance in its view model instead.
- `[BRIDGE-RECIPES]` Recipe extensions take a `Stagger` step but no origin, so Storefront's center-out exit is a builder in code-behind (`StorefrontPage.CardExit`).

## What

**Two new origins.** `StaggerFrom.Target(object)` measures from a target's position, whether or not it is one of the animated ones, and `StaggerFrom.Point(x, y)` from a point in the same coordinates. Both need positions, so they turn `AutoGrid` on:

```csharp
tiles.Animate(Recipes.FadeOut().Delay(PrestoAvalonia.Stagger(40, new() { From = StaggerFrom.Target(opened) })));
```

**Arrivals that know their batch.** When an arrival's stagger depends on the whole group, the batch is resolved once the layout pass that formed it ends, in that pass's `LayoutUpdated`, before anything is drawn. Every member then gets its true index, the full target list and laid-out positions. Arrivals whose stagger counts up from the first one keep today's path unchanged.

**XAML.** The recipe extensions gain `From`, `Grid` and `AutoGrid` beside `Stagger`:

```xml
<ItemsControl presto:Presence.Arrive="{presto:Fade Stagger=30, From=Center}" />
<Border presto:Presence.Exit="{presto:Scale Stagger=25, From=Last, Grid='7,5'}" />
```

## Decisions

- **The origin is a value of `StaggerFrom`.** Reason: one parameter already answers "from where". Rejected: an `Origin` parameter beside `From`, which needs a rule for when both are set.
- **The core takes an `object`, measured by `Coordinates`.** Reason: the core knows no visuals, and the provider that measures targets can measure one more. An origin the provider cannot measure throws `ArgumentException` naming it. Rejected: falling back to the first target, which hides the mistake.
- **With a free origin, one step is the distance between neighbors, not to the origin.** Today the auto grid scales by the target nearest the origin, which works because the origin is a target or the box's corner. A point 1 DIP from a card would make every other card hundreds of steps away. So for `Point` and `Target` the unit is the distance from the target nearest the origin to its own nearest neighbor. Reason: on a grid that is the cell pitch, and it costs two passes over the targets. Rejected: the smallest distance among all pairs, quadratic in the targets.
- **A positional stagger measures again for each group.** The cached distances are kept per target list for `Point` and `Target`. Reason: the stagger's cache is keyed by count, so a shared builder would keep the first selected card's distances for every later one.
- **Arrivals replay at the end of the layout pass, not at the next tick.** Members are still created at attach, paused on their start values, so BRIDGE-PRESENCE-015 holds. In `LayoutUpdated` they are replaced by animations with the batch's final index and targets. Reason: BRIDGE-PRESENCE rejected deferring to the first engine tick because rows would draw a frame at rest; this path never leaves the start values, and `EnterOnShow` already plays from `LayoutUpdated` before the first draw (BRIDGE-PRESENCE-045). Rejected: predicting the total from `ItemsSource.Count`, wrong under virtualization and for panels.
- **Only staggers that need the group take the new path.** A plain `Presto.Stagger(30)` from `First` sees the same values either way. Reason: the common list pays nothing, and no existing arrival changes. The stagger reports this itself: an origin other than `First` or an index, a range, a grid, `Reversed`, `Ease` or an auto grid needs the group. A function value that reads `total` does not, and keeps seeing the arrivals so far, as documented today.
- **`StaggerFrom` gets a `Parse`.** It reads `First`, `Center`, `Last`, `Random`, an index or `x,y`. Reason: compiled XAML calls a static `Parse`, and the grammar mirrors the members. An element origin has no text form; XAML that needs one binds a builder.
- **`Motion.StaggerFrom` rejects positional origins.** Followers are ordered, not placed, so `Target` and `Point` throw where they are set. Reason: a setting without a meaning is rejected, not dropped.

## Spec changes

**CORE-STAGGER**
- -022 reworded to what the code does: the unit is the distance from the origin to the nearest target not on it (`Stagger.TryFillFromPositions`), not the closest pair of positions. Existing origins keep it.
- -024 extended with the two origins, and the unit rule for them added as its own requirement.
- -031 changed: for a positional origin the distances are kept per target list.
- Added: `Parse` and its errors; `Target` and `Point` imply `AutoGrid`; an unmeasurable origin throws.
- The edge case about shared staggers and auto grids is narrowed to the existing origins.

**BRIDGE-PRESENCE**
- -022 changed: "When an arrival's stagger depends on the group, the batch shall be resolved in the `LayoutUpdated` that ends the pass which formed it, each member playing with its index in the batch and the batch's members as its targets; otherwise a stagger shall see the arrivals so far as its total."
- Added: until then each member shall stand at its start values; a member that detaches first shall leave the batch, and the rest shall keep their order; the compositor path (-062) shall follow the same rule.
- Decision "Arrival batches … support order staggers only" rewritten as above.

**BRIDGE-MARKUP**
- -009 extended: `From`, `Grid` and `AutoGrid` shall be passed to the stagger. Added: setting any of them without `Stagger` shall throw `InvalidOperationException` from `ProvideValue`.

**BRIDGE-MOTION**: the rejection of positional origins.

## Tasks

1. **Spike.** A headless test and a Desktop frame capture of a 40-row initial load with `From = Last`, resolved in `LayoutUpdated`: no frame may show a row at rest or a jump. If one does, stop here and ship only the origins and the exit-side markup.
2. **Core origins.** `StaggerFrom.Target`, `Point`, `Parse`, the unit rule, the per-list cache. Tests in `StaggerTests`: a grid from a cell's own position equals `From = index`; a point near one target keeps the cell pitch; one stagger over two groups measures each; every existing test unchanged.
3. **Bridge measuring.** `PrestoAvalonia.Stagger` with an origin outside the targets and in another branch of the same window.
4. **Arrival batches.** Tests: `Center`, `Last`, a range, a grid and an auto grid on an initial load; rows added later; a member leaving before the pass ends; the compositor path; `Wait` holds; an allocation budget showing a plain stagger costs what it did.
5. **Markup.** The three settings, their errors, and a compiled-XAML test.
6. **Samples.** Storefront's exit moves to XAML and `CardExit` goes. Connected and Connected navigation scatter from the opened card. Tempo's heatmap drops the distance from `StatsViewModel`. The Stagger page gains a click-to-set origin. Visual check of each on Desktop.
7. **Docs.** `PublicAPI.Unshipped.txt`, the guide's Stagger and Presence sections, CHANGELOG.

## Open questions

None. Task 1 decides whether the arrival half ships, with the fallback stated there.
