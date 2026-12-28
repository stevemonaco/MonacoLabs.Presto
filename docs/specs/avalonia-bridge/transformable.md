---
id: BRIDGE-TRANSFORMABLE
title: Transformable (pan, pinch-zoom, rotate)
package: MonacoLabs.Presto.Avalonia
namespaces:
  - MonacoLabs.Presto.Gestures
sources:
  - MonacoLabs.Presto.Avalonia/Gestures/Transformable.cs
  - MonacoLabs.Presto.Avalonia/Gestures/TransformableParams.cs
  - MonacoLabs.Presto.Avalonia/Gestures/PanBounds.cs
  - MonacoLabs.Presto.Avalonia/Gestures/WheelZoom.cs
  - MonacoLabs.Presto.Avalonia/Gestures/TransformMath.cs
  - MonacoLabs.Presto.Avalonia/Gestures/ZoomPath.cs
  - MonacoLabs.Presto.Avalonia/Gestures/ZoomView.cs
  - MonacoLabs.Presto.Avalonia/Gestures/GestureOwners.cs
  - MonacoLabs.Presto.Avalonia/PrestoAvalonia.cs
  - MonacoLabs.Presto.Avalonia/AnimateExtensions.cs
types:
  - Transformable
  - TransformableParams
  - PanBounds
  - WheelZoom
tests:
  - TransformableTests
  - TransformMathTests
  - ZoomPathTests
  - BridgeAllocationTests
  - ScopePruningTests
  - SwipeTests
upstream: []
depends:
  - CORE-ANIMATABLE
  - CORE-INERTIA
  - CORE-SCOPE
  - CORE-REDUCED
  - CORE-TIMER
  - CORE-TIMELINE
  - CORE-MOTIONVALUE
  - BRIDGE-TRANSFORMS
  - BRIDGE-HELPERS
  - BRIDGE-TOKENS
  - BRIDGE-DRAGGABLE
---

# Transformable (pan, pinch-zoom, rotate)

## Purpose

Direct manipulation of one control: one pointer pans it, two pan, pinch-zoom and rotate it about their midpoint, and the mouse wheel, double-tap and macOS trackpad zoom it. The transform is written through an `Animatable` (CORE-ANIMATABLE) over the `X`, `Y`, `Scale` and `Rotate` shorthands (BRIDGE-TRANSFORMS); on release pan and rotation coast through `Inertia` (CORE-INERTIA) while scale springs back into its limits. It is also a camera over its content: `FlyTo` and `FitTo` travel to a part of it, and `Zoom` exposes the scale as a `MotionValue` (CORE-MOTIONVALUE). It is the multi-touch counterpart of `Draggable` (BRIDGE-DRAGGABLE), sharing its verbs and callback names. Also specifies `PrestoAvalonia.CreateTransformable` and its `CreateTransformable` extension.

## Requirements

### Creation and ownership

- **BRIDGE-TRANSFORMABLE-001** — When `CreateTransformable` is called, the bridge shall ensure the frame pump is initialized, create the transformable with `new TransformableParams()` when `parameters` is null, and start listening on the trigger at once (enabled).
  - Tests: `TransformableTests.SpreadingTwoFingersDoublesTheScaleAndKeepsTheirMidpointFixed`
- **BRIDGE-TRANSFORMABLE-002** — When the target is already driven by a live `Draggable` or `Transformable`, `CreateTransformable` shall throw `InvalidOperationException` whose message names the live owner's type and `Transformable`; likewise `CreateDraggable` on a target driven by either.
  - Tests: `TransformableTests.ADraggableAndATransformableCannotShareATargetUntilOneIsReverted`, `TransformableTests.ASecondGestureOfTheSameTypeCannotShareATargetUntilTheFirstIsReverted`
- **BRIDGE-TRANSFORMABLE-094** — When `MinScale` is not positive or `MaxScale` is below `MinScale`, `CreateTransformable` shall throw `ArgumentOutOfRangeException` and claim nothing.
  - Tests: `TransformableTests.ScaleLimitsThatAreNotPositiveOrAreReversedThrow`
- **BRIDGE-TRANSFORMABLE-003** — When a transformable is reverted, the target shall be released so that a `Draggable` can then be created on it.
  - Tests: `TransformableTests.ADraggableAndATransformableCannotShareATargetUntilOneIsReverted`
- **BRIDGE-TRANSFORMABLE-004** — When created inside a `Scope`, the transformable shall register with that scope so reverting the scope reverts it.
  - Tests: `TransformableTests.RevertingTheScopeItWasCreatedInRevertsIt`
- **BRIDGE-TRANSFORMABLE-005** — The transformable shall capture `Engine.Current` at creation and use that engine for time, precision, defaults and reduced motion in every later pointer event.
  - Tests: untested

### Pointer tracking

- **BRIDGE-TRANSFORMABLE-006** — The transformable shall read pointer positions in the target's visual parent space, and shall ignore every pointer event while the target has no visual parent.
  - Tests: `TransformableTests.SpreadingTwoFingersDoublesTheScaleAndKeepsTheirMidpointFixed`
- **BRIDGE-TRANSFORMABLE-007** — While two pointers are tracked, a third pointer's press shall be ignored and left unhandled, and its moves shall change nothing.
  - Tests: `TransformableTests.AThirdFingerChangesNothing`
- **BRIDGE-TRANSFORMABLE-008** — A mouse press shall be tracked only with the left button pressed and no other pointer tracked; while a mouse is tracked a touch or pen press shall be ignored. Pen counts as touch.
  - Tests: `TransformableTests.AMouseDragPansOnceZoomedIn`
- **BRIDGE-TRANSFORMABLE-009** — When a second pointer lands, or a single pointer lands while `Pan` is on and the transform is settling or in flight, `PanAtRest` is on, or `Scale` exceeds `MinScale`, the transformable shall grab: stop running animations, set `IsManipulating`, capture every tracked pointer to the trigger, reset velocity and invoke `OnGrab` once.
  - Tests: `TransformableTests.SpreadingTwoFingersDoublesTheScaleAndKeepsTheirMidpointFixed`, `TransformableTests.OnceZoomedInAOneFingerDragPansRatherThanSwipingAnEnclosingCarousel`
- **BRIDGE-TRANSFORMABLE-010** — While `PanAtRest` is false and `Scale` is at `MinScale` with nothing settling, a single pointer's press and moves shall be neither handled nor captured, so ancestors receive them; a mouse press at rest shall not be tracked (so releasing outside the trigger never locks out later panning or pinching), and a pending single touch or pen press shall be cleared if released or capture-lost anywhere in its `TopLevel` (including handled events).
  - Tests: `TransformableTests.AtRestAOneFingerDragIsLeftToAncestors`, `TransformableTests.UncapturedMousePressAtRestDoesNotLockOutSubsequentPan`, `TransformableTests.UncapturedTouchReleasedOutsideTriggerDoesNotCausePhantomPinch`
