using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Diagnostics;
using MonacoLabs.Presto.Gestures;
using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Transforms;

namespace MonacoLabs.Presto.Draggables;

/// <summary>
/// Pointer dragging of a control, written through an <see cref="Animatable"/>
/// over the two mapped axis properties, with per-axis enabling and modifiers, a drag threshold, snapping, container
/// bounds and container friction, and a release that throws the target on with the pointer's velocity.
/// </summary>
/// <remarks>
/// One pointer drags at a time, through a pointer capture on the trigger. A touch or pen waits for its first move or its
/// <see cref="DraggableParams.TouchHold"/> where a <see cref="ScrollViewer"/> around the target scrolls across the drag.
/// With <see cref="DraggableParams.Carry"/> a copy is dragged instead of the target, and every press waits.
/// </remarks>
public sealed partial class Draggable : IRevertible, IReleasable, IMemberTarget, IGestureMember
{
    private static readonly Dictionary<string, IPropertyAccessor> s_members = new()
    {
        [nameof(X)] = ObjectTargetAdapter.MemberAccessor.Of<Draggable, double>(draggable => draggable.X, (draggable, value) => draggable.X = value),
        [nameof(Y)] = ObjectTargetAdapter.MemberAccessor.Of<Draggable, double>(draggable => draggable.Y, (draggable, value) => draggable.Y = value),
        [nameof(ProgressX)] = ObjectTargetAdapter.MemberAccessor.Of<Draggable, double>(draggable => draggable.ProgressX, (draggable, value) => draggable.ProgressX = value),
        [nameof(ProgressY)] = ObjectTargetAdapter.MemberAccessor.Of<Draggable, double>(draggable => draggable.ProgressY, (draggable, value) => draggable.ProgressY = value),
    };

    internal const double DefaultScrollSpeed = 1.5;
    internal const double DefaultScrollThreshold = 20;
    private const double ResizeDebounce = 150;
    private const double ScrollInViewDuration = 350;
    private const double ReleaseDistance = 150;

    private static readonly Cursor s_grab = new(StandardCursorType.Hand);
    private static readonly Cursor s_grabbing = new(StandardCursorType.SizeAll);

    // Pointer events arrive long after construction, when the ambient engine may be another one.
    private readonly Engine _engine;
    private readonly Control _target;
    private readonly Control _trigger;
    // Null without Carry.
    private readonly CarriedCopy? _copy;
    // What the pointer moves: the host of a carry, otherwise the target.
    private readonly Control _dragging;
    private readonly Control _captor;
    private readonly DraggableParams _parameters;
    private readonly Timer _updateTicker;
    private readonly Timer _overshootTicker;
    private readonly Timer _resizeTicker;
    private readonly Coords _overshoot = new();
    private readonly Coords _scroll = new();
    private readonly Spring _releaseSpringX;
    private readonly Spring _releaseSpringY;
    private readonly Ease _releaseEase;
    private readonly bool _hasReleaseSpring;
    private readonly VelocityTracker _velocityTracker = new();
    private readonly string _xProp;
    private readonly string _yProp;
    private readonly bool _xIsLayout;
    private readonly bool _yIsLayout;
    private readonly bool _disabledX;
    private readonly bool _disabledY;
    private readonly bool _locks;

