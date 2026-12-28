using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Metadata;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Gestures;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// A sheet that slides out from an <see cref="Edge"/> of its host over a scrim and rests on its <see cref="Detents"/>: a
/// drag moves it, and a release coasts through <see cref="Inertia"/> to the detent nearest where the fling would carry it.
/// </summary>
/// <remarks>
/// <para>
/// It fills its host, a page's panel or the window's <see cref="OverlayLayer"/>, and draws its content at the edge, as deep
/// as its highest detent, clipped to the host. The first detent is closed and the rest are open. A sheet closed at 0 hides
/// its content, and opening it shows the content with <see cref="Presence.EnterOnShowProperty"/>, so the entrances inside
/// it play; closing slides it out, then hides it. <see cref="Presence.ExitOnHideProperty"/> on the content also plays the exits
/// inside it before it hides, timed against the slide by <see cref="Presence.HideOrderProperty"/>. While it is open, the
/// scrim stops input to the host, and a tap on the scrim, Escape, the platform's back request or a drag closes it unless
/// <see cref="CanDismiss"/> or <see cref="Dismissing"/> refuses.
/// </para>
/// <para>
/// A drag on a <see cref="ScrollViewer"/> inside the sheet scrolls it while it can still scroll that way, unless the drag
/// opens the sheet further; otherwise, such as a pull down on a list at its top, the sheet takes the drag. Past its first
/// and last detents the drag rubber-bands, and a fling past them bounces back.
/// </para>
/// <para>
/// Under <see cref="PrestoDefaults.ReducedMotion"/>, read at each release or change of <see cref="DetentIndex"/>, the
/// sheet lands on its detent at once and the scrim fades to match over <see cref="MotionTokens.Short"/>.
/// </para>
/// <para>
/// The sheet carries one of the pseudo-classes <c>:left</c>, <c>:top</c>, <c>:right</c> or <c>:bottom</c>, matching its
/// <see cref="Edge"/>, so its content's chrome can follow the edge, as in <c>presto|Sheet:bottom Border.grab</c>.
/// </para>
/// <para>
/// With <see cref="Presentation"/> set to <see cref="SheetPresentation.Anchored"/> and a visible <see cref="Anchor"/>, opening
/// the sheet moves its content into <see cref="Flyout"/> at the anchor instead; closing the flyout closes the sheet, and the
/// content returns once the flyout has closed. A style can switch <see cref="Edge"/>, <see cref="Detents"/>,
/// <see cref="EdgeSwipe"/> and <see cref="Presentation"/> across an app's breakpoints, and an open sheet stays open and lands
/// on its new edge or flyout at once.
/// </para>
/// </remarks>
public class Sheet : Control, IGestureMember, IHideExit
{
    private const double Friction = .35;
    private const double BounceStiffness = 500;
    private const double BounceDamping = 38;

    /// <summary>The sheet's content, drawn at its edge; it gives the sheet its look.</summary>
    public static readonly StyledProperty<Control?> ContentProperty =
        AvaloniaProperty.Register<Sheet, Control?>(nameof(Content));

    /// <summary>The extents the sheet rests at, from closed to fully open. Defaults to <c>"0,Auto"</c>: hidden, or as deep as its content.</summary>
    public static readonly StyledProperty<SheetDetents> DetentsProperty =
        AvaloniaProperty.Register<Sheet, SheetDetents>(nameof(Detents), SheetDetents.Parse("0,Auto"));

    /// <summary>The index in <see cref="Detents"/> the sheet rests at or is heading for, clamped to them; setting it glides there.</summary>
    public static readonly StyledProperty<int> DetentIndexProperty =
        AvaloniaProperty.Register<Sheet, int>(nameof(DetentIndex), defaultBindingMode: BindingMode.TwoWay, coerce: CoerceDetentIndex);

    /// <summary>
    /// Whether the sheet rests above its first detent. Setting it true opens a closed sheet to its second detent, and false
    /// closes it to its first; on a sheet with a single detent it stays false.
    /// </summary>
    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<Sheet, bool>(nameof(IsOpen), defaultBindingMode: BindingMode.TwoWay);

