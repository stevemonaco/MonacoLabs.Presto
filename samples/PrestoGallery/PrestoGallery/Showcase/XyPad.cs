using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace PrestoGallery.Showcase;

/// <summary>A pad that picks a point by press or drag, from (0, 0) at its top left to <see cref="Extent"/> at its bottom right.</summary>
public sealed class XyPad : Control
{
    public static readonly StyledProperty<Point> ValueProperty = AvaloniaProperty.Register<XyPad, Point>(nameof(Value));

    public static readonly StyledProperty<Size> ExtentProperty = AvaloniaProperty.Register<XyPad, Size>(nameof(Extent), new Size(1, 1));

    private static readonly ImmutablePen Line = new(Palette.Border);

    static XyPad() => AffectsRender<XyPad>(ValueProperty, ExtentProperty);

    public XyPad() => Cursor = new Cursor(StandardCursorType.Cross);

    public Point Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>The value at the pad's bottom right corner.</summary>
    public Size Extent
    {
        get => GetValue(ExtentProperty);
        set => SetValue(ExtentProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var size = Bounds.Size;
        context.DrawRectangle(Palette.SurfaceHigh, Line, new Rect(size), 6, 6);
        var dot = new Point(Value.X / Extent.Width * size.Width, Value.Y / Extent.Height * size.Height);
        context.DrawLine(Line, new Point(dot.X, 0), new Point(dot.X, size.Height));
        context.DrawLine(Line, new Point(0, dot.Y), new Point(size.Width, dot.Y));
        context.DrawEllipse(Palette.Accent, null, dot, 5, 5);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        e.Pointer.Capture(this);
        Pick(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (e.Pointer.Captured == this)
            Pick(e.GetPosition(this));
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        e.Pointer.Capture(null);
    }

    private void Pick(Point at) => Value = new(
        Math.Clamp(at.X / Bounds.Width, 0, 1) * Extent.Width,
        Math.Clamp(at.Y / Bounds.Height, 0, 1) * Extent.Height);
}
