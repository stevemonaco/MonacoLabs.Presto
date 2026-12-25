using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Diagnostics;

namespace MonacoLabs.Presto;

/// <summary>
/// Pointer-follow tilt: while the pointer moves over an element it turns in 3D towards the pointer, up to
/// <see cref="StrengthProperty"/> degrees at its edges, and springs flat again when the pointer leaves.
/// </summary>
/// <remarks>
/// The tilt drives the <c>"RotateX"</c>, <c>"RotateY"</c> and <c>"Perspective"</c> shorthands through an <see cref="Animatable"/>
/// that lives while the element is attached; detaching or disabling reverts them. Nothing tilts while
/// <see cref="PrestoDefaults.ReducedMotion"/> is set. A tilt lasts until the pointer has left both the element and its
/// untransformed layout slot, so an edge that turns away from under the pointer does not end it.
/// <see cref="PrestoAvalonia.TiltValue"/> reads how far the element leans.
/// </remarks>
public static class Tilt
{
    /// <summary>Whether the element tilts towards the pointer.</summary>
    public static readonly AttachedProperty<bool> EnabledProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("Enabled", typeof(Tilt));

    /// <summary>The largest angle, in degrees, the element turns on either axis, reached with the pointer at its edge.</summary>
    public static readonly AttachedProperty<double> StrengthProperty =
        AvaloniaProperty.RegisterAttached<Control, double>("Strength", typeof(Tilt), 10);

    /// <summary>
    /// The element the pointer is followed over instead of the tilting one, such as a still wrapper around a card that moves.
    /// It needs a background to be hit where nothing covers it. The angle is measured from the tilting element either way.
    /// </summary>
    public static readonly AttachedProperty<InputElement?> OverProperty =
        AvaloniaProperty.RegisterAttached<Control, InputElement?>("Over", typeof(Tilt));

    private static readonly AttachedProperty<Tracker?> TrackerProperty =
        AvaloniaProperty.RegisterAttached<Control, Tracker?>("Tracker", typeof(Tilt));

    private static readonly AttachedProperty<Action?> LeanedProperty =
        AvaloniaProperty.RegisterAttached<Control, Action?>("Leaned", typeof(Tilt));

    static Tilt()
    {
        EnabledProperty.Changed.AddClassHandler<Control>(HandleEnabledChanged);
        OverProperty.Changed.AddClassHandler<Control>((control, _) => control.GetValue(TrackerProperty)?.Rehost());
        StrengthProperty.Changed.AddClassHandler<Control>((control, _) => control.GetValue(LeanedProperty)?.Invoke());
    }

    /// <summary>Gets whether <paramref name="control"/> tilts towards the pointer.</summary>
    public static bool GetEnabled(Control control) => control.GetValue(EnabledProperty);

    /// <summary>Sets whether <paramref name="control"/> tilts towards the pointer.</summary>
    public static void SetEnabled(Control control, bool value) => control.SetValue(EnabledProperty, value);

    /// <summary>Gets the largest angle <paramref name="control"/> tilts by.</summary>
    public static double GetStrength(Control control) => control.GetValue(StrengthProperty);

    /// <summary>Sets the largest angle <paramref name="control"/> tilts by.</summary>
    public static void SetStrength(Control control, double value) => control.SetValue(StrengthProperty, value);

    /// <summary>Gets the element the pointer is followed over, or null for <paramref name="control"/> itself.</summary>
    public static InputElement? GetOver(Control control) => control.GetValue(OverProperty);

    /// <summary>Sets the element the pointer is followed over, or null for <paramref name="control"/> itself.</summary>
    public static void SetOver(Control control, InputElement? value) => control.SetValue(OverProperty, value);

    /// <summary>How far <paramref name="control"/> leans towards the pointer, in degrees, positive towards the right and the bottom.</summary>
    internal static Vector LeanOf(Control control) => control.GetValue(TrackerProperty)?.Lean ?? default;

    /// <summary><see cref="LeanOf"/> as a share of <see cref="StrengthProperty"/>.</summary>
    internal static Vector RelativeLeanOf(Control control) => GetStrength(control) is var strength && strength != 0 ? LeanOf(control) / strength : default;

    /// <summary>Calls <paramref name="leaned"/> whenever <paramref name="control"/>'s lean or strength changes, until <see cref="Unlisten"/>.</summary>
    internal static void Listen(Control control, Action leaned) => control.SetValue(LeanedProperty, control.GetValue(LeanedProperty) + leaned);

    internal static void Unlisten(Control control, Action leaned) => control.SetValue(LeanedProperty, control.GetValue(LeanedProperty) - leaned);

    internal static MotionValue Track(Control control, Orientation axis, bool relative)
    {
        double Read()
        {
            var lean = relative ? RelativeLeanOf(control) : LeanOf(control);
            return axis == Orientation.Horizontal ? lean.X : lean.Y;
        }
        var value = new MotionValue(Engine.Current, [], Read());
        Action leaned = () => value.Assign(Read());
        Listen(control, leaned);
        return MotionValueSource.Listen(control, value, () => Unlisten(control, leaned));
    }

    private static void HandleEnabledChanged(Control control, AvaloniaPropertyChangedEventArgs e)
    {
        if (Design.IsDesignMode)
            return;
        control.GetValue(TrackerProperty)?.Release();
        if (e.NewValue is true)
            control.SetValue(TrackerProperty, new Tracker(control));
        else
            control.ClearValue(TrackerProperty);
    }

