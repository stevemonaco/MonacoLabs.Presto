using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using PrestoGallery.Showcase;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class DatePickerPageTests
{
    private static readonly DateOnly Today = new(2026, 12, 9);

    [AvaloniaFact]
    public void PagingEasesTheHeightAndLandsOnTheNewMonth()
    {
        var (window, page) = Show();
        var day = page.GetControl<MonthCalendar>("Day");
        var host = day.GetControl<Border>("PageHost");
        // Of twelve months in a row some differ in weeks, whichever day the culture starts its week on.
        for (var month = 0; month < 12; month++)
        {
            var before = host.Bounds.Height;
            SceneHarness.Click(window, day.GetControl<Button>("Next"));
            TestFrames.Tick(5);
            var midFlight = host.Bounds.Height;
            TestFrames.Tick(60);
            var after = host.Bounds.Height;

            Assert.Equal(CalendarMonth.Of(Today.AddMonths(month + 1), FirstDay).Weeks * 40, after, 1);
            Assert.Empty(SceneHarness.Ghosts(day));
            if (before == after)
                continue;
            Assert.InRange(midFlight, Math.Min(before, after) + 0.1, Math.Max(before, after) - 0.1);
            Assert.Equal("2027", day.GetControl<TextBlock>("Year").Text);
            SceneHarness.Close(window);
            return;
        }
        Assert.Fail("No two months in a row differed in height");
    }

    [AvaloniaFact]
    public void ClicksFasterThanThePageLandOnTheLastMonth()
    {
        var (window, page) = Show();
        var day = page.GetControl<MonthCalendar>("Day");

        for (var i = 0; i < 5; i++)
        {
            SceneHarness.Click(window, day.GetControl<Button>("Next"));
            TestFrames.Tick(2);
        }
        TestFrames.Tick(90);

        Assert.Equal(CalendarMonth.Of(new DateOnly(2027, 5, 1), FirstDay).Weeks * 40, day.GetControl<Border>("PageHost").Bounds.Height, 1);
        Assert.Equal(1, day.GetControl<Border>("PageHost").Child!.Opacity);
        SceneHarness.AssertPlain(day.GetControl<TextBlock>("Year"), "2027");
        Assert.Empty(SceneHarness.Ghosts(day));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ThePillGlidesToThePickedDay()
    {
        var (window, page) = Show();
        var day = page.GetControl<MonthCalendar>("Day");
        var from = SceneHarness.Center(Cell(day, Today), window);
        var target = Cell(day, new DateOnly(2026, 12, 24));
        var to = SceneHarness.Center(target, window);

        SceneHarness.Click(window, target);
        TestFrames.Tick(4);
        var midFlight = SceneHarness.Center(Pill(day), window);
        TestFrames.Tick(60);

        Assert.InRange(midFlight.Y, from.Y + 1, to.Y - 1);
        Assert.Equal(to.Y, SceneHarness.Center(Pill(day), window).Y, 1);
        Assert.Equal(new DateOnly(2026, 12, 24), day.Start);
        SceneHarness.AssertPlain(page.GetControl<TextBlock>("DayCount"), "15");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheBandFollowsThePointerAndTheSecondClickSetsTheRangeInOrder()
    {
        var (window, page) = Show();
        var stay = page.GetControl<MonthCalendar>("Stay");

        SceneHarness.Click(window, Cell(stay, new DateOnly(2026, 12, 16)));
        Assert.True(stay.IsPending);
        window.MouseMove(SceneHarness.Center(Cell(stay, new DateOnly(2026, 12, 28)), window));
        TestFrames.Tick(3);
        Assert.InRange(Band(stay).To, 15.01, 26.99);

        window.MouseMove(SceneHarness.Center(Cell(stay, new DateOnly(2026, 12, 4)), window));
        TestFrames.Tick(40);
        Assert.Equal((3, 15), (Band(stay).From, Band(stay).To));

        SceneHarness.Click(window, Cell(stay, new DateOnly(2026, 12, 4)));
        Assert.False(stay.IsPending);
        Assert.Equal((new DateOnly(2026, 12, 4), new DateOnly(2026, 12, 16)), (stay.Start, stay.End));
        window.MouseMove(SceneHarness.Center(Cell(stay, new DateOnly(2026, 12, 30)), window));
        TestFrames.Tick(60);
        Assert.Equal(15, Band(stay).To);
        SceneHarness.AssertPlain(page.GetControl<TextBlock>("StayCount"), "12");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ARangeRunsOnIntoTheNextMonth()
    {
        var (window, page) = Show();
        var stay = page.GetControl<MonthCalendar>("Stay");

        SceneHarness.Click(window, Cell(stay, new DateOnly(2026, 12, 30)));
        SceneHarness.Click(window, stay.GetControl<Button>("Next"));
        TestFrames.Tick(60);
        SceneHarness.Click(window, Cell(stay, new DateOnly(2027, 1, 3)));
        TestFrames.Tick(40);

        Assert.Equal((new DateOnly(2026, 12, 30), new DateOnly(2027, 1, 3)), (stay.Start, stay.End));
        Assert.Equal((-1, 2), (Band(stay).From, Band(stay).To));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheTitleZoomsOutAndAChoiceZoomsBackIn()
    {
        var (window, page) = Show();
        var day = page.GetControl<MonthCalendar>("Day");
        var title = day.GetControl<Button>("Title");

        SceneHarness.Click(window, title);
        TestFrames.Tick(40);
        SceneHarness.Click(window, title);
        TestFrames.Tick(40);
        SceneHarness.Click(window, Cell(day, new DateOnly(2028, 12, 1)));
        TestFrames.Tick(40);
        SceneHarness.Click(window, Cell(day, new DateOnly(2028, 2, 1)));
        TestFrames.Tick(60);

        Assert.NotNull(Cell(day, new DateOnly(2028, 2, 29)));
        Assert.Equal("2028", day.GetControl<TextBlock>("Year").Text);
        Assert.Equal(Today, day.Start);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheArrowsCrossIntoTheNextMonthAndEnterPicks()
    {
        var (window, page) = Show();
        var day = page.GetControl<MonthCalendar>("Day");
        Cell(day, new DateOnly(2026, 12, 30)).Focus(NavigationMethod.Tab);

        window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
        TestFrames.Tick(60);
        Assert.True(Cell(day, new DateOnly(2027, 1, 6)).IsFocused);
        Assert.Equal(Today, day.Start);

        window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        TestFrames.Tick();
        Assert.Equal(new DateOnly(2027, 1, 7), day.Start);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void UnderReducedMotionTheBandThePillAndTheHeightLandAtOnce()
    {
        using var reduced = ReducedMotion.On();
        var (window, page) = Show();
        var (day, stay) = (page.GetControl<MonthCalendar>("Day"), page.GetControl<MonthCalendar>("Stay"));

        var target = Cell(day, new DateOnly(2026, 12, 24));
        SceneHarness.Click(window, target);
        TestFrames.Tick();
        Assert.Equal(SceneHarness.Center(target, window).Y, SceneHarness.Center(Pill(day), window).Y, 1);

        SceneHarness.Click(window, page.GetControl<Button>("ThisMonth"));
        TestFrames.Tick();
        Assert.Equal((0, 30), (Band(stay).From, Band(stay).To));

        for (var month = 1; month <= 12; month++)
        {
            SceneHarness.Click(window, day.GetControl<Button>("Next"));
            TestFrames.Tick();
            Assert.Equal(CalendarMonth.Of(Today.AddMonths(month), FirstDay).Weeks * 40, day.GetControl<Border>("PageHost").Bounds.Height, 1);
        }
        SceneHarness.Close(window);
    }

    private static DayOfWeek FirstDay => System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;

    private static (Window Window, DatePickerPage Page) Show()
    {
        var page = new DatePickerPage(Today);
        return (SceneHarness.Show(page, 1000, 900, frames: 3), page);
    }

    private static ListBoxItem Cell(MonthCalendar calendar, DateOnly date) =>
        calendar.GetVisualDescendants().OfType<ListBoxItem>().Single(cell => cell.Tag is DateOnly at && at == date);

    private static RangeBand Band(MonthCalendar calendar) => calendar.GetVisualDescendants().OfType<RangeBand>().Single();

    private static Border Pill(MonthCalendar calendar) =>
        calendar.GetVisualDescendants().OfType<ItemsPresenter>().Single().GetVisualDescendants().OfType<Border>()
            .Single(border => ReferenceEquals(border.Background, Palette.AccentDim));
}