    /// <summary>The edge of the host the sheet slides out from. Defaults to <see cref="MonacoLabs.Presto.Edge.Bottom"/>.</summary>
    public static readonly StyledProperty<Edge> EdgeProperty =
        AvaloniaProperty.Register<Sheet, Edge>(nameof(Edge), Edge.Bottom);

    /// <summary>The scrim over the host, at full strength once the sheet reaches its last detent; null shows none and leaves a tap there to the host.</summary>
    public static readonly StyledProperty<IBrush?> ScrimProperty =
        AvaloniaProperty.Register<Sheet, IBrush?>(nameof(Scrim), Dismissal.Scrim);

    /// <summary>The time constant, in ms, of the inertia that settles the sheet on a detent; shorter settles sooner. Defaults to 350.</summary>
    public static readonly StyledProperty<double> TimeConstantProperty =
        AvaloniaProperty.Register<Sheet, double>(nameof(TimeConstant), 350);

    /// <summary>How deep a strip along the edge, in DIPs, takes presses to start a drag while the sheet is closed and hidden. Defaults to 0.</summary>
    public static readonly StyledProperty<double> EdgeSwipeProperty =
        AvaloniaProperty.Register<Sheet, double>(nameof(EdgeSwipe));

    /// <summary>The element the sheet opens at while <see cref="Presentation"/> is <see cref="SheetPresentation.Anchored"/>.</summary>
    public static readonly StyledProperty<Control?> AnchorProperty =
        AvaloniaProperty.Register<Sheet, Control?>(nameof(Anchor));

    /// <summary>The flyout an anchored sheet opens in, carrying its placement and presenter classes; null uses a plain <see cref="Avalonia.Controls.Flyout"/>.</summary>
    public static readonly StyledProperty<Flyout?> FlyoutProperty =
        AvaloniaProperty.Register<Sheet, Flyout?>(nameof(Flyout));

    /// <summary>Whether the sheet opens at its edge or in its flyout at <see cref="Anchor"/>. Defaults to <see cref="SheetPresentation.Edge"/>.</summary>
    public static readonly StyledProperty<SheetPresentation> PresentationProperty =
        AvaloniaProperty.Register<Sheet, SheetPresentation>(nameof(Presentation));

    /// <summary>Whether the user can dismiss the sheet; false refuses without raising <see cref="Dismissing"/>, and drags still move it between its open detents. Defaults to true.</summary>
    public static readonly StyledProperty<bool> CanDismissProperty =
        AvaloniaProperty.Register<Sheet, bool>(nameof(CanDismiss), true);

    /// <summary>Plays on <see cref="Content"/> each time a dismissal is refused, restarting if it still plays, and reverts when it completes; null plays nothing.</summary>
    public static readonly StyledProperty<AnimationBuilder?> RefusalProperty =
        AvaloniaProperty.Register<Sheet, AnimationBuilder?>(nameof(Refusal));

    private readonly Border _scrim = new() { IsHitTestVisible = false, Opacity = 0 };
    private readonly Decorator _panel = new();
    private readonly VisualLayerManager _layers = Dismissal.CreateLayers();
    private readonly Border _edge = new() { Background = Brushes.Transparent, IsVisible = false };
    private readonly VelocityTracker _velocity = new();
    private readonly MotionValue _position = new(Engine.Current, [], 0);
    private Animatable? _animate;
    private double[] _stops = [];
    private IPointer? _pointer;
    private Point _pressedAt;
    private ScrollViewer? _scroller;
    private bool _dragging;
    // The raw drag extent the rubber-banded one came from, so a grab picks up where the friction left off.
    private double _grabbedAt;
    private bool _settling;
    private double _releaseVelocity;
    // The exits of the content, with the glide as the sheet's own, from a close to its end or until they have played back.
    private HideBatch? _batch;
    private Action? _glideEnded;
    private Flyout? _defaultFlyout;
    // The flyout holding the content while the sheet presents anchored, until it has closed.
    private Flyout? _held;
    private Control? _heldAt;
    private bool _hiding;
    // The flyout's next Closing comes from its popup, as the user's dismissals do, and not from Hide().
    private bool _popupCloses;
    // A close of the flyout went ahead, so the Closings a Popover.Close adds are no new dismissals.
    private bool _closing;
    // From DetentIndex reaching 0 until Closed is raised for it, or the sheet opens again.
    private bool _owesClosed;
    // Closed waits for the dispatcher's next turn, as a handler that removes or reopens the sheet would break what runs now.
    private bool _holdsClosed;

