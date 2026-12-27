using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Diagnostics;
using MonacoLabs.Presto.Gestures;

namespace MonacoLabs.Presto.Draggables;

public sealed partial class Draggable
{
    private Point Travel => new Point(_pointerX - _grabX, _pointerY - _grabY) * WindowToParent();

    Visual IGestureMember.Element => _copy is null ? _trigger : _pressedSource!;

    IInputElement IGestureMember.CaptureTarget => _trigger;

    void IGestureMember.Won(Point at, bool held)
    {
        if (_pending is not { } pointer)
            return;
        _pending = null;
        if (_copy is not null)
        {
            Reset();
            if (!_copy.Place(_pressedSource!))
            {
                pointer.Capture(null);
                return;
            }
            _scroller = _pressedSource!.FindAncestorOfType<ScrollViewer>();
            // The arena captured the trigger, as the host was not in the tree yet.
            pointer.Capture(_copy.Host);
            Grab(pointer, held ? at : _pressedAt, DragPhase.Grabbed);
            // The move that won was routed before the host had the capture; OnGrab may have ended the drag.
            if (!held && IsGrabbed)
                DragTo(at);
            return;
        }
        // A move that won has already paid the slop.
        Grab(pointer, at, held ? DragPhase.Grabbed : DragPhase.Dragging);
        // Only a lock's crosswise gate wins a two-axis press by moving, and the drag locks along it.
        if (!held && _locks && IsGrabbed)
            LockedAxis = _contestedAxis;
    }

    void IGestureMember.Lost() => EndPending();

    // Read each frame rather than at the grab, as an ancestor can zoom mid-drag.
    private Matrix WindowToParent() =>
        _dragging.GetVisualParent() is { } parent && TopLevel.GetTopLevel(parent) is { } root ? Linear(root, parent) : Matrix.Identity;

    // The linear part of the transform between two visuals' units; zero, moving nothing, when it cannot be inverted.
    private static Matrix Linear(Visual from, Visual to) =>
        from.TransformToVisual(to) is { } m ? new Matrix(m.M11, m.M12, m.M21, m.M22, 0, 0) : new Matrix(0, 0, 0, 0, 0, 0);

    private double ComputeVelocity(double dx, double dy)
    {
        if (_velocityTracker.AddDisplacement(Math.Sqrt(dx * dx + dy * dy), _engine.Now, _velocityMultiplier, _minVelocity, _maxVelocity))
            Velocity = _velocityTracker.Velocity;
        return Velocity;
    }

    private double PointerAngle(Matrix toParent)
    {
        var last = AlongLock(new Point(_pointerX - _pointerPrevX, _pointerY - _pointerPrevY) * toParent);
        return Math.Atan2(last.Y, last.X);
    }

    // A literal 0 rather than a product, as a -0 would turn a leftward angle from π to -π.
    private Point AlongLock(Point moved) => LockedAxis switch
    {
        Orientation.Horizontal => new Point(moved.X, 0),
        Orientation.Vertical => new Point(0, moved.Y),
        _ => moved,
    };

    private void ClearVelocity()
    {
        _velocityTracker.Reset();
        Velocity = 0;
        Angle = 0;
    }

    private void Update()
    {
        AutoScroll();
        var snappedX = _snappedX;
        var snappedY = _snappedY;
        var toParent = WindowToParent();
        var moved = AlongLock(new Point(_pointerX - _appliedX, _pointerY - _appliedY) * toParent);
        _coordX += moved.X;
        _coordY += moved.Y;
        _appliedX = _pointerX;
        _appliedY = _pointerY;
        var friction = 1 - _containerFriction;
        if (!OffX)
            SetX(TransformMath.Cushion(_coordX, _boundsLeft, _boundsRight, friction), false);
        if (!OffY)
            SetY(TransformMath.Cushion(_coordY, _boundsTop, _boundsBottom, friction), false);
        ComputeVelocity(moved.X, moved.Y);
        Angle = PointerAngle(toParent);
        if ((_snapX != null && _snappedX != snappedX) || (_snapY != null && _snappedY != snappedY))
            _parameters.OnSnap?.Invoke(this);
        HoverZones();
    }

