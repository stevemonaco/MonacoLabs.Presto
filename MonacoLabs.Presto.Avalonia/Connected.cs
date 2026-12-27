using System.Runtime.CompilerServices;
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
    /// Marks elements in two views as the same thing: when one arrives while another with the key is present, or one that
    /// left has prepared it, it flies from where that one is drawn.
    /// </summary>
    /// <remarks>
    /// An element is present while it is attached and effectively visible, so a view hidden with <see cref="Visual.IsVisible"/>
    /// leaves as one that is removed does. What a list does to its item containers as it scrolls is neither arriving nor leaving.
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

    /// <summary>Which way a keyed element flies. Changing it on a present element never flies it.</summary>
    public static readonly AttachedProperty<ConnectedRole> RoleProperty =
        AvaloniaProperty.RegisterAttached<Control, ConnectedRole>("Role", typeof(Connected));

    /// <summary>
    /// Makes an element enter alongside the flight of this key without flying itself: when the flight starts, or when the
    /// element is attached or shown while it is in progress. Detaching or hiding the element reverts the entrance.
    /// </summary>
    public static readonly AttachedProperty<string?> AnchorProperty =
        AvaloniaProperty.RegisterAttached<Control, string?>("Anchor", typeof(Connected));

    /// <summary>
    /// Makes everything in a container enter alongside the flight of this key it is attached or shown with, except the elements that are
    /// flying: the outermost descendants holding none of them play <see cref="MotionProperty"/> as one batch, in visual-tree
    /// order. Detaching or hiding the container reverts it.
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
    private static AnimationBuilder s_defaultMotion = Presto.Build().Duration(500).Ease(Eases.OutQuint).WhenReduced(reduced => reduced.Duration(0));
    private static AnimationBuilder s_defaultAnchorMotion =
        Presto.Build().Y(from: 24).Opacity(from: 0).Duration(400).Delay(150).Ease(Eases.OutQuart)
            .WhenReduced(reduced => reduced.Opacity(from: 0).Duration(Recipes.Tokens.Short).Delay(0));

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
        if (Design.IsDesignMode)
            return;
        if (GetKey(control) is not null && GetMotionOut(control) is { } motionOut)
            LayoutMotion.From(motionOut);
        if (GetMotion(control) is not { } motion)
            return;
        if (GetKey(control) is not null)
            LayoutMotion.From(motion);
        if ((GetAnchor(control) ?? GetAnchorAround(control)) is not null && !PrestoAvalonia.CanAnimateOnCompositor(motion, out var unsupported))
            throw new NotSupportedException($"{unsupported} has no counterpart on the compositor, so an anchored entrance cannot carry it.");
    }

    private static void HandleKeyChanged(Control control, AvaloniaPropertyChangedEventArgs e)
    {
        if (Design.IsDesignMode)
            return;
        Validate(control);
        var tracker = control.GetValue(TrackerProperty);
        if (tracker is { IsPresent: true })
            Unregister((string)e.OldValue!, control);
        if (e.NewValue is not string key)
        {
            tracker?.Release();
            control.ClearValue(TrackerProperty);
            return;
        }
        if (tracker is null)
            control.SetValue(TrackerProperty, tracker = new Tracker(control));
        if (tracker.IsPresent)
            Register(key, control);
    }

    private static void HandleAnchorChanged(Control control, AvaloniaPropertyChangedEventArgs e)
    {
        if (Design.IsDesignMode)
            return;
        Validate(control);
        var entrance = control.GetValue(EntranceProperty);
        if (entrance is { IsPresent: true })
            Unregister((string)e.OldValue!, control, anchor: true);
        if (e.NewValue is not string key)
        {
            entrance?.Release();
            control.ClearValue(EntranceProperty);
            return;
        }
        if (entrance is null)
            control.SetValue(EntranceProperty, entrance = new Entrance(control));
        if (entrance.IsPresent)
            Register(key, control, anchor: true);
    }

    private static void HandleAnchorAroundChanged(Control control, AvaloniaPropertyChangedEventArgs e)
    {
        if (Design.IsDesignMode)
            return;
        Validate(control);
        control.GetValue(SurroundProperty)?.Release();
        control.SetValue(SurroundProperty, e.NewValue is null ? null : new Surround(control));
    }

    private static Registration Register(string key, Control control, bool anchor = false)
    {
        if (!s_keys.TryGetValue(key, out var registration))
            s_keys[key] = registration = new();
        (anchor ? registration.Anchors : registration.Elements).Add(new(control));
        return registration;
    }

    private static void Unregister(string key, Control control, bool anchor = false)
    {
        if (!s_keys.TryGetValue(key, out var registration))
            return;
        (anchor ? registration.Anchors : registration.Elements).RemoveAll(element => !element.TryGetTarget(out var other) || other == control);
        if (registration.Elements.Count == 0 && registration.Anchors.Count == 0)
            s_keys.Remove(key);
    }

    private static Control? Other(string key, Control control, TopLevel? root, bool givesPlace = false)
    {
        if (!s_keys.TryGetValue(key, out var registration))
            return null;
        foreach (var element in registration.Elements)
        {
            // An element in a container its list keeps hidden is still registered, but is not drawn.
            if (element.TryGetTarget(out var other) && other != control && other.IsEffectivelyVisible && TopLevel.GetTopLevel(other) == root &&
                !(givesPlace && GetRole(other) == ConnectedRole.Destination))
            {
                return other;
            }
        }
        return null;
    }

    private static LayoutTransition? FlightInWindowOf(Control control, string key) =>
        TopLevel.GetTopLevel(control) is { } root && s_keys.TryGetValue(key, out var registration) &&
        registration.Flights.TryGetValue(root, out var held) && held.TryGetTarget(out var flight) ? flight : null;

    private static void Arrive(string key, Control control)
    {
        var registration = Register(key, control);
        var root = TopLevel.GetTopLevel(control);
        if (GetRole(control) == ConnectedRole.Source)
        {
            // Left in place, an older entry would outlive this element and fly a destination rebuilt after the handoff.
            LayoutTransition.TakePrepared(key, root);
            return;
        }
        var source = Other(key, control, root, givesPlace: true);
        var motion = GetMotion(control) ?? (source is null ? LayoutTransition.PreparedMotion(key) : GetMotionOut(source)) ?? s_defaultMotion;
        using var origin = PrestoDiagnostics.Origin("Connected");
        var flight = source is null
            ? PrestoAvalonia.AnimateSharedElement(key, control, motion)
            : PrestoAvalonia.AnimateSharedElement(source, control, motion);
        if (flight is null || root is null)
            return;
        registration.Flights.AddOrUpdate(root, new(flight));
        foreach (var anchor in registration.Anchors)
        {
            if (anchor.TryGetTarget(out var anchored) && TopLevel.GetTopLevel(anchored) == root)
                anchored.GetValue(EntranceProperty)?.Play();
        }
    }

    private sealed class Registration
    {
        public List<WeakReference<Control>> Elements { get; } = [];

        public List<WeakReference<Control>> Anchors { get; } = [];

        // Weak, so an anchor left under the key does not keep the flight's control alive; a live flight is kept by its control.
        public ConditionalWeakTable<TopLevel, WeakReference<LayoutTransition>> Flights { get; } = new();
    }

    private abstract class Follower
    {
        protected Follower(Control control)
        {
            Control = control;
            IsPresent = IsShown(control);
            control.AttachedToVisualTree += HandleAttached;
            control.DetachedFromVisualTree += HandleDetached;
            Animate.AddVisibilityHandler(control, HandleVisibilityChanged);
        }

        public bool IsPresent { get; private set; }

        protected Control Control { get; }

        public virtual void Release()
        {
            Control.AttachedToVisualTree -= HandleAttached;
            Control.DetachedFromVisualTree -= HandleDetached;
            Animate.RemoveVisibilityHandler(Control, HandleVisibilityChanged);
        }

        protected static bool IsShown(Control control)
        {
            if (!control.IsAttachedToVisualTree())
                return false;
            for (Visual? visual = control; visual is not null; visual = visual.GetVisualParent())
            {
                if (!visual.IsVisible && visual.GetVisualParent() is not Panel { IsItemsHost: true })
                    return false;
            }
            return true;
        }

        protected abstract void Arrive();

        // cutFrom is null when the element was hidden rather than detached.
        protected abstract void Leave(Visual? cutFrom);

        private void HandleAttached(object? sender, VisualTreeAttachmentEventArgs e) => Follow();

        private void HandleDetached(object? sender, VisualTreeAttachmentEventArgs e)
        {
            if (!IsPresent)
                return;
            IsPresent = false;
            Leave(e.AttachmentPoint);
        }

        private void HandleVisibilityChanged(object? sender, EventArgs e)
        {
            // A subtree that has been cut off reports its visibility before its detach, which says where it was cut from.
            if (TopLevel.GetTopLevel(Control) is not null)
                Follow();
        }

        private void Follow()
        {
            if (IsShown(Control) == IsPresent)
                return;
            IsPresent = !IsPresent;
            if (IsPresent)
                Arrive();
            else
                Leave(null);
        }
    }

    private sealed class Tracker : Follower
    {
        // Marks the entries this element prepared, which hold no control.
        private readonly object _token = new();
        private Rect? _slot;
        private object? _item;

        public Tracker(Control control) : base(control) => control.LayoutUpdated += HandleLayoutUpdated;

        public override void Release()
        {
            base.Release();
            Control.LayoutUpdated -= HandleLayoutUpdated;
        }

        protected override void Arrive()
        {
            var key = GetKey(Control)!;
            LayoutTransition.DiscardPrepared(key, _token);
            Connected.Arrive(key, Control);
        }

        // A removed view is already cut from the window here, so the slot recorded on its last layout pass is all there is.
        protected override void Leave(Visual? cutFrom)
        {
            var key = GetKey(Control)!;
            var root = TopLevel.GetTopLevel(cutFrom ?? Control);
            Unregister(key, Control);
            if (_slot is { } slot && GetRole(Control) != ConnectedRole.Destination && Other(key, Control, root) is null && !IsRecycled(cutFrom))
                LayoutTransition.Prepare(key, LayoutTransition.Drawn(Control, slot), GetMotionOut(Control)?.Clone(), _token, root);
            _slot = null;
            _item = null;
        }

        private bool IsRecycled(Visual? cutFrom)
        {
            if (ItemContainers.OwnerOfItem(cutFrom) is not { } list || !IsShown(list))
                return false;
            var container = ItemContainers.ContainerLeftWith(Control, cutFrom)!;
            // A presenter used as the container loses its data context as it is cleared, before it is cut off.
            return list.Items.Contains(container == Control ? _item : container.DataContext);
        }

        private void HandleLayoutUpdated(object? sender, EventArgs e)
        {
            if (!IsPresent)
                return;
            _slot = Control.IsEffectivelyVisible ? LayoutTransition.MeasureOnScreen(Control) : null;
            _item = Control.DataContext;
        }
    }

    private sealed class Entrance(Control control) : Follower(control)
    {
        private CompositorAnimation? _animation;

        public void Play()
        {
            Stop();
            using var origin = PrestoDiagnostics.Origin("Connected");
            _animation = PrestoAvalonia.AnimateOnCompositor(Control, GetMotion(Control) ?? s_defaultAnchorMotion);
        }

        public override void Release()
        {
            base.Release();
            Stop();
        }

        public void Stop()
        {
            _animation?.Revert();
            _animation = null;
        }

        protected override void Arrive()
        {
            var key = GetAnchor(Control)!;
            Register(key, Control, anchor: true);
            if (FlightInWindowOf(Control, key) is { } flight && (flight.InFlight || flight.LandedReduced))
                Play();
        }

        protected override void Leave(Visual? cutFrom)
        {
            Unregister(GetAnchor(Control)!, Control, anchor: true);
            Stop();
        }
    }

    private sealed class Surround(Control container) : Follower(container)
    {
        private readonly List<Visual> _parts = [];
        private CompositorAnimation? _batch;

        public override void Release()
        {
            base.Release();
            Stop();
        }

        private void Stop()
        {
            Control.LayoutUpdated -= HandleLayoutUpdated;
            foreach (var part in _parts)
                part.DetachedFromVisualTree -= HandlePartDetached;
            _parts.Clear();
            _batch?.Revert();
            _batch = null;
        }

        protected override void Arrive() => Control.LayoutUpdated += HandleLayoutUpdated;

        protected override void Leave(Visual? cutFrom) => Stop();

        // By now the pass has built templated content, and nothing has been drawn yet.
        private void HandleLayoutUpdated(object? sender, EventArgs e)
        {
            Control.LayoutUpdated -= HandleLayoutUpdated;
            if (FlightInWindowOf(Control, GetAnchorAround(Control)!)?.Settle() != true)
                return;
            Split(Control, _parts);
            foreach (var part in _parts)
            {
                part.DetachedFromVisualTree += HandlePartDetached;
                if (part is not Control control)
                    continue;
                // A from-only motion ends where the part stands, which an entrance of its own has just moved to its start.
                Presence.RevertArrival(control);
                control.GetValue(EntranceProperty)?.Stop();
            }
            using var origin = PrestoDiagnostics.Origin("Connected");
            _batch = PrestoAvalonia.AnimateOnCompositor(_parts, GetMotion(Control) ?? s_defaultAnchorMotion);
        }

        private void HandlePartDetached(object? sender, VisualTreeAttachmentEventArgs e)
        {
            var part = (Visual)sender!;
            part.DetachedFromVisualTree -= HandlePartDetached;
            _parts.Remove(part);
            _batch?.Drop(part);
        }

        private static bool Split(Visual parent, List<Visual> parts)
        {
            var holdsFlight = false;
            foreach (var child in parent.GetVisualChildren())
            {
                if (!child.IsVisible)
                    continue;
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
