using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto;

namespace PrestoGallery.Showcase;

/// <summary>
/// A month calendar that picks one day, or a range of days when <see cref="IsRange"/> is set. Its title zooms out to months and years.
/// </summary>
public partial class MonthCalendar : UserControl
{
    private enum Level
    {
        Days,
        Months,
        Years,
    }

    private const int YearsShown = 12;
    private const int MinYear = 1900;
    private const int MaxYear = 2099;

    private readonly DayOfWeek _firstDayOfWeek = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
    private DateOnly _today;
    private CalendarMonth _shown;
    private DateOnly? _anchor;
    private Level _level;
    private ListBox _cells = null!;
    private RangeBand? _band;

    public MonthCalendar()
    {
        InitializeComponent();
        var names = CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedDayNames;
        for (var i = 0; i < 7; i++)
            Weekdays.Children.Add(new TextBlock { Text = names[((int)_firstDayOfWeek + i) % 7] });
        PageHost.AddHandler(KeyDownEvent, HandleKey, RoutingStrategies.Tunnel);
    }

    /// <summary>Whether it picks a range. Set it before <see cref="Open"/>.</summary>
    public bool IsRange { get; set; }

    /// <summary>The picked day, or the first day of the range.</summary>
    public DateOnly Start { get; private set; }

    /// <summary>The last day of the range: the one picked, or while <see cref="IsPending"/> the one the pointer previews.</summary>
    public DateOnly End { get; private set; }

    /// <summary>Whether a range has its first day and waits for the second.</summary>
    public bool IsPending => _anchor is not null;

    /// <summary>Raised when <see cref="Start"/>, <see cref="End"/> or <see cref="IsPending"/> changes.</summary>
    public event EventHandler? Changed;

