# Release fixes and effect lengths

## Why

Before 0.5.0 ships, two groups of backlog items are worth closing.

**Bugs that ordinary markup reaches.**
- A hover can throw: entering a brush `Motion` state over an image brush throws from the input handler (BRIDGE-MOTION open item).
- A held exit played back on the UI thread rests at the wrong place (BRIDGE-PRESENCE). This undercuts `PrestoAvalonia.Thread`, which is new in this release.
- A spurious mixing warning teaches users to ignore a real one (BRIDGE-THREAD).
- Two leaks: BRIDGE-PULL and CORE-SCOPE.

**Effects that are new in this release but don't know their own length.** `hold` and `timeline.AddEffect` are new in 0.5.0, yet:
- `Shatter`, `Disintegrate` and `Assemble` take no duration, so the Kinetic poster reserves lengths it measured by playing them.
- `Shatter`'s shards vanish about a third of the way through their flight.
- `Burst` never leaves an anchor wider than about 120 DIP.
- `MorphGlyphs` cuts off a wide glyph morphing into a narrow one.

## What

**Fixes**
1. Entering a brush state over an image, visual or drawing base brush shows the state's brush at once, on either thread, without throwing. This mirrors what returning to rest already does (BRIDGE-MOTION-078). Other properties of the state tween as before.
2. A played-back exit over a completed arrival rests where the arrival ended, on both threads and for every property the arrival animates.
3. A `Draggable` that resets or reverts with its axes already at 0 writes nothing. Reverting an undragged card beside an `AnimateLayout` move logs no mixing warning.
4. A `PullToRefresh` detached mid-refresh unregisters from the reduced-motion signal and stops its spin. Re-attached while still refreshing, it registers again and follows the current flag.
5. A library revertible revived after a prune joins its scope again, as a core timer does: `CompositorAnimation`, `TextSplitter` (via `Refresh`), `Draggable.Enable` and `Transformable.Enable`.

**Effect lengths**
6. `Shatter` takes a `duration`. `Scatter` (and `Gather`, which mirrors it) fades its `Opacity` with a monotone ease over the whole flight, so the shards stay visible until they land.
7. `Disintegrate` takes a `duration`, honored exactly.
8. `Assemble` takes a `duration`, honored exactly through a deadline. Without one it settles by threshold, as today.
9. `Burst` starts its sparks at the anchor's edge and takes a `distance`, measured from that edge. `{presto:Burst}` gets `Distance`.
10. `MorphGlyphs` turns off the block's `ClipToBounds` while it morphs, as a split block does.

**What does not change**
- Thread choice for motion states: `PreferCompositor` still falls back to the UI thread for an undecodable base.
- The mixing warning's rule (BRIDGE-THREAD-049).
- `AddEffect`'s signature.
- `MorphGlyphs`' length (`Tokens.Long`).

## Decisions

**Undecodable base brush: snap rather than fade.**
- Entering plays the state's brush as a from-to of the same value, so the state's timing, `End`, orchestration (BRIDGE-MOTION-080) and settling stay normal.
- A looping brush state entered from such a base holds its target and does not loop.
- Reason: the entry runs in an input handler with no caller to catch a throw, as the return does (the decision behind 078). There is nothing to blend from: Avalonia has no composition tile brush, and tweening from transparent would punch a hole to the backdrop for the whole tween.
- Rejected:
  - Fading from transparent.
  - Dropping the `Decodes(Rest(…))` fallback in `Unfit` and `DriversFit`. Possible once both directions are safe, but the compositor compiler also checks the seeded start when a `From` is given. That's a separate change.

**Played-back exit: a hand-over on the UI thread too.**
- When a played-back exit ends over a completed UI-thread arrival, the tracker reads the drawn value of every property the arrival animated, reverts the exit and the arrival, and sets the values that differ. The compositor path already does this through `CompositorScratch.HandOver`.
- Reason: a UI-thread revert can't restore the arrival. Replace composition overrode the arrival's tween when the exit was built. A transform shorthand reverts to identity (BRIDGE-TRANSFORMS-016), and a plain property reverts to the first original the shared `AnimatedValue` holds.
- Rejected: limiting parity to the properties the compositor carries (X, Y, Rotate, the scales, Opacity, brushes). Width or an effect would still be lost.

**Reset skips axes already at 0.**
- `Reset`, and with it `Revert`, still updates the destination and snapped values but writes an axis only when it doesn't already read 0.
- `MapTo` axes that read NaN (`Canvas.Left`) are still written.
- Reason: the 0 write creates a transform only for `Revert` to drop it, and that creation is what trips BRIDGE-THREAD-049.
- Rejected: exempting identity writes from the warning. The shorthand would then be included silently, and a later real write would never warn.

**A detached `PullToRefresh` follows nothing.**
- Detach unregisters and stops the spin. Attach while refreshing re-registers, applies the current flag and restarts the spin.
- Reason: `ReducedMotionFollowers` holds strong delegates. Its own doc says it never roots a detached control, and triggers and states already register only while attached (BRIDGE-REDUCED-045).