    private Thickness _padding;
    private Func<double, double>? _snapX;
    private Func<double, double>? _snapY;
    private ScrollViewer? _scroller;
    private Animation? _overshootOut;
    private Animation? _overshootBack;
    private Animation? _scrolling;
    private Cursor? _hoverCursor;
    private Cursor? _grabCursor;
    private Cursor? _originalCursor;
    private bool _cursorTaken;
    private double _dragThreshold = GestureGate.DefaultDragThreshold;
    private GestureGate? _gate;
    // The gates a locked draggable joins with among scrollers of one axis, dragging across them.
    private GestureGate? _lockGateX;
    private GestureGate? _lockGateY;
    private Orientation? _contestedAxis;
    private double _containerFriction;
    private double _releaseContainerFriction;
    private double _minVelocity;
    private double _maxVelocity;
    private double _velocityMultiplier;
    private double _scrollSpeed;
    private double _scrollThreshold;
    private double _boundsTop = -Constants.MaxValue;
    private double _boundsRight = Constants.MaxValue;
    private double _boundsBottom = Constants.MaxValue;
    private double _boundsLeft = -Constants.MaxValue;
    private double _coordX;
    private double _coordY;
    private double _prevX;
    private double _prevY;
    private double _pointerX;
    private double _pointerY;
    private double _pointerPrevX;
    private double _pointerPrevY;
    private double _appliedX;
    private double _appliedY;
    private double _grabX;
    private double _grabY;
    private double _grabValueX;
    private double _grabValueY;
    private TopLevel? _escapeRoot;
    private double _snappedX;
    private double _snappedY;
    private double _destX;
    private double _destY;
    private IPointer? _pointer;
    private IPointer? _pending;
    private Control? _pressedSource;
    private Point _pressedAt;
    private Animation? _lift;
    private bool _manual;
    private bool _enabled;
    private DragPhase _phase;
    private bool _updated;
    private bool _reverted;
    private bool _scrollLocked;
    // Another animation was moving the target when it was pressed, and does until a drag takes over.
    private bool _shared;
    private IRevertible? _awaitingLayout;
    private bool _hovering;
    private MotionValue? _xValue;
    private MotionValue? _yValue;
    private LayoutTransition? _flight;
    private LayoutTransition? _displacedLayout;

    internal Draggable(Control target, DraggableParams parameters)
    {
        if (parameters is { Carry: not null, Container: not null })
            throw new InvalidOperationException("A carried drag cannot have a Container, which has to be an ancestor of what is dragged; use ContainerBounds.");
        GestureOwners.Claim(target, this);
        _engine = Engine.Current;
        _engine.CurrentScope?.Register(this);
        _target = target;
        _trigger = parameters.Trigger ?? target;
        _parameters = parameters;
        if (parameters.Carry is { } carry)
            _copy = new CarriedCopy(carry);
        _dragging = _copy?.Host ?? target;
        _captor = _copy?.Host ?? _trigger;

        var x = parameters.X;
        var y = parameters.Y;
        _xProp = x?.MapTo?.Unwrap() ?? "X";
        _yProp = y?.MapTo?.Unwrap() ?? "Y";
        _xIsLayout = TransformShorthands.Parse(_xProp) is null;
        _yIsLayout = TransformShorthands.Parse(_yProp) is null;
        _disabledX = x is { Enabled: false };
        _disabledY = y is { Enabled: false };
        _locks = parameters.DirectionLock && !_disabledX && !_disabledY;

        var suppliedSpring = parameters.ReleaseEase?.Raw as Spring;
        _hasReleaseSpring = suppliedSpring != null;
        _releaseSpringX = suppliedSpring ?? NewReleaseSpring(parameters);
        _releaseSpringY = suppliedSpring ?? NewReleaseSpring(parameters);
        _releaseEase = parameters.ReleaseEase is { } releaseEase ? releaseEase.Resolve(target, 0, 1, out _) : Eases.OutQuint;
        _velocityTracker.AddDisplacement(0, _engine.Now);

        // Before the animatable, which settles a throw as the target detaches.
        target.DetachedFromVisualTree += HandleDetached;
        using var origin = PrestoDiagnostics.Origin("Draggable");
        Animate = _dragging.CreateAnimatable(new AvaloniaAnimatableParams
        {
            [_xProp] = new AnimatableProperty { Duration = 0, Modifier = x?.Modifier, Composition = x?.Composition },
            [_yProp] = new AnimatableProperty { Duration = 0, Modifier = y?.Modifier, Composition = y?.Composition },
            Modifier = parameters.Modifier,
            OnUpdate = HandleRender,
            OnComplete = HandleSettle,
        });

        _updateTicker = Presto.CreateTimer(new TimerParams { Autoplay = false, OnUpdate = _ => Update() });
        _overshootTicker = Presto.CreateTimer(new TimerParams
        {
            Autoplay = false,
            // Stretched to the release duration on every release; an infinite duration would not scale.
            Duration = 1,
            OnUpdate = _ =>
            {
                _updated = true;
                _manual = true;
                // Duration 1 rather than 0 so the animatable does not complete mid-throw and report a settle.
                if (!OffX)
                    Animate.Set(_xProp, _overshoot.X, 1);
                if (!OffY)
                    Animate.Set(_yProp, _overshoot.Y, 1);
            },
            OnComplete = _ =>
            {
                _manual = false;
                SetAxes(OffX ? null : _overshoot.X, 0, null, OffY ? null : _overshoot.Y, 0, null);
            },
        });
        _resizeTicker = Presto.CreateTimer(new TimerParams
        {
            Autoplay = false,
            Duration = ResizeDebounce * Globals.TimeScale,
            OnComplete = _ =>
            {
                _parameters.OnResize?.Invoke(this);
                Refresh();
                _parameters.OnAfterResize?.Invoke(this);
            },
        });

        Enable();
        Refresh();
        _target.SizeChanged += HandleSizeChanged;
        if (parameters.Container is { } container && container != _target)
            container.SizeChanged += HandleSizeChanged;
    }

