# Connectors

## Why

A line that joins two controls, with light running along it, is one of the signature effects of current web component kits ([Magic UI's Animated Beam](https://magicui.design/docs/components/animated-beam)). It explains pipelines, integrations and agent workflows better than any static diagram. Presto cannot do it. A motion path captures its geometry when it is made and converts no coordinates (BRIDGE-SHAPES-013), so a line between two controls breaks as soon as one moves, and nothing runs a gradient along a stroke: `Shine` sweeps a straight band across a shape.

The web versions mostly join things that stay put. Presto moves controls all the time, with drags, layout transitions and springs, so a connector that stays attached through all of them would go further than its models.

## What

A control, `Connector`, placed in a panel over or under the controls it joins.

- **Ends.** `From` and `To` name two controls. Each end leaves from a side, or from the side facing the other control (the default), and stops at the control's edge.
- **Shape.** `Straight`, `Curve` or `Elbow` with rounded corners. `Curvature` bends a curve.
- **It stays attached.** While either control moves, by layout, a transform, a drag or a layout transition, the line follows in the same frame.
- **Pulse.** `Pulse()` sends a comet of light along the line once and returns a handle, so it can sit on a timeline or be awaited. Several may run at once. `Flow` keeps a steady stream going, as dashes or pulses.
- **Drawing on.** The `Draw` shorthand works on it as on a `Shape`, so a connector can arrive by drawing itself.

An animated builder's properties apply to its `Stroke`, `StrokeThickness` and `Curvature` as to any control's.

Under reduced motion `Flow` is still, and a pulse brightens the whole line and fades.

A Demo page, `--page pipeline`, shows a build pipeline: draggable nodes, pulses that carry work from node to node, a node that fails and turns its line red, and a node added in the middle, whose lines redraw themselves.

## Decisions

- **A control, not an attached property.** Reason: a line belongs to neither end, needs a place in the z-order, and several may leave one control. Rejected: `Connector.To` on the source.
- **A pulse is a slice of the same line with a tapering tail.** Reason: it then follows any bend at even speed. Rejected: a gradient brush moved across the bounds, as SVG beams do it, which runs unevenly on a curve and shows nothing useful on an elbow.
- **Ends are read from where controls are drawn, not from their layout.** Reason: a layout transition and a `Draggable` move the drawing only.
- **One connector joins two controls.** Reason: a graph editor needs routing, hit testing and selection, which are an app's rules. Rejected: a graph panel and routing around obstacles.

## Spec changes

A new spec, `avalonia-bridge/connectors.md` (BRIDGE-CONNECTOR), drafted before the code: ends and sides, the three shapes, following, pulses and their handle, flow, drawing on, detached or hidden ends (the line hides), reduced motion and allocation. BRIDGE-SHAPES gains `Connector` as a target of `Draw`.

## Tasks

1. **Spike following a compositor animation.** Move one end with `AnimateLayout` and check that the line stays on it. The render thread owns that position, so the UI thread may only know where the control will land. This settles the first open question.
2. The draft spec.
3. Geometry: sides, the three shapes and length along the line. Unit tests, including overlapping controls and equal centers.
4. `Connector` and following, with headless tests for a move by layout, by transform, by drag, by layout transition and under a scaled ancestor.
5. `Pulse` and `Flow`, with tests for several at once, awaiting, detaching mid-pulse and reduced motion.
6. The Pipeline page, its tests, and a look at it on Desktop, wide and at 360 DIPs.
7. GUIDE, `PublicAPI.Unshipped.txt`, the NativeAOT probe and ARCHITECTURE section 5.

## Open questions

- How does the line follow an end the render thread is moving? The candidates are to draw the connector there with the same timing, to run that end's transition on the UI thread, or to replay its known curve on the UI thread and accept being up to a frame off. Task 1 decides.
- Do pulses run on the render thread, so they survive a busy UI thread? It depends on the same answer.