    /// <summary>Shows the month of <paramref name="start"/> with the selection given, without motion.</summary>
    public void Open(DateOnly today, DateOnly start, DateOnly end)
    {
        _today = today;
        (Start, End) = (start, end);
        _shown = CalendarMonth.Of(start, _firstDayOfWeek);
        PageHost.Child = Build();
        Heading.Text = HeadingText();
        Year.Text = YearText();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Selects from <paramref name="start"/> to <paramref name="end"/> and shows the month the selection starts in.</summary>
    public void Select(DateOnly start, DateOnly end)
    {
        _anchor = null;
        SetSelection(start, end);
        ShowDay(start);
    }

    #region snippet MonthCalendarSwap
    // PageHost eases its height between the two pages; a click mid-flight carries on from the height drawn now.
    private void Swap(AnimationBuilder exit, AnimationBuilder enter)
    {
        var refocus = PageHost.IsKeyboardFocusWithin;
        if (PageHost.Child is { } old)
            Presence.SetExit(old, exit);
        var page = Build();
        Presence.SetEnter(page, enter);
        PageHost.Child = page;
        if (refocus)
            FocusCell(Math.Max(0, _cells.SelectedIndex));
    }

    private void SwapSideways(bool forward) => Swap(
        forward ? Recipes.FadeOutLeft(PageTravel) : Recipes.FadeOutRight(PageTravel),
        forward ? Recipes.FadeLeft(PageTravel) : Recipes.FadeRight(PageTravel));

    private void SwapLevel(bool outward) => Swap(
        Recipes.ScaleOut(outward ? .85 : 1.15),
        Recipes.ScaleIn(outward ? 1.15 : .85));

    private const double PageTravel = 48;
    #endregion

    #region snippet MonthCalendarBand
    // Every pointer move retargets the same two numbers from where they are drawn.
    private void MoveBand() => _band?.Animate(b => b
        .Property(RangeBand.FromProperty, _shown.Position(Start))
        .Property(RangeBand.ToProperty, _shown.Position(End))
        .Duration(Presto.Defaults.ReducedMotion ? 0 : 220)
        .Ease(Eases.OutCubic));
    #endregion

    private void Page(int step)
    {
        var before = _shown;
        var months = _level switch { Level.Days => step, Level.Months => step * 12, _ => step * 12 * YearsShown };
        var target = (_shown.Year * 12) + _shown.Month - 1 + months;
        if (target is < MinYear * 12 or >= (MaxYear + 1) * 12)
            return;
        _shown = _shown.AddMonths(months);
        SwapSideways(step > 0);
        Retitle(before, forward: step > 0);
    }

    private void SetLevel(Level level)
    {
        if (level == _level)
            return;
        var outward = level > _level;
        _level = level;
        Weekdays.Opacity = level == Level.Days ? 1 : 0;
        SwapLevel(outward);
        Heading.Text = HeadingText();
        Year.Text = YearText();
    }

    private void ShowDay(DateOnly date)
    {
        var target = CalendarMonth.Of(date, _firstDayOfWeek);
        if (_level != Level.Days)
        {
            _shown = target;
            SetLevel(Level.Days);
            return;
        }
        if (target == _shown)
        {
            MoveBand();
            return;
        }
        var before = _shown;
        _shown = target;
        var forward = target.First > before.First;
        SwapSideways(forward);
        Retitle(before, forward);
    }

    #region snippet MonthCalendarTitle
    private void Retitle(CalendarMonth before, bool forward)
    {
        if (HeadingText() is var heading && heading != Heading.Text)
        {
            Heading.Text = heading;
            Heading.Animate(forward ? Recipes.FadeLeft(12) : Recipes.FadeRight(12));
        }
        if (_level == Level.Years)
            Year.Text = YearText();
        else if (_shown.Year != before.Year)
            Recipes.RollDigits(Year, _shown.Year, "0");
    }
    #endregion

    private string HeadingText() => _level switch
    {
        Level.Days => CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(_shown.Month),
        Level.Months => "Pick a month",
        _ => "Pick a year",
    };

    private string YearText() => _level == Level.Years ? $"{FirstYear} – {FirstYear + YearsShown - 1}" : _shown.Year.ToString("0", CultureInfo.CurrentCulture);

    private int FirstYear => _shown.Year - ((_shown.Year - MinYear) % YearsShown);

    private Control Build()
    {
        _band = null;
        if (_level == Level.Days)
            return BuildDays();

        var months = _level == Level.Months;
        var names = CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedMonthNames;
        _cells = NewCells(columns: 3, firstColumn: 0);
        _cells.Classes.Add("wide");
        for (var i = 0; i < 12; i++)
        {
            var first = months ? new DateOnly(_shown.Year, i + 1, 1) : new DateOnly(Math.Min(FirstYear + i, MaxYear), _shown.Month, 1);
            var isNow = first.Year == _today.Year && (!months || first.Month == _today.Month);
            AddCell(first, months ? names[i] : first.Year.ToString("0", CultureInfo.CurrentCulture), first.ToString(months ? "Y" : "yyyy"), isNow);
        }
        _cells.SelectedIndex = months ? _shown.Month - 1 : _shown.Year - FirstYear;
        return _cells;
    }

    private Control BuildDays()
    {
        _cells = NewCells(columns: 7, _shown.FirstColumn);
        for (var i = 0; i < _shown.Days; i++)
        {
            var date = _shown.First.AddDays(i);
            AddCell(date, date.Day.ToString(CultureInfo.CurrentCulture), date.ToLongDateString(), date == _today);
        }
        if (!IsRange)
        {
            if (_shown.Contains(Start))
                _cells.SelectedIndex = _shown.Position(Start);
            _cells.SelectionChanged += (sender, _) =>
            {
                if (((ListBox)sender!).SelectedItem is ListBoxItem { Tag: DateOnly date })
                    SetSelection(date, date);
            };
            return _cells;
        }
        _cells.Classes.Add("range");
        _band = new RangeBand { Month = _shown, From = _shown.Position(Start), To = _shown.Position(End) };
        return new Panel { Children = { _band, _cells } };
    }

    private static ListBox NewCells(int columns, int firstColumn) => new()
    {
        Classes = { "cells" },
        ItemsPanel = new FuncTemplate<Panel?>(() => new UniformGrid { Columns = columns, FirstColumn = firstColumn }),
    };

    private void AddCell(DateOnly date, string text, string name, bool isNow)
    {
        var cell = new ListBoxItem { Tag = date, Content = new TextBlock { Text = text } };
        cell.Classes.Set("today", isNow);
        AutomationProperties.SetName(cell, name);
        cell.Tapped += (_, _) => Pick(date);
        cell.PointerEntered += (_, _) => Preview(date);
        _cells.Items.Add(cell);
    }

    private void Pick(DateOnly date)
    {
        if (_level != Level.Days)
        {
            _shown = CalendarMonth.Of(date, _firstDayOfWeek);
            SetLevel(_level - 1);
            return;
        }
        if (!IsRange)
            return;
        if (_anchor is { } anchor)
        {
            _anchor = null;
            SetSelection(anchor, date);
        }
        else
        {
            _anchor = date;
            SetSelection(date, date);
        }
        MoveBand();
    }

    private void Preview(DateOnly date)
    {
        if (_level != Level.Days || _anchor is not { } anchor)
            return;
        SetSelection(anchor, date);
        MoveBand();
    }

    private void SetSelection(DateOnly one, DateOnly other)
    {
        (Start, End) = one <= other ? (one, other) : (other, one);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void HandleKey(object? sender, KeyEventArgs e)
    {
        if ((e.Source as Avalonia.Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not { Tag: DateOnly date } cell)
            return;
        var row = _level == Level.Days ? 7 : 3;
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Left:
                MoveFocus(cell, date, -1);
                break;
            case Key.Right:
                MoveFocus(cell, date, 1);
                break;
            case Key.Up:
                MoveFocus(cell, date, -row);
                break;
            case Key.Down:
                MoveFocus(cell, date, row);
                break;
            case Key.PageUp:
                Page(-1);
                break;
            case Key.PageDown:
                Page(1);
                break;
            case Key.Escape when _level != Level.Days:
                SetLevel(Level.Days);
                break;
            case Key.Enter or Key.Space when IsRange || _level != Level.Days:
                Pick(date);
                break;
            default:
                e.Handled = false;
                break;
        }
    }

    private void MoveFocus(ListBoxItem cell, DateOnly date, int by)
    {
        var index = _cells.Items.IndexOf(cell) + by;
        if (_level != Level.Days)
        {
            if (index >= 0 && index < _cells.ItemCount)
                FocusCell(index);
            return;
        }
        var target = date.AddDays(by);
        if (!_shown.Contains(target))
        {
            Page(Math.Sign(by));
            if (!_shown.Contains(target))
                return;
        }
        FocusCell(_shown.Position(target));
        Preview(target);
    }

    private void FocusCell(int index)
    {
        var cell = (ListBoxItem)_cells.Items[index]!;
        if (cell.IsAttachedToVisualTree())
            cell.Focus(NavigationMethod.Directional);
        else
            Dispatcher.UIThread.Post(() => cell.Focus(NavigationMethod.Directional), DispatcherPriority.Loaded);
    }

    private void PageBack(object? sender, RoutedEventArgs e) => Page(-1);

    private void PageForward(object? sender, RoutedEventArgs e) => Page(1);

    private void ZoomOut(object? sender, RoutedEventArgs e) => SetLevel(_level == Level.Years ? Level.Days : _level + 1);

    private void GoToToday(object? sender, RoutedEventArgs e) => ShowDay(_today);
}
