using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Logging;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Bindings;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Diagnostics;
using MonacoLabs.Presto.Events;
using MonacoLabs.Presto.Transforms;

namespace MonacoLabs.Presto;

/// <summary>
/// Layered parallax: a host's <see cref="SceneProperty"/> says what moves the camera, and each control below it with a
/// <see cref="DepthProperty"/> is translated by its depth times the sum of the scene's inputs.
/// </summary>
/// <remarks>
/// A layer belongs to the nearest host above it, however deep it sits. Its offset is the base of its <c>"X"</c> and <c>"Y"</c>
/// shorthands, as <see cref="Follow"/> writes them, so an animation plays over it and returns to it. With the pointer away, no
/// shift, no drift and the host centered in its <see cref="ScrollViewer"/>, or while <see cref="PrestoDefaults.ReducedMotion"/> is set, every layer stands at its layout position.
/// A scene scrolled out of view or hidden stops where it is, and is right again in the frame that shows it.
/// <see cref="PrestoAvalonia.ParallaxValue"/> reads the camera.
/// </remarks>
public static class Parallax
{
    /// <summary>What moves the camera for the layers below this control.</summary>
    public static readonly AttachedProperty<ParallaxScene?> SceneProperty =
        AvaloniaProperty.RegisterAttached<Control, ParallaxScene?>("Scene", typeof(Parallax));

    /// <summary>How deep this layer is: 0 is the picture plane and stays put, negative is farther away, positive is nearer.</summary>
    /// <remarks>It cannot share an element with <see cref="Follow.XProperty"/>, <see cref="Follow.YProperty"/> or <see cref="Magnetic.EnabledProperty"/>.</remarks>
    public static readonly AttachedProperty<double> DepthProperty =
        AvaloniaProperty.RegisterAttached<Control, double>("Depth", typeof(Parallax));

    /// <summary>Whether this layer is enlarged about its center just enough that its edges stay outside its layout box wherever the camera moves it.</summary>
    /// <remarks>The factor is the base of its <c>"Scale"</c> shorthand, so it cannot share an element with <see cref="Follow.ScaleProperty"/>, and it assumes a centered <see cref="Visual.RenderTransformOrigin"/>.</remarks>
    public static readonly AttachedProperty<bool> CoverProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("Cover", typeof(Parallax));

    /// <summary>A number or a <see cref="MotionValue"/>, clamped to −1..1, that moves a host's camera horizontally by <see cref="ParallaxScene.Shift"/>.</summary>
    public static readonly AttachedProperty<object?> ShiftXProperty =
        AvaloniaProperty.RegisterAttached<Control, object?>("ShiftX", typeof(Parallax), validate: IsShift);

    /// <summary>A number or a <see cref="MotionValue"/>, clamped to −1..1, that moves a host's camera vertically by <see cref="ParallaxScene.Shift"/>.</summary>
    public static readonly AttachedProperty<object?> ShiftYProperty =
        AvaloniaProperty.RegisterAttached<Control, object?>("ShiftY", typeof(Parallax), validate: IsShift);

    /// <summary>How far, in DIPs at depth 1, <see cref="Recipes.DepthIn"/> still holds the camera of one layer below its scene's.</summary>
    internal static readonly AttachedProperty<double> SettleYProperty =
        AvaloniaProperty.RegisterAttached<Control, double>("SettleY", typeof(Parallax));

    /// <summary>How much, at depth 1 or −1, <see cref="Recipes.DepthIn"/> still enlarges one layer: 0.1 for a tenth.</summary>
    internal static readonly AttachedProperty<double> SettleScaleProperty =
        AvaloniaProperty.RegisterAttached<Control, double>("SettleScale", typeof(Parallax));

    /// <summary>A leaving layer's depth on its exit ghost, which is drawn where its scene had put it and so must not join one.</summary>
    internal static readonly AttachedProperty<double> GhostDepthProperty =
        AvaloniaProperty.RegisterAttached<Control, double>("GhostDepth", typeof(Parallax));