    /// <summary>The animatable the axes are written through, so a drag can be scripted: <c>Animate.Set("X", 100, 250)</c>.</summary>
    public Animatable Animate { get; }

    /// <summary>The target's position along that axis, in the unit of the property the axis maps to.</summary>
    public double X
    {
        get => Utils.Round(Animate.Get(_xProp), _engine.Precision);
        set => SetX(value, false);
    }

    /// <inheritdoc cref="X"/>
    public double Y
    {
        get => Utils.Round(Animate.Get(_yProp), _engine.Precision);
        set => SetY(value, false);
    }

    /// <summary>A <see cref="MotionValue"/> mirroring <see cref="X"/>, updated whenever the axis renders and frozen once the draggable reverts.</summary>
    public MotionValue XValue => _xValue ??= Animate.ValueOf(_xProp).Map(v => Utils.Round(v, _engine.Precision));

    /// <inheritdoc cref="XValue"/>
    public MotionValue YValue => _yValue ??= Animate.ValueOf(_yProp).Map(v => Utils.Round(v, _engine.Precision));

    /// <summary>Where the target sits between the container bounds on that axis, 0 at the start edge and 1 at the end.</summary>
    public double ProgressX
    {
        get => Utils.MapRange(X, _boundsLeft, _boundsRight, 0, 1);
        set => SetX(Utils.MapRange(value, 0, 1, _boundsLeft, _boundsRight), false);
    }

    /// <inheritdoc cref="ProgressX"/>
    public double ProgressY
    {
        get => Utils.MapRange(Y, _boundsTop, _boundsBottom, 0, 1);
        set => SetY(Utils.MapRange(value, 0, 1, _boundsTop, _boundsBottom), false);
    }

    IReadOnlyDictionary<string, IPropertyAccessor> IMemberTarget.Members => s_members;

    /// <summary>The angle of the whole drag, from where it was grabbed to the pointer, in the parent's units.</summary>
    internal double DragAngle => Math.Atan2(Travel.Y, Travel.X);

    /// <summary>Pointer speed over the last three sampled frames, in units per millisecond; the release throw is scaled by it.</summary>
    public double Velocity { get; private set; }

    /// <summary>Direction of the last pointer move, in radians.</summary>
    public double Angle { get; private set; }

    /// <summary>
    /// The axis a <see cref="DraggableParams.DirectionLock"/> committed the drag to, null until it locks; it stays through the
    /// release and clears at the next grab.
    /// </summary>
    public Orientation? LockedAxis { get; private set; }

    private bool IsGrabbed => _phase is DragPhase.Grabbed or DragPhase.Dragging;

    private bool OffX => _disabledX || LockedAxis == Orientation.Vertical;

    private bool OffY => _disabledY || LockedAxis == Orientation.Horizontal;

    /// <summary>The <see cref="DraggableParams.DropGroup"/> zone the target is over, tracked through the drag and the release throw.</summary>
    public Control? Zone { get; private set; }

    /// <summary>With <see cref="DraggableParams.Carry"/>, the element the copy was last taken from; null before the first grab.</summary>
    public Control? Source => _copy?.Source;

