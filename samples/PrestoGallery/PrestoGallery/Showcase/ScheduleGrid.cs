using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace PrestoGallery.Showcase;

/// <summary>The hour lines, their labels and the day columns behind a <see cref="SchedulePanel"/>.</summary>
public sealed class ScheduleGrid : Control
{
    public static readonly StyledProperty<int> ColumnsProperty = SchedulePanel.ColumnsProperty.AddOwner<ScheduleGrid>();

    private static readonly Pen s_line = new(Palette.Border);

    private readonly FormattedText[] _hours = [.. Enumerable.Range(1, 23).Select(hour => new FormattedText(
        ScheduleBlock.Clock(hour * 60), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 10, Palette.InkDim))];

    static ScheduleGrid() => AffectsRender<ScheduleGrid>(ColumnsProperty);

    public int Columns
    {
        get => GetValue(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var (width, height) = (Bounds.Width, Bounds.Height);
        for (var hour = 1; hour < 24; hour++)
        {
            var y = SchedulePanel.TopOf(hour * 60) + .5;
            var text = _hours[hour - 1];
            context.DrawText(text, new Point(SchedulePanel.Gutter - 6 - text.Width, y - (text.Height / 2)));
            context.DrawLine(s_line, new Point(SchedulePanel.Gutter, y), new Point(width, y));
        }
        for (var column = 0; column < Columns; column++)
        {
            var x = Math.Round(SchedulePanel.Gutter + (column * SchedulePanel.ColumnWidth(width, Columns))) + .5;
            context.DrawLine(s_line, new Point(x, 0), new Point(x, height));
        }
    }
}
