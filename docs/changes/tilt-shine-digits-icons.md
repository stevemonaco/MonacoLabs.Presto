# Tilt values, a shine, a drawable digit roll and an icon morph

## Why

An app building a playing card with foil and glow effects had to write by hand what Presto nearly provides. Its findings, most useful first:

1. The foil's light has to move with the card's tilt, and nothing exposes the tilt's angle. `PrestoAvalonia.ValueOf` reads an `AvaloniaProperty`, and `RotateX` and `RotateY` are shorthands.
2. `Tilt` listens on the control it turns, so near an edge the tilt moves the control out from under the pointer.
3. There is no shine or foil effect: a gradient clipped to a shape and moved by a `MotionValue`. This was most of the app's custom code.
4. `Recipes.RollDigits` needs a `TextBlock`, so a number in custom-drawn content needed its own odometer.
5. `MorphText` and `MorphGlyphs` have no counterpart for an icon, as in a button whose copy icon turns into a check beside "Copied!". The gallery's `CodePanel` builds exactly that by hand.

**Finding 2 is a bug, reproduced headless.** With the pointer 1 DIP inside any edge of a 200 × 200 control, at `Strength` 10 or 20, the control turned until hit testing missed it, sprang flat, was hit again on the next move and turned again: each of 8 successive moves flipped it on or off. The edge nearest the pointer always recedes. By projection, the band where this happens is about 4 DIPs wide at `Strength` 10 and 10 DIPs at 20.

## What

**A steady tilt.** Once the pointer is over the control, `Tilt` follows it until it leaves both the control and the control's untransformed layout slot. The slot does not move as the control turns, so the edge no longer flickers. No setting is needed.

**`Tilt.Over`**, an optional element to listen on instead of the control: a wrapper with a larger hit area, or one that carries the card's own place in a fanned hand. The angle is still measured from the control's slot.

**`PrestoAvalonia.TiltValue(control, axis, relative)`**, a `MotionValue` holding how far the control currently leans towards the pointer along an axis, in degrees, or as a share of `Tilt.Strength` with `relative` set. It follows the springs, so whatever it drives moves with the card.

**`Shine`**, a control laid over content that draws a gradient band clipped to a shape. `Position` moves the band across, so a `MotionValue` drives it through `Follow.Bind`. `TiltOf` names a tilted control to follow with no code:

```xml
<Panel Name="Card" presto:Tilt.Enabled="True">
    <Image Source="{Binding Art}" />
    <controls:Shine TiltOf="{Binding #Card}" CornerRadius="12" Angle="20" Stops="{StaticResource FoilStops}" RestOpacity="1" />
</Panel>
```

With its default stops it is a soft white glint; with rainbow stops it is a foil. `RestOpacity` sets how much of it shows while the card is flat: 0, the default, hides a glint until the card tilts, and 1 keeps a foil always visible. `Data` clips it to any geometry, and the existing `OpacityMask` handles a stamped pattern.

**`DigitRoll`**, the state of a rolling number without a control. `Recipes.RollDigits(roll, 1200)` plays it, and custom drawing reads its columns and redraws on `Changed`:

```csharp
foreach (var column in _score.Columns)
{
    // column.Leaving, column.Entering, column.Progress (eased, 0 to 1), column.Direction
}
```

`RollDigits` on a `TextBlock` pairs its characters with the same code and behaves as before.

**`Recipes.MorphIcon(path, to, hold)`** and **`{presto:MorphIcon}`** morph a `Path`'s icon into another geometry. With `hold` it shows the new icon that long and morphs back, for "Copied!":

```xml
<Path Data="{StaticResource CopyIcon}" Fill="{DynamicResource Ink}" presto:Animate.Cue="{Binding Copied}"
      presto:Animate.DoOnCue="{presto:MorphIcon To={x:Static presto:Draws.FilledCheck}, Hold=1100}" />
```

It works on filled and stroked icons. `Draws.FilledCheck` and `Draws.FilledCross` are the marks for a filled icon, beside the stroked `Draws.Check` and `Draws.Cross`.

The label beside it uses `{presto:MorphGlyphs}`, which already exists, and the button's width `Animate.ContentSize`.

