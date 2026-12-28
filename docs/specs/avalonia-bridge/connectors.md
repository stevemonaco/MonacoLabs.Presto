---
id: BRIDGE-CONNECTOR
title: Connectors
package: MonacoLabs.Presto.Avalonia.Controls
namespaces:
  - MonacoLabs.Presto.Controls
sources:
  - MonacoLabs.Presto.Avalonia.Controls/Controls/Connector.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/ConnectorSide.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/ConnectorShape.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/ConnectorGeometry.cs
  - MonacoLabs.Presto.Avalonia/Controls/ConnectorEnd.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/ConnectorFlow.cs
  - MonacoLabs.Presto.Avalonia.Controls/Controls/ConnectorLightDrawOperation.cs
types:
  - Connector
  - ConnectorSide
  - ConnectorShape
  - ConnectorFlow
tests:
  - ConnectorTests
  - ConnectorPulseTests
  - ConnectorGeometryTests
  - ConnectorEndTests
  - BridgeAllocationTests
upstream: []
depends:
  - BRIDGE-LAYOUT
  - BRIDGE-THREAD
  - BRIDGE-TRANSFORMS
  - BRIDGE-DRAGGABLE
  - BRIDGE-SHAPES
  - BRIDGE-SCENES
  - BRIDGE-REDUCED
  - BRIDGE-BACKENDS
  - CORE-TIMER
  - CORE-TIMELINE
---

# Connectors

## Purpose

A `Connector` is a control that draws a line between two others, stays attached while either moves, and sends light along the line. It sits in a panel over or under the controls it joins. It builds on the layout transitions of BRIDGE-LAYOUT, whose moves it keeps in step with the line, and on the `Draw` shorthand of BRIDGE-SHAPES. `Pulse()` sends one comet and returns its timer; `Flow` keeps a stream going.

## Requirements

### Ends and sides

- **BRIDGE-CONNECTOR-001** — `From` and `To` shall each name one control, and the line shall run from the middle of a side of the first to the middle of a side of the second, stopping at the edge of the box each is drawn in.
  - Tests: `ConnectorTests.TheLineRunsFromOneControlToTheOtherAndTakesNoRoomAndNoHits`, `ConnectorTests.EndsNamedInXamlAreJoined`, `ConnectorGeometryTests.EveryShapeRunsFromTheMiddleOfOneSideToTheMiddleOfTheOther`
- **BRIDGE-CONNECTOR-002** — Where a side is `Left`, `Top`, `Right` or `Bottom`, that end shall leave from that side, wherever the other control is.
  - Tests: `ConnectorGeometryTests.EveryShapeRunsFromTheMiddleOfOneSideToTheMiddleOfTheOther`
- **BRIDGE-CONNECTOR-003** — Where a side is `Auto`, that end shall leave from the side facing the other control on the axis along which the two boxes are further apart, and on the horizontal one when both are equal.
  - Tests: `ConnectorGeometryTests.AnAutoSideFacesTheOtherControlAcrossTheWiderGap`
- **BRIDGE-CONNECTOR-004** — When `From`, `To` or a side changes, the connector shall draw the new line in the next frame.
  - Tests: `ConnectorTests.ANewShapeOrSideIsDrawnInTheNextFrame`, `ConnectorTests.ANewEndIsJoinedInTheNextFrameAndTheOldOneIsLetGo`

### Shapes

- **BRIDGE-CONNECTOR-005** — A `Straight` line shall be one segment between its ends.
  - Tests: `ConnectorGeometryTests.EveryShapeRunsFromTheMiddleOfOneSideToTheMiddleOfTheOther`
- **BRIDGE-CONNECTOR-006** — A `Curve` shall leave and arrive square to its sides, bend further the larger `Curvature` is, and be a straight line at a `Curvature` of 0.
  - Tests: `ConnectorGeometryTests.ACurveLeavesAndArrivesSquareToItsSidesAndFlattensWithItsCurvature`
