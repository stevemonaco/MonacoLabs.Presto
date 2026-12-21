using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Diagnostics;

namespace MonacoLabs.Presto;

/// <summary>Attached properties that give navigation connected animations from XAML: the Toolkit's <c>Connected.Key</c> and <c>Connected.AnchorElement</c>.</summary>
public static class Connected
{
    /// <summary>
    /// Marks elements in two views as the same thing: when one attaches while another with the key is attached, or one that
    /// left prepared it on detach, it flies from where that one is drawn.
    /// </summary>
    /// <remarks>
    /// A keyed element measures itself on every layout pass, one parent walk each; fine for a page or a list of dozens, but a
    /// virtualizing list of thousands should key only the items it needs.
    /// </remarks>
    public static readonly AttachedProperty<string?> KeyProperty =
        AvaloniaProperty.RegisterAttached<Control, string?>("Key", typeof(Connected));

    /// <summary>
    /// How an element arrives: a keyed one's flight, under the rules of <see cref="PrestoAvalonia.AnimateSharedElement(Control, Control, AnimationBuilder, LayoutAnimateMode, bool)"/>,
    /// or the entrance of an anchored one or of a container's parts, played with <see cref="PrestoAvalonia.AnimateOnCompositor(object?, AnimationBuilder)"/>.
    /// </summary>
    /// <remarks>
    /// A builder the element's role cannot carry throws <see cref="NotSupportedException"/> when it is set, or when the
    /// element is given its <see cref="KeyProperty"/>, <see cref="AnchorProperty"/> or <see cref="AnchorAroundProperty"/>.
    /// </remarks>
    public static readonly AttachedProperty<AnimationBuilder?> MotionProperty =
        AvaloniaProperty.RegisterAttached<Control, AnimationBuilder?>("Motion", typeof(Connected));

    /// <summary>
    /// How the flight out of a keyed element moves when the arriving element sets no <see cref="MotionProperty"/>, under the
    /// same rules: for a one-time handoff whose leaving view knows how it ends.
    /// </summary>
    /// <remarks>It is copied as the element leaves, so changing the builder afterwards does not change the flight.</remarks>
    public static readonly AttachedProperty<AnimationBuilder?> MotionOutProperty =
        AvaloniaProperty.RegisterAttached<Control, AnimationBuilder?>("MotionOut", typeof(Connected));

    /// <summary>Which way a keyed element flies. Changing it on an attached element never flies it.</summary>
    public static readonly AttachedProperty<ConnectedRole> RoleProperty =
        AvaloniaProperty.RegisterAttached<Control, ConnectedRole>("Role", typeof(Connected));

    /// <summary>
    /// Makes an element enter alongside the flight of this key without flying itself: when the flight starts, or when the
    /// element attaches while it is in progress. Detaching reverts the entrance.
    /// </summary>
    public static readonly AttachedProperty<string?> AnchorProperty =
        AvaloniaProperty.RegisterAttached<Control, string?>("Anchor", typeof(Connected));

    /// <summary>
    /// Makes everything in a container enter alongside the flight of this key it arrives with, except the elements that are
    /// flying: the outermost descendants holding none of them play <see cref="MotionProperty"/> as one batch, in visual-tree
    /// order. Detaching reverts it.
    /// </summary>
    public static readonly AttachedProperty<string?> AnchorAroundProperty =
        AvaloniaProperty.RegisterAttached<Control, string?>("AnchorAround", typeof(Connected));

    private static readonly AttachedProperty<Tracker?> TrackerProperty =
        AvaloniaProperty.RegisterAttached<Control, Tracker?>("Tracker", typeof(Connected));

    private static readonly AttachedProperty<Entrance?> EntranceProperty =
        AvaloniaProperty.RegisterAttached<Control, Entrance?>("Entrance", typeof(Connected));

    private static readonly AttachedProperty<Surround?> SurroundProperty =
        AvaloniaProperty.RegisterAttached<Control, Surround?>("Surround", typeof(Connected));

    private static readonly Dictionary<string, Registration> s_keys = new();
    private static AnimationBuilder s_defaultMotion = Presto.Build().Duration(500).Ease(Eases.OutQuint);
    private static AnimationBuilder s_defaultAnchorMotion =
        Presto.Build().Y(from: 24).Opacity(from: 0).Duration(400).Delay(150).Ease(Eases.OutQuart);

