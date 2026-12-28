using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto;

public static partial class PrestoAvalonia
{
    /// <summary>
    /// Eases <paramref name="control"/> into its new place over <paramref name="duration"/>
    /// milliseconds whenever layout moves it, on the render thread. From XAML, set
    /// <see cref="Animate.LayoutProperty"/> or <see cref="Animate.ItemLayoutProperty"/>.
    /// </summary>
    /// <remarks>
    /// The move is inverted onto the composition transform, so <see cref="Visual.Bounds"/> is still right in the layout pass
    /// that moved it and only the pixels lag behind. A control outside the visual tree starts when it is attached to one, and
    /// its first laid-out pass records where it is without easing, which is why a control appearing is not a layout move.
    /// A move that starts while <see cref="PrestoDefaults.ReducedMotion"/> is set lands in one frame, as
    /// <see cref="Recipes.Reflow"/>'s reduced form does.
    /// </remarks>
    public static LayoutTransition AnimateLayout(
        Control control,
        double duration,
        EaseValue? ease = null,
        LayoutAnimateMode mode = LayoutAnimateMode.Position)
    {
        EnsureInitialized();
        return new LayoutTransition(control, first: null, firstOnScreen: false, new LayoutMotion(duration, Ease: ease, LandsWhenReduced: true), mode, once: false);
    }

    /// <summary>
    /// <see cref="AnimateLayout(Control, double, EaseValue?, LayoutAnimateMode)"/> with the motion taken from
    /// <paramref name="builder"/>: its duration, delay and ease, and per-axis eases given as <c>.X(ease: …)</c>,
    /// <c>.Y(ease: …)</c> and <c>.Scale(ease: …)</c>. Easing X and Y differently curves the move into an arc. From XAML, set
    /// <see cref="Animate.LayoutProperty"/> or <see cref="Animate.ItemLayoutProperty"/>.
    /// </summary>
    /// <exception cref="NotSupportedException">
    /// The builder gives X, Y or Scale a value, which is layout's to decide, or sets anything else a layout transition cannot honor.
    /// </exception>
    public static LayoutTransition AnimateLayout(Control control, AnimationBuilder builder, LayoutAnimateMode mode = LayoutAnimateMode.Position)
    {
        EnsureInitialized();
        return new LayoutTransition(control, first: null, firstOnScreen: false, LayoutMotion.From(builder), mode, once: false);
    }

    /// <inheritdoc cref="AnimateLayout(Control, AnimationBuilder, LayoutAnimateMode)"/>
    public static LayoutTransition AnimateLayout(Control control, Action<AnimationBuilder> build, LayoutAnimateMode mode = LayoutAnimateMode.Position) =>
        AnimateLayout(control, Presto.Build(build), mode);

    /// <summary>
    /// Eases the real layout size of <paramref name="host"/> over <paramref name="duration"/> milliseconds whenever its content
    /// changes size, clipping the content meanwhile, on the UI thread. From XAML, set <see cref="Animate.ContentSizeProperty"/>.
    /// </summary>
    /// <remarks>
    /// Unlike a <see cref="LayoutAnimateMode.PositionAndSize"/> layout transition nothing is scaled, so corner radius, shadow
    /// and text stay true, but the host is laid out again every frame, which suits a panel rather than hundreds of rows. Its
    /// first laid-out pass records its size without easing, and a resize that starts while
    /// <see cref="PrestoDefaults.ReducedMotion"/> is set lands in one frame.
    /// </remarks>
    public static ContentSizeTransition AnimateContentSize(Control host, double duration, EaseValue? ease = null)
    {
        EnsureInitialized();
        return new ContentSizeTransition(host, new LayoutMotion(duration, Ease: ease, LandsWhenReduced: true), record: true);
    }

    /// <summary>
    /// <see cref="AnimateContentSize(Control, double, EaseValue?)"/> with the duration, delay and ease taken from
    /// <paramref name="builder"/>. From XAML, set <see cref="Animate.ContentSizeProperty"/>.
    /// </summary>
    /// <exception cref="NotSupportedException">The builder animates a property, which is layout's to decide, or sets anything else a layout transition cannot honor.</exception>
    public static ContentSizeTransition AnimateContentSize(Control host, AnimationBuilder builder)
    {
        EnsureInitialized();
        return new ContentSizeTransition(host, ContentSizeTransition.Motion(builder), record: true);
    }

