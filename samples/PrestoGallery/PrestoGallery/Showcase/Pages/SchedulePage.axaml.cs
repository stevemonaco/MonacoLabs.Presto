using System.Globalization;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Draggables;

namespace PrestoGallery.Showcase.Pages;

public partial class SchedulePage : ShowcasePage
{
    private const int Week = 7;
    private const double CompactWidth = 560;
    private const double ReflowDuration = 260;
    private const double PageTravel = 48;
    private const int OpensAt = 8 * 60 + 30;

    private readonly Func<DateTime> _clock;
    private readonly DateOnly _origin;
    private readonly HashSet<DateOnly> _seeded = [];
    private readonly List<ScheduleEvent> _events = [];
    private readonly Dictionary<ScheduleEvent, ScheduleBlock> _blocks = [];
    private readonly Dictionary<ScheduleEvent, IRevertible[]> _drags = [];
    private readonly Rectangle _target = new()
    {
        RadiusX = 6,
        RadiusY = 6,
        Stroke = Palette.AccentBright,
        StrokeThickness = 1.5,
        StrokeDashArray = new AvaloniaList<double>(4, 3),
        IsHitTestVisible = false,
    };
    private readonly Border _timeChip = new()
    {
        Background = Palette.AccentDim,
        CornerRadius = new CornerRadius(4),
        Padding = new Thickness(2, 1),
        ZIndex = 2,
        IsHitTestVisible = false,
        Child = new TextBlock { FontSize = 10, Foreground = Palette.Ink, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center },
    };

    private DateOnly _first;
    private DateOnly _focus;
    private bool _wantsDay;
    private bool _compact;
    private bool _shown;
    private (ScheduleEvent Item, DateOnly Day, int Start)? _aim;
    private int _grabbedMinutes;
    private ScheduleEvent? _opened;

    public SchedulePage() : this(() => DateTime.Now)
    {
    }

    /// <summary>Creates the page on the time <paramref name="clock"/> tells, so a test knows the week it shows.</summary>
    public SchedulePage(Func<DateTime> clock)
    {
        _clock = clock;
        _focus = Today;
        _origin = WeekOf(Today);
        InitializeComponent();
        Scroller.SizeChanged += (_, e) => Adapt(e.NewSize.Width);
        HowCode.Code = string.Join("\n\n", Snippets.ScheduleDraggable, Snippets.ScheduleLand, Snippets.ScheduleResize, Snippets.ScheduleArrange, Snippets.ScheduleShow);
    }

    private DateOnly Today => DateOnly.FromDateTime(_clock());

    /// <summary>The events of the weeks seen so far.</summary>
    public IReadOnlyList<ScheduleEvent> Events => _events;

    protected override void OnAttached()
    {
        CancelDrag();
        foreach (var block in Hours.Children.OfType<ScheduleBlock>().ToList())
        {
            block.AnimateLayout(ReflowDuration, Eases.OutQuint, LayoutAnimateMode.PositionAndSizeCorrected);
            Arm(block);
        }
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        timer.Tick += (_, _) => PlaceNow();
        timer.Start();
        Scope.Add(_ => timer.Stop);
    }

    // The first size decides between a day and a week, so nothing is built before it.
    private void Adapt(double width)
    {
        var compact = width < CompactWidth;
        if (_shown && compact == _compact)
            return;
        _compact = compact;
        ViewSwitch.IsVisible = !compact;
        Show(_focus, Recipes.FadeOut(), Recipes.Fade());
        if (_shown)
            return;
        _shown = true;
        Scope.Execute(_ => PrestoAvalonia.AfterArrange(Hours, () => Scroller.Offset = new Vector(0, SchedulePanel.TopOf(OpensAt))));
    }

    private int Columns => _wantsDay || _compact ? 1 : Week;

    private double NowOffset => Math.Max(0, SchedulePanel.TopOf(_clock().TimeOfDay.TotalMinutes) - (Scroller.Bounds.Height / 3));

    private static DateOnly WeekOf(DateOnly day)
    {
        var first = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
        return day.AddDays(-(((int)day.DayOfWeek - (int)first + Week) % Week));
    }

    #region snippet ScheduleShow
    // The panel slides rather than its events: a draggable takes over its target's X, and would strand an entrance that animates it.
    private void Slide(double from)
    {
        if (!Presto.Defaults.ReducedMotion)
            Scope.Execute(_ => Hours.Animate(b => b.X(from: from, to: 0).Duration(Recipes.Tokens.Medium).Ease(Recipes.Tokens.Ease)));
    }

