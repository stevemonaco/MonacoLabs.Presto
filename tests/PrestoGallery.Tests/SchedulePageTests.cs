using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Tests;
using PrestoGallery.Showcase;
using PrestoGallery.Showcase.Pages;
using PrestoGallery.ViewModels;
using PrestoGallery.Views;

namespace PrestoGallery.Tests;

public sealed class SchedulePageTests
{
    private const double Hour = SchedulePanel.HourHeight;

    private DateTime _now = new(2026, 12, 9, 10, 20, 0);

    [AvaloniaFact]
    public async Task ADraggedEventLandsOnTheNearestQuarterHour()
    {
        var (window, page) = await Show();
        var block = Block(page, "Call the printer");
        var start = block.Item.Start;

        SceneHarness.Drag(window, Grab(block, window), new Vector(0, Hour + 5));
        await SceneHarness.Settle();

        Assert.Equal(start + 60, block.Item.Start);
        AssertDrawnInSlot(block, window);
        Assert.Equal(0, block.ZIndex);
        Assert.Empty(Hours(page).Children.OfType<Rectangle>());
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task NeighborsMakeRoomBeforeTheDropAndEaseIntoIt()
    {
        var (window, page) = await Show();
        var block = Block(page, "Call the printer");
        var lunch = Block(page, "Team lunch");
        var width = lunch.Bounds.Width;
        var grab = Grab(block, window);

        window.MouseDown(grab, MouseButton.Left);
        window.MouseMove(grab + new Vector(0, 20));
        TestFrames.Tick();
        window.MouseMove(grab + new Vector(0, Hour * 1.25));
        TestFrames.Tick(2);

        Assert.Equal(660, block.Item.Start);
        Assert.InRange(lunch.Bounds.Width, width * .4, width * .6);
        Assert.True(Drawn(lunch).Width > lunch.Bounds.Width + 8, "the neighbor jumped to its new width");
        var target = Assert.Single(Hours(page).Children.OfType<Rectangle>());
        Assert.Equal(735, SchedulePanel.GetSlot(target).Start);

        window.MouseUp(grab + new Vector(0, Hour * 1.25), MouseButton.Left);
        await SceneHarness.Settle();
        Assert.Equal(735, block.Item.Start);
        AssertDrawnInSlot(block, window);
        AssertDrawnInSlot(lunch, window);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task ADragAcrossTheWeekChangesTheDay()
    {
        var (window, page) = await Show();
        var block = Block(page, "Call the printer");
        var day = block.Item.Day;
        var column = (Hours(page).Bounds.Width - SchedulePanel.Gutter) / 7;

        SceneHarness.Drag(window, Grab(block, window), new Vector(column, 0));
        await SceneHarness.Settle();

        Assert.Equal(day.AddDays(1), block.Item.Day);
        AssertDrawnInSlot(block, window);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task EscapePutsTheEventBack()
    {
        var (window, page) = await Show();
        var block = Block(page, "Call the printer");
        var before = (block.Item.Day, block.Item.Start, block.Bounds);
        var grab = Grab(block, window);

        window.MouseDown(grab, MouseButton.Left);
        window.MouseMove(grab + new Vector(0, 20));
        TestFrames.Tick();
        window.MouseMove(grab + new Vector(0, Hour * 2));
        TestFrames.Tick(2);
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        window.MouseUp(grab + new Vector(0, Hour * 2), MouseButton.Left);
        await SceneHarness.Settle();

        Assert.Equal(before, (block.Item.Day, block.Item.Start, block.Bounds));
        AssertDrawnInSlot(block, window);
        Assert.Empty(Hours(page).Children.OfType<Rectangle>());
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task TheGripResizesInStepsAndTwiceInARow()
    {
        var (window, page) = await Show();
        var block = Block(page, "Call the printer");

        foreach (var expected in new[] { 75, 105 })
        {
            SceneHarness.Drag(window, SceneHarness.Center(block.Grip, window), new Vector(0, (Hour / 2) + 3));
            await SceneHarness.Settle();
            Assert.Equal(expected, block.Item.Minutes);
            Assert.Equal(SchedulePanel.TopOf(expected) - 2, block.Bounds.Height, 1);
        }
        Assert.Equal(660, block.Item.Start);

        SceneHarness.Drag(window, SceneHarness.Center(block.Grip, window), new Vector(0, -Hour * 3));
        await SceneHarness.Settle();
        Assert.Equal(ScheduleEvent.Shortest, block.Item.Minutes);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task ATapOnAFreeSlotAddsAnEventThere()
    {
        var (window, page) = await Show();
        var count = page.Events.Count;
        var hours = Hours(page);
        var column = (hours.Bounds.Width - SchedulePanel.Gutter) / 7;
        var at = hours.TranslatePoint(new Point(SchedulePanel.Gutter + (column * 5.5), Hour * 9.7), window)!.Value;

        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        await SceneHarness.Settle();

        Assert.Equal(count + 1, page.Events.Count);
        var added = page.Events[^1];
        Assert.Equal((FirstShown(page).AddDays(5), 570, 60), (added.Day, added.Start, added.Minutes));
        AssertDrawnInSlot(Block(page, "New event"), window);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task ATapOpensTheDetailsWhereTheEventIsRenamedAndDeleted()
    {
        var (window, page) = await Show();
        var block = Block(page, "Call the printer");
        var details = page.GetControl<Modal>("Details");
        var focus = Block(page, "Focus time");
        var narrow = focus.Bounds.Width;

        SceneHarness.Click(window, block);
        Assert.True(details.IsOpen);
        page.GetControl<TextBox>("TitleBox").Text = "Call the framer";
        TestFrames.Tick();
        Assert.Equal("Call the framer", block.Item.Title);
        await SceneHarness.Settle();

        SceneHarness.Click(window, page.GetControl<Button>("DeleteButton"));
        await SceneHarness.Settle();

        Assert.False(details.IsOpen);
        Assert.DoesNotContain(block.Item, page.Events);
        Assert.Null(block.Parent);
        Assert.True(focus.Bounds.Width > narrow * 1.8, "the neighbor did not take the room back");
        AssertDrawnInSlot(focus, window);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task ADragDoesNotOpenTheDetails()
    {
        var (window, page) = await Show();

        SceneHarness.Drag(window, Grab(Block(page, "Call the printer"), window), new Vector(0, 8));
        await SceneHarness.Settle();

        Assert.False(page.GetControl<Modal>("Details").IsOpen);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task TheDayViewKeepsTheDaysBlocksAndTheWeekBringsTheOthersBack()
    {
        var (window, page) = await Show();
        var shown = Blocks(page).Count;
        var block = Block(page, "Call the printer");
        var width = block.Bounds.Width;
        var viewSwitch = page.GetControl<Button>("ViewSwitch");

        SceneHarness.Click(window, viewSwitch);
        Assert.Same(block, Block(page, "Call the printer"));
        Assert.All(Blocks(page), other => Assert.Equal(DateOnly.FromDateTime(_now), other.Item.Day));
        Assert.True(block.Bounds.Width > width * 5);
        Assert.True(Drawn(block).Width < block.Bounds.Width * .9, "the block jumped to its new width");

        SceneHarness.Click(window, viewSwitch);
        await SceneHarness.Settle();
        Assert.Equal(shown, Blocks(page).Count);
        AssertDrawnInSlot(block, window);
        Assert.Empty(SceneHarness.Ghosts(block));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task PagingAwayAndTodayComeBackToTheSameEvents()
    {
        var (window, page) = await Show();
        var block = Block(page, "Call the printer");
        var line = page.GetControl<Panel>("NowLine");

        for (var i = 0; i < 3; i++)
            SceneHarness.Click(window, page.GetControl<Button>("Next"));
        await SceneHarness.Settle();
        Assert.Null(block.Parent);
        Assert.False(line.IsVisible);

        var scroller = page.GetControl<ScrollViewer>("Scroller");
        scroller.Offset = default;
        SceneHarness.Click(window, page.GetControl<Button>("TodayButton"));
        await SceneHarness.Settle();
        Assert.Same(block, Block(page, "Call the printer"));
        Assert.True(line.IsVisible);
        Assert.True(scroller.Offset.Y > Hour * 5);

        SceneHarness.Drag(window, Grab(block, window), new Vector(0, Hour));
        await SceneHarness.Settle();
        Assert.Equal(720, block.Item.Start);
        AssertDrawnInSlot(block, window);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData("Previous")]
    [InlineData("Next")]
    public async Task PagingSlidesTheEventsInAndLandsThemInTheirColumns(string button)
    {
        var (window, page) = await Show();

        SceneHarness.Click(window, page.GetControl<Button>(button));
        Assert.All(Blocks(page), block => Assert.NotEqual(0, SceneHarness.At(block)));
        await SceneHarness.Settle();

        Assert.All(Blocks(page), block => AssertDrawnInSlot(block, window));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task AnEventGrabbedWhileThePageSlidesInLandsInItsColumn()
    {
        var (window, page) = await Show();
        SceneHarness.Click(window, page.GetControl<Button>("Previous"));
        SceneHarness.Click(window, page.GetControl<Button>("Next"));
        TestFrames.Tick(3);
        var block = Block(page, "Call the printer");
        var day = block.Item.Day;

        SceneHarness.Drag(window, Grab(block, window), new Vector(0, Hour));
        await SceneHarness.Settle();

        Assert.Equal((day, 720), (block.Item.Day, block.Item.Start));
        Assert.All(Blocks(page), other => AssertDrawnInSlot(other, window));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task TheKeyboardMovesResizesOpensAndDeletes()
    {
        var (window, page) = await Show();
        var block = Block(page, "Call the printer");
        var item = block.Item;
        var day = item.Day;
        block.Focus();

        Press(window, Key.Down);
        Press(window, Key.Right);
        Press(window, Key.Down, RawInputModifiers.Shift);
        Assert.Equal((day.AddDays(1), 675, 60), (item.Day, item.Start, item.Minutes));

        Press(window, Key.Enter);
        Assert.True(page.GetControl<Modal>("Details").IsOpen);
        Press(window, Key.Escape);
        await SceneHarness.Settle();
        Assert.True(block.IsFocused);

        Press(window, Key.Delete);
        Assert.DoesNotContain(item, page.Events);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task AFocusedEventKeepsTheFocusWhenItIsDropped()
    {
        var (window, page) = await Show();
        var block = Block(page, "Call the printer");

        SceneHarness.Drag(window, Grab(block, window), new Vector(0, Hour));
        await SceneHarness.Settle();

        Assert.True(block.IsFocused);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task ANarrowPageShowsOneDay()
    {
        var (window, page) = await Show(380);

        Assert.Equal(1, Hours(page).Columns);
        Assert.False(page.GetControl<Button>("ViewSwitch").IsVisible);
        Assert.All(Blocks(page), block => Assert.Equal(DateOnly.FromDateTime(_now), block.Item.Day));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task ATouchThatMovesAtOnceScrollsTheGrid()
    {
        var (window, page) = await Show(380);
        var block = Block(page, "Call the printer");
        var scroller = page.GetControl<ScrollViewer>("Scroller");
        var offset = scroller.Offset.Y;

        SceneHarness.Drag(window, Grab(block, window), new Vector(0, 80), touch: true);
        await SceneHarness.Settle();
        Assert.Equal(660, block.Item.Start);
        Assert.NotEqual(offset, scroller.Offset.Y);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task ATouchThatRestsFirstDragsTheEvent()
    {
        var (window, page) = await Show(380);
        var block = Block(page, "Call the printer");

        SceneHarness.Drag(window, Grab(block, window), new Vector(0, Hour), touch: true, rest: 30);
        await SceneHarness.Settle();
        Assert.Equal(720, block.Item.Start);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task UnderReducedMotionNeighborsLandAtOnce()
    {
        using var _ = ReducedMotion.On();
        var (window, page) = await Show();
        var block = Block(page, "Call the printer");
        block.Focus();

        Press(window, Key.Right);

        AssertDrawnInSlot(block, window);
        AssertDrawnInSlot(Block(page, "Focus time"), window);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task APageShownAgainMidDragStartsClean()
    {
        var (window, page) = await Show();
        var block = Block(page, "Call the printer");
        var grab = Grab(block, window);
        window.MouseDown(grab, MouseButton.Left);
        window.MouseMove(grab + new Vector(0, 20));
        TestFrames.Tick();
        window.MouseMove(grab + new Vector(0, Hour * 2));
        TestFrames.Tick(2);

        window.Content = null;
        window.MouseUp(grab, MouseButton.Left);
        TestFrames.Tick();
        window.Content = page;
        await SceneHarness.Settle();

        Assert.Empty(Hours(page).Children.OfType<Rectangle>());
        Assert.Equal(660, block.Item.Start);
        AssertDrawnInSlot(block, window);
        SceneHarness.Drag(window, Grab(block, window), new Vector(0, Hour));
        await SceneHarness.Settle();
        Assert.Equal(720, block.Item.Start);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task LeavingForAPageAsTallAsItsContentAfterPagingDoesNotBreakTheLayout()
    {
        TestFrames.Install();
        var gallery = new MainViewModel();
        var pages = gallery.Sections.SelectMany(section => section.Pages).ToList();
        var window = SceneHarness.Show(new MainView { DataContext = gallery }, 1400, 900);
        gallery.SelectedPage = pages.First(page => page.Title == "Schedule");
        await SceneHarness.Settle();
        SceneHarness.Click(window, Assert.IsType<SchedulePage>(gallery.CurrentPage).GetControl<Button>("Next"));
        TestFrames.Tick();

        gallery.SelectedPage = pages.First(page => page.Title == "Color spaces");
        await SceneHarness.Settle();

        Assert.IsType<PrestoGallery.Builder.ColorSpacesPage>(gallery.CurrentPage);
        SceneHarness.Close(window);
    }

    private async Task<(Window Window, SchedulePage Page)> Show(double width = 1000)
    {
        var page = new SchedulePage(() => _now);
        var window = SceneHarness.Show(page, width, 800);
        await SceneHarness.Settle();
        return (window, page);
    }

    private static void Press(Window window, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPress(key, modifiers, PhysicalKey.None, null);
        TestFrames.Tick();
    }

    private static SchedulePanel Hours(SchedulePage page) => page.GetControl<SchedulePanel>("Hours");

    private static List<ScheduleBlock> Blocks(SchedulePage page) => [.. Hours(page).Children.OfType<ScheduleBlock>()];

    private static List<ScheduleBlock> Blocks(ScheduleBlock block) => [.. ((Panel)block.Parent!).Children.OfType<ScheduleBlock>()];

    // Titles repeat over the week, so the one on the day the clock tells comes first.
    private ScheduleBlock Block(SchedulePage page, string title) =>
        Blocks(page).Where(block => block.Item.Title == title).OrderByDescending(block => block.Item.Day == DateOnly.FromDateTime(_now)).First();

    private static DateOnly FirstShown(SchedulePage page) => Blocks(page).Min(block => block.Item.Day);

    private static Point Grab(ScheduleBlock block, Window window) => block.TranslatePoint(new Point(block.Bounds.Width / 2, 10), window)!.Value;

    private static Rect Drawn(ScheduleBlock block)
    {
        SceneHarness.Flood(block, SceneHarness.Tint(Blocks(block).IndexOf(block)));
        TestFrames.Tick();
        var box = SceneHarness.Extent(block, SceneHarness.CardColor(block));
        Assert.NotNull(box);
        return box.Value;
    }

    private static void AssertDrawnInSlot(ScheduleBlock block, Window window)
    {
        Assert.Equal(SchedulePanel.TopOf(SchedulePanel.GetSlot(block).Start), block.Bounds.Y, 1);
        var (drawn, slot) = (Drawn(block), SceneHarness.Slot(block, window));
        Assert.True(SceneHarness.Near(drawn, slot), $"{block.Item.Title} is drawn at {drawn} and its slot is {slot}");
    }
}
