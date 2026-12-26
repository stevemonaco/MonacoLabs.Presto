using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Lottie;
using MonacoLabs.Presto.Tests;
using PrestoGallery.Pages;
using PrestoGallery.Showcase;

namespace PrestoGallery.Tests;

/// <summary>The reference pages whose targets are real controls: they animate, stay clickable and revert on detach.</summary>
public sealed class ReferencePagesTests
{
    [AvaloniaFact]
    public void AnimationBasicsRunsAndReverts() => Smoke(new AnimationBasicsPage(), "LikeButton");

    [AvaloniaFact]
    public void ValueTypesRunsAndReverts() => Smoke(new ValueTypesPage(), "NumberButton");

    [AvaloniaFact]
    public void KeyframesRunsAndReverts() => Smoke(new KeyframesPage(), "ArrayToggle");

    [AvaloniaFact]
    public void PlaybackSettingsRunsAndReverts() => Smoke(new PlaybackSettingsPage(), "ClickButton");

    [AvaloniaFact]
    public void ControlsRunsAndReverts() => Smoke(new ControlsPage(), "ClickButton", play: true);

    [AvaloniaFact]
    public void CallbacksRunsAndReverts() => Smoke(new CallbacksPage(), "ClickButton", play: true);

    [AvaloniaFact]
    public void TimelineRunsAndReverts() => Smoke(new TimelinePage(), "AbsoluteButton", play: true);