    // Events in both the old view and the new one keep their block, which eases to its new slot; the rest leave and enter.
    private void Show(DateOnly day, AnimationBuilder exit, AnimationBuilder enter)
    {
        CancelDrag();
        _focus = day;
        _first = Columns == 1 ? day : WeekOf(day);
        Hours.Columns = Columns;
        Seed(WeekOf(day));

        foreach (var block in Hours.Children.OfType<ScheduleBlock>().Where(block => !IsShown(block.Item.Day)).ToList())
        {
            Disarm(block);
            Presence.SetExit(block, exit);
            Hours.Children.Remove(block);
        }
        foreach (var item in _events.Where(item => IsShown(item.Day)))
            Add(item, Recipes.Fade());
        Arrange();
        ShowHeader(exit, enter);
        PlaceNow();
    }
    #endregion

    private bool IsShown(DateOnly day) => day >= _first && day < _first.AddDays(Columns);

    private void Add(ScheduleEvent item, AnimationBuilder enter)
    {
        if (!_blocks.TryGetValue(item, out var block))
        {
            _blocks[item] = block = new ScheduleBlock(item);
            block.Tapped += (_, _) => Open(block);
            block.KeyDown += HandleKey;
        }
        if (block.Parent is not null)
            return;
        Scope.Execute(_ => block.AnimateLayout(ReflowDuration, Eases.OutQuint, LayoutAnimateMode.PositionAndSizeCorrected));
        Presence.SetEnter(block, enter);
        Hours.Children.Add(block);
        Arm(block);
    }

    private void Arm(ScheduleBlock block)
    {
        Canvas.SetTop(block.Grip, 0);
        // A draggable clamps its target into the container as it is created, so the block needs its slot first.
        _drags[block.Item] = [Scope.Execute(_ => PrestoAvalonia.AfterArrange(block, () =>
            _drags[block.Item] = Scope.Execute(_ => new IRevertible[] { BuildMove(block), BuildResize(block) })))];
    }

    private void Disarm(ScheduleBlock block)
    {
        if (!_drags.Remove(block.Item, out var drags))
            return;
        foreach (var drag in drags)
            drag.Revert();
    }

    private Draggable BuildMove(ScheduleBlock block)
    {
        #region snippet ScheduleDraggable
        return PrestoAvalonia.CreateDraggable(block, new DraggableParams
        {
            Container = Hours,
            ContainerPadding = new Thickness(SchedulePanel.Gutter, 0, 0, 0),
            ContainerFriction = 1,
            MaxVelocity = 0,
            TouchHold = 350,
            Lift = Recipes.ReorderLift(),
            ScrollThreshold = 40,
            Cursor = new() { Enabled = false },
            DropGroup = "schedule",
            DropMiss = DropMiss.ReturnHome,
            OnDrag = _ => Lift(block),
            // OnUpdate rather than OnDrag: it also runs while the grid scrolls under a pointer held at its edge.
            OnUpdate = drag => Aim(block, drag),
            OnDrop = drag => Land(block, drag),
            OnDropMiss = _ => PutDown(block),
        });
        #endregion
    }

    private void Lift(ScheduleBlock block)
    {
        if (_aim is not null)
            return;
        // Reparent takes the block out of the panel and back, which must not play as leaving and entering.
        Presence.SetEnter(block, null);
        Presence.SetExit(block, null);
        block.ZIndex = 1;
        _aim = (block.Item, block.Item.Day, block.Item.Start);
        // Armed before it is shown, so it eases from its first slot and not from where the last drag left it.
        Scope.Execute(_ => _target.AnimateLayout(140, Eases.OutCubic));
        Hours.Children.Insert(0, _target);
        Hours.Children.Add(_timeChip);
        Arrange();
    }

    private void Aim(ScheduleBlock block, Draggable drag)
    {
        if (_aim is not { } aim || aim.Item != block.Item)
            return;
        var drawn = block.Bounds.Translate(new Vector(drag.X, drag.Y));
        var day = _first.AddDays(Hours.ColumnAt(drawn.Center.X));
        var start = ScheduleEvent.SnapStart(SchedulePanel.MinutesIn(drawn.Y), block.Item.Minutes);
        if ((day, start) == (aim.Day, aim.Start))
            return;
        _aim = aim with { Day = day, Start = start };
        block.Refresh(start);
        Arrange();
    }

    #region snippet ScheduleLand
    private void Land(ScheduleBlock block, Draggable drag)
    {
        if (_aim is not { } aim || aim.Item != block.Item)
        {
            drag.Reset();
            return;
        }
        // Reparent flies the block from where it is drawn into the slot the next layout gives it.
        var focused = block.IsFocused;
        drag.Reparent(Hours);
        if (focused)
            block.Focus();
        (block.Item.Day, block.Item.Start) = (aim.Day, aim.Start);
        PutDown(block);
    }
    #endregion

    private void PutDown(ScheduleBlock block)
    {
        if (_aim?.Item != block.Item)
            return;
        _aim = null;
        block.ZIndex = 0;
        block.Refresh();
        Hours.Children.Remove(_target);
        Hours.Children.Remove(_timeChip);
        Arrange();
    }

