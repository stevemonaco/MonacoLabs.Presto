# Canvas camera

## Why

Boards such as Figma's and Miro's have made one gesture familiar: the view lifts off, travels and lands on something else, so the user knows where it is. Presto has the hands-on half. `Transformable` pans, pinches, zooms with the wheel and coasts. It has no way to travel: `ZoomTo` and `PanTo` each stop the other (BRIDGE-TRANSFORMABLE-040), so an app cannot move and zoom at once, let alone frame an element.

Nor does a page show an infinite canvas. Arena pans and zooms a small board, and nothing changes its level of detail with the zoom.

## What

On `Transformable`:

- **`FlyTo(rect)`** and **`FlyTo(control)`** bring a part of the content into view, centered, with a margin. A long trip pulls back, travels and comes in again; a short one slides. It returns a handle to await or put on a timeline.
- **`FitTo()`** shows all the content.
- **Interruption.** A grab, wheel or pinch in mid-flight takes over from where the view stands. A new flight starts from there too.
- **`Zoom`** is readable as a `MotionValue`, so a control can fade or swap by zoom level.

Under reduced motion a flight cuts to its end, with a short fade.

A Demo page, `--page canvas`: a wall of about 500 cards in clusters. Far out, a cluster is a colored block with a name; closer, cards show a title; closer still, their full content. Clicking a card flies to it, arrow keys go to its neighbors, Escape flies back out, and a minimap follows and can be dragged. A tour plays five stops as one timeline.

## Decisions

- **The flight follows van Wijk and Nuij's zoom-and-pan path**, the one `d3.interpolateZoom` uses. Reason: it keeps the apparent speed constant, and its length gives a natural duration, so near and far trips feel alike. Rejected: easing scale and position separately, which sweeps the content past at a blur when zoomed in.
- **It extends `Transformable` and adds no camera type.** Reason: hand and flight move the same three numbers, and taking over in mid-flight is only simple when one object owns them.
- **Rotation returns to zero during a flight to a rectangle.** Reason: a rectangle has one upright framing.
- **Level of detail and culling stay in the sample.** Reason: what a card shows when it is small is the app's design. The page may show that culling belongs in the library; that would be its own proposal.

## Spec changes

**BRIDGE-TRANSFORMABLE**: requirements added for `FlyTo` by rectangle and by control, the path and its duration, `FitTo`, limits (the scale is clamped, and so is the pan), interruption, `Zoom` and reduced motion. BRIDGE-TRANSFORMABLE-040 names the new methods among those that drop a gesture.

## Tasks

1. The path as a pure function in the bridge, with unit tests: both ends exact, no zoom change, no movement, and symmetric there and back.
2. `FlyTo` and `FitTo`, with tests for clamping, a control under its own transform, a grab in mid-flight and a second flight.
3. `Zoom` as a motion value, with tests.
4. The Canvas page, its minimap and tour, with page tests, reduced motion included.
5. Look at the page on Desktop, wide and at 360 DIPs. Dragging and the touchpad need a check by hand, since DevTools sends neither.
6. Measure a flight across all 500 cards on Desktop (Release). The target is 60 fps.
7. GUIDE, `PublicAPI.Unshipped.txt` and ARCHITECTURE section 5.

## Open questions

- Is text sharp at the end of a flight and acceptable during it, when the content is scaled by a render transform? Look in task 2.
- Does a flight need the render thread? Proposed: start on the UI thread, as `Transformable` is, and decide on the numbers from task 6.