    /// <inheritdoc cref="AnimateContentSize(Control, AnimationBuilder)"/>
    public static ContentSizeTransition AnimateContentSize(Control host, Action<AnimationBuilder> build) =>
        AnimateContentSize(host, Presto.Build(build));

    /// <summary>
    /// Eases <paramref name="target"/> from where <paramref name="source"/> stands right now into the slot layout gives it
    /// next, which is how an item moves between two containers.
    /// </summary>
    /// <remarks>
    /// <paramref name="source"/> is measured where it is drawn on screen — scroll offsets, render-transform translation and
    /// any live transition included — so a dropped drag, a control re-armed mid-move or an item in a scrolled list flies from
    /// where it is seen. The two have to share a window: with <paramref name="source"/> off screen there is nothing to fly
    /// from, and the transition eases <paramref name="target"/>'s next layout move from where it is now, as <c>AnimateLayout</c>
    /// does. By default a one-shot, off again once the move is under way;
    /// passing <paramref name="once"/> false keeps easing later layout changes as
    /// <see cref="AnimateLayout(Control, double, EaseValue?, LayoutAnimateMode)"/> does. Passing the same control twice reparents it.
    /// A move that starts while <see cref="PrestoDefaults.ReducedMotion"/> is set lands in one frame.
    /// </remarks>
    public static LayoutTransition AnimateSharedElement(
        Control source,
        Control target,
        double duration,
        EaseValue? ease = null,
        LayoutAnimateMode mode = LayoutAnimateMode.PositionAndSize,
        bool once = true)
    {
        EnsureInitialized();
        return new LayoutTransition(target, LayoutTransition.MeasureDrawn(source), firstOnScreen: true, new LayoutMotion(duration, Ease: ease, LandsWhenReduced: true), mode, once);
    }

    /// <summary>
    /// <see cref="AnimateSharedElement(Control, Control, double, EaseValue?, LayoutAnimateMode, bool)"/> with the motion
    /// taken from <paramref name="builder"/>, as <see cref="AnimateLayout(Control, AnimationBuilder, LayoutAnimateMode)"/> takes it.
    /// </summary>
    /// <inheritdoc cref="AnimateSharedElement(Control, Control, double, EaseValue?, LayoutAnimateMode, bool)" path="/remarks"/>
    /// <inheritdoc cref="AnimateLayout(Control, AnimationBuilder, LayoutAnimateMode)" path="/exception"/>
    public static LayoutTransition AnimateSharedElement(
        Control source,
        Control target,
        AnimationBuilder builder,
        LayoutAnimateMode mode = LayoutAnimateMode.PositionAndSize,
        bool once = true)
    {
        EnsureInitialized();
        return new LayoutTransition(target, LayoutTransition.MeasureDrawn(source), firstOnScreen: true, LayoutMotion.From(builder), mode, once);
    }

    /// <inheritdoc cref="AnimateSharedElement(Control, Control, AnimationBuilder, LayoutAnimateMode, bool)"/>
    public static LayoutTransition AnimateSharedElement(
        Control source,
        Control target,
        Action<AnimationBuilder> build,
        LayoutAnimateMode mode = LayoutAnimateMode.PositionAndSize,
        bool once = true) =>
        AnimateSharedElement(source, target, Presto.Build(build), mode, once);

    /// <summary>
    /// Records where <paramref name="source"/> is drawn under <paramref name="key"/>, so a keyed
    /// <see cref="AnimateSharedElement(string, Control, double, EaseValue?, LayoutAnimateMode, bool)"/> can fly a control
    /// from there later, after <paramref name="source"/> and its view are gone: the Toolkit's <c>PrepareToAnimate</c>.
    /// </summary>
    /// <remarks>
    /// Only the rectangle is kept, never the control. Preparing a key again replaces it, and an entry that no keyed start
    /// takes within three seconds is discarded, so a navigation that never completed cannot launch a later one from a stale place.
    /// </remarks>
    /// <returns><c>false</c>, and nothing prepared under the key, when <paramref name="source"/> is not on screen.</returns>
    public static bool PrepareSharedElement(string key, Control source) => LayoutTransition.Prepare(key, source);

