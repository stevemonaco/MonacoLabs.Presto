using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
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
public sealed class Draggable : IRevertible, IReleasable, IMemberTarget, IGestureMember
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
    // Holds the copy of a carry, in the overlay layer only while one is out; null without Carry.
    private readonly Canvas? _host;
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
    private Bitmap? _snapshot;
    private IDisposable? _dimmed;
    private Animation? _fade;
    private Animation? _lift;
    private bool _manual;
    private bool _enabled;
    private bool _grabbed;
    private bool _dragged;
    private bool _updated;
    private bool _released;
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
        // Unrounded, as the copy stands exactly where a scaled parent draws its source.
        if (parameters.Carry is not null)
            _host = new Canvas { IsHitTestVisible = false, UseLayoutRounding = false };
        _dragging = _host ?? target;
        _captor = _host ?? _trigger;

        var x = parameters.X;
        var y = parameters.Y;
        _xProp = x?.MapTo ?? "X";
        _yProp = y?.MapTo ?? "Y";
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

    private Point Travel => new Point(_pointerX - _grabX, _pointerY - _grabY) * WindowToParent();

    Visual IGestureMember.Element => _host is null ? _trigger : _pressedSource!;

    IInputElement IGestureMember.CaptureTarget => _trigger;

    /// <summary>Pointer speed over the last three sampled frames, in units per millisecond; the release throw is scaled by it.</summary>
    public double Velocity { get; private set; }

    /// <summary>Direction of the last pointer move, in radians.</summary>
    public double Angle { get; private set; }

    /// <summary>
    /// The axis a <see cref="DraggableParams.DirectionLock"/> committed the drag to, null until it locks; it stays through the
    /// release and clears at the next grab.
    /// </summary>
    public Orientation? LockedAxis { get; private set; }

    private bool OffX => _disabledX || LockedAxis == Orientation.Vertical;

    private bool OffY => _disabledY || LockedAxis == Orientation.Horizontal;

    /// <summary>The <see cref="DraggableParams.DropGroup"/> zone the target is over, tracked through the drag and the release throw.</summary>
    public Control? Zone { get; private set; }

    /// <summary>With <see cref="DraggableParams.Carry"/>, the element the copy was last taken from; null before the first grab.</summary>
    public Control? Source { get; private set; }

    /// <summary>The <see cref="StyledElement.DataContext"/> of <see cref="Source"/> as it was at the grab.</summary>
    public object? Item { get; private set; }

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
        _grabbed = _dragged = _updated = _released = _shared = false;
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
        if (_host is not null)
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
        _maxVelocity = _parameters.MaxVelocity ?? (_host is null ? 50 : 0);
        _velocityMultiplier = _parameters.VelocityMultiplier ?? 1;
        _scrollSpeed = _parameters.ScrollSpeed ?? DefaultScrollSpeed;
        _scrollThreshold = _parameters.ScrollThreshold ?? DefaultScrollThreshold;
        var cursor = _parameters.Cursor;
        _hoverCursor = cursor is { Enabled: false } ? null : cursor?.OnHover ?? (_parameters.Carry?.Source is null ? s_grab : null);
        _grabCursor = cursor is { Enabled: false } ? null : cursor?.OnGrab ?? s_grabbing;
        _host?.Cursor = _grabCursor;
        if (_parameters.Container is not null && _target.Bounds is { Width: 0 } or { Height: 0 })
        {
            // Without a slot the target reads as standing in the container's corner.
            _awaitingLayout?.Revert();
            _awaitingLayout = PrestoAvalonia.AfterArrange(_target, () => Refresh());
            return this;
        }
        UpdateBoundingValues();
        if (!_grabbed && ReleaseRemaining() is { } remaining)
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
        _trigger.AddHandler(InputElement.PointerPressedEvent, HandlePressed, handledEventsToo: _host is not null);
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
        if (_grabbed)
        {
            _scrolling?.Cancel();
            _scrolling = null;
            _scrollLocked = false;
        }
        _grabbed = _dragged = _updated = _released = false;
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

    void IGestureMember.Won(Point at, bool held)
    {
        if (_pending is not { } pointer)
            return;
        _pending = null;
        if (_host is not null)
        {
            Reset();
            if (!PlaceCopy(_host, _pressedSource!))
            {
                pointer.Capture(null);
                return;
            }
            // The arena captured the trigger, as the host was not in the tree yet.
            pointer.Capture(_host);
            Grab(pointer, held ? at : _pressedAt);
            // The move that won was routed before the host had the capture; OnGrab may have ended the drag.
            if (!held && _grabbed)
                DragTo(at);
            return;
        }
        // A move that won has already paid the slop.
        _dragged = !held;
        Grab(pointer, at);
        // Only a lock's crosswise gate wins a two-axis press by moving, and the drag locks along it.
        if (!held && _locks && _grabbed)
            LockedAxis = _contestedAxis;
    }

    void IGestureMember.Lost() => _pending = null;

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

    private static double Snapped(double value, Func<double, double>? snap, double min, double max) =>
        Utils.Clamp(Utils.Round(snap?.Invoke(value) ?? value, 5), min, max);

    internal static double ClampScroll(double value, double extent, double viewport) =>
        Utils.Clamp(value, 0, Math.Max(0, extent - viewport));

    /// <summary>How far one frame scrolls <paramref name="viewport"/> for a pointer at <paramref name="point"/>, which ramps up across the edge bands.</summary>
    internal static Vector EdgeScroll(Point point, Size viewport, double speed, double threshold) => new Vector(
        Utils.Clamp((point.X - threshold) / threshold, -1, 0) + Utils.Clamp((point.X - (viewport.Width - threshold)) / threshold, 0, 1),
        Utils.Clamp((point.Y - threshold) / threshold, -1, 0) + Utils.Clamp((point.Y - (viewport.Height - threshold)) / threshold, 0, 1)) * (speed * 10);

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
        if (_host is null)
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
        if (_host is not null || _scroller is not { } scroller || _target.GetVisualParent() is not { } parent || Drawn(_target, scroller) is not { } drawn)
            return null;
        var shift = new Point(dx, dy) * Linear(parent, scroller);
        var left = drawn.X + shift.X - gap;
        var top = drawn.Y + shift.Y - gap;
        var right = drawn.Right + shift.X + gap - scroller.Viewport.Width;
        var bottom = drawn.Bottom + shift.Y + gap - scroller.Viewport.Height;
        return new Vector(left < 0 ? left : Math.Max(right, 0), top < 0 ? top : Math.Max(bottom, 0));
    }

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

    private void AutoScroll()
    {
        if (_scrollLocked || _scrollSpeed == 0 || _scrollThreshold == 0)
            return;
        if (_scroller is not { } scroller)
            return;
        if (TopLevel.GetTopLevel(scroller) is not { } root || root.TranslatePoint(new Point(_pointerX, _pointerY), scroller) is not { } point)
            return;
        var viewport = scroller.Viewport;
        // A copy leaves the list, which must not scroll on while it is over a zone outside.
        if (_host is not null && !new Rect(viewport).Contains(point))
            return;
        var delta = EdgeScroll(point, viewport, _scrollSpeed, _scrollThreshold);
        if (delta.X == 0 && delta.Y == 0)
            return;
        var offset = scroller.Offset;
        var x = OffX ? offset.X : ClampScroll(offset.X + delta.X, scroller.Extent.Width, viewport.Width);
        var y = OffY ? offset.Y : ClampScroll(offset.Y + delta.Y, scroller.Extent.Height, viewport.Height);
        if (_host is null)
        {
            // The content slides under the pointer, so the target follows it to stay where the pointer left it.
            var followed = new Point(x - offset.X, y - offset.Y) * Linear(scroller, _target.GetVisualParent()!);
            _coordX += followed.X;
            _coordY += followed.Y;
        }
        scroller.Offset = new Vector(x, y);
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

    private void HoverZones()
    {
        if (!_hovering || _parameters.DropGroup is not { } group || TopLevel.GetTopLevel(_dragging) is not { } root)
            return;
        var zone = FindZone(group, root);
        if (zone == Zone)
            return;
        MoveZone(zone);
        _parameters.OnZoneChange?.Invoke(this);
    }

    // Subscribed only while a zone is held, so the static event never keeps an idle draggable alive.
    private void MoveZone(Control? zone)
    {
        if (Zone is { } left)
        {
            ((IPseudoClasses)left.Classes).Set(":dragover", false);
            DropZones.Left -= HandleZoneLeft;
        }
        if (zone is not null)
        {
            ((IPseudoClasses)zone.Classes).Set(":dragover", true);
            DropZones.Left += HandleZoneLeft;
        }
        Zone = zone;
    }

    private void EndDrop()
    {
        _hovering = false;
        MoveZone(null);
    }

    private void HandleZoneLeft(Control zone)
    {
        if (zone != Zone)
            return;
        MoveZone(null);
        _parameters.OnZoneChange?.Invoke(this);
    }

    // Zones are walked in registration order, so on a tie the one registered last wins.
    private Control? FindZone(string group, TopLevel root)
    {
        if (DropZones.Of(root) is not { } zones || Drawn(_dragging, root) is not { } drawn)
            return null;
        var hit = _parameters.DropHit;
        var point = hit == DropHit.Pointer ? new Point(_pointerX, _pointerY) : drawn.Center;
        Control? found = null;
        var largest = 0d;
        for (var i = 0; i < zones.Count; i++)
        {
            var zone = zones[i];
            if (!DropZones.IsUsable(zone, group) || zone == _dragging || _dragging.IsVisualAncestorOf(zone))
                continue;
            if (Drawn(zone, root) is not { } bounds)
                continue;
            if (hit == DropHit.Overlap)
            {
                var overlap = bounds.Intersect(drawn);
                var area = overlap.Width * overlap.Height;
                if (area <= 0 || area < largest || !Accepts(zone))
                    continue;
                largest = area;
                found = zone;
            }
            else if (bounds.Contains(point) && Accepts(zone))
            {
                found = zone;
            }
        }
        return found;
    }

    private bool Accepts(Control zone) => _parameters.CanDrop?.Invoke(this, zone) ?? true;

    private void HandleRender(Animatable _)
    {
        var hasReleased = _released && !(_grabbed && _updated);
        var x = X;
        var y = Y;
        var dx = x - _prevX;
        var dy = y - _prevY;
        _prevX = x;
        _prevY = y;
        if (_updated && (dx != 0 || dy != 0))
            _parameters.OnUpdate?.Invoke(this);
        if (!hasReleased)
        {
            _updated = false;
        }
        else
        {
            ComputeVelocity(dx, dy);
            Angle = Math.Atan2(dy, dx);
        }
        if (!_grabbed && _parameters.DropHit != DropHit.Pointer)
            HoverZones();
    }

    private void HandleSettle(Animatable _)
    {
        // Cleared before the callback so a drag started from inside it is not taken for the tail of this one.
        if (!_grabbed && _released)
            _released = false;
        if (_manual)
            return;
        // A grab pauses the release into a settle here; its drop waits for the next release.
        var dropping = _hovering && !_grabbed;
        // Taken before OnSettle, so a Reset there does not swallow the drop.
        var zone = Zone;
        if (dropping)
            _hovering = false;
        // Before the callbacks, so a drop measures and animates the target at rest.
        if (!_grabbed)
            Lower();
        ClearVelocity();
        _parameters.OnSettle?.Invoke(this);
        if (!dropping)
        {
            if (_fade is null)
                RemoveCopy();
            return;
        }
        if (zone is null)
        {
            if (_parameters.DropMiss == DropMiss.ReturnHome && Home() is { } home && (X != home.X || Y != home.Y))
                ReturnTo(home);
            else
                FadeCopy();
            _parameters.OnDropMiss?.Invoke(this);
            return;
        }
        Zone = zone;
        try
        {
            _parameters.OnDrop?.Invoke(this);
        }
        finally
        {
            MoveZone(null);
            RemoveCopy();
        }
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

    private void HandleEntered(object? sender, PointerEventArgs e)
    {
        if (!_grabbed)
            TakeCursor(_hoverCursor);
    }

    private void HandleExited(object? sender, PointerEventArgs e)
    {
        if (!_grabbed)
            RestoreCursor();
    }

    private void HandlePressed(object? sender, PointerPressedEventArgs e)
    {
        if (_grabbed || _pending is not null)
            return;
        if (e.Pointer.Type == PointerType.Mouse && !e.GetCurrentPoint(null).Properties.IsLeftButtonPressed)
            return;
        if (_parameters.Carry is { } carry)
        {
            if (e.Source is not Visual pressed || (carry.Source is { } pick ? pick(pressed) : _target) is not { } source)
                return;
            _pressedSource = source;
            _pressedAt = e.GetPosition(null);
            _pending = e.Pointer;
            if (!GestureArena.Join(e, this, CarryGate(e.Pointer.Type != PointerType.Mouse)))
                _pending = null;
            return;
        }
        if (e.Pointer.Type != PointerType.Mouse && ContestingGate() is { } gate)
        {
            _pending = e.Pointer;
            _contestedAxis = gate.Axis;
            if (!GestureArena.Join(e, this, gate))
                _pending = null;
            return;
        }
        if (GestureArena.HasDraggable(e.Pointer))
            return;
        e.Handled = true;
        e.Pointer.Capture(_trigger);
        // Before OnGrab, which may already let go.
        GestureArena.Grabbed(e.Pointer, _trigger);
        Grab(e.Pointer, e.GetPosition(null));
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

    private bool PlaceCopy(Canvas host, Control source)
    {
        if (TopLevel.GetTopLevel(source) is not { } top || OverlayLayer.GetOverlayLayer(top) is not { } layer)
            return false;
        Source = source;
        Item = source.DataContext;
        _scroller = source.FindAncestorOfType<ScrollViewer>();
        var carry = _parameters.Carry!;
        var toLayer = source.TransformToVisual(layer)!.Value;
        var drawn = new Rect(source.Bounds.Size).TransformToAABB(toLayer);
        Control? content;
        if (carry.ContentTemplate is { } template)
        {
            content = template.Build(Item);
        }
        else
        {
            var image = Presence.Snapshot(source, top.RenderScaling);
            _snapshot = (Bitmap)image.Source!;
            // The image carries the source's own transform.
            toLayer = Matrix.CreateTranslation(source.Bounds.Position) * source.GetVisualParent()!.TransformToVisual(layer)!.Value;
            (image.HorizontalAlignment, image.VerticalAlignment) = (HorizontalAlignment.Left, VerticalAlignment.Top);
            content = image;
        }
        host.Children.Add(new Decorator
        {
            Width = source.Bounds.Width,
            Height = source.Bounds.Height,
            UseLayoutRounding = true,
            DataContext = Item,
            Child = content,
            RenderTransformOrigin = RelativePoint.TopLeft,
            RenderTransform = new MatrixTransform(toLayer * Matrix.CreateTranslation(-drawn.X, -drawn.Y)),
        });
        (host.Width, host.Height) = (drawn.Width, drawn.Height);
        // A margin rather than Canvas.Left and Top, which an axis may be mapped to.
        host.Margin = new Thickness(drawn.X, drawn.Y, 0, 0);
        layer.Children.Add(host);
        // The first zone hit test comes before the next layout pass.
        host.UpdateLayout();
        if (carry.SourceOpacity != 1)
        {
            _dimmed = source.SetValue(Visual.OpacityProperty, carry.SourceOpacity, BindingPriority.Animation);
            source.DataContextChanged += HandleSourceItemChanged;
        }
        return true;
    }

    private void HandleSourceItemChanged(object? sender, EventArgs e)
    {
        if (!Equals(Source!.DataContext, Item))
            Undim();
    }

    private void Undim()
    {
        if (_dimmed is null)
            return;
        Source!.DataContextChanged -= HandleSourceItemChanged;
        _dimmed.Dispose();
        _dimmed = null;
    }

    private void FadeCopy()
    {
        if (_host?.Parent is null)
            return;
        // First, so a lift of the opacity does not play under the fade.
        Lower();
        using var origin = PrestoDiagnostics.Origin("Draggable");
        _fade = Presto.Animate(_host, new AnimationParams
        {
            ["Opacity"] = 0,
            Duration = Recipes.Tokens.Short,
            Ease = Recipes.Tokens.Ease,
            OnComplete = _ => RemoveCopy(),
            IsReducedMotion = true,
        });
    }

    private void RemoveCopy()
    {
        if (_host is null || _grabbed)
            return;
        // Or a return cut short would play on when the next grab attaches the host.
        Halt();
        _fade?.Revert();
        _fade = null;
        if (_host.Parent is not OverlayLayer layer)
            return;
        // First, as Avalonia hands the capture of an element that leaves the tree to its parent.
        ReleasePointer();
        layer.Children.Remove(_host);
        _host.Children.Clear();
        _snapshot?.Dispose();
        _snapshot = null;
        Undim();
    }

    private void LeaveArena()
    {
        if (_pending is not { } pointer)
            return;
        _pending = null;
        GestureArena.Leave(pointer, this);
    }

    private void Grab(IPointer pointer, Point position)
    {
        _pointer = pointer;
        _grabbed = true;
        _released = false;
        LockedAxis = null;
        // Not Stop: a throw grabbed again keeps its zone, and the drop resolves when the new release settles.
        Halt();
        TakeAxes();
        _shared = IsShared();
        _pointerX = _pointerPrevX = _appliedX = _grabX = position.X;
        _pointerY = _pointerPrevY = _appliedY = _grabY = position.Y;
        ClearVelocity();
        if (_host is null)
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
        if (!_grabbed || e.Pointer != _pointer)
            return;
        // A scroller's recognizer tracks even a handled press, and would take the capture after its 5 DIPs.
        e.PreventGestureRecognition();
        var position = e.GetPosition(null);
        var passed = _dragged
            || (!_disabledX && Math.Abs(position.X - _grabX) > _dragThreshold)
            || (!_disabledY && Math.Abs(position.Y - _grabY) > _dragThreshold);
        if (passed)
            DragTo(position);
    }

    private void DragTo(Point position)
    {
        if (_shared || (!_dragged && IsShared()))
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
        _dragged = true;
        _hovering = true;
        _released = false;
        _parameters.OnDrag?.Invoke(this);
    }

    private void HandleReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (ReferenceEquals(e.Pointer, _pointer))
            Release();
    }

    private void HandleCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (ReferenceEquals(e.Pointer, _pointer))
            Release();
    }

    private void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || !_grabbed)
            return;
        e.Handled = true;
        Release(cancel: true);
    }

    private void Release(bool cancel = false)
    {
        if (!_grabbed)
            return;
        var isLeftToOther = !_dragged && (_shared || IsShared());
        // Cleared first: dropping the capture raises PointerCaptureLost, which lands back here.
        _grabbed = false;
        _shared = false;
        _dragged = false;
        _updateTicker.Pause();
        ReleasePointer();
        if (_host is null)
            TakeCursor(_hoverCursor);
        _lift?.Reverse();

        if (isLeftToOther)
        {
            HandleSettle(Animate);
            _parameters.OnRelease?.Invoke(this);
            return;
        }

        if (cancel)
        {
            var missed = _hovering;
            var home = Home();
            // Cleared before the return, which settles at once when the target is already home.
            EndDrop();
            if (home is null)
                FadeCopy();
            ReturnTo(home ?? new Point(X, Y));
            _parameters.OnRelease?.Invoke(this);
            if (missed)
                _parameters.OnDropMiss?.Invoke(this);
            return;
        }

        var toParent = WindowToParent();
        var unapplied = AlongLock(new Point(_pointerX - _appliedX, _pointerY - _appliedY) * toParent);
        var velocity = ComputeVelocity(unapplied.X, unapplied.Y);
        var angle = Angle = PointerAngle(toParent);
        var longest = _parameters.ReleaseInertia is { } inertia
            ? FlingRelease(inertia, velocity * Math.Cos(angle), velocity * Math.Sin(angle))
            : Throw(velocity, angle);

        ScrollInView(longest, _scrollThreshold, _releaseEase);

        var snapped = (LockedAxis != Orientation.Vertical && _snapX != null && _destX != _snappedX)
            || (LockedAxis != Orientation.Horizontal && _snapY != null && _destY != _snappedY);
        _snappedX = _destX;
        _snappedY = _destY;
        if (snapped)
            _parameters.OnSnap?.Invoke(this);

        _updated = true;
        _released = true;
        _parameters.OnRelease?.Invoke(this);
    }

    // The upstream release: projected along the throw, cushioned past the bounds and snapped. Returns the longest axis duration.
    private double Throw(double velocity, double angle)
    {
        var x = X;
        var y = Y;
        var offX = OffX;
        var offY = OffY;
        var thrown = velocity * ReleaseDistance;
        var friction = 1 - _releaseContainerFriction;
        var thrownX = x + Math.Cos(angle) * thrown;
        var thrownY = y + Math.Sin(angle) * thrown;
        var cushionedX = TransformMath.Cushion(thrownX, _boundsLeft, _boundsRight, friction);
        var cushionedY = TransformMath.Cushion(thrownY, _boundsTop, _boundsBottom, friction);
        // The axis a lock turned away from stays where it is, unsnapped.
        var destX = _destX = LockedAxis == Orientation.Vertical ? x : Snapped(cushionedX, _snapX, _boundsLeft, _boundsRight);
        var destY = _destY = LockedAxis == Orientation.Horizontal ? y : Snapped(cushionedY, _snapY, _boundsTop, _boundsBottom);
        var outOfBounds = (!offX && (thrownX < _boundsLeft || thrownX > _boundsRight))
            || (!offY && (thrownY < _boundsTop || thrownY > _boundsBottom));

        double durationX = 0, durationY = 0, longest = 0;
        Ease easeX = _releaseEase, easeY = _releaseEase;
        _overshoot.X = x;
        _overshoot.Y = y;

        if (!offX)
        {
            durationX = ReleaseDuration(_releaseSpringX, x, destX, _boundsLeft, _boundsRight, thrown, velocity, offY);
            if (_hasReleaseSpring)
                easeX = _releaseSpringX.Ease;
            longest = Math.Max(longest, durationX);
        }

        if (!offY)
        {
            durationY = ReleaseDuration(_releaseSpringY, y, destY, _boundsTop, _boundsBottom, thrown, velocity, offX);
            if (_hasReleaseSpring)
                easeY = _releaseSpringY.Ease;
            longest = Math.Max(longest, durationY);
        }

        if (!_hasReleaseSpring && outOfBounds && friction != 0 && (durationX != 0 || durationY != 0))
        {
            // Two additive tweens: out to where the throw would have landed, then back to the clamped destination.
            using var origin = PrestoDiagnostics.Origin("Draggable");
            _overshootOut = Presto.Animate(_overshoot, new AnimationParams
            {
                ["X"] = new TweenParams { To = cushionedX, Duration = durationX * .65 },
                ["Y"] = new TweenParams { To = cushionedY, Duration = durationY * .65 },
                Ease = _releaseEase,
                Composition = Composition.Additive,
            });
            _overshootBack = Presto.Animate(_overshoot, new AnimationParams
            {
                ["X"] = new TweenParams { To = destX, Duration = durationX },
                ["Y"] = new TweenParams { To = destY, Duration = durationY },
                Ease = _releaseEase,
                Composition = Composition.Additive,
            });
            _overshootTicker.Stretch(Math.Max(durationX, durationY)).Restart();
        }
        else
        {
            SetAxes(offX ? null : destX, durationX, easeX, offY ? null : destY, durationY, easeY);
        }
        return longest;
    }

    // Null for a copy that has no way back: its source is gone, shows another item or is out of view, or motion is reduced.
    private Point? Home()
    {
        if (_host is null)
            return new Point(_grabValueX, _grabValueY);
        if (_engine.Defaults.ReducedMotion || _host.Parent is not Visual layer)
            return null;
        var source = Source!;
        if (!source.IsEffectivelyVisible || !Equals(source.DataContext, Item) || Drawn(source, layer) is not { } drawn)
            return null;
        if (_scroller is { } scroller && !(Drawn(source, scroller) is { } seen && new Rect(scroller.Viewport).Intersects(seen)))
            return null;
        return new Point(_grabValueX + drawn.X - _host.Margin.Left, _grabValueY + drawn.Y - _host.Margin.Top);
    }

    private static Rect? Drawn(Visual visual, Visual within) =>
        visual.TransformToVisual(within) is { } transform ? new Rect(visual.Bounds.Size).TransformToAABB(transform) : null;

    private void ReturnTo(Point home)
    {
        _updated = true;
        _released = true;
        _destX = _snappedX = home.X;
        _destY = _snappedY = home.Y;
        SetAxes(
            home.X, ReturnDuration(_releaseSpringX, X, home.X), _hasReleaseSpring ? _releaseSpringX.Ease : _releaseEase,
            home.Y, ReturnDuration(_releaseSpringY, Y, home.Y), _hasReleaseSpring ? _releaseSpringY.Ease : _releaseEase);
    }

    // A zero duration write completes inside Set, so a move on one axis alone would settle before the other axis is written.
    private void SetAxes(double? x, double durationX, EaseValue? easeX, double? y, double durationY, EaseValue? easeY)
    {
        var writesX = !_disabledX && x is not null;
        var writesY = !_disabledY && y is not null;
        var manual = _manual;
        _manual = true;
        if (writesX)
            Animate.Set(_xProp, x!.Value, durationX, easeX);
        if (writesY)
            Animate.Set(_yProp, y!.Value, durationY, easeY);
        _manual = manual;
        if (!manual && (writesX || writesY) && (!writesX || durationX == 0) && (!writesY || durationY == 0))
            HandleSettle(Animate);
    }

    private double ReturnDuration(Spring spring, double from, double to)
    {
        spring.Velocity = 0;
        return from == to ? 0 : SettlingDuration(spring);
    }

    private double SettlingDuration(Spring spring) =>
        _hasReleaseSpring ? spring.SettlingDuration : spring.SettlingDuration - Spring.RestDuration * Globals.TimeScale;

    // Skipped once a later Reparent or a revert has replaced the flight.
    private async void RearmLayoutAfter(LayoutTransition flight)
    {
        await flight.Then();
        if (LayoutTransition.Live(_target) != flight || _displacedLayout is not { } layout)
            return;
        _displacedLayout = null;
        layout.Rearm();
    }

    // A null velocity carries on at the axis's current speed. Returns the longest axis duration.
    private double FlingRelease(Inertia template, double? velocityX, double? velocityY)
    {
        var longest = 0d;
        if (!OffX)
            _destX = Fling(_xProp, velocityX, template, _snapX, _boundsLeft, _boundsRight, ref longest);
        if (!OffY)
            _destY = Fling(_yProp, velocityY, template, _snapY, _boundsTop, _boundsBottom, ref longest);
        return longest;
    }

    // Returns where the axis comes to rest.
    private double Fling(string property, double? velocity, Inertia template, Func<double, double>? snap, double min, double max, ref double longest)
    {
        // A target larger than its container inverts its bounds, which Inertia rejects.
        var settings = template with { ModifyTarget = template.ModifyTarget ?? snap, Min = Math.Min(min, max), Max = Math.Max(min, max) };
        if (velocity is { } v)
            Animate.Fling(property, v, settings);
        else
            Animate.Fling(property, settings);
        var animation = Animate.Animations[Presto.Canonicalize(_dragging, property)];
        longest = Math.Max(longest, animation.Duration);
        var tween = animation._headTween!;
        // The ease's end rather than the to-number: a release on a bound moving outward peaks there and comes back.
        return Utils.Round(tween._fromNumber + (tween._toNumber - tween._fromNumber) * tween._ease(1), 5);
    }

    // Null when no release is in flight; the overshoot clears _released mid-throw, so its ticker is checked first.
    private double? ReleaseRemaining()
    {
        if (!_overshootTicker.Paused)
            return _overshootTicker.Duration - _overshootTicker.CurrentTime;
        if (!_released)
            return null;
        double? remaining = null;
        foreach (var animation in Animate.Animations.Values)
        {
            if (!animation.Paused)
                remaining = Math.Max(remaining ?? 0, animation.Duration - animation.CurrentTime);
        }
        return remaining;
    }

    private void RetargetRelease(double remaining)
    {
        if (_parameters.ReleaseInertia is { } inertia)
        {
            if (Utils.Clamp(_destX, _boundsLeft, _boundsRight) == _destX && Utils.Clamp(_destY, _boundsTop, _boundsBottom) == _destY)
                return;
            FlingRelease(inertia, null, null);
            _snappedX = _destX;
            _snappedY = _destY;
            return;
        }
        var destX = Snapped(_destX, _snapX, _boundsLeft, _boundsRight);
        var destY = Snapped(_destY, _snapY, _boundsTop, _boundsBottom);
        if (destX == _destX && destY == _destY)
            return;
        _overshootTicker.Pause();
        _overshootOut?.Cancel();
        _overshootBack?.Cancel();
        _overshootOut = _overshootBack = null;
        // The overshoot ticker leaves _manual set, which would swallow the settle this write ends in.
        _manual = false;
        _destX = _snappedX = destX;
        _destY = _snappedY = destY;
        SetAxes(destX, remaining, _releaseEase, destY, remaining, _releaseEase);
    }

    private double ReleaseDuration(Spring spring, double from, double to, double min, double max, double thrown, double velocity, bool otherAxisDisabled)
    {
        // On a single axis the spring is launched along the throw instead of at the raw pointer speed.
        var direction = to == max ? from > max ? -1 : 1 : from < min ? -1 : 1;
        var distance = Utils.Round(from - to, 0);
        spring.Velocity = otherAxisDisabled && _hasReleaseSpring
            ? distance != 0 ? thrown * direction / Math.Abs(distance) : 0
            : velocity;
        return from == to ? 0 : SettlingDuration(spring);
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
