using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Prebuilt;

namespace MonacoLabs.Presto;

/// <summary>
/// Loading skeletons: while a container's <see cref="IsActiveProperty"/> is true, one band of light sweeps all the
/// <see cref="IsBoneProperty"/> controls below it together, on the render thread, so it goes on while the UI thread is busy.
/// </summary>
/// <remarks>
/// A bone belongs to the nearest active container above it and shows its part of a <see cref="Loading.Sheen"/> crossing that container.
/// Bones that arrive later join in phase, and turning the container off or detaching it gives every bone its own brush back.
/// While <see cref="PrestoDefaults.ReducedMotion"/> is set, the bones pulse in opacity instead.
/// </remarks>
public static class Skeleton
{
    /// <summary>Whether the bones below this control sweep.</summary>
    public static readonly AttachedProperty<bool> IsActiveProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("IsActive", typeof(Skeleton));

    /// <summary>Whether this control is a bone, which needs a solid <c>Background</c> (a shape's <c>Fill</c>); another fill sweeps from gray and logs a warning.</summary>
    public static readonly AttachedProperty<bool> IsBoneProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("IsBone", typeof(Skeleton));

    /// <summary>The color of the band crossing this container; null, the default, raises each bone's own color in lightness.</summary>
    public static readonly AttachedProperty<Color?> HighlightProperty =
        AvaloniaProperty.RegisterAttached<Control, Color?>("Highlight", typeof(Skeleton));

    private static readonly AttachedProperty<SkeletonSpan?> SpanProperty =
        AvaloniaProperty.RegisterAttached<Control, SkeletonSpan?>("Span", typeof(Skeleton));

    /// <summary>The span sweeping a bone.</summary>
    internal static readonly AttachedProperty<SkeletonSpan?> OwnerProperty =
        AvaloniaProperty.RegisterAttached<Control, SkeletonSpan?>("Owner", typeof(Skeleton));

    static Skeleton()
    {
        IsActiveProperty.Changed.AddClassHandler<Control>(HandleIsActiveChanged);
        IsBoneProperty.Changed.AddClassHandler<Control>(HandleIsBoneChanged);
        HighlightProperty.Changed.AddClassHandler<Control>((control, _) => control.GetValue(SpanProperty)?.Schedule());
    }

    /// <summary>Gets whether the bones below <paramref name="control"/> sweep.</summary>
    public static bool GetIsActive(Control control) => control.GetValue(IsActiveProperty);

    /// <summary>Sets whether the bones below <paramref name="control"/> sweep.</summary>
    public static void SetIsActive(Control control, bool value) => control.SetValue(IsActiveProperty, value);

    /// <summary>Gets whether <paramref name="control"/> is a bone.</summary>
    public static bool GetIsBone(Control control) => control.GetValue(IsBoneProperty);

    /// <summary>Sets whether <paramref name="control"/> is a bone.</summary>
    public static void SetIsBone(Control control, bool value) => control.SetValue(IsBoneProperty, value);

    /// <summary>Gets the color of the band crossing <paramref name="control"/>.</summary>
    public static Color? GetHighlight(Control control) => control.GetValue(HighlightProperty);

    /// <summary>Sets the color of the band crossing <paramref name="control"/>.</summary>
    public static void SetHighlight(Control control, Color? value) => control.SetValue(HighlightProperty, value);

    /// <summary>The bones below <paramref name="parent"/> with no active container between.</summary>
    internal static IEnumerable<Control> BonesBelow(Visual parent)
    {
        foreach (var child in parent.GetVisualChildren())
        {
            if (child is Control control)
            {
                if (GetIsBone(control))
                    yield return control;
                if (control.GetValue(SpanProperty) != null)
                    continue;
            }
            foreach (var bone in BonesBelow(child))
                yield return bone;
        }
    }

    private static void HandleIsActiveChanged(Control control, AvaloniaPropertyChangedEventArgs e)
    {
        if (Design.IsDesignMode)
            return;
        if (e.NewValue is true)
        {
            PrestoAvalonia.EnsureInitialized();
            control.SetValue(SpanProperty, new SkeletonSpan(control));
            return;
        }
        var span = control.GetValue(SpanProperty);
        control.ClearValue(SpanProperty);
        span?.Release();
        ScheduleAbove(control);
    }

    private static void HandleIsBoneChanged(Control bone, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            bone.AttachedToVisualTree += HandleBoneAttached;
            bone.DetachedFromVisualTree += HandleBoneDetached;
            ScheduleAbove(bone);
            return;
        }
        bone.AttachedToVisualTree -= HandleBoneAttached;
        bone.DetachedFromVisualTree -= HandleBoneDetached;
        bone.GetValue(OwnerProperty)?.Drop(bone);
    }

    private static void HandleBoneAttached(object? sender, VisualTreeAttachmentEventArgs e) => ScheduleAbove((Control)sender!);

    private static void HandleBoneDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        var bone = (Control)sender!;
        bone.GetValue(OwnerProperty)?.Drop(bone);
    }

    private static void ScheduleAbove(Control control)
    {
        SkeletonSpan? span = null;
        for (var parent = control.GetVisualParent(); parent != null && span == null; parent = parent.GetVisualParent())
            span = parent.GetValue(SpanProperty);
        span?.Schedule();
    }
}