    /// <summary>The <see cref="StyledElement.DataContext"/> of <see cref="Source"/> as it was at the grab.</summary>
    public object? Item => _copy?.Item;

    /// <summary>Stops the drag and every animation running on the target's axes, leaving it where it is.</summary>
    /// <remarks>
    /// Only the draggable's own release, overshoot and scroll animations are canceled; animations on other targets keep running.
    /// <see cref="Zone"/> is cleared without a drop or a miss, and a carried copy already let go is removed.
    /// </remarks>
    public Draggable Stop()
    {
        // First: halting a throw settles it, which would drop on the zone.
        EndDrop();
        Halt();
        RemoveCopy();
        return this;
    }

    /// <summary>Stops the drag and puts both axes back to 0, unclamped even when the container's bounds exclude it.</summary>
    public Draggable Reset() => Reset(reverting: false);

    private Draggable Reset(bool reverting)
    {
        Stop();
        AdoptAxes();
        _resizeTicker.Pause();
        _phase = DragPhase.Idle;
        _updated = _shared = false;
        LockedAxis = null;
        LeaveArena();
        ReleasePointer();
        SetX(0, true, write: Animate.Get(_xProp) != 0 && !(reverting && Animate.IsDrivenElsewhere(_xProp)));
        SetY(0, true, write: Animate.Get(_yProp) != 0 && !(reverting && Animate.IsDrivenElsewhere(_yProp)));
        Lower();
        RemoveCopy();
        _coordX = _coordY = 0;
        _pointerX = _pointerY = _pointerPrevX = _pointerPrevY = _appliedX = _appliedY = _grabX = _grabY = 0;
        ClearVelocity();
        return this;
    }

    /// <summary>
    /// Moves the target into <paramref name="panel"/> at <paramref name="index"/> (appended when null), resets its axes to 0 and
    /// flies it into its new slot from where it is drawn now, position only, over the release's settling duration and ease.
    /// </summary>
    /// <remarks>Meant for <see cref="DraggableParams.OnDrop"/>. An <c>AnimateLayout</c> on the target is armed again once the flight lands.</remarks>
    /// <exception cref="InvalidOperationException">The target's parent is not a <see cref="Panel"/>, or the draggable carries a copy.</exception>
    public Draggable Reparent(Panel panel, int? index = null)
    {
        if (_copy is not null)
            throw new InvalidOperationException("Reparent moves the target, which stays in place with Carry.");
        if (_target.Parent is not Panel parent)
            throw new InvalidOperationException("Reparent needs the target's parent to be a Panel.");
        // Taken before the flight replaces it; a XAML Animate.Layout (Replaced set) re-arms itself.
        if (LayoutTransition.Live(_target) is { Once: false, Replaced: null } layout)
        {
            layout.Displaced = true;
            _displacedLayout = layout;
        }
        _releaseSpringX.Velocity = 0;
        var flight = _flight = PrestoAvalonia.AnimateSharedElement(
            _target, _target, SettlingDuration(_releaseSpringX), _hasReleaseSpring ? _releaseSpringX.Ease : _releaseEase, LayoutAnimateMode.Position);
        parent.Children.Remove(_target);
        panel.Children.Insert(index ?? panel.Children.Count, _target);
        Reset();
        if (_displacedLayout is not null)
            RearmLayoutAfter(flight);
        return this;
    }

