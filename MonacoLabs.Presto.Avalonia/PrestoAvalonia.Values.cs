using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using MonacoLabs.Presto.Events;

namespace MonacoLabs.Presto;

public static partial class PrestoAvalonia
{
    /// <summary>
    /// A <see cref="MotionValue"/> holding <paramref name="scroller"/>'s offset along <paramref name="axis"/>, rounded to whole
    /// pixels, or with <paramref name="progress"/> set, how far through its scrollable extent it is, 0 to 1.
    /// </summary>
    /// <remarks>
    /// Each call makes its own value, fed from the <see cref="ScrollContainer"/> the scroller's observers share and refreshed
    /// when its extent or viewport changes. It stops at its last value once the scroller leaves the visual tree or the ambient
    /// scope reverts, and reattaching does not revive it, so make another.
    /// </remarks>
    public static MotionValue ScrollValue(ScrollViewer scroller, Orientation axis = Orientation.Vertical, bool progress = false) =>
        ScrollMeasureValue(scroller, axis, progress ? ScrollContainer.ScrollMeasure.Progress : ScrollContainer.ScrollMeasure.Offset);

    /// <summary>
    /// A <see cref="MotionValue"/> holding how far <paramref name="scroller"/> can still scroll towards the end of
    /// <paramref name="axis"/> (extent − viewport − offset, never below 0), rounded to whole pixels.
    /// </summary>
    /// <remarks>Refreshed when the offset, extent or viewport changes; it stops and is not revived as <see cref="ScrollValue"/> describes.</remarks>
    public static MotionValue ScrollRemainingValue(ScrollViewer scroller, Orientation axis = Orientation.Vertical) =>
        ScrollMeasureValue(scroller, axis, ScrollContainer.ScrollMeasure.Remaining);

    private static MotionValue ScrollMeasureValue(ScrollViewer scroller, Orientation axis, ScrollContainer.ScrollMeasure measure)
    {
        EnsureInitialized();
        var value = ScrollContainer.AddValue(scroller, axis, measure);
        return MotionValueSource.Listen(scroller, value, () =>
        {
            if (ScrollContainer.Containers.TryGetValue(scroller, out var container))
                container.RemoveValue(value);
        });
    }

    /// <summary>
    /// A <see cref="MotionValue"/> holding the pointer's position over <paramref name="control"/> along <paramref name="axis"/>,
    /// in DIPs from its top left, or with <paramref name="relativeToBounds"/> set, as a fraction of its size.
    /// </summary>
    /// <remarks>Updated as the pointer enters and moves; it stops and is not revived as <see cref="ScrollValue"/> describes.</remarks>
    public static MotionValue PointerValue(Control control, Orientation axis, bool relativeToBounds = false)
    {
        EnsureInitialized();
        var value = new MotionValue(Engine.Current, [], 0);
        EventHandler<PointerEventArgs> handle = (_, e) =>
        {
            var point = e.GetPosition(control);
            var (position, size) = axis == Orientation.Horizontal ? (point.X, control.Bounds.Width) : (point.Y, control.Bounds.Height);
            value.Assign(!relativeToBounds ? position : size > 0 ? position / size : 0);
        };
        control.PointerEntered += handle;
        control.PointerMoved += handle;
        return MotionValueSource.Listen(control, value, () =>
        {
            control.PointerEntered -= handle;
            control.PointerMoved -= handle;
        });
    }

