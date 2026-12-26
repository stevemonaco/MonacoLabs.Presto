using PrestoGallery.Showcase;

namespace PrestoGallery.Tests;

public sealed class CalendarMonthTests
{
    [Theory]
    [InlineData(2026, 12, DayOfWeek.Sunday, 2, 5)]
    [InlineData(2026, 12, DayOfWeek.Monday, 1, 5)]
    [InlineData(2026, 2, DayOfWeek.Sunday, 0, 4)]
    [InlineData(2026, 2, DayOfWeek.Monday, 6, 5)]
    [InlineData(2026, 8, DayOfWeek.Sunday, 6, 6)]
    [InlineData(2028, 2, DayOfWeek.Sunday, 2, 5)]
    public void AMonthStartsInItsColumnAndSpansItsWeeks(int year, int month, DayOfWeek firstDay, int column, int weeks)
    {
        var shown = new CalendarMonth(year, month, firstDay);

        Assert.Equal((column, weeks), (shown.FirstColumn, shown.Weeks));
    }

    [Fact]
    public void PositionsStopOneDayOutsideTheMonth()
    {
        var february = new CalendarMonth(2028, 2, DayOfWeek.Sunday);

        Assert.Equal(-1, february.Position(new DateOnly(2027, 6, 1)));
        Assert.Equal(0, february.Position(new DateOnly(2028, 2, 1)));
        Assert.Equal(28, february.Position(new DateOnly(2028, 2, 29)));
        Assert.Equal(29, february.Position(new DateOnly(2028, 9, 1)));
    }

    [Fact]
    public void PagingCrossesTheYear() =>
        Assert.Equal(new CalendarMonth(2027, 1, DayOfWeek.Monday), new CalendarMonth(2026, 12, DayOfWeek.Monday).AddMonths(1));
}
