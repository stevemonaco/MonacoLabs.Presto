using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Draggables;
using MonacoLabs.Presto.Gestures;
using MonacoLabs.Presto.Platform;
using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto;

/// <summary>Installs the bridge into the <see cref="Presto"/> statics, and mirrors the factories that need Avalonia.</summary>
public static partial class PrestoAvalonia
{
    internal static bool Initialized;

    /// <summary>
    /// What an animation on <see cref="Presto.Engine"/> does once every visual it animates has left the visual tree, unless
    /// <see cref="AvaloniaAnimationParams.WhenDetached"/> says otherwise. An animation with a target that is not a visual, nor
    /// a brush or transform the bridge made for one, always continues.
    /// </summary>
    public static WhenDetached WhenDetached { get; set; } = WhenDetached.Pause;

    /// <summary>
    /// The thread the <see cref="MonacoLabs.Presto.Animate"/> triggers, <see cref="Presence"/> arrivals and exits, <see cref="AnimateExit(Control, AnimationBuilder)"/>
    /// and <see cref="Motion"/> states of an element and everything under it play on. Defaults to <see cref="AnimationThread.UIThread"/>.
    /// </summary>
    /// <remarks>
    /// <see cref="AnimationThread.PreferCompositor"/> plays what the compositor cannot carry on the UI thread, and a Debug build
    /// of the bridge logs why once per builder; <see cref="AnimationThread.Compositor"/> throws
    /// <see cref="NotSupportedException"/> when it plays. It is read each time one plays, except that an element's <see cref="Motion"/>
    /// states share one thread, picked (or thrown for) when they are set and when the element attaches: the compositor only if it
    /// can carry all of them. A <see cref="TextReveal"/> plays there on a <see cref="MonacoLabs.Presto.Controls.AnimatedText"/>, but split text, the ghosts of
    /// text pieces and <see cref="Popover"/> stay on the UI thread.
    /// </remarks>
    public static readonly AttachedProperty<AnimationThread> ThreadProperty =
        AvaloniaProperty.RegisterAttached<Visual, AnimationThread>("Thread", typeof(PrestoAvalonia), inherits: true);

    /// <summary>Gets the thread the triggers, arrivals, exits and motion states of <paramref name="visual"/> play on.</summary>
    public static AnimationThread GetThread(Visual visual) => visual.GetValue(ThreadProperty);

    /// <summary>Sets the thread the triggers, arrivals, exits and motion states of <paramref name="visual"/> and everything under it play on.</summary>
    public static void SetThread(Visual visual, AnimationThread value) => visual.SetValue(ThreadProperty, value);

    /// <summary>
    /// Points the engine at an <see cref="AvaloniaFrameSource"/>, registers the Avalonia adapter and codecs, starts
    /// setting <see cref="Engine.Hidden"/> while the app cannot be seen, keeps touch scroll inertia running on Android and
    /// applies <see cref="WhenDetached"/>, the first time it is called; later calls do nothing.
    /// </summary>
    public static void EnsureInitialized()
    {
        ActivationHook.TryHook();
        if (Initialized)
            return;
        Initialized = true;
        Presto.Engine.FrameSource = new AvaloniaFrameSource();
        Presto.Adapters.Add(new AvaloniaObjectTargetAdapter());

        Presto.Codecs[typeof(Color)] = new ColorCodec();

        Presto.Codecs[typeof(IBrush)] = new BrushCodec();
        Presto.Codecs[typeof(BoxShadows)] = new BoxShadowsCodec();

        Presto.Codecs[typeof(Geometry)] = new GeometryCodec();

        Presto.Codecs[typeof(Thickness)] = new StructCodec<Thickness>(
            static t => [t.Left, t.Top, t.Right, t.Bottom],
            static n => new Thickness(n[0], n[1], n[2], n[3]));
        Presto.Codecs[typeof(CornerRadius)] = new StructCodec<CornerRadius>(
            static c => [c.TopLeft, c.TopRight, c.BottomRight, c.BottomLeft],
            static n => new CornerRadius(n[0], n[1], n[2], n[3]));
        Presto.Codecs[typeof(Point)] = new StructCodec<Point>(
            static p => [p.X, p.Y],
            static n => new Point(n[0], n[1]));
        Presto.Codecs[typeof(Size)] = new StructCodec<Size>(
            static s => [s.Width, s.Height],
            static n => new Size(n[0], n[1]));
        Presto.Codecs[typeof(Rect)] = new StructCodec<Rect>(
            static r => [r.X, r.Y, r.Width, r.Height],
            static n => new Rect(n[0], n[1], n[2], n[3]));
        Presto.Codecs[typeof(Vector)] = new StructCodec<Vector>(
            static v => [v.X, v.Y],
            static n => new Vector(n[0], n[1]));
        Presto.Codecs[typeof(RelativePoint)] = new RelativePointCodec();
        Presto.Codecs[typeof(GridLength)] = new GridLengthCodec();
        Presto.Codecs[typeof(FontWeight)] = new EnumNumberCodec<FontWeight>(1000);
        Presto.Codecs[typeof(FontStretch)] = new EnumNumberCodec<FontStretch>(9);
        Presto.Codecs[typeof(FontVariationSettings)] = new FontVariationSettingsCodec();
        HiddenSignal.Install();
        if (OperatingSystem.IsAndroid())
            InertiaWake.Install();
        // It records popups as they open, for a Modal created later.
        Popover.Install();
        Presto.Engine.TimerCreated = DetachTracker.Track;
        Presto.Engine.TimerRevived = DetachTracker.Revive;
    }