    private static readonly AttachedProperty<Host?> HostProperty =
        AvaloniaProperty.RegisterAttached<Control, Host?>("Host", typeof(Parallax));

    private static readonly AttachedProperty<Layer?> LayerProperty =
        AvaloniaProperty.RegisterAttached<Control, Layer?>("Layer", typeof(Parallax));

    private static readonly AttachedProperty<Action?> MovedProperty =
        AvaloniaProperty.RegisterAttached<Control, Action?>("Moved", typeof(Parallax));

    static Parallax()
    {
        SceneProperty.Changed.AddClassHandler<Control>(HandleSceneChanged);
        DepthProperty.Changed.AddClassHandler<Control>(HandleDepthChanged);
        CoverProperty.Changed.AddClassHandler<Control>((control, _) => control.GetValue(LayerProperty)?.Cover());
        SettleYProperty.Changed.AddClassHandler<Control>((control, _) => control.GetValue(LayerProperty)?.Move());
        SettleScaleProperty.Changed.AddClassHandler<Control>((control, _) => control.GetValue(LayerProperty)?.Cover());
        ShiftXProperty.Changed.AddClassHandler<Control>((control, _) => control.GetValue(HostProperty)?.ListenToShift());
        ShiftYProperty.Changed.AddClassHandler<Control>((control, _) => control.GetValue(HostProperty)?.ListenToShift());
    }

    /// <summary>Gets what moves the camera for the layers below <paramref name="control"/>.</summary>
    public static ParallaxScene? GetScene(Control control) => control.GetValue(SceneProperty);

    /// <summary>Sets what moves the camera for the layers below <paramref name="control"/>.</summary>
    public static void SetScene(Control control, ParallaxScene? value) => control.SetValue(SceneProperty, value);

    /// <summary>Gets how deep <paramref name="control"/> is in its scene.</summary>
    public static double GetDepth(Control control) => control.GetValue(DepthProperty);

    /// <summary>Sets how deep <paramref name="control"/> is in its scene.</summary>
    /// <exception cref="InvalidOperationException"><see cref="Follow.XProperty"/>, <see cref="Follow.YProperty"/> or <see cref="Magnetic.EnabledProperty"/> is set on <paramref name="control"/>.</exception>
    public static void SetDepth(Control control, double value) => control.SetValue(DepthProperty, value);

    /// <summary>Gets whether <paramref name="control"/> is enlarged to keep its edges outside its layout box.</summary>
    public static bool GetCover(Control control) => control.GetValue(CoverProperty);

    /// <summary>Sets whether <paramref name="control"/> is enlarged to keep its edges outside its layout box.</summary>
    public static void SetCover(Control control, bool value) => control.SetValue(CoverProperty, value);

    /// <summary>Gets the value that moves <paramref name="control"/>'s camera horizontally.</summary>
    public static object? GetShiftX(Control control) => control.GetValue(ShiftXProperty);

    /// <summary>Sets the value that moves <paramref name="control"/>'s camera horizontally.</summary>
    /// <exception cref="FormatException"><paramref name="value"/> is a string that is not a number.</exception>
    public static void SetShiftX(Control control, object? value) => control.SetValue(ShiftXProperty, value);

    /// <summary>Gets the value that moves <paramref name="control"/>'s camera vertically.</summary>
    public static object? GetShiftY(Control control) => control.GetValue(ShiftYProperty);

    /// <summary>Sets the value that moves <paramref name="control"/>'s camera vertically.</summary>
    /// <exception cref="FormatException"><paramref name="value"/> is a string that is not a number.</exception>
    public static void SetShiftY(Control control, object? value) => control.SetValue(ShiftYProperty, value);

    internal static void ThrowIfLayer(Visual visual, string property)
    {
        if (visual.GetValue(LayerProperty) != null)
            throw Conflict(property);
    }

    internal static double DepthOf(object target) =>
        target is Control control ? control.GetValue(control.IsSet(GhostDepthProperty) ? GhostDepthProperty : DepthProperty) : 0;