**What does not change:** `Tilt`'s springs, perspective and defaults, `RollDigits` on a `TextBlock`, the text morphs, and `SubmitButton`, whose mark stays drawn rather than morphed.

## Decisions

- **Tilt holds on to the pointer through its layout slot.** The control's own hit test starts a tilt. After that the tilt ends only when the pointer is outside both the control and its slot. Reason: the slot is what the angle is already measured against (BRIDGE-EFFECTS-028) and the tilt cannot move it. Entering still goes through hit testing, so a covered control does not start to tilt. Rejected: making `Tilt.Over` the fix, which leaves the default broken; tracking the slot alone, as `Magnetic` does, which would tilt covered controls and ignore the visible part of a control whose own transform moves it off its slot.
- **`Tilt.Over` is for hit areas, and is optional.** Reason: a transformed or fanned card needs a still surface that the slot cannot provide. The name matches the `over` argument of `PointerProximityValue` and `PointerOffsetValue`.
- **The tilt's value is a `PrestoAvalonia` source.** It sits beside `PointerValue` and `ScrollValue`, and stops when the control detaches as they do. Both axes are positive towards the right and the bottom, like `PointerOffsetValue`, so the vertical value is `-RotateX`. Reason: one sign convention lets a caller combine the axes without knowing which way Avalonia turns. Rejected: a `ValueOf` overload for any shorthand, which would hook every shorthand write for one caller; exposing the target angle, which would jump ahead of the card.
- **`Shine` is a control, not an attached property or a recipe.** Reason: it draws its own layer between a card's art and its text, so it needs a place in the tree, and its position is state to drive rather than a timed animation. Rejected: extending `Shimmer`, whose `MaskSweep` hides and reveals the element itself.
- **The band moves by the gradient's start and end points, and is clipped by geometry.** Reason: Skia clamps stop offsets to 0–1, as `MaskSweep` found, and a geometry clip avoids the offscreen pass an opacity mask costs. One brush is changed in place per frame.
- **`RestOpacity` fades the shine by how far the card leans, and defaults to 0.** The opacity runs from `RestOpacity` when flat to 1 at full tilt, by the size of the tilt on both axes together. Reason: the default stops are a glint, which should not sit across a flat card, while a foil sets 1. Using both axes keeps the shine visible when the card leans across the band's direction, where `Position` stays at 0.5. It applies only with `TiltOf`, since a `Position` the app drives has no resting place. Rejected: a bool, which would make a glint pop in rather than fade; leaving it to the stops, which cannot depend on the tilt.
- **`Shine` blends with plain alpha.** Reason: it needs only Avalonia's own drawing, so it works on every head. Rejected for now: screen or overlay blending, which looks more like real foil but needs a custom Skia draw operation.
- **`Shine` ignores input and automation.** Reason: it covers the content it decorates.
- **`DigitRoll` lives in the bridge and is played by `RollDigits`.** Reason: the recipe's defaults come from `Recipes.Tokens`, which the core does not have, and one verb for both forms keeps their timing and reduced form alike. Rejected: a drawing control, which custom-drawn content cannot embed; a `MotionValue` of the number, which counts through the values between instead of rolling from old to new.
- **`MorphIcon` ends on the real geometry.** A permanent morph writes `Data` with `SetCurrentValue` and releases its animation, so the icon is the exact geometry and a binding survives. Reason: `MorphTo` ends on a resampled polyline (BRIDGE-SHAPES-022), which cuts an icon's curves. This is how the glyph recipes end too.
- **`MorphIcon` fits the destination into the source's bounds.** It scales uniformly and centers. Reason: `Draws.Check` sits in a 20 × 20 box and icon sets use 16 or 24, and `MorphTo` reads both in their own coordinates.
- **Filled marks are separate geometries.** `Draws.FilledCheck` and `Draws.FilledCross` are the stroked marks widened by a round pen of 0.12 of their box. Reason: in the spike, `Draws.Check` on a filled path drew as a solid wedge, and a heart morphing into it nearly vanished midway, while the widened marks read correctly from five filled icons (copy, play, heart, clock, bars). The widened check is one contour and the cross two, so both pair cleanly. Rejected: widening an open destination automatically, since icon data often leaves out the closing `Z` and would be widened by mistake.
- **`MorphIcon` always pairs contours for a filled icon.** Reason: `MorphTo` morphs two single figures as an open polyline from each one's first point (BRIDGE-SHAPES-022), which shrank the play icon midway and left a notch in the check's elbow. `MorphTo` itself keeps that form, which is right for drawn lines.
- **`MorphIcon` samples finer than `MorphTo`.** It flattens curves in steps of at most 1/64 of the icon's box and samples 2 points per unit of a 24-unit box. Reason: `MorphTo`'s defaults (.33 points per unit, 3-unit steps) suit display text. On a 24-unit icon they cut corners on the first frame and left an overlap with the exact check of only 0.82 to 0.91 on the last; at the finer setting it is 0.99, so the swap to the exact geometry does not show. A frame cost 10 to 58 µs and about 1 KB (headless, Release, 83 to 345 points). Four points per unit gained nothing.
- **A stroked icon with several figures morphs as its outline.** `MorphIcon` widens both ends by the path's own pen and draws them filled with its `Stroke` until the morph ends. Reason: `MorphTo` closes every figure when there are several, so a stroked copy or download icon gained lines on its first frame and ended as a triangle instead of a check; as outlines, copy, menu and download icons started within 0.987 overlap and ended at 0.994 or better. When both ends are one figure, the stroke morphs as it is, since a chevron or a square stays a clean line that way.
- **Playing again while held restarts the hold.** Reason: a second copy while the check shows should keep it there, not replay it, as `CodePanel` does.
- **Hover states are not given the same hold.** A `Motion.Hover` that moves its own element can still lose the pointer, including a `Lift` on a magnetic element, where the lift's `"Y"` also replaces the pull. Reason: `Motion` follows Avalonia's `:pointerover`, and BRIDGE-MAGNETIC already documents the wrapper that avoids it. This replaces the backlog's Tempo finding.