    static Connected()
    {
        KeyProperty.Changed.AddClassHandler<Control>(HandleKeyChanged);
        MotionProperty.Changed.AddClassHandler<Control>((control, _) => Validate(control));
        MotionOutProperty.Changed.AddClassHandler<Control>((control, _) => Validate(control));
        AnchorProperty.Changed.AddClassHandler<Control>(HandleAnchorChanged);
        AnchorAroundProperty.Changed.AddClassHandler<Control>(HandleAnchorAroundChanged);
    }

    /// <summary>The flight when the arriving element sets no <see cref="MotionProperty"/> and the leaving one no <see cref="MotionOutProperty"/>; the getter hands out a copy.</summary>
    public static AnimationBuilder DefaultMotion
    {
        get => s_defaultMotion.Clone();
        set => s_defaultMotion = value;
    }

    /// <summary>The entrance for an anchored element, or a container's parts, with no <see cref="MotionProperty"/> of its own; the getter hands out a copy.</summary>
    public static AnimationBuilder DefaultAnchorMotion
    {
        get => s_defaultAnchorMotion.Clone();
        set => s_defaultAnchorMotion = value;
    }

    /// <summary>Gets the key that connects <paramref name="control"/> to its counterpart in another view.</summary>
    public static string? GetKey(Control control) => control.GetValue(KeyProperty);

    /// <summary>Sets the key that connects <paramref name="control"/> to its counterpart in another view.</summary>
    public static void SetKey(Control control, string? value) => control.SetValue(KeyProperty, value);

    /// <summary>Gets how <paramref name="control"/> flies in when it arrives.</summary>
    public static AnimationBuilder? GetMotion(Control control) => control.GetValue(MotionProperty);

    /// <summary>Sets how <paramref name="control"/> flies in when it arrives.</summary>
    public static void SetMotion(Control control, AnimationBuilder? value) => control.SetValue(MotionProperty, value);

    /// <summary>Gets how the flight out of <paramref name="control"/> moves when the arriving element does not say.</summary>
    public static AnimationBuilder? GetMotionOut(Control control) => control.GetValue(MotionOutProperty);

    /// <summary>Sets how the flight out of <paramref name="control"/> moves when the arriving element does not say.</summary>
    public static void SetMotionOut(Control control, AnimationBuilder? value) => control.SetValue(MotionOutProperty, value);

    /// <summary>Gets which way <paramref name="control"/> flies.</summary>
    public static ConnectedRole GetRole(Control control) => control.GetValue(RoleProperty);

    /// <summary>Sets which way <paramref name="control"/> flies.</summary>
    public static void SetRole(Control control, ConnectedRole value) => control.SetValue(RoleProperty, value);

    /// <summary>Gets the key whose flight <paramref name="control"/> enters alongside.</summary>
    public static string? GetAnchor(Control control) => control.GetValue(AnchorProperty);

    /// <summary>Sets the key whose flight <paramref name="control"/> enters alongside.</summary>
    public static void SetAnchor(Control control, string? value) => control.SetValue(AnchorProperty, value);

    /// <summary>Gets the key whose flight everything else in <paramref name="control"/> enters alongside.</summary>
    public static string? GetAnchorAround(Control control) => control.GetValue(AnchorAroundProperty);

    /// <summary>Sets the key whose flight everything else in <paramref name="control"/> enters alongside.</summary>
    public static void SetAnchorAround(Control control, string? value) => control.SetValue(AnchorAroundProperty, value);

    private static void Validate(Control control)
    {
        if (Design.IsDesignMode) return;
        if (GetKey(control) is not null && GetMotionOut(control) is { } motionOut) LayoutMotion.From(motionOut);
        if (GetMotion(control) is not { } motion) return;
        if (GetKey(control) is not null) LayoutMotion.From(motion);
        if ((GetAnchor(control) ?? GetAnchorAround(control)) is not null && !PrestoAvalonia.CanAnimateOnCompositor(motion, out var unsupported))
            throw new NotSupportedException($"{unsupported} has no counterpart on the compositor, so an anchored entrance cannot carry it.");
    }

    private static void HandleKeyChanged(Control control, AvaloniaPropertyChangedEventArgs e)
    {
        if (Design.IsDesignMode) return;
        Validate(control);
        var attached = control.IsAttachedToVisualTree();
        if (attached && e.OldValue is string old) Unregister(old, control);
        var tracker = control.GetValue(TrackerProperty);
        if (e.NewValue is not string key)
        {
            tracker?.Release();
            control.ClearValue(TrackerProperty);
            return;
        }
        if (tracker is null) control.SetValue(TrackerProperty, new Tracker(control));
        if (attached) Register(key, control);
    }