    /// <summary>Reads the parameters that can change — container, padding, snapping, threshold, friction, velocity, cursors — and measures the bounds again.</summary>
    /// <remarks>
    /// A release still in flight is re-aimed at its destination clamped to the new bounds, and settles there; an
    /// <see cref="DraggableParams.ReleaseInertia"/> release is resolved again from its current value and velocity instead.
    /// </remarks>
    public Draggable Refresh()
    {
        AdoptAxes();
        var currentX = X;
        var currentY = Y;
        _padding = _parameters.ContainerPadding ?? default;
        _snapX = _parameters.X?.Snap ?? _parameters.Snap;
        _snapY = _parameters.Y?.Snap ?? _parameters.Snap;
        _dragThreshold = _parameters.DragThreshold ?? GestureGate.DefaultDragThreshold;
        _gate = ContestedGate(_disabledX, _disabledY);
        if (_locks)
            (_lockGateX, _lockGateY) = (ContestedGate(false, true), ContestedGate(true, false));
        _containerFriction = Utils.Clamp(_parameters.ContainerFriction ?? .8, 0, 1);
        _releaseContainerFriction = Utils.Clamp(_parameters.ReleaseContainerFriction ?? _containerFriction, 0, 1);
        _minVelocity = _parameters.MinVelocity ?? 0;
        _maxVelocity = _parameters.MaxVelocity ?? (_copy is null ? 50 : 0);
        _velocityMultiplier = _parameters.VelocityMultiplier ?? 1;
        _scrollSpeed = _parameters.ScrollSpeed ?? DefaultScrollSpeed;
        _scrollThreshold = _parameters.ScrollThreshold ?? DefaultScrollThreshold;
        var cursor = _parameters.Cursor;
        _hoverCursor = cursor is { Enabled: false } ? null : cursor?.OnHover ?? (_parameters.Carry?.Source is null ? s_grab : null);
        _grabCursor = cursor is { Enabled: false } ? null : cursor?.OnGrab ?? s_grabbing;
        _copy?.Host.Cursor = _grabCursor;
        if (_parameters.Container is not null && _target.Bounds is { Width: 0 } or { Height: 0 })
        {
            // Without a slot the target reads as standing in the container's corner.
            _awaitingLayout?.Revert();
            _awaitingLayout = PrestoAvalonia.AfterArrange(_target, () => Refresh());
            return this;
        }
        UpdateBoundingValues();
        if (!IsGrabbed && ReleaseRemaining() is { } remaining)
        {
            RetargetRelease(remaining);
            return this;
        }
        SetX(Utils.Clamp(currentX, _boundsLeft, _boundsRight), true, write: !Animate.IsDrivenElsewhere(_xProp));
        SetY(Utils.Clamp(currentY, _boundsTop, _boundsBottom), true, write: !Animate.IsDrivenElsewhere(_yProp));
        return this;
    }

    /// <summary>Scrolls the nearest <see cref="ScrollViewer"/> until the target's destination is <paramref name="gap"/> inside its viewport.</summary>
    public Draggable ScrollInView(double? duration = null, double gap = 0, EaseValue? ease = null)
    {
        if (_scroller is not { } scroller || OutOfView(gap, _destX - X, _destY - Y) is not { } overflow)
            return this;
        if (overflow.X == 0 && overflow.Y == 0)
            return this;
        var offset = scroller.Offset;
        _scroll.X = offset.X;
        _scroll.Y = offset.Y;
        _scrollLocked = true;
        using var origin = PrestoDiagnostics.Origin("Draggable");
        _scrolling = Presto.Animate(_scroll, new AnimationParams
        {
            ["X"] = ClampScroll(offset.X + overflow.X, scroller.Extent.Width, scroller.Viewport.Width),
            ["Y"] = ClampScroll(offset.Y + overflow.Y, scroller.Extent.Height, scroller.Viewport.Height),
            Duration = duration ?? ScrollInViewDuration * Globals.TimeScale,
            Ease = ease ?? (EaseValue)Eases.InOutQuad,
            OnUpdate = _ => scroller.Offset = new Vector(_scroll.X, _scroll.Y),
            OnComplete = _ => _scrollLocked = false,
        });
        return this;
    }

    /// <summary>Moves the target itself until it is <paramref name="gap"/> inside the nearest <see cref="ScrollViewer"/>'s viewport, snapped and clamped like a release.</summary>
    public Draggable AnimateInView(double? duration = null, double gap = 0, EaseValue? ease = null)
    {
        Stop();
        UpdateBoundingValues();
        if (OutOfView(gap, 0, 0) is not { } overflow)
            return this;
        var back = new Point(overflow.X, overflow.Y) * Linear(_scroller!, _target.GetVisualParent()!);
        var easeValue = ease ?? (EaseValue)Eases.InOutQuad;
        var length = duration ?? ScrollInViewDuration * Globals.TimeScale;
        SetAxes(
            back.X != 0 ? Snapped(X - back.X, _snapX, _boundsLeft, _boundsRight) : null, length, easeValue,
            back.Y != 0 ? Snapped(Y - back.Y, _snapY, _boundsTop, _boundsBottom) : null, length, easeValue);
        return this;
    }

