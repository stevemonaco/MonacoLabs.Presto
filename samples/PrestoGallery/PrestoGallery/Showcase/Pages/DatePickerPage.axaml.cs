using Avalonia.Controls;
using Avalonia.Interactivity;
using MonacoLabs.Presto;

namespace PrestoGallery.Showcase.Pages;

public partial class DatePickerPage : ShowcasePage
{
    private readonly DateOnly _today;

    public DatePickerPage() : this(DateOnly.FromDateTime(DateTime.Now))
    {
    }

    /// <summary>Creates the page as if it were <paramref name="today"/>, so a test knows the months it shows.</summary>
    public DatePickerPage(DateOnly today)
    {
        _today = today;
        InitializeComponent();
        Day.Changed += (_, _) => ShowDay();
        Stay.Changed += (_, _) => ShowStay();
        Day.Open(today, today, today);
        Stay.Open(today, today, today.AddDays(4));
        HowCode.Xaml = string.Join("\n\n", Snippets.MonthCalendarHost, Snippets.MonthCalendarPill);
        HowCode.CSharp = string.Join("\n\n", Snippets.MonthCalendarSwap, Snippets.MonthCalendarBand, Snippets.MonthCalendarTitle, Snippets.DatePickerCount);
    }

    private void ShowDay()
    {
        DayText.Text = Day.Start.ToLongDateString();
        var away = Day.Start.DayNumber - _today.DayNumber;
        Count(DayCount, Math.Abs(away));
        DayUnit.Text = $"{(Math.Abs(away) == 1 ? "day" : "days")} {(away < 0 ? "ago" : "from today")}";
    }

    private void ShowStay()
    {
        StayText.Text = Stay.IsPending && Stay.Start == Stay.End
            ? $"{Stay.Start:d} – pick the last day"
            : $"{Stay.Start:d} – {Stay.End:d}";
        var nights = Stay.End.DayNumber - Stay.Start.DayNumber;
        Count(StayCount, nights);
        StayUnit.Text = nights == 1 ? "night" : "nights";
    }

    #region snippet DatePickerCount
    private void Count(TextBlock block, int value)
    {
        if (IsLoaded)
            Scope.Execute(_ => Recipes.RollDigits(block, value, "0"));
        else
            block.Text = value.ToString();
    }
    #endregion

    private void SelectNextSeven(object? sender, RoutedEventArgs e) => Stay.Select(_today, _today.AddDays(6));

    private void SelectNextThirty(object? sender, RoutedEventArgs e) => Stay.Select(_today, _today.AddDays(29));

    private void SelectThisMonth(object? sender, RoutedEventArgs e)
    {
        var first = _today.AddDays(1 - _today.Day);
        Stay.Select(first, first.AddMonths(1).AddDays(-1));
    }
}
