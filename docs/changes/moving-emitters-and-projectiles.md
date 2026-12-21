# Moving emitters, attached particles and projectiles

Depends on [particle-effects-in-any-canvas](particle-effects-in-any-canvas.md) (`CompositorCanvas.Emit` and its `ParticleEffect`).

## Why

A particle emitter cannot follow anything that moves. Its origin is a fixed point: "Changing `X`/`Y` moves only later spawns" (CORE-PARTICLES edge cases), and every particle emitted during a step spawns at the end of that step, at the same point. Smoke behind a missile, a comet tail, sparks from a dragged card or exhaust from a moving turret all need an emitter that travels. Its spawns must spread along the distance it covered.

MakaMek's missile salvo ([MakaMek#1867](https://github.com/anton-makarevich/MakaMek/issues/1867), which calls this "the main gap") works around it:

- Each missile is a UI-thread `Canvas` (glow, tail line, dot) animated along a hand-sampled quadratic arc with `CreateMotionPath`.
- The smoke is faked. The code samples the arc at a few points and starts one `CreateTimer` per point, each adding a separate 2-particle burst to the scene when the missile should pass it. The UI-thread motion and the render-thread smoke run on different clocks, so they can drift apart.
- Lifetime: one list of timers and one list of animations per salvo, plus a fixed-length timer after the last impact.

The autocannon tracer is a second UI-thread canvas per round for the same reason.

## What

**Spawns spread over the step (core).** A particle emitted part-way through a step is placed where the emitter was at that moment and advanced for the rest of the step, instead of all spawns landing at the step's end with age 0. With a still emitter this only removes the clumping of fast emitters at low frame rates. With a moving one it gives an even trail. The origin between two steps is interpolated linearly from where it was to where it is.

**An emitter that rides a path (core).** `EmitterParams.Along` takes an `EmitterPath`: a `MotionPath`, a `Duration` and an `Ease`. The system moves its own origin along the path while it steps, at constant speed along the arc and shaped by the ease. With `AlignAngle`, `Angle` is measured from the path's heading, so `Angle = 180` is exhaust pointing backwards. When `Along` is set and `Duration` is not, emission lasts as long as the path.

**Attached particles (core).** With `EmitterParams.Attached`, live particles move with their emitter's origin, keeping their offset from it. A system with `Burst = 1`, `Speed = (0, 0)` and an `Attached` particle whose `Lifetime` matches the path draws an object riding the path: a missile head, a tracer or a glow. The particle's `Rotation` follows the heading when `AlignAngle` is set.

**Projectiles (bridge).** `canvas.Launch(projectile)` and `canvas.Launch(projectiles)` combine these for the common case. A `ProjectileParams` gives a path (or `From`, `To` and an `Arc` height for a lob), `Duration`, `Ease`, `Delay`, a `Head` (shape, size, color), an optional `Trail` (`EmitterParams` given `Along` and world-space spawning automatically) and an optional `Impact` (`EmitterParams` started at the end point on arrival). It returns one `ParticleEffect` that completes when every trail and impact particle has died. An optional `arrived` callback runs on the UI thread as each head lands, for game logic such as a damage label.

```csharp
var salvo = Enumerable.Range(0, 10).Select(i => new ProjectileParams
{
    From = launcher, To = target + Jitter(i), Arc = 40,
    Duration = 520, Delay = i * 35, Ease = Eases.None,
    Head = new(ParticleShape.Circle, 3, Colors.White),
    Trail = Smoke, Impact = Dust,
});
await mapParticles.Launch(salvo);
```

**Moving an effect from the UI thread (bridge).** `ParticleEffect.MoveTo(point)` sets a new origin for the effect's systems. The core interpolates from the old origin over the next step, so an emitter that follows a dragged control or a UI-thread animation leaves a continuous trail. It is one frame behind, since it crosses threads.

What does not change: particles are still simulated, not tweened, and cannot be sought. The path is the core `MotionPath`. Emitters without `Along` or `Attached` behave as before, apart from the sub-step spawn placement.

## Decisions