## Spec changes

**BRIDGE-EFFECTS** (`effects.md`)
- BRIDGE-EFFECTS-028 changed: the pointer is followed over the control, or over `Tilt.Over` when set, still measured against the control's layout slot.
- BRIDGE-EFFECTS-029 changed: "When the pointer is over neither the control nor its layout slot, or leaves the top level, both angles shall spring back to 0. With `Tilt.Over` set, they shall spring back when the pointer leaves that element."
- Added:
  - "A pointer resting or moving inside the control's layout slot shall not end a tilt it started, whatever the tilt does to the control's hit area."
  - "When `Tilt.Over` is not set, the control shall be listened on. When it changes, the tracker shall move to the new element."
- Edge case: a control its own `RenderTransform` moves off its slot is held by hit testing alone; put the transform on a wrapper and set `Tilt.Over`.

**BRIDGE-FOLLOW** (`follow.md`)
- Added:
  - "`PrestoAvalonia.TiltValue` shall hold the control's current tilt towards the pointer along `axis`, in degrees, or divided by `Tilt.Strength` when `relative` is true, positive towards the right and the bottom."
  - "It shall hold 0 while `Tilt` is disabled or reduced motion keeps the control flat, and when `Strength` is 0."
  - It stops and is released as the other sources are (BRIDGE-FOLLOW-074).

**New spec** `docs/specs/avalonia-bridge/shine.md` (`BRIDGE-SHINE`), owning `Shine`, depending on BRIDGE-EFFECTS, BRIDGE-FOLLOW and CORE-MOTIONVALUE:
- `Shine` shall draw its `Stops` as a band `Band` wide, as a share of its extent along `Angle`, clipped to `Data`, or to its bounds with `CornerRadius` when `Data` is null.
- `Position` 0 shall put the band just outside the leading edge, 1 just outside the trailing edge and 0.5 in the center.
- While `TiltOf` is set, `Position` shall follow that control's relative tilt projected onto `Angle`, 0.5 being flat, and stop when either leaves the tree.
- While `TiltOf` is set, the band shall be drawn at opacity `RestOpacity + (1 − RestOpacity) × min(1, m)`, with `m` the length of the control's relative tilt over both axes. Without `TiltOf`, `RestOpacity` shall have no effect.
- When `RestOpacity` is not set, it shall be 0. It shall be clamped to 0–1.
- It shall not take part in hit testing or appear in the automation tree.
- Under reduced motion, `TiltOf` shall leave the band at its flat position, drawn at `RestOpacity`. A `Position` the app sets is drawn as given.

