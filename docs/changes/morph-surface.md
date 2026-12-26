# Morph surface

## Why

The Dynamic Island pattern, one small surface that becomes a timer, a call, a player and a pill again, is the clearest example of motion that keeps a user oriented. What makes it feel solid is that everything belongs to one object: size, corners, color and content move together, and an interruption bends the motion instead of restarting it.

Presto has the parts and no whole. `Animate.ContentSize` eases real layout size, `Presence` swaps the content, and corner radius and background can follow a value. An app has to line up three timings by hand, and nothing keeps the corners right while the size changes.

This is not a flight between two controls. The cross-fade of dissimilar shared elements stays a non-goal of BRIDGE-CONNECTED and BRIDGE-LAYOUT: here one control stays put and changes its content.

## What

A control, `MorphSurface`, a `ContentControl` that morphs whenever its content changes.

- **Shape.** Size, `CornerRadius`, `Background` and `BoxShadow` go to the new content's values on one spring. The surface grows from its own alignment, so a centered pill opens evenly to both sides.
- **Content.** The old content blurs, shrinks slightly and fades as the new one does the reverse. Both are laid out at their final size, so text never reflows.
- **Shared pieces.** An element with the same `MorphSurface.Key` in both contents, an album cover or a name, glides from one place to the other instead of fading.
- **Interruption.** A change in mid-morph starts from the size, corners and speed on screen.
- **Looks per content.** Content sets the surface's corners and color through attached properties, so each state's template says what the surface becomes.

Under reduced motion the shape lands at once and the contents cross-fade.

A Demo page, `--page island`: a pill at the top of a phone frame that goes through a timer, an incoming call, a player and a file upload, by button or by itself, and a button that opens into a form where it stands.

## Decisions

- **Size is real layout size, built on the content size transition.** Reason: neighbors make room as it grows, and corners and text are never stretched. Rejected: a scaled FLIP, whose corners and shadow scale with the control (BRIDGE-LAYOUT-026).
- **One spring drives the shape; the content has its own timing.** Reason: a shape may overshoot, but text that overshoots its opacity or blur looks like a fault.
- **Corners stay a pill while the height changes, when both ends are pills.** Reason: a radius eased from 18 to 40 beside a height eased from 36 to 80 agrees only at its ends. The radius is limited to half the drawn height.
- **Keys are looked up inside the surface only.** Reason: both contents are present during a morph, so none of `Connected`'s rules on arrival, roles and windows are needed.

## Spec changes

- A new spec, `avalonia-bridge/morph-surface.md` (BRIDGE-MORPH), drafted before the code.
- **BRIDGE-CONTENTSIZE**: a resize that is retargeted keeps its velocity when its ease is a spring, which it does not today (Task 1 findings).

## Tasks

1. **Build the island from today's parts**, in the sample only: `Animate.ContentSize`, `Presence` and `Follow` on the corners. Write down what cannot be done or looks wrong. If little is missing, this becomes a recipe and a page, and the control is dropped.
2. The draft spec, limited to what task 1 showed.
3. `MorphSurface`: shape and content. Tests: it lands exactly on the new size, text does not reflow, a change in mid-morph does not jump, and corners stay within half the height.
4. Shared pieces, with tests for a key on one side only, two with one key, and an interruption.
5. The Island page, its tests, and a look at it on Desktop at full and at 0.1× speed, wide and at 360 DIPs.
6. GUIDE, `PublicAPI.Unshipped.txt`, the NativeAOT probe and ARCHITECTURE section 5.

## Task 1 findings

Verdict: control

The island was built from `Animate.ContentSize`, `Presence` and `Follow` in the gallery (`Showcase/Pages/IslandPage`, `--page island`). It works at rest and for one morph at a time that grows. It breaks when the surface shrinks or is interrupted, and the album cover cannot glide. None of that can be put right from app code.

Measured headless at 16 ms a frame, layout rounding off, with one spring (bounce .25, 500 ms), and checked on Desktop at full speed with a log of every layout pass and at 0.05x with screenshots. Sizes in DIPs: Idle 120 × 36 (radius 18), Timer 224 × 36 (18), Call 276 × 76 (38), Player 276 × 152 (32), Upload 256 × 64 (32).

### Cannot be done with today's parts

- **A resize does not keep its velocity.** `ContentSizeTransition.Play` cancels its mirror and starts the ease from rest. Idle to Call, retargeted to Player after 8 frames: the width goes from 11.1 a frame to 2.5, then 3.1 and 3.8, while the corner radius goes from 1.4 a frame to 1.8. Idle to Player, retargeted to Idle: the width turns from +11.1 to -5.6 in one frame, while the radius goes on from 27.6 to 28.4 before it turns. Desktop shows the same. Size and look are out of step from then on. **BRIDGE-CONTENTSIZE needs the velocity change**, per axis, as `Follow` has it (BRIDGE-FOLLOW-005).
- **The old content spills out of a surface that shrinks.** A ghost is clipped to the host only when the swap comes during a resize (`Presence.Clips` asks `ContentSizeTransition.Clips`, which knows only hosts resizing now). A swap at rest has no such clip. Player to Idle: after 5 frames the ghost reaches 30 past the surface's right edge at opacity .24, after 7 frames 55 at .10. Call to Idle on Desktop shows the green button half outside the pill, on the wallpaper. Where there is a clip, it keeps the size the box had at the swap (BRIDGE-PRESENCE-EXIT-018), so it would not follow a shrinking surface either, and it is a rectangle, not the rounded shape. `ClipToBounds` on the host is no way out, as it also cuts off the shadow.
- **A piece cannot glide.** The cover was tried with `Connected.Key` in Call and Player. It does fly, but inside the arriving content, whose fade, blur and delay it takes on, while the ghost of the old content fades out with its own copy of it. On screen one cover fades away and another fades in. `Presence` animates a content as a whole and has no way to leave a piece out.