- **BRIDGE-TRANSFORMABLE-011** — When a pointer press or move is taken by the transformable, it shall mark the event handled and call `PreventGestureRecognition()`, so an ancestor's swipe recognizer (e.g. a `Carousel`) does not steal the capture.
  - Tests: `TransformableTests.OnceZoomedInAOneFingerDragPansRatherThanSwipingAnEnclosingCarousel`
- **BRIDGE-TRANSFORMABLE-012** — When a pointer touches the target during a release or settle, the transformable shall stop it where it is, grab (even at `MinScale` with `PanAtRest` off) and not invoke `OnSettle` for the interrupted release.
  - Tests: `TransformableTests.ATouchDuringAReleaseStopsItAndGrabsFromWhereItIs`
- **BRIDGE-TRANSFORMABLE-068** — When it captures a pointer on a grab (BRIDGE-TRANSFORMABLE-009) or as a further pointer while manipulating, the transformable shall report it to the gesture arena as grabbed (BRIDGE-GESTURES-014) until it releases it, so a `Swipe` row around a zoomed-in target leaves its pan alone.
  - Tests: `SwipeTests.ASwipeLeavesAPressAZoomedInTransformableInsideTheRowTook`

### Manipulation

- **BRIDGE-TRANSFORMABLE-013** — While one pointer is manipulating and `Pan` is on, each move shall translate the target by the pointer's movement in parent space.
  - Tests: `TransformableTests.AMouseDragPansOnceZoomedIn`, `TransformableTests.OnceZoomedInAOneFingerDragPansRatherThanSwipingAnEnclosingCarousel`
- **BRIDGE-TRANSFORMABLE-014** — While two pointers are manipulating, each move shall pan by half the moving pointer's displacement (when `Pan` is on), zoom by the ratio of the pointers' distance after to before (when `Zoom` is on) and turn by the change of their angle (when `Rotate` is on), all about the pointers' current midpoint, keeping the content point under that midpoint fixed.
  - Tests: `TransformableTests.SpreadingTwoFingersDoublesTheScaleAndKeepsTheirMidpointFixed`, `TransformableTests.MovingBothFingersTogetherPans`, `TransformableTests.TurningTwoFingersRotatesOnlyWhenRotateIsOn`, `TransformMathTests.FocalUpdateKeepsTheContentPointUnderTheFocalPointFixed`
- **BRIDGE-TRANSFORMABLE-015** — When `Pan` is false, the pointers' own movement shall not pan, but a zoom or turn shall still move the translation to keep its focal point fixed.
  - Tests: `TransformableTests.WithPanOffTheFingersDoNotPanButAZoomStillKeepsItsFocalPointFixed`
- **BRIDGE-TRANSFORMABLE-016** — When one of two pointers lifts, the remaining pointer shall continue as a one-finger pan from its current position with no jump and reset velocity; when a second pointer lands mid-pan, a pinch shall start from the current state without a second `OnGrab`.
  - Tests: `TransformableTests.LiftingAFingerHandsOverToAPanAndASecondFingerPinchesFromThere`
- **BRIDGE-TRANSFORMABLE-017** — While manipulating past `MinScale`/`MaxScale`, the shown scale shall be rubber-banded in log space as `limit·(s/limit)^ScaleFriction`.
  - Tests: `TransformableTests.BeyondMaxScaleTheReleaseSpringsBackAboutTheLastFocalPoint`, `TransformMathTests.RubberBandDampsTheExcessBeyondTheLimits`, `TransformMathTests.RubberBandIsContinuousAtTheLimits`, `TransformMathTests.RubberBandIsTheIdentityInsideTheLimits`
- **BRIDGE-TRANSFORMABLE-018** — While manipulating past the pan bounds, the shown translation shall keep `ScaleFriction` of its linear excess beyond the bounds.
  - Tests: `TransformableTests.UnderContainThePanClampsAndAFlickCoastsIntoTheEdgeAndSettlesOnIt`
- **BRIDGE-TRANSFORMABLE-019** — When a grab begins on a rubber-banded state, the transformable shall invert the band (friction `1/ScaleFriction`, or 1 when friction is 0) so the target does not jump.
  - Tests: `TransformableTests.AGrabOnARubberBandedStatePicksUpWithoutAJump`
- **BRIDGE-TRANSFORMABLE-020** — Every write of the transform (manipulation moves, unanimated moves, flight frames, `Refresh`) shall apply all four channels at once, sample the velocity trackers and invoke `OnUpdate`; while settling, `OnUpdate` shall also run on every animation update.
  - Tests: `TransformableTests.SpreadingTwoFingersDoublesTheScaleAndKeepsTheirMidpointFixed`, `TransformableTests.UnanimatedMovesApplyAtOnceAndResetRestoresIdentity`
- **BRIDGE-TRANSFORMABLE-021** — `X`, `Y`, `Scale` and `Rotation` shall report the animatable's values rounded to the engine's precision; `Velocity` shall report the translation speed over recent samples in parent units per millisecond.
  - Tests: `TransformableTests.ItsReadingsAreRoundedToTheEnginePrecisionAndVelocityIsInUnitsPerMillisecond`

### Pan bounds

- **BRIDGE-TRANSFORMABLE-022** — The pan bounds shall be computed from the axis-aligned box of the target scaled and rotated about its `RenderTransformOrigin`, against the axis-aligned box `Container` is drawn at in the parent's coordinates, also when it is beside the parent and mirrored or scaled (the parent's own bounds when `Container` is null or cannot be translated).
  - Tests: `TransformMathTests.RotatedBoundsUseTheAxisAlignedBox`, `TransformableTests.AFlightFramesItsAreaInAContainerMirroredOrScaledBesideIt`
- **BRIDGE-TRANSFORMABLE-023** — Under `PanBounds.Contain`, content larger than the container shall be kept covering it, and on an axis where it is smaller it shall be centered.
  - Tests: `TransformMathTests.ContainKeepsLargerContentCoveringTheContainer`, `TransformMathTests.ContainCentersContentSmallerThanTheContainer`
- **BRIDGE-TRANSFORMABLE-024** — Under `PanBounds.Inside`, content shall be kept within the container; on an axis where it is larger it shall fall back to covering the container.
  - Tests: `TransformMathTests.InsideKeepsContentWithinTheContainer`
- **BRIDGE-TRANSFORMABLE-025** — Under `PanBounds.Free`, the pan shall be unbounded.
  - Tests: `TransformMathTests.FreeIsUnbounded`

### Release

- **BRIDGE-TRANSFORMABLE-026** — When the last pointer lifts (released or capture lost), the transformable shall clear `IsManipulating`, release the capture, start the release and invoke `OnRelease`.
  - Tests: `TransformableTests.OnReleaseAndOnSettleFireOncePerGesture`
- **BRIDGE-TRANSFORMABLE-027** — When `Rotate` is on, the release shall resolve rotation first by flinging it with the release inertia (unbounded), landing on a multiple of `RotationSnap` when it is positive, or on `ReleaseInertia.ModifyTarget` when that is set (which takes precedence).
  - Tests: `TransformableTests.ARotationSnapLandsOnAMultiple`
