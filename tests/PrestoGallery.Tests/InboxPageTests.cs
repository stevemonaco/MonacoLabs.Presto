using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Logging;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Tests;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class InboxPageTests
{
    private const double Wide = 1000;
    private const double Compact = 400;

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFullSwipeArchivesTheMessageLeavesOneGhostAndShowsTheToast(bool touch)
    {
        var (window, page, inbox) = Show(Wide);
        var message = inbox.Messages[2];

        Swipe(window, Row(page, message), .7, touch);
        Assert.True(SceneHarness.Pump(() => message.Folder == MailFolder.Archive).Result);

        Assert.DoesNotContain(message, inbox.Messages);
        Assert.Null(inbox.Opened);
        Assert.Single(SceneHarness.Ghosts(page));
        Assert.Equal(new InboxViewModel.Notice($"Archive: {message.Mail.Subject}", CanUndo: true), Assert.Single(page.GetControl<ToastHost>("Toasts").Items));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ASwipeTheOtherWaySnoozesAndTheSameSwipeInThatFolderSendsTheMessageBack()
    {
        var (window, page, inbox) = Show(Wide);
        var message = inbox.Messages[2];
        Swipe(window, Row(page, message), -.7);
        Assert.True(SceneHarness.Pump(() => message.Folder == MailFolder.Snoozed).Result);

        inbox.Folder = MailFolder.Snoozed;
        TestFrames.Tick(60);
        Swipe(window, Row(page, message), -.7);

        Assert.True(SceneHarness.Pump(() => message.Folder == MailFolder.Inbox).Result);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void UndoPutsTheMessageBackAtItsFormerIndexFadingIn()
    {
        var (window, page, inbox) = Show(Wide, onUIThread: true);
        var message = inbox.Messages[2];
        Swipe(window, Row(page, message), .7);
        TestFrames.Tick(60);

        Undo(window, page);

        Assert.Equal(2, inbox.Messages.IndexOf(message));
        var row = Row(page, message);
        Assert.True(row.GetVisualParent()!.Opacity < 1);
        TestFrames.Tick(60);
        Assert.Equal(0, SceneHarness.At(row));
        Assert.Empty(page.GetControl<ToastHost>("Toasts").Items);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ARowLeftOpenAndScrolledAwayShowsNoOffsetOnItsReturnNorOnTheItemThatTookItsContainer()
    {
        var (window, page, inbox) = Show(Wide);
        var message = inbox.Messages[2];
        var row = Row(page, message);
        Swipe(window, row, .25);
        TestFrames.Tick(60);
        Assert.Equal(96, SceneHarness.At(row), 1);

        ScrollAway(page);
        Assert.NotSame(message, row.DataContext);
        Assert.All(Rows(page), shown => Assert.Equal(0, SceneHarness.At(shown)));

        Messages(page).Scroll!.Offset = default;
        TestFrames.Tick(2);
        Assert.Equal(0, SceneHarness.At(Row(page, message)));
        Assert.All(Rows(page), shown => Assert.Equal(0, SceneHarness.At(shown)));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AWidePageShowsTheReaderBesideTheList()
    {
        var (window, page, inbox) = Show(Wide);

        SceneHarness.Click(window, Row(page, inbox.Messages[1]));
        TestFrames.Tick(60);

        Assert.Same(inbox.Messages[1], inbox.Opened);
        var list = SceneHarness.Slot(Messages(page), window);
        var reader = SceneHarness.Slot(Reader(page)!, window);
        Assert.Equal(list.Right, reader.X, 1);
        Assert.True(Messages(page).IsEffectivelyEnabled);
        Assert.False(Reader(page)!.GetControl<Button>("Back").IsVisible);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACompactPagePutsTheReaderInPlaceOfTheListAndBackFliesHomeToTheRowAtTheSameOffset(bool reduced)
    {
        using var _ = reduced ? ReducedMotion.On() : null;
        var (window, page, inbox) = Show(Compact);
        Messages(page).Scroll!.Offset = new Vector(0, 4_000);
        TestFrames.Tick(2);
        var message = Rows(page).Select(row => row.DataContext).OfType<MailMessageViewModel>().ElementAt(5);
        var list = SceneHarness.Slot(Messages(page), window);

        SceneHarness.Click(window, Row(page, message));
        TestFrames.Tick(60);
        Assert.Same(message, inbox.Opened);
        Assert.Equal(list, SceneHarness.Slot(Reader(page)!, window));
        Assert.True(Messages(page).IsAttachedToVisualTree());
        Assert.False(Messages(page).IsEffectivelyVisible);

        inbox.CloseCommand.Execute(null);
        TestFrames.Tick();
        var (avatar, subject) = Flood(Row(page, message));
        TestFrames.Tick();
        Assert.Null(Reader(page));
        Assert.Equal(4_000, Messages(page).Scroll!.Offset.Y);
        if (reduced)
        {
            AssertInPlace(page, avatar, subject);
        }
        else
        {
            Assert.True(Drawn(page, AvatarTint).Y < SceneHarness.Slot(avatar, window).Y - 20);
            Assert.True(Drawn(page, SubjectTint).Y < SceneHarness.Slot(subject, window).Y - 20);
        }

        TestFrames.Tick(60);
        AssertAtRest(page, avatar, subject);
        Assert.All(Rows(page), row => Assert.Equal(1, row.GetVisualParent()!.Opacity));
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OpeningAMessageFliesTheAvatarAndSubjectFromTheirRowAndFadesTheRestInAround(bool reduced)
    {
        using var _ = reduced ? ReducedMotion.On() : null;
        var (window, page, inbox) = Show(Wide);

        // The second one opens while the first is still flying, and flies too.
        foreach (var message in new[] { inbox.Messages[2], inbox.Messages[4] })
        {
            SceneHarness.Click(window, Row(page, message));
            var (avatar, subject) = Flood(Reader(page)!);
            var body = Reader(page)!.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == message.Mail.Body);
            (body.Background, body.Foreground) = (new ImmutableSolidColorBrush(BodyTint), new ImmutableSolidColorBrush(BodyTint));
            TestFrames.Tick();

            if (reduced)
            {
                AssertInPlace(page, avatar, subject);
            }
            else
            {
                var divider = SceneHarness.Slot(Messages(page), window).Right;
                Assert.True(Drawn(page, AvatarTint).X < divider);
                Assert.True(Drawn(page, SubjectTint).X < divider);
            }
            Assert.Null(SceneHarness.Extent(page, BodyTint));
            if (message == inbox.Messages[2])
                continue;

            TestFrames.Tick(60);
            AssertAtRest(page, avatar, subject);
            Assert.True(SceneHarness.Near(Drawn(page, BodyTint), SceneHarness.Slot(body, window)));
        }
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ScrollingTheOpenedMessagesRowOutOfSightAndBackStartsNoFlight(bool compact)
    {
        var (window, page, inbox) = Show(compact ? Compact : Wide);
        SceneHarness.Click(window, Row(page, inbox.Messages[1]));
        TestFrames.Tick(60);
        if (compact)
            inbox.CloseCommand.Execute(null);
        // Off the list, whose rows would otherwise tint as they pass under the pointer.
        window.MouseMove(default);
        TestFrames.Tick(60);
        Assert.False(CompositorClock.IsAnimating());

        foreach (var offset in new[] { 40_000, 0 })
        {
            Messages(page).Scroll!.Offset = new Vector(0, offset);
            TestFrames.Tick(2);
            Assert.False(CompositorClock.IsAnimating());
        }
        Assert.NotNull(Row(page, inbox.Messages[1]));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ACompactPageClosedMidFlightEndsAtRest()
    {
        var (window, page, inbox) = Show(Compact);
        SceneHarness.Click(window, Row(page, inbox.Messages[4]));
        TestFrames.Tick(12);
        Assert.True(CompositorClock.IsAnimating());

        SceneHarness.Click(window, Reader(page)!.GetControl<Button>("Back"));
        var (avatar, subject) = Flood(Row(page, inbox.Messages[4]));
        TestFrames.Tick(60);

        Assert.Null(inbox.Opened);
        AssertAtRest(page, avatar, subject);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ACompactPageWidenedWithAMessageOpenShowsItsListAgainWithNoFlight()
    {
        var (window, page, inbox) = Show(Compact);
        SceneHarness.Click(window, Row(page, inbox.Messages[1]));
        TestFrames.Tick(60);

        window.Width = Wide;
        TestFrames.Tick();
        var (_, subject) = Flood(Row(page, inbox.Messages[1]));
        TestFrames.Tick();

        // The list's own reflow slides the row down its column, whereas a flight would come from the side.
        Assert.Equal(SceneHarness.Slot(subject, window).X, Drawn(page, SubjectTint).X, 3.0);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AfterBackOnACompactPageRowsStillSwipeDragAndCloseUp()
    {
        var (window, page, inbox) = Show(Compact);
        var (swiped, dragged, below) = (inbox.Messages[1], inbox.Messages[2], inbox.Messages[4]);
        Swipe(window, Row(page, swiped), .25);
        TestFrames.Tick(60);
        var open = SceneHarness.At(Row(page, swiped));
        inbox.OpenCommand.Execute(inbox.Messages[3]);
        TestFrames.Tick(60);
        inbox.CloseCommand.Execute(null);
        TestFrames.Tick(60);
        Assert.Equal(open, SceneHarness.At(Row(page, swiped)), 1);

        Swipe(window, Row(page, swiped), .7);
        Assert.True(SceneHarness.Pump(() => swiped.Folder == MailFolder.Archive).Result);
        TestFrames.Tick(60);

        var grab = SceneHarness.Center(Avatar(Row(page, dragged)), window);
        SceneHarness.Drag(window, grab, SceneHarness.Center(Folder(page, MailFolder.Projects), window) - grab);
        Assert.True(SceneHarness.Pump(() => dragged.Folder == MailFolder.Projects).Result);
        var avatar = Avatar(Row(page, below));
        SceneHarness.Flood(avatar, AvatarTint);
        TestFrames.Tick();
        Assert.True(Drawn(page, AvatarTint).Y > SceneHarness.Slot(avatar, window).Y + 20);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void EscapeOnAHalfWrittenReplyShakesItAndLeavesItOpenAndDiscardClosesIt(bool reduced)
    {
        using var _ = reduced ? ReducedMotion.On() : null;
        var (window, page, inbox) = Show(Wide);
        var reply = Reply(window, page, inbox);
        var text = reply.GetVisualDescendants().OfType<TextBox>().Single();
        text.Focus();
        window.KeyTextInput("Half a thought");
        Assert.False(CompositorClock.IsAnimating());

        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        TestFrames.Tick();
        Assert.True(CompositorClock.IsAnimating());
        TestFrames.Tick(60);
        Assert.False(CompositorClock.IsAnimating());
        Assert.True(reply.IsOpen);
        Assert.Equal("Half a thought", text.Text);

        SceneHarness.Click(window, Button(reply, "Discard"));
        TestFrames.Tick(60);
        Assert.False(reply.IsOpen);
        Assert.NotNull(inbox.Opened);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheReplyOpensWithItsTextBoxFocused()
    {
        var (window, page, inbox) = Show(Wide);
        Reply(window, page, inbox);

        window.KeyTextInput("On my way");

        Assert.Equal("On my way", inbox.Draft);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void EscapeClosesAnEmptyReplyAndTheNextOneStartsEmptyAndSendsWithAToast()
    {
        var (window, page, inbox) = Show(Wide);
        var reply = Reply(window, page, inbox);
        window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        TestFrames.Tick(60);
        Assert.False(inbox.IsReplying);

        inbox.Draft = "Left from before";
        Reply(window, page, inbox);
        Assert.Equal("", inbox.Draft);
        Assert.False(Button(reply, "Send").IsEnabled);
        inbox.Draft = "On my way";
        SceneHarness.Click(window, Button(reply, "Send"));
        TestFrames.Tick(60);

        Assert.False(reply.IsOpen);
        var toasts = page.GetControl<ToastHost>("Toasts");
        Assert.Equal(new InboxViewModel.Notice($"Reply sent to {inbox.Opened!.Mail.Sender}", CanUndo: false), Assert.Single(toasts.Items));
        Assert.False(Button(toasts, "Undo").IsVisible);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void UnderReducedMotionASwipeStillArchivesAndTheRowFadesWithoutCollapsing()
    {
        using var reduced = ReducedMotion.On();
        var (window, page, inbox) = Show(Wide, onUIThread: true);
        var message = inbox.Messages[2];

        Swipe(window, Row(page, message), .7);

        Assert.Equal(MailFolder.Archive, message.Folder);
        TestFrames.Tick(4);
        var ghost = Assert.Single(SceneHarness.Ghosts(page)).GetVisualDescendants().OfType<Image>().Single();
        Assert.InRange(ghost.Opacity, 0, .99);
        Assert.Equal(1, Convert.ToDouble(PrestoAvalonia.Get(ghost, "ScaleY") ?? 1));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AFolderOpensAtItsNewestMessageWhereverTheLastOneWasScrolledTo()
    {
        var (window, page, inbox) = Show(Wide);
        Messages(page).Scroll!.Offset = new Vector(0, 1_000);
        TestFrames.Tick(2);

        inbox.Folder = MailFolder.Projects;
        TestFrames.Tick(60);

        Assert.All(inbox.Messages, message => Assert.Equal(MailFolder.Projects, message.Folder));
        Assert.Equal(0, Messages(page).Scroll!.Offset.Y, 1);
        Assert.Equal(0, SceneHarness.At(Row(page, inbox.Messages[0])));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void EnterOpensTheRowTheArrowKeysSelected()
    {
        var (window, page, inbox) = Show(Wide);
        Messages(page).ContainerFromIndex(0)!.Focus();

        window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
        Assert.Null(inbox.Opened);
        window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);

        Assert.Same(inbox.Messages[1], inbox.Opened);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ATouchThatMovesFirstOnAnAvatarScrollsTheListAndMovesNoMessage()
    {
        var (window, page, inbox) = Show(Compact);
        var count = inbox.Messages.Count;
        // Avalonia fits the fling to wall-clock input timestamps, which can throw the list back up under load.
        Assert.IsType<ScrollViewer>(Messages(page).Scroll).IsScrollInertiaEnabled = false;

        SceneHarness.Drag(window, SceneHarness.Center(Avatar(Row(page, inbox.Messages[5])), window), new Vector(0, -200), touch: true);
        TestFrames.Tick(60);

        Assert.True(Messages(page).Scroll!.Offset.Y > 150);
        Assert.Equal(count, inbox.Messages.Count);
        Assert.Null(Carried(page));
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(Wide, false)]
    [InlineData(Wide, true)]
    [InlineData(Compact, false)]
    [InlineData(Compact, true)]
    public void AnAvatarDraggedToAFolderFilesItsMessageThereAndUndoReturnsIt(double width, bool touch)
    {
        var (window, page, inbox) = Show(width);
        var message = inbox.Messages[1];
        var grab = SceneHarness.Center(Avatar(Row(page, message)), window);
        var folder = Folder(page, MailFolder.Projects);

        SceneHarness.Drag(window, grab, SceneHarness.Center(folder, window) - grab, touch, rest: touch ? 30 : 0);
        Assert.True(SceneHarness.Pump(() => message.Folder == MailFolder.Projects).Result);

        Assert.Single(SceneHarness.Ghosts(page));
        Assert.Null(Carried(page));
        Assert.DoesNotContain(":dragover", folder.Classes);
        TestFrames.Tick(60);
        Undo(window, page);
        Assert.Equal(1, inbox.Messages.IndexOf(message));
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMouseDragSidewaysFromAnAvatarCarriesItNotTheRowAndAMissFadesItWhereItIsAndEscapeSpringsItHome(bool escape)
    {
        var (window, page, inbox) = Show(Wide);
        var (message, count) = (inbox.Messages[2], inbox.Messages.Count);
        var row = Row(page, message);
        var grab = SceneHarness.Center(row.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "Avatar"), window);

        window.MouseDown(grab, MouseButton.Left);
        for (var x = 20; x <= 400; x += 20)
        {
            window.MouseMove(grab + new Vector(x, 0));
            TestFrames.Tick();
        }
        var carried = Carried(page)!;
        Assert.Same(message, carried.Children[0].DataContext);
        Assert.Equal(grab + new Vector(400, 0), SceneHarness.Center(carried, window));
        Assert.Equal(0, SceneHarness.At(row));

        if (escape)
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        window.MouseUp(grab + new Vector(400, 0), MouseButton.Left);
        TestFrames.Tick(6);
        if (escape)
        {
            Assert.InRange(SceneHarness.At(carried), 1, 399);
        }
        else
        {
            Assert.Equal(grab + new Vector(400, 0), SceneHarness.Center(carried, window));
            Assert.InRange(carried.Opacity, 0, .99);
        }
        TestFrames.Tick(120);

        Assert.Null(Carried(page));
        Assert.Equal(count, inbox.Messages.Count);
        Assert.Empty(inbox.Picked);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AnAvatarWhoseRowIsScrolledAwayMidDragStillFilesItsMessage()
    {
        var (window, page, inbox) = Show(Wide);
        var message = inbox.Messages[2];
        var row = Row(page, message);
        var grab = SceneHarness.Center(Avatar(row), window);
        window.MouseDown(grab, MouseButton.Left);
        window.MouseMove(grab + new Vector(30, 30));
        TestFrames.Tick(4);

        ScrollAway(page);
        Assert.NotSame(message, row.DataContext);
        var folder = SceneHarness.Center(Folder(page, MailFolder.Projects), window);
        window.MouseMove(folder);
        TestFrames.Tick(4);
        Assert.NotNull(Carried(page));
        window.MouseUp(folder, MouseButton.Left);

        Assert.True(SceneHarness.Pump(() => message.Folder == MailFolder.Projects).Result);
        Assert.Null(Carried(page));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ATouchSwipeThatStartsOnAnAvatarSwipesItsRow()
    {
        var (window, page, inbox) = Show(Compact);
        var message = inbox.Messages[2];
        var row = Row(page, message);

        SceneHarness.Drag(window, SceneHarness.Center(Avatar(row), window), new Vector(row.Bounds.Width * .7, 0), touch: true);

        Assert.True(SceneHarness.Pump(() => message.Folder == MailFolder.Archive).Result);
        Assert.Empty(inbox.Picked);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ARightClickOnAnAvatarOpensItsRowsActions()
    {
        var (window, page, inbox) = Show(Wide);
        var row = Row(page, inbox.Messages[2]);
        var avatar = SceneHarness.Center(Avatar(row), window);

        window.MouseDown(avatar, MouseButton.Right);
        window.MouseUp(avatar, MouseButton.Right);
        TestFrames.Tick(60);

        Assert.NotEqual(0, SceneHarness.At(row));
        Assert.Empty(inbox.Picked);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ArchivingThePickedMessagesLeavesOutwardFromTheLastOnePickedAndUndoRestoresTheOrder(bool reduced)
    {
        using var _ = reduced ? ReducedMotion.On() : null;
        var (window, page, inbox) = Show(Wide, onUIThread: true);
        MailMessageViewModel[] before = [.. inbox.Messages];
        // The containers have shown other messages by the time they are archived.
        Messages(page).Scroll!.Offset = new Vector(0, 40_000);
        TestFrames.Tick(2);
        Messages(page).Scroll!.Offset = default;
        TestFrames.Tick(60);

        Pick(window, page, before[0]);
        foreach (var i in new[] { 1, 2, 4, 5, 6, 3 })
            SceneHarness.Click(window, Row(page, before[i]));
        Assert.Null(inbox.Opened);
        SceneHarness.Click(window, page.GetControl<Button>("ArchivePicked"));

        Assert.Equal(new[] { 3, 2, 1, 0, 1, 2, 3 }.Select(away => away * Recipes.Tokens.StaggerStep),
            SceneHarness.GhostDelays<MailMessageViewModel>(page).OrderBy(ghost => Array.IndexOf(before, ghost.Key)).Select(ghost => ghost.Value));
        Assert.Empty(inbox.Picked);
        TestFrames.Tick(60);
        Undo(window, page);
        Assert.Equal(before, inbox.Messages);
        TestFrames.Tick(60);

        // One row alone starts at once, with the rows the last archive started from long gone.
        Swipe(window, Row(page, before[2]), .7);
        Assert.True(SceneHarness.Pump(() => before[2].Folder == MailFolder.Archive).Result);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void PickedMessagesOutOfSightAreArchivedWithNoGhost()
    {
        var (window, page, inbox) = Show(Wide);
        var message = inbox.Messages[0];
        Pick(window, page, message);
        ScrollAway(page);

        SceneHarness.Click(window, page.GetControl<Button>("ArchivePicked"));

        Assert.Equal(MailFolder.Archive, message.Folder);
        Assert.Empty(SceneHarness.Ghosts(page));
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void PickingAFolderFromTheMenuOpensItOrFilesThePickedMessagesWhileTheItemsLeaveInTurn(bool move)
    {
        var (window, page, inbox) = Show(Compact);
        var message = inbox.Messages[0];
        if (move)
            Pick(window, page, message);
        var menu = page.GetControl<Button>("FolderMenu");
        var flyout = (PopupFlyoutBase)menu.Flyout!;
        SceneHarness.Click(window, menu);
        TestFrames.Tick(60);

        var presenter = flyout.Popup.Child!;
        var items = presenter.GetVisualDescendants().OfType<MenuItem>().ToList();
        SceneHarness.Click(window, items[(int)MailFolder.Projects]);
        Assert.Equal(move ? MailFolder.Inbox : MailFolder.Projects, inbox.Folder);
        Assert.Equal(move ? MailFolder.Projects : MailFolder.Inbox, message.Folder);
        TestFrames.Tick(4);
        Assert.True(flyout.IsOpen);
        Assert.Equal(1, presenter.Opacity);
        Assert.True(items[0].Opacity < items[^1].Opacity);

        TestFrames.Tick(60);
        Assert.False(flyout.IsOpen);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheBusySwitchStallsTheUIThreadUntilItIsTurnedOffOrThePageLeaves()
    {
        var (window, page, _) = Show(Wide);
        TestFrames.Tick(60);
        Assert.False(Presto.Engine.IsRunning);
        var busy = page.GetControl<ToggleSwitch>("Busy");

        busy.IsChecked = true;
        var clock = Stopwatch.StartNew();
        TestFrames.Tick(30);
        Assert.True(clock.ElapsedMilliseconds >= 240);
        busy.IsChecked = false;
        TestFrames.Tick(60);
        Assert.False(Presto.Engine.IsRunning);

        busy.IsChecked = true;
        Assert.True(Presto.Engine.IsRunning);
        window.Content = null;
        TestFrames.Tick(2);
        Assert.False(Presto.Engine.IsRunning);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheRowsArriveLeaveAndTintOnTheRenderThreadWithNoFallbackLogged()
    {
        using var warnings = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var (window, page, inbox) = Show(Wide);
        TestFrames.Tick(60);

        window.MouseMove(SceneHarness.Center(Row(page, inbox.Messages[4]), window));
        TestFrames.Tick(2);
        Assert.True(CompositorClock.IsAnimating());
        TestFrames.Tick(60);

        Swipe(window, Row(page, inbox.Messages[2]), .7);
        Assert.True(SceneHarness.Pump(() => SceneHarness.Ghosts(page).Any()).Result);
        var ghost = Assert.Single(SceneHarness.Ghosts(page)).GetVisualDescendants().OfType<Image>().Single();
        Assert.Empty(Presto.GetAnimations(ghost));
        Assert.True(CompositorClock.IsAnimating());
        TestFrames.Tick(60);
        Assert.Empty(SceneHarness.Ghosts(page));
        Undo(window, page);
        TestFrames.Tick(60);

        Assert.Empty(warnings.Entries);
        SceneHarness.Close(window);
    }

    // On the UI thread an arrival can be read off the control it plays on.
    private static (Window Window, InboxPage Page, InboxViewModel Inbox) Show(double width, bool onUIThread = false)
    {
        var page = new InboxPage();
        if (onUIThread)
            PrestoAvalonia.SetThread(page, AnimationThread.UIThread);
        var window = SceneHarness.Show(page, width, 800, frames: 2);
        return (window, page, (InboxViewModel)page.DataContext!);
    }

    private static readonly Color AvatarTint = SceneHarness.Tint(0);
    private static readonly Color SubjectTint = SceneHarness.Tint(1);
    private static readonly Color BodyTint = SceneHarness.Tint(2);

    // Gives what flies in a row or the reader a color of its own, so a frame shows where it is drawn.
    private static (Border Avatar, TextBlock Subject) Flood(Control view)
    {
        var flies = view.GetVisualDescendants().OfType<Control>().Where(control => control.Classes.Contains("flies")).ToList();
        var (avatar, subject) = (flies.OfType<Border>().Single(), flies.OfType<TextBlock>().Single());
        avatar.CornerRadius = default;
        SceneHarness.Flood(avatar, AvatarTint);
        subject.Background = subject.Foreground = new ImmutableSolidColorBrush(SubjectTint);
        return (avatar, subject);
    }

    private static Rect Drawn(InboxPage page, Color tint) => Assert.NotNull(SceneHarness.Extent(page, tint));

    private static void AssertAtRest(InboxPage page, Border avatar, TextBlock subject)
    {
        Assert.False(CompositorClock.IsAnimating());
        AssertInPlace(page, avatar, subject);
    }

    private static void AssertInPlace(InboxPage page, Border avatar, TextBlock subject)
    {
        var window = TopLevel.GetTopLevel(page)!;
        Assert.True(SceneHarness.Near(Drawn(page, AvatarTint), SceneHarness.Slot(avatar, window)));
        Assert.True(SceneHarness.Near(Drawn(page, SubjectTint), SceneHarness.Slot(subject, window)));
    }

    private static Modal Reply(Window window, InboxPage page, InboxViewModel inbox)
    {
        inbox.OpenCommand.Execute(inbox.Messages[1]);
        TestFrames.Tick(60);
        SceneHarness.Click(window, Reader(page)!.GetControl<Button>("Reply"));
        TestFrames.Tick(60);
        var reply = page.GetControl<Modal>("ReplyModal");
        Assert.True(reply.IsOpen);
        return reply;
    }

    private static Button Button(Control view, string content) =>
        view.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, content));

    private static ListBox Messages(InboxPage page) => page.GetControl<ListBox>("Messages");

    private static InboxReader? Reader(InboxPage page) => page.GetVisualDescendants().OfType<InboxReader>().SingleOrDefault();

    private static IEnumerable<Border> Rows(InboxPage page) =>
        Messages(page).GetVisualDescendants().OfType<Border>().Where(border => border.Classes.Contains("mail") && border.IsEffectivelyVisible);

    private static Border Row(InboxPage page, MailMessageViewModel message) => Rows(page).Single(row => row.DataContext == message);

    private static Border Avatar(Border row) =>
        row.GetVisualDescendants().OfType<Border>().Single(border => border.Classes.Contains("avatar"));

    private static void Pick(Window window, InboxPage page, MailMessageViewModel message)
    {
        SceneHarness.Click(window, Avatar(Row(page, message)));
        Assert.True(message.IsPicked);
        Assert.Null(((InboxViewModel)page.DataContext!).Opened);
    }

    private static void Undo(Window window, InboxPage page) =>
        SceneHarness.Click(window, Button(page.GetControl<ToastHost>("Toasts"), "Undo"));

    // The panel keeps its last focused row realized, so the focus has to move on before the top rows are recycled.
    private static void ScrollAway(InboxPage page)
    {
        Messages(page).ContainerFromIndex(4)!.Focus();
        Messages(page).Scroll!.Offset = new Vector(0, 40_000);
        TestFrames.Tick(2);
    }

    // The overlay holds the exit ghosts too, whose hosts hold a Canvas.
    private static Canvas? Carried(InboxPage page) => SceneHarness.Ghosts(page).SingleOrDefault(host => host.Children is [Decorator]);

    private static Border Folder(InboxPage page, MailFolder folder) => page.GetControl<ListBox>("Folders").GetVisualDescendants()
        .OfType<Border>().Single(border => border.Classes.Contains("folder") && border.DataContext is MailFolder shown && shown == folder);

    private static void Swipe(Window window, Border row, double by, bool touch = false) =>
        SceneHarness.Drag(window, SceneHarness.Center(row, window), new Vector(row.Bounds.Width * by, 0), touch);
}