### Looks wrong

- **Content is pinned to the top left.** The child is held with a right and bottom margin, so in a centered surface both contents slide sideways with its left edge: the new one 74 to the left from Idle to Player, the ghost 59 to the right in the 10 frames it is visible from Player to Idle. The surface itself stays centered (its center is constant; with layout rounding on it wavers by .5).
- **The look runs one frame ahead of the size.** `Follow` starts at the value change and the resize in the layout pass of the next frame, after that frame's tick. The first frame draws radius 18.7 at a height of 36, and mid-morph the look is up to 9% of the change ahead (14 of the 156 of width). On Desktop it was 2 to 6% on a warm morph and 26% on the first one, whose first frame was slow. The offset is constant in time, so it is slight on its own. A test that clicks through the headless window lays out before the next tick and does not show it.
- **Corners are a pill only while nothing interrupts.** With both radii set by hand to half the height (18 and 38), radius and half height agree within .01 in every frame, as both are linear in one spring. After Call is retargeted to Idle they differ by up to 3.5 (29.3 at a half height of 25.8). Too large a radius still draws as a pill; too small a one does not, and the frame's lead makes it up to 1.8 too small when a pill shrinks (worked out from the largest step in half height, not seen on screen). The app also has to know each content's height to set the radius.
- **Interrupted quickly, the surface is empty.** The new content waits 80 ms and is at opacity 0 when it is swapped out again, so it leaves no ghost (BRIDGE-PRESENCE-EXIT-006): with a change every 3 frames the first content fades out and nothing is seen until the last one enters. The ghosts themselves are right: two at once each ended on its own, and none was left over.
- **An axis whose content fills the space lands at once.** With 276 of room for the 276 wide Player, the width jumps from 120 to 276 in one frame while the height eases (BRIDGE-CONTENTSIZE-032). With a little more room, the overshoot is cut off flat at the space there is.
- **The reduced form of a spring is a trap.** `WhenReduced(reduced => reduced.Duration(0))` keeps the builder's spring, which sets its own duration, so the resize still played in full while the followed values snapped. It takes `.Duration(0).Ease(Eases.None)`.

### Works

- Uninterrupted, width, height, corners, fill and shadow are at the same share of the way in every frame, apart from the one frame above.
- Followed springs keep their velocity when retargeted, for corners, fill and shadow.
- Overshoot of the surface behaves. It goes 4.4 past the width and 3.3 past the height, the content's clip goes with it, and text neither moves on its own nor reflows: every text block keeps its final bounds from the first frame. Opacity, scale and blur have an ease of their own and do not overshoot. Shrinking to Idle, the surface dips to 115.6 × 32.7, so content that reaches the edges is clipped by up to 4.4.
- Under reduced motion, with the reduced form above, size, corners, fill and shadow are at their end in the first frame while the contents cross-fade over 200 ms.
- Landing is exact in every state, under full and reduced motion (`IslandPageTests`).

### What an app has to write

Three builders, a record with a look per state, a styled property to follow it, four bindings to one spring, and two style setters for the swap. Five numbers are matched by hand (the spring's bounce and duration, 280 ms in after 80 ms, 180 ms out), and each pill's radius to its height. It is not much code, but it cannot reach the behavior above.

### What the spec has to cover

1. One clock for size, corners, fill and shadow: they start in the same frame, and when retargeted each goes on from the value and velocity drawn.
2. Corners limited to half the drawn height, so a pill is asked for with any large radius and stays one, also when interrupted or with a frame's lead.
3. Both contents clipped to the surface as it is drawn now, rounded corners included, without clipping its shadow.
4. Both contents anchored by the surface's alignment, so centered content stays centered while a centered surface opens or closes. Each is laid out at its own final size.
5. Interruption: a content swapped out part way leaves from the opacity it had, and quick changes in a row leave nothing behind.
6. Shared pieces: a keyed piece is left out of the fade of both contents and moves between its two places at full opacity.
7. Reduced motion: the shape lands in one frame, the contents cross-fade, and no reduced form has to be written by hand.
8. A content that fills the space available: say whether that axis eases or lands.
## Open questions

- Is a control needed at all? Yes: see Task 1 findings.
- A layout pass per frame is fine for a pill. What does it cost around a large form? Measure in task 3.