- **BRIDGE-TRANSFORMABLE-028** — When the released scale is outside `[MinScale, MaxScale]`, scale and translation shall ease to the clamped scale about the last focal point, with the translation's end clamped into the pan bounds at that scale, through `Settle`'s duration and ease; the pan shall not coast.
  - Tests: `TransformableTests.BeyondMaxScaleTheReleaseSpringsBackAboutTheLastFocalPoint`, `TransformableTests.ACustomSettleDurationIsHonored`
- **BRIDGE-TRANSFORMABLE-029** — When the released scale is inside its limits, the pan shall coast with the release inertia from its tracked velocity (zero velocity when `Pan` is off), with `Min`/`Max` taken from the pan bounds at the landed scale and angle, so a coast into an edge bounces and settles on it.
  - Tests: `TransformableTests.UnderContainThePanClampsAndAFlickCoastsIntoTheEdgeAndSettlesOnIt`
- **BRIDGE-TRANSFORMABLE-030** — Scale shall never coast on release.
  - Tests: `TransformableTests.AReleasedPinchKeepsItsScale`
- **BRIDGE-TRANSFORMABLE-031** — When the release, or an animated programmatic move, comes to rest, the transformable shall invoke `OnSettle` exactly once; `OnRelease` and `OnSettle` shall fire once per gesture, in that order.
  - Tests: `TransformableTests.OnReleaseAndOnSettleFireOncePerGesture`
- **BRIDGE-TRANSFORMABLE-032** (inherited) — When nothing is left running after the release starts (e.g. everything landed at once), `OnSettle` shall fire synchronously after `OnRelease`; when `OnRelease` calls `Stop`, no `OnSettle` shall follow.
  - Tests: `TransformableTests.WhenTheReleaseLandsAtOnceOnSettleFollowsOnReleaseSynchronouslyUnlessOnReleaseStops`
- **BRIDGE-TRANSFORMABLE-033** — When `ReleaseInertia` is null, the release shall use `new Inertia()` as its template.
  - Tests: `TransformableTests.WithoutAReleaseInertiaTheReleaseCoastsAsADefaultInertia`

### Double-tap, wheel and trackpad

- **BRIDGE-TRANSFORMABLE-034** — When the trigger is double-tapped (touch or mouse double-click) with `Zoom` on and `DoubleTapScale` set, the transformable shall mark it handled and, at a scale at or below 1.01, zoom to `DoubleTapScale` (clamped to the limits) about the tap point through `Settle`; otherwise it shall `Reset()` animated.
  - Tests: `TransformableTests.ADoubleTapZoomsToDoubleTapScaleAboutTheTapAndTogglesBack`
- **BRIDGE-TRANSFORMABLE-035** — When `DoubleTapScale` is null or `Zoom` is off, a double-tap shall be left unhandled and change nothing.
  - Tests: `TransformableTests.WithZoomOffTheWheelAndADoubleTapLeaveTheScale`
- **BRIDGE-TRANSFORMABLE-036** — When a wheel event arrives with `Zoom` on and either `WheelZoom.Always`, or `WheelZoom.WithControl` with Ctrl held, the transformable shall mark it handled and set the scale at once to `Scale · WheelZoomStep^Delta.Y`, clamped to the limits, about the cursor, with no rubber band or animation.
  - Tests: `TransformableTests.ControlWheelZoomsAboutTheCursorAtOnce`, `TransformableTests.APlainWheelZoomsOnlyUnderAlwaysAndOtherwiseScrollsTheAncestor`
- **BRIDGE-TRANSFORMABLE-037** — Otherwise (`WheelZoom.None`, a plain wheel under `WithControl`, `Zoom` off, or a wheel with no vertical delta) the wheel event shall be left unhandled, so an ancestor `ScrollViewer` scrolls.
  - Tests: `TransformableTests.APlainWheelZoomsOnlyUnderAlwaysAndOtherwiseScrollsTheAncestor`, `TransformableTests.WithZoomOffTheWheelAndADoubleTapLeaveTheScale`, `TransformableTests.AHorizontalOnlyWheelUnderAZoomingModeIsLeftToTheAncestor`
- **BRIDGE-TRANSFORMABLE-038** — When a touchpad magnify gesture arrives with `Zoom` on, the transformable shall mark it handled and set the scale at once to `Scale · (1 + Delta.X)`, clamped, about the pointer.
  - Tests: manual — macOS trackpad pinch on the Photo viewer page (Avalonia.Native only).
- **BRIDGE-TRANSFORMABLE-039** — When a touchpad rotate gesture arrives with `Rotate` on, the transformable shall mark it handled and rotate at once by `-Delta.X` degrees about the pointer.
  - Tests: manual — macOS trackpad rotate on the Photo viewer page; sign unverified on hardware.

### Programmatic moves

- **BRIDGE-TRANSFORMABLE-040** — `ZoomTo`, `PanTo`, `RotateTo`, `Reset`, `FlyTo` and `FitTo` shall first drop any gesture in progress without a release (no `OnRelease`) and stop running animations and flights; a flight given `from` shall do so when it starts instead.
  - Tests: `TransformableTests.AProgrammaticMoveStopsTheCoastAndDropsTheGestureWithoutARelease`, `TransformableTests.AFlightDropsAGestureWithoutARelease`