- **Sub-step spawning is always on.** Reason: spawning at the step's end is a sampling artifact, not a behavior anyone relies on, and an opt-in would leave the artifact as the default for every moving emitter. The step stays allocation-free and deterministic for a given seed and `dt` sequence. Positions of existing rate emitters change slightly, so the tests that pin them are updated. Rejected: an `Interpolate` switch.
- **The path is driven by the system's own clock.** Reason: the trail, the head and the impact must agree to the frame, and only the render thread's step sees them all. Rejected: animating a UI-thread head and moving the emitter from it, which is what drifts today.
- **`Attached` moves particles by the origin's change each step, not by storing local positions.** Reason: no new fields in `ParticleState`. Velocity and forces still apply in world space on top, so an attached particle can also drift. Rejected: a separate local-space position, which would double the work of the step for a rarely used mode.
- **`Launch` is sugar over two or three systems per projectile.** Reason: everything it does is reachable from `Along`, `Attached` and `Emit`, so a custom projectile is still possible. Rejected: a dedicated projectile simulation in the scene.
- **`Arc` builds a lob with `MotionPath.Through` over three points.** The middle point sits `Arc` above the chord's midpoint, perpendicular to the chord, so the spline passes through it. Reason: it gives MakaMek's LRM and SRM arcs without sampling a Bézier by hand. A caller who needs another curve passes `Path`.
- **`Launch` is exempt from reduced motion, as `Emit` is.** Reason: it is the app's own drawing (the existing Decision "Reduced motion emits nothing; hand-built scenes are exempt"). A game decides its own reduced form. MakaMek draws a short static line.
- **`MoveTo` interpolates over one step.** Reason: the UI thread and the render thread tick at different moments, and a jump would leave a gap in the trail. Rejected: extrapolating from the last two positions, which overshoots when the source stops.

## Spec changes

**CORE-PARTICLES**
- -019 changed (and no longer inherited): `Step(dt)` shall age, retire and integrate live particles, then emit; each particle emitted during the step shall be spawned at the emission time inside the step, at the origin interpolated linearly between its value at the previous step and now, and advanced by the rest of the step.
- -010 changed: the spawn origin is the interpolated origin above, offset by `Area`.
- Added: with `Along`, the origin at emission time `t` shall be the path's point at distance `Length × ease(t / Along.Duration)`, clamped to the end once `t` passes the duration.
- Added: with `Along` and no `Duration`, emission shall last `Along.Duration`.
- Added: with `Along.AlignAngle`, each spawn's launch angle shall be `heading + Angle ± Spread`.
- Added: with `Attached`, each step shall move every live particle by the change in the origin over the step.
- Added: with `Attached` and `Along.AlignAngle`, a particle's `Rotation` shall be the heading plus its own spin rotation.
- Added: setting `X`/`Y` between steps shall be interpolated by the next step's spawns as above.
- Edge case "Particles emitted during a step are spawned at its end with age 0" struck, replaced by the above.
- Edge case "Changing `X`/`Y` moves only later spawns" kept for systems without `Attached`.
- Validation: `Along.Duration` not positive and finite throws `ArgumentOutOfRangeException`.
- New types owned: `EmitterPath`.

**BRIDGE-PARTICLES**
- Added: `Launch` requirements: head, trail and impact placement; `Delay` on the scene clock; `arrived` on the UI thread once per head; the effect completing after the last trail or impact particle; `Stop` ending trails while heads fly on; `Cancel` clearing all.
- Added: `ParticleEffect.MoveTo` shall set the origin of every system of the effect on the next scene frame.
- Added: `Arc` path geometry.
- New types owned: `ProjectileParams`, `ProjectileHead`.

## Tasks

1. **Sub-step spawning.** Tests: a still emitter at `Rate` 1000 stepped at 50 ms spreads its spawns' ages evenly over the step; a moving origin (set between steps) leaves spawns evenly spaced along the segment; determinism for a seed and `dt` sequence; allocation test. Update the ported and existing tests whose exact positions move.
2. **`Along`.** Tests: the origin follows the path at constant arc speed; an ease reshapes it; `AlignAngle` aims at heading + `Angle`; emission defaults to the path duration; validation.
3. **`Attached`.** Tests: an attached particle keeps its offset while the origin moves; with `Along.AlignAngle` its rotation follows the heading; non-attached particles are unaffected.
4. **`Launch` and `ProjectileParams`.** Tests: head arrives at `To` after `Delay + Duration` on the scene clock; `arrived` fires once per head on the UI thread; impact starts at the end point; the effect completes after the last smoke particle; `Stop` and `Cancel` mid-flight; an `Arc` path passes through the point `Arc` above the chord's midpoint.
5. **`ParticleEffect.MoveTo`.** Tests: a rate emitter moved each UI frame leaves a trail with no gap larger than its spawn spacing.
6. **Gallery.** Arena gets missile salvos (lob and flat), a tracer burst and sparks that follow a dragged card through `MoveTo`. The Particles reference page gets a comet that rides a `MotionPathGeometry` track. Visual check on Desktop and the Browser head: trails are continuous at 60 fps and when frames drop, and stay with their heads through pan and zoom.
7. **Docs.** Guide sections on moving emitters and `Launch`; `PublicAPI.Unshipped.txt`; CHANGELOG.

## Open questions

- Should `EmitterParams` also get `InheritVelocity` (a share of the emitter's own velocity added to each spawn)? It makes exhaust and sparks from fast movers look right. It falls out of the interpolated origin cheaply, but nothing asked for it yet.