    static Sheet()
    {
        AffectsArrange<Sheet>(EdgeProperty, DetentsProperty, EdgeSwipeProperty);
        ClipToBoundsProperty.OverrideDefaultValue<Sheet>(true);
    }

    /// <summary>Creates a closed sheet.</summary>
    public Sheet()
    {
        _scrim.Bind(Border.BackgroundProperty, this.GetObservable(ScrimProperty));
        _scrim.Tapped += (_, e) =>
        {
            e.Handled = true;
            AskToDismiss(DismissReason.Scrim);
        };
        Dismissal.Attach(this, IsOpenProperty, AskToDismiss, () => _held is null);
        var progress = _position.Map(p => _stops.Length > 1 && _stops[^1] > _stops[0] ? Math.Clamp((p - _stops[0]) / (_stops[^1] - _stops[0]), 0, 1) : 0);
        Follow.Bind(_scrim, OpacityProperty, progress, new FollowParams { Duration = 0, AnimateInitial = true, WhenReduced = Presto.Build().Duration(Recipes.Tokens.Short).Ease(Eases.None) });
        _panel.Child = _layers;
        Presence.SetEnterOnShow(_panel, true);
        VisualChildren.Add(_scrim);
        VisualChildren.Add(_panel);
        VisualChildren.Add(_edge);
        LogicalChildren.Add(_panel);
        AddHandler(PointerPressedEvent, HandlePressed, handledEventsToo: true);
        AddHandler(PointerMovedEvent, HandleMoved, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, HandleReleased, handledEventsToo: true);
        PointerCaptureLost += HandleCaptureLost;
        SetEdgeClasses();
    }

    /// <summary>Raised once per close, however it was closed, when the sheet has gone off screen or, with a first detent above 0, come to rest on it.</summary>
    public event EventHandler? Closed;

    /// <summary>Raised when the user asks to dismiss the sheet, before it closes; canceling it keeps the sheet open.</summary>
    public event EventHandler<DismissingEventArgs>? Dismissing;

    /// <inheritdoc cref="ContentProperty"/>
    [Content]
    public Control? Content
    {
        get => GetValue(ContentProperty);
        set => SetValue(ContentProperty, value);
    }

    /// <inheritdoc cref="DetentsProperty"/>
    public SheetDetents Detents
    {
        get => GetValue(DetentsProperty);
        set => SetValue(DetentsProperty, value);
    }

    /// <inheritdoc cref="DetentIndexProperty"/>
    public int DetentIndex
    {
        get => GetValue(DetentIndexProperty);
        set => SetValue(DetentIndexProperty, value);
    }

    /// <inheritdoc cref="IsOpenProperty"/>
    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    /// <inheritdoc cref="EdgeProperty"/>
    public Edge Edge
    {
        get => GetValue(EdgeProperty);
        set => SetValue(EdgeProperty, value);
    }

    /// <inheritdoc cref="ScrimProperty"/>
    public IBrush? Scrim
    {
        get => GetValue(ScrimProperty);
        set => SetValue(ScrimProperty, value);
    }

    /// <inheritdoc cref="TimeConstantProperty"/>
    public double TimeConstant
    {
        get => GetValue(TimeConstantProperty);
        set => SetValue(TimeConstantProperty, value);
    }

    /// <inheritdoc cref="EdgeSwipeProperty"/>
    public double EdgeSwipe
    {
        get => GetValue(EdgeSwipeProperty);
        set => SetValue(EdgeSwipeProperty, value);
    }

    /// <inheritdoc cref="AnchorProperty"/>
    public Control? Anchor
    {
        get => GetValue(AnchorProperty);
        set => SetValue(AnchorProperty, value);
    }

