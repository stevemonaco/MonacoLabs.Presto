using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace PrestoGallery.Showcase;

/// <summary>A border, of one radius all round, that clips its child to the inside of its line, where <see cref="Visual.ClipToBounds"/> lets the child cover the line's corners.</summary>
/// <remarks>It sets the child's own <see cref="Visual.Clip"/>, so a child that moves, or that animates its clip, goes inside a panel.</remarks>
public sealed class ClippingBorder : Border
{
    // A local value, so the shared styles' ClipToBounds does not clip the line as well.
    public ClippingBorder() => ClipToBounds = false;

    protected override Type StyleKeyOverride => typeof(Border);

    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = base.ArrangeOverride(finalSize);
        if (Child is { } child)
        {
            var line = UseLayoutRounding ? LayoutHelper.RoundLayoutThickness(BorderThickness, LayoutHelper.GetLayoutScale(this)) : BorderThickness;
            var radius = Math.Max(0, CornerRadius.TopLeft - line.Left);
            child.Clip = new RectangleGeometry(new Rect(size).Deflate(line).Translate(-child.Bounds.Position), radius, radius);
        }
        return size;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == CornerRadiusProperty)
            InvalidateArrange();
        else if (change.Property == ChildProperty)
            change.GetOldValue<Control?>()?.ClearValue(ClipProperty);
    }
}
