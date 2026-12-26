namespace PrestoGallery.Showcase;

/// <summary>One month laid out in weeks that start on <paramref name="FirstDayOfWeek"/>.</summary>
public readonly record struct CalendarMonth(int Year, int Month, DayOfWeek FirstDayOfWeek)
{
    public DateOnly First => new(Year, Month, 1);

    public int Days => DateTime.DaysInMonth(Year, Month);

    /// <summary>The column of the first day, 0 to 6.</summary>
    public int FirstColumn => ((int)First.DayOfWeek - (int)FirstDayOfWeek + 7) % 7;

    /// <summary>The weeks the month touches, 4 to 6.</summary>
    public int Weeks => (FirstColumn + Days + 6) / 7;

    public static CalendarMonth Of(DateOnly date, DayOfWeek firstDayOfWeek) => new(date.Year, date.Month, firstDayOfWeek);

    public CalendarMonth AddMonths(int months) => Of(First.AddMonths(months), FirstDayOfWeek);

    public bool Contains(DateOnly date) => date.Year == Year && date.Month == Month;

    /// <summary>The position of <paramref name="date"/> counted from the first day, held to one day outside the month.</summary>
    public int Position(DateOnly date) => Math.Clamp(date.DayNumber - First.DayNumber, -1, Days);
}
