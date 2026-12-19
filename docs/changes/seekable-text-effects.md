# Text effects and particles that work inside a timeline

## Why

Presto's most striking text effects cannot be part of a sequence. `WriteIn`, `Shatter` and `MorphGlyphs` tear down their pieces when they complete, so a timeline that has played past one cannot seek back into it. `Assemble` and `Disintegrate` are not timeline children at all. The workarounds are already in the repo:

- **Kinetic poem** rebuilds `WriteIn`'s trace and `Shatter`'s shards by hand, about 40 lines, with comments saying why.
- **Glyph lab** rebuilds `WriteIn` a third time because it cannot trace all letters at once.
- **Tempo's intro** starts `Assemble` from a `Timeline.Call`, which follows neither the timeline's pause nor its `Complete()`. Skipping the intro cancels the effect, which leaves the wordmark at `Opacity` 0, so the skip then sets it back to 1 itself.

Backlog items: `[BRIDGE-PARTICLES]` under Tempo findings, and BRIDGE-RECIPES' open items on `WriteIn` and `Shatter`.

## What

**Held recipes.** `WriteIn`, `Shatter` and `MorphGlyphs` take `hold: true`. A held effect keeps its pieces when it completes and gives the block back only when it is reverted, so its timeline can be sought, reversed and synced into another for as long as it lives:

```csharp
timeline.Sync(Recipes.WriteIn(title, hold: true), "ink")
        .Sync(Recipes.Shatter(title2, hold: true), "break");
```

**`WriteIn` takes a `step`**, the stagger between letters; 0 traces them all at once.

**`ParticleEffect.Complete()`** finishes an effect at its end state: `Assemble` leaves the block shown, `Disintegrate` leaves it hidden, and the emitters simply end.

**`timeline.AddEffect(() => Recipes.Assemble(title), position)`** plays an effect as part of the timeline. Crossing the position forward starts it, pausing and resuming the timeline pauses and resumes it, completing the timeline or seeking past it completes it, and seeking back before it undoes it.

## Decisions

- **Holding is a parameter, not the new default.** Reason: the recipes end as plain text on purpose, since outline pieces draw unhinted and are not selectable (BRIDGE-RECIPES, "The glyph recipes end as plain text"). A one-off effect should still clean up after itself.
- **A held effect is owned by its timeline.** `Revert` on it, on its scope, or the block leaving the tree gives the block back; completion does not. Reason: something must end it, and those are the ways every other Presto object ends.
- **`Timeline.Sync` is how it joins a sequence.** Reason: it already drives a paused timer's `CurrentTime` in both directions, so nothing new is needed in the core. `Sync` does not own what it drives, so reverting the outer timeline does not revert the held one. Both register with the ambient scope, which does.
- **A second effect on a held block reverts the first.** Today's rule completes a running one (BRIDGE-RECIPES-089), but completing a held effect does not release the block. Reason: one split per block is still the limit. A sequence that plays two effects on one word uses two blocks, as Kinetic poem does.
- **`MorphText` is left out.** Reason: its ghosts and its width hold span two texts, and no sample needs to seek it. It can follow the same pattern later.
- **Particles are played by a timeline, never sought by one.** Seeking into the middle of an effect shows its end state. Reason: the simulation steps by elapsed time and has no position for a given moment (BRIDGE-PARTICLES, "Particles are not seekable"). Showing the end state keeps the sequence around it right. Rejected: re-simulating from the start on every seek, which costs a full run per scrubbed frame.
- **`AddEffect` takes a factory.** Reason: an effect starts when it is created, so the timeline must create it, and again after a seek back. The block's `Opacity` from before the first start is restored when the playhead returns before it.
- **The effect takes no room on the timeline unless a duration is given.** Reason: a formation ends when its springs settle, which is not known up front. An optional `duration` reserves space, so what follows can be placed after it.
- **`Complete` on an emitter equals `Cancel`.** Reason: confetti's end state is no confetti.

## Spec changes

**BRIDGE-RECIPES**
- -084, -088 and -092 limited to effects that are not held.
- Added: with `hold`, the effect shall keep its pieces, shards and width when its timeline completes in either direction, draw any progress it is sought to, and release everything when it is reverted or its block leaves the visual tree.
- -083 extended with `step`, default `Tokens.StaggerStep`; a `step` of 0 shall trace every letter together.
- -089 and -093 extended: an effect on a block with a held one shall revert the held one first.
- -090 and -094: a held effect's reduced form shall be held too.
- Two of the three open items are closed. The shard-count item stays.

**BRIDGE-PARTICLES**
- Added: `Complete()` shall remove the effect's particles, complete `Then()` and leave `Assemble`'s block at `Opacity` 1 and `Disintegrate`'s at 0; on a completed effect it shall do nothing.
- Added: the `AddEffect` behavior above, one requirement for each of start, pause, resume, complete, seek past, seek back and revert.
- The non-goal "Seeking or reversing emitted particles" stands.

**CORE-TIMELINE**: an internal hook that reports a child's crossing, pause and resume, only if `Call`'s crossing rules (-028 to -030) are not enough. Task 1 decides.

## Tasks

1. **Spike.** A `Timer` child standing in for an effect: do its callbacks report start, pause, resume, completion and backward crossing when its timeline is paused, sought, looped and completed? List what the core has to add.
2. **Held `WriteIn` and `step`.** Tests: complete, seek to the middle, to 0 and forward again, comparing frames with a first pass; revert mid-way; the block leaving the tree; a re-layout while held.
3. **Held `Shatter` and `MorphGlyphs`.** The same, with an emoji in the text so the snapshot path is covered, and no bitmap left after a revert.
4. **`ParticleEffect.Complete`.** Tests for each recipe, before the first frame and after completion.
5. **`AddEffect`.** Tests: each transition above, reduced motion, a looping timeline, a timeline reverted mid-effect.
6. **Samples.** Kinetic poem drops its hand-rolled trace and shards. Glyph lab drops `TraceAtOnce`. Tempo's intro uses `AddEffect`, and the skip is `Complete()` alone. Frames before and after are compared on Desktop, since none of the three should look different.
7. **Docs.** `PublicAPI.Unshipped.txt`, the guide's Text and Particles sections, CHANGELOG.

## Open questions

None. Task 1 decides the core hook.