- **BRIDGE-TRANSFORMABLE-041** — `ZoomTo` shall clamp `scale` to the limits, `PanTo` shall clamp the translation into the pan bounds at the current scale and angle, and `ZoomTo`/`RotateTo` shall keep the content under `focal` (parent space; the container's center when null) fixed with the resulting translation clamped into the pan bounds.
  - Tests: `TransformableTests.ZoomPanAndRotateToClampAndPlayThroughSettle`, `TransformableTests.UnanimatedMovesApplyAtOnceAndResetRestoresIdentity`
- **BRIDGE-TRANSFORMABLE-042** — `RotateTo` shall not clamp or snap the angle.
  - Tests: `TransformableTests.ZoomPanAndRotateToClampAndPlayThroughSettle`
- **BRIDGE-TRANSFORMABLE-043** — When `animate` is true (the default), a programmatic move shall ease all four channels to their ends with `Settle`'s duration and ease and end with `OnSettle`; when false, it shall write at once, invoke `OnUpdate` once and not invoke `OnSettle`.
  - Tests: `TransformableTests.ZoomPanAndRotateToClampAndPlayThroughSettle`, `TransformableTests.UnanimatedMovesApplyAtOnceAndResetRestoresIdentity`
- **BRIDGE-TRANSFORMABLE-044** — `Reset` shall return to translation (0, 0), scale 1 and rotation 0.
  - Tests: `TransformableTests.UnanimatedMovesApplyAtOnceAndResetRestoresIdentity`
- **BRIDGE-TRANSFORMABLE-045** (inherited) — `ZoomTo`, `PanTo`, `RotateTo` and `Refresh` shall do nothing when the target has no visual parent.
  - Tests: `TransformableTests.WithoutAVisualParentProgrammaticMovesAndRefreshDoNothing`
- **BRIDGE-TRANSFORMABLE-046** — When `Settle` is null, the settle timing shall be `Recipes.Tokens.Medium` with `Recipes.Tokens.Ease`, duration 0 under reduced motion; when set, only its resolved `Duration` and `Ease` (after `WhenReduced`) shall be used, falling back to the engine defaults.
  - Tests: `TransformableTests.ACustomSettleDurationIsHonored`

### Flights

- **BRIDGE-TRANSFORMABLE-069** — `FlyTo(area)` shall move the view along the path (BRIDGE-TRANSFORMABLE-074) until `area`, in the target's own coordinates (0, 0 at its top left, its own transform left out), stands centered in the container's box, at the largest scale that keeps `margin` parent units clear around it, whatever the target's `RenderTransformOrigin` and layout offset.
  - Tests: `TransformableTests.AFlightCentersItsAreaWithTheMarginWhateverTheOrigin`, `TransformableTests.AFlightFramesItsAreaInTheContainer`, `TransformMathTests.ContentAtAndTranslationToAreInverses`
- **BRIDGE-TRANSFORMABLE-070** — `FlyTo(control)` shall frame the axis-aligned box `control` has in the target's coordinates at the call, under its own render transform and those of its ancestors below the target.
  - Tests: `TransformableTests.AFlightToAControlFramesItsBoxUnderItsOwnAndItsAncestorsTransforms`
- **BRIDGE-TRANSFORMABLE-071** — `FitTo` shall frame the whole target.
  - Tests: `TransformableTests.FitToFramesTheWholeTarget`
- **BRIDGE-TRANSFORMABLE-072** — A flight shall end with its scale clamped to `[MinScale, MaxScale]`, its translation clamped into the pan bounds at that scale, and rotation 0.
  - Tests: `TransformableTests.AFlightEndsInsideTheScaleLimitsAndThePanBounds`, `TransformableTests.AFlightStartsWhereTheViewStandsAndReturnsRotationToZeroTheShortWay`
- **BRIDGE-TRANSFORMABLE-073** — When the target has no visual parent or was reverted, the container has no size, or `control` is not inside the target or has no size, `FlyTo` and `FitTo` shall change nothing, a gesture in progress included, and return a timer that has already completed.
  - Tests: `TransformableTests.AFlightWithNothingToFrameDoesNothingAndIsAlreadyComplete`
- **BRIDGE-TRANSFORMABLE-074** — The path shall be van Wijk and Nuij's between the two views (center and visible width, taken along the container's longer side) at a curvature of √2: exact at both ends, the same there and back, a zoom by equal factors when the center does not move, and pulling back the more the farther the centers are apart for their widths.
  - Tests: `ZoomPathTests.BothEndsAreExactAndMetWithoutAJump`, `ZoomPathTests.ItFollowsTheFormulaOfD3InterpolateZoom`, `ZoomPathTests.WithoutAMoveItZoomsInPlaceByEqualFactors`, `ZoomPathTests.BetweenEqualViewsItStandsStill`, `ZoomPathTests.ThereAndBackAreTheSamePath`, `ZoomPathTests.ALongTripPullsBackAndAShortOneBarely`
- **BRIDGE-TRANSFORMABLE-075** — The path shall not pull back below `MinScale`, or below an end that is itself below it; between two views at that limit it shall pan straight.
  - Tests: `ZoomPathTests.ALimitFlattensThePullBackWithoutChangingTheLength`, `ZoomPathTests.WhereBothViewsAreAtTheLimitItPansStraight`, `ZoomPathTests.AViewBeyondTheLimitIsStillTheStart`, `TransformableTests.ALongFlightPullsBackNoFurtherThanTheScaleAndPanLimitsAndMovesSmoothly`
- **BRIDGE-TRANSFORMABLE-076** — Every frame's translation shall lie in the pan bounds at that frame's scale and angle, curving into an edge rather than stopping dead at it.
  - Tests: `TransformableTests.ALongFlightPullsBackNoFurtherThanTheScaleAndPanLimitsAndMovesSmoothly`, `TransformMathTests.ASoftClampStaysInTheRangeAndBendsIntoTheEdgeWithoutAKink`
- **BRIDGE-TRANSFORMABLE-077** — A flight without `from` shall start at once from the scale, pan and angle the view has, with no jump: rotation shall ease to 0 the short way round, and an excess beyond the scale limits or pan bounds shall shrink to nothing on the way.
  - Tests: `TransformableTests.AFlightStartsWhereTheViewStandsAndReturnsRotationToZeroTheShortWay`, `TransformableTests.AFlightFromARubberBandedViewStartsWithoutAJump`
- **BRIDGE-TRANSFORMABLE-078** — A flight shall last 500 ms per unit of the path's length, a zoom by 4 being about one, or per 90° of rotation when that is longer, but at least 200 ms, eased by `InOutQuad`.
  - Tests: `TransformableTests.AFlightLastsLongerTheFartherItGoes`
- **BRIDGE-TRANSFORMABLE-079** — `FlyTo` and `FitTo` shall return a `Timer` of the transformable's own engine that completes once the flight has landed.
  - Tests: `TransformableTests.AwaitingAFlightReturnsOnceItHasLanded`, `TransformableTests.AFlightKeepsTheEngineOfItsTransformable`
- **BRIDGE-TRANSFORMABLE-080** — When `FlyTo` is given `from`, the flight shall start where one to that area with the same margin would land, whatever the view shows, and be returned paused, leaving the view, a gesture and any other flight alone until it is played or a timeline drives it.
  - Tests: `TransformableTests.ATourOfFlightsBuiltUpFrontShowsTheRightViewWhereverItIsSought`
- **BRIDGE-TRANSFORMABLE-081** — When flights are synced into one timeline, playing or seeking it, forwards or back, shall show the view of the flight the playhead is in, or the end of the last one before it, each flight taking over from the one before without canceling it.
  - Tests: `TransformableTests.ATourOfFlightsBuiltUpFrontShowsTheRightViewWhereverItIsSought`, `TransformableTests.AFlightFromWhereTheViewStandsCanLeadATour`
- **BRIDGE-TRANSFORMABLE-082** — When a grab, a second finger, a wheel or trackpad zoom, a double-tap, `ZoomTo`, `PanTo`, `RotateTo`, `Reset`, `Stop`, `Disable`, `Revert` or a flight that plays itself comes during a flight, it shall take over from where the view stands (a press at `MinScale` with `PanAtRest` off included), and the flight shall be canceled, so `Then` never completes and `ThenOrCancel` is canceled.
  - Tests: `TransformableTests.WhateverTakesOverFromAFlightDoesSoWhereTheViewStands`
- **BRIDGE-TRANSFORMABLE-083** — A flight something else took over from shall write nothing afterwards, seeking it or the timeline that drives it included.
  - Tests: `TransformableTests.WhateverTakesOverFromAFlightDoesSoWhereTheViewStands`, `TransformableTests.AFlightATimelineDrivesWritesNothingOnceTheViewIsTakenOver`