    internal static MotionValue Track(Control control, Orientation axis)
    {
        double Read() => control.GetValue(HostProperty)?.ReadCamera(axis) ?? 0;
        var value = new MotionValue(Engine.Current, [], Read());
        Action moved = () => value.Assign(Read());
        control.SetValue(MovedProperty, control.GetValue(MovedProperty) + moved);
        return MotionValueSource.Listen(control, value, () => control.SetValue(MovedProperty, control.GetValue(MovedProperty) - moved));
    }

    private static InvalidOperationException Conflict(string property) =>
        new($"{property} and Parallax.Depth both place this element. Put one of them on a wrapper around it.");

    private static bool IsShift(object? value) => value is null or MotionValue || double.IsFinite(ToNumber(value));

    private static double ToNumber(object value) => Convert.ToDouble(value, CultureInfo.InvariantCulture);

    private static void HandleSceneChanged(Control control, AvaloniaPropertyChangedEventArgs e)
    {
        if (Design.IsDesignMode)
            return;
        var host = control.GetValue(HostProperty);
        if (e.NewValue is not ParallaxScene scene)
        {
            control.ClearValue(HostProperty);
            host?.Release();
        }
        else if (host != null)
        {
            host.Scene = scene;
        }
        else
        {
            PrestoAvalonia.EnsureInitialized();
            control.SetValue(HostProperty, new Host(control, scene));
            if (control.IsAttachedToVisualTree())
            {
                foreach (var visual in control.GetVisualDescendants())
                    visual.GetValue(LayerProperty)?.Join();
            }
        }
        control.GetValue(MovedProperty)?.Invoke();
    }

    private static void HandleDepthChanged(Control control, AvaloniaPropertyChangedEventArgs e)
    {
        if (Design.IsDesignMode)
            return;
        var layer = control.GetValue(LayerProperty);
        if (e.NewValue is 0d)
        {
            control.ClearValue(LayerProperty);
            layer?.Release();
        }
        else if (layer != null)
        {
            layer.Move();
        }
        else
        {
            if (Magnetic.GetEnabled(control))
                throw Conflict("Magnetic.Enabled");
            if (Follow.GetX(control) != null)
                throw Conflict("Follow.X");
            if (Follow.GetY(control) != null)
                throw Conflict("Follow.Y");
            control.SetValue(LayerProperty, new Layer(control));
        }
    }

    internal sealed class Host
    {
        private const double DriftPeriod = 12000;
        private const double DriftEaseTime = 2000;

        private readonly Control _control;
        private readonly Axis _x;
        private readonly Axis _y;
        private Scope? _pointer;
        private Engine? _engine;
        private Rect _slot;
        private bool _inView = true;
        private bool _runs;
        private Timer? _drift;
        private double _driftTime;
        private double _driftEase;
        private double _phaseX;
        private double _phaseY;

        public Host(Control control, ParallaxScene scene)
        {
            _control = control;
            _x = new Axis(this, TransformShorthand.X);
            _y = new Axis(this, TransformShorthand.Y);
            Scene = scene;
            control.AttachedToVisualTree += HandleAttached;
            control.DetachedFromVisualTree += HandleDetached;
            if (control.IsAttachedToVisualTree())
                HandleAttached(null, null);
        }

        public List<Layer> Layers { get; } = [];

        public ScrollContainer? Container { get; private set; }

        public ParallaxScene Scene
        {
            get;
            set
            {
                field = value;
                TrackPointer();
                CoverLayers();
            }
        }

        public bool Seen => _inView && _control.IsEffectivelyVisible;

        // A removed drift keeps its amount here until it has eased out.
        private double DriftAmount
        {
            get;
            set
            {
                if (value == field)
                    return;
                if (field != 0)
                {
                    _x.Drift *= value / field;
                    _y.Drift *= value / field;
                }
                field = value;
                CoverLayers();
            }
        }

        public void Release()
        {
            _control.AttachedToVisualTree -= HandleAttached;
            _control.DetachedFromVisualTree -= HandleDetached;
            HandleDetached(null, null);
            foreach (var layer in Layers.ToArray())
                layer.Join();
        }

