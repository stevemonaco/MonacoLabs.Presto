# Codec and rendering fixes

## Why

An external review claimed bugs in the value codecs, the image pipeline, `Shine` and `ShaderCanvas`. Each claim was checked with a probe against the built libraries; these are the ones that hold, plus one the checks turned up.

**Wrong pictures from ordinary values**
- A gradient with a hard edge (two stops at one offset) loses it for good when it tweens to or from a gradient with other offsets. `red 0, red .5, blue .5, blue 1` ends as `red 0, red .25, red .5, blue 1`: a ramp, and the tween's last frame leaves it on the control.
- `RenderTransformOrigin` animated to `"50%,50%"`, the form XAML uses, ends at 5000%.
- A one-pixel-wide sprite cell or `CroppedBitmap`, scaled up in a `FilteredImage`, `SpriteSheet` or `ImageSequence`, draws nothing. Avalonia's `Image` draws it.

**Crashes**
- The same one-pixel crop under a source `ShaderEffect` throws a `NullReferenceException` on the render thread. The throw abandons the whole compositor frame, so in the headless harness no other window drew again either.
- A `Pixelate` or `Shader` transition from an empty `DrawingImage` to a real image throws `ArgumentException` from `Render` on the UI thread.
- A `GridLength` tween throws from inside the tick when its number is not finite: an infinite end value, a relative string that does not parse (`"+=abc"`), or an ease that returns NaN.
- A `Geometry` property that is null, tweened to a string without coordinates (`"none"`), throws `IndexOutOfRangeException`.

**Shader canvas handles**
- `ThenOrCancel` never ends when `ShaderEffect` is swapped before the canvas is first shown. The queued animation is dropped, as the spec says, but nothing tells its handle.
- `Then` can complete after `Cancel`, an effect swap or a detach, when the render thread had already posted the completion. A `ThenOrCancel` taken afterwards then reports "completed" for an animation that was canceled.

**Shine**
- A blended or program `Shine` reports its own bounds as what it draws, not its `Data`'s. Where `Data` reaches past the bounds, that part keeps stale pixels when the shine changes, and a shine with no size of its own draws nothing. The `Normal` gradient is right in both cases.

**Cost**
- Animating a source `ShaderEffect`, or playing a `Shader` transition, redraws every source image on the CPU each frame, even with no filter to apply: 0.6 ms for 512 px square, 2.5 ms for 1 024 and 8.3 ms for 2 048 (Debug build, desktop CPU). A transition pays it twice.

## What

1. A tween between gradients keeps the hard edges of both ends, and ends on the end value's own edges. Gradient amounts keep theirs where the base has an edge at that offset.
2. A string end value for a `RelativePoint` means what it means in XAML: `"50%,50%"` is the center and `"20,10"` is 20 by 10 DIPs. Relative strings (`"+=0.1"`) work as before.
3. A `GridLength` tween writes 0 for a number that is not finite.
4. A `Geometry` tween with fewer than two numbers writes an empty geometry.
5. A scaled part of an image that is a pixel or less in either direction draws the color at its middle, filtered or not.
6. An image with an empty size draws nothing in any filter or transition, and in a `Shader` transition samples as transparent, as a missing image does.
7. A source image drawn whole and without filters is sampled straight from its pixel copy.
8. A swap of `ShaderEffect` before the canvas is shown ends the animations asked for before it, as a swap afterwards does.
9. A `ShaderAnimation` that has ended by `Cancel`, a swap or a detach stays canceled, whatever arrives late from the render thread.
10. A blended or program `Shine` redraws all of its `Data`.

**What does not change**
- Gradients whose offsets already match, and gradients without a hard edge, tween exactly as today.
- An invalid `FontVariations` string still throws its `FormatException` from the `Animate` call (BRIDGE-CODECS-033).
- A `Shine` still takes the size it is given. Its gradient is placed in its own bounds, so an unsized shine with the default glint stays invisible, and a program's `size` is still the shine's size.
- The program shader cache, its limit of 1 024 and what it keeps alive (BRIDGE-BACKENDS-032).
- A `Shine` shaped by an `OpacityMask` still blends as `Normal`. That is a separate backlog item.

## Decisions

**Two stops per shared offset, taken from each side of the edge.**
- The union holds an offset twice when either gradient does, and never more than twice. At a doubled offset the first stop takes the gradient's color arriving at it (its first stop there) and the second the color leaving it (its last stop there). A gradient with no edge there gives both the same interpolated color.
- Resampling an amount onto a base uses the same rule over the base's offsets.
- Reason: a gradient has at most two visible colors at one offset, so two stops hold any edge, and an edge fades in or out in place.
- Rejected: writing the end value's own brush on the last frame. The edge would then pop in on that frame, and a tween away from a hard edge would still lose it on its first.

