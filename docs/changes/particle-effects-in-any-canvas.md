# Particle effects in any canvas

## Why

The particle recipes and `ParticleEffect` only work in the window overlay, in top-level coordinates (BRIDGE-PARTICLES-017). An app whose effects live in its own coordinate space, such as a pannable, zoomable map, has to build everything again by hand. MakaMek's weapon effects ([MakaMek#1849](https://github.com/anton-makarevich/MakaMek/issues/1849), PRs #1885–#1892) show what that costs:

- **No handle.** They keep a map-anchored `CompositorCanvas` with a `ParticleScene` and add systems through `Invoke<ParticleScene>(scene => scene.Add(...))`. That gives a bare `ParticleSystem` on the render thread: no `Then()`, `Stop`, `Cancel`, `Pause` or scope. The completion callback exists, but `Add(parameters, origin, finished)` is internal (BRIDGE-PARTICLES-007). So every effect guesses when its smoke has faded with a fixed timer plus a settle margin.
- **Recipes rebuilt by hand.** The missile and flamer impacts rebuild `Burst` as raw `EmitterParams`. The autocannon impact dust is drawn as eight UI-thread `Ellipse` controls with their own animations, because `Recipes.Burst` cannot draw into the map.
- **Lifetime code.** Each of the four effect controls repeats about 80 lines: a disposed flag, lists of animations and timers to cancel, a `Schedule` helper built on `CreateTimer`, and a lifetime timer.

The guide adds to the confusion: it says `canvas.Post(new ParticleScene.Emit(emitterParams, origin))`, and no such message exists.

## What

**Emit into a canvas from the UI thread.** `canvas.Emit(parameters, origin)` (and an overload over several `(EmitterParams, Point)` pairs) starts systems in a `CompositorCanvas` whose `Scene` is a `ParticleScene`, with origins in canvas coordinates, and returns a `ParticleEffect`. The effect has the same controls as a recipe's: `Stop`, `Cancel`, `Complete`, `Pause`, `Resume`, `Revert`, `Then()`/`await` and `timeline.AddEffect`. It is the overlay's `ParticleEffect` constructor, made reachable.

```csharp
var smoke = mapParticles.Emit(MissileSmoke, impactPoint);
await smoke;                                   // the last puff has faded
```

**A public completion callback on the render thread.** `ParticleScene.Add(parameters, origin, finished)` becomes public, for scenes that add systems from their own `OnRender` or `OnMessage`.

**Recipes in a canvas.** `Confetti`, `Sparkles` and `Burst` take an optional `CompositorCanvas into`. The anchor is then mapped through `anchor.TransformToVisual(into)` instead of to the top level, and `Confetti`'s `from` edge is the canvas's edge. New overloads take a `Rect` in canvas coordinates in place of an anchor, for effects at a spot that has no control. A zero-size `Rect` is a point, so a `Burst` there is a ring from that point.

```csharp
Recipes.Burst(mapParticles, new Rect(impact, default), count: 12, distance: 18);
Recipes.Sparkles(mapParticles, unitBounds, rate: 20);
```

**Effects join the ambient scope.** A `ParticleEffect` created inside a `Scope` (a `ControlScope` included) is reverted with it. That covers recipes too.

**Effects end with their canvas.** When the canvas detaches, its effects complete: `Then()` resolves and later calls do nothing, as after `Cancel`.

What does not change: the window overlay stays the default for recipes. Hand-built emission (`Emit`, `Add`) stays exempt from reduced motion. Recipes keep their reduced forms.

## Decisions

- **`Emit` is an extension on `CompositorCanvas`, not a method on `ParticleScene`.** Reason: the scene lives on the render thread, and the UI thread reaches it only through its canvas. `Emit` posts the work as the overlay does today. Rejected: a posted `ParticleScene.Emit` message, as the guide claims. It returns no handle and needs `OnMessage` plumbing.
- **A canvas without a `ParticleScene` throws `InvalidOperationException`.** Reason: emitting into a scene that cannot draw particles is a bug, and silently emitting nothing hides it. A canvas with no scene yet gets a new `ParticleScene`, since that is the only reading of the call.
- **The `Rect` overloads reuse the anchor geometry.** `Burst` already computes its ring from the anchor's bounds and transform, so a `Rect` in canvas space is the same calculation with the identity transform. Reason: one code path, and a zero-size rect gives the obvious point burst. Rejected: separate `Point` overloads, which would duplicate `Burst`'s edge math.
- **Under reduced motion, a `Rect` recipe emits nothing and returns a completed effect.** Reason: there is no anchor to play `reduced` on. The caller can play its own reduced form, as MakaMek does.
- **Recipes join the ambient scope too.** Reason: a confetti burst started by a control that then leaves the tree should not outlive the scope that made it, and the timeline path already reverts with its scope (BRIDGE-PARTICLES-064). Rejected: scope registration only for canvas effects. That would make two kinds of `ParticleEffect` with different lifetimes.
- **A detached canvas completes its effects.** Reason: BRIDGE-SCENES-004 drops the scene's children on detach, so their `finished` callbacks would never run and `Then()` would hang.