    private static void HandleAnchorChanged(Control control, AvaloniaPropertyChangedEventArgs e)
    {
        if (Design.IsDesignMode) return;
        Validate(control);
        var attached = control.IsAttachedToVisualTree();
        if (attached && e.OldValue is string old) Unregister(old, control, anchor: true);
        var entrance = control.GetValue(EntranceProperty);
        if (e.NewValue is not string key)
        {
            entrance?.Release();
            control.ClearValue(EntranceProperty);
            return;
        }
        if (entrance is null) control.SetValue(EntranceProperty, new Entrance(control));
        if (attached) Register(key, control, anchor: true);
    }

    private static void HandleAnchorAroundChanged(Control control, AvaloniaPropertyChangedEventArgs e)
    {
        if (Design.IsDesignMode) return;
        Validate(control);
        control.GetValue(SurroundProperty)?.Release();
        control.SetValue(SurroundProperty, e.NewValue is null ? null : new Surround(control));
    }

    private static Registration Register(string key, Control control, bool anchor = false)
    {
        if (!s_keys.TryGetValue(key, out var registration)) s_keys[key] = registration = new();
        (anchor ? registration.Anchors : registration.Elements).Add(new(control));
        return registration;
    }

    private static void Unregister(string key, Control control, bool anchor = false)
    {
        if (!s_keys.TryGetValue(key, out var registration)) return;
        (anchor ? registration.Anchors : registration.Elements).RemoveAll(element => !element.TryGetTarget(out var other) || other == control);
        if (registration.Elements.Count == 0 && registration.Anchors.Count == 0) s_keys.Remove(key);
    }

    private static Control? Other(string key, Control control, bool givesPlace = false)
    {
        if (!s_keys.TryGetValue(key, out var registration)) return null;
        foreach (var element in registration.Elements)
        {
            if (element.TryGetTarget(out var other) && other != control && !(givesPlace && GetRole(other) == ConnectedRole.Destination)) return other;
        }
        return null;
    }

    private static void Arrive(string key, Control control)
    {
        var registration = Register(key, control);
        if (GetRole(control) == ConnectedRole.Source)
        {
            // Left in place, an older entry would outlive this element and fly a destination rebuilt after the handoff.
            LayoutTransition.TakePrepared(key);
            return;
        }
        var source = Other(key, control, givesPlace: true);
        var motion = GetMotion(control) ?? (source is null ? LayoutTransition.PreparedMotion(key) : GetMotionOut(source)) ?? s_defaultMotion;
        using var origin = PrestoDiagnostics.Origin("Connected");
        var flight = source is null
            ? PrestoAvalonia.AnimateSharedElement(key, control, motion)
            : PrestoAvalonia.AnimateSharedElement(source, control, motion);
        if (flight is null) return;
        registration.Flight = new(flight);
        foreach (var anchor in registration.Anchors)
        {
            if (anchor.TryGetTarget(out var anchored)) anchored.GetValue(EntranceProperty)?.Play();
        }
    }

    private sealed class Registration
    {
        public List<WeakReference<Control>> Elements { get; } = [];

        public List<WeakReference<Control>> Anchors { get; } = [];

        // Weak, so an anchor left under the key does not keep the flight's control alive; a live flight is kept by its control.
        public WeakReference<LayoutTransition>? Flight { get; set; }
    }

    private sealed class Tracker
    {
        private readonly Control _control;
        private Rect? _slot;

        public Tracker(Control control)
        {
            _control = control;
            control.AttachedToVisualTree += HandleAttached;
            control.DetachedFromVisualTree += HandleDetached;
            control.LayoutUpdated += HandleLayoutUpdated;
        }

        public void Release()
        {
            _control.AttachedToVisualTree -= HandleAttached;
            _control.DetachedFromVisualTree -= HandleDetached;
            _control.LayoutUpdated -= HandleLayoutUpdated;
        }

        private void HandleAttached(object? sender, VisualTreeAttachmentEventArgs e) => Arrive(GetKey(_control)!, _control);

