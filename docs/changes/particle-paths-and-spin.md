# Particle paths that loop, spin over life, and the Particles page under a reduced-motion flip

## Why

Three backlog items about particles, two in the core and one on the gallery's Particles page:
- **Paths run once.** An `EmitterPath` moves the origin from one end to the other, then stays there. The page's two sparklers fake laps with a path a million laps long and an ease that wraps. The aqua one writes its lap out of that ease, on the render thread, so the amber one can start a quarter lap ahead when it is restarted. A page timer cannot stand in: it runs apart from the scene's clock.
- **Spin is constant.** Each particle draws a spin rate at birth and keeps it. Confetti and leaves that slow as they settle cannot be described. 0.6.0 added curves through stops (`ParticleCurve.Through`) for size, opacity and color, and spin is the one per-particle rate left without one.
- **The Particles page ignores a flip of reduced motion.** Turn it on with the page open, and the flame, smoke and blend effects run on until the page is opened again.

What the investigation of the third item found:
- **Mostly a sample bug.** The flame, smoke, glows, comet and sparklers all start through `CompositorCanvas.Emit`. `Emit` is exempt from reduced motion by a recorded decision (BRIDGE-PARTICLES-075, "Reduced motion emits nothing; hand-built scenes are exempt"): the app decides what is left of its own drawing. The page reads the flag once, in `OnAttached`, and never again.
- **Also a library gap.** The board's and the badges' sparkles come from `Recipes.Sparkles`, which reads the flag only when called (BRIDGE-PARTICLES-025). A `Sparkles` effect never ends by itself, so once started it sparkles for as long as the page is open. Infinite motion that ignores the flag is the failure BRIDGE-REDUCED's "Persistent motion follows a flag change" decision exists to prevent.
- **One more sample bug.** The board's card drifts on a looping `Animate` with no reduced form, so it drifts under reduced motion too.

## What

**Looping paths (core):**
- **`EmitterPath.Loop`** (new, a `LoopCount`, init-only beside the positional parameters) laps the path. `true` laps forever, and a count adds that many laps, as `Loop` does for timers. Each lap runs the path from start to end in `Duration`, shaped by `Ease`.
- **`EmitterPath.Offset`** (new, ms, default 0) is where the path's clock starts. `Offset = Duration / 4` starts a quarter of the way into the path, or into the first lap.
- **Emission.** With `Along` and no `Duration`, emission lasts until the path's clock reaches its end: after the last lap, or until `Stop` when the path laps forever. An `Offset` shortens it by that much.
- **Seams.** On a closed path, a lap's end meets the next lap's start (CORE-MOTIONPATH-006), so nothing shows. On an open path, the origin jumps back to the start, and so do the particles attached to it. A spawn's inherited velocity counts the move along the path, not the jump.
- **`ParticleSystem.PathTime`** (new, read on the render thread as `Live` is) is the path's clock: `Offset` plus the time stepped since `Start`, counting on through the laps. The lap's progress is `PathTime % Duration`.

**Starting in step (bridge):**
- **The parameter.** `CompositorCanvas.Emit(parameters, origin, inStepWith)` and its list overload take an optional `ParticleEffect`.
- **What it does.** Each new system that rides a path starts its clock at the `PathTime` of `inStepWith`'s first system that rides a path, plus its own `Offset`. Both are read in the same render-thread job, so the two ride exactly in step, however long the first has been flying.
- **Nothing to follow.** Given an effect that is complete or has no system on a path, the clock starts at `Offset`.
- **Another canvas.** Given an effect of another canvas, `Emit` throws `ArgumentException`.

**Spin over life (core):**
- **`EmitterParams.SpinOverLife`** (new, a `ParticleCurve`, unset by default) scales each particle's drawn spin rate by the curve at its age. `new(1, 0, Eases.OutQuad)` spins down to a stop, and `new(1, -1)` turns back the other way.
- **How a step turns.** The rate is sampled at the particle's age halfway through the step. That is exact for a linear segment, so a two-stop linear curve turns the same at any step size.
- **What a renderer sees.** `ParticleState.Spin` stays the rate drawn at birth, and `Rotation` carries the result.