- **BRIDGE-TRANSFORMABLE-084** — When the caller cancels a flight's timer, the view shall stay where it stands, and `OnSettle` shall not run.
  - Tests: `TransformableTests.CancelingAFlightLeavesTheViewWhereItStands`
- **BRIDGE-TRANSFORMABLE-085** — A flight shall invoke `OnUpdate` once on every frame and `OnSettle` once as it lands, never `OnGrab` or `OnRelease`, and no `OnSettle` when it was taken over from. `Velocity` shall read 0 once it has ended.
  - Tests: `TransformableTests.OnlyOnUpdateAndOnSettleRunForAFlight`, `TransformableTests.WhateverTakesOverFromAFlightDoesSoWhereTheViewStands`
- **BRIDGE-TRANSFORMABLE-086** — When the container's box or the target's layout changes during a flight, its next frame shall follow the path planned again for the new sizes, at the same progress; `Refresh` shall draw that frame at once.
  - Tests: `TransformableTests.AFlightFollowsItsContainerAndRefreshShowsItThereAtOnce`

### Zoom value

- **BRIDGE-TRANSFORMABLE-087** — `Zoom` shall return one `MotionValue` holding the scale, updated by every gesture, wheel step, settle, flight, unanimated move, `Refresh` and `Revert` that changes it.
  - Tests: `TransformableTests.ZoomFollowsEverythingThatChangesTheScale`
- **BRIDGE-TRANSFORMABLE-088** — When `Zoom.Set` is called, it shall throw `InvalidOperationException`.
  - Tests: `TransformableTests.ZoomCannotBeSet`

### Playback verbs

- **BRIDGE-TRANSFORMABLE-047** — `Stop` shall pause every animation on the transform, leaving the target where it is, cancel a flight, and cancel the pending `OnSettle`; it does not drop pointers.
  - Tests: `TransformableTests.StopFreezesTheTransformAndItsSettleButKeepsThePointers`
- **BRIDGE-TRANSFORMABLE-048** — When neither settling nor in flight, `Refresh` shall clamp scale into its limits and the translation into freshly measured pan bounds at once (one write, `OnUpdate`).
  - Tests: `TransformableTests.RefreshClampsTheScaleAndTheTranslationAtOnceWhenNotSettling`
- **BRIDGE-TRANSFORMABLE-049** — While settling, `Refresh` shall re-aim the pan's coast at the new bounds from its current value and velocity only when the planned rest point falls outside them.
  - Tests: `TransformableTests.RefreshDuringACoastReAimsItAtTheNewBounds`
- **BRIDGE-TRANSFORMABLE-050** — `Disable` shall detach every handler from the trigger (and any pending `TopLevel` release watcher) drop the gesture in progress without a release and cancel a flight, leaving the target where it is; `Enable` shall reattach them, re-claim target ownership via `GestureOwners` when called after `Revert` (throwing `InvalidOperationException` if another gesture now owns the target), and be a no-op while enabled.
  - Tests: `TransformableTests.DisableDropsTheGestureAndStopsListeningUntilEnabled`, `TransformableTests.EnableAfterRevertReclaimsOwnership`
- **BRIDGE-TRANSFORMABLE-051** — `Revert` shall disable, revert the animatable so the transform returns to what it was before, and release the target's gesture ownership.
  - Tests: `TransformableTests.ADraggableAndATransformableCannotShareATargetUntilOneIsReverted`
- **BRIDGE-TRANSFORMABLE-067** — Once reverted, the transformable shall count as released to the scope it registered with (CORE-SCOPE); `Enable` after that shall make it live again and return it to a scope that pruned it (CORE-SCOPE-052).
  - Tests: `ScopePruningTests.RevertedBridgeRevertiblesArePrunedFromTheirScope`, `ScopePruningTests.ABridgeRevertibleRevivedAfterAPruneIsRevertedByItsScope`

### Reduced motion

- **BRIDGE-TRANSFORMABLE-052** — While `PrestoDefaults.ReducedMotion` is on, manipulation shall still track the pointers unchanged.
  - Tests: `TransformableTests.UnderReducedMotionTheReleaseLandsOnItsClampedTargetAtOnce`
- **BRIDGE-TRANSFORMABLE-053** — While `PrestoDefaults.ReducedMotion` is on, the release shall not coast: rotation lands on its snapped angle and the pan on its clamped translation at once, and an out-of-limits scale settles through `Settle`'s reduced form (instant by default).
  - Tests: `TransformableTests.UnderReducedMotionTheReleaseLandsOnItsClampedTargetAtOnce`

- **BRIDGE-TRANSFORMABLE-089** — While `PrestoDefaults.ReducedMotion` is on at the `FlyTo` or `FitTo` call, the flight shall cut to its end on its first frame and fade in there over `Recipes.Tokens.Short`, then complete and invoke `OnSettle`; in a timeline it shall show its start at its start and its end from then on.
  - Tests: `TransformableTests.UnderReducedMotionAFlightCutsToItsEndAndFadesInOverTheTargetsOwnOpacity`, `TransformableTests.ATourOfFlightsBuiltUpFrontShowsTheRightViewWhereverItIsSought`
- **BRIDGE-TRANSFORMABLE-090** — The fade shall scale the target's own `Opacity` without writing it, and uncover it when the flight lands, is taken over from or is canceled.
  - Tests: `TransformableTests.UnderReducedMotionAFlightCutsToItsEndAndFadesInOverTheTargetsOwnOpacity`, `TransformableTests.AReducedFlightCutShortUncoversTheTargetsOpacity`
- **BRIDGE-TRANSFORMABLE-091** — While `ReduceAll` is on without `ReducedMotion`, a flight shall land inside the `FlyTo` call, and a timeline of flights at the last one's end.
  - Tests: `TransformableTests.UnderReduceAllAFlightAndATourLandAtOnce`

### Allocation

- **BRIDGE-TRANSFORMABLE-054** — A two-finger move shall allocate no more than 600 bytes beyond Avalonia's event routing, with diagnostics on or off.
  - Tests: `BridgeAllocationTests.APinchMoveAllocatesOnlyItsWrites`
- **BRIDGE-TRANSFORMABLE-092** — A flight frame shall allocate no more than 600 bytes, with diagnostics on or off.
  - Tests: `BridgeAllocationTests.AFlightFrameAllocatesOnlyItsWrites`

### Defaults

- **BRIDGE-TRANSFORMABLE-055** — When `Trigger` is not set, the target itself shall receive the input.
  - Tests: `TransformableTests.SpreadingTwoFingersDoublesTheScaleAndKeepsTheirMidpointFixed`
- **BRIDGE-TRANSFORMABLE-056** — When `Pan` or `Zoom` is not set, it shall be on.
  - Tests: `TransformableTests.SpreadingTwoFingersDoublesTheScaleAndKeepsTheirMidpointFixed`, `TransformableTests.AMouseDragPansOnceZoomedIn`