    private void HandleEntered(object? sender, PointerEventArgs e)
    {
        if (!IsGrabbed)
            TakeCursor(_hoverCursor);
    }

    private void HandleExited(object? sender, PointerEventArgs e)
    {
        if (!IsGrabbed)
            RestoreCursor();
    }

    private void HandlePressed(object? sender, PointerPressedEventArgs e)
    {
        if (IsGrabbed || _pending is not null)
            return;
        if (e.Pointer.Type == PointerType.Mouse && !e.GetCurrentPoint(null).Properties.IsLeftButtonPressed)
            return;
        if (_parameters.Carry is { } carry)
        {
            if (e.Source is not Visual pressed || (carry.Source is { } pick ? pick(pressed) : _target) is not { } source)
                return;
            _pressedSource = source;
            _pressedAt = e.GetPosition(null);
            JoinArena(e, CarryGate(e.Pointer.Type != PointerType.Mouse));
            return;
        }
        if (e.Pointer.Type != PointerType.Mouse && ContestingGate() is { } gate)
        {
            _contestedAxis = gate.Axis;
            JoinArena(e, gate);
            return;
        }
        if (GestureArena.HasDraggable(e.Pointer))
            return;
        e.Handled = true;
        e.Pointer.Capture(_trigger);
        // Before OnGrab, which may already let go.
        GestureArena.Grabbed(e.Pointer, _trigger);
        Grab(e.Pointer, e.GetPosition(null), DragPhase.Grabbed);
    }

    private GestureGate? ContestingGate()
    {
        if (ReleaseRemaining() is not null)
            return null;
        bool scrollsX = false, scrollsY = false;
        for (var scroller = _target.FindAncestorOfType<ScrollViewer>(); scroller is not null; scroller = scroller.FindAncestorOfType<ScrollViewer>())
        {
            scrollsX |= scroller.HorizontalScrollBarVisibility != ScrollBarVisibility.Disabled && scroller.Extent.Width > scroller.Viewport.Width;
            scrollsY |= scroller.VerticalScrollBarVisibility != ScrollBarVisibility.Disabled && scroller.Extent.Height > scroller.Viewport.Height;
        }
        if (_locks && scrollsX != scrollsY)
            return scrollsY ? _lockGateX : _lockGateY;
        return _parameters.TouchHold > 0 || (_disabledX && scrollsX) || (_disabledY && scrollsY) ? _gate : null;
    }

    private GestureGate ContestedGate(bool disabledX, bool disabledY)
    {
        // With both axes dragged no direction tells a drag from a scroll, so only the hold claims.
        if (disabledX == disabledY)
            return GestureGate.HoldOnly(disabledX ? 0 : _parameters.TouchHold);
        var gate = GestureGate.Crosswise(disabledX ? Orientation.Vertical : Orientation.Horizontal);
        return gate with { Touch = gate.Touch with { Slop = Math.Max(_dragThreshold, GestureGate.TouchSlop) }, Hold = _parameters.TouchHold };
    }

    private GestureGate CarryGate(bool touch)
    {
        if (_disabledX && _disabledY)
            return GestureGate.HoldOnly(0);
        if (touch && _parameters.TouchHold > 0)
            return GestureGate.HoldOnly(_parameters.TouchHold);
        return GestureGate.SameAxis(_disabledX ? Orientation.Vertical : _disabledY ? Orientation.Horizontal : null, _dragThreshold);
    }

    private void JoinArena(PointerPressedEventArgs e, GestureGate gate)
    {
        _pending = e.Pointer;
        // A press can wait while an earlier release still plays, which stays Released.
        if (_phase == DragPhase.Idle)
            _phase = DragPhase.Pending;
        if (!GestureArena.Join(e, this, gate))
            EndPending();
    }

    private void EndPending()
    {
        _pending = null;
        if (_phase == DragPhase.Pending)
            _phase = DragPhase.Idle;
    }

    private void LeaveArena()
    {
        if (_pending is not { } pointer)
            return;
        EndPending();
        GestureArena.Leave(pointer, this);
    }

