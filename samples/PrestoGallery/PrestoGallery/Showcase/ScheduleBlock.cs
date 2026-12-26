using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace PrestoGallery.Showcase;

/// <summary>An event as drawn on a <see cref="SchedulePanel"/>, with the grip that resizes it.</summary>
public sealed class ScheduleBlock : Border
{
    private const int ShowsTimeFrom = 45;

    private readonly TextBlock _title = new() { Classes = { "title" } };
    private readonly TextBlock _time = new() { Classes = { "time" } };

    public ScheduleBlock(ScheduleEvent item)
    {
        Item = item;
        Focusable = true;
        var hue = Palette.Categorical[item.Hue].Color;
        Background = Mix(hue, Palette.Surface.Color, .28);
        Child = new Panel
        {
            ClipToBounds = true,
            Children =
            {
                new Border { Width = 3, CornerRadius = new CornerRadius(1.5), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(3, 4), Background = Palette.Categorical[item.Hue] },
                new StackPanel { Margin = new Thickness(10, 4, 4, 0), Children = { _title, _time } },
                Grip,
            },
        };
        Refresh();
    }

    public ScheduleEvent Item { get; }

    public Border Grip { get; } = new()
    {
        Classes = { "grip" },
        Height = 8,
        VerticalAlignment = VerticalAlignment.Bottom,
        Background = Brushes.Transparent,
        Cursor = new Cursor(StandardCursorType.SizeNorthSouth),
    };

    /// <summary>Shows the event's title and start, or the time it would have if it started at <paramref name="start"/>.</summary>
    public void Refresh(int? start = null)
    {
        var from = start ?? Item.Start;
        _title.Text = Item.Title;
        _time.Text = Clock(from);
        _time.IsVisible = Item.Minutes >= ShowsTimeFrom;
        AutomationProperties.SetName(this, $"{Item.Title}, {Clock(from)} – {Clock(from + Item.Minutes)}");
    }

    public static string Clock(int minutes) => new TimeOnly(minutes / 60 % 24, minutes % 60).ToString("t", CultureInfo.CurrentCulture);

    private static ImmutableSolidColorBrush Mix(Color color, Color with, double share)
    {
        byte Channel(byte one, byte other) => (byte)Math.Round((one * share) + (other * (1 - share)));
        return new ImmutableSolidColorBrush(Color.FromRgb(Channel(color.R, with.R), Channel(color.G, with.G), Channel(color.B, with.B)));
    }
}