- **BRIDGE-CONNECTOR-007** — An `Elbow` shall leave and arrive square to its sides, run along the axes between them, and round each corner.
  - Tests: `ConnectorGeometryTests.AnElbowRunsAlongTheAxesBetweenRoundedCorners`
- **BRIDGE-CONNECTOR-008** — While a run beside a corner is shorter than twice the corner radius, the corner shall be rounded by half the run.
  - Tests: `ConnectorGeometryTests.ACornerRoundsNoFurtherThanHalfTheRunBesideIt`
- **BRIDGE-CONNECTOR-009** — A distance along the line shall be measured on the line as drawn, so equal distances are equally long on a segment, a bend and a corner.
  - Tests: `ConnectorGeometryTests.EqualDistancesLieEvenlyAlongTheLineWhateverItsBends`, `ConnectorGeometryTests.ASliceIsThePartOfTheLineBetweenTwoDistances`
- **BRIDGE-CONNECTOR-010** — The geometry shall never throw and never yield a NaN or infinite point for finite boxes, whether the controls overlap, share a center or have no size, and whatever `Curvature` is; a value that is not finite shall count as 0.
  - Tests: `ConnectorGeometryTests.NoArrangementOfTheEndsYieldsNaNOrThrows`

### Following

- **BRIDGE-CONNECTOR-011** — Each end shall be read from where its control is drawn: its layout slot through its own and its ancestors' render transforms, scroll offsets and moves, and into the connector's coordinates, whatever scales the connector.
  - Tests: `ConnectorTests.TheLineFollowsScrollingAndIsDrawnUnderAScaledAncestor`, `ConnectorTests.AConnectorUnderItsOwnTransformStillJoinsItsEnds`, `ConnectorEndTests.AnEndIsSeenThroughTransformsScaledAncestorsAndScrolling`, `ConnectorEndTests.AnEndIsMeasuredInTheCoordinatesOfAScaledLine`
- **BRIDGE-CONNECTOR-012** — While an end or an ancestor of it moves by layout, by scrolling, by a render transform or under a `Draggable`, its `Reparent` included, the line shall be drawn at its new place in the same frame.
  - Tests: `ConnectorTests.TheLineFollowsAMoveByLayoutInTheSameFrame`, `ConnectorTests.TheLineFollowsRenderTransformsOfAnEndAndItsAncestorsInTheSameFrame`, `ConnectorTests.TheLineFollowsTheTransformShorthandsInEveryFrame`, `ConnectorTests.TheLineFollowsADragInTheSameFrame`, `ConnectorTests.TheLineFollowsAReparentedCardThroughItsFlight`, `ConnectorTests.TheLineFollowsScrollingAndIsDrawnUnderAScaledAncestor`
- **BRIDGE-CONNECTOR-013** — When a layout transition starts a move that carries one end of an attached connector, or the connector itself, but not both alike, the move shall be eased on the UI thread, so the control and the line land in the same frame, through a retarget and a change of size too.
  - Tests: `ConnectorTests.TheLineFollowsALayoutTransitionInEveryFrameThroughARetarget`, `ConnectorTests.TheLineFollowsALayoutTransitionOfAnAncestorInEveryFrame`, `ConnectorEndTests.AnAncestorThatCarriesOnlyTheEndOrOnlyTheLineKeepsThemTogether`, `ConnectorEndTests.ACounterScaledChildIsMeasuredAsItIsDrawn`
- **BRIDGE-CONNECTOR-014** — When a layout transition starts a move that carries neither end, or an end and the connector alike, the move shall play on the render thread as BRIDGE-LAYOUT-009 has it.
  - Tests: `ConnectorEndTests.ATransitionThatMovesNoEndOrBothAlikeStaysOnTheRenderThread`
- **BRIDGE-CONNECTOR-015** — While the UI thread is blocked, a control moved under BRIDGE-CONNECTOR-013 shall stand still with its line.
  - Tests: `ConnectorEndTests.WhileTheUIThreadIsBlockedAConnectedControlStandsStillWithItsLine`