    /// <summary>Starts listening for pointers on the trigger.</summary>
    public Draggable Enable()
    {
        if (_enabled)
            return this;
        _enabled = true;
        _reverted = false;
        Scope.Revived(this);
        _trigger.PointerEntered += HandleEntered;
        _trigger.PointerExited += HandleExited;
        // A ListBoxItem handles its press, which a carry still joins.
        _trigger.AddHandler(InputElement.PointerPressedEvent, HandlePressed, handledEventsToo: _copy is not null);
        _captor.PointerMoved += HandleMoved;
        _captor.PointerReleased += HandleReleased;
        _captor.PointerCaptureLost += HandleCaptureLost;
        return this;
    }

    /// <summary>Stops listening for pointers and drops the drag in progress, leaving the target where it is; a release already in flight runs on.</summary>
    public Draggable Disable()
    {
        _enabled = false;
        _updateTicker.Pause();
        // The grab's scroll into view; a release's runs on with the throw.
        if (IsGrabbed)
        {
            _scrolling?.Cancel();
            _scrolling = null;
            _scrollLocked = false;
        }
        _phase = DragPhase.Idle;
        _updated = false;
        LockedAxis = null;
        EndDrop();
        LeaveArena();
        Lower();
        ReleasePointer();
        RemoveCopy();
        RestoreCursor();
        _trigger.PointerEntered -= HandleEntered;
        _trigger.PointerExited -= HandleExited;
        _trigger.PointerPressed -= HandlePressed;
        _captor.PointerMoved -= HandleMoved;
        _captor.PointerReleased -= HandleReleased;
        _captor.PointerCaptureLost -= HandleCaptureLost;
        return this;
    }

    /// <summary>Undoes everything the draggable did: the axes and the cursor go back to what they were before it existed and every handler is detached.</summary>
    public Draggable Revert()
    {
        _awaitingLayout?.Revert();
        Reset(reverting: true);
        Disable();
        _updateTicker.Revert();
        _overshootTicker.Revert();
        _resizeTicker.Revert();
        Animate.Revert();
        _flight?.Revert();
        _target.DetachedFromVisualTree -= HandleDetached;
        _target.SizeChanged -= HandleSizeChanged;
        if (_parameters.Container is { } container && container != _target)
            container.SizeChanged -= HandleSizeChanged;
        GestureOwners.Release(_target, this);
        _reverted = true;
        return this;
    }

    void IRevertible.Revert() => Revert();

    bool IReleasable.IsReleased => _reverted;

    private void Halt()
    {
        _updateTicker.Pause();
        _overshootTicker.Pause();
        foreach (var animation in Animate.Animations.Values)
            animation.Pause();
        Presto.Remove(this);
        // Canceled rather than removed: unlinking the engine's next child mid-frame drops every child after it.
        _overshootOut?.Cancel();
        _overshootBack?.Cancel();
        _scrolling?.Cancel();
        _overshootOut = _overshootBack = _scrolling = null;
    }

    private static Spring NewReleaseSpring(DraggableParams parameters) =>
        new(parameters.ReleaseMass ?? 1, parameters.ReleaseStiffness ?? 80, parameters.ReleaseDamping ?? 20);

    private static Point? LayoutOffset(Visual from, Visual to)
    {
        double x = 0, y = 0;
        for (Visual? visual = from; visual != null; visual = visual.GetVisualParent())
        {
            if (ReferenceEquals(visual, to))
                return new Point(x, y);
            x += visual.Bounds.X;
            y += visual.Bounds.Y;
        }
        return null;
    }

    private void SetX(double x, bool muteUpdateCallback, bool write = true)
    {
        if (_disabledX)
            return;
        var value = Utils.Round(x, 5);
        _overshootTicker.Pause();
        // A zero duration write completes inside Set, so _manual keeps that completion from reading as a settle.
        _manual = true;
        _updated = !muteUpdateCallback;
        _destX = value;
        _snappedX = _snapX?.Invoke(value) ?? value;
        if (write)
            Animate.Set(_xProp, value, 0);
        _manual = false;
    }