**Sparkles follow a flip of reduced motion (bridge):**
- **On a flip.** When `ReducedMotion` is set on the engine a running `Sparkles` effect was created on, the effect stops as by `Stop()`. Its live particles finish their short lives, `Then()` completes once they have, and nothing plays on the anchor.
- **Clearing the flag.** A stopped effect does not start again. The caller that wants it back calls `Sparkles` again.
- **Registration.** The effect is registered for the signal only while it runs, through the existing `ReducedMotionFollowers`.
- **Finite recipes.** `Confetti`, `Burst`, `Disintegrate` and `Assemble` finish in the form they started with (BRIDGE-REDUCED-044).

**The Particles page:**
- **The sparklers.** The million-lap ease and the lap shared through `Volatile` go. Both sparklers ride `new EmitterPath(Eight, LapTime) { Loop = true }`, the amber one with `Offset = LapTime / 4`. Every restart of the amber one, from the slider or a release, emits `inStepWith` the aqua effect.
- **Replaying on a flip.** `ShowcasePage` gains an opt-in, `FollowsReducedMotion`. While the page is attached, a `ReducedMotionChanged` of `Presto.Engine` reverts the page's `Scope` and runs `OnAttached` again, as a detach and an attach would. It also invalidates the page's measure, so placements made through `PrestoAvalonia.AfterArrange` (from `bridge-conveniences.md`, which lands first) run again. The Particles page opts in, so a flip swaps every effect for its still picture or pulse, and back.
- **The card.** The board's card drift gets a `WhenReduced` that holds it still.
- **The playground.** A "Spin over life" picker (Constant, Settles, Reverses) feeds `SpinOverLife` into the printed `EmitterParams`.

**What does not change:**
- `Emit` and `Launch` stay exempt from reduced motion.
- A path without `Loop` and `Offset` moves exactly as today, and `Start` still starts its clock over.
- Particle drawing and the scene's per-frame allocation budgets.
- `MoveTo` still leaves systems on a path alone.

## Decisions

**A path loops through a `LoopCount`, not a flag.**
- Reason: a comet that flies two laps and lands is as natural as an endless orbit, and `LoopCount` is how every other Presto clock counts repeats, `true` included.
- Rejected:
  - A `bool`, which leaves the finite case to a timer outside the scene's clock.
  - `Alternate`. No sample asks for it, and a path that should come back can be drawn closed or there and back.

**`Loop` and `Offset` are init-only properties, not positional parameters.**
- Reason: `EmitterPath`'s primary constructor is shipped, and a new positional parameter changes its signature. Both are also rarely set, which the positional list is not for.

**`Offset` is in milliseconds.**
- Reason: time is milliseconds in every Presto API. `Duration / 4` reads as a quarter lap at the call site, and one unit serves paths of different durations in step.
- Rejected: a fraction of a lap, a second unit for the same clock.
- It must be finite and not negative. On a looping path, three quarters ahead is a quarter behind.

**`PathTime` counts on through the laps, unwrapped.**
- Reason: in step then means the same clock for paths of any `Duration` or lap count, and a rider started in step on lap 3 of 5 finishes with the one it follows.
- Rejected: a lap-relative progress, which loses which lap it is on.

**An open path's seam jumps; attached particles jump with it; inherited velocity does not.**
- Reason: attached particles belong to the emitter wherever it is, while a spawn's inherited velocity is the emitter's motion, and a jump of a whole path in one step is not motion. Using the move along the path is one rule: on a closed path it is the plain displacement.
- Rejected: making a looping path close itself, which changes the curve a caller drew.

**Starting in step is a parameter of `Emit`, resolved on the render thread.**
- Reason: emitter parameters cannot change in flight, so a new value takes a new effect, and the new effect has to carry on where the path is. Only the render thread knows that exactly, since that is where the clock runs. A page reading the clock across threads is a frame or two late on every restart, and the errors add up.
- It also serves a trail added to a head already in flight.
- Rejected:
  - A UI-thread `ParticleEffect.PathTime` snapshot, which is always a frame or two late.
  - Phases counted on the scene's own clock, which would start every looping path at an unpredictable point.
  - Changing an effect's parameters in place, which rebuilds the pool and the resolved curves.

