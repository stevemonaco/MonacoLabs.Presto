using Avalonia;
using Avalonia.Controls;

namespace PrestoGallery.Showcase;

/// <summary>Lays each child out in its <see cref="SlotProperty"/>, on the columns and hours a <see cref="ScheduleGrid"/> draws.</summary>
public sealed class SchedulePanel : Panel
{
    public const double Gutter = 48;
    public const double HourHeight = 56;

    public static readonly AttachedProperty<ScheduleSlot> SlotProperty =
        AvaloniaProperty.RegisterAttached<SchedulePanel, Control, ScheduleSlot>("Slot");

    public static readonly StyledProperty<int> ColumnsProperty = AvaloniaProperty.Register<SchedulePanel, int>(nameof(Columns), 7);

    private const double Gap = 2;

    static SchedulePanel()
    {
        AffectsParentMeasure<SchedulePanel>(SlotProperty);
        AffectsMeasure<SchedulePanel>(ColumnsProperty);
    }

    /// <summary>The number of days side by side.</summary>
    public int Columns
    {
        get => GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    public static ScheduleSlot GetSlot(Control control) => control.GetValue(SlotProperty);

    public static void SetSlot(Control control, ScheduleSlot slot) => control.SetValue(SlotProperty, slot);

    public static double TopOf(double minutes) => minutes * HourHeight / 60;

    /// <summary>The time in minutes at a height, or the length of time a height stands for.</summary>
    public static double MinutesIn(double height) => height * 60 / HourHeight;

    public int ColumnAt(double x) => Math.Clamp((int)((x - Gutter) / ColumnWidth(Bounds.Width, Columns)), 0, Columns - 1);

    internal static double ColumnWidth(double width, int columns) => Math.Max(0, width - Gutter) / columns;

    private Rect Place(Control child, double width)
    {
        var slot = GetSlot(child);
        var column = ColumnWidth(width, Columns);
        var (left, room) = slot.Column < 0 ? (0, Gutter) : (Gutter + (slot.Column * column), column);
        if (slot.Minutes == 0)
            return new Rect(left, TopOf(slot.Start) - (child.DesiredSize.Height / 2), room, child.DesiredSize.Height);
        var lane = (room - (2 * Gap)) / slot.Lanes;
        return new Rect(left + Gap + (slot.Lane * lane), TopOf(slot.Start), Math.Max(0, lane - Gap), Math.Max(0, TopOf(slot.Minutes) - Gap));
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 600 : availableSize.Width;
        foreach (var child in Children)
        {
            child.Measure(Size.Infinity.WithWidth(width));
            if (GetSlot(child).Minutes > 0)
                child.Measure(Place(child, width).Size);
        }
        return new Size(width, 24 * HourHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var child in Children)
            child.Arrange(Place(child, finalSize.Width));
        return finalSize;
    }
}
