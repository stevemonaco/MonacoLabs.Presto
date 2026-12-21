# Additive and screen blending for particles and scenes

Builds on the render backend seam ([BRIDGE-BACKENDS](../specs/avalonia-bridge/render-backends.md)). Pairs with [particle-curves-with-stops](particle-curves-with-stops.md) (color ramps) for fire.

## Why

Fire, lasers, sparks and explosions are light, and light adds up. Presto draws every particle with normal alpha blending, and every particle shape has a hard edge. So overlapping flames don't brighten, and a dense jet reads as a pile of flat discs. MakaMek names this as the visual ceiling of two of its four weapon effects:

- **Laser** ([MakaMek#1869](https://github.com/anton-makarevich/MakaMek/issues/1869)): "No additive blending, bloom, HDR or shader. A convincing glow is two or three stacked lines (wide/low-opacity, medium, thin/bright)". PR #1887 does exactly that: a halo, a glow and a core `Line`, each at its own opacity.
- **Flamer** ([MakaMek#1868](https://github.com/anton-makarevich/MakaMek/issues/1868)): "Fire will read as flat coloured circles/streaks; a convincing look needs layering … not a magic blend mode", and "if the art direction requires soft, glowing flames, that is a Presto/graphics-stack limitation".

The guide also tells scene authors that there is no geometry drawing and to "reach for the Skia lease feature". With the render seam, blending can be offered once, behind the backend, instead of each app leasing Skia.

## What

**A blend per particle system.** `ParticleShape` gains a `Blend` (`Normal`, `Add`, `Screen`, `Multiply`), set with `with`:

```csharp
Shape = ParticleShape.Glow with { Blend = Blend.Add },
```

Particles of an `Add` system add their light to what is under them and to each other, so a dense core burns towards white. `Screen` brightens more gently and never clips. `Multiply` darkens, for soot and shadows. Systems are drawn in the order they were added, each with its own blend.

**A soft shape.** `ParticleShape.Glow` is a circle with a radial falloff from the particle's color at the center to transparent at its edge, sized like `Circle`. Combined with `Add`, it gives glows, embers and flame without a bitmap. `Glow` takes an optional `falloff` (0 is a flat disc, 1, the default, a smooth fade).

**Blending in a custom scene.** `CompositorScene` gets `PushBlend(context, blend)`, returning a disposable, so a scene can draw its own beams or flashes additively:

```csharp
using (PushBlend(context, Blend.Add))
    context.DrawLine(new ImmutablePen(Brush(beamColor), 6), origin, impact);
```

**Fallback.** On a backend that cannot blend, a non-normal blend draws as `Normal`, and `ParticleScene.SupportsBlending` (read on the render thread) says so, so an app can choose a different look.

What does not change: blending applies to particle and scene drawing only, not to ordinary controls (see Decisions). The default `Blend` is `Normal`, so existing effects draw the same.

## Decisions

- **`Blend` lives on `ParticleShape`, not on `EmitterParams`.** Reason: the core is free of drawing ("Simulation in the core, drawing in the bridge"), and `EmitterParams.Shape` is already the opaque drawing slot. A blend is part of how a particle is drawn. Rejected: a core `EmitterParams.Blend`.
- **Presto has its own `Blend` enum with four values.** Reason: these are the modes effects need, and the enum has to cross the render seam without naming SkiaSharp's `SKBlendMode` or Avalonia's `BitmapBlendingMode`. More modes can be added without breaking anything. Rejected: exposing all of Avalonia's `BitmapBlendingMode` (it names Porter-Duff modes that make no sense for particles).
- **The first implementation is chosen by a spike between two paths.** Both go through the render seam:
  1. **Neutral: blended sprites.** Each shape is rasterized once into a small white sprite. Particles are drawn with `DrawBitmap` under `PushRenderOptions(RenderOptions with { BitmapBlendingMode = … })`, the blend API Avalonia documents for bitmaps. The tint comes from a per-color sprite cache keyed by the quantized color (BRIDGE-PARTICLES-013), bounded like the brush cache. If Avalonia's Skia renderer honors the mode per draw inside a composition custom visual, this works on any backend that supports bitmap blending, with no Skia lease.
  2. **Skia: one lease per blended system.** The Skia backend draws the system's particles straight onto the leased `SKCanvas` with an `SKPaint` whose blend mode is set, using a radial-gradient shader for `Glow`.

  Reason: path 1 is the one the seam exists for, but Avalonia documents `BitmapBlendingMode` only for images, so whether it applies per draw in a custom visual must be measured, not assumed. Path 2 is the known-good fallback. The spike also measures cost, since a lease per system per frame has overhead.
- **Blending is against what the custom visual draws onto.** If the compositor renders the canvas into its own layer, `Add` combines particles with each other but not with the controls beneath. The spike records which one Avalonia does, and the spec states it. Reason: the result decides whether a glow lights up the map under it or only itself, and that has to be documented, not discovered by users.
- **`Glow` is drawn with a radial-gradient brush on the neutral path when blending is `Normal`.** Reason: a soft circle is useful without blending, and `RadialGradientBrush` is plain Avalonia. The immutable brushes are cached per quantized color.
- **Ordinary controls do not get a blend property.** Reason: Avalonia has no backend-neutral way to composite a control's subtree with a blend mode; the documented `BitmapBlendingMode` applies to images. MakaMek-style beams can be drawn in a scene with `PushBlend`, or as `Glow`/`Streak` particles. Rejected: a `PrestoAvalonia.Blend` attached property rendering the subtree to a bitmap every frame. Shine's screen blend (BRIDGE-SHINE non-goal) can be revisited on the same seam later.

## Spec changes

**BRIDGE-PARTICLES**
- Added: a system whose shape has a non-normal `Blend` shall draw each particle with that blend over what was drawn before it in the frame, on a backend that supports blending.
- Added: systems shall be drawn in the order they were added.
- Added: on a backend without blending support, a non-normal blend shall draw as `Normal`, and `SupportsBlending` shall read false.
- Added: `ParticleShape.Glow(falloff)` shall draw a disc of the particle's size whose alpha falls from the particle's color at the center to 0 at the edge, shaped by `falloff`; `falloff` outside 0..1 or NaN throws `ArgumentOutOfRangeException`.
- -009, -010, -013 extended to `Glow`; -014 unchanged (a `Bitmap` shape still ignores color, and blends).
- Added: the per-color sprite or brush cache for blended and `Glow` particles shall be bounded as the brush cache is (BRIDGE-SCENES-024), and a frame with a warm cache shall stay within the scene allocation budget (BRIDGE-SCENES-025).
- New types owned: `Blend`.

**BRIDGE-SCENES**
- Added: `PushBlend(context, blend)` shall draw everything until its disposal with `blend` on a backend that supports it, and as `Normal` otherwise.
- The guide's "no path or geometry drawing" note is unchanged; blending is the only new drawing capability.

**BRIDGE-BACKENDS**: blend support per backend, as the spike decides: the neutral sprite path, the Skia lease path, or both, and which one is chosen when both are available.

## Tasks

1. **Spike.** Inside a `CompositorCanvas` over a colored backdrop: (a) `DrawBitmap` under `PushRenderOptions` with `BitmapBlendingMode.Plus` and `Screen`; (b) an `SKPaint` blend on a leased canvas. Measure, on Desktop and the Browser head, whether each blends with the backdrop or only within the visual, the pixel result of overlapping `Add` particles, and frame time at 1 000 particles. Record the outcome in BRIDGE-BACKENDS and pick the path.
2. **`Blend` and the backend blend operation.** Implement the chosen path in the render seam, with the neutral fallback. Tests: overlapping `Add` particles read brighter than either alone and clamp at white; `Screen` never exceeds white; `Multiply` darkens; on a context without blending they draw as `Normal` and `SupportsBlending` is false.
3. **`ParticleShape.Glow`.** Tests: center alpha equals the particle's opacity; edge alpha is 0; `falloff` 0 draws a flat disc; validation.
4. **`CompositorScene.PushBlend`.** Tests: a line drawn inside reads added over the backdrop; drawing after disposal is normal.
5. **Allocation and caches.** Extend `BridgeAllocationTests` with an additive `Glow` scene; cache bound test.
6. **Gallery.** The Particles reference page gets a blend picker (Normal, Add, Screen, Multiply) over a flame and a spark burst. Arena's laser becomes one additive scene beam instead of three stacked lines, and its flamer uses additive `Glow` with a color ramp. Visual check on Desktop and the Browser head, light and dark themes.
7. **Docs.** Guide particle and *Render thread* sections; `PublicAPI.Unshipped.txt`; CHANGELOG.

## Open questions

- Settled by task 1: which implementation path ships, and whether `Add` blends with the backdrop or only within the canvas.