    private void Grab(IPointer pointer, Point position, DragPhase phase)
    {
        _pointer = pointer;
        _phase = phase;
        LockedAxis = null;
        // Not Stop: a throw grabbed again keeps its zone, and the drop resolves when the new release settles.
        Halt();
        TakeAxes();
        _shared = IsShared();
        _pointerX = _pointerPrevX = _appliedX = _grabX = position.X;
        _pointerY = _pointerPrevY = _appliedY = _grabY = position.Y;
        ClearVelocity();
        if (_copy is null)
            TakeCursor(_grabCursor);
        ScrollInView(100, 0, Eases.Out(3));
        if (_parameters.CancelOnEscape && TopLevel.GetTopLevel(_trigger) is { } root)
        {
            _escapeRoot = root;
            root.AddHandler(InputElement.KeyDownEvent, HandleKeyDown, RoutingStrategies.Tunnel);
        }
        Raise();
        _parameters.OnGrab?.Invoke(this);
    }

    private void TakeAxes()
    {
        AdoptAxes();
        UpdateBoundingValues();
        var friction = 1 - _containerFriction;
        var x = _grabValueX = X;
        var y = _grabValueY = Y;
        // The raw coordinate the cushioned position came from, so the next drag picks up where the friction left off.
        _coordX = _prevX = friction == 0 ? x : TransformMath.Cushion(x, _boundsLeft, _boundsRight, 1 / friction);
        _coordY = _prevY = friction == 0 ? y : TransformMath.Cushion(y, _boundsTop, _boundsBottom, 1 / friction);
    }

    private void AdoptAxes()
    {
        if (Animate.Adopt(_xProp))
            _destX = X;
        if (Animate.Adopt(_yProp))
            _destY = Y;
    }

    private bool IsShared() =>
        (!_disabledX && Animate.IsDrivenElsewhere(_xProp)) || (!_disabledY && Animate.IsDrivenElsewhere(_yProp));

    private void Raise()
    {
        if (_lift is { } lift)
        {
            lift.Play();
            return;
        }
        if (_parameters.Lift is not { } builder)
            return;
        using var origin = PrestoDiagnostics.Origin("Draggable");
        _lift = Presto.Animate(_dragging, builder.ToParams());
    }

    private void Lower()
    {
        _lift?.Revert();
        _lift = null;
    }

    private void HandleMoved(object? sender, PointerEventArgs e)
    {
        if (!IsGrabbed || e.Pointer != _pointer)
            return;
        // A scroller's recognizer tracks even a handled press, and would take the capture after its 5 DIPs.
        e.PreventGestureRecognition();
        var position = e.GetPosition(null);
        var passed = _phase == DragPhase.Dragging
            || (!_disabledX && Math.Abs(position.X - _grabX) > _dragThreshold)
            || (!_disabledY && Math.Abs(position.Y - _grabY) > _dragThreshold);
        if (passed)
            DragTo(position);
    }

    private void DragTo(Point position)
    {
        if (_shared || (_phase != DragPhase.Dragging && IsShared()))
        {
            _shared = false;
            TakeAxes();
        }
        _updateTicker.Resume();
        _pointerPrevX = _pointerX;
        _pointerPrevY = _pointerY;
        _pointerX = position.X;
        _pointerY = position.Y;
        if (_locks && LockedAxis is null)
        {
            var travel = Travel;
            LockedAxis = Math.Abs(travel.Y) > Math.Abs(travel.X) ? Orientation.Vertical : Orientation.Horizontal;
        }
        _phase = DragPhase.Dragging;
        _hovering = true;
        _parameters.OnDrag?.Invoke(this);
    }

    private void TakeCursor(Cursor? cursor)
    {
        if (cursor is null)
            return;
        if (!_cursorTaken)
        {
            _originalCursor = _trigger.Cursor;
            _cursorTaken = true;
        }
        _trigger.Cursor = cursor;
    }

    private void RestoreCursor()
    {
        if (!_cursorTaken)
            return;
        _trigger.Cursor = _originalCursor;
        _originalCursor = null;
        _cursorTaken = false;
    }

    private void ReleasePointer()
    {
        if (_pointer is { } pointer)
        {
            if (ReferenceEquals(pointer.Captured, _captor))
                pointer.Capture(null);
            GestureArena.LetGo(pointer);
        }
        _pointer = null;
        _escapeRoot?.RemoveHandler(InputElement.KeyDownEvent, HandleKeyDown);
        _escapeRoot = null;
    }
}