- **BRIDGE-CONNECTOR-016** — While a compositor animation moves an end or an ancestor of it, the end shall be read from the animation's playback mirror, which trails what the render thread draws, and the line redrawn at each step of the mirror and when the animation is reverted.
  - Tests: `ConnectorTests.TheLineFollowsACompositorAnimationFromStartToRevert`, `ConnectorEndTests.ACompositorAnimationIsReadFromItsMirror`
- **BRIDGE-CONNECTOR-017** — While `From` or `To` is unset, detached, not effectively visible or in another `TopLevel`, the connector shall draw nothing, and shall draw the line again in the first frame both are on screen.
  - Tests: `ConnectorTests.AHiddenEndTakesTheLineWithItUntilItIsShown`, `ConnectorTests.ALineHiddenWithItsEndsIsDrawnAgainWithThem`, `ConnectorTests.ADetachedEndTakesTheLineWithItUntilItIsBack`, `ConnectorTests.AnUnsetEndOrOneInAnotherWindowDrawsNothing`
- **BRIDGE-CONNECTOR-018** — While the connector is flattened by a transform that cannot be inverted, its ends shall have no place.
  - Tests: `ConnectorEndTests.AFlatLineSurfaceHasNoPlaceForAnEnd`
- **BRIDGE-CONNECTOR-030** — While neither end moves, the connector shall request no frames, and a redraw shall reuse the geometry it has.
  - Tests: `ConnectorTests.AConnectorAtRestRequestsNoFramesAndKeepsItsGeometry`
- **BRIDGE-CONNECTOR-031** — When the connector is detached, it shall let go of everything it listens to, and take it up again when attached.
  - Tests: `ConnectorTests.AConnectorThatLeavesAndReturnsFollowsAgain`, `ConnectorTests.ARemovedConnectorIsNotKeptAliveByItsEnds`, `ConnectorTests.ARemovedEndIsNotKeptAliveByTheConnectorThatHasLetGoOfIt`
- **BRIDGE-CONNECTOR-032** — The connector shall ask for no room in layout, draw outside its own bounds, and take no hits unless `IsHitTestVisible` is set.
  - Tests: `ConnectorTests.TheLineRunsFromOneControlToTheOtherAndTakesNoRoomAndNoHits`

### Pulses

- **BRIDGE-CONNECTOR-019** — `Pulse()` shall send one comet along the line from `From` to `To`, drawn as a slice of the line whose width and opacity fall from its head to nothing at its tail, at even speed over every bend unless an `ease` is given, and return a handle.
  - Tests: `ConnectorPulseTests.APulseIsACometThatRunsTheLineOnceAndTapersTowardItsTail`, `ConnectorPulseTests.APulseKeepsItsLengthAndSpeedRoundABend`, `ConnectorPulseTests.ThePulsesSettingsAreItsOwn`
- **BRIDGE-CONNECTOR-020** — The handle shall be a core `Timer`: awaitable, cancelable, registered with the current scope, driven by a timeline through `Sync`, and completed when the tail has reached the end of the line.
  - Tests: `ConnectorPulseTests.APulseCanBeAwaitedAndCanceled`, `ConnectorPulseTests.RevertingTheScopeAPulseStartedInTakesItBack`, `ConnectorPulseTests.APulseSyncedToATimelineIsPlayedSoughtAndTakenBackWithIt`, `ConnectorPulseTests.APulseIsACometThatRunsTheLineOnceAndTapersTowardItsTail`
- **BRIDGE-CONNECTOR-021** — Several pulses may run at once, and each shall run its own course.
  - Tests: `ConnectorPulseTests.SeveralPulsesRunAtOnceEachOnItsOwnCourse`
- **BRIDGE-CONNECTOR-022** — While an end moves, a running pulse shall keep its share of its way, the line's length plus its own, and follow the line's new shape.
  - Tests: `ConnectorPulseTests.ARunningPulseFollowsTheLineAsAnEndMoves`
