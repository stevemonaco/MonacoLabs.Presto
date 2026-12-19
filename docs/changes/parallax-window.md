# Parallax page: a window with real edges, and no rectangles

## Why

The user reviewed the Parallax page's pieces and two of them fall short.

- **Three rectangles** shows nothing the pictures above it do not show better. Nine controls move three plain boxes, and the numbers they teach are already in the guide and in each picture's caption.
- **Through the letters** was meant to feel like looking through a window from different angles. It does not, for two reasons:
  - It is one more picture that only answers the pointer, after Night crossing and Shadow box.
  - Its near field is wrong. The word is a hole in a sheet, but the only thing that reacts at its edge is a thin outline that slides as a flat copy. A real cut-out has thickness: moving your head hides one inner side of each letter and uncovers the other.

## What

### Through the letters becomes a train window

The word stays the window, in the same paper sheet and palette. Two things change.

**The land goes by on its own.** The sun and sky stand still, the far range creeps, the hills and firs pass faster, and now and then something close to the track sweeps by out of focus. It never ends and shows no seam. A small pause button rolls the train to a stop and starts it again.

**The letters have depth.** The sheet is thick, and the inner walls of every letter are drawn in perspective, lit from one fixed side. Moving the pointer moves the viewer: the walls on one side open up, the ones on the other close, and the land behind shifts the way it does when you lean at a window. The sliding outline and the painted-on inner shadow are gone.

The pointer stays only if the edges convince. If they do not (task 1), the walls are drawn for a viewer who stands still and the piece is about time alone.

With no pointer, on touch, the train runs and the viewer stands in the middle. Under reduced motion the train stands too, and the picture is a still with its walls in perspective.

### Three rectangles is removed

The card, its sliders and its printed XAML go, and nothing replaces them. Night crossing already shows pointer, scroll, drift and `Cover`, and The dive shows `ShiftY`. "How it's built" prints the XAML of all four pictures.

## Decisions

- **One camera decides everything.** With the viewer a distance D from the sheet, a thing at distance z behind it is drawn at s = D ÷ (D + z) of its size, and that one number gives:
  - how fast it goes by: s times the train's speed;
  - how far it shifts with the viewer: 1 − s of the viewer's movement, so its `Parallax.Depth` is −(1 − s);
  - for the back of the sheet, how the rear outline of the word is drawn: the front outline scaled by s about the viewer's position.

  Reason: the eye believes the edge only if it agrees with the land behind it. Rejected: tuning speed, depth and wall by hand for each layer, which is how the sliding outline came about.
- **The walls are real faces, not stacked copies.** Each piece of a letter's outline and its counterpart on the rear outline form one face, shaded by the direction it points relative to the light, and the whole is clipped to the front outline. Reason: a stem's left and right walls then have different tones, and the inside of the D turns smoothly from light to dark, which is what reads as solid. Rejected: many outlines drawn between front and back, which band and cannot be lit; `BoxShadow` or an inner shadow, which is the flat look being replaced.
- **The counters of the D and the A are part of the sheet.** Their outer sides are walls too, and one may hide the wall behind it. Reason: a counter without sides is the first thing that gives the trick away.
- **The land is made of `Marquee` strips inside the `Parallax` scene**, with `Gap` 0 and `PauseOnHover` off. Reason: `Marquee` already loops without a seam, pauses as a deceleration and stands still under reduced motion, and the scene moves the strip as it would any layer. It also proves that the two compose. Rejected: a new `ParallaxScene` input for endless travel. `Cover` and `ParallaxValue` rely on every input being bounded, and one sample is not a reason to give that up.
- **The strips are longer and taller than the window instead of using `Cover`.** Reason: the viewer moves much further than in the other pictures, and `Cover` counts a shift on both axes, so it would enlarge the land far too much. Strip lengths differ, so the layers never line up the same way twice in a row.
- **The viewer moves mostly sideways.** The pointer's vertical part counts for about a quarter. Reason: people lean along a window, and sideways travel is free because the strips loop, while vertical travel needs taller artwork. So the piece feeds `ShiftX` and `ShiftY` from the pointer itself instead of setting `Pointer`, and the walls read the same two values.
- **The pointer does not change the train's speed.** Reason: it already means where the viewer is, and one input should have one meaning.
- **Near things pass rarely.** A blurred pole or bush crosses every few seconds, never in a rhythm faster than one a second. Reason: it is what sells the speed, but a regular flicker is tiring and can be harmful.
- **The train can be paused, and it stops while the picture is out of view.** Reason: motion that starts by itself and never ends needs a way to stop it, and `Marquee` goes on ticking in a scroller when nobody can see it.
- **The teaching card is removed, not reworked.** Reason: a version worth having would be a fifth picture. Rejected: sliders on one of the existing pictures, which puts controls on a piece that should be looked at.

## Spec changes

No library behavior changes.

- **BRIDGE-PARALLAX**: the requirements that cite `ParallaxPageTests.TheLandscapeAndTheOutlineMoveOppositeWaysAndSettleBackInPlace` cite its replacement. The Decision on cost gets the new piece's frame rate.
- **BRIDGE-MARQUEE**: if task 3 shows that a strip under a `Parallax` depth needs a rule of its own, it becomes a requirement with a bridge test. That it ticks out of view goes to the backlog as a finding.
- **ARCHITECTURE §5**: the line on the page ("four finished pictures, then a card"), the line on the word's dark rim and the line on what the card prints are replaced by the decisions above.

## Tasks

1. **The edge, as stills.** The wall drawing alone over today's valley, with the viewer at the center, at both sides and in the corners, at 1400×1000 and 400×850. Start from D = 900, a sheet 60 thick and a viewer who moves 160 to either side, and adjust. The word may need a bolder cut, since its stems are only about 48 wide. The edge convinces when all of these hold:
   - every letter reads as cut through a thick sheet at each position, without motion to help;
   - opposite walls of a stem have clearly different tones, and curves have no visible facets;
   - the walls of the counters are there and are hidden where they should be;
   - no wall takes more than about a third of a stem;
   - the word stays readable, its front edge at 4.5:1 or better against whatever can be behind it.

   If it does not get there, drop the pointer as described above and say so in the result.
2. **The walls in motion.** Tests: at the center the walls of mirrored edges match; with the viewer at one side the walls on that side are narrower than on the other; the rear outline and the landscape move the same way; nothing is drawn outside the front outline.
3. **The train.** Layers, speeds and depths from the one table, the near pass, the pause button with a name for screen readers, and the stop while out of view. Tests: speed and depth of each layer agree with its s; the strips cover the window at the viewer's extremes over a whole loop; the engine idles while paused and while out of view.
4. **Reduced motion and touch.** Tests: the train stands, the walls keep their perspective, a touch moves nothing.
5. **Remove the rectangles.** The card, its code and styles, its test and its ARCHITECTURE line.
6. **The whole picture.** Contact sheets over time as well as over positions: six moments of the ride, the pointer's corners, both widths, both motion modes. Fix what reads wrong. Then the page's captions and "How it's built".
7. **Cost.** Frame rate on Desktop in Release at 1400×1000, measured as for the other pieces, with the train running and the viewer moving. The target is 60 fps. If it is missed, rasterize strips before simplifying the walls.
8. **By hand.** The backlog's mouse check is reworded for the new piece: lean slowly along the window and back, watch the stems of the N and the inside of the D, and leave the train running for a minute to look for a seam or a repeat.

The user judges the result at the end, above all the edge.

## Open questions

None.