    private void SetY(double y, bool muteUpdateCallback, bool write = true)
    {
        if (_disabledY)
            return;
        var value = Utils.Round(y, 5);
        _overshootTicker.Pause();
        _manual = true;
        _updated = !muteUpdateCallback;
        _destY = value;
        _snappedY = _snapY?.Invoke(value) ?? value;
        if (write)
            Animate.Set(_yProp, value, 0);
        _manual = false;
    }

    private void UpdateBoundingValues()
    {
        // A carry keeps the one it took at the grab, as its source can be recycled mid-drag.
        if (_copy is null)
            _scroller = _target.FindAncestorOfType<ScrollViewer>();
        if (_parameters.ContainerBounds is { } bounds)
        {
            var rect = bounds(this);
            _boundsTop = rect.Top + _padding.Top;
            _boundsRight = rect.Right - _padding.Right;
            _boundsBottom = rect.Bottom - _padding.Bottom;
            _boundsLeft = rect.Left + _padding.Left;
            return;
        }
        // Keeps the last measurement rather than throwing when the container has left the tree mid-drag.
        if (_parameters.Container is not { } container || LayoutOffset(_target, container) is not { } offset)
            return;
        // Bounds are the target at axis value 0; a layout property moves the target's own bounds, a render transform does not.
        var originX = offset.X - (_xIsLayout ? X : 0);
        var originY = offset.Y - (_yIsLayout ? Y : 0);
        _boundsTop = _padding.Top - originY;
        _boundsRight = container.Bounds.Width - _padding.Right - _target.Bounds.Width - originX;
        _boundsBottom = container.Bounds.Height - _padding.Bottom - _target.Bounds.Height - originY;
        _boundsLeft = _padding.Left - originX;
    }

    private Vector? OutOfView(double gap, double dx, double dy)
    {
        if (_copy is not null || _scroller is not { } scroller || _target.GetVisualParent() is not { } parent || Drawn(_target, scroller) is not { } drawn)
            return null;
        var shift = new Point(dx, dy) * Linear(parent, scroller);
        var left = drawn.X + shift.X - gap;
        var top = drawn.Y + shift.Y - gap;
        var right = drawn.Right + shift.X + gap - scroller.Viewport.Width;
        var bottom = drawn.Bottom + shift.Y + gap - scroller.Viewport.Height;
        return new Vector(left < 0 ? left : Math.Max(right, 0), top < 0 ? top : Math.Max(bottom, 0));
    }

    private void HandleDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        EndDrop();
        LeaveArena();
        // A trigger inside the target loses the capture as it detaches, once the target's animations are paused.
        if (_captor != _target && !_target.IsVisualAncestorOf(_captor))
            Release();
        RemoveCopy();
    }

    private void HandleSizeChanged(object? sender, SizeChangedEventArgs e) => _resizeTicker.Restart();

    // Skipped once a later Reparent or a revert has replaced the flight.
    private async void RearmLayoutAfter(LayoutTransition flight)
    {
        await flight.Then();
        if (LayoutTransition.Live(_target) != flight || _displacedLayout is not { } layout)
            return;
        _displacedLayout = null;
        layout.Rearm();
    }

    private enum DragPhase
    {
        Idle,
        Pending,
        Grabbed,
        Dragging,
        Released,
    }

    private sealed class Coords : IMemberTarget
    {
        private static readonly Dictionary<string, IPropertyAccessor> s_members = new()
        {
            [nameof(X)] = ObjectTargetAdapter.MemberAccessor.Of<Coords, double>(coords => coords.X, (coords, value) => coords.X = value),
            [nameof(Y)] = ObjectTargetAdapter.MemberAccessor.Of<Coords, double>(coords => coords.Y, (coords, value) => coords.Y = value),
        };

        public double X { get; set; }
        public double Y { get; set; }

        IReadOnlyDictionary<string, IPropertyAccessor> IMemberTarget.Members => s_members;
    }
}