**Revived library revertibles rejoin through one hook.**
- `Scope.MarkPruned` keeps the prune mark of every non-core `IReleasable` in a `ConditionalWeakTable`.
- An internal `Scope.Revived(IRevertible)` looks the mark up and calls `Rejoin`. Each revive site calls it on one line.
- The core's generation rule applies unchanged, so a scope reverted or refreshed in between doesn't take the revertible back.
- `LayoutTransition` keeps its displacement rule.
- Reason: this reverses the CORE-SCOPE decision "Bridge revertibles that come back are live again but not re-registered". That decision rejected carrying a `PruneMark` field in every bridge type; a side table costs no field and covers every type, including future ones.

**Effect durations.**
- `duration` is an optional parameter. On `Shatter` it goes before `hold`, as on `WriteIn`.
- Shipped signatures (`Disintegrate`, `Assemble`, `Burst`, `Prebuilt.Particles.Burst`) change with `*REMOVED*` lines and regenerated compatibility suppressions, as this release already did for `Shatter`, `WriteIn` and `MorphGlyphs`. Breaking changes between previews are allowed (ARCHITECTURE decisions).
- Rejected: overloads. RS0026 is suppressed, but the repo's precedent is one optional parameter.

**`Scatter`'s opacity gets its own ease.**
- `Opacity` tweens over the full duration with `Tokens.Ease`, while the motion keeps `Tokens.EmphasizedEase`. `Gather` mirrors it.
- Reason: under `OutBack(1.7)` the eased opacity reaches 0 at about 37% of the span and then overshoots below it. Under `MotionTokens.Expressive` (an elastic ease) it blinks back in. Either way, the visible part of a shatter isn't its length.
- Rejected: only adding a duration. The poster's Break would still look lopsided forwards and backwards.

**`Disintegrate` keeps its travel distance.**
- A given `duration` scales the drift by `2·Tokens.Long / duration`, so a short dust flies as far, only faster.
- Reason: `duration` should change pace, not shape.

**`Assemble` meets its duration through a deadline.**
- The formation's spring is time-scaled to `duration − FadeTime`, keeping its damping ratio.
- At that deadline, any particle not yet settled snaps home and the settle runs. The fade then takes the last `FadeTime`.
- A `duration` at or below `FadeTime` (300 ms) throws `ArgumentOutOfRangeException`.
- Reason: the threshold settle can't be time-scaled exactly. Its velocity threshold, token-dependent start offsets and frame stepping all break scaling, so only a deadline makes the length exact.

**`Burst` starts at the edge.**
- Sparks start on the anchor's perimeter, read through `TransformToVisual` to the overlay (so a Viewbox counts), aimed outward. They travel `distance` (default 58 DIP) beyond it, with speed derived from the drag and the mean lifetime.
- Each spark is emitted as its own one-particle play with its own origin, all in the bridge, so the core emitter doesn't change.
- Reason: a distance alone still starts at the center, so on a large anchor the sparks spend their flight hidden under it.
- Rejected: a ring spawn mode on the core `EmitterParams`. It's additive and could come later.

**`MorphGlyphs` unclips the block, not the adorner layer.**
- The block's `ClipToBounds` is set false at `Animation` priority for the morph and restored on completion (or on revert when held).
- The adorner layer keeps its own clip, so what clips the block still clips the pieces.
- Reason: the existing decision rejected `AdornerLayer.IsClipEnabled` false because a morph in a scrolled list would draw outside the list. The block's own clip is the only one in the way.

## Spec changes

**BRIDGE-MOTION** (`motion-states.md`)
- Add: "When a brush property's drawn value is a brush that cannot be tweened from (an image, visual or drawing brush) as its state is entered, the state's brush shall show at once, on either thread, without throwing, while the state's other properties tween."
- Widen the decision at "A base that has become an undecodable brush shows at once" to cover entering.
- Delete the open item.

**BRIDGE-PRESENCE** (`presence.md`)
- Rewrite 068: once played back, an exit over a completed arrival shall rest where the arrival ended, on either thread, for every property the arrival animated, until the arrival is reverted.
- Delete the edge case recording the UI-thread difference, and the matching split for states.
- Add a decision for the UI-thread hand-over.

**BRIDGE-DRAGGABLE** (`draggable.md`)
- Reword 057: Reset writes each axis that doesn't already read 0.
- Add: a reset or revert that leaves no transform logs no BRIDGE-THREAD-049 warning.

**BRIDGE-PULL** (`pull-to-refresh.md`)
- Add: detached mid-refresh, the control shall unregister from `ReducedMotionChanged` and stop its spin; attached again while refreshing, it shall register again and follow the current flag.
- Amend the "Threading and lifetime" line.

**CORE-SCOPE** (`scope-and-defaults.md`)
- Extend 052 to library revertibles revived after a prune.
- Delete the edge case "A bridge revertible dropped by a prune and then used again is not registered again".
- Rewrite the decision "Bridge revertibles that come back…" as above.