**`RelativePoint` strings go through `RelativePoint.Parse`.**
- The codec claims the string as the font codecs do, and leaves one that `Parse` rejects to the core as before.
- This changes strings without a percent sign: `"0.5,0.5"` is half a DIP, not the center.
- Reason: the same text would otherwise mean one thing in a XAML attribute and another in an animation of the same property. Code that relied on the old reading breaks, which a preview allows; the CHANGELOG names it as a breaking change.
- Rejected: dividing by 100 where the core finds a `%`, and leaving the rest relative. It fixes the reported case but keeps `"100,100"` at 10 000%.

**A number that is not finite becomes 0 pixels.**
- Reason: the core already turns a NaN end value into 0 (CORE-VALUES-011), and the codec already writes 0 for what `GridLength` cannot hold (BRIDGE-ACCORDION-017).
- Rejected: throwing when the tween is built. An ease can return NaN on any frame, so the write needs the guard anyway.

**The half-pixel inset leaves a sliver rather than nothing.**
- The inset is half a source pixel, or less where that would leave under 1/256 of a pixel, centered on the part.
- Reason: a sliver at a pixel's center samples that pixel. The probe drew the right color down to 1/1024 of a pixel on both the plain and the source-program path.
- Rejected: skipping the inset for thin parts, which brings the neighbors' colors back (BRIDGE-IMAGE-009).

**An empty image is handled where the image is placed, not in the rasterizer or the compiler.**
- Reason: a destination without area has nothing to draw on any path, and one check there covers the raster, the shader child and their scales.
- Rejected: clamping the raster to 1 × 1 pixel. It avoids the exception but divides by a zero scale and samples a pixel that is not in the image.

**The direct path is for a whole image only.**
- It applies when the child has no filters and its source rect is exactly the bitmap. The probe compared it with today's path at three placements under `Clamp` and `Decal`: no channel differed.
- Reason: sampling past a part's edge has to clamp or cut at that part, which the bitmap's own shader cannot do. The decision "A source image is copied whole…" stands for parts and for filtered images.
- Cropped photos, which `UniformToFill` usually makes, keep paying the per-frame cost for now. If task 5's measurement shows that it matters, it becomes a backlog line.
- Rejected for now: caching a cut image per source rect. It would help cropped photos, but adds a lifetime to manage.

**The canvas counts swaps whether or not it is attached, and the scene compares the count.**
- `Generation` moves on every change of `ShaderEffect`. The scene is given it on attach and on each swap, and `Play` compares it instead of the effect.
- Reason: comparing effects misses a swap away and back, which would play an animation whose handle has been canceled.

**A late completion is dropped on the UI thread.**
- `Resolve` does nothing once the handle ended or the canvas's generation moved on.
- `Resume` leaves a canceled animation alone on the render thread. `Timer.Resume` revives one, and a later animation of the same uniform cancels it there before its handle hears of it. Test: `ShaderCanvasTests.ResumingAReplacedAnimationDoesNotReviveIt`.
- Reason: the UI thread is where the app canceled, so its order is the one the app sees. BRIDGE-SHADERS-027 and -045 already ask for this.

## Spec changes

**`value-codecs.md`**
- BRIDGE-CODECS-012, new wording: "When the two gradients' stop offsets differ, both shall be resampled onto the union of their offsets, an offset that either holds more than once standing twice. Each stop shall be colored as its gradient is at that offset: interpolated between its neighbors with premultiplied alpha, or the nearest end stop's color beyond the ends; of two stops at one offset, the first shall take the gradient's first color there and the second its last."
- BRIDGE-CODECS-042: no new wording, since it refers to 012. Add the new test.
- BRIDGE-CODECS-025, add: "A string end value shall be read as `RelativePoint.Parse` reads it; one it rejects, or a relative value, shall be read by the core."
- BRIDGE-CODECS-027, add: "A frame with fewer than two numbers shall be written as an empty geometry."
- Decisions: the gradient and `RelativePoint` decisions above.

**`accordion-and-pane.md`**
- BRIDGE-ACCORDION-017, new wording: "When a tweened `GridLength` value falls below 0, such as a spring's overshoot, or is not finite, the codec shall write 0."

**`image-effects.md`**
- BRIDGE-IMAGE-009, add: "A region too thin for the inset shall be sampled at its middle."
- Add, after BRIDGE-IMAGE-004: "When an image's size is empty in either axis, the control shall draw nothing for it, in a filter or a transition, and rasterize nothing; a `Shader` transition shall sample it as transparent."
- Decisions: the inset and the empty image.

