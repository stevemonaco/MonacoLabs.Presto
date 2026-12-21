# Particle curves and color ramps with stops

## Why

Every over-life value of a particle runs from one value to another. `ParticleCurve` is `From → To` shaped by one ease (CORE-PARTICLES-025). Color is a base color mixed towards a single `EndColor` (CORE-PARTICLES-026). Fire, smoke and explosions need more:

- **Color in stages.** Fire goes white → yellow → orange → red → dark smoke. MakaMek's flamer ([MakaMek#1868](https://github.com/anton-makarevich/MakaMek/issues/1868), PR #1892) gets two of those stages by running two systems from the same muzzle, a fire plume and a core plume, each with its own palette and `EndColor`. The issue names the limit: "a three-stop orange → red → grey fade needs two systems."
- **Size that grows and shrinks.** A flame puff swells and then shrinks; a spark flares and then dies. The issue asks for "small → large → small". Today that takes a custom `Ease` delegate that rises and falls (`t => Math.Sin(Math.PI * t)`), which only works when start and end are equal.
- **Opacity that fades in and out.** A smoke puff that pops in at full opacity looks wrong. Fading it in needs the same custom ease.

## What

**Curves through stops.** A `ParticleCurve` can be built from stops, each an age (0 to 1) and a value, with an optional ease into each stop:

```csharp
Size = ParticleCurve.Through((0, 2), (0.25, 9), (1, 3)),
Opacity = ParticleCurve.Through((0, 0), (0.1, 0.9, Eases.OutQuad), (1, 0, Eases.InQuad)),
```

`new ParticleCurve(from, to, ease)` stays and means the two-stop curve.

**Color ramps.** `EmitterParams.ColorOverLife` takes a `ParticleGradient`: color stops at ages, each with an optional ease into it. When it is set, a particle's color at an age is the ramp's color there, multiplied channel by channel with the particle's base color from `Colors`. The default palette is white, so the ramp alone shows; a palette of near-whites gives the variety MakaMek gets from two systems.

```csharp
ColorOverLife = new ParticleGradient(
    (0, Hex("#FFF8E0")), (0.15, Hex("#FFC04A")), (0.45, Hex("#F0601E")), (0.75, Hex("#7A2A18")), (1, Hex("#3A3A3A00"))),
```

`ColorMix` and `EndColor` stay and keep their meaning. Setting `ColorOverLife` together with them throws.

What does not change: curves are still sampled at normalized age and resolved once when built, and stepping stays allocation-free.

## Decisions

- **Stops are age/value pairs with an ease into each, not keyframes with durations.** Reason: particle lifetimes are drawn per particle, so a curve has to be in normalized age; easing into a stop matches CSS gradient hints and the keyframe model the rest of Presto uses. Rejected: a spline through the stops, which overshoots below zero for opacity and size.
- **The ramp multiplies the base color instead of replacing it.** Reason: a white palette gives the plain ramp, and a palette keeps per-particle variety with one system. Multiplying is what a tinted sprite does, which also suits the bitmap and glow shapes in [particle-blending](particle-blending.md). Rejected: a ramp that ignores `Colors` (it loses variety); a random age offset per particle (it changes the timing of every stage).
- **`ColorOverLife` with `ColorMix`/`EndColor` throws `ArgumentException`.** Reason: two color models on one emitter have no clear meaning. Throwing at construction catches the mistake. Rejected: one silently winning.
- **Ramps mix in straight (not premultiplied) RGBA.** Reason: CORE-PARTICLES-026 already mixes that way, and a ramp ending in transparent black then fades the color as well as the alpha. A ramp that should keep its hue to the end ends in the same color at alpha 0. Rejected: premultiplied mixing, which makes the two color models disagree.
- **The bridge quantizes ramp colors as it does mixed colors.** Reason: BRIDGE-PARTICLES-013 coarsens a per-frame color to 4 bits per channel so the scene's brush cache (BRIDGE-SCENES-023, -024) stays small; a ramp changes every frame in the same way.
- **Sampling finds the segment by a linear scan.** Reason: curves have a handful of stops, so a scan beats a binary search and allocates nothing. Stops are copied into an array once, at construction.

## Spec changes

**CORE-PARTICLES**
- -025 extended: a curve built from stops shall return the first stop's value before it, the last stop's after it, and between two stops `a + (b − a) × ease_b((age − age_a) / (age_b − age_a))`, where `ease_b` is the ease of the later stop (linear when unset).
- Added: `ParticleCurve.Through` shall throw `ArgumentException` for no stops, an age outside 0..1 or NaN, or ages that decrease; equal ages make a step.
- Added: with `ColorOverLife`, a particle's `Color` shall be the ramp's color at its age (interpolated as curves are, per channel, alpha included), multiplied per channel by its `BaseColor` scaled to 0..1.
- Added: `ColorOverLife` together with `ColorMix` or `EndColor` shall make the `ParticleSystem` constructor throw `ArgumentException`.
- -026 restricted to emitters without `ColorOverLife`.
- -029 covers curves with stops and ramps (allocation test extended).
- New types owned: `ParticleGradient`. `ParticleCurve` gains `Through` and `Stops`; `From` and `To` remain, reading the first and last stops.

**BRIDGE-PARTICLES**
- -013 extended: a ramped color shall be quantized to 4 bits per channel, as a mixed one is.

## Tasks

1. **`ParticleCurve.Through`.** Tests: the two-stop constructor matches today's values bit for bit; values before the first and after the last stop; per-stop eases; a step at equal ages; validation; `From`/`To` read the end stops; `Ease` on a stop curve is the last segment's.
2. **`ParticleGradient` and `ColorOverLife`.** Tests: the ramp alone with a white palette; multiplied by a palette; alpha interpolated; the constructor throws with `ColorMix` or `EndColor`; determinism unchanged.
3. **Allocation.** Extend `AllocationTests` with a system using both features.
4. **Bridge.** Test that a ramped particle's drawn color is quantized and reuses cached brushes.
5. **Gallery.** The Particles reference page gets a flame and a smoke puff each built from one system. Arena's flamer jet uses a ramp. Visual check on Desktop: the ramp stages read clearly at board scale.
6. **Docs.** Guide particle section; `PublicAPI.Unshipped.txt`; CHANGELOG.

## Open questions

- Should `ParticleCurve` keep `From`/`To` as `init` properties? Setting them on a curve with more stops has no clear meaning. Leaning towards making them get-only, which is a breaking change, acceptable while in preview.
