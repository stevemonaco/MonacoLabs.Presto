# Lantern lake: a showcase page for `Composition.Offset`

## Why

`Composition.Offset` landed in 0.7.0 (CORE-COMPOSITION-049 to -055) with no page of its own. The tween-start-values change showed it as a hop on the Interruption lab's Additive puck. That pane already compares three takeover modes, and a second idea on it made it harder to read, so the hop was taken out and the backlog gained a `[SAMPLE]` line for a page of its own. This proposal is that page.

What Offset is for is easiest to see on something that already moves and keeps moving: a layered effect added to an element that has its own motion opinions. The effect need not know where the element is, and once it is done the element is back where its own motion puts it. The page should make that visible at a glance, not just possible to infer.

## What

A new showcase page, **Lantern lake** (`--page lantern-lake`), beside the Interruption lab in the showcase list.

**The scene:**
- **Water.** A night lake fills a stage about 520 DIP tall: a vertical gradient from `Palette.Background` to `Palette.AccentDeep`. A few faint horizontal shimmer lines slide slowly across it, on a plain looping animation of their own.
- **Lanterns.** About 48 paper lanterns float on it. Each is a rounded `Border` (wider at the bottom) filled with an `Amber`-to-`Coral` gradient, with a dark cap and a soft radial halo behind it.
- **Depth.** Lanterns higher on the stage are smaller and dimmer (scale 0.6 to 1.15), so the lake reads as receding.
- **Reflections.** Under each lantern a squashed glow pool on the water follows its X and dims when the lantern rises.
- **Positioning.** Every lantern sits at `Canvas.Left`/`Top` 0 and is placed by its transform's `X`/`Y`, so its home and all of its motion share the same additive groups.