        public void ListenToShift()
        {
            if (_engine == null)
                return;
            _x.Shift = Source(GetShiftX(_control));
            _y.Shift = Source(GetShiftY(_control));
            Update();

            static MotionValue? Source(object? shift) =>
                shift is null ? null : shift as MotionValue ?? Presto.CreateMotionValue(ToNumber(shift));
        }

        public void Move(Layer layer)
        {
            _x.Move(layer);
            _y.Move(layer);
        }

        public void Update()
        {
            _x.Update();
            _y.Update();
        }

        public void NotifyMoved() => _control.GetValue(MovedProperty)?.Invoke();

        /// <summary>How far the inputs together can move a layer at depth 1 along an axis.</summary>
        public double Reach(bool horizontal) =>
            Math.Abs(Scene.Pointer) + Math.Abs(Scene.Shift) + Math.Abs(DriftAmount)
            + (Container?.Scroller is { } scroller && ScrollGeometry.IsHorizontal(scroller) == horizontal ? Math.Abs(Scene.Scroll) : 0);

        public double ReadCamera(Orientation axis)
        {
            var horizontal = axis == Orientation.Horizontal;
            var reach = Reach(horizontal);
            return reach > 0 ? Math.Clamp((horizontal ? _x : _y).Offset / reach, -1, 1) : 0;
        }

        /// <summary>The distance from the viewport's center to the host's over half the sum of their sizes; 0 off the scroller's axis.</summary>
        public double ReadScroll(bool horizontal)
        {
            if (Container?.Scroller is not { } scroller || ScrollGeometry.IsHorizontal(scroller) != horizontal)
                return 0;
            var (center, size, viewport) = horizontal
                ? (_slot.Center.X - scroller.Offset.X, _slot.Width, scroller.Viewport.Width)
                : (_slot.Center.Y - scroller.Offset.Y, _slot.Height, scroller.Viewport.Height);
            var reach = (size + viewport) / 2;
            return reach > 0 ? Math.Clamp((center - viewport / 2) / reach, -1, 1) : 0;
        }

        // The new values are made before the old ones stop, so the shared tracker, and the pointer it holds, outlive them.
        private void TrackPointer()
        {
            if (_engine == null)
                return;
            var old = _pointer;
            _pointer = new Scope();
            _pointer.Execute(_ =>
            {
                _x.Source = Tracked(Orientation.Horizontal);
                _y.Source = Tracked(Orientation.Vertical);
            });
            _runs = false;
            _x.FollowPointer(false);
            _y.FollowPointer(false);
            old?.Revert();
            Refresh();

            MotionValue? Tracked(Orientation axis) => Scene.Pointer == 0 ? null : PointerTracker.Track(_control, over: null, axis, camera: true);
        }

        private void Refresh()
        {
            Run();
            Update();
        }

        // The pointer's springs and the drift run only while they can show, so an unseen scene lets the engine sleep.
        private void Run()
        {
            var reduced = Engine.Current.Defaults.ReducedMotion;
            var runs = Seen && !reduced;
            if (runs != _runs)
            {
                _runs = runs;
                _pointer!.Execute(_ =>
                {
                    _x.FollowPointer(_runs);
                    _y.FollowPointer(_runs);
                });
            }
            if (reduced)
                StopDrift();
            if (Scene.Drift != 0 || _drift == null)
                DriftAmount = Scene.Drift;
            if (!runs)
                _drift?.Pause();
            else if (DriftAmount != 0)
                (_drift ??= CreateDrift()).Resume();
        }

        private Timer CreateDrift()
        {
            var random = Utils.CreateSeededRandom(Scene.Seed);
            _phaseX = random(0, Math.Tau, 6);
            _phaseY = random(0, Math.Tau, 6);
            _driftTime = 0;
            using var origin = PrestoDiagnostics.Origin("Parallax");
            return Presto.CreateTimer(new TimerParams { Autoplay = false, OnUpdate = Wander });
        }