    /// <inheritdoc cref="FlyoutProperty"/>
    public Flyout? Flyout
    {
        get => GetValue(FlyoutProperty);
        set => SetValue(FlyoutProperty, value);
    }

    /// <inheritdoc cref="PresentationProperty"/>
    public SheetPresentation Presentation
    {
        get => GetValue(PresentationProperty);
        set => SetValue(PresentationProperty, value);
    }

    /// <inheritdoc cref="CanDismissProperty"/>
    public bool CanDismiss
    {
        get => GetValue(CanDismissProperty);
        set => SetValue(CanDismissProperty, value);
    }

    /// <inheritdoc cref="RefusalProperty"/>
    public AnimationBuilder? Refusal
    {
        get => GetValue(RefusalProperty);
        set => SetValue(RefusalProperty, value);
    }

    /// <summary>How far the sheet stands out from its edge, in DIPs, as it renders; link content to it with <see cref="MotionValue.Map(Func{double, double})"/> or read its <see cref="MotionValue.Velocity"/>.</summary>
    public MotionValue Position => _position;

    Visual IGestureMember.Element => this;

    IInputElement IGestureMember.CaptureTarget => this;

    private bool Anchored => Presentation == SheetPresentation.Anchored && Anchor is { IsEffectivelyVisible: true } anchor && TopLevel.GetTopLevel(anchor) is not null;

    // Open, and not in the flyout or on its way there: the scrim takes input and automation sees the sheet.
    private bool OpenAtEdge
    {
        get => _scrim.IsHitTestVisible;
        set
        {
            _scrim.IsHitTestVisible = value;
            OverlayPeer.Refresh(this);
        }
    }

    private bool Peeks => _panel.IsVisible && _stops is [> 0, ..];

    private bool Horizontal => Edge is Edge.Left or Edge.Right;

    private string Axis => Horizontal ? "X" : "Y";

    // The translate per unit of extent, which is also the extent per unit of pointer travel along the axis.
    private int Direction => Edge is Edge.Top or Edge.Left ? 1 : -1;