- **BRIDGE-CONNECTOR-023** — When the connector is detached or hidden, itself or by an ancestor, and still is at the end of the dispatcher job, its playing pulses shall complete, so an await on one does not hang; a pulse started while it is off screen shall complete likewise.
  - Tests: `ConnectorPulseTests.LeavingTheScreenCompletesAPlayingPulse`, `ConnectorPulseTests.AMoveToAnotherParentKeepsThePulseRunning`, `ConnectorPulseTests.APulseOnAConnectorOffScreenCompletesAtOnce`
- **BRIDGE-CONNECTOR-035** — A paused pulse, as one a timeline drives is, shall not be completed by the connector leaving the screen.
  - Tests: `ConnectorPulseTests.LeavingTheScreenCompletesAPlayingPulse`

### Flow

- **BRIDGE-CONNECTOR-024** — While `Flow` is `Dashes`, the line shall be drawn dashed with its dashes traveling from `From` to `To`; while it is `Pulses`, evenly spaced comets of `PulseColor` shall travel over the line.
  - Tests: `ConnectorPulseTests.DashesTravelAlongTheLineAndBreakIt`, `ConnectorPulseTests.FlowingPulsesAreEvenlySpacedAndTravel`
- **BRIDGE-CONNECTOR-025** — While the connector is detached, hidden or has no line to draw, a `Draw` slice of nothing included, `Flow` shall request no frames, and shall go on once there is a line on screen.
  - Tests: `ConnectorPulseTests.AFlowRequestsNoFramesWhileThereIsNothingToSee`
- **BRIDGE-CONNECTOR-036** — While `ReducedMotion` is set, `Flow` shall request no frames, its dashes standing still and its comets not drawn, and shall follow a change of the flag as it runs.
  - Tests: `ConnectorPulseTests.AFlowStandsStillWhileTheReducedMotionFlagIsSet`
- **BRIDGE-CONNECTOR-037** — A pulse started while `ReducedMotion` is set shall light the whole line at once and fade over its duration.
  - Tests: `ConnectorPulseTests.UnderReducedMotionAPulseLightsTheWholeLineAndFades`
- **BRIDGE-CONNECTOR-038** — Where the renderer cannot vary a line's width, the light shall be drawn in segments of one width and opacity.
  - Tests: `ConnectorPulseTests.WithoutVaryingLinesTheLightIsDrawnSegmentBySegment`

### Drawing on

- **BRIDGE-CONNECTOR-026** — The `Draw` shorthand shall animate the visible slice of a connector's line as it does a `Shape`'s contour (BRIDGE-SHAPES-002), and the slice shall keep its share of the line while the line changes length; a revert shall show the whole line.
  - Tests: `ConnectorTests.DrawShowsAGrowingSliceOfTheLineAndARevertTheWholeOfIt`, `ConnectorTests.TheDrawnSliceHoldsItsShareWhileTheLineChangesLength`
- **BRIDGE-CONNECTOR-027** — An animated builder's properties shall apply to a connector's `Stroke`, `StrokeThickness` and `Curvature` as to any control's.
  - Tests: `ConnectorTests.StrokeThicknessAndCurvatureAnimateLikeAnyControlsProperties`
- **BRIDGE-CONNECTOR-039** — Light shall show only on the drawn slice, and the dashes shall keep their places on the line while `Draw` moves the start of the slice.
  - Tests: `ConnectorPulseTests.LightShowsOnlyOnTheDrawnSlice`, `ConnectorPulseTests.DashesStayPutWhileDrawMovesTheStartOfTheLine`

### Accessibility

- **BRIDGE-CONNECTOR-042** — A connector shall be no control element to automation, also while a pulse or a flow runs.
  - Tests: `ConnectorTests.ItIsNoAutomationElementAtRestOrWithLightRunning`

### Defaults