**An effect of another canvas throws.**
- Reason: two scenes step at different moments and can be paused or detached apart, so "in step" could not be kept.
- Rejected: reading across scenes and hoping.

**Spin over life scales the drawn rate.**
- Reason: per-particle variety survives, as with `ColorOverLife` multiplying the base color, and a curve from 1 to 0 reads as "slows to a stop" whatever the `Spin` range.
- Rejected: a curve of absolute rates, which loses the variety; a curve of rotation angles, which is a different feature (a tumble keyframed over life).
- The CORE-PARTICLES decision recording that a spin curve "was dropped as built" is replaced by this one.

**The rate is sampled at the step's midpoint age.**
- Reason: it is exact for the linear two-stop curve, and close for eased ones at frame-sized steps. It costs one curve sample per spinning particle per step, and only when the curve is set.
- Rejected:
  - The start or end age, which drifts with the step size even for linear curves.
  - Integrating the eased curve exactly, which has no closed form for most eases.

**`ParticleState.Spin` stays the drawn rate.**
- Reason: renderers read `Rotation`, and writing the scaled rate every step costs a store per particle for a value nobody draws.

**Running `Sparkles` stop when reduced motion is set.**
- This is an exception to BRIDGE-REDUCED's "Caller-owned handles keep their form". Reason: that rule protects `await`, seek state and identity. A `Sparkles` effect has no seek state, and stopping completes `Then()` normally, as an anchor that leaves does. A `Sparkles` effect is also the one recipe that never ends by itself.
- It stops instead of clearing. Reason: the page is still on screen, and sparkles fading out over their short lives are less motion than a jump, while nothing new spawns.
- Rejected:
  - Clearing at once.
  - Playing the `reduced` pulse, which marks a call, not a flip.
  - Restarting when the flag clears, which would revive an effect whose `Then()` has completed (BRIDGE-PARTICLES, "An effect that ended with its anchor does not resume").

**`Emit` stays exempt, and the page replays itself.**
- Reason: the recorded decision holds. A hand-built scene is the app's own drawing, and only the app knows its still form. The page's bug is reading the flag once.
- `ShowcasePage.FollowsReducedMotion` is opt-in. Reason: replaying resets a page's interactive state, which suits a page whose reduced form is a different picture but not every page.
- Rejected:
  - Subscribing by hand in `ParticlesPage`, which other pages with stills would copy.
  - The shell recreating the page on every flip, which loses scroll position and state on all pages.
- Other pages that pick their form once in `OnAttached` (Effects, Frames, Lottie, Arena and the showcase pages that read the flag) get a backlog line, not this change.

## Spec changes

**CORE-PARTICLES:**
- **Changed requirements:**
  - 056: with `Along`, the origin at path time `t` is the path's point at distance `Length × ease(u)`. Here `u` is `t / Along.Duration` while the path does not loop. With `Loop`, it is `t / Along.Duration` less the laps already run, until the last lap ends, and 1 from then on. The path's clock is `Along.Offset` plus the time stepped since `Start`, unless the host started it elsewhere (BRIDGE-PARTICLES). The rest stays as worded.
  - 057: with `Along` and no `Duration`, emission shall last until the path's clock reaches `Along.Duration` times its laps (1 plus `Loop`), or until `Stop` when `Loop` is infinite.
  - 059: `Start` shall set the path's clock to `Along.Offset`; the rest stays as worded.
  - 061: with `Attached`, live particles shall move by the origin's change over the step, a lap's jump on an open path included.
  - 063: the displacement a spawn inherits shall be the origin's move along the path over the step. On a step that crosses a lap's end, that is from the step's start to the path's end, plus from the path's start to the step's end. Elsewhere it is the plain change.
  - 023: rotation shall advance by `Spin × dt`, times `SpinOverLife` at the particle's normalized age halfway through the step when it is set; the flutter phase as worded.
  - 029: the allocation-free list gains a looping `Along` with an `Offset` and `SpinOverLife`.
  - 065: the constructor shall also throw `ArgumentOutOfRangeException` when `Along.Offset` is negative or not finite.