        private void Wander(Timer timer)
        {
            var time = timer.CurrentTime / Globals.TimeScale;
            _driftEase = Math.Clamp(_driftEase + ((Scene.Drift != 0 ? 1 : -1) * (time - _driftTime) / DriftEaseTime), 0, 1);
            _driftTime = time;
            if (Scene.Drift == 0 && _driftEase == 0)
            {
                StopDrift();
                DriftAmount = 0;
            }
            else
            {
                var amount = DriftAmount * Eases.InOutSine(_driftEase);
                _x.Drift = amount * Math.Sin(_phaseX + (Math.Tau * time / DriftPeriod));
                // Periods in the golden ratio never line up, so the path does not repeat.
                _y.Drift = amount * Math.Sin(_phaseY + (Math.Tau * time / (DriftPeriod * 1.618034)));
            }
            Update();
        }

        private void StopDrift()
        {
            _drift?.Cancel();
            _drift = null;
            _driftEase = _x.Drift = _y.Drift = 0;
        }

        private void CoverLayers()
        {
            foreach (var layer in Layers)
                layer.Cover();
        }

        private void HandleAttached(object? sender, VisualTreeAttachmentEventArgs? e)
        {
            if (_engine != null)
                return;
            _engine = ReducedMotionFollowers.Add(Refresh);
            Animate.AddVisibilityHandler(_control, HandleVisibilityChanged);
            if (_control.FindAncestorOfType<ScrollViewer>() is { } scroller)
            {
                Container = ScrollContainer.Register(scroller, this);
                _control.LayoutUpdated += HandleLayoutUpdated;
                MeasureSlot();
            }
            ListenToShift();
            TrackPointer();
        }

        private void HandleDetached(object? sender, VisualTreeAttachmentEventArgs? e)
        {
            if (_engine == null)
                return;
            ReducedMotionFollowers.Remove(_engine, Refresh);
            _engine = null;
            Animate.RemoveVisibilityHandler(_control, HandleVisibilityChanged);
            _control.LayoutUpdated -= HandleLayoutUpdated;
            Container?.Remove(this);
            Container = null;
            _inView = true;
            _x.Shift = _y.Shift = null;
            _x.FollowPointer(false);
            _y.FollowPointer(false);
            _pointer!.Revert();
            _pointer = null;
            StopDrift();
        }

        private void HandleVisibilityChanged(object? sender, EventArgs e) => Refresh();

        // Not the host's Bounds: they change before its ancestors' do, and stay the same when only an ancestor moves.
        private void HandleLayoutUpdated(object? sender, EventArgs e)
        {
            MeasureSlot();
            Refresh();
        }

        private void MeasureSlot()
        {
            _slot = ScrollGeometry.Slot(_control, Container!.Scroller);
            _inView = ScrollGeometry.IsInView(_control);
        }
    }

    private sealed class Axis(Host host, TransformShorthand shorthand)
    {
        private MotionValue? Pointer { get; set => Listen(ref field, value); }

        /// <summary>Where the pointer is, which <see cref="Pointer"/> springs after.</summary>
        public MotionValue? Source { get; set; }

        public MotionValue? Shift { get; set => Listen(ref field, value); }

        /// <summary>The drift's part of <see cref="Offset"/>, in DIPs.</summary>
        public double Drift { get; set; }

        public double Offset { get; private set; }

        public void FollowPointer(bool follow)
        {
            Pointer?.Dispose();
            Pointer = follow ? Source?.Spring(host.Scene.Spring is { } spring ? FollowTiming.ParseSpring(spring) : Springs.Gentle) : null;
        }

        public void Update()
        {
            if (!host.Seen)
                return;
            var scene = host.Scene;
            var offset = Engine.Current.Defaults.ReducedMotion
                ? 0
                : (scene.Pointer * Read(Pointer)) + (scene.Scroll * host.ReadScroll(shorthand == TransformShorthand.X)) + (scene.Shift * Read(Shift)) + Drift;
            if (offset == Offset)
                return;
            Offset = offset;
            for (var i = 0; i < host.Layers.Count; i++)
                Move(host.Layers[i]);
            host.NotifyMoved();
        }

        public void Move(Layer layer)
        {
            layer.WarnIfSpeedHidesScroll();
            RenderTransformComposer.Follow(layer.Control, shorthand, (GetDepth(layer.Control) * Offset) + (shorthand == TransformShorthand.Y ? layer.Settle : 0));
        }