    /// <summary>
    /// A <see cref="MotionValue"/> holding how near the pointer is to <paramref name="control"/>: 1 on or inside its edge (or at
    /// its center, with <paramref name="fromCenter"/> set), falling linearly to 0 at <paramref name="radius"/> DIPs away.
    /// </summary>
    /// <remarks>
    /// Tracked over <paramref name="over"/>, or the control's <see cref="TopLevel"/> (resolved when it first attaches), against
    /// its layout slot rather than its render transform; 0 while the pointer is absent. It stops and is not revived as
    /// <see cref="ScrollValue"/> describes, and also when the surface leaves the visual tree; with <paramref name="over"/> given,
    /// the surface leaving replaces the control leaving, so a re-hosted control (a split text piece) keeps its value.
    /// </remarks>
    public static MotionValue PointerProximityValue(Control control, double radius, InputElement? over = null, bool fromCenter = false)
    {
        if (!(radius > 0))
            throw new ArgumentOutOfRangeException(nameof(radius), radius, "The radius must be positive.");
        EnsureInitialized();
        return PointerTracker.Track(control, over, axis: null, radius, fromCenter);
    }

    /// <summary>
    /// A <see cref="MotionValue"/> holding the pointer's position minus <paramref name="control"/>'s center along
    /// <paramref name="axis"/>, in DIPs.
    /// </summary>
    /// <remarks>Tracked and stopped as <see cref="PointerProximityValue"/> describes; 0 while the pointer is absent.</remarks>
    public static MotionValue PointerOffsetValue(Control control, Orientation axis, InputElement? over = null)
    {
        EnsureInitialized();
        return PointerTracker.Track(control, over, axis);
    }

    /// <summary>
    /// A <see cref="MotionValue"/> holding how far <see cref="Tilt"/> leans <paramref name="control"/> towards the pointer along
    /// <paramref name="axis"/> as it is drawn, springs included: in degrees, or with <paramref name="relative"/> set, as a share
    /// of <see cref="Tilt.StrengthProperty"/>.
    /// </summary>
    /// <remarks>
    /// Positive towards the right and the bottom, as <see cref="PointerOffsetValue"/> is, and 0 while the control is flat or
    /// does not tilt. It stops and is not revived as <see cref="ScrollValue"/> describes.
    /// </remarks>
    public static MotionValue TiltValue(Control control, Orientation axis, bool relative = false)
    {
        EnsureInitialized();
        return Tilt.Track(control, axis, relative);
    }

    /// <summary>
    /// A <see cref="MotionValue"/> holding where the camera of <paramref name="host"/>'s <see cref="Parallax.SceneProperty"/> is
    /// along <paramref name="axis"/>, from −1 to 1: how far near layers have moved, over the furthest the scene's amounts can move them.
    /// </summary>
    /// <remarks>
    /// Positive towards the right and the bottom, and 0 while the host has no scene, its amounts are 0 or
    /// <see cref="PrestoDefaults.ReducedMotion"/> is set. <see cref="ParallaxScene.Scroll"/> counts only on the axis the scroller
    /// scrolls. It stops and is not revived as <see cref="ScrollValue"/> describes.
    /// </remarks>
    public static MotionValue ParallaxValue(Control host, Orientation axis)
    {
        EnsureInitialized();
        return Parallax.Track(host, axis);
    }

    /// <summary>A <see cref="MotionValue"/> holding <paramref name="target"/>'s <paramref name="property"/>, which must convert to <c>double</c>.</summary>
    /// <remarks>
    /// Updated whenever the property changes; it stops and is not revived as <see cref="ScrollValue"/> describes, a target
    /// that is not a <see cref="Visual"/> only when the scope reverts.
    /// </remarks>
    public static MotionValue ValueOf(AvaloniaObject target, AvaloniaProperty property)
    {
        EnsureInitialized();
        var value = new MotionValue(Engine.Current, [], Convert.ToDouble(target.GetValue(property), CultureInfo.InvariantCulture));
        EventHandler<AvaloniaPropertyChangedEventArgs> handle = (_, e) =>
        {
            if (e.Property == property)
                value.Assign(Convert.ToDouble(target.GetValue(property), CultureInfo.InvariantCulture));
        };
        target.PropertyChanged += handle;
        return MotionValueSource.Listen(target, value, () => target.PropertyChanged -= handle);
    }
}