- **Added requirements:**
  - **Laps.** With `Loop`, the origin shall run the path from start to end once per `Along.Duration`, each lap shaped by the ease, for 1 plus `Loop` laps or forever, and then stay at the end.
  - **The clock.** `PathTime` shall be the path's clock, unwrapped: `Along.Offset` plus the time stepped since `Start`, or since the time it was started at. It is 0 before `Start`, and without `Along` it is the time stepped since `Start`.
  - **No curve.** Without `SpinOverLife`, a particle's rate shall stay its drawn `Spin`. With it, `Spin` shall still read the drawn rate.
- **Edge cases:** on an open looping path, the origin and attached particles jump at each lap's end. On a closed one, an ease that is not 0 at its start or 1 at its end shows as a jump at the seam. A spin curve with eased segments turns slightly differently at different step sizes.
- **Decisions:** the four path decisions and the three spin decisions above. "Emitted particles are simulated, not tweened" loses its note that a spin curve was dropped.

**BRIDGE-PARTICLES:**
- **Changed:** 072 names the optional `inStepWith`.
- **Added requirements:**
  - **In step.** Each system of an `Emit` given `inStepWith` that rides a path shall start its path clock at the `PathTime` of `inStepWith`'s first system riding a path, in emission order, plus its own `Along.Offset`. The clock shall be read in the render-thread job that starts the system.
  - **Nothing to follow.** Given an effect that is complete, or has no system riding a path, the clock shall start at `Along.Offset`.
  - **Another canvas.** `Emit` shall throw `ArgumentException` for an `inStepWith` of another canvas.
  - **Reduced motion.** When `ReducedMotion` becomes set on the engine that was current as a `Sparkles` effect was created, the running effect shall stop as by `Stop()`, play nothing on its anchor, and not start again when the flag clears. A complete effect shall hold no registration for the signal.
- **097:** gains a test case: an `Impact` riding a path that loops forever, with no `Duration`, emits forever and throws.
- **Reduced motion section and the "Reduced motion emits nothing; hand-built scenes are exempt" decision:** a running `Sparkles` stops on a flip, and `Emit` and `Launch` stay exempt.
- **Allocation:** the follower is registered once per `Sparkles` call, never per frame; the scene budgets are unchanged.

**BRIDGE-RECIPES-MEDIA:** 010 gains "a running `Sparkles` stops once the flag is set (BRIDGE-PARTICLES)".

**BRIDGE-REDUCED:** "Caller-owned handles keep their form, on both threads" names `Sparkles` as its one exception, pointing to BRIDGE-PARTICLES.

## Tasks

1. **Looping paths.**
   - Add `EmitterPath.Loop` and `Offset`, `ParticleSystem.PathTime`, an internal `Start(double pathTime)`, the lap math in `PathOrigin`, the emission end, the seam rule for inherited velocity and the `Offset` validation.
   - New tests in `ParticleSystemTests`:
     - `ALoopingPathLapsOnItsClockEasingEachLap`
     - `ALoopingPathEmitsUntilItsLastLapOrStop`
     - `OffsetStartsThePathClockAndShortensTheEmission`
     - `PathTimeCountsOnThroughTheLaps`
     - `OnAnOpenLoopingPathAttachedParticlesJumpWithTheOriginAndSpawnsInheritOnlyTheMoveAlongIt`
   - Extended tests:
     - `ParticleSystemTests.RestartingStartsThePathOverWithoutAStreakOrMovingAttachedParticles`, for `Offset`.
     - `ParticleSystemTests.ConstructorRejectsABadPathDurationAndInheritVelocity`, for `Offset`.
     - `AllocationTests.ParticleSystemStepsWithoutAllocating`, with a looping case.
2. **Spin over life.**
   - Add `EmitterParams.SpinOverLife` and the midpoint sample in `Advance`.
   - New tests in `ParticleSystemTests`:
     - `SpinOverLifeScalesTheRateAtTheMidpointOfEachStep`
     - `ALinearSpinCurveTurnsTheSameAtAnyStepSize`
     - `SpinStillReadsTheDrawnRate`
   - Extend `AllocationTests.ParticleSystemStepsWithoutAllocating` with the curve.