    private void CancelDrag()
    {
        if (_aim is not { } aim)
            return;
        var block = _blocks[aim.Item];
        ((Draggable)_drags[aim.Item][0]).Reset();
        PutDown(block);
    }

    private Draggable BuildResize(ScheduleBlock block)
    {
        #region snippet ScheduleResize
        // The grip stays where layout puts it: no Canvas reads its Canvas.Top, which only counts how far it was dragged.
        return PrestoAvalonia.CreateDraggable(block.Grip, new DraggableParams
        {
            X = new() { Enabled = false },
            Y = new() { MapTo = "Canvas.Top" },
            MaxVelocity = 0,
            TouchHold = 350,
            ScrollThreshold = 40,
            Cursor = new() { Enabled = false },
            OnGrab = _ => _grabbedMinutes = block.Item.Minutes,
            OnUpdate = drag => Resize(block, _grabbedMinutes + SchedulePanel.MinutesIn(drag.Y)),
            OnSettle = drag =>
            {
                drag.Reset();
                Hours.Children.Remove(_timeChip);
            },
        });
        #endregion
    }

    private void Resize(ScheduleBlock block, double minutes)
    {
        var length = ScheduleEvent.SnapLength(minutes, block.Item.Start);
        if (length == block.Item.Minutes)
            return;
        block.Item.Minutes = length;
        block.Refresh();
        Mark(block.Item.End);
        if (_timeChip.Parent is null)
            Hours.Children.Add(_timeChip);
        Arrange();
    }

    private void Mark(int minutes)
    {
        ((TextBlock)_timeChip.Child!).Text = ScheduleBlock.Clock(minutes);
        SchedulePanel.SetSlot(_timeChip, new ScheduleSlot(-1, minutes, 0));
    }

    #region snippet ScheduleArrange
    // The dragged event counts where it would land, so its neighbors make room for it before it is dropped.
    private void Arrange()
    {
        foreach (var day in _events.Where(item => IsShown(DayOf(item))).GroupBy(DayOf))
        {
            var items = day.ToList();
            var lanes = ScheduleLanes.Assign([.. items.Select(item => (StartOf(item), StartOf(item) + item.Minutes))]);
            for (var i = 0; i < items.Count; i++)
            {
                var slot = new ScheduleSlot(day.Key.DayNumber - _first.DayNumber, StartOf(items[i]), items[i].Minutes, lanes[i].Lane, lanes[i].Lanes);
                SchedulePanel.SetSlot(items[i] == _aim?.Item ? _target : _blocks[items[i]], slot);
            }
        }
        if (_aim is { } aim)
            Mark(aim.Start);
    }
    #endregion

    private DateOnly DayOf(ScheduleEvent item) => _aim is { } aim && aim.Item == item ? aim.Day : item.Day;

    private int StartOf(ScheduleEvent item) => _aim is { } aim && aim.Item == item ? aim.Start : item.Start;

    private void PlaceNow()
    {
        NowLine.IsVisible = IsShown(Today);
        SchedulePanel.SetSlot(NowLine, new ScheduleSlot(Math.Max(0, Today.DayNumber - _first.DayNumber), (int)_clock().TimeOfDay.TotalMinutes, 0));
    }