- **BRIDGE-CONNECTOR-028** — When a side is not set, it shall be `Auto`.
  - Tests: `ConnectorTests.AnUnsetSideFacesTheOtherControlAndTheLineIsAGrayCurve`
- **BRIDGE-CONNECTOR-029** (inherited) — An `Elbow` between sides that do not face each other shall run 20 DIPs out of a side before it turns.
  - Tests: `ConnectorGeometryTests.AnElbowRunsTwentyDipsOutOfASideThatFacesAway`
- **BRIDGE-CONNECTOR-033** — When they are not set, `Shape` shall be `Curve`, `Curvature` .5, `Stroke` gray and `StrokeThickness` 2.
  - Tests: `ConnectorTests.AnUnsetSideFacesTheOtherControlAndTheLineIsAGrayCurve`
- **BRIDGE-CONNECTOR-034** (inherited) — An `Elbow`'s corner radius shall be 12 DIPs.
  - Tests: `ConnectorTests.AnElbowsCornerStartsTwelveDipsBeforeTheTurn`
- **BRIDGE-CONNECTOR-040** (inherited) — When they are not set, `Flow` shall be `None` and `PulseColor` deep sky blue, and a pulse shall take `PulseColor`, be 80 DIPs long and last one second.
  - Tests: `ConnectorPulseTests.APulseTakesASecondWhenNoDurationIsSet`, `ConnectorPulseTests.AnUnsetConnectorHasNoFlowAndSendsABlueCometOfEightyDips`
- **BRIDGE-CONNECTOR-041** (inherited) — A flow shall travel 80 DIPs a second of engine time in either time unit, its dashes and gaps 8 DIPs long and its comets 80 DIPs long and 160 apart, at most 256 of them; a comet's head shall be twice `StrokeThickness` wide.
  - Tests: `ConnectorPulseTests.FlowingPulsesAreEvenlySpacedAndTravel`, `ConnectorPulseTests.DashesTravelAlongTheLineAndBreakIt`, `ConnectorPulseTests.APulseIsACometThatRunsTheLineOnceAndTapersTowardItsTail`

## Invariants

- The line's first and last points lie on the edges of the boxes its ends were measured at, in every shape.
- A layout transition and the connector's line are written by the same thread in the same commit.
- Which thread eases a move is chosen when the move starts and holds until it ends.

## Edge cases

- A rotated or skewed control is joined at the axis-aligned box around it.
- As two controls pass each other, an `Auto` side flips from one axis to the other in one frame.
- Two ends at one point give a line of no length: one point and empty slices.
- An `Elbow` that leaves two controls on one row back to back runs over itself where it returns.
- A move already in flight on the render thread when the connector is attached stays there until it ends or is retargeted, and is read from its mirror.
- A move under `PositionAndSizeCorrected` that began on the UI thread stays there through retargets after the connector has gone, until it settles.
- A compositor animation canceled part-way leaves pixels where its mirror no longer is, so the end is read as at rest.
- A pulse on a connector with an end missing runs its time unseen and completes as usual, so what waits for it goes on.
- A pulse left part-way by a paused, canceled or completed timeline stands where it is on the line, as any value a timeline has written does, until the timeline is reverted or the pulse canceled.
- A flow made visible again goes on from where it stopped.
- A move that starts from no size counter-scales the control's children by infinity, and an end that is such a child has no place until the size grows.

## Threading and lifetime

- Everything runs on the UI thread: the ends are measured, the geometry is built and the pulses tick there. Nothing is posted to the render thread but the drawing.
- Ends are read in `Visual.Render`, the last point before the commit. A `LayoutUpdated` handler may run before the transition's own, which is what inverts the move, and would draw one frame at the new slot.
- An end is registered while its connector is attached, holds both visuals strongly and is disposed on detach or when `From` or `To` changes. A disposed end no longer affects any transition.
- A pulse's timer and the timer of a flow run on the engine current when they start. Pulses are held only while they play or stand part-way, and a flow's timer is paused by the render that finds nothing to run, so neither keeps a detached connector alive.
- The light is a snapshot of points handed to a draw operation, which the render thread draws.
- While attached, each end listens to the visuals between its control and their nearest common ancestor, and between the connector and that ancestor: to their bounds, visibility, opacity and render transform, and to a mutable transform itself. A `GlassGroup` follows its panels with the same class (BRIDGE-GLASS), which is what needs the opacity. Composition moves raise no property change, so a layout transition and a compositor animation report each step of their mirrors, and the registry each track taken or dropped.
- `From` and `To` hold their controls as any property does, so a removed control lives until the property is changed or the connector goes.