    [AvaloniaFact]
    public void LayoutShufflesAndCloses()
    {
        var page = new LayoutPage();
        var window = SceneHarness.Show(page, 900, 900);
        SceneHarness.Click(window, Button(page, "Shuffle"));
        TestFrames.Tick(60);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheFlexAndWrapPanelsReflowUnderTheirControls()
    {
        var page = new LayoutPage();
        var window = SceneHarness.Show(page, 900, 1400);
        var (tags, tiles) = (page.GetControl<FlexPanel>("Tags"), page.GetControl<WrapPanel>("Tiles"));
        var frame = page.GetControl<Border>("FlexFrame");
        var count = tags.Children.Count;

        SceneHarness.Click(window, Button(page, "Add tag"));
        page.GetControl<ComboBox>("JustifyBox").SelectedItem = FlexJustifyContent.SpaceEvenly;
        page.GetControl<ComboBox>("AlignmentBox").SelectedItem = WrapPanelItemsAlignment.StretchAll;
        page.GetControl<ToggleSwitch>("GrowTag").IsChecked = true;
        SceneHarness.Click(window, Button(page, "Resize panels"));
        TestFrames.Tick(60);

        Assert.Equal(count + 1, tags.Children.Count);
        Assert.Equal(FlexJustifyContent.SpaceEvenly, tags.JustifyContent);
        Assert.Equal(WrapPanelItemsAlignment.StretchAll, tiles.ItemsAlignment);
        Assert.Equal(1, Flex.GetGrow(tags.Children[0]));
        Assert.Equal(300, frame.MaxWidth);
        Assert.Equal(frame.Bounds.Width - frame.Padding.Left - frame.Padding.Right - 2, tags.Bounds.Width, 1);
        Assert.Equal(tiles.Bounds.Width, tiles.Children[0].Bounds.Width + tiles.Children[1].Bounds.Width + tiles.ItemSpacing, 1);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheFaqCardEasesOpenToItsNaturalHeightWithoutRewrappingTheAnswer()
    {
        var page = new LayoutPage();
        var window = SceneHarness.Show(page, 900, 1200);
        var faq = page.GetControl<Border>("Faq");
        var answer = page.GetControl<TextBlock>("FaqAnswer");
        var closed = faq.Bounds.Height;

        SceneHarness.Click(window, page.GetControl<ToggleButton>("FaqToggle"));
        TestFrames.Tick(4);
        var midFlight = faq.Bounds.Height;
        var answerMidFlight = answer.Bounds.Size;

        TestFrames.Tick(40);
        var open = faq.Child!.Bounds.Height + faq.Padding.Top + faq.Padding.Bottom;
        Assert.Equal(open, faq.Bounds.Height, 6);
        Assert.InRange(midFlight, closed + 1, open - 1);
        Assert.Equal(answerMidFlight, answer.Bounds.Size);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void NextViewSwapsThePanelThroughAGhostAndEndsAtTheNewViewsSize()
    {
        var page = new LayoutPage();
        var window = SceneHarness.Show(page, 900, 1200);
        var host = page.GetControl<Border>("SwapHost");
        var before = host.Bounds.Size;

        SceneHarness.Click(window, Button(page, "Next view"));
        var midFlight = host.Bounds.Size;
        Assert.NotEmpty(OverlayLayer.GetOverlayLayer(host)!.Children.OfType<Canvas>());

        TestFrames.Tick(60);
        var view = host.Child!;
        Assert.Equal(view.Bounds.Width + host.Padding.Left + host.Padding.Right, host.Bounds.Width, 6);
        Assert.Equal(view.Bounds.Height + host.Padding.Top + host.Padding.Bottom, host.Bounds.Height, 6);
        Assert.InRange(midFlight.Width, before.Width + 1, host.Bounds.Width - 1);
        Assert.InRange(midFlight.Height, before.Height + 1, host.Bounds.Height - 1);
        Assert.Equal(1, view.Opacity);
        Assert.Empty(OverlayLayer.GetOverlayLayer(host)!.Children.OfType<Canvas>());
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void UnderReducedMotionNextViewLandsAtTheNewViewsSizeAtOnce()
    {
        using var reduced = ReducedMotion.On();
        var page = new LayoutPage();
        var window = SceneHarness.Show(page, 900, 1200);
        var host = page.GetControl<Border>("SwapHost");

        SceneHarness.Click(window, Button(page, "Next view"));
        TestFrames.Tick();

        var view = host.Child!;
        Assert.Equal(view.Bounds.Height + host.Padding.Top + host.Padding.Bottom, host.Bounds.Height, 6);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task TheCorrectedAvatarKeepsItsSizeWhileItsCardGrows()
    {
        var page = new LayoutPage();
        var window = SceneHarness.Show(page, 900, 1200);
        var card = page.GetControl<Border>("AvatarCard");
        var cardColor = SceneHarness.Tint(0);
        SceneHarness.Flood(card, cardColor);
        var avatarColor = ((ISolidColorBrush)page.GetControl<Avalonia.Controls.Shapes.Ellipse>("Avatar").Fill!).Color;
        TestFrames.Tick();
        var avatar = SceneHarness.Extent(page, avatarColor)!.Value;

        // Slowed as the settings card slows the gallery, so the growth lasts long enough to be caught mid-flight.
        Presto.Engine.Speed = 0.1;
        try
        {
            SceneHarness.Click(window, Button(page, "Grow panel"));

            Assert.True(await SceneHarness.Pump(() => SceneHarness.Extent(page, cardColor) is { Width: > 170 and < 220 }), "the card never drew mid-flight");
            var midFlight = SceneHarness.Extent(page, avatarColor)!.Value;
            Assert.InRange(midFlight.Width, avatar.Width - 1, avatar.Width + 1);
            Assert.InRange(midFlight.Height, avatar.Height - 1, avatar.Height + 1);
        }
        finally
        {
            Presto.Engine.Speed = 1;
            SceneHarness.Close(window);
        }
    }

    [AvaloniaFact]
    public void LifecycleLogsWhatPresenceClassified()
    {
        var page = new LifecyclePage();
        var window = SceneHarness.Show(page, 900, 900);
        TestFrames.Tick(40);
        SceneHarness.Click(window, Button(page, "Add row"));
        TestFrames.Tick(40);
        SceneHarness.Click(window, Button(page, "Remove row"));
        TestFrames.Tick(40);
        SceneHarness.Click(window, Button(page, "Navigate"));
        Button(page, "Swap").BringIntoView();
        TestFrames.Tick();
        SceneHarness.Click(window, Button(page, "Swap"));
        TestFrames.Tick(40);

        var moments = page.GetControl<ItemsControl>("Moments").Items.Cast<(string Moment, Avalonia.Media.IBrush Tint, string Detail)>().Select(entry => entry.Moment).ToList();
        Assert.Contains("Initial", moments);
        Assert.Contains("Enter", moments);
        Assert.Contains("Exit", moments);
        Assert.Contains("Unload", moments);
        Assert.Contains("Presence.SetEnter(row, Recipes.SlideIn(Edge.Left", page.GetControl<CodePanel>("RowCode").Code);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ScrollingTheLifecycleArchiveLogsNothingButAnAddedRowEnters()
    {
        var page = new LifecyclePage();
        var window = SceneHarness.Show(page, 900, 900);
        SceneHarness.Click(window, Button(page, "Navigate"));
        SceneHarness.Click(window, Button(page, "Navigate"));
        TestFrames.Tick(60);
        var archive = page.GetLogicalDescendants().OfType<ListBox>().Single();
        var moments = page.GetControl<ItemsControl>("Moments");
        var before = Log(moments);

        archive.Scroll!.Offset = new Avalonia.Vector(0, 1200);
        TestFrames.Tick(60);

        Assert.Equal(before, Log(moments));
        SceneHarness.Click(window, Button(page, "Add row"));
        TestFrames.Tick(60);
        Assert.StartsWith("Enter", Log(moments)[0]);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheWaitingWizardHoldsTheNextStepUntilTheOldStepsGhostEnds()
    {
        var page = new LifecyclePage();
        var window = SceneHarness.Show(page, 900, 2000);
        var wizard = page.GetControl<ContentControl>("Wizard");
        TestFrames.Tick(40);

        SceneHarness.Click(window, Button(page, "Next"));
        var incoming = (Control)wizard.Content!;
        TestFrames.Tick(4);
        Assert.Single(SceneHarness.Ghosts(wizard));
        Assert.Equal(0, incoming.Opacity);

        for (var frame = 0; frame < 120 && SceneHarness.Ghosts(wizard).Any(); frame++)
            TestFrames.Tick();
        Assert.Empty(SceneHarness.Ghosts(wizard));
        TestFrames.Tick(60);

        Assert.Equal(1, incoming.Opacity, 6);
        Assert.Equal(0, (double)PrestoAvalonia.Get(incoming, "X")!, 6);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void DoubleClickingNextInTheWaitingWizardEndsOnTheThirdStepVisibleAndReleasesTheSkippedStep()
    {
        var page = new LifecyclePage();
        var window = SceneHarness.Show(page, 900, 2000);
        var wizard = page.GetControl<ContentControl>("Wizard");
        TestFrames.Tick(40);

        SceneHarness.Click(window, Button(page, "Next"));
        var held = (Control)wizard.Content!;
        TestFrames.Tick();
        SceneHarness.Click(window, Button(page, "Next"));
        TestFrames.Tick(120);

        var third = (Control)wizard.Content!;
        Assert.Contains("3 · Done", third.GetLogicalDescendants().OfType<TextBlock>().Select(text => text.Text));
        Assert.Empty(SceneHarness.Ghosts(wizard));
        Assert.Equal(1, third.Opacity, 6);
        Assert.False(held.IsAnimating(Visual.OpacityProperty));
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(PresenceMode.Wait, false)]
    [InlineData(PresenceMode.Wait, true)]
    [InlineData(PresenceMode.Sync, false)]
    [InlineData(PresenceMode.Sync, true)]
    public void ClearRowsHoldsTheEmptyLineUntilTheLastGhostEndsUnderWaitAndFadesItInWhileTheyLeaveUnderSync(PresenceMode mode, bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var page = new LifecyclePage();
        var window = SceneHarness.Show(page, 900, 900);
        TestFrames.Tick(60);
        page.GetControl<ComboBox>("HostModePicker").SelectedIndex = (int)mode;
        Assert.Contains($"PresenceMode.{mode}", page.GetControl<CodePanel>("RowCode").Code);
        var empty = page.GetLogicalDescendants().OfType<TextBlock>().First(text => text.Text == "No rows" && text.IsAttachedToVisualTree());

        SceneHarness.Click(window, Button(page, "Clear rows"));
        Assert.True(empty.IsVisible);
        var opacityWhileLeaving = 0.0;
        for (var frame = 0; frame < 120 && SceneHarness.Ghosts(page).Any(); frame++)
        {
            if (mode == PresenceMode.Wait)
                Assert.Equal(0, empty.Opacity);
            opacityWhileLeaving = Math.Max(opacityWhileLeaving, empty.Opacity);
            TestFrames.Tick();
        }

        Assert.Empty(SceneHarness.Ghosts(page));
        if (mode == PresenceMode.Sync)
            Assert.True(opacityWhileLeaving > 0, "the empty line waited for the ghosts under Sync");
        TestFrames.Tick(60);
        Assert.Equal(1, empty.Opacity, 6);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData("First", new[] { 0.0, 40, 80, 120 }, false)]
    [InlineData("Last", new[] { 120.0, 80, 40, 0 }, false)]
    [InlineData("Center", new[] { 60.0, 20, 20, 60 }, false)]
    [InlineData("First", new[] { 0.0, 40, 80, 120 }, true)]
    [InlineData("Last", new[] { 120.0, 80, 40, 0 }, true)]
    [InlineData("Center", new[] { 60.0, 20, 20, 60 }, true)]
    public void ClearRowsStaggersTheGhostsFromThePickedEndAndLogsEachRowInThatOrder(string order, double[] delays, bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var page = new LifecyclePage();
        var window = SceneHarness.Show(page, 900, 900);
        TestFrames.Tick(60);
        page.GetControl<ComboBox>("ExitOrderPicker").SelectedItem = order;
        Assert.Contains($"From = StaggerFrom.{order}", page.GetControl<CodePanel>("RowCode").Code);

        SceneHarness.Click(window, Button(page, "Clear rows"));
        Dispatcher.UIThread.RunJobs();
        var ghosts = SceneHarness.GhostDelays<string>(page);
        string[] rows = ["Reply to Grace", "Review the pull request", "Book the venue", "Pay the invoice"];
        Assert.Equal(delays, rows.Select(row => ghosts[row]));

        for (var frame = 0; frame < 120 && SceneHarness.Ghosts(page).Any(); frame++)
            TestFrames.Tick();
        var logged = LoggedExits(page);
        Assert.Equal(rows.Order(), logged.Order());
        Assert.Equal(logged.OrderBy(row => ghosts[row]), logged);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemoveThreeExitsEveryOtherShownRowAsOneBatchLoggedInPositionOrder(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var page = new LifecyclePage();
        var window = SceneHarness.Show(page, 900, 900);
        SceneHarness.Click(window, Button(page, "Navigate"));
        SceneHarness.Click(window, Button(page, "Navigate"));
        TestFrames.Tick(60);

        SceneHarness.Click(window, Button(page, "Remove three"));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal([0.0, 40, 80], new[] { 1, 3, 5 }.Select(row => SceneHarness.GhostDelays<string>(page)[$"Archived task #{row}"]));

        for (var frame = 0; frame < 120 && SceneHarness.Ghosts(page).Any(); frame++)
            TestFrames.Tick();
        Assert.Equal(["Archived task #1", "Archived task #3", "Archived task #5"], LoggedExits(page));
        SceneHarness.Close(window);
    }

    private static List<string> LoggedExits(Control page) =>
        [.. Log(page.GetControl<ItemsControl>("Moments")).Where(line => line.StartsWith("Exit ")).Select(line => line[6..^1]).Reverse()];

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALifecycleRowClickedIntoDoneFliesWithNoExitGhostOrEntrance(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var page = new LifecyclePage();
        var window = SceneHarness.Show(page, 900, 3600);
        TestFrames.Tick(60);

        SceneHarness.Click(window, ChoreRow(page.GetControl<ItemsControl>("OpenList"), "Send the report"));
        TestFrames.Tick(2);

        Assert.Empty(SceneHarness.Ghosts(page));
        var arrived = ChoreRow(page.GetControl<ItemsControl>("DoneList"), "Send the report");
        Assert.Equal(1, arrived.Opacity);
        SceneHarness.Close(window);
    }

    private static Border ChoreRow(ItemsControl list, string title) =>
        list.GetVisualDescendants().OfType<Border>().Single(row => row.Classes.Contains("row") && row.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == title));

    [AvaloniaFact]
    public void TheLifecycleWizardPrintsItsMarkup() =>
        Assert.Equal($"{Snippets.LifecycleWizard}\n\n{Snippets.LifecycleStep}", new LifecyclePage().GetControl<CodePanel>("WizardCode").Code);

    [AvaloniaTheory]
    [InlineData(MotionOrder.AfterChildren, false)]
    [InlineData(MotionOrder.AfterChildren, true)]
    [InlineData(MotionOrder.Together, false)]
    [InlineData(MotionOrder.Together, true)]
    [InlineData(MotionOrder.BeforeChildren, false)]
    [InlineData(MotionOrder.BeforeChildren, true)]
    public void TheLifecycleCardsContentLeavesFromTheLastRowUpInThePickedOrder(MotionOrder order, bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (window, page, card, content) = HostCard();
        page.GetControl<ComboBox>("HideOrderPicker").SelectedValue = order;
        Assert.Equal(order, Presence.GetHideOrder(card));

        page.GetControl<ToggleSwitch>("HostShown").IsChecked = false;
        TestFrames.Tick(12);
        Assert.Equal(order == MotionOrder.AfterChildren, BackgroundAlpha(card) == 255);
        Assert.Equal(order != MotionOrder.BeforeChildren, content[^1].Opacity < content[0].Opacity);

        TestFrames.Tick(20);
        Assert.Equal(order != MotionOrder.Together, card.IsVisible);
        TestFrames.Tick(30);
        AssertHostCardAtRest(card, content, visible: false);

        page.GetControl<ToggleSwitch>("HostShown").IsChecked = true;
        TestFrames.Tick(4);
        Assert.True(content[0].Opacity > content[^1].Opacity);
        TestFrames.Tick(60);
        AssertHostCardAtRest(card, content, visible: true);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void WithExitOnHideOffTheLifecycleCardTakesItsContentAlong()
    {
        var (window, page, card, content) = HostCard();
        page.GetControl<ToggleSwitch>("ContentLeaves").IsChecked = false;

        page.GetControl<ToggleSwitch>("HostShown").IsChecked = false;
        TestFrames.Tick(12);
        Assert.InRange(BackgroundAlpha(card), 1, 254);
        Assert.All(content, element => Assert.Equal(1, element.Opacity));
        TestFrames.Tick(10);
        AssertHostCardAtRest(card, content, visible: false);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SwitchedBackOnMidwayTheLifecycleCardsContentPlaysBackFromWhereItStands(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (window, page, card, content) = HostCard();
        page.GetControl<ToggleSwitch>("HostShown").IsChecked = false;
        TestFrames.Tick(12);
        var left = content[^2].Opacity;
        Assert.InRange(left, .01, .99);

        page.GetControl<ToggleSwitch>("HostShown").IsChecked = true;
        TestFrames.Tick(2);
        Assert.InRange(content[^2].Opacity, left, left + .4);
        Assert.Equal(1, content[0].Opacity);
        TestFrames.Tick(40);
        AssertHostCardAtRest(card, content, visible: true);
        SceneHarness.Close(window);
    }

    private static (Window Window, LifecyclePage Page, Border Card, Avalonia.Controls.Controls Content) HostCard()
    {
        var page = new LifecyclePage();
        var window = SceneHarness.Show(page, 900, 900);
        TestFrames.Tick(60);
        var card = page.GetControl<Border>("HostCard");
        return (window, page, card, ((Panel)card.Child!).Children);
    }

    private static int BackgroundAlpha(Border card) => ((ISolidColorBrush)card.Background!).Color.A;

    private static void AssertHostCardAtRest(Border card, IEnumerable<Control> content, bool visible)
    {
        Assert.Equal(visible, card.IsVisible);
        Assert.Equal(255, BackgroundAlpha(card));
        Assert.All(content, element => Assert.Equal((1d, 0d), (element.Opacity, element.RenderTransform?.Value.M32 ?? 0)));
    }

    [AvaloniaFact]
    public void AHoveredStatesCardLiftsAndReturns()
    {
        var page = new StatesPage();
        var window = SceneHarness.Show(page, 1100, 900);
        var card = page.GetControl<Border>("InboxCard");

        window.MouseMove(SceneHarness.Center(card, window));
        TestFrames.Tick(30);
        Assert.Equal(-4, (double)PrestoAvalonia.Get(card, "Y")!, 6);
        Assert.Equal("hot", Motion.GetState(page.GetControl<Avalonia.Controls.Shapes.Path>("InboxArrow")));
        Assert.Contains("InboxCard  + :pointerover", page.GetControl<ItemsControl>("Log").Items.Cast<string>());

        window.MouseMove(new Avalonia.Point(1, 1));
        TestFrames.Tick(30);
        Assert.Empty(Presto.GetAnimations(card));
        Assert.True(card.RenderTransform?.Value.IsIdentity ?? true, "the card kept its lift");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheRenderThreadSwitchMovesTheStagesStatesToTheCompositorWhereTheyReturnToRest()
    {
        var page = new StatesPage();
        var window = SceneHarness.Show(page, 1100, 1000);
        var card = page.GetControl<Border>("InboxCard");
        var chip = page.GetControl<Border>("StatusChip");
        var panel = page.GetControl<Border>("MenuPanel");
        page.GetControl<ToggleSwitch>("RenderThread").IsChecked = true;
        SceneHarness.Flood(card, SceneHarness.Tint(0));
        TestFrames.Tick();
        var rest = SceneHarness.Extent(page, SceneHarness.Tint(0))!.Value;

        window.MouseMove(SceneHarness.Center(card, window));
        page.Status = "Done";
        page.GetControl<ToggleButton>("MenuToggle").IsChecked = true;
        TestFrames.Tick(10);
        Assert.Empty(page.GetControl<Border>("Stage").GetLogicalDescendants().SelectMany(target => Presto.GetAnimations(target)));
        TestFrames.Tick(60);
        Assert.Equal(rest.Translate(new Vector(0, -4)), SceneHarness.Extent(page, SceneHarness.Tint(0)));
        Assert.Null(card.RenderTransform);
        Assert.Equal(Palette.Aqua.Color, Background(chip));
        Assert.Equal(1, panel.Opacity);

        window.MouseMove(new Avalonia.Point(1, 1));
        page.Status = "Idle";
        page.GetControl<ToggleButton>("MenuToggle").IsChecked = false;
        TestFrames.Tick(70);
        Assert.Equal(rest, SceneHarness.Extent(page, SceneHarness.Tint(0)));
        Assert.Equal(Palette.AccentDeep.Color, Background(chip));
        Assert.Equal(0, panel.Opacity);

        page.GetControl<TextBox>("SearchBox").Focus();
        TestFrames.Tick(30);
        Assert.Equal(280, page.GetControl<TextBox>("SearchBox").Width);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AReplayedEntranceOnTheRenderThreadJoinsTheHoverOnTheUIThreadAndEndsAtRest()
    {
        var page = new StatesPage();
        var window = SceneHarness.Show(page, 1100, 1000);
        var card = page.GetControl<Border>("DraftsCard");
        page.GetControl<ToggleSwitch>("RenderThread").IsChecked = true;
        SceneHarness.Flood(card, SceneHarness.Tint(0));
        TestFrames.Tick(160);
        var rest = SceneHarness.Extent(page, SceneHarness.Tint(0))!.Value;

        SceneHarness.Click(window, Button(page, "Replay entrance"));
        TestFrames.Tick(10);
        Assert.Empty(Presto.GetAnimations(card));
        Assert.InRange(SceneHarness.Extent(page, SceneHarness.Tint(0))!.Value.Width, rest.Width * .5, rest.Width * .8);

        window.MouseMove(SceneHarness.Center(card, window));
        TestFrames.Tick(5);
        Assert.Contains(Presto.GetAnimations(card, "Scale"), animation => !animation.Completed);
        Assert.Contains(Presto.GetAnimations(card, "Y"), animation => !animation.Completed);
        TestFrames.Tick(160);
        window.MouseMove(new Avalonia.Point(1, 1));
        TestFrames.Tick(30);

        Assert.Equal(rest, SceneHarness.Extent(page, SceneHarness.Tint(0)));
        Assert.Empty(Presto.GetAnimations(card));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheUploadCardFollowsItsViewModelEnumAndClassBinding()
    {
        var page = new StatesPage();
        SceneHarness.Show(page, 1100, 900);
        var card = page.GetControl<Border>("UploadCard");
        var model = (UploadViewModel)card.DataContext!;

        model.IsStarred = true;
        TestFrames.Tick(30);
        Assert.Contains("starred", card.Classes);
        Assert.Equal(-4, (double)PrestoAvalonia.Get(card, "Y")!, 6);
        Assert.Equal(1, (double)PrestoAvalonia.Get(card, "Scale")!, 6);

        model.Phase = UploadPhase.Uploaded;
        TestFrames.Tick(40);
        Assert.Equal("Uploaded", Motion.GetState(card)?.ToString());
        Assert.Equal(1.06, (double)PrestoAvalonia.Get(card, "Scale")!, 6);
        Assert.Equal(Palette.Background.Color, ((ISolidColorBrush)card.GetLogicalDescendants().OfType<TextBlock>().Single().Foreground!).Color);

        model.IsStarred = false;
        TestFrames.Tick(40);
        Assert.Equal(0, (double)PrestoAvalonia.Get(card, "Y")!, 6);
        Assert.Equal(1, (double)PrestoAvalonia.Get(card, "Scale")!, 6);
    }

    [AvaloniaFact]
    public void ClosingTheStatesPageLeavesNothingAnimating()
    {
        var page = new StatesPage();
        var window = SceneHarness.Show(page, 1100, 900);
        page.Status = "Syncing";
        window.MouseMove(SceneHarness.Center(page.GetControl<Border>("DraftsCard"), window));
        TestFrames.Tick(10);
        Assert.NotEmpty(Presto.GetAnimations(page.GetControl<Border>("StatusChip")));

        SceneHarness.Close(window);

        Assert.Empty(page.GetLogicalDescendants().SelectMany(target => Presto.GetAnimations(target)));
    }

    [AvaloniaFact]
    public void UnderReducedMotionTheSyncingChipPulsesOnceAndRests()
    {
        using var reduced = ReducedMotion.On();
        var page = new StatesPage();
        var window = SceneHarness.Show(page, 1100, 900);
        var chip = page.GetControl<Border>("StatusChip");

        page.Status = "Syncing";
        TestFrames.Tick(70);

        Assert.Empty(Presto.GetAnimations(chip));
        Assert.Equal(1, chip.Opacity, 6);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheStatesMenuStaggersItsItemsInAfterThePanelAndClosesToRest()
    {
        var page = new StatesPage();
        var window = SceneHarness.Show(page, 1100, 900);
        var panel = page.GetControl<Border>("MenuPanel");
        var items = panel.GetVisualDescendants().OfType<Border>().Where(item => item.Classes.Contains("item")).ToList();
        var begins = new int?[items.Count];
        var panelOpen = 0;

        page.GetControl<ToggleButton>("MenuToggle").IsChecked = true;
        for (var frame = 1; frame <= 60; frame++)
        {
            TestFrames.Tick();
            if (panelOpen == 0 && panel.Opacity == 1)
                panelOpen = frame;
            for (var i = 0; i < items.Count; i++)
                begins[i] ??= items[i].Opacity > 0 ? frame : null;
        }

        Assert.Equal(5, items.Count);
        Assert.All(begins, begin => Assert.True(begin > panelOpen, "an item began before the panel unfolded"));
        for (var i = 1; i < items.Count; i++)
            Assert.True(begins[i] > begins[i - 1], $"item {i} began at frame {begins[i]}, item {i - 1} at {begins[i - 1]}");
        Assert.All(items, item => Assert.Equal(1, item.Opacity, 6));
        Assert.All(items, item => Assert.Equal(0, (double)PrestoAvalonia.Get(item, "Y")!, 6));

        page.GetControl<ToggleButton>("MenuToggle").IsChecked = false;
        TestFrames.Tick(60);
        Assert.Null(Motion.GetState(panel));
        Assert.Equal(0, panel.Opacity, 6);
        Assert.All(items, item => Assert.Equal(0, item.Opacity, 6));
        Assert.Empty(items.Append(panel).SelectMany(target => Presto.GetAnimations(target)));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheStatesPagePrintsEverySnippet()
    {
        var page = new StatesPage();
        var code = page.GetControl<CodeTabs>("Code");
        string[] snippets = [Snippets.StatesButton, Snippets.StatesTextBox, Snippets.StatesCheckBox, Snippets.StatesArrow, Snippets.StatesCard, Snippets.StatesEntrance,
            Snippets.StatesChip, Snippets.StatesUpload, Snippets.StatesMenu, Snippets.StatesMenuItem];
        Assert.All(snippets, snippet => Assert.Contains(snippet, code.Xaml));
        Assert.Contains(Snippets.StatesBuilders, code.CSharp);
        Assert.Contains(Snippets.StatesThread, code.CSharp);
        Assert.Equal(Snippets.StatesComposed, page.GetControl<CodePanel>("ComposedCode").Code);
        Assert.Equal(Snippets.StatesLayering, page.GetControl<CodePanel>("LayeringCode").Code);
    }

    [AvaloniaFact]
    public void TheComposedChipReadsOutTheTokensItHolds()
    {
        var page = new StatesPage();
        var window = SceneHarness.Show(page, 1100, 1400);
        var readout = page.GetControl<TextBlock>("TokenReadout");

        page.GetControl<ComboBox>("ModePicker").SelectedIndex = 1;
        page.GetControl<ToggleButton>("SelectedToggle").IsChecked = true;
        page.GetControl<ToggleButton>("BusyToggle").IsChecked = true;
        TestFrames.Tick(30);
        Assert.Equal("Review IsSelected IsBusy", readout.Text);
        Assert.Equal(Palette.Violet.Color, Background(page.GetControl<Border>("ComposedChip")));

        page.GetControl<ToggleButton>("SelectedToggle").IsChecked = false;
        page.GetControl<ToggleButton>("BusyToggle").IsChecked = false;
        TestFrames.Tick(70);
        Assert.Equal("Review", readout.Text);
        Assert.Empty(Presto.GetAnimations(page.GetControl<Border>("ComposedChip")));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ABusyLocalStateWinsTheBackgroundOverTheStylesModeColor()
    {
        var page = new StatesPage();
        var window = SceneHarness.Show(page, 1100, 1400);
        var local = page.GetControl<Border>("LocalLayerCard");

        page.Mode = "Review";
        page.IsBusy = true;
        TestFrames.Tick(30);

        Assert.Equal(Palette.Amber.Color, Background(local));
        Assert.Equal(Palette.Violet.Color, Background(page.GetControl<Border>("StyleLayerCard")));
        Assert.NotEmpty(Presto.GetAnimations(local));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void UnderReducedMotionTheBusyPulseAndBreatheSettleWhileTheColorsChange()
    {
        using var reduced = ReducedMotion.On();
        var page = new StatesPage();
        var window = SceneHarness.Show(page, 1100, 1400);
        var chip = page.GetControl<Border>("ComposedChip");
        var local = page.GetControl<Border>("LocalLayerCard");

        page.Mode = "Live";
        page.IsBusy = true;
        TestFrames.Tick(70);

        Assert.Empty(Presto.GetAnimations(chip));
        Assert.Empty(Presto.GetAnimations(local));
        Assert.Equal(1, chip.Opacity, 6);
        Assert.Equal(1, (double)PrestoAvalonia.Get(local, "Scale")!, 6);
        Assert.Equal(Palette.Aqua.Color, Background(chip));
        Assert.Equal(Palette.Amber.Color, Background(local));
        Assert.Equal(Palette.Aqua.Color, Background(page.GetControl<Border>("StyleLayerCard")));
        SceneHarness.Close(window);
    }

    private static Color Background(Border border) => ((ISolidColorBrush)border.Background!).Color;

    [AvaloniaFact]
    public async Task EveryEffectsStageRunsAndClosingLeavesNoBridgeOwnedEffectClipOrMask()
    {
        var page = new EffectsPage();
        var window = SceneHarness.Show(page, 1100, 3000);
        foreach (var content in new[] { "Blur out", "Frost", "Raise", "Flip", "Inset", "Circle", "Sweep" })
            SceneHarness.Click(window, Button(page, content));
        page.GetControl<Slider>("ShadowXSlider").Value = -20;
        var remove = Button(page, "✕");
        // The stages above push the rows down, and a row takes clicks only once it is drawn in its new slot.
        Assert.True(await SceneHarness.Pump(() =>
            (window.InputHitTest(SceneHarness.Center(remove, window)) as Visual)?.FindAncestorOfType<Button>(includeSelf: true) == remove));
        SceneHarness.Click(window, remove);
        window.MouseMove(SceneHarness.Center(page.GetControl<Border>("TiltCard"), window) + new Point(40, 30));
        TestFrames.Tick(20);

        Assert.True(page.GetControl<Image>("BlurPicture").IsAnimating(Visual.EffectProperty), "the picture never blurred");
        Assert.True(page.GetControl<Canvas>("ElementScene").IsAnimating(Visual.EffectProperty), "the element scene never blurred");
        Assert.True(page.GetControl<Border>("Glass").IsAnimating(Visual.BackdropEffectProperty), "the glass card never frosted its backdrop");
        Assert.True(page.GetControl<Border>("EffectCard").IsAnimating(Visual.EffectProperty), "the effect card never raised its shadow");
        Assert.True(page.GetControl<Image>("RevealPicture").IsAnimating(Visual.OpacityMaskProperty), "the sweep never masked the picture");
        Assert.False(page.GetControl<Border>("TiltCard").RenderTransform!.Value.IsIdentity, "the card never tilted");
        Assert.Equal(3, page.Items.Count);

        SceneHarness.Close(window);

        var visuals = page.GetVisualDescendants().Prepend(page).ToList();
        Assert.Empty(visuals.SelectMany(visual => Presto.GetAnimations(visual)));
        Assert.All(visuals, visual => Assert.False(
            visual.IsAnimating(Visual.EffectProperty) || visual.IsAnimating(Visual.BackdropEffectProperty) || visual.IsAnimating(Visual.ClipProperty) || visual.IsAnimating(Visual.OpacityMaskProperty),
            $"{visual.GetType().Name} {visual.Name} kept a bridge-owned effect, clip or mask"));
        Assert.IsType<Avalonia.Media.DropShadowEffect>(page.GetControl<Border>("EffectCard").Effect);
    }

    [AvaloniaFact]
    public void TheEffectsExitPrintsTheListAndRowMarkup() =>
        Assert.Equal($"{Snippets.EffectsList}\n    {Snippets.EffectsRow}", new EffectsPage().GetControl<CodeTabs>("ExitCode").Xaml);

    [AvaloniaFact]
    public void TheImageEffectsSlidersPrintTheirFiltersAndResetDrawsPlain()
    {
        var page = new ImageEffectsPage();
        var window = SceneHarness.Show(page, 1100, 2000);
        var photo = page.GetControl<FilteredImage>("Photo");
        var code = page.GetControl<CodeTabs>("FilterCode");

        page.GetControl<Slider>("GrayscaleSlider").Value = 0.5;
        Assert.Equal(0.5, photo.Grayscale);
        Assert.Contains("Grayscale=\"0.5\"", code.Xaml);
        Assert.Contains(".Grayscale(0.5)", code.CSharp);
        SceneHarness.Click(window, Button(page, "Reset"));
        Assert.Equal(0, photo.Grayscale);
        Assert.Equal("<presto:FilteredImage Source=\"/Assets/Photos/mongolia.jpg\" />", code.Xaml);
        Assert.Contains("draws plain", code.CSharp);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheImageEffectsStagesPrintTheirMarkup()
    {
        var page = new ImageEffectsPage();
        Assert.Equal(Snippets.ImageEffectsThumb, page.GetControl<CodeTabs>("ColorizeCode").Xaml);
        Assert.Equal(Snippets.ImageEffectsDevelop, page.GetControl<CodeTabs>("DevelopCode").Xaml);
        Assert.Equal(Snippets.ImageEffectsHue, page.GetControl<CodeTabs>("HueCode").Xaml);
        Assert.Equal(Snippets.ImageEffectsCard, page.GetControl<CodeTabs>("CardCode").Xaml);
    }

    [AvaloniaFact]
    public void TheSlideshowDissolvesToTheNextPhotoAndPrintsThePickedKind()
    {
        var page = new ImageEffectsPage();
        var window = SceneHarness.Show(page, 1100, 3000);
        var slideshow = page.GetControl<FilteredImage>("Slideshow");
        var code = page.GetControl<CodePanel>("SlideshowCode");
        var first = slideshow.Source;

        SceneHarness.Click(window, Button(page, "Next"));

        Assert.NotSame(first, slideshow.Source);
        Assert.Equal(ImageTransitionKind.Dissolve, slideshow.SourceTransition!.Kind);
        Assert.Contains("ImageTransitionKind.Dissolve", code.Code);
        page.GetControl<ComboBox>("KindBox").SelectedItem = ImageTransitionKind.Wipe;
        page.GetControl<Slider>("AngleSlider").Value = 45;
        Assert.Contains("ImageTransitionKind.Wipe", code.Code);
        Assert.Contains("Angle = 45", code.Code);
        Assert.Equal(45, slideshow.SourceTransition.Angle);
        Assert.Null(slideshow.SourceTransition.Effect);

        page.GetControl<ComboBox>("KindBox").SelectedItem = ImageTransitionKind.Shader;
        Assert.NotNull(slideshow.SourceTransition.Effect);
        Assert.Contains("ImageTransitionKind.Shader", code.Code);
        Assert.Contains("Effect = new ShaderEffect(RadialWipe)", code.Code);
        Assert.Contains("radial-wipe.sksl", code.Code);
        Assert.DoesNotContain("XAML", code.Code);
        Assert.True(page.GetControl<CodePanel>("SlideshowSource").IsVisible);
        SceneHarness.Click(window, Button(page, "Next"));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task TheDissolveCardPixelatesOutAndDissolvesBackIn()
    {
        var page = new ImageEffectsPage();
        var window = SceneHarness.Show(page, 1100, 3400);
        var card = page.GetControl<FilteredImage>("Card");
        var frame = page.GetControl<Border>("CardFrame");
        var button = page.GetControl<Button>("CardButton");

        SceneHarness.Click(window, button);
        Assert.True(await SceneHarness.Pump(() => card.Pixelate > 1), "the card never pixelated");
        Assert.True(await SceneHarness.Pump(() => frame.Child is null, rounds: 120), "the card was never removed");
        Assert.Equal(1, card.Pixelate);

        SceneHarness.Click(window, button);
        Assert.Same(card, frame.Child);
        Assert.True(await SceneHarness.Pump(() => card.Dissolve is > 0 and < 1), "the card never dissolved in");
        Assert.True(await SceneHarness.Pump(() => card.Dissolve == 0, rounds: 120), "the card never finished dissolving in");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task TheParticlesPageEmitsABurstCountsItAndPrintsTheChangedGravity()
    {
        var page = new ParticlesPage();
        var window = SceneHarness.Show(page, 1100, 1000);
        var live = page.GetControl<TextBlock>("LiveCount");

        SceneHarness.Click(window, Button(page, "Emit"));

        Assert.True(await SceneHarness.Pump(() => live.Text is not "0 live"), "the burst never showed in the live count");
        page.GetControl<Slider>("GravitySlider").Value = 0.002;
        Assert.Contains("Gravity = 0.002,", page.GetControl<CodePanel>("Code").Code);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ATapOnThePannedAndZoomedParticleBoardBurstsAtThatBoardPointUntilThePageLeaves()
    {
        var page = new ParticlesPage();
        var window = SceneHarness.Show(page, 1100, 1600);
        var board = page.GetControl<Panel>("Board");
        var canvas = page.GetControl<CompositorCanvas>("BoardParticles");
        var center = SceneHarness.Center(board, window);

        SceneHarness.Drag(window, center, new Vector(60, 40));
        Assert.Empty(BurstSystems(canvas));
        window.MouseWheel(center, new Vector(0, 4), RawInputModifiers.Control);
        TestFrames.Tick(60);
        Assert.True(board.TransformToVisual(window)!.Value.M11 > 1.5, "the board did not zoom");
        Assert.NotEqual(center, SceneHarness.Center(board, window));

        var tap = center + new Vector(70, 50);
        var point = window.TranslatePoint(tap, canvas)!.Value;
        window.MouseDown(tap, MouseButton.Left);
        window.MouseUp(tap, MouseButton.Left);
        TestFrames.Tick(2);

        var burst = BurstSystems(canvas);
        Assert.Equal(24, burst.Count);
        Assert.All(burst, system =>
        {
            Assert.Equal(point.X, system.X, 3);
            Assert.Equal(point.Y, system.Y, 3);
            Assert.Equal(1, system.Live);
        });
        Assert.All(SceneHarness.ParticleOverlays(page), overlay => Assert.Empty(BurstSystems(overlay)));

        SceneHarness.Close(window);
        TestFrames.Tick(2);
        Assert.All(burst, system => Assert.True(system.IsFinished, "a spark outlived the page"));
    }

    [AvaloniaFact]
    public void UnderReducedMotionATapOnTheParticleBoardFadesAMarkInsteadOfBursting()
    {
        using var reduced = ReducedMotion.On();
        var page = new ParticlesPage();
        var window = SceneHarness.Show(page, 1100, 1600);
        var mark = page.GetControl<Control>("TapMark");

        SceneHarness.Click(window, page.GetControl<Panel>("Board"));

        Assert.True(mark.Opacity > 0, "the tap showed nothing");
        Assert.Empty(SceneHarness.ParticleSystems(page.GetControl<CompositorCanvas>("BoardParticles")));
        TestFrames.Tick(40);
        Assert.Equal(0, mark.Opacity);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheParticlesPagesFlameAndRepeatingPuffAreOneRampedSystemEachUntilThePageLeaves()
    {
        var page = new ParticlesPage();
        var window = SceneHarness.Show(page, 1100, 1600, frames: 3);
        var canvas = page.GetControl<CompositorCanvas>("Fire");

        var first = SceneHarness.ParticleSystems(canvas);
        AssertFlameAndPuff(first);
        TestFrames.Tick(180);
        var second = SceneHarness.ParticleSystems(canvas);
        AssertFlameAndPuff(second);
        Assert.Same(first[0], second[0]);
        Assert.NotSame(first[1], second[1]);

        SceneHarness.Close(window);
        TestFrames.Tick(2);
        Assert.All(second, system => Assert.True(system.IsFinished, "the fire outlived the page"));

        static void AssertFlameAndPuff(List<ParticleSystem> systems)
        {
            Assert.Collection(systems, flame => Assert.True(flame.Params.Rate > 0), puff => Assert.True(puff.Params.Burst > 0));
            Assert.All(systems, system => Assert.NotNull(system.Params.ColorOverLife));
        }
    }

    [AvaloniaFact]
    public void UnderReducedMotionTheParticlesPagesFlameAndPuffAreAStillPicture()
    {
        using var reduced = ReducedMotion.On();
        var page = new ParticlesPage();
        var window = SceneHarness.Show(page, 1100, 1600);

        Assert.NotEmpty(page.GetControl<Canvas>("FireStill").Children);
        TestFrames.Tick(180);
        Assert.Empty(SceneHarness.ParticleSystems(page.GetControl<CompositorCanvas>("Fire")));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void PickingABlendRestartsTheParticlesPagesGlowsWithItUntilThePageLeaves()
    {
        var page = new ParticlesPage();
        var window = SceneHarness.Show(page, 1100, 1600, frames: 3);
        var canvas = page.GetControl<CompositorCanvas>("Blended");
        var picker = page.GetControl<ComboBox>("BlendBox");

        List<ParticleSystem> systems = [];
        foreach (var blend in Enum.GetValues<Blend>())
        {
            picker.SelectedItem = blend;
            TestFrames.Tick(2);
            systems = SceneHarness.ParticleSystems(canvas);
            Assert.Collection(systems, flame => Assert.True(flame.Params.Rate > 0), sparks => Assert.True(sparks.Params.Burst > 0));
            Assert.All(systems, system => Assert.Equal(ParticleShape.Glow() with { Blend = blend }, system.Params.Shape));
        }

        var burst = systems[1];
        TestFrames.Tick(90);
        systems = SceneHarness.ParticleSystems(canvas);
        Assert.NotSame(burst, systems[1]);
        Assert.Equal(burst.Params.Shape, systems[1].Params.Shape);

        SceneHarness.Close(window);
        TestFrames.Tick(2);
        Assert.All(systems, system => Assert.True(system.IsFinished, "a glow outlived the page"));
    }

    [AvaloniaFact]
    public void UnderReducedMotionTheParticlesPagesGlowsAreAStillPictureWithNoBlendToPick()
    {
        using var reduced = ReducedMotion.On();
        var page = new ParticlesPage();
        var window = SceneHarness.Show(page, 1100, 1600);

        Assert.NotEmpty(page.GetControl<Canvas>("BlendedStill").Children);
        Assert.False(page.GetControl<ComboBox>("BlendBox").IsVisible);
        TestFrames.Tick(90);
        Assert.Null(page.GetControl<CompositorCanvas>("Blended").Scene);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheParticleBoardsSparklesFollowTheDriftingCardAsOneEmitter()
    {
        var page = new ParticlesPage();
        var window = SceneHarness.Show(page, 1100, 1600, frames: 3);
        var canvas = page.GetControl<CompositorCanvas>("BoardParticles");
        var card = page.GetControl<Border>("Card");
        var sparkles = Assert.Single(SceneHarness.ParticleSystems(canvas));
        var start = sparkles.X;

        TestFrames.Tick(120);

        Assert.Same(sparkles, Assert.Single(SceneHarness.ParticleSystems(canvas)));
        Assert.True(sparkles.X > start + 20, "the sparkles stayed behind");
        Assert.InRange(sparkles.X - SceneHarness.Center(card, canvas).X, -5, 5);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheCometsHeadRidesTheDrawnTrackAheadOfItsTailAndFliesAgainUntilThePageLeaves()
    {
        var page = new ParticlesPage();
        var window = SceneHarness.Show(page, 1100, 1600, frames: 3);
        var canvas = page.GetControl<CompositorCanvas>("Comet");
        var track = page.GetControl<Avalonia.Controls.Shapes.Path>("CometTrack").Data!;
        var pen = new Pen(Brushes.White, 3);
        var last = double.NegativeInfinity;

        var first = SceneHarness.ParticleSystems(canvas);
        for (var i = 0; i < 10; i++)
        {
            TestFrames.Tick(14);
            var systems = SceneHarness.ParticleSystems(canvas);
            Assert.Equal(2, systems.Count);
            var head = Assert.Single(systems[1].Particles.ToArray());
            Assert.True(track.StrokeContains(pen, new Point(head.X, head.Y)), $"the head left the track at {head.X:0}, {head.Y:0}");
            Assert.True(head.X > last, "the head stood still");
            Assert.Contains(systems[0].Particles.ToArray(), spark => spark.X < head.X - 5);
            last = head.X;
        }

        TestFrames.Tick(100);
        var second = SceneHarness.ParticleSystems(canvas);
        Assert.Equal(2, second.Count);
        Assert.Empty(first.Intersect(second));
        SceneHarness.Close(window);
        TestFrames.Tick(2);
        Assert.All(second, system => Assert.True(system.IsFinished, "the comet outlived the page"));
    }

    [AvaloniaFact]
    public void TheSliderSetsTheFirstSparklersInheritedVelocityMidLapAndLeavesTheSecondsAtZero()
    {
        var page = new ParticlesPage();
        var window = SceneHarness.Show(page, 1100, 1600, frames: 60);
        var canvas = page.GetControl<CompositorCanvas>("Sparklers");
        var second = Flying(canvas)[0];
        var before = At(Flying(canvas)[1]);

        foreach (var share in new[] { 1, 0.25 })
        {
            page.GetControl<Slider>("InheritSlider").Value = share;
            TestFrames.Tick(2);
            var flying = Flying(canvas);
            Assert.Same(second, flying[0]);
            Assert.Equal([0, share], flying.Select(system => system.Params.InheritVelocity));
            Assert.Equal(second.PathTime + QuarterLap, flying[1].PathTime, 6);
            var at = At(flying[1]);
            Assert.InRange(Point.Distance(before, at), 0, 25);
            before = at;
        }

        var laps = Flying(canvas);
        TestFrames.Tick(300);
        Assert.Equal(laps, Flying(canvas));
        Assert.True(second.PathTime > 4 * QuarterLap, "the first sparkler flew less than a lap");
        SceneHarness.Close(window);
        TestFrames.Tick(2);
        Assert.All(laps, system => Assert.True(system.IsFinished, "a sparkler outlived the page"));

        static Point At(ParticleSystem system) => new(system.X, system.Y);
    }

    [AvaloniaFact]
    public void PressingTakesTheFirstSparklerOverUntilReleasedWhileTheSecondFliesOn()
    {
        var page = new ParticlesPage();
        var window = SceneHarness.Show(page, 1100, 1600, frames: 3);
        var canvas = page.GetControl<CompositorCanvas>("Sparklers");
        canvas.BringIntoView();
        TestFrames.Tick(2);
        var second = Flying(canvas)[0];
        var grab = SceneHarness.Center(canvas, window) + new Vector(-60, 40);

        window.MouseDown(grab, MouseButton.Left);
        TestFrames.Tick(2);
        Assert.Same(second, Flying(canvas)[0]);
        var held = Flying(canvas)[1];
        AssertHeldAt(grab);
        Assert.Equal(0.6, held.Params.InheritVelocity);

        for (var i = 1; i <= 5; i++)
        {
            window.MouseMove(grab + new Vector(20 * i, 0));
            TestFrames.Tick(2);
            AssertHeldAt(grab + new Vector(20 * i, 0));
        }
        Assert.Same(held, Flying(canvas)[1]);

        window.MouseUp(grab + new Vector(100, 0), MouseButton.Left);
        TestFrames.Tick(2);
        Assert.DoesNotContain(held, Flying(canvas));
        AssertLapping();

        window.MouseDown(grab, MouseButton.Left);
        TestFrames.Tick(2);
        var last = SceneHarness.ParticleSystems(canvas);
        var host = (ScrollViewer)page.Parent!;
        host.Content = null;
        TestFrames.Tick(2);
        Assert.All(last, system => Assert.True(system.IsFinished, "a held sparkler outlived the page"));

        // Shown again, the page flies its laps once, none left from the hold it closed under, and can be taken over again.
        host.Content = page;
        TestFrames.Tick();
        canvas.BringIntoView();
        TestFrames.Tick(2);
        AssertLapping();
        window.MouseUp(grab, MouseButton.Left);
        window.MouseDown(grab, MouseButton.Left);
        TestFrames.Tick(2);
        held = Flying(canvas)[1];
        AssertHeldAt(grab);
        SceneHarness.Close(window);

        void AssertLapping()
        {
            var flying = Flying(canvas);
            Assert.Equal(2, flying.Count);
            Assert.All(flying, system => Assert.True(system.Params.Along?.Loop.IsInfinite, "a sparkler does not lap"));
            Assert.Equal(flying[0].PathTime + QuarterLap, flying[1].PathTime, 6);
        }

        void AssertHeldAt(Point at)
        {
            var point = window.TranslatePoint(at, canvas)!.Value;
            Assert.Null(held.Params.Along);
            Assert.Equal(point.X, held.X, 3);
            Assert.Equal(point.Y, held.Y, 3);
        }
    }

    [AvaloniaFact]
    public void TurningReducedMotionOnWithTheParticlesPageOpenSwapsEveryEffectForItsStillAndOffBringsThemBack()
    {
        var page = new ParticlesPage();
        var window = SceneHarness.Show(page, 1100, 1600, frames: 3);
        string[] canvases = ["Fire", "Blended", "Comet", "Sparklers", "BoardParticles", "BehindSheet"];
        string[] stills = ["FireStill", "BlendedStill", "CometStill", "SparklerStill"];
        var card = page.GetControl<Border>("Card");
        AssertFull();
        var running = canvases.SelectMany(name => Flying(page.GetControl<CompositorCanvas>(name))).ToList();
        var reduced = ReducedMotion.On();
        try
        {
            TestFrames.Tick(3);
            Assert.All(running, system => Assert.True(system.IsFinished, "an effect ran on under reduced motion"));
            Assert.All(canvases, name => Assert.Empty(Flying(page.GetControl<CompositorCanvas>(name))));
            Assert.Empty(SceneHarness.ParticleOverlays(page).SelectMany(Flying));
            Assert.All(stills, name => Assert.NotEmpty(page.GetControl<Canvas>(name).Children));
            Assert.False(page.GetControl<ComboBox>("BlendBox").IsVisible);
            Assert.False(page.GetControl<Slider>("InheritSlider").IsEffectivelyVisible);
            Assert.NotEmpty(Presto.GetAnimations(page.GetControl<Border>("OverSheet")));
            TestFrames.Tick(60);
            Assert.Equal(0, SceneHarness.At(card));
        }
        finally
        {
            reduced.Dispose();
        }

        TestFrames.Tick(3);
        AssertFull();
        SceneHarness.Close(window);

        void AssertFull()
        {
            Assert.All(canvases, name => Assert.NotEmpty(Flying(page.GetControl<CompositorCanvas>(name))));
            Assert.NotEmpty(SceneHarness.ParticleOverlays(page).SelectMany(Flying));
            Assert.All(stills, name => Assert.Empty(page.GetControl<Canvas>(name).Children));
            Assert.True(page.GetControl<ComboBox>("BlendBox").IsVisible);
            Assert.True(page.GetControl<Slider>("InheritSlider").IsEffectivelyVisible);
            var x = SceneHarness.At(card);
            TestFrames.Tick(10);
            Assert.NotEqual(x, SceneHarness.At(card));
        }
    }

    [AvaloniaFact]
    public void TheParticlePlaygroundsSpinPickerSetsSpinOverLifeAndPrintsIt()
    {
        var page = new ParticlesPage();
        var window = SceneHarness.Show(page, 1100, 1000);
        var picker = page.GetControl<ComboBox>("SpinBox");
        var code = page.GetControl<CodePanel>("Code");
        Assert.DoesNotContain("SpinOverLife", code.Code);

        picker.SelectedIndex = 1;
        Assert.Contains("SpinOverLife = new(1, 0, Eases.OutQuad),", code.Code);
        var settles = Emitted();
        Assert.Equal((1, 0, 0.25), (settles.From, settles.To, settles.At(0.5)));

        picker.SelectedIndex = 2;
        Assert.Contains("SpinOverLife = new(1, -1),", code.Code);
        var reverses = Emitted();
        Assert.Equal((1, -1, 0), (reverses.From, reverses.To, reverses.At(0.5)));

        picker.SelectedIndex = 0;
        Assert.DoesNotContain("SpinOverLife", code.Code);
        SceneHarness.Click(window, Button(page, "Emit"));
        TestFrames.Tick(2);
        Assert.Null(SceneHarness.ParticleSystems(page.GetControl<CompositorCanvas>("Particles"))[^1].Params.SpinOverLife);
        SceneHarness.Close(window);

        ParticleCurve Emitted()
        {
            SceneHarness.Click(window, Button(page, "Emit"));
            TestFrames.Tick(2);
            return SceneHarness.ParticleSystems(page.GetControl<CompositorCanvas>("Particles"))[^1].Params.SpinOverLife!;
        }
    }

    [AvaloniaFact]
    public void UnderReducedMotionTheParticlesPagesCometAndSparklersAreStillPicturesThatCannotBeTakenOver()
    {
        using var reduced = ReducedMotion.On();
        var page = new ParticlesPage();
        var window = SceneHarness.Show(page, 1100, 1600);
        var canvas = page.GetControl<CompositorCanvas>("Sparklers");
        canvas.BringIntoView();
        TestFrames.Tick(2);

        SceneHarness.Drag(window, SceneHarness.Center(canvas, window), new Vector(60, 0));

        Assert.NotEmpty(page.GetControl<Canvas>("CometStill").Children);
        Assert.NotEmpty(page.GetControl<Canvas>("SparklerStill").Children);
        Assert.False(page.GetControl<Slider>("InheritSlider").IsEffectivelyVisible);
        Assert.Null(page.GetControl<CompositorCanvas>("Comet").Scene);
        Assert.Null(canvas.Scene);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void OverTheOpenSheetTheOverlayBadgeSparklesAndTheOneInACanvasBeneathItIsCovered()
    {
        var page = ShowBadges(out var window);
        var (over, under) = (page.GetControl<Border>("OverSheet"), page.GetControl<Border>("UnderSheet"));
        SceneHarness.Click(window, page.GetControl<Control>("SheetToggle"));
        TestFrames.Tick(120);

        Assert.All(BadgeSystems(page), system => Assert.True(system.Live > 0, "a badge stopped sparkling"));
        Assert.True(SheetPixels(over) > 0, "the overlay's sparkles are under the sheet");
        Assert.Equal(0, SheetPixels(under));
        SceneHarness.Close(window);

        int SheetPixels(Border badge) => SceneHarness.CountPixels(window, SceneHarness.Slot(badge, window), Palette.SurfaceHigh.Color);
    }

    [AvaloniaFact]
    public void SwitchingTheFramedPageEndsBothBadgesSparklesAndSwitchingBackStartsNewOnes()
    {
        var page = ShowBadges(out var window);
        var first = BadgeSystems(page);
        var button = page.GetControl<Button>("SwitchPage");

        SceneHarness.Click(window, button);
        TestFrames.Tick(2);
        Assert.False(page.GetControl<Control>("BadgePage").IsVisible);
        Assert.All(first, system => Assert.True(system.IsFinished, "a badge's sparkles outlived its page"));

        SceneHarness.Click(window, button);
        TestFrames.Tick(20);
        var second = BadgeSystems(page);
        Assert.Empty(first.Intersect(second));
        Assert.All(second, system => Assert.True(system.Live > 0, "a badge did not sparkle again"));

        SceneHarness.Close(window);
        TestFrames.Tick(2);
        Assert.All(second, system => Assert.True(system.IsFinished, "a badge's sparkles outlived its page"));
    }

    [AvaloniaFact]
    public void TheOverlayBadgesSparklesStayOnItAsThePageScrolls()
    {
        var page = ShowBadges(out var window);
        var badge = page.GetControl<Border>("OverSheet");
        var before = SceneHarness.Center(badge, window);

        ((ScrollViewer)page.Parent!).Offset -= new Vector(0, 200);
        TestFrames.Tick(2);

        var after = SceneHarness.Center(badge, window);
        Assert.Equal(before.Y + 200, after.Y, 3);
        var system = BadgeSystems(page)[0];
        Assert.Equal(after.X, system.X, 3);
        Assert.Equal(after.Y, system.Y, 3);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void UnderReducedMotionTheBadgesPulseAndEmitNothing()
    {
        using var reduced = ReducedMotion.On();
        var page = new ParticlesPage();
        var window = SceneHarness.Show(page, 1100, 1600, frames: 3);

        Assert.NotEmpty(Presto.GetAnimations(page.GetControl<Border>("OverSheet")));
        Assert.NotEmpty(Presto.GetAnimations(page.GetControl<Border>("UnderSheet")));
        Assert.Empty(SceneHarness.ParticleOverlays(page));
        Assert.Null(page.GetControl<CompositorCanvas>("BehindSheet").Scene);
        SceneHarness.Close(window);
    }

    private static ParticlesPage ShowBadges(out Window window)
    {
        var page = new ParticlesPage();
        window = SceneHarness.Show(page, 1100, 1600);
        page.GetControl<Control>("BehindSheet").BringIntoView();
        TestFrames.Tick(20);
        return page;
    }

    // The overlay badge's system, then that of the one with a canvas.
    private static ParticleSystem[] BadgeSystems(ParticlesPage page) =>
    [
        Assert.Single(SceneHarness.ParticleSystems(Assert.Single(SceneHarness.ParticleOverlays(page)))),
        Assert.Single(SceneHarness.ParticleSystems(page.GetControl<CompositorCanvas>("BehindSheet"))),
    ];

    // The amber sparkler's Offset: a quarter of the page's 3 600 ms lap.
    private const double QuarterLap = 900;

    // The systems still emitting; a stopped one lets its last sparks finish.
    private static List<ParticleSystem> Flying(CompositorCanvas canvas) =>
        [.. SceneHarness.ParticleSystems(canvas).Where(system => EmittingOf(system))];

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_emitting")]
    private static extern ref bool EmittingOf(ParticleSystem system);

    // The board's other systems are the card's sparkles, which stream.
    private static List<ParticleSystem> BurstSystems(CompositorCanvas canvas) =>
        [.. SceneHarness.ParticleSystems(canvas).Where(system => system.Params.Burst > 0)];

    [AvaloniaFact]
    public void TheFollowBindingsSceneEasesToANewTargetAndSnapsUnderReducedMotion()
    {
        var page = new ValueDrivenPage();
        var window = SceneHarness.Show(page, 1100, 1600);
        var bar = page.GetControl<Border>("Bar");
        var badge = page.GetControl<Border>("Badge");
        var needle = page.GetControl<Panel>("Needle");
        var model = (ValueDrivenViewModel)page.DataContext!;
        Assert.Equal(121, bar.Width, 6);
        Assert.Equal(13.5, SceneHarness.At(needle, "Rotate"), 6);

        model.Target = 28;
        TestFrames.Tick(4);
        Assert.InRange(bar.Width, 122, 197);
        Assert.InRange(badge.Margin.Left, 122, 197);
        Assert.InRange(SceneHarness.At(needle, "Rotate"), 14, 107);
        TestFrames.Tick(180);
        Assert.Equal(198, bar.Width, 3);
        Assert.Equal(198, badge.Margin.Left, 3);
        Assert.Equal(108, SceneHarness.At(needle, "Rotate"), 3);

        Presto.Defaults.ReducedMotion = true;
        try
        {
            model.Target = 12;
            Assert.Equal(22, bar.Width, 6);
            Assert.Equal(22, badge.Margin.Left, 6);
        }
        finally
        {
            Presto.Defaults.ReducedMotion = false;
            SceneHarness.Close(window);
        }
    }

    [AvaloniaFact]
    public void TheFollowBindingsStagesPrintTheirMarkupAndModel()
    {
        var page = new ValueDrivenPage();
        var scene = page.GetControl<CodeTabs>("SceneCode");
        Assert.All(
            [Snippets.ValueDrivenGlow, Snippets.ValueDrivenNeedle, Snippets.ValueDrivenBadge, Snippets.ValueDrivenBar],
            snippet => Assert.Contains(snippet, scene.Xaml));
        Assert.Contains(Snippets.ValueDrivenModel, scene.CSharp);
        Assert.Contains("Timing => Presto.Build().Ease(Springs.Gentle);", scene.CSharp);
        Assert.Equal(Snippets.ValueDrivenRow, page.GetControl<CodePanel>("RowCode").Code);

        ((ValueDrivenViewModel)page.DataContext!).TimingIndex = 2;
        Assert.Contains("Timing => Presto.Build().Ease(Springs.Bouncy);", scene.CSharp);
    }

    private static List<string> Log(ItemsControl moments) =>
        moments.Items.Cast<(string Moment, Avalonia.Media.IBrush Tint, string Detail)>().Select(entry => $"{entry.Moment} {entry.Detail}").ToList();

    [AvaloniaFact]
    public void ADraggableCardsCheckBoxTogglesWithoutDraggingTheCard()
    {
        var page = new DraggablePage();
        var window = SceneHarness.Show(page, 900, 900);
        var card = page.GetControl<Border>("SpringCard");
        var check = page.GetControl<CheckBox>("SpringCheck");

        SceneHarness.Click(window, check);

        Assert.True(check.IsChecked);
        Assert.True(card.RenderTransform?.Value.IsIdentity ?? true, "pressing the CheckBox dragged the card");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheInertiaReleaseCoastsTheCardOntoTheGridInsideTheStage()
    {
        var page = new DraggablePage();
        var window = SceneHarness.Show(page, 900, 900);
        var card = page.GetControl<Border>("SpringCard");
        page.GetControl<ComboBox>("ReleaseBox").SelectedIndex = 1;
        var grab = SceneHarness.Center(card, window);

        window.MouseDown(grab, MouseButton.Left);
        for (var i = 1; i <= 4; i++)
        {
            window.MouseMove(grab + new Vector(15 * i, 0));
            TestFrames.Tick();
        }
        window.MouseUp(grab + new Vector(60, 0), MouseButton.Left);
        TestFrames.Tick(240);

        var x = (double)PrestoAvalonia.Get(card, "X")!;
        var max = page.GetControl<Canvas>("Stage").Bounds.Width - card.Bounds.Width - Canvas.GetLeft(card);
        Assert.True(x > 60, $"the card did not coast past the pointer ({x})");
        Assert.True(x % 40 == 0 || Math.Abs(x - max) < 1e-6, $"the card rested off the grid and off the bound ({x}, max {max})");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ATouchDownASliderScrollsItsListAndOneAcrossDragsIt()
    {
        var page = new DraggablePage();
        var window = SceneHarness.Show(page, 900, 900);
        var list = page.GetControl<ScrollViewer>("TouchList");
        var knob = (Border)((Border)page.GetControl<StackPanel>("Tracks").Children[0]).Child!;
        list.BringIntoView();
        TestFrames.Tick();

        var touch = new Touch(window);
        touch.Drag(TestFrames.Source, SceneHarness.Center(knob, window), new Vector(0, -60), steps: 20);
        TestFrames.Tick(60);
        Assert.True(list.Offset.Y > 0, "the list did not scroll");
        Assert.Equal(0, SceneHarness.At(knob));

        var scrolled = list.Offset;
        touch.Drag(TestFrames.Source, SceneHarness.Center(knob, window), new Vector(120, 0), steps: 20);
        TestFrames.Tick(60);
        Assert.True(SceneHarness.At(knob) > 60, "the slider did not follow the finger");
        Assert.Equal(scrolled, list.Offset);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ATouchThatRestsOnTheTouchHoldCardLiftsItAndDragsIt()
    {
        var page = new DraggablePage();
        var window = SceneHarness.Show(page, 900, 900);
        var card = page.GetControl<Border>("HoldCard");
        page.GetControl<ScrollViewer>("TouchList").BringIntoView();
        TestFrames.Tick();

        var touch = new Touch(window);
        var grab = SceneHarness.Center(card, window);
        touch.Press(1, grab);
        TestFrames.Tick(40);
        Assert.Equal(1.1, SceneHarness.At(card, "Scale"));

        touch.Move(1, grab + new Vector(60, 20));
        TestFrames.Tick();
        Assert.Equal((60, 20), (SceneHarness.At(card), SceneHarness.At(card, "Y")));

        touch.Up(1, grab + new Vector(60, 20));
        TestFrames.Tick(20);
        Assert.Equal(1, SceneHarness.At(card, "Scale"));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AMouseDragCarriesAnItemToTheOtherListAndBack()
    {
        var (window, toPack, suitcase) = ShowPacking();

        CarryTo(window, toPack, "Charger", suitcase);
        Assert.DoesNotContain("Charger", toPack.Items);
        Assert.Contains("Charger", suitcase.Items);

        CarryTo(window, suitcase, "Charger", toPack);
        Assert.DoesNotContain("Charger", suitcase.Items);
        Assert.Contains("Charger", toPack.Items);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void SelectedItemsAreCarriedTogetherUnderACountAndAnUnselectedOneAlone()
    {
        var (window, toPack, suitcase) = ShowPacking();
        SceneHarness.Click(window, toPack.ContainerFromItem("Passport")!);
        SceneHarness.Click(window, toPack.ContainerFromItem("Toothbrush")!);

        Assert.Equal("1 item", CarryTo(window, toPack, "Charger", suitcase));
        Assert.Equal(["Passport", "Toothbrush"], toPack.SelectedItems!.Cast<string>());

        Assert.Equal("2 items", CarryTo(window, toPack, "Toothbrush", suitcase));
        Assert.Equal(["Charger", "Passport", "Toothbrush"], suitcase.Items.Cast<string>().TakeLast(3));
        Assert.Equal("Rain jacket", toPack.Items[0]);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ACarryThatMissesLeavesBothListsAsTheyWere()
    {
        var (window, toPack, suitcase) = ShowPacking();
        var before = (toPack.Items.ToList(), suitcase.Items.ToList());

        CarryTo(window, toPack, "Charger", toPack);

        Assert.Equal(before.Item1, toPack.Items);
        Assert.Equal(before.Item2, suitcase.Items);
        Assert.Equal(1, toPack.ContainerFromItem("Charger")!.Opacity);
        SceneHarness.Close(window);
    }

    private static (Window Window, ListBox ToPack, ListBox Suitcase) ShowPacking()
    {
        var page = new DraggablePage();
        var window = SceneHarness.Show(page, 900, 900);
        page.GetControl<ListBox>("ToPack").BringIntoView();
        TestFrames.Tick();
        return (window, page.GetControl<ListBox>("ToPack"), page.GetControl<ListBox>("Suitcase"));
    }

    // Returns what the badge read on the way.
    private static string CarryTo(Window window, ListBox from, string item, ListBox to)
    {
        var row = from.ContainerFromItem(item)!;
        var grab = SceneHarness.Center(row, window);
        window.MouseDown(grab, MouseButton.Left);
        window.MouseMove(SceneHarness.Center(to, window));
        TestFrames.Tick(4);
        Assert.Equal(.35, row.Opacity);
        var badge = Assert.Single(SceneHarness.Ghosts(window)).GetVisualDescendants().OfType<TextBlock>().Single().Text!;
        window.MouseUp(SceneHarness.Center(to, window), MouseButton.Left);
        TestFrames.Tick(120);
        Assert.Empty(SceneHarness.Ghosts(window));
        return badge;
    }

    [AvaloniaFact]
    public void FlingCoastsTheFollowerAndKeepsItOnTheStage()
    {
        var page = new AnimatablePage();
        var window = SceneHarness.Show(page, 900, 1400);
        var follower = page.GetControl<Border>("Follower");
        SceneHarness.Click(window, Button(page, "Set(\"X\", -140, 1200, \"inOutQuad\")"));
        TestFrames.Tick(20);
        var released = (double)PrestoAvalonia.Get(follower, "X")!;

        SceneHarness.Click(window, Button(page, "Fling()"));
        TestFrames.Tick(240);

        var edge = page.GetControl<Border>("FollowerStage").Bounds.Width / 2 - follower.Width / 2;
        Assert.InRange((double)PrestoAvalonia.Get(follower, "X")!, -edge - 1e-6, released - 10);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void RevertSnapsTheFollowerHomeAndTheNextSetMovesItAgain()
    {
        var page = new AnimatablePage();
        var window = SceneHarness.Show(page, 900, 1400);
        var follower = page.GetControl<Border>("Follower");
        var set = Button(page, "Set(\"X\", -140, 1200, \"inOutQuad\")");
        SceneHarness.Click(window, set);
        TestFrames.Tick(20);
        Assert.True(SceneHarness.At(follower) < -1);

        SceneHarness.Click(window, Button(page, "Revert()"));
        TestFrames.Tick();
        Assert.Equal(0, SceneHarness.At(follower));

        SceneHarness.Click(window, set);
        TestFrames.Tick(90);
        Assert.Equal(-140, SceneHarness.At(follower), 1);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TossArcsTheBallUpAndLandsItBackOnTheFloor()
    {
        var page = new AnimatablePage();
        var window = SceneHarness.Show(page, 900, 1400);
        var ball = page.GetControl<Border>("Ball");
        SceneHarness.Click(window, Button(page, "Toss"));
        TestFrames.Tick(20);
        Assert.True((double)PrestoAvalonia.Get(ball, "Y")! < -40, "the ball did not rise");

        TestFrames.Tick(60);
        Assert.Equal(0, (double)PrestoAvalonia.Get(ball, "Y")!, 6);
        Assert.InRange((double)PrestoAvalonia.Get(ball, "X")!, 200, 220);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void EveryCatalogEaseAndTypedEaseFormPlots()
    {
        var page = new EasesPage();
        var window = SceneHarness.Show(page, 900, 900);
        var box = page.GetControl<ComboBox>("EaseBox");
        var dot = page.GetControl<Border>("Dot");
        for (var i = 0; i < box.ItemCount; i++)
        {
            box.SelectedIndex = i;
            TestFrames.Tick(3);
            Assert.InRange(dot.Margin.Bottom, 0, 160);
        }

        var status = page.GetControl<TextBlock>("StatusText");
        foreach (var typed in new[] { "wiggle(6, anticipate)", "slowMo(0.5)", "fromPath(M0,0 C.1,.6 .3,1.3 .5,1 .7,.8 .85,1.05 1,1)" })
        {
            page.GetControl<TextBox>("EaseNameBox").Text = typed;
            TestFrames.Tick();
            Assert.StartsWith("EaseParser.Parse(", status.Text);
        }

        page.GetControl<TextBox>("EaseNameBox").Text = "wiggle(0)";
        TestFrames.Tick();
        Assert.DoesNotContain("EaseParser.Parse(", status.Text);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheLikeButtonCountsAClickWhileItMoves()
    {
        var page = new AnimationBasicsPage();
        var window = SceneHarness.Show(page, 900, 600, frames: 45);
        var button = page.GetControl<Button>("LikeButton");
        Assert.False(button.RenderTransform!.Value.IsIdentity, "the button is not mid-animation");

        SceneHarness.Click(window, button);

        Assert.Equal("1", page.GetControl<TextBlock>("LikeCount").Text);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AnimationBasicsPrintsTheCallItRan()
    {
        var page = new AnimationBasicsPage();
        var window = SceneHarness.Show(page, 900, 600);
        var code = page.GetControl<CodePanel>("Code").Code;
        Assert.StartsWith("LikeButton.Animate(new()", code);
        Assert.Contains("[\"X\"] = 320", code);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void LottieRunsAndReverts()
    {
        var page = new LottiePage();
        var window = SceneHarness.Show(page, 1100, 2800, frames: 20);
        var player = page.GetControl<LottieView>("Player");
        var toggle = page.GetControl<LottieView>("Toggle");
        Assert.InRange(player.Frame, 1, 59);
        Assert.Equal("hover 0–20   on 20–40   off 40–60", page.GetControl<TextBlock>("MarkerList").Text);

        SceneHarness.Click(window, Button(page, "on"));
        TestFrames.Tick(30);
        Assert.Equal(40, toggle.Frame);

        var hover = page.GetControl<LottieView>("HoverIcon");
        window.MouseMove(SceneHarness.Center(hover, window));
        TestFrames.Tick(30);
        Assert.Equal(20, hover.Frame);
        window.MouseMove(default);
        TestFrames.Tick(30);
        Assert.Equal(0, hover.Frame);

        SceneHarness.Close(window);

        Assert.Empty(Presto.GetAnimations(player));
        Assert.Empty(Presto.GetAnimations(toggle));
    }

    [AvaloniaFact]
    public void TheTimerStopsWhenThePageDetachesAndAFreshOneRunsWhenItReturns()
    {
        var page = new TimerPage();
        var window = SceneHarness.Show(page, 900, 600, frames: 10);
        var host = window.Content;
        var currentTime = page.GetControl<TextBlock>("CurrentTimeText");
        window.Content = null;
        var stopped = currentTime.Text;
        TestFrames.Tick(10);
        Assert.Equal(stopped, currentTime.Text);

        window.Content = host;
        TestFrames.Tick(10);
        Assert.InRange(double.Parse(currentTime.Text!, CultureInfo.InvariantCulture), 1, 200);

        window.Content = null;
        var second = currentTime.Text;
        TestFrames.Tick(10);
        Assert.Equal(second, currentTime.Text);
        window.Close();
    }

    [AvaloniaFact]
    public void ThePageTransitionsAppPlaysThePickedRecipeForEachKindOfNavigation()
    {
        var page = new PageTransitionsPage();
        var window = SceneHarness.Show(page, 900, 1600, frames: 5);
        var stack = page.GetControl<NavigationPage>("Stack");
        var tabs = page.GetControl<TabbedPage>("Tabs");
        var navigationBar = NavScene.Part<Border>(stack, "PART_NavigationBar");
        var tabStrip = NavScene.Part<Border>(stack, "PART_TabStrip");
        // Held to the UI thread, where a test can read how far a page has moved.
        void Pick(string kind, int index)
        {
            page.GetControl<ComboBox>($"{kind}Picker").SelectedIndex = index;
            foreach (var transition in new[] { tabs.PageTransition, stack.PageTransition, stack.ModalTransition })
                ((PrestoPageTransition)transition!).Thread = AnimationThread.UIThread;
        }
        void Land()
        {
            TestFrames.Tick(40);
            Assert.False(stack.IsNavigating);
        }

        Pick("Tabs", 0);
        tabs.SelectedIndex = 1;
        TestFrames.Tick(12);
        var tab = Host(tabs.SelectedPage!);
        Assert.InRange(SceneHarness.At(tab, "Scale"), .921, .999);
        Assert.False(tab.IsVisualAncestorOf(tabStrip) || tab.IsVisualAncestorOf(navigationBar));
        Land();

        Pick("Tabs", 1);
        tabs.SelectedIndex = 2;
        TestFrames.Tick(4);
        Assert.True(SceneHarness.At(Host(tabs.SelectedPage!)) > 0);
        Land();
        tabs.SelectedIndex = 0;
        TestFrames.Tick(4);
        Assert.True(SceneHarness.At(Host(tabs.SelectedPage!)) < 0);
        Land();

        var list = Host(tabs);
        SceneHarness.Click(window, PlaceRow(stack));
        TestFrames.Tick(4);
        var detail = Host(stack.CurrentPage!);
        Assert.InRange(SceneHarness.At(detail), 1, stack.Bounds.Width - 1);
        Assert.InRange(SceneHarness.At(list), -stack.Bounds.Width / 3, -1);
        Assert.False(detail.IsVisualAncestorOf(navigationBar) || list.IsVisualAncestorOf(navigationBar));
        Land();
        Assert.Equal(0, SceneHarness.At(detail));

        var strip = stack.GetVisualDescendants().OfType<Carousel>().Single();
        var grab = SceneHarness.Center(strip, window);
        window.MouseDown(grab, MouseButton.Left);
        for (var i = 1; i <= 10; i++)
        {
            window.MouseMove(grab - new Vector(i * 12, 0));
            TestFrames.Tick();
        }
        Assert.Equal(0, strip.SelectedIndex);
        Assert.InRange(SceneHarness.At(strip.ContainerFromIndex(0)!), -120, -100);
        window.MouseUp(grab - new Vector(120, 0), MouseButton.Left);
        // The carousel settles a released drag on Avalonia's own clock, which test frames do not advance.
        Assert.True(SceneHarness.WaitFor(() => strip.SelectedIndex == 1));
        Land();

        SceneHarness.Click(window, NavScene.Part<Button>(stack, "PART_BackButton"));
        TestFrames.Tick(4);
        Assert.InRange(SceneHarness.At(detail), 1, stack.Bounds.Width - 1);
        Assert.InRange(SceneHarness.At(list), -stack.Bounds.Width / 3, -1);
        Land();

        Pick("Push", 2);
        SceneHarness.Click(window, PlaceRow(stack));
        TestFrames.Tick(4);
        Assert.Equal(0, SceneHarness.At(Host(stack.CurrentPage!)));
        Assert.InRange(SceneHarness.At(Host(stack.CurrentPage!), "Scale"), .5, .999);
        Land();
        SceneHarness.Click(window, NavScene.Part<Button>(stack, "PART_BackButton"));
        Land();

        SceneHarness.Click(window, Labelled(stack, "New note"));
        TestFrames.Tick(4);
        var modal = NavScene.Part<ContentPresenter>(stack, "PART_ModalPresenter");
        Assert.InRange(SceneHarness.At(modal, "Y"), 1, stack.Bounds.Height - 1);
        Assert.True(modal.IsVisualAncestorOf(Labelled(stack, "Cancel")));
        Land();
        Assert.Equal(0, SceneHarness.At(modal, "Y"));
        SceneHarness.Click(window, Labelled(stack, "Cancel"));
        TestFrames.Tick(4);
        Assert.InRange(SceneHarness.At(modal, "Y"), 1, stack.Bounds.Height - 1);
        Land();

        Pick("Modal", 1);
        SceneHarness.Click(window, Labelled(stack, "New note"));
        TestFrames.Tick(4);
        Assert.InRange(SceneHarness.At(modal), 1, stack.Bounds.Width - 1);
        Assert.Equal(0, SceneHarness.At(modal, "Y"));
        Land();
        SceneHarness.Close(window);

        static Control Host(Page shown) => (Control)shown.GetVisualParent()!;
        static Button PlaceRow(Visual root) => root.GetVisualDescendants().OfType<Button>().First(row => row.DataContext is Datasets.Place);
        static Button Labelled(Visual root, string content) => root.GetVisualDescendants().OfType<Button>().First(button => Equals(button.Content, content));
    }

    [AvaloniaFact]
    public void ThePageTransitionsGridPlaysEveryRecipeAndStopsLoopingUnderReducedMotion()
    {
        var page = new PageTransitionsPage();
        var window = SceneHarness.Show(page, 900, 1600);
        var tiles = page.GetControl<Panel>("Tiles").Children.OfType<PageTransitionsTile>().ToArray();
        bool OnList(PageTransitionsTile tile) => tile.GetControl<Border>("First").IsVisible;
        bool OnDetail(PageTransitionsTile tile) => tile.GetControl<Border>("Second").IsVisible;

        Assert.Equal(
            ["PageFadeThrough", "PageSharedAxis X", "PageSharedAxis Y", "PageSharedAxis Z", "PagePush", "PageCover", "PageSlide", "PageFade", "PageBloom"],
            tiles.Select(tile => tile.GetControl<TextBlock>("Heading").Text));
        Assert.All(tiles, tile => Assert.False(string.IsNullOrEmpty(tile.GetControl<TextBlock>("Use").Text)));
        TestFrames.Tick(3);
        Assert.All(tiles, tile => Assert.True(OnList(tile) && OnDetail(tile)));
        TestFrames.Tick(70);
        Assert.All(tiles, tile => Assert.True(!OnList(tile) && OnDetail(tile)));
        TestFrames.Tick(100);
        Assert.All(tiles, tile => Assert.True(OnList(tile) && !OnDetail(tile)));

        using var reduced = ReducedMotion.On();
        TestFrames.Tick(40);
        Assert.All(tiles, tile => Assert.True(!OnList(tile) && OnDetail(tile)));
        TestFrames.Tick(300);
        Assert.All(tiles, tile => Assert.True(!OnList(tile) && OnDetail(tile)));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AReplayInsideAStepOfThePageTransitionsGridIsDroppedAndTheNextOneStepsBack()
    {
        using var reduced = ReducedMotion.On();
        var page = new PageTransitionsPage();
        var window = SceneHarness.Show(page, 900, 1600);
        var tile = page.GetControl<Panel>("Tiles").Children.OfType<PageTransitionsTile>().First();
        var (list, detail) = (tile.GetControl<Border>("First"), tile.GetControl<Border>("Second"));

        SceneHarness.Click(window, Button(page, "Replay"));
        Assert.True(list.IsVisible && detail.IsVisible);
        TestFrames.Tick(40);
        Assert.True(!list.IsVisible && detail.IsVisible);

        SceneHarness.Click(window, Button(page, "Replay"));
        TestFrames.Tick(40);
        Assert.True(list.IsVisible && !detail.IsVisible);
        SceneHarness.Close(window);
    }

    private static void Smoke(UserControl page, string targetName, bool play = false)
    {
        var window = SceneHarness.Show(page, 900, 900);
        var target = page.GetControl<Control>(targetName);
        if (play)
            SceneHarness.Click(window, Button(page, "Play"));
        TestFrames.Tick(60);
        Assert.False(target.RenderTransform!.Value.IsIdentity, $"{targetName} never moved");

        SceneHarness.Close(window);

        Assert.True(target.RenderTransform?.Value.IsIdentity ?? true, $"{targetName} kept its animated transform");
    }

    private static Button Button(Control page, string content) =>
        page.GetLogicalDescendants().OfType<Button>().First(button => Equals(button.Content, content));
}
