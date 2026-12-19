# Parallax scenes, and a page that shows them off

## Why

Presto has the pieces of parallax but no feature. `Scroll.Speed` moves one element at its own rate, the `Carousel` page multiplies `Pager.OffsetOf` by a constant for each layer, and a pointer effect takes a `PointerOffsetValue`, a `Map`, a `Spring` and a `Follow.X` for every layer and axis. Nothing lets a designer say "this is the sky, this is the ridge, this is the grass" and have depth follow.

What that costs in practice:

- **The composition drifts.** `Scroll.Speed` is measured from where an element enters the viewport and grows without limit, so layers that line up in the design line up at one scroll position nobody chose.
- **Edges show.** A background that moves needs to be larger than its frame, and every page works out the margin by hand (Scroll story's hero uses `-60` and `-90`).
- **Inputs do not combine.** Pointer and scroll on the same layer both want `"Y"`.
- **There is no XAML spelling** for anything but scroll speed.

The user asked for parallax support, recipes and a sample that shows high-quality, artistic effects.

## What

### A scene and its layers

A host declares what moves the camera, and each layer inside it declares how deep it is:

```xml
<Panel presto:Parallax.Scene="{presto:ParallaxScene Pointer=24, Scroll=90, Drift=5}" ClipToBounds="True">
  <Image  presto:Parallax.Depth="-1"  presto:Parallax.Cover="True" Source="{StaticResource Sky}" />
  <Path   presto:Parallax.Depth="-.4" Data="{StaticResource Ridge}" />
  <TextBlock Text="Night crossing" />
  <Path   presto:Parallax.Depth=".8"  Data="{StaticResource Grass}" />
</Panel>
```

- **`Parallax.Depth`**: 0 is the picture plane and stays put. Negative is farther away, positive is nearer.
- **`ParallaxScene`** sets how far a layer at depth 1 travels, in DIPs, for each input: `Pointer` at the scene's edge, `Scroll` when the scene is at the edge of the viewport, `Drift` for a slow idle wander, and `Shift` for a value the app supplies. `Spring` smooths the pointer.
- **`Parallax.ShiftX` and `ShiftY`** on the host take a `MotionValue` or a number from −1 to 1, so `Pager.OffsetOf(slide)`, a draggable's progress or a pinned scroll can move the camera.
- **`Parallax.Cover`** enlarges a layer just enough that its edges never enter the frame.
- **`PrestoAvalonia.ParallaxValue(host, axis)`** reads the camera as a `MotionValue` from −1 to 1, for what is not a translation: a shadow that slides, a highlight, depth-of-field blur.

Every layer's movement is the sum of the inputs times its depth. **At rest, every layer is exactly where the layout put it**: pointer away, scene centered in the viewport.

### Recipes

- **`Recipes.DepthIn` and `DepthOut`**, `{presto:Depth}`: an entrance and exit for a scene's layers, where each comes from a distance and scale set by its own depth, so the picture assembles as if the camera were settling.
- **`Recipes.KenBurns`**: a slow, looping pan and zoom for a single still image, the one parallax-like effect that needs no layers.

There is no new page transition: `PagePush` already moves the outgoing page a third as far and dims it.

### The sample

A showcase page, **Parallax** (`--page parallax`), with four pieces, each a finished picture before it moves. Art direction is below.

### Art direction for the sample

The bar is a page someone would screenshot at rest. All artwork is drawn in code or XAML from a seed: no stock images, no licenses, the same picture every run.

1. **Night crossing** (pointer, scroll and drift). A panorama of nine layers: a graded sky, stars, a moon with a halo, four ridges that lose contrast and shift towards the sky's hue with distance, a fog bank, and dark grasses that cross the bottom edge. The title stands between the second and third ridge, so the land cuts into the letters. Fireflies at two depths. A slider takes the scene from dusk to night in Oklch.
2. **Shadow box** (pointer and `Tilt`). Cut-paper layers in a deep frame, five warm tones and one accent. The light is fixed, so `ParallaxValue` slides and softens each layer's shadow, longer for higher sheets. The frame tilts and the layers shift inside it, which is what sells the depth.
3. **The dive** (pinned scroll through `ShiftY`). Scrolling descends from the surface to the sea floor: light shafts thin out, the palette darkens, shoals cross at three depths, near kelp passes out of focus. Bubbles rise from the bottom at the end.
4. **Through the letters** (pointer). One large word as a window, a landscape moving behind it at its own depth, and a fine outline in front moving the other way.

Rules for all four: one palette each and no more than six hues; travel small enough that the eye reads depth before it notices movement; nothing essential in a layer that can be covered; text never below 4.5:1 contrast at any camera position.

Below them, one plain card shows the same three rectangles with the depths and amounts on sliders and prints the XAML, so the page teaches as well as shows.

## Decisions

- **A scene with layers, not more per-element properties.** Reason: depth only means something relative to a camera, and one host computes the camera once for all its layers. Rejected: `Parallax.PointerSpeed` beside `Scroll.Speed`, which repeats the amounts on every layer and cannot sum them.
- **`Scroll.Speed` stays.** Reason: it suits a loose element in an article that should lead or lag the text, and nothing about it is wrong there. The guide says which to use. Setting it on a layer of a scene with `Scroll` would move the layer twice, so that logs a Debug warning.
- **Scroll is measured from the scene's center to the viewport's center**, clamped to −1 and 1 where the scene leaves the viewport. Reason: the composition is right in the middle of the screen, where it is looked at, and travel is bounded, which is what lets `Cover` work.
- **Near layers move with the scroll and against the pointer.** A nearer layer passes faster as the page scrolls, and slides away from the pointer as if the viewer leaned towards it. Reason: both are what a camera move does, so inputs add up instead of fighting.
- **The scroll part is written in the offset notification, the rest on the engine.** Reason: a layer that trails its page by a frame shimmers, which is why `Scroll.Speed` does the same (BRIDGE-SCROLL-004). Pointer and drift have nothing to stay in step with.
- **A layer's offset is the base of its `"X"` and `"Y"`**, the layer `Follow` writes. Reason: an entrance or a hover lift then plays over it and returns to it, as with `Magnetic`. The cost is that `Follow.X` and `Magnetic` cannot share an element with a depth; put one of them on a wrapper. Setting both throws, where it is set.
- **`Cover` scales about the center by the most the layer can travel.** The scale follows from the scene's amounts, the depth and the layer's size, so it changes only with layout. Reason: scaling needs nothing from the artwork. Rejected: growing the layer's bounds, which changes the layout of whatever is inside it.
- **Drift is two slow sines of different periods, seeded per scene.** Reason: the path does not visibly repeat, two scenes do not move in step, and a test can replay it. It starts and stops eased, and pauses while the scene is out of view, as loops do when hidden.
- **Under reduced motion nothing moves.** Layers stand at rest and `Cover` keeps its scale, so the picture does not change size when the setting flips. `DepthIn` fades, and `KenBurns` holds still. Reason: parallax is a known trigger for vestibular discomfort, so there is no gentler variant.
- **Touch has no pointer part.** A finger is either scrolling or gone. Reason: following a press would fight the scroll. Device tilt is a non-goal: Avalonia has no motion-sensor API, and an app that has one can feed `ShiftX` and `ShiftY`.
- **A scene that cannot be seen costs nothing.** Outside the viewport it writes nothing and runs no timer. All scenes over one surface share its pointer tracker, as `PointerOffsetValue` does.
- **It runs on the UI thread.** Reason: pointer and scroll arrive there. The cost is redrawing the layers, so the sample measures it, and only if that fails the target does it rasterize its static layers once.

## Spec changes

**New spec** `docs/specs/avalonia-bridge/parallax.md` (`BRIDGE-PARALLAX`), owning `Parallax`, `ParallaxScene` and `ParallaxSceneExtension`, depending on BRIDGE-SCROLL, BRIDGE-SCROLLOBSERVER, BRIDGE-FOLLOW, BRIDGE-TRANSFORMS, CORE-MOTIONVALUE and CORE-REDUCED. Draft requirements:

- While a control with a `Depth` is attached under a host with a `Scene`, it shall be translated on each axis by its depth times the sum of the scene's inputs, each input being its amount times its value from −1 to 1. The nearest host above it counts.
- With the pointer away, no drift and the host centered in its viewport, every layer shall be at its layout position.
- The pointer value shall be the negated offset of the pointer from the host's center over half its size, clamped to −1 and 1, smoothed by the scene's `Spring`, and 0 while the pointer is outside the host or is a touch.
- The scroll value shall be the distance from the viewport's center to the host's center over half the sum of their sizes, clamped to −1 and 1, on the scroller's axis, and written in the offset notification.
- `ShiftX` and `ShiftY` shall take a number or a `MotionValue`, clamped to −1 and 1.
- While `Drift` is above 0, the host shall wander within that amount on both axes, starting from its center.
- A layer with `Cover` shall be scaled about its center by the smallest factor that keeps its edges outside its layout box at every reachable offset.
- An animation of a layer's `"X"`, `"Y"` or scale shorthands shall play over the parallax and return to it when reverted.
- Setting `Depth` with `Follow.X`, `Follow.Y` or `Magnetic.Enabled` on one element shall throw `InvalidOperationException`.
- While `ReducedMotion` is set, every layer shall be at its layout position, and the scene shall follow a change of the flag at once.
- While the host is outside its viewport or hidden, the scene shall write nothing and run no timer.
- Detaching a layer or the host, or clearing its property, shall leave the layer's own transform.
- `ParallaxValue` shall hold the sum of the inputs, each weighted by its amount, over the sum of the amounts, positive towards the right and the bottom.
- In design mode, the properties shall do nothing.
- Defaults: `Depth` 0, every amount 0, `Spring` `Gentle`, a drift period of 12 s.

**BRIDGE-RECIPES** and **BRIDGE-MARKUP**: `DepthIn`, `DepthOut`, `KenBurns` and `{presto:Depth}`, their token defaults and reduced forms.

**BRIDGE-SCROLL**: a Decision pointing layered pictures at `Parallax`, and the Debug warning.

## Tasks

1. **Draft spec** and its index row.
2. **Scene and layers.** Host, registration of layers however deep, depth, pointer, shift, the base layer, the conflicts that throw. Tests for each requirement, with nested scenes and layers added later.
3. **Scroll.** Both axes, through `ScrollContainer`. Tests: no trailing frame, a resize, a scene taller than the viewport, a host at the very top of the page, which never reaches the center.
4. **Cover, drift and visibility.** Tests: edges checked at every extreme of every input together; a drift that repeats from its seed; the engine idle with the scene out of view.
5. **`ParallaxValue`, reduced motion, design mode, allocation.** A pointer move and a scroll notification allocate nothing with 20 layers.
6. **Recipes and markup.** With `DepthIn` on layers that are already moving.
7. **Sample scaffolding.** The page, its teaching card, `--page parallax`, a page test and the phone layout. Pictures sit in a `Viewbox` so a 360 DIP phone sees the whole composition.
8. **The four pieces**, one at a time and each to a finished still first. For each, capture a contact sheet of rest, the four pointer corners and five scroll positions at 1400×1000 and 400×850, in both motion modes, and fix what reads wrong before moving on.
9. **Cost.** Frame time on Desktop in Release with everything moving; the target is 60 fps at 1400×1000. Rasterize static layers only if it is missed, and record the numbers in the spec. Browser is measured with the other manual checks.
10. **Existing samples.** The Carousel's layers move to `ShiftX` and depths. Scroll story's hero becomes a scene and loses its hand-made margins.
11. **AOT and docs.** A probe case, `PublicAPI.Unshipped.txt`, a guide section that starts with which of the two parallax tools to use, `llms.txt`, CHANGELOG.

The user judges the art at the end of task 8; tasks 9 to 11 do not depend on changes to it.

## Open questions

None. A scene at the very top of a page never reaches the center of the viewport, so by the rule above its layers start slightly apart. Task 3 checks how that looks on Scroll story's hero. If it is visible, the scroll value is measured from the nearest position the host can reach, and the requirement is reworded.