## Reduced motion

- `Flow` is still: dashes stand where they are and comets are not drawn. It follows the flag while it runs, being persistent motion (BRIDGE-REDUCED). A pulse brightens the whole line at once and fades, its handle completes as usual, and it keeps the form it was started in.
- The line follows its ends whatever the flag, because an end that has moved without its line is wrong rather than calm. A layout transition that lands in one frame (BRIDGE-LAYOUT-041) takes the line with it.

## Allocation

- Measuring an end and rebuilding or slicing a line allocate nothing once the lists have grown to the line's size, and an unchanged line is not rebuilt (`ConnectorGeometryTests.ALineIsRebuiltOnlyWhenSomethingChangedAndAllocatesNothingOnceWarm`, `ConnectorEndTests.MovingAndMeasuringAnEndAllocatesNothingPerFrame`).
- A frame in which an end moves allocates at most 1600 bytes for its connector, whatever the shape: a new geometry and Avalonia's recording of it, measured at 1520 (`BridgeAllocationTests.AConnectorWithAMovingEndDrawsWithinBudget`).
- A frame with a flow running allocates at most 1250 bytes (median) for dashes and 2250 for two comets, measured at 1176 and 1952: Avalonia's recording of the line and its pen, and the snapshot of the comets' points (`BridgeAllocationTests.AConnectorsFlowDrawsWithinBudget`).
- A Release build on the desktop took about 0.3 µs to measure an end and 0.5 µs to rebuild a curve of 95 points.

## Provenance

- No upstream counterpart. The look follows Magic UI's Animated Beam; the behavior does not.

## Decisions