    private void ShowHeader(AnimationBuilder exit, AnimationBuilder enter)
    {
        Heading.Text = Columns == 1 ? _first.ToLongDateString() : _first.ToString("Y", CultureInfo.CurrentCulture);
        ViewSwitch.Content = _wantsDay ? "Week" : "Day";
        var days = new UniformGrid { Rows = 1 };
        for (var i = 0; i < Columns; i++)
        {
            var day = _first.AddDays(i);
            var button = new Button
            {
                Classes = { "bare", "day" },
                Content = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { FontSize = 11, Text = day.ToString("ddd", CultureInfo.CurrentCulture) },
                        new TextBlock { Classes = { "number" }, Text = day.Day.ToString(CultureInfo.CurrentCulture) },
                    },
                },
            };
            button.Classes.Set("today", day == Today);
            button.Click += (_, _) => SetView(day, wantsDay: true);
            days.Children.Add(button);
        }
        if (DayHost.Child is { } old)
            Presence.SetExit(old, exit);
        Presence.SetEnter(days, enter);
        DayHost.Child = days;
    }

    private void Page(int by) => Turn(_focus.AddDays(by * Columns));

    private void Turn(DateOnly day)
    {
        var forward = day > _focus;
        Show(day, forward ? Recipes.FadeOutLeft(PageTravel) : Recipes.FadeOutRight(PageTravel), forward ? Recipes.FadeLeft(PageTravel) : Recipes.FadeRight(PageTravel));
        Slide(forward ? PageTravel : -PageTravel);
    }

    private void SetView(DateOnly day, bool wantsDay)
    {
        if (_wantsDay == wantsDay && _focus == day)
            return;
        _wantsDay = wantsDay;
        Show(day, Recipes.FadeOut(), Recipes.Fade());
    }

    private void SwitchView(object? sender, RoutedEventArgs e) => SetView(_focus, !_wantsDay);

    private void PageBack(object? sender, RoutedEventArgs e) => Page(-1);

    private void PageForward(object? sender, RoutedEventArgs e) => Page(1);

    private void GoToToday(object? sender, RoutedEventArgs e)
    {
        if (!IsShown(Today))
            Turn(Today);
        _focus = Today;
        Scope.Execute(_ =>
        {
            PrestoAvalonia.ScrollTo(Scroller, NowOffset);
            NowDot.Animate(Recipes.Pulse());
        });
    }

    private void CreateAt(object? sender, TappedEventArgs e)
    {
        var at = e.GetPosition(Hours);
        if (e.Source != Hours || at.X < SchedulePanel.Gutter)
            return;
        var start = Math.Min((int)(SchedulePanel.MinutesIn(at.Y) / 30) * 30, ScheduleEvent.DayLength - 60);
        var item = new ScheduleEvent { Title = "New event", Day = _first.AddDays(Hours.ColumnAt(at.X)), Start = start, Minutes = 60, Hue = 7 };
        _events.Add(item);
        Add(item, Recipes.ScaleIn());
        Arrange();
    }

    private void Open(ScheduleBlock block)
    {
        TitleBox.Text = block.Item.Title;
        WhenText.Text = $"{block.Item.Day.ToLongDateString()}, {ScheduleBlock.Clock(block.Item.Start)} – {ScheduleBlock.Clock(block.Item.End)}";
        _opened = block.Item;
        Details.Open(block);
    }

    private void Rename(object? sender, TextChangedEventArgs e)
    {
        if (_opened is null)
            return;
        _opened.Title = TitleBox.Text ?? "";
        _blocks[_opened].Refresh();
    }

    private void CloseDetails(object? sender, RoutedEventArgs e) => Details.Close();

    private void DeleteOpened(object? sender, RoutedEventArgs e)
    {
        Details.Close();
        if (_opened is { } item)
            Delete(item);
        _opened = null;
    }

    private void Delete(ScheduleEvent item)
    {
        if (!_events.Remove(item))
            return;
        _blocks.Remove(item, out var block);
        Disarm(block!);
        Presence.SetExit(block!, Recipes.ScaleOut());
        Hours.Children.Remove(block!);
        Arrange();
    }

    private void HandleKey(object? sender, KeyEventArgs e)
    {
        var block = (ScheduleBlock)sender!;
        var item = block.Item;
        if (_aim is not null)
            return;
        var resize = e.KeyModifiers == KeyModifiers.Shift;
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Up or Key.Down when resize:
                item.Minutes = ScheduleEvent.SnapLength(item.Minutes + (e.Key == Key.Up ? -ScheduleEvent.Step : ScheduleEvent.Step), item.Start);
                break;
            case Key.Up or Key.Down:
                item.Start = ScheduleEvent.SnapStart(item.Start + (e.Key == Key.Up ? -ScheduleEvent.Step : ScheduleEvent.Step), item.Minutes);
                break;
            case Key.Left or Key.Right:
                var day = item.Day.AddDays(e.Key == Key.Left ? -1 : 1);
                if (IsShown(day))
                    item.Day = day;
                break;
            case Key.Enter:
                Open(block);
                return;
            case Key.Delete:
                Delete(item);
                return;
            default:
                e.Handled = false;
                return;
        }
        block.Refresh();
        Arrange();
    }

    // The week the page opens on is written out, with overlaps to look at; the others are drawn from a seed of their own.
    private void Seed(DateOnly week)
    {
        if (!_seeded.Add(week))
            return;
        if (week == _origin)
        {
            _events.AddRange(Datasets.Schedule.Select(e => new ScheduleEvent { Title = e.Title, Day = On(e.Day), Start = e.Start, Minutes = e.Minutes, Hue = e.Hue }));
            return;
        }
        var random = new Random(week.DayNumber);
        for (var i = 0; i < 11; i++)
        {
            var (title, _, _, minutes, hue) = Datasets.Schedule[random.Next(Datasets.Schedule.Count)];
            _events.Add(new ScheduleEvent { Title = title, Day = On((DayOfWeek)random.Next(1, 6)), Start = random.Next(16, 36) * 30, Minutes = minutes, Hue = hue });
        }

        DateOnly On(DayOfWeek day) => week.AddDays(((int)day - (int)week.DayOfWeek + Week) % Week);
    }
}