- **BRIDGE-TRANSFORMABLE-057** — When `Rotate` is not set, it shall be off.
  - Tests: `TransformableTests.WithoutRotateSetTurningTwoFingersDoesNotRotate`
- **BRIDGE-TRANSFORMABLE-058** — When `PanAtRest` is not set, it shall be false.
  - Tests: `TransformableTests.AtRestAOneFingerDragIsLeftToAncestors`
- **BRIDGE-TRANSFORMABLE-059** — When `PanBounds` is not set, it shall be `Contain`.
  - Tests: `TransformableTests.UnderContainThePanClampsAndAFlickCoastsIntoTheEdgeAndSettlesOnIt`
- **BRIDGE-TRANSFORMABLE-060** — When `MinScale` is not set, it shall be 1.
  - Tests: `TransformableTests.AtRestAOneFingerDragIsLeftToAncestors`
- **BRIDGE-TRANSFORMABLE-061** — When `MaxScale` is not set, it shall be 4.
  - Tests: `TransformableTests.ZoomPanAndRotateToClampAndPlayThroughSettle`
- **BRIDGE-TRANSFORMABLE-062** — When `ScaleFriction` is not set, it shall be 0.35.
  - Tests: `TransformableTests.BeyondMaxScaleTheReleaseSpringsBackAboutTheLastFocalPoint`, `TransformableTests.UnderContainThePanClampsAndAFlickCoastsIntoTheEdgeAndSettlesOnIt`
- **BRIDGE-TRANSFORMABLE-063** — When `RotationSnap` is not set, it shall be 0, so a released rotation is not snapped.
  - Tests: `TransformableTests.WithoutRotationSnapAReleasedTurnIsNotSnapped`
- **BRIDGE-TRANSFORMABLE-064** — When `DoubleTapScale` is not set, a double-tap shall zoom to 2.5.
  - Tests: `TransformableTests.ADoubleTapZoomsToDoubleTapScaleAboutTheTapAndTogglesBack`
- **BRIDGE-TRANSFORMABLE-065** — When `WheelZoom` is not set, it shall be `WithControl`.
  - Tests: `TransformableTests.ControlWheelZoomsAboutTheCursorAtOnce`
- **BRIDGE-TRANSFORMABLE-066** — When `WheelZoomStep` is not set, each wheel notch shall scale by 1.15.
  - Tests: `TransformableTests.ControlWheelZoomsAboutTheCursorAtOnce`
- **BRIDGE-TRANSFORMABLE-093** (inherited) — When `margin` is not given, a flight shall keep 24 units clear around its area; a margin above a quarter of the container's shorter side shall count as that quarter.
  - Tests: `TransformableTests.AFlightCentersItsAreaWithTheMarginWhateverTheOrigin`, `TransformableTests.AMarginTakesNoMoreThanAQuarterOfTheContainerASide`

## Invariants

- The transform's state is exactly four numbers — translation `X`/`Y` (parent units), `Scale`, `Rotate` (degrees clockwise) — applied by the composer about `RenderTransformOrigin`; a user `RenderTransform` stays underneath and is not part of the math.
- At most two pointers are tracked; mouse and touch never mix in one gesture.
- After a release, settle or flight completes, scale lies in `[MinScale, MaxScale]` and the translation lies in the pan bounds at that scale and angle.
- A control is driven by at most one gesture type at a time (`Draggable` or `Transformable`).

## Edge cases

- A press while the target has no visual parent is ignored; a parentless target cannot be zoomed, panned or rotated programmatically, but `Reset` still writes.
- Two pointers whose start distance is 0 give a zoom ratio of 1.
- The turn between moves is taken as the IEEE remainder of the angle change by 360, so crossing ±180° never spins the target.
- Losing a pointer's capture is treated as its release (the last one coasts and fires `OnRelease`).
- A wheel with only a horizontal delta, under a zooming mode, is left unhandled; a wheel with both deltas zooms by its vertical one.
- `ScaleFriction = 0` pins the target to the limits during a gesture.
- `DoubleTapScale` above `MaxScale` lands at `MaxScale`.

- An area without width and height is centered at `MaxScale`.
- A control's box is measured once, at the `FlyTo` call: a control that moves during the flight is not followed.
- A flight given `from` that starts while the view stands elsewhere jumps to its start, and drops a gesture in progress.
- A flight whose target leaves the visual tree flies on in the container it last measured, and lands.
- `Revert` on a flight's timer returns the view to the flight's start, unless something took over from it.

## Threading and lifetime

- UI thread only; every write goes through the `Animatable` on the engine captured at creation. The compositor is not involved (see Decisions: UI thread only).
- Handlers hold the transformable alive through the trigger's events until `Disable`/`Revert`. Gesture ownership is a weak table keyed by the target, so it does not keep the target alive.

## Reduced motion

- Manipulation is unchanged (the user drives it). The release lands at once on its clamped, snapped targets (BRIDGE-TRANSFORMABLE-053). `Settle` uses its `WhenReduced` form, instant for the default. `ReduceAll` makes an `Inertia` land in one frame (CORE-INERTIA).
- A flight cuts to its end with a short fade (BRIDGE-TRANSFORMABLE-089 to 091). It keeps the form it was created in, as every animation does (CORE-REDUCED-003).

## Allocation

- Pointer moves allocate nothing in the transformable itself; the budget is Avalonia's property change args plus `Animatable.Set` composing values (BRIDGE-TRANSFORMABLE-054). A flight frame makes the same writes and allocates nothing of its own (BRIDGE-TRANSFORMABLE-092); a reduced flight's fade adds the change of `Opacity`. Creating a flight allocates its animation.

## Provenance

- No upstream counterpart: anime.js has no multi-touch transform. It follows the idioms of `Draggable` (BRIDGE-DRAGGABLE).
- The flight path is from Jarke J. van Wijk and Wim A. A. Nuij, "Smooth and efficient zooming and panning" (IEEE InfoVis 2003), with the curvature of `d3.interpolateZoom` (d3-interpolate, ISC), written from the paper's formulas; the cap on the pull-back is Presto's.

## Decisions