**Own motion (`Additive`, the lanterns' opinions):**
- **Formation.** Each lantern's home comes from a formation through an `Additive` move of `X`/`Y`. The first formation is placed at once.
- **Living loops.** Each lantern has four looping `Additive` tweens, all `Alternate` on `InOutSine`, each with its own randomized duration and phase:
  - a bob on `Y` (±4–7 px over 1.6–2.6 s);
  - a drift on `X` (±10–18 px over 5–9 s);
  - a sway on `Rotate` (±4° over 2–3 s);
  - a flicker on the halo's `Opacity`.
- **Formation picker.** A segmented control switches between **Scatter**, **River**, **Ring** and **Heart**. A switch is an `Additive` retarget of every home, staggered, over 1.4 s on `InOutCubic`. The loops never stop. Each lantern carries its bob and sway to the new home.

**Your touch (`Offset`, layered on top):**
- **Tap the water → ripple.**
  - Two concentric rings expand from the tap and fade, on plain animations of their own.
  - Each lantern within reach gets one `Offset` animation, delayed by its distance from the tap divided by a wave speed of about 0.6 px/ms. The distance is measured from where the lantern is drawn at that moment, drift included.
  - The animation is keyframes that end at 0:
    - `Y` rises, overshoots and settles;
    - `X` pushes away from the tap and comes back;
    - `Rotate` tilts away and comes back;
    - the lantern's fill color brightens toward white and back;
    - the glow pool's `Opacity` dips and comes back.
  - Every amount falls off with distance.
  - The lanterns keep bobbing, drifting and swaying throughout, and settle back onto their own motion when the wave has passed.
- **Gust button → wind from the left.** A sweep ordered by X pushes each lantern right with `X` keyframes `[+40, 0]` and leans it over with `Rotate` keyframes `[+12°, 0]`, while the flicker brightens. A second gust during the first stacks on it.
- **Drag across the water → stir.**
  - Lanterns near the pointer are nudged along the drag. Each nudge is a single-keyframe `Offset` of `X`/`Y`: the drag's step times a falloff, 500 ms on `OutCubic`.
  - A single-keyframe offset leaves its amount in the property (CORE-COMPOSITION-053). So stirred lanterns stay where you pushed them, still bobbing there.
  - Nudges are sent once per 6 DIP of pointer travel.
  - A press that moves less than 6 DIP before release is a tap.
- **Formation switch after a stir.** An `Additive` retarget makes its `To` the group's new base (CORE-COMPOSITION-021). Stirred lanterns therefore fly to their new homes exactly, and the stir is forgotten.
- **Formation switch during a ripple or gust.** The amounts still in flight stay on top (CORE-COMPOSITION-052), and the wave finishes on the moving lanterns.

**Show own motion (a toggle, off by default):**
- **Ghosts.** Each lantern gets a ghost: a faint dashed outline that receives the same `Additive` formation moves and loops (the same parameters and the same random draws) but never an offset.
- **What it shows.** The ghost is where the lantern's own motion alone would put it:
  - during a ripple or gust the lantern leaves its ghost and comes back onto it;
  - after a stir it stays apart from its ghost, bobbing beside it, until the next formation switch brings both home together.
- **Line.** A hairline joins each lantern to its ghost while they are more than 1 DIP apart.

**Layout and text:**
- **Title.** "Layer motion on things that already move."
- **Legend.** Two rows of chips above the stage:
  - **Own motion · Additive:** bob, drift, sway, flicker, formation.
  - **Your touch · Offset:** ripple, gust, stir.
- **Captions.** One caption line per gesture.
- **Code panel.** It prints four snippets: `LakeOwnMotion`, `LakeRipple`, `LakeStir` and `LakeFormation`.
- **Reset.** A Reset button reverts the page's `Scope` and builds the lake again in the Scatter formation.

**Reduced motion:**
- **Opt-in.** The page sets `FollowsReducedMotion`, so a flip with the page open rebuilds it in the other form.
- **Reduced form:**
  - the lanterns hold still, with no loops;
  - a tap draws one ring that fades in place and brightens the lanterns in reach, with no movement;
  - Gust brightens the lanterns left to right, with no movement;
  - a stir places its amount at once through `Presto.Set` with `Offset`;
  - a formation switch lands at once.

**What does not change:** the library. The Interruption lab stays as it is after the hop's removal.

## Decisions

**Own motion is `Additive`; touch is `Offset`.**
- Reason: an offset layers on the additive group, not on a `Replace` tween beneath (CORE-COMPOSITION-055). This split is the pattern an app would use. The legend names both modes, so the page teaches which mode goes where.
- Rejected:
  - Loops on `Offset` too, which blurs "opinion" and "touch" into one mode.
  - Own motion on `Replace`, which an offset would truncate. That is the failure the page exists to avoid.

**Home and motion share the transform's `X`/`Y`.**
- Reason: one additive group per axis holds the home, the drift and every offset. That gives the formation retarget the base semantics the stir relies on, and needs no layout pass per frame.
- Rejected: placing homes with `Canvas.Left`/`Top`. That means a layout pass per frame during a formation switch, and an offset on the transform would never meet the home's move.

**The ripple measures distance where each lantern is drawn, through a delay delegate.**
- Reason: a lantern's place changes every frame. `PrestoAvalonia.Stagger` measures layout positions, which are all at 0 here.
- Rejected: `StaggerFrom.At` over the homes, which starts the wave from where lanterns would be, not where they are.

**The ripple is one `Presto.Animate` over every lantern in reach, with function-based delays and amounts.**
- Reason: one call reads as one wave in the snippet and is one animation for the engine. Rapid taps add one animation each, not one per lantern.
- Rejected: an animation per lantern per tap.

**A stir uses single-keyframe offsets, so it stays; a formation switch forgets it.**
- Reason: these two gestures show the other half of Offset's semantics (CORE-COMPOSITION-053 and -021) with no explanation needed. Ripples and gusts return to 0, and a stir does not.

**Ghosts are a second set of elements on the same additive parameters.**
- Reason: no public API reads a group's base and deltas apart from the offsets, and the sample should not reach into internals. A twin on the same parameters and random draws is exact for as long as it gets no offsets.
- Rejected: an internal accessor for the group sum.

**Lanterns are controls on the UI thread, not particles.**
- Reason: `Composition` is a UI-thread feature, and `PreferCompositor` plays it on the UI thread anyway (GUIDE, composition section). 48 lanterns with ghosts are well inside the UI thread's budget, and each lantern stays an ordinary element a test can read.
- Rejected: a `CompositorCanvas` particle scene, which has no composition modes.

**No comparison toggle with `Replace`.**
- Reason: the Interruption lab already compares modes. This page shows one idea, and the ghosts show the contrast the toggle would have (the lantern leaving its own motion and coming back).

## Spec changes

None in the library specs. The page uses CORE-COMPOSITION as specified.

- **ARCHITECTURE §5, Gallery:** the decisions above, worded as the Arena ones are ("Lantern lake's own motion is `Additive` and touch is `Offset`", the shared transform group, the ghosts, controls over particles).
- **GUIDE.md:** the composition paragraph (the `Offset` examples) gains a sentence pointing to the gallery's Lantern lake page.
- **BACKLOG.md:** close the `[SAMPLE]` "A page of its own for `Composition.Offset`" line.

## Tasks

1. **Scene and own motion.**
   - Add `Showcase/Pages/LanternLakePage.axaml(.cs)` with the water, the lanterns, the halos and the glow pools.
   - Add the four formations, computed from the stage size and seeded, so the same lantern takes the same spot.
   - Add the `Additive` loops and the formation picker.
   - Register the page in `MainViewModel` after the Interruption lab, with a description in the house style.
   - Add the `LakeOwnMotion` and `LakeFormation` snippets.
   - Tests in `tests/PrestoGallery.Tests/LanternLakePageTests.cs`:
     - every lantern moves over a second of frames;
     - a formation switch lands each lantern at its new home plus its loops, within the bob and drift amplitudes.
2. **Ripple.**
   - Add the rings and the one-call `Offset` ripple with distance delays and falloff.
   - Check that an `Offset` on the lantern's fill composes on the bridge's brush color. If it does not, brighten through the halo's `Opacity` instead and add a backlog line for the gap.
   - Add the `LakeRipple` snippet.
   - Tests, against the ghosts:
     - a lantern near a tap is lifted more than 10 DIP above its ghost at the wave's peak, and lies within 0.5 DIP of its ghost after the wave, while the ghost has moved in between;
     - nearer lanterns start before farther ones;
     - lanterns out of reach do not move off their ghosts.
3. **Gust and stir.**
   - Add the Gust button, the stir on drag with tap-versus-drag at 6 DIP, and the `LakeStir` snippet.
   - Tests:
     - gust leans the lanterns in order of X and returns them onto their ghosts;
     - a stir leaves the lanterns it touched apart from their ghosts by the nudge, with their `Y` still changing over frames, and leaves the others on their ghosts;
     - a formation switch after a stir brings every lantern back onto its ghost;
     - a formation switch during a ripple ends with each lantern on its ghost once both have finished (CORE-COMPOSITION-052).
4. **Show own motion and Reset.**
   - Add the ghost toggle and the hairlines, and Reset.
   - Tests:
     - with the toggle off, no ghost is visible;
     - Reset leaves every lantern on its ghost in Scatter, with no offsets in flight.
5. **Reduced motion.**
   - Add the reduced form and `FollowsReducedMotion`.
   - Tests:
     - under reduced motion, positions hold over frames;
     - a tap changes no position but brightens the lanterns in reach;
     - a formation switch lands within one frame;
     - flipping the flag with the page open swaps forms.
6. **Visual check on Desktop** (`-- --page lantern-lake`), in both themes:
   - the lake reads as receding;
   - a ripple's wave visibly travels outward and the lanterns settle back onto their bob, with no snap;
   - gusts stack;
   - Heart and Ring are recognizable;
   - the ghost toggle makes the layering obvious.

   Tapping and the buttons work through DevTools. Dragging (stir) is left for a check by hand.

   Also run `samples/PrestoGallery/aot-smoke.ps1` over the page in a NativeAOT publish.
7. **Docs.** Add the GUIDE sentence, add the decisions to ARCHITECTURE §5's Gallery section, and close the backlog line.

## Open questions

- None.