**`render-backends.md`**
- BRIDGE-BACKENDS-033, add: "A child whose chain is empty and whose source is its whole bitmap shall be sampled from the copy itself, with no surface of its own."
- Allocation: say that such a child allocates only its image shader.
- Decisions: extend "A source image is copied whole…" with the direct path and the times above.

**`shaders.md`**
- BRIDGE-SHADERS-027, new wording for its second sentence: "`Then` shall complete on the UI thread once the animation completes and stay pending after `Cancel`, a detach or an effect swap, a completion that had not yet reached the UI thread included."
- BRIDGE-SHADERS-045, add: "An effect swap before the canvas attaches shall cancel it too."
- Edge case on a queued `Animate`: add "nor when it was swapped away and back".

**`shine.md`**
- Add, after BRIDGE-SHINE-013: "A blended or program shine shall draw and redraw the whole of `Data`, also where it reaches past the shine's bounds."

## Tasks

Tasks 1 to 4 share no source, spec or test file. Task 5 follows task 4, as both edit the image tests.

1. **Codecs** (`Values/BrushCodec.cs`, `RelativePointCodec.cs`, `GridLengthCodec.cs`, `GeometryCodec.cs`; `value-codecs.md`, `accordion-and-pane.md`)
   - `CodecTests.AHardEdgeSurvivesATweenToAndFromOtherOffsets`: first, middle and last frame, with the edge at 0.5 and at 0
   - `CodecTests.ThreeStopsAtOneOffsetKeepTheOuterTwo`
   - `CodecTests.ARelativePointStringReadsAsXamlDoes`: `"50%,50%"`, `"20,10"`, `"+=0.1"`, `"none"`
   - `CodecTests.AGridLengthThatIsNotFiniteWritesZero`: an infinite end, `"+=abc"` and a NaN ease
   - `CodecTests.ANullGeometryTweenedToNoCoordinatesIsEmpty`
   - `BrushCompositionTests.AnAmountsHardEdgeStaysOnABaseWithTheSameEdge`
2. **Shader canvas handles** (`MonacoLabs.Presto.Avalonia.Controls/Controls/ShaderCanvas.cs`, `MonacoLabs.Presto.Avalonia.Controls/Controls/ShaderCanvasScene.cs`, `MonacoLabs.Presto.Avalonia.Controls/Shaders/ShaderAnimation.cs`; `shaders.md`)
   - `ShaderCanvasTests.ASwapBeforeTheAttachCancelsAQueuedAnimation`, with a swap away and back as a second case
   - `ShaderCanvasTests.ACompletionThatArrivesAfterTheEndIsIgnored`: cancel, swap and detach
3. **Shine** (`MonacoLabs.Presto.Avalonia.Controls/Controls/Shine.cs`, `MonacoLabs.Presto.Avalonia.Controls/Controls/ShineDrawOperation.cs`; `shine.md`). Hand the operation `Data.Bounds` from the UI thread, for its `Bounds` and its opacity layer.
   - `ShineTests.ABlendedOrProgramShineRedrawsItsDataPastItsBounds`: recolor it and read a pixel outside the bounds
   - `ShineTests.ABlendedShineWithoutASizeDrawsItsData`
   - `ShineTests` derives from `BridgeTestBase`; the pixel reads need `CompositorTestBase`.
4. **Thin and empty images** (`Controls/PrestoImageBase.cs`, `MonacoLabs.Presto.Avalonia.Controls/Controls/FilteredImage.cs`; `image-effects.md`)
   - `SpriteSheetTests.AOnePixelCellDrawsItsColor`
   - `FilteredImageTests.AOnePixelCropDrawsPlainFilteredAndThroughASourceProgram`
   - `ImageTransitionTests.AnEmptyDrawingTransitionsToAnImageInEveryKind`
5. **Whole images without filters** (`Rendering/Skia/SkiaFilterCompiler.cs`; `render-backends.md`)
   - `RenderBackendTests.AWholeUnfilteredChildDrawsAsItDidThroughItsOwnSurface`: compare with a child under a chain that changes nothing, for both tile modes
   - Measure a 2 048 px `Shader` transition in the Desktop gallery before and after, and record both numbers in the decision.
6. **CHANGELOG** entries, with the `RelativePoint` strings under breaking changes.
7. **Look at it on Desktop**: Photo viewer (each transition), Shader lab (a source program) and Foil cards. Nothing should look different.

## Open questions

None.