    /// <summary>
    /// Flies <paramref name="target"/> from where <see cref="PrepareSharedElement"/> recorded <paramref name="key"/> into
    /// the slot layout gives it next, taking the entry: the Toolkit's <c>GetAnimation(key)?.TryStart(target)</c>.
    /// A move that starts while <see cref="PrestoDefaults.ReducedMotion"/> is set lands in one frame.
    /// </summary>
    /// <returns>The transition, or <c>null</c> when nothing live is prepared under the key, or it was prepared in a window other than <paramref name="target"/>'s.</returns>
    public static LayoutTransition? AnimateSharedElement(
        string key,
        Control target,
        double duration,
        EaseValue? ease = null,
        LayoutAnimateMode mode = LayoutAnimateMode.PositionAndSize,
        bool once = true) =>
        AnimateSharedElement(key, target, new LayoutMotion(duration, Ease: ease, LandsWhenReduced: true), mode, once);

    /// <summary>The keyed <see cref="AnimateSharedElement(string, Control, double, EaseValue?, LayoutAnimateMode, bool)"/> with its motion taken from <paramref name="builder"/>.</summary>
    /// <inheritdoc cref="AnimateSharedElement(string, Control, double, EaseValue?, LayoutAnimateMode, bool)" path="/returns"/>
    /// <inheritdoc cref="AnimateLayout(Control, AnimationBuilder, LayoutAnimateMode)" path="/exception"/>
    public static LayoutTransition? AnimateSharedElement(
        string key,
        Control target,
        AnimationBuilder builder,
        LayoutAnimateMode mode = LayoutAnimateMode.PositionAndSize,
        bool once = true) =>
        AnimateSharedElement(key, target, LayoutMotion.From(builder), mode, once);

    /// <inheritdoc cref="AnimateSharedElement(string, Control, AnimationBuilder, LayoutAnimateMode, bool)"/>
    public static LayoutTransition? AnimateSharedElement(
        string key,
        Control target,
        Action<AnimationBuilder> build,
        LayoutAnimateMode mode = LayoutAnimateMode.PositionAndSize,
        bool once = true) =>
        AnimateSharedElement(key, target, Presto.Build(build), mode, once);

    private static LayoutTransition? AnimateSharedElement(string key, Control target, LayoutMotion motion, LayoutAnimateMode mode, bool once)
    {
        EnsureInitialized();
        return LayoutTransition.TakePrepared(key, TopLevel.GetTopLevel(target)) is { } from
            ? new LayoutTransition(target, from, firstOnScreen: true, motion, mode, once)
            : null;
    }

    /// <summary>
    /// Plays <paramref name="exit"/> on a ghost of <paramref name="control"/> drawn where the control is now, so code that
    /// removes the control itself can do so in the same frame: <see cref="Presence.ExitProperty"/> for imperative removal.
    /// The exit starts at once, on the thread <see cref="ThreadProperty"/> asks for on the control, and joins no batch.
    /// </summary>
    /// <returns>The ghost's animation on the thread it got, whose completion or cancellation removes the ghost; <c>null</c> when <paramref name="control"/> is not on screen, as when it or an ancestor is hidden or at opacity 0.</returns>
    public static ThreadedAnimation? AnimateExit(Control control, AnimationBuilder exit)
    {
        EnsureInitialized();
        if (control.GetVisualParent() is not { } parent || TopLevel.GetTopLevel(control) is not { } top || !Presence.IsOnScreen(control))
            return null;
        if (parent.TranslatePoint(control.Bounds.Position, top) is not { } position)
            return null;
        StateLoan? loan = null;
        // The snapshot reads the control's own properties, which states on the compositor never write.
        var stand = Motion.TrackerOf(control) is null ? null : CompositorScratch.Seed(control).HandOver(control, () => loan = new StateLoan(control, null));
        try
        {
            return Presence.Ghost(control, parent, position, exit);
        }
        finally
        {
            stand?.Revert();
            loan?.End();
        }
    }

    /// <inheritdoc cref="AnimateExit(Control, AnimationBuilder)"/>
    public static ThreadedAnimation? AnimateExit(Control control, Action<AnimationBuilder> exit) => AnimateExit(control, Presto.Build(exit));
}