    private sealed class Tracker
    {
        private readonly Control _control;
        private Animatable? _animatable;
        private InputElement _source;
        // Set while tilted: the top level that still sees the pointer once the tilt has turned the source away from it.
        private TopLevel? _surface;
        private IPointer? _pointer;

        public Tracker(Control control)
        {
            _control = control;
            _source = GetOver(control) ?? control;
            control.AttachedToVisualTree += HandleAttached;
            control.DetachedFromVisualTree += HandleDetached;
            Subscribe();
            if (control.IsAttachedToVisualTree())
                HandleAttached(null, null);
        }

        public Vector Lean => _animatable is { } animatable ? new(animatable.Get("RotateY"), -animatable.Get("RotateX")) : default;

        public void Release()
        {
            _control.AttachedToVisualTree -= HandleAttached;
            _control.DetachedFromVisualTree -= HandleDetached;
            Unsubscribe();
            HandleDetached(null, null);
        }

        public void Rehost()
        {
            Unsubscribe();
            Flatten();
            _source = GetOver(_control) ?? _control;
            Subscribe();
        }

        private void Subscribe()
        {
            _source.PointerMoved += HandleMoved;
            _source.PointerExited += HandleExited;
            _source.DetachedFromVisualTree += HandleSourceDetached;
        }

        private void Unsubscribe()
        {
            _source.PointerMoved -= HandleMoved;
            _source.PointerExited -= HandleExited;
            _source.DetachedFromVisualTree -= HandleSourceDetached;
        }

        private void HandleAttached(object? sender, VisualTreeAttachmentEventArgs? e)
        {
            using var origin = PrestoDiagnostics.Origin("Tilt");
            _animatable = _control.CreateAnimatable(new AvaloniaAnimatableParams
            {
                ["RotateX"] = new AnimatableProperty { Ease = Eases.Spring(bounce: .25, duration: 500), PreserveVelocity = true },
                ["RotateY"] = new AnimatableProperty { Ease = Eases.Spring(bounce: .25, duration: 500), PreserveVelocity = true },
                ["Perspective"] = 0,
            });
            _animatable.Set("Perspective", Recipes.FlipPerspective);
            _animatable.Animations["RotateX"]._onRender += HandleRendered;
            _animatable.Animations["RotateY"]._onRender += HandleRendered;
        }

        private void HandleDetached(object? sender, VisualTreeAttachmentEventArgs? e)
        {
            LetGo();
            _animatable?.Revert();
            _animatable = null;
            _control.GetValue(LeanedProperty)?.Invoke();
        }

        private void HandleRendered(Timer timer) => _control.GetValue(LeanedProperty)?.Invoke();

        private void HandleMoved(object? sender, PointerEventArgs e)
        {
            if (_animatable is null || Engine.Current.Defaults.ReducedMotion)
                return;
            if (_surface is null && TopLevel.GetTopLevel(_source) is { } surface)
            {
                _surface = surface;
                surface.AddHandler(InputElement.PointerMovedEvent, HandleSurfaceMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
                surface.AddHandler(InputElement.PointerExitedEvent, HandleSurfaceExited, RoutingStrategies.Direct, handledEventsToo: true);
            }
            _pointer = e.Pointer;
            Follow(e);
        }

        private void HandleSurfaceMoved(object? sender, PointerEventArgs e)
        {
            // Over the source, the source's own event follows the pointer.
            if (e.Pointer != _pointer || _source.IsPointerOver)
                return;
            if (IsInSlot(e))
                Follow(e);
            else
                Flatten();
        }

        private void HandleSurfaceExited(object? sender, PointerEventArgs e)
        {
            if (e.Pointer == _pointer)
                Flatten();
        }

        private void HandleExited(object? sender, PointerEventArgs e)
        {
            if (e.Pointer.Type == PointerType.Touch || !IsInSlot(e))
                Flatten();
        }

        private void HandleSourceDetached(object? sender, VisualTreeAttachmentEventArgs e)
        {
            if (_source != _control)
                Flatten();
        }

        private bool IsInSlot(PointerEventArgs e) =>
            _source.GetVisualParent() is { } parent && _source.Bounds.Contains(e.GetPosition(parent));

        private void Follow(PointerEventArgs e)
        {
            // Measured against the untransformed layout slot, since the element's own tilt would skew a position relative to it.
            if (_animatable is null || Engine.Current.Defaults.ReducedMotion || _control.GetVisualParent() is not { } parent)
                return;
            var bounds = _control.Bounds;
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return;
            var position = e.GetPosition(parent);
            var strength = GetStrength(_control);
            _animatable
                .Set("RotateY", Math.Clamp((position.X - bounds.Center.X) / (bounds.Width / 2), -1, 1) * strength)
                .Set("RotateX", -Math.Clamp((position.Y - bounds.Center.Y) / (bounds.Height / 2), -1, 1) * strength);
        }

        private void Flatten()
        {
            LetGo();
            _animatable?.Set("RotateX", 0).Set("RotateY", 0);
        }

        private void LetGo()
        {
            _pointer = null;
            if (_surface is not { } surface)
                return;
            _surface = null;
            surface.RemoveHandler(InputElement.PointerMovedEvent, HandleSurfaceMoved);
            surface.RemoveHandler(InputElement.PointerExitedEvent, HandleSurfaceExited);
        }
    }
}
