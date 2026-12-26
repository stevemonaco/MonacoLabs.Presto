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
- **BRIDGE-CONTENTSIZE**: a resize that is retargeted keeps its velocity when its ease is a spring, if the spike shows that it does not today.

## Tasks

1. **Build the island from today's parts**, in the sample only: `Animate.ContentSize`, `Presence` and `Follow` on the corners. Write down what cannot be done or looks wrong. If little is missing, this becomes a recipe and a page, and the control is dropped.
2. The draft spec, limited to what task 1 showed.
3. `MorphSurface`: shape and content. Tests: it lands exactly on the new size, text does not reflow, a change in mid-morph does not jump, and corners stay within half the height.
4. Shared pieces, with tests for a key on one side only, two with one key, and an interruption.
5. The Island page, its tests, and a look at it on Desktop at full and at 0.1× speed, wide and at 360 DIPs.
6. GUIDE, `PublicAPI.Unshipped.txt`, the NativeAOT probe and ARCHITECTURE section 5.

## Open questions

- Is a control needed at all? Task 1 answers it.
- A layout pass per frame is fine for a pill. What does it cost around a large form? Measure in task 3.