    /// <summary>
    /// <see cref="Presto.Get(object?, PropertyKey)"/> with the bridge installed first. Every <c>Get</c>, <c>Set</c> and
    /// <c>Remove</c> below exists for that reason alone: until the Avalonia adapter and codecs are registered, the core
    /// resolves an <see cref="AvaloniaObject"/> through its reflection adapter, which knows nothing of <c>"X"</c> or <c>"Opacity"</c>.
    /// </summary>
    public static object? Get(object? targets, PropertyKey property)
    {
        EnsureInitialized();
        return Presto.Get(targets, property);
    }

    /// <inheritdoc cref="Presto.Get(object?, PropertyKey, string)"/>
    public static string? Get(object? targets, PropertyKey property, string unit)
    {
        EnsureInitialized();
        return Presto.Get(targets, property, unit);
    }

    /// <inheritdoc cref="Presto.Get(object?, PropertyKey)"/>
    public static object? Get(object? targets, AvaloniaProperty property)
    {
        EnsureInitialized();
        return Presto.Get(targets, AvaloniaObjectTargetAdapter.Encode(property));
    }

    /// <inheritdoc cref="Presto.Set(object?, AnimationParams)"/>
    public static Animation Set(object? targets, AvaloniaAnimationParams parameters)
    {
        EnsureInitialized();
        return Presto.Set(targets, parameters);
    }

    /// <inheritdoc cref="Presto.Remove"/>
    public static IReadOnlyList<object> Remove(object? targets, Timer? renderable = null, PropertyKey? property = null)
    {
        EnsureInitialized();
        return Presto.Remove(targets, renderable, property);
    }

    /// <inheritdoc cref="Presto.Remove"/>
    public static IReadOnlyList<object> Remove(object? targets, AvaloniaProperty property, Timer? renderable = null)
    {
        EnsureInitialized();
        return Presto.Remove(targets, renderable, AvaloniaObjectTargetAdapter.Encode(property));
    }

    /// <inheritdoc cref="Presto.GetAnimations"/>
    public static IReadOnlyList<Animation> GetAnimations(object target, AvaloniaProperty property)
    {
        EnsureInitialized();
        return Presto.GetAnimations(target, AvaloniaObjectTargetAdapter.Encode(property));
    }

    /// <summary>
    /// Makes <paramref name="target"/> draggable by pointer, moving it through the
    /// transform shorthands "X" and "Y" unless <paramref name="parameters"/> maps the axes elsewhere.
    /// </summary>
    public static Draggable CreateDraggable(Control target, DraggableParams? parameters = null)
    {
        EnsureInitialized();
        return new Draggable(target, parameters ?? new DraggableParams());
    }

    /// <summary>
    /// Makes <paramref name="target"/> pan with one pointer and pan, pinch-zoom and rotate with two, through the transform
    /// shorthands "X", "Y", "Scale" and "Rotate".
    /// </summary>
    /// <exception cref="InvalidOperationException">A live <see cref="Draggable"/> already drives <paramref name="target"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="TransformableParams.MinScale"/> is not positive, or <see cref="TransformableParams.MaxScale"/> is below it.</exception>
    public static Transformable CreateTransformable(Control target, TransformableParams? parameters = null)
    {
        EnsureInitialized();
        return new Transformable(target, parameters ?? new TransformableParams());
    }

    /// <summary><see cref="Presto.CreateScope"/> rooted on a control, so everything created inside reverts when <paramref name="root"/> leaves the visual tree.</summary>
    public static ControlScope CreateScope(Control root, ScopeParams? parameters = null)
    {
        EnsureInitialized();
        return new ControlScope(root, parameters);
    }

    /// <summary>
    /// Runs <paramref name="action"/> once, after the first layout pass following the call that leaves <paramref name="control"/> with a
    /// nonzero size, inside the scope current at the call. The wait ends unrun when the control leaves the visual tree first or the
    /// returned handle, or that scope, is reverted.
    /// </summary>
    public static IRevertible AfterArrange(Control control, Action action)
    {
        EnsureInitialized();
        return new ArrangeWait(control, action);
    }

    /// <summary>
    /// <see cref="Presto.Stagger"/> with <see cref="StaggerParams.AutoGrid"/> measured from where the targets are laid out
    /// instead of read from <c>X</c>/<c>Y</c>/<c>Z</c> properties. A <see cref="StaggerFrom.Point"/> is in the coordinates of
    /// the window, and a <see cref="StaggerFrom.Target"/> can be any visual in it.
    /// </summary>
    public static Stagger Stagger(TweenValue value, StaggerParams? parameters = null)
    {
        EnsureInitialized();
        parameters ??= new StaggerParams();
        var origin = parameters.From.OriginTarget;
        return Presto.Stagger(value, parameters with
        {
            AutoGrid = true,
            Coordinates = target => ReferenceEquals(target, origin) && target is Visual visual && TopLevel.GetTopLevel(visual) is null
                ? throw new ArgumentException($"The stagger origin \"{origin}\" has no position: it is not attached under a top level.")
                : MeasureCenter(target),
        });
    }

    private static double[]? MeasureCenter(object target)
    {
        if (target is not Visual visual)
            return null;
        var root = visual;
        // The visual root is the host around the window, whose drawn decorations can inset the window's own coordinates.
        while (root is not TopLevel && root.GetVisualParent() is { } parent)
            root = parent;
        var center = visual.TranslatePoint(new Point(visual.Bounds.Width / 2, visual.Bounds.Height / 2), root) ?? default;
        return [center.X, center.Y];
    }
}