- **A control, not an attached property.** Reason: a line belongs to neither end, needs a place in the z-order, and several may leave one control. Rejected: `Connector.To` on the source.
- **A pulse is a slice of the same line with a tapering tail.** Reason: it then follows any bend at even speed. Rejected: a gradient brush moved across the bounds, as SVG beams do it, which runs unevenly on a curve and shows nothing useful on an elbow.
- **Ends are read from where controls are drawn, not from their layout.** Reason: a layout transition and a `Draggable` move the drawing only.
- **One connector joins two controls.** Reason: a graph editor needs routing, hit testing and selection, which are an app's rules. Rejected: a graph panel and routing around obstacles.
- **A layout transition that carries one end is eased on the UI thread.** The transition writes the composition `Translation` and `Scale` from its mirror on each tick, in the commit that also carries the line, instead of starting a render-thread animation. Reason: the line then follows in the same frame, which is what a connector is for. Measured on the Win32 desktop (Release, 60 Hz display, a linear move of 400 px in one second), comparing the drawn end with the line's end in every rendered frame, the error was 0.0 px throughout: own move, retarget, a moving ancestor, a UI thread loaded by 10 and 25 ms a frame, and one blocked for 300 ms. The headless frames agree to the pixel. Accepted deviation: such a move no longer survives a blocked UI thread and drops frames with a busy one; it stands still with its line, as BRIDGE-THREAD prefers an element that stands still whole to one that moves wrongly.
- **Rejected: replaying the move's curve on the UI thread.** The control stays on the render thread and the line is drawn where the mirror says the control is. In the same measurement the line trailed by a median of 14 ms and at most 50 ms (6 px and 13 px), by a median of 45 ms under a load of 25 ms a frame, and by 308 ms (123 px) across a block of 300 ms. Headless, where both threads share one clock, it trails by exactly one frame. A constant lead does not help, because the lag varied between 0 and 30 ms within one move.
- **Rejected: drawing the connector on the render thread.** Reason: a scene there cannot read another visual's animated offset without Avalonia's server internals, so it would need a second copy of every transition's timing, ancestors included, and would still not see drags and render transforms, which the UI thread owns. It would also lose `Draw` and the brushes a control's `Stroke` takes. Warping a line drawn on the UI thread with composition expressions fails where the ends share a row or a column, since no scale stretches a line of no extent.
- **A compositor animation of an end is followed from its mirror.** An animation the app put on the render thread by choice (BRIDGE-THREAD) stays there. Accepted deviation: the line trails it by the lag measured for the rejected replay, and the same holds for a move already in flight when the connector is attached; the error is gone once the move ends. Reason: the caller asked for that thread, and moving the animation off it would undo the request without a word. An app that wants the line exact animates the end on the UI thread.
- **Pulses run on the UI thread.** Reason: the line they are a slice of is built there, and the handle must sit on a timeline, whose children tick on the timeline's own engine; a timer of a scene's render-thread engine cannot. Accepted: pulses pause while the UI thread is blocked, as the line does. Rejected: a `CompositorScene`, which would keep pulses running along a line that has stopped following.
- **The handle of a pulse is a core `Timer`.** Reason: it can already be awaited, canceled, scoped and synced to a timeline, and unlike a particle effect a pulse can be sought, since it is drawn from the timer's progress. Rejected: a handle type of its own.
- **Leaving the screen completes a pulse rather than canceling it.** Reason: `Timer.Then` never completes after a cancel, so an await would hang; an effect launched from a control ends the same way (BRIDGE-PARTICLES). It waits for the end of the dispatcher job, so a move to another parent does not count. A paused pulse is left alone, because whoever paused it, usually a timeline, still drives it. Rejected: canceling, as the draft had it; pausing until the connector is back, which leaves the await waiting.
- **Flowing dashes are the line itself, and comets lie over it.** Reason: dashes over a solid line do not show, and a dashed line that stands still is still a line under reduced motion. The dash length is fixed in DIPs, not in multiples of the thickness, so a line animated toward no thickness does not break into thousands of dashes.
- **Comets are drawn without blending, in one color.** Reason: added light vanishes on a white background. `PulseColor` gives the flow a color from XAML, and a pulse takes its own where it means something, such as a failure.
- **A control that draws its own line, not a `Shape`.** `Connector` derives from `Control`, borrows `Stroke` and `StrokeThickness` from `Shape`, and draws the `Draw` slice as a shorter polyline. Reason: the ends are only right in `Render`, and `Shape` seals `Render` and builds its geometry during measure, so each move would cost a layout pass and read the ends too early; its dashes could not be re-applied from there, since writing a property while rendering throws. A slice cut from the line needs no re-applying when the length changes, and an own `Render` can draw pulses over the line. Rejected: deriving from `Shape` and re-applying the dashes when the geometry changes.
- **A connector is told of moves rather than looking for them.** Reason: it then costs nothing at rest and needs no frame of its own. Rejected: measuring the ends on every frame while attached; listening to `LayoutUpdated`, which every layout pass in the window raises.
- **An end is hidden only by what hides it apart from its line.** Visibility is checked below the common ancestor. Reason: hiding that ancestor hides the line too, and showing it again changes nothing the connector listens to, so a line dropped meanwhile would stay missing.
- **The defaults show a line.** A gray curve of 2 DIPs, where a `Shape` has no stroke. Reason: a connector with only its ends set should be visible on a light and a dark background. The corner radius is fixed, because nothing has asked for another.

## Non-goals

- A graph panel, routing around controls or other lines, hit testing and selection.
- Ends that are points or parts of a control, and labels or arrowheads on the line.
- Joining controls in different `TopLevel`s.

## Open items

None.