- **A pinch move has a 600-byte budget, not zero.** About 400 bytes of a move are Avalonia's property change args for X, Y, ScaleX, ScaleY and Angle; the remaining ~150 bytes are `Animatable.Set` boxing each value through `IPropertyAccessor` and composing `Rotate`'s unit string. Reason: removing those needs a typed `double` write path through the core's accessors and render loop, a refactor of the path every animation uses, to save about a quarter of an allocation that is mostly the framework's. Rejected: that refactor for now.
- **One live gesture per control.** See BRIDGE-DRAGGABLE.
- **A new `Transformable`, not an extended `Draggable`.** Pan, pinch-zoom and rotate live in their own type that shares Draggable's idioms (params record, a duration-0 `Animatable` over the shorthands, per-channel `VelocityTracker`s, an `Inertia` release, the same verbs and callback names) and includes one-finger pan, so it replaces `Draggable` wherever an element pans and zooms. Reason: `Draggable`'s single-pointer behavior is pinned by its suite and relied on by `Pager`, its axes are independent, and zooming about a point needs translation and scale solved together; the name says it also pans. Rejected: extending `Draggable`; the name `Pinchable`.
- **Raw pointers in parent space.** The transformable tracks up to two pointers itself on its trigger, reading positions in the target's parent space; a third is ignored. Reason: Avalonia's recognizer reads positions relative to the element being transformed, which moves with the transform, freezes its origin at the start so a two-finger pan cannot move the focal point, and ends the pinch when one finger lifts. Rejected: `PinchGestureRecognizer`.
- **One state of four numbers over the shorthands.** The state is translation `X`/`Y` in parent units, scale and rotation in degrees clockwise, composed by the shorthands about `RenderTransformOrigin`; a user `RenderTransform` stays underneath, outside the math, and the docs say so. Reason: it matches the composer's order (scale and rotate about the origin, then translate).
- **Focal-point zoom and rotate.** Every two-finger move and every wheel or trackpad step keeps the content point under the focal point fixed (`t′ = c − k·Rot(Δθ)·(c − t)`); for two fingers the focal point is the current midpoint, so its movement pans and one drag pans, zooms and rotates at once. Reason: zooming about a point needs translation and scale solved together.
- **`MinScale` must be positive.** `CreateTransformable` throws `ArgumentOutOfRangeException` for a `MinScale` of 0 or less, and for a `MaxScale` below `MinScale`; NaN is refused for either. Reason: at scale 0 the focal point math divides by zero and the translation stays NaN from then on, and a negative scale mirrors the content; reversed limits would otherwise throw from `Math.Clamp` in the middle of the first gesture. Rejected: clamping to a tiny positive scale, which hides the mistake and leaves content nobody can see or grab.
- **Limits rubber-band, then settle; three pan-bound modes.** Beyond `MinScale`/`MaxScale` the scale follows through `ScaleFriction` in log space and springs back on release about the last focal point; past the pan bounds the translation follows through the same friction, and grabbing again inverts the band. `PanBounds` is `Contain` (default), `Inside` (falling back to covering on an oversized axis) or `Free`, from the scaled, rotated axis-aligned box, and `Container` defaults to the parent. Reason: it mirrors Draggable's `ContainerFriction` and `Container`; log space makes pinching past either limit equally stiff; `Inside` cannot hold oversized content. Rejected: the linear excess damping of Draggable's `Cushion` for scale; stopping the pan hard at the edge.
- **Release coasts pan and rotation, not scale.** The pan flings through an `Inertia` from the `ReleaseInertia` template with `Min`/`Max` from the pan bounds at the scale and angle the release lands on (rotation's fling resolved first); rotation coasts only when `Rotate` is on, landing on `RotationSnap` multiples. Reason: zoom momentum is rare in native viewers and makes the focal point drift, and bounds at the landed state let a coast bounce off the edge. Rejected: scale inertia, to add in log space only if a release feels dead.
- **The scale spring-back interpolates endpoints, and the pan does not coast during it.** `X`, `Y` and `Scale` ease to their ends with one `Settle` duration and ease, the translation's end clamped into the bounds at the settled scale. Reason: about a fixed focal point translation is affine in scale, so shared timing keeps the focal point still every frame with no per-frame recompute, and a coast would also write `X`/`Y`.
- **Lifting one finger hands over to a pan.** The remaining pointer continues as a one-finger pan re-based on its position with its trackers reset, and a second finger mid-pan starts a pinch from the current state. Reason: nothing jumps.
- **Double-tap toggles zoom through `Settle`.** `DoubleTapScale` (2.5, null disables) zooms about the tap at a scale at or below 1.01 and resets otherwise; it listens to `Gestures.DoubleTapped`. Reason: the routed event makes mouse double-clicks work too.
- **Wheel and trackpad zoom.** `WheelZoom` is `None`, `WithControl` (default) or `Always`; the scale multiplies by `WheelZoomStep^Delta.Y` (1.15 per notch) about the cursor, clamped at once with no rubber band or animation; macOS magnify and rotate apply about the pointer; unhandled wheels pass through. Reason: Ctrl+wheel covers trackpad pinch on Windows and Browser and is the conventional zoom in viewers, maps and design tools; the default leaves a plain wheel to an ancestor `ScrollViewer`; an exponent of the delta is the same per notch and proportional for fractional trackpad deltas.
- **Panning at rest is opt-in.** With `PanAtRest` false at `MinScale`, a one-finger or mouse drag is neither captured nor handled; two fingers always engage, a zoomed-in finger pans, and a touch during a release always grabs. Reason: the photo-gallery convention, so an ancestor `ScrollViewer`, `Carousel` or `Draggable` swipe still works at rest, and a coast can always be caught.
- **One owner per element.** Creating a `Transformable` on a target a live `Draggable` drives, or the reverse, throws `InvalidOperationException` naming both; `Motion` states or recipes on the same channels compose by replace, and the docs recommend hover motion on an inner element. Reason: both write the same shorthands.
- **UI thread only.** Everything runs through the `Animatable` on the UI thread; the compositor is not involved. Reason: direct manipulation needs the latest pointer position every frame.
- **Reduced motion leaves manipulation alone and reduces the release, `Settle` and flights.** The release does not coast (pan and rotation land on clamped, snapped targets at once), and `Settle` uses its `WhenReduced` form, instant by default; for flights see **A reduced flight cuts, then fades in**. Reason: the user drives the manipulation; only system-driven motion is reduced.
- **Pen counts as touch; the mouse is one pointer; no mixing.** Mouse left-drag pans (subject to `PanAtRest`), Ctrl+wheel zooms and double-click toggles; mouse rotation is only through `RotateTo` or the macOS trackpad; a mouse press while a finger holds the target is ignored and vice versa, and only the left button grabs. Reason: not recorded.
- **Programmatic moves settle like a release.** `ZoomTo`, `PanTo`, `RotateTo`, `Reset`, double-tap, wheel and trackpad drop any gesture without a release; animated ones ease all four channels to clamped ends through `Settle` and end with `OnSettle`, and `Settle` contributes only its duration and ease, resolved so `WhenReduced` applies. Reason: not recorded; an animated `RotateTo` interpolates endpoints, so its focal point is exact only at the ends.
- **`Pan = false` still keeps the focal point.** The pointers' own movement does not pan, but a zoom or turn still moves the translation, and the release settles the pan into its bounds. Reason: focal-point zoom requires the translation to change.
- **`Refresh` during a release re-aims the coast.** The pan's coast is re-aimed at the new bounds from its current value and velocity instead of clamping at once. Reason: not recorded; it matches Draggable's mid-throw retarget.
- **Grabbed pointers skip gesture recognition.** Every press and move the transformable takes calls `PreventGestureRecognition()`. Reason: Avalonia's recognizers see handled events too, so a swipe-enabled `Carousel` around a zoomed photo stole the pan's capture.
- **Linux trackpad pinch is unsupported.** It is documented as such; Ctrl+wheel still zooms. Reason: X11 raises no touchpad gestures, and XInput2 gestures are not an Avalonia API. Rejected: reading XInput2 gestures directly.
- **Draggable reads engine time.** See BRIDGE-DRAGGABLE.
- **A flight follows van Wijk and Nuij's zoom-and-pan path.** Reason: it keeps the apparent speed constant, and its length gives a natural duration, so near and far trips feel alike. Rejected: easing scale and position separately, which sweeps the content past at a blur when zoomed in.
- **The camera extends `Transformable`; there is no camera type.** Reason: hand and flight move the same numbers, and taking over in mid-flight is only simple when one object owns them.
- **Rotation returns to zero during a flight.** It goes the short way round, so a view at 330° turns 30°. Reason: a rectangle has one upright framing.
- **Level of detail and culling stay in the app.** `Zoom` is what the library gives them. Reason: what an item shows when it is small is the app's design. If an app shows that culling belongs in the library, that is a proposal of its own.
- **Flights stay on the UI thread.** Reason: a grab must take over from the exact view a frame showed, as **UI thread only** says of the gestures, and the thread has room: a flight across 500 cards takes a fraction of a millisecond of it a frame (measured in ARCHITECTURE section 5). Rejected: a flight on the render thread, which would leave a grab to guess the view and cannot run the app's culling and level of detail.
- **Text is redrawn at every scale, and a flight does nothing more for it.** Reason: the scale is a render transform, and Avalonia draws glyphs at the scale in force, not a stretched picture of them. On the Canvas page text was sharp in every still taken, in mid-flight and at rest, at scales from 0.05 to 2. Rejected: drawing the content into a bitmap for the flight, which would blur it as the view comes in.
- **Limits bend a flight's path instead of cutting it.** A pull-back that would pass `MinScale` follows a flatter path of the same family, with the curvature at which its widest view is the limit. The pan is clamped on every frame with a clamp that curves into the edge, softest halfway and exact at both ends. The excess of a rubber-banded start is carried along and fades out. Reason: the shown scale and speed then have no kink and neither end jumps. Rejected: limiting only the ends, which shows the emptiness around contained content; clamping the scale per frame, which stops the zoom dead while the pan goes on; no pull-back under bounds, which makes a long trip across a large board a blur.
- **The duration comes from the path without the cap.** Reason: a trip the limit keeps closer to the content moves more of it past, so it must not be quicker for that.
- **A flight's handle is a core `Timer`, with no duration or ease parameter.** Reason: it can be awaited, canceled, paused, synced and given another length (`Stretch`) with what every timer has, and `Timeline.Sync` takes a duration and an ease. Interruption is a cancel, so an await follows `Timer.Then` and `ThenOrCancel` (CORE-TIMER). Rejected: a `Task`, which no timeline can drive; returning the `Transformable` as `ZoomTo` does, which cannot be awaited.
- **A tour is built from flights that name where they start.** `from` is an area framed by the same rules as the destination, so the path depends on nothing live and every flight can exist before the first one plays; it is returned paused because it has no reason to start at the call. `FlyTo(control)` and `FitTo` have no `from`: a tour gives `control.Bounds` or the target's own rectangle. Reason: it is one optional parameter. Rejected: a tour type; chaining on the previous flight's handle, which hides the view in a timer; reading the start as the flight begins, which shows another view after a seek than while playing.
- **A take-over ends one flight, not the timeline driving it.** Reason: the timeline may run captions or sounds, and only the app knows whether they go on. The app pauses it when the user takes over (`OnGrab`, or the flight's `ThenOrCancel`), or the next flight takes the view back; it builds the tour again to replay it, because a canceled flight stays silent. Rejected: pausing the timeline from here; canceling every flight not yet started, which would also kill a tour prepared before the user first pans.
- **A reduced flight cuts, then fades in.** The fade is held over the target's `Opacity` at animation priority. Reason: the user must see where the view went without the travel, and an app's own opacity, bound or styled, must survive a fade cut short. Rejected: writing `Opacity`; a crossfade, which needs a picture of the content before the cut.
- **Capture loss is a release.** Losing the last pointer's capture runs the full release (coast, `OnRelease`, `OnSettle`), not a drop. Reason: a `Draggable`'s does the same (BRIDGE-DRAGGABLE edge cases), and the target must still settle into its limits and bounds.
- **A horizontal-only wheel is not a zoom.** Under a zooming mode a wheel with no vertical delta is left unhandled. Reason: zoom reads only `Delta.Y`, so handling it changed nothing while blocking an ancestor's horizontal scroll.
- **`Transformable` only adds a pointer to `_pointers` when it captures it (or when a second touch arrives to start a pinch).** A mouse press at rest is returned before touching `_pointers`/`_count` because a mouse can never combine with a second pointer; a single uncaptured touch or pen press at rest stays pending only so a second touch can start a pinch, and subscribes to `PointerReleased` and `PointerCaptureLost` on the `TopLevel` (`handledEventsToo: true`) until captured (`Grab`), lifted (`Lift`) or dropped (`Drop`/`Disable`). Reason: an uncaptured pointer released outside the trigger never raises `PointerReleased` on the trigger, which otherwise left `_count == 1` stranded and permanently locked out panning or caused a phantom pinch on the next touch. Rejected: capturing the first pointer at rest, which would block ancestor `ScrollViewer` or `Carousel` drags.

## Non-goals

- Scale momentum on release (see Decisions: release coasts pan and rotation, not scale).
- Using Avalonia's `PinchGestureRecognizer` (see Decisions: raw pointers in parent space).
- Transforming `CompositorCanvas` scene elements; Linux trackpad pinch (X11 raises no gestures; Ctrl+wheel still zooms).
- Mouse rotation other than through `RotateTo` or the macOS trackpad.

## Open items

- Capture loss on the last pointer running a full release is untested.
- Under reduced motion a custom `Settle` without `WhenReduced` still animates the scale spring-back; consistent with the reduced-motion decision but untested.
- The macOS trackpad rotate sign (`-Delta.X`) is unverified on hardware.
- A Browser real-touch smoke run is still to do. On an Android phone, pinch, rotate and pan on the Photo viewer page, inside the page's `ScrollViewer`, were checked by hand, and the scroller did not take the first touch.
- Untested behaviors that should have tests: `Trigger`, `Container`, `ModifyTarget` precedence, end-to-end `PanBounds.Inside`, and `Refresh` leaving a coast alone when its rest point stays inside the new bounds (049).
- BRIDGE-TRANSFORMABLE-005 disagrees with the code: the settle timing resolves `Settle` (the default's `WhenReduced` included) against `Engine.Current` at the pointer event, not the captured engine, so a transformable created on an engine with `ReducedMotion` on still animates an out-of-limits scale spring-back while `Presto.Engine`'s flag is off. Time, precision and the pan's reduced release do follow the captured engine (`TransformableTests.ItKeepsTheEngineThatWasCurrentAtCreation`).