**BRIDGE-RECIPES** (`recipes.md`), which also owns `DigitRoll`, `DigitColumn` and `MorphIconExtension`:
- `RollDigits(DigitRoll, …)` shall pair, stagger, format, restart and reduce as the `TextBlock` form does (-062, -064, -065, -069), raising `Changed` once per frame while it rolls.
- A column that does not change shall have equal `Leaving` and `Entering` characters, and a finished roll one settled column per character.
- `MorphIcon` shall morph the path's `Data` into `to`, fitted to its bounds, over `Tokens.Medium` with `Tokens.Ease`, and end on the exact geometry.
- On a path with a `Fill`, it shall pair contours as BRIDGE-SHAPES-032 to -036 do, whatever the number of figures.
- On a path with only a `Stroke`, it shall morph the stroke when both geometries have one figure, and otherwise the outlines both strokes draw, filled with the `Stroke`, restoring the path's own `Fill` and `Stroke` when the morph ends.
- The frames just after the start and just before the end shall match the exact icons they stand for to 0.95 of their area.
- With `hold`, it shall show `to` that long, morph back and release `Data`. Called again while held, it shall restart the hold.
- Reduced, it shall swap the icon at once, keeping the hold. Detached, it shall complete at once.
- `{presto:MorphIcon}` shall play on a cue, morphing to `To`. On a watched value it shall show `To` for `true` and the path's own icon for `false`, or the value itself when it is a `Geometry`, setting a first value at once.

**BRIDGE-RECIPES-MEDIA** (`recipes-media.md`)
- Added: "Each read of `Draws.FilledCheck` and `Draws.FilledCross` shall return a new geometry that draws, filled, what `Check` and `Cross` draw with a round pen of 0.12 of their 20 × 20 box."

## Tasks

1. **Steady tilt.** A regression test first: the pointer 1 DIP inside each edge and a corner, at `Strength` 10 and 20, with a rendered frame between moves so hit testing sees the turn; the tilt must hold across every move. Then the slot hold. Also test leaving the slot, leaving the window, and a covered control that must not start to tilt. The existing `TiltTests` pass unchanged.
2. **`Tilt.Over`.** Tests: a wrapper starts and ends the tilt; changing or clearing it moves the listeners; detaching the wrapper springs the control flat.
3. **`TiltValue`.** Tests: it matches `RotateX`/`RotateY` through a spring, both signs and `relative`; reads 0 when disabled and under reduced motion; releases with its scope; a per-frame allocation budget.
4. **Draft `shine.md`**, its index row, then `Shine`. Tests: rendered pixels at `Position` 0, 0.5 and 1; the corner and `Data` clips; `TiltOf` on both axes; `RestOpacity` 0, 0.5 and 1 when flat, half and fully tilted, and ignored without `TiltOf`; input passing through; an allocation budget per frame.
5. **`DigitRoll`.** Extract the pairing from `RollDigits`, then add the overload. Tests: `RollDigitsTests` unchanged; both forms give the same columns, delays and direction; a roll during a roll; the reduced form; `Changed` once per frame.
6. **`MorphIcon` and the filled marks.** An internal entry to the contour morph that takes the flattening step and always pairs. Tests: the spike's icons, filled and stroked, compared as pixels with the exact icon just after the start and just before the end, and never losing their ink midway; it ends on the exact geometry with its binding intact; hold, return and a restarted hold; fitting a 20 box into 16 and 24; the path's own `Fill` and `Stroke` restored; reduced and detached; each XAML spelling.
7. **Gallery.** A foil card page (tilt, a foil and a glint side by side, a score drawn with `DigitRoll`, a copy button) in both motion modes. Move `CodePanel`'s icon onto `MorphIcon` if it keeps its choreography. Visual check on Desktop, with a real mouse swept along the card's edges, since DevTools sends no hover.
8. **Docs.** `PublicAPI.Unshipped.txt`, GUIDE sections, `llms.txt`, and an AOT probe case for `Shine` and `DigitRoll`.

## Open questions

None.