    private double Extent => _animate is null ? 0 : Direction * _animate.Get(Axis);

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DetentIndexProperty)
        {
            _owesClosed = DetentIndex == 0;
            IsOpen = DetentIndex > 0;
            if (_held is not null || (IsOpen && Anchored))
                Present();
            else if (!_settling)
                Settle();
            // Out of the tree there is nothing on screen, and an arrange to land the sheet may never come.
            if (_held is null && !this.IsAttachedToVisualTree())
                RaiseClosed();
        }
        else if (change.Property == IsOpenProperty)
        {
            if (!IsOpen)
                Animate.Refuse(Content, null);
            if (IsOpen != DetentIndex > 0)
                DetentIndex = IsOpen ? 1 : 0;
            // A single detent coerces the index back to 0 without a change, so nothing else closes the sheet.
            if (IsOpen && DetentIndex == 0)
                IsOpen = false;
            OpenAtEdge = IsOpen && _held is null;
        }
        else if (change.Property == DetentsProperty)
        {
            if (_dragging)
                Drop();
            ReleaseBatch();
            // Cleared so the coerced index does not glide and the next arrange lands on it at once.
            _stops = [];
            CoerceValue(DetentIndexProperty);
        }
        else if (change.Property == ContentProperty)
        {
            if (_held is not null)
                _held.Content = Content;
            else
                _layers.Child = Content;
        }
        else if (change.Property == PresentationProperty || change.Property == AnchorProperty)
        {
            Show(_panel.IsVisible);
            if (IsOpen)
                Present();
        }
        else if (change.Property == EdgeProperty)
        {
            if (_dragging)
                Drop();
            SetEdgeClasses();
            _animate?.Revert();
            _animate = null;
            ReleaseBatch();
            _stops = [];
        }
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // Posted: the anchor may attach after the sheet, and a flyout cannot open at a target outside the tree.
        if (IsOpen && _held is null && Presentation == SheetPresentation.Anchored)
            Dispatcher.UIThread.Post(PresentAgain);
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_dragging)
            Drop();
        if (_held is not null)
            ReleaseFlyout().Hide();
        // A hidden panel already rests at 0, and landing it would show the edge strip of a sheet whose anchor leaves with it.
        else if (_stops.Length > 0 && _panel.IsVisible)
            Place();
        RaiseClosed();
    }

    /// <inheritdoc/>
    protected override AutomationPeer OnCreateAutomationPeer() => new OverlayPeer(this, _panel, () => OpenAtEdge || Peeks,
        () => OpenAtEdge && Scrim is not null ? AutomationControlType.Window : AutomationControlType.Pane);

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        _scrim.Measure(availableSize);
        _panel.Measure(availableSize);
        // Measured even while the panel is hidden, for an Auto detent.
        _layers.Measure(availableSize);
        var content = _layers.DesiredSize;
        return new Size(
            double.IsInfinity(availableSize.Width) ? content.Width : availableSize.Width,
            double.IsInfinity(availableSize.Height) ? content.Height : availableSize.Height);
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        var (width, height) = (finalSize.Width, finalSize.Height);
        var length = Horizontal ? width : height;
        var content = Horizontal ? _layers.DesiredSize.Width : _layers.DesiredSize.Height;
        var stops = Detents.Select(d => Math.Clamp(d.IsStar ? d.Value * length : d.IsAuto ? content : d.Value, 0, length)).DefaultIfEmpty(0).ToArray();
        for (var i = 1; i < stops.Length; i++)
            stops[i] = Math.Max(stops[i - 1], stops[i]);
        var deepest = stops[^1];
        var edge = EdgeSwipe;
        _scrim.Arrange(new Rect(finalSize));
        // Arranged just past the edge, so the translate is the extent itself.
        _panel.Arrange(Edge switch
        {
            Edge.Top => new Rect(0, -deepest, width, deepest),
            Edge.Left => new Rect(-deepest, 0, deepest, height),
            Edge.Right => new Rect(width, 0, deepest, height),
            _ => new Rect(0, height, width, deepest),
        });
        _edge.Arrange(Edge switch
        {
            Edge.Top => new Rect(0, 0, width, edge),
            Edge.Left => new Rect(0, 0, edge, height),
            Edge.Right => new Rect(width - edge, 0, edge, height),
            _ => new Rect(0, height - edge, width, edge),
        });
        if (!stops.AsSpan().SequenceEqual(_stops))
        {
            _stops = stops;
            if (!_dragging && _held is null)
            {
                _holdsClosed = true;
                Place();
                PostClosed();
            }
            OverlayPeer.Refresh(this);
        }
        return finalSize;
    }

    private void AskToDismiss(DismissReason reason)
    {
        // A press held while the sheet closes still taps the scrim.
        if (IsOpen && Allows(reason))
            IsOpen = false;
    }

    // Also true once a handler has closed the sheet, whether or not it cancels.
    private bool Allows(DismissReason reason)
    {
        if (Dismissal.Allows(this, CanDismiss, Dismissing, reason) || !IsOpen)
            return true;
        Animate.Refuse(Content, Refusal);
        return false;
    }

    private Animatable Animator()
    {
        if (_animate is not null)
            return _animate;
        var (axis, direction) = (Axis, Direction);
        _animate = _panel.CreateAnimatable(new AvaloniaAnimatableParams
        {
            [axis] = 0,
            OnComplete = animate =>
            {
                // A pause completes the animatable too, such as that of an opening glide the content leaves before.
                if (_dragging || _stops.Length == 0 || !animate.Animations.Values.Single().Completed)
                    return;
                if (_batch is not null)
                {
                    _glideEnded?.Invoke();
                    return;
                }
                if (_stops[Index(DetentIndex)] == 0)
                    Show(false);
                RaiseClosed();
            },
        });
        // The animatable's OnUpdate can run before the property renders in a frame, so the render itself is followed.
        var animate = _animate;
        animate.Animations.Values.Single()._onRender += _ => _position.Assign(direction * animate.Get(axis));
        return animate;
    }

    private void HandlePressed(object? sender, PointerPressedEventArgs e)
    {
        // The panel's layers hold Avalonia's light-dismiss layer too, whose presses land anywhere.
        if (_pointer is not null || !(e.Source is Visual v && (v == Content || Content?.IsVisualAncestorOf(v) == true) || e.Source == _edge))
            return;
        if (e.Pointer.Type == PointerType.Mouse && !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        _pointer = e.Pointer;
        _pressedAt = e.GetPosition(null);
        _scroller = (e.Source as Visual)?.GetSelfAndVisualAncestors().TakeWhile(visual => visual != _panel).OfType<ScrollViewer>().FirstOrDefault();
        var horizontal = Horizontal;
        var joined = GestureArena.Join(e, this, GestureGate.SameAxis(horizontal ? Orientation.Horizontal : Orientation.Vertical) with
        {
            Accepts = travel => TakesFromScroller(horizontal ? travel.X : travel.Y),
        });
        if (!joined)
            _pointer = null;
    }

    private void HandleMoved(object? sender, PointerEventArgs e)
    {
        if (!_dragging || e.Pointer != _pointer)
            return;
        var moved = e.GetPosition(null) - _pressedAt;
        var along = Horizontal ? moved.X : moved.Y;
        e.Handled = true;
        // Gesture recognizers see handled events too, and an inner scroll would steal the capture.
        e.PreventGestureRecognition();
        var extent = TransformMath.Cushion(_grabbedAt + Direction * along, _stops[0], _stops[^1], Friction);
        Animator().Set(Axis, Direction * extent, 0);
        _velocity.Add(extent, Engine.Current.Now);
    }

    private void HandleReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_dragging || e.Pointer != _pointer)
            return;
        e.Handled = true;
        Lift();
    }

    private void HandleCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (_dragging && e.Pointer == _pointer)
            Lift();
    }

    // A scroller that can still scroll the way the pointer moves keeps the drag, unless it opens the sheet further.
    private bool TakesFromScroller(double along)
    {
        if (_stops.Length == 0)
            return false;
        if (_scroller is not { } scroller)
            return true;
        var (offset, end) = Horizontal
            ? (scroller.Offset.X, scroller.Extent.Width - scroller.Viewport.Width)
            : (scroller.Offset.Y, scroller.Extent.Height - scroller.Viewport.Height);
        var scrolls = along > 0 ? offset > 0 : offset < end;
        return !scrolls || (Direction * along > 0 && Extent < _stops[^1]);
    }

    void IGestureMember.Won(Point at, bool held)
    {
        if (_stops.Length == 0)
        {
            _pointer = null;
            return;
        }
        _dragging = true;
        PauseGlide();
        Show(true);
        _batch?.PlayBack();
        _grabbedAt = TransformMath.Cushion(Extent, _stops[0], _stops[^1], 1 / Friction);
        _velocity.Reset();
        _velocity.Add(Extent, Engine.Current.Now);
    }

    void IGestureMember.Lost() => _pointer = null;

    private void Lift()
    {
        Drop();
        var extent = Extent;
        var rest = Math.Clamp(extent < _stops[0] || extent > _stops[^1] ? extent : extent + _velocity.Velocity * TimeConstant, _stops[0], _stops[^1]);
        var nearest = Nearest(rest, 0);
        if (nearest == 0 && IsOpen && !Allows(DismissReason.Drag))
            nearest = Nearest(rest, 1);
        _settling = true;
        DetentIndex = nearest;
        _settling = false;
        Settle(_velocity.Velocity);
    }

    private int Nearest(double extent, int lowest)
    {
        var nearest = lowest;
        for (var i = lowest + 1; i < _stops.Length; i++)
        {
            if (Math.Abs(_stops[i] - extent) < Math.Abs(_stops[nearest] - extent))
                nearest = i;
        }
        return nearest;
    }

    // Cleared first: dropping the capture raises PointerCaptureLost, which would lift again.
    private void Drop()
    {
        var pointer = _pointer;
        _pointer = null;
        _dragging = false;
        if (pointer is not null && ReferenceEquals(pointer.Captured, this))
            pointer.Capture(null);
    }

    private static int CoerceDetentIndex(AvaloniaObject sheet, int index) =>
        Math.Clamp(index, 0, Math.Max(0, ((Sheet)sheet).Detents.Count - 1));

    private int Index(int detent) => Math.Clamp(detent, 0, _stops.Length - 1);

    // Brings the sheet to its detent, with the content's exits when that hides it; a drag's release gives its velocity.
    private void Settle(double? release = null)
    {
        if (_stops.Length == 0 || _dragging)
            return;
        if (Engine.Current.Defaults.ReducedMotion)
        {
            Place();
            return;
        }
        _releaseVelocity = release ?? 0;
        var opening = _stops[Index(DetentIndex)] > 0;
        if (opening)
        {
            Show(true);
            _batch?.PlayBack();
        }
        if (opening || (_batch is null && !ContentLeaves()))
        {
            Glide();
            return;
        }
        PauseGlide();
        // A released fling cannot wait for the content.
        var order = release is null && Content is { } content ? Presence.GetHideOrder(content) : MotionOrder.Together;
        if (_batch is { } batch)
        {
            batch.Order = order;
            batch.PlayForward();
            return;
        }
        _batch = new HideBatch(_panel, order, PrestoAvalonia.GetThread(_panel), this, EndBatch);
        _batch.Start();
    }

    private bool ContentLeaves() =>
        Content is { } content && Presence.GetExitOnHide(content) && Extent > 0 && this.IsAttachedToVisualTree() && HideBatch.HasExits(_panel);

    private void PauseGlide()
    {
        foreach (var animation in Animator().Animations.Values)
            animation.Pause();
    }

    // Coasts to the detent; a fling past the end it heads for is left alone, so it crosses the bound and bounces.
    private void Glide()
    {
        var (target, direction) = (_stops[Index(DetentIndex)], Direction);
        var first = target == _stops[0] ? target : double.NegativeInfinity;
        var last = target == _stops[^1] ? target : double.PositiveInfinity;
        Animator().Fling(Axis, direction * _releaseVelocity, new Inertia()
        {
            TimeConstant = TimeConstant,
            BounceStiffness = BounceStiffness,
            BounceDamping = BounceDamping,
            ModifyTarget = t => direction * t < first || direction * t > last ? t : direction * target,
            Min = Math.Min(direction * first, direction * last),
            Max = Math.Max(direction * first, direction * last),
        });
    }

    void IHideExit.Start(Action ended)
    {
        _glideEnded = ended;
        Glide();
    }

    // Whatever turned the batch back glides or drags the sheet itself.
    void IHideExit.PlayBack()
    {
    }

    void IHideExit.PlayForward() => Glide();

    void IHideExit.Revert(bool hidden)
    {
    }

    private void EndBatch()
    {
        if (_batch is { Back: true })
            ReleaseBatch();
        else
            Place();
    }

    private void ReleaseBatch()
    {
        var batch = _batch;
        _batch = null;
        batch?.Release();
    }

    // Lands on the detent at once, as the host's size or the detents change.
    private void Place()
    {
        var target = _stops[Index(DetentIndex)];
        Show(target > 0);
        ReleaseBatch();
        Animator().Set(Axis, Direction * target, 0);
        RaiseClosed();
    }

    private void RaiseClosed()
    {
        if (!_owesClosed || _holdsClosed)
            return;
        _owesClosed = false;
        Closed?.Invoke(this, EventArgs.Empty);
    }

    private void PostClosed()
    {
        _holdsClosed = false;
        if (_owesClosed)
            Dispatcher.UIThread.Post(RaiseClosed);
    }

    // Moves an open sheet into its flyout, or out of it once the flyout has closed; Avalonia cannot show a flyout mid-close.
    private void Present()
    {
        var anchored = IsOpen && Anchored;
        if (_held is { } held)
        {
            if ((!anchored || !ReferenceEquals(Anchor, _heldAt)) && !_hiding)
            {
                _hiding = true;
                held.Hide();
            }
            return;
        }
        if (!anchored)
            return;
        if (DetentIndex > 1)
        {
            DetentIndex = 1;
            return;
        }
        if (_dragging)
            Drop();
        _animate?.Set(Axis, 0, 0);
        Show(false);
        ReleaseBatch();
        OpenAtEdge = false;
        _layers.Child = null;
        _held = Flyout ?? (_defaultFlyout ??= new Flyout());
        _held.Content = Content;
        _popupCloses = _closing = false;
        // Ahead of the flyout's own handler, which raises the flyout's Closing.
        PopupClosing(_held.Popup) = HandlePopupClosing + PopupClosing(_held.Popup);
        _held.Closing += HandleFlyoutClosing;
        _held.Closed += HandleFlyoutClosed;
        // Avalonia leaves a flyout open at a hidden target, so a hidden anchor falls back to the edge here.
        _heldAt = Anchor!;
        Animate.AddVisibilityHandler(_heldAt, HandleAnchorVisibility);
        _held.ShowAt(_heldAt);
    }

    private Flyout ReleaseFlyout()
    {
        var held = _held!;
        PopupClosing(held.Popup) -= HandlePopupClosing;
        held.Closing -= HandleFlyoutClosing;
        held.Closed -= HandleFlyoutClosed;
        Animate.RemoveVisibilityHandler(_heldAt!, HandleAnchorVisibility);
        _heldAt = null;
        _held = null;
        _hiding = false;
        held.Content = null;
        _layers.Child = Content;
        return held;
    }

    private void HandlePopupClosing(object? sender, CancelEventArgs e) => _popupCloses = true;

    private void HandleFlyoutClosing(object? sender, CancelEventArgs e)
    {
        var (popup, asks) = (_held!.Popup, _popupCloses && !_closing);
        _popupCloses = false;
        if (e.Cancel)
            return;
        // A leaving anchor or a destroyed popup is no dismissal; a leaving anchor still reads as attached, so its parents tell.
        asks = asks && popup.Child!.IsAttachedToVisualTree() && _heldAt.FindAncestorOfType<TopLevel>(includeSelf: true) is not null;
        // Escape clears the popup's IsOpen to close it; light dismiss does not.
        if (asks && !Allows(popup.IsOpen ? DismissReason.Scrim : DismissReason.Escape))
        {
            e.Cancel = true;
            // Left false under the canceled close, the next dismissal would find nothing to close.
            popup.SetCurrentValue(Popup.IsOpenProperty, true);
            return;
        }
        _closing = true;
        Animate.Refuse(Content, null);
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "Closing")]
    private static extern ref EventHandler<CancelEventArgs>? PopupClosing(Popup popup);

    private void HandleFlyoutClosed(object? sender, EventArgs e)
    {
        var hiding = _hiding;
        ReleaseFlyout();
        _holdsClosed = true;
        if (!hiding)
            IsOpen = false;
        PostClosed();
        OpenAtEdge = IsOpen && !Anchored;
        if (!IsOpen)
            return;
        if (Anchored)
        {
            // Avalonia clears Flyout.Target after raising Closed, so reopening waits until Hide finishes.
            Dispatcher.UIThread.Post(PresentAgain);
            return;
        }
        // Cleared so the next arrange lands the panel open at once.
        _stops = [];
        InvalidateMeasure();
    }

    // Presents a sheet that stayed open while its flyout was closed under it, at the anchor again or at the edge without one.
    private void PresentAgain()
    {
        if (!this.IsAttachedToVisualTree() || !IsOpen)
            return;
        if (Anchored)
        {
            Present();
        }
        else
        {
            OpenAtEdge = true;
            _stops = [];
            InvalidateMeasure();
        }
    }

    private void HandleAnchorVisibility(object? sender, EventArgs e) => Present();

    private void SetEdgeClasses()
    {
        PseudoClasses.Set(":left", Edge == Edge.Left);
        PseudoClasses.Set(":top", Edge == Edge.Top);
        PseudoClasses.Set(":right", Edge == Edge.Right);
        PseudoClasses.Set(":bottom", Edge == Edge.Bottom);
    }

    private void Show(bool shown)
    {
        _panel.IsVisible = shown;
        _edge.IsVisible = !shown && !Anchored;
    }
}