## Spec changes

**BRIDGE-PARTICLES**
- Added: `CompositorCanvas.Emit(parameters, origin)` and its list overload shall start each system in the canvas's `ParticleScene` at its origin, in canvas coordinates, and return a `ParticleEffect` covering them.
- Added: `Emit` on a canvas whose `Scene` is not a `ParticleScene` shall throw `InvalidOperationException`. On a canvas with no scene, it shall set a new `ParticleScene` first.
- Added: `Emit` on a canvas outside the visual tree shall queue the systems and start them when it attaches (BRIDGE-SCENES-007).
- Added: when the canvas detaches, each of its running effects shall complete as by `Cancel`.
- Added: a `ParticleEffect` created while a scope is current shall register with it, and reverting the scope shall revert the effect.
- Added: `ParticleScene.Add(parameters, origin, finished)` shall be public. BRIDGE-PARTICLES-007 is unchanged.
- -017 changed: the recipes shall emit into the overlay unless `into` is given, in which case they emit into that canvas's scene, with the anchor mapped to canvas coordinates.
- -020 extended: with `into`, an anchor that is not a visual descendant of the canvas's top level shall emit nothing.
- -021, -022, -023, -024 extended with the `Rect` overloads: the anchor's bounds are replaced by the rect, in canvas coordinates, with no transform, and `Confetti`'s `from` edges are the canvas's.
- -025 extended: a `Rect` overload under reduced motion shall emit nothing and return a completed effect.
- Non-goal and Decision "Reduced motion emits nothing; hand-built scenes are exempt" restated to cover `Emit`.

**BRIDGE-SCENES**: no requirement changes. -004's edge cases gain a note that a `ParticleScene`'s effects complete on detach.

## Tasks

1. **`ParticleScene.Add` with `finished` made public.** Tests: the existing BRIDGE-PARTICLES-007 test now calls the public overload.
2. **`CompositorCanvas.Emit`.** Tests: origins land in canvas coordinates under a scaled, translated parent; `Then()` completes when the last system finishes; `Stop`, `Cancel`, `Pause`, `Resume` and `Complete` behave as for a recipe; a canvas with another scene throws; a canvas with none gets a `ParticleScene`; emission before attach starts on attach; detaching the canvas completes the effect.
3. **Scope registration.** Tests: reverting a `ControlScope` cancels a running `Emit` effect and a running recipe; an effect created outside any scope is unaffected.
4. **Recipes with `into` and `Rect` overloads.** Tests: `Burst` with a zero-size rect launches a ring from the point; a `Burst` anchored in a zoomed canvas starts on the anchor's edge in canvas coordinates; `Confetti` with `from` uses the canvas's edges; reduced motion with a `Rect` emits nothing and completes.
5. **Gallery.** The Particles reference page gains a pannable, zoomable canvas section: click to `Burst` at a point, sparkles over a moving card, panning while the particles are live. A new Showcase page, **Arena**, sets up a pan/zoom board of turrets and targets that later proposals build on; here it gets impact bursts through `Emit` and `Recipes.Burst(canvas, rect)`. Visual check on Desktop: particles stay on the board through pan and zoom.
6. **Docs.** Fix the guide's `ParticleScene.Emit` sentence. Add a "Particles in your own canvas" part to *Confetti, sparkles and bursts*, including a short one-shot effect pattern: a timeline with `AddEffect` and `Call`, created in a `ControlScope`, so nothing has to be tracked by hand. `PublicAPI.Unshipped.txt`, CHANGELOG.

## Open questions

- Should `Emit` also accept an anchor `Control` (mapped into the canvas) for symmetry with the recipes, or is a `Rect` from the caller enough? Leaning towards `Rect` only.
