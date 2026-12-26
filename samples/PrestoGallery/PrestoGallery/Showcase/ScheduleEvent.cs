namespace PrestoGallery.Showcase;

/// <summary>An event on one day; its times are minutes from midnight.</summary>
public sealed class ScheduleEvent
{
    public const int Step = 15;
    public const int Shortest = 30;
    public const int DayLength = 24 * 60;

    public required string Title { get; set; }

    public required DateOnly Day { get; set; }

    public required int Start { get; set; }

    public required int Minutes { get; set; }

    /// <summary>An index into <see cref="Palette.Categorical"/>.</summary>
    public int Hue { get; init; }

    public int End => Start + Minutes;

    /// <summary>The nearest step to <paramref name="minutes"/> at which an event of <paramref name="length"/> still ends the same day.</summary>
    public static int SnapStart(double minutes, int length) => Math.Clamp(Snap(minutes), 0, DayLength - length);

    /// <summary>The nearest length to <paramref name="minutes"/> an event that starts at <paramref name="start"/> can have.</summary>
    public static int SnapLength(double minutes, int start) => Math.Clamp(Snap(minutes), Shortest, DayLength - start);

    private static int Snap(double minutes) => (int)Math.Round(minutes / Step) * Step;
}
