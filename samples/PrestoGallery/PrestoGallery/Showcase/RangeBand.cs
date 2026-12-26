using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace PrestoGallery.Showcase;

/// <summary>
/// The band of a date range behind a month's days. <see cref="From"/> and <see cref="To"/> are positions in the month, and
/// each week draws its share of the span between them, so a moving end runs along the weeks as a text selection does.
/// </summary>
public sealed class RangeBand : Control
{
    public static readonly StyledProperty<double> FromProperty = AvaloniaProperty.Register<RangeBand, double>(nameof(From), -1);

    public static readonly StyledProperty<double> ToProperty = AvaloniaProperty.Register<RangeBand, double>(nameof(To), -1);

    private const double Inset = 2;
    private const double Radius = 10;

    static RangeBand() => AffectsRender<RangeBand>(FromProperty, ToProperty);

    /// <summary>The month whose days it lies behind.</summary>
    public CalendarMonth Month { get; init; }

    public double From
    {
        get => GetValue(FromProperty);
        set => SetValue(FromProperty, value);
    }

    public double To
    {
        get => GetValue(ToProperty);
        set => SetValue(ToProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var (width, height) = (Bounds.Width / 7, Bounds.Height / Month.Weeks);
        for (var week = 0; week < Month.Weeks; week++)
        {
            var start = (week * 7) - Month.FirstColumn;
            var (first, end) = (Math.Max(start, 0), Math.Min(start + 7, Month.Days));
            if (Math.Min(To + 1, end) <= Math.Max(From, first))
                continue;

            Rect Span(double from, double to) => new((from - start) * width, week * height, (to - from) * width, height);

            using var clip = context.PushClip(Span(first, end));
            Fill(context, Palette.AccentDeep, Span(Math.Max(From, first), Math.Min(To + 1, end)));
            Fill(context, Palette.AccentDim, Span(From, From + 1));
            Fill(context, Palette.AccentDim, Span(To, To + 1));
        }
    }

    private static void Fill(DrawingContext context, IBrush brush, Rect cell)
    {
        var box = cell.Deflate(Inset);
        if (box.Width > 0)
            context.DrawRectangle(brush, null, new RoundedRect(box, Math.Min(Radius, box.Width / 2)));
    }
}