3. **In step.**
   - Add `inStepWith` to both `Emit` overloads, resolved in `ParticleEffect`'s render-thread job through `ParticleScene`.
   - New tests in `ParticleCanvasTests`:
     - `AnEffectEmittedInStepWithAnotherRidesItsPathClockPlusItsOffset`
     - `InStepWithACompleteEffectOrOneOffAPathStartsAtTheOffset`
     - `InStepWithAnEffectOfAnotherCanvasThrows`
   - Add the looping `Impact` case to `ProjectileCanvasTests.AnInvalidProjectileThrowsAtTheCallAndLaunchesNone`.
4. **Sparkles on a flip.**
   - Register running `Sparkles` effects with `ReducedMotionFollowers`, and drop them on completion.
   - New tests in `ParticleRecipeTests`:
     - `RunningSparklesStopOnceReducedMotionIsSetAndPlayNothing`
     - `StoppedSparklesStayStoppedWhenTheFlagClears`
     - `ACompleteSparklesEffectHoldsNoSignalRegistration`
   - `BridgeAllocationTests.ASignalWithNothingLiveAllocatesNothing` stays green.
5. **Showcase kit.**
   - Add `ShowcasePage.FollowsReducedMotion`: subscribe in `OnAttachedToVisualTree`, unsubscribe on detach, revert and replay, and invalidate the measure.
   - Tests: new `ShowcaseKitTests.APageThatFollowsReducedMotionReplaysOnAFlipAndStopsListeningOnceDetached`; add a `ShowcaseKitTests` case that an `AfterArrange` placement runs again on a replay.
6. **The Particles page.**
   - Opt in to `FollowsReducedMotion`. Replace the million-lap sparklers with `Loop`, `Offset` and `inStepWith`, and drop `_lap` and its eases. Give the card drift a `WhenReduced`. Add the "Spin over life" picker and print it in `Format`.
   - Update the snippets and the page and gallery descriptions.
   - New tests in `ReferencePagesTests`:
     - `TurningReducedMotionOnWithTheParticlesPageOpenSwapsEveryEffectForItsStillAndOffBringsThemBack`
     - `TheSparklersLapInStepAQuarterApartAcrossRestartsAndATakeover`
     - `TheParticlePlaygroundsSpinPickerSetsSpinOverLifeAndPrintsIt`
   - Extended tests:
     - `ReferencePagesTests.TheSliderSetsTheFirstSparklersInheritedVelocityMidLapAndLeavesTheSecondsAtZero`
     - `ReferencePagesTests.PressingTakesTheFirstSparklerOverUntilReleasedWhileTheSecondFliesOn`
     - `SnippetCompileTests.ParticlesPrintsACompilingBoardCometSparklerAndPageSwitch`
     - `GalleryPageTests.RunsForASecondAndRevertsWhenDetached`
7. **Docs.**
   - Update CORE-PARTICLES, BRIDGE-PARTICLES, BRIDGE-RECIPES-MEDIA and BRIDGE-REDUCED as above.
   - Add the `PublicAPI.Unshipped.txt` entries: core members, and the `Emit` signatures with `*REMOVED*` lines.
   - Update GUIDE.md: "Moving emitters" gains loops, offsets and `inStepWith`, and the curves section gains `SpinOverLife`.
   - Add a CHANGELOG entry.
   - Add a `[SAMPLE]` backlog line naming the other pages that pick their reduced form once.
8. **Visual check on Desktop** (`--page particles`):
   - The sparklers lap without a seam, and the amber one stays a quarter lap ahead across several slider changes and a drag and release, after minutes of flight too.
   - "Settles" spins the playground's rects down to a stop.
   - With the page open, the sidebar's Reduced motion swaps the flame, smoke, glows, comet, sparklers and the board for their stills: the card stops and the badges' sparkles fade out. Full brings them all back.

## Open questions

None.