        // Clamped after the spring: a bouncy one overshoots, and a layer's travel is bounded.
        private static double Read(MotionValue? input) => Math.Clamp(input?.Value ?? 0, -1, 1);

        private void Listen(ref MotionValue? input, MotionValue? value)
        {
            if (input != null)
                input.Changed -= HandleChanged;
            input = value;
            if (value != null)
                value.Changed += HandleChanged;
        }

        private void HandleChanged(MotionValue input) => Update();
    }

    internal sealed class Layer
    {
        private Host? _host;
        private bool _scaled;
        private bool _warned;

        public Layer(Control control)
        {
            Control = control;
            control.AttachedToVisualTree += HandleAttached;
            control.SizeChanged += HandleSizeChanged;
            if (control.IsAttachedToVisualTree())
                HandleAttached(null, null);
        }

        public Control Control { get; }

        /// <summary>How far down <see cref="SettleYProperty"/> holds this layer.</summary>
        public double Settle => GetDepth(Control) * Control.GetValue(SettleYProperty);

        public void Release()
        {
            Control.AttachedToVisualTree -= HandleAttached;
            Control.DetachedFromVisualTree -= HandleDetached;
            Control.SizeChanged -= HandleSizeChanged;
            Leave();
        }

        public void Join()
        {
            Leave();
            for (var parent = Control.GetVisualParent(); parent != null && _host == null; parent = parent.GetVisualParent())
                _host = parent.GetValue(HostProperty);
            _host?.Layers.Add(this);
            Move();
        }

        public void Move()
        {
            if (_host != null)
                _host.Move(this);
            else if (Settle != 0)
                RenderTransformComposer.Follow(Control, TransformShorthand.Y, Settle);
            else
                RenderTransformComposer.Unfollow(Control, TransformShorthand.Y);
            Cover();
        }

        public void Cover()
        {
            var depth = Math.Abs(GetDepth(Control));
            var scale = 1 + (depth * Control.GetValue(SettleScaleProperty));
            if (_host != null && GetCover(Control))
            {
                var size = Control.Bounds.Size;
                scale *= Math.Max(Factor(_host.Reach(true), size.Width), Factor(_host.Reach(false) + Math.Abs(Control.GetValue(SettleYProperty)), size.Height));
            }
            if (scale != 1)
                RenderTransformComposer.Follow(Control, TransformShorthand.Scale, scale);
            else if (_scaled)
                RenderTransformComposer.Unfollow(Control, TransformShorthand.Scale);
            _scaled = scale != 1;

            double Factor(double reach, double size) => size > 0 ? 1 + (2 * depth * reach / size) : 1;
        }

        [Conditional("DEBUG")]
        public void WarnIfSpeedHidesScroll()
        {
            if (_warned || _host is not { Container: not null, Scene.Scroll: not 0 } || Scroll.GetSpeed(Control) == 1)
                return;
            _warned = true;
            Logger.TryGet(LogEventLevel.Warning, LogArea.Animations)?.Log(
                Control,
                "Scroll.Speed and Parallax.Depth are both set on this {Type}; along the scroller's axis only Scroll.Speed moves it, hiding its scene's movement. Clear one of them.",
                Control.GetType().Name);
        }

        private void Leave()
        {
            _host?.Layers.Remove(this);
            _host = null;
            RenderTransformComposer.Unfollow(Control, TransformShorthand.X);
            Move();
        }

        private void HandleAttached(object? sender, VisualTreeAttachmentEventArgs? e)
        {
            // Last in line on each attach, so a Presence exit snapshots the layer where its scene put it.
            Control.DetachedFromVisualTree += HandleDetached;
            Join();
        }

        private void HandleDetached(object? sender, VisualTreeAttachmentEventArgs e)
        {
            Control.DetachedFromVisualTree -= HandleDetached;
            Leave();
        }

        private void HandleSizeChanged(object? sender, SizeChangedEventArgs e) => Cover();
    }
}
