# Schedule page

## Why

The Date picker page covers choosing a date; this one covers what a calendar app does with it. A day or week schedule is where motion earns its place: an event that is dragged, resized or joined by another changes the shape of its neighbors, and without motion the reader has to find everything again. It also exercises `Draggable`, layout transitions and `Presence` on the same elements, inside a scroller, which is where bugs between them show.

## What

A Demo page, `--page schedule`, under UI, Date & time. It shows a week of invented events on an hour grid, or one day; a page narrower than 560 DIPs always shows one day.

- **Move.** Drag an event to another time or day. It follows the pointer, a dashed slot shows where it would land in steps of 15 minutes, and a label in the hour gutter reads the time. A touch holds first, so the grid still scrolls. Escape puts it back.
- **Resize.** Drag an event's bottom edge, in the same steps, down to 30 minutes.
- **Overlaps.** Events that overlap share the column. When one arrives, leaves or grows, the others ease to their new widths, also while the drag is still under way.
- **Create, edit, delete.** A tap on an empty slot adds a one-hour event there. A tap on an event opens a card from it, where its title is edited and it can be deleted; the neighbors take the room back.
- **Now.** A line marks the current time and moves with it. Today scrolls to it and pulses its dot.
- **Day and week.** The switch widens the chosen day: its events ease to their new width while the others fade. Paging moves in the direction of travel.
- **Keyboard.** On a focused event the arrows move it, Shift with Up or Down resizes it, Enter opens it and Delete removes it.

Under reduced motion events land at once, and what comes and goes only fades.

## Decisions

- **The dragged event is free and its slot is what snaps.** Reason: an event that jumps in steps loses the pointer, while a slot that snaps says exactly where it would land. Rejected: snapping the event itself.
- **The neighbors lay out around the slot during the drag, not after it.** Reason: the drop then changes nothing but the event's own place, and the reader sees the result before letting go.
- **Layout decides every place, and `AnimateLayout` eases every change of it.** A panel turns a slot (day, start, length, lane) into a rectangle, and the page only writes slots. Reason: a move, a resize, a new neighbor and a change of view are then one code path, and each may interrupt another. It uses `PositionAndSizeCorrected`, so titles are not stretched.
- **An event is dropped with `Draggable.Reparent` into the panel it came from.** Reason: it measures where the event is drawn and flies it to its new slot; resetting the drag and letting the layout transition run would start from the slot it left.
- **Resizing is a second draggable, on the grip, whose Y is only a number.** Reason: touch, Escape and edge scrolling come with it. Rejected: `Thumb`, which has none of them.
- **Paging fades and moves each event through `Presence`.** Reason: the events are draggables, layout targets and `Presence` elements at once, so the page also shows that the three work together. Rejected: sliding the panel, which takes the grid lines along.
- **Overlapping events split the width of their cluster evenly.** Reason: it is predictable while a drag changes the cluster many times a second. Rejected: letting an event spread over free lanes to its right, which makes widths jump.
- **It opens on the working day, and a narrow page shows one day.** Reason: opened in the evening on the current time, the grid would be empty; and seven columns in 360 DIPs hold no text. Rejected: panning a week sideways, which competes with the drag.
- **No drag to create, recurring events or events past midnight.** Reason: they add calendar rules, not motion.

## Spec changes

The page showed that a draggable stopped its target's entrance and clamped a target not yet laid out, and that an exit ghost jumped with an ancestor that started to slide. BRIDGE-DRAGGABLE-134 to 136, CORE-ANIMATABLE-064 and 065 and BRIDGE-PRESENCE-EXIT-060 settle these. No spec owns sample code; its decisions go to the Gallery list in ARCHITECTURE section 5.

## Tasks

1. `ScheduleLanes` and `SchedulePanel`, with unit tests for clusters and lanes.
2. `ScheduleEvent`, `ScheduleBlock`, `SchedulePage` and its nav entry, with page tests: a drag that snaps and makes room, Escape, a resize, create, edit and delete, day and week, the keyboard, the now line and reduced motion.
3. Look at the page on Desktop, wide and at phone width.
4. ARCHITECTURE section 5, and any friction found to the backlog.

## Open questions

None.