        // The leaving view is already cut from the window here, so the slot recorded on its last layout pass is all there is.
        private void HandleDetached(object? sender, VisualTreeAttachmentEventArgs e)
        {
            var key = GetKey(_control)!;
            Unregister(key, _control);
            if (_slot is { } slot && GetRole(_control) != ConnectedRole.Destination && Other(key, _control) is null)
                LayoutTransition.Prepare(key, LayoutTransition.Drawn(_control, slot), GetMotionOut(_control)?.Clone());
            _slot = null;
        }

        private void HandleLayoutUpdated(object? sender, EventArgs e) => _slot = LayoutTransition.MeasureOnScreen(_control);
    }

    private sealed class Entrance
    {
        private readonly Control _control;
        private CompositorAnimation? _animation;

        public Entrance(Control control)
        {
            _control = control;
            control.AttachedToVisualTree += HandleAttached;
            control.DetachedFromVisualTree += HandleDetached;
        }

        public void Play()
        {
            Stop();
            using var origin = PrestoDiagnostics.Origin("Connected");
            _animation = PrestoAvalonia.AnimateOnCompositor(_control, GetMotion(_control) ?? s_defaultAnchorMotion);
        }

        public void Release()
        {
            _control.AttachedToVisualTree -= HandleAttached;
            _control.DetachedFromVisualTree -= HandleDetached;
            Stop();
        }

        public void Stop()
        {
            _animation?.Revert();
            _animation = null;
        }

        private void HandleAttached(object? sender, VisualTreeAttachmentEventArgs e)
        {
            if (Register(GetAnchor(_control)!, _control, anchor: true).Flight?.TryGetTarget(out var flight) == true && flight.InFlight) Play();
        }

        private void HandleDetached(object? sender, VisualTreeAttachmentEventArgs e)
        {
            Unregister(GetAnchor(_control)!, _control, anchor: true);
            Stop();
        }
    }

    private sealed class Surround
    {
        private readonly Control _container;
        private CompositorAnimation? _batch;

        public Surround(Control container)
        {
            _container = container;
            container.AttachedToVisualTree += HandleAttached;
            container.DetachedFromVisualTree += HandleDetached;
        }

        public void Release()
        {
            _container.AttachedToVisualTree -= HandleAttached;
            _container.DetachedFromVisualTree -= HandleDetached;
            Stop();
        }

        private void Stop()
        {
            _container.LayoutUpdated -= HandleLayoutUpdated;
            _batch?.Revert();
            _batch = null;
        }

        private void HandleAttached(object? sender, VisualTreeAttachmentEventArgs e) => _container.LayoutUpdated += HandleLayoutUpdated;

        private void HandleDetached(object? sender, VisualTreeAttachmentEventArgs e) => Stop();

        // By now the pass has built templated content, and nothing has been drawn yet.
        private void HandleLayoutUpdated(object? sender, EventArgs e)
        {
            _container.LayoutUpdated -= HandleLayoutUpdated;
            LayoutTransition? flight = null;
            s_keys.GetValueOrDefault(GetAnchorAround(_container)!)?.Flight?.TryGetTarget(out flight);
            if (flight?.Settle() != true) return;
            List<Visual> parts = [];
            Split(_container, parts);
            foreach (var part in parts)
            {
                part.DetachedFromVisualTree += HandlePartDetached;
                if (part is not Control control) continue;
                // A from-only motion ends where the part stands, which an entrance of its own has just moved to its start.
                Presence.RevertArrival(control);
                control.GetValue(EntranceProperty)?.Stop();
            }
            using var origin = PrestoDiagnostics.Origin("Connected");
            _batch = PrestoAvalonia.AnimateOnCompositor(parts, GetMotion(_container) ?? s_defaultAnchorMotion);
        }

        private void HandlePartDetached(object? sender, VisualTreeAttachmentEventArgs e)
        {
            var part = (Visual)sender!;
            part.DetachedFromVisualTree -= HandlePartDetached;
            _batch?.Drop(part);
        }

        private static bool Split(Visual parent, List<Visual> parts)
        {
            var holdsFlight = false;
            foreach (var child in parent.GetVisualChildren())
            {
                var start = parts.Count;
                if ((child is Control control && LayoutTransition.Live(control) is { Once: true } flight && flight.Settle()) || Split(child, parts))
                {
                    holdsFlight = true;
                    continue;
                }
                parts.RemoveRange(start, parts.Count - start);
                parts.Add(child);
            }
            return holdsFlight;
        }
    }
}