**BRIDGE-RECIPES** (`recipes.md`)
- 070: `Scatter` and `Gather` fade `Opacity` with `Tokens.Ease` over their whole duration.
- 092: `Shatter` scatters over `duration` (default `Tokens.Medium`).
- 128: the pieces are clipped by what clips the block, not by the block. The block's `ClipToBounds` is off while it morphs.

**BRIDGE-PARTICLES** (`particles.md`)
- 043: `Disintegrate` over `duration` (default `2·Tokens.Long`), drift scaled to keep its travel.
- 044: `Assemble` with a `duration` meets it by deadline, and a `duration` ≤ `FadeTime` throws. Without one, the threshold rule stands.
- 024 and 052: the edge start, `distance` and `{presto:Burst Distance=…}`.

**BRIDGE-RECIPES-MEDIA** (`recipes-media.md`)
- 009: sparks start at the anchor's edge and travel `distance` beyond it.

**ARCHITECTURE** provenance needs no change.

## Tasks

1. **Brush state entry** (`MotionTracker.Enter`). Theory over UIThread/PreferCompositor in `MotionThreadTests`, e.g. `EnteringABrushStateOverABaseThatCannotBeTweenedShowsItsBrushAtOnce`:
   - Cover an image set before `SetStates` (fallback path) and after it.
   - Check the state's brush at once while `X` tweens, the image back on leaving, and nothing left behind.
2. **UI-thread hand-over** (`Presence.Tracker.Revert`).
   - Add an `AnimationThread` axis to `PresenceThreadTests.AHideShownAgainRestsWhereTheArrivalEndedAndCanBeHiddenAgain`, plus a `Width` case.
   - Add a shown-again-within-the-delay case beside `PresenceVisibilityTests.ShownAgainMidExitPlaysBackFromWhereItStands`.
3. **Draggable reset** (`Draggable.Reset`).
   - `DraggableTests.RevertingAnUndraggedTargetBesideALayoutMoveLogsNoMix`: `LogSink` on `Animations`, set up as in `CompositorRegistryTests`.
   - A drag in the same setup still warns once.
4. **PullToRefresh lifetime.** `PullToRefreshTests.DetachingMidRefreshUnregistersAndReattachingFollowsTheFlagAgain`, through `Followers(engine)`.
5. **Scope revive hook** (core `Scope`, plus the four revive sites).
   - `ScopePruningTests.ABridgeRevertibleRevivedAfterAPruneIsRevertedByItsScope`: a theory over splitter `Refresh`, draggable and transformable `Enable`, and glyph compositor `Resume`.
   - A case with a scope `Revert` in between, which must not re-register.
6. **`Scatter`/`Gather` opacity and `Shatter(duration)`.**
   - Extend `RecipeTests.ScatterEndsEachElementWithinItsDistanceAndSpin` with an opacity that stays above 0 until the end.
   - Add `ShatterTests` for the duration.
7. **`Disintegrate(duration)` and `Assemble(duration)`.**
   - `ParticleFormationTests`: exact length, the travel kept, and a straggler snapped at the deadline.
   - The `ArgumentOutOfRangeException` case.
   - `TimelineEffectTests` with the new lengths.
8. **`Burst` edge start and `distance`** (`Prebuilt/Particles.cs`, `Recipes.cs`, `BurstExtension`).
   - `ParticleRecipeTests`: sparks leave a 200 DIP anchor and start on its edge inside a `Viewbox`.
   - Markup test for `Distance`.
9. **`MorphGlyphs` unclip.** `GlyphRecipeTests`: an auto-width `H` → `I` whose ink passes the block's right edge, while an ancestor's clip still holds. Restored after completion and after a held revert.
10. **Public API.** Update `PublicAPI.Unshipped.txt` (`*REMOVED*` lines for the shipped signatures) and regenerate `CompatibilitySuppressions.xml` with `-p:ApiCompatGenerateSuppressionFile=true`. Add CHANGELOG entries.
11. **Kinetic poster** (`KineticPosterPage.axaml.cs`).
    - Pass durations to `Shatter`, `Disintegrate` and `Assemble`, and drop the measured `AddEffect` lengths.
    - `KineticPosterPageTests` stay green.
    - Visual check on Desktop: Break looks the same forwards and backwards.
12. **Stickers** (`Showcase/Sticker.cs`). Replace the 14 hand-tweened ellipses with `Recipes.Burst(…, distance: …)`. `StickersPageTests` stay green; visual check that the grand sticker's sparks clear its disc.
13. **Visual checks on Desktop.**
    - Hover a brush state over an image brush (add one to the Motion states reference page if none exists).
    - On the Board page, leave with DevTools logging and confirm no mixing warning.

## Open questions

None. The defaults in Decisions stand unless changed before implementation:
- Snapping rather than fading for an undecodable base.
- `Burst` starting at the edge, which also lengthens the default reach of a small anchor's sparks by its radius.
- `Assemble` throwing on a duration ≤ 300 ms.
