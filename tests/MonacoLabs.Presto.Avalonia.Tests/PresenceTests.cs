using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// <see cref="Presence"/> and <see cref="PrestoAvalonia.AnimateExit"/> (MOTION-GAPS-PLAN §3): a leaving element's exit plays
/// on a ghost in the window's overlay. Leaving elements are red, measured in pixels of the rendered frame.
/// </summary>
public sealed class PresenceTests : CompositorTestBase
{
    private static readonly AnimationBuilder Fade = Presto.Build().Opacity(to: 0).Duration(200).Ease("linear");

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ARemovedPanelChildLeavesAGhostInItsSlotUntilItsExitEnds(AnimationThread thread)
    {
        var item = Leaving();
        var (window, panel) = Show(new Border { Height = 30 }, item);
        PrestoAvalonia.SetThread(panel, thread);
        var slot = SlotOf(item);

        panel.Children.Remove(item);
        Tick();

        Assert.Equal(slot, Box(window));
        ExitOf(Assert.Single(GhostImages(window)), thread);

        Frames.Advance(250, 16);
        Tick();

        Assert.Null(Extent(window, Colors.Red));
        Assert.Empty(Ghosts(window));
    }

    [AvaloniaFact]
    public void AnItemRemovedFromItsCollectionLeavesAGhost()
    {
        var items = new ObservableCollection<string> { "stays", "leaves" };
        var list = new ItemsControl
        {
            ItemsSource = items,
            ItemTemplate = new FuncDataTemplate<string>((item, _) =>
            {
                var row = new Border { Height = 20, Width = 40, HorizontalAlignment = HorizontalAlignment.Left, Background = item == "leaves" ? Brushes.Red : Brushes.Blue };
                Presence.SetExit(row, Fade);
                return row;
            }),
        };
        var (window, _) = Show(list);
        var slot = Extent(window, Colors.Red)!.Value;

        items.Remove("leaves");
        Tick();

        Assert.Equal(slot, Box(window));
    }

    [AvaloniaFact]
    public void AGhostKeepsTheStylesAndResourcesTheRemovedItemHad()
    {
        var items = new ObservableCollection<string> { "stays", "leaves" };
        var list = new ItemsControl
        {
            ItemsSource = items,
            ItemTemplate = new FuncDataTemplate<string>((item, _) =>
            {
                var row = new Border { Height = 20, Width = 40, HorizontalAlignment = HorizontalAlignment.Left, Classes = { item } };
                Presence.SetExit(row, Fade);
                return row;
            }),
        };
        var window = new Window { Content = new StackPanel { Children = { list } }, Background = Brushes.White, Width = 100, Height = 100 };
        window.Resources["Leaving"] = Brushes.Red;
        window.Styles.Add(new Style(x => x.OfType<ItemsControl>().Descendant().OfType<Border>().Class("leaves"))
        {
            Setters = { new Setter(Border.BackgroundProperty, new DynamicResourceExtension("Leaving")) },
        });
        window.Show();
        Tick();
        var slot = Box(window);

        items.Remove("leaves");
        Tick();

        Assert.Equal(slot, Box(window));
        Assert.Equal(1, list.ItemCount);
    }

    [AvaloniaFact]
    public void ReplacedContentLeavesAGhostBesideTheNewContent()
    {
        var host = new ContentControl { Content = Leaving() };
        var (window, _) = Show(host);
        var slot = Box(window);

        host.Content = new Border { Width = 40, Height = 20, Background = Brushes.Blue, HorizontalAlignment = HorizontalAlignment.Right };
        Tick();

        Assert.Equal(slot, Box(window));
        Assert.NotNull(Extent(window, Colors.Blue));
    }

    [AvaloniaFact]
    public void RemovingTheWholeViewAnElementLivesInLeavesNoGhost()
    {
        var view = new StackPanel { Children = { Leaving(), new Border { Height = 20 } } };
        var (window, panel) = Show(view);

        panel.Children.Remove(view);
        Tick();

        Assert.Null(Extent(window, Colors.Red));
        Assert.Empty(Ghosts(window));
    }

    [AvaloniaFact]
    public void ClosingTheWindowLeavesNoGhost()
    {
        var (window, _) = Show(Leaving());
        var overlay = OverlayLayer.GetOverlayLayer(window)!;

        window.Close();

        Assert.DoesNotContain(overlay.Children, child => child is Canvas);
    }

    [AvaloniaFact]
    public void AGhostLeavingAScrolledListIsClippedToTheViewport()
    {
        var item = Leaving();
        var content = new StackPanel { Children = { new Border { Height = 40 }, item, new Border { Height = 200 } } };
        var scroller = new ScrollViewer { Height = 50, VerticalAlignment = VerticalAlignment.Top, Content = content };
        var (window, _) = Show(scroller);
        var visible = Box(window);

        content.Children.Remove(item);
        Tick();

        Assert.Equal(new Rect(0, 40, 40, 10), visible);
        Assert.Equal(visible, Box(window));
    }

    [AvaloniaFact]
    public void AnimateExitGhostsAnAttachedControlThatIsThenRemoved()
    {
        var item = new Border { Width = 40, Height = 20, Background = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Left };
        var (window, panel) = Show(new Border { Height = 30 }, item);
        var slot = SlotOf(item);

        var exit = PrestoAvalonia.AnimateExit(item, Fade);
        panel.Children.Remove(item);
        Tick();

        Assert.NotNull(exit);
        Assert.Equal(slot, Box(window));
        Assert.Null(PrestoAvalonia.AnimateExit(item, Fade));
    }

    [AvaloniaFact]
    public void AnimateExitGhostsNothingHiddenOrAtOpacityZeroItselfOrThroughAnAncestor()
    {
        Border Red() => new() { Width = 40, Height = 20, Background = Brushes.Red };
        Border hidden = Red(), transparent = Red(), underHidden = Red(), underTransparent = Red();
        hidden.IsVisible = false;
        transparent.Opacity = 0;
        var (window, _) = Show(hidden, transparent, new Border { IsVisible = false, Child = underHidden }, new Border { Opacity = 0, Child = underTransparent });

        Assert.All(new[] { hidden, transparent, underHidden, underTransparent }, control => Assert.Null(PrestoAvalonia.AnimateExit(control, Fade)));
        Assert.Empty(Ghosts(window));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void CancelingTheExitRemovesTheGhost(AnimationThread thread)
    {
        var item = new Border { Width = 40, Height = 20, Background = Brushes.Red };
        var (window, _) = Show(item);

        PrestoAvalonia.SetThread(item, thread);
        var exit = PrestoAvalonia.AnimateExit(item, Fade)!;
        var ghost = Assert.Single(GhostImages(window));
        Assert.Equal(thread == AnimationThread.PreferCompositor, exit.OnCompositor);
        ExitOf(ghost, thread);

        exit.Cancel();
        Tick();

        Assert.Empty(Ghosts(window));
        Assert.Null(ghost.Source);
        Assert.Null(FadeOf(ghost));
        Assert.False(exit.Then().IsCompleted);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void TheExitPlaysOnTheGhost(AnimationThread thread)
    {
        var item = Leaving();
        var (window, panel) = Show(item);

        PrestoAvalonia.SetThread(panel, thread);
        panel.Children.Remove(item);
        Tick();
        Run(6);

        var ghost = Assert.Single(GhostImages(window));
        ExitOf(ghost, thread);
        Assert.InRange(OpacityOf(ghost), .3, .7);
        Assert.InRange(Row(window, 10)[10].G, 80, 180);
        Assert.Equal(1, item.Opacity);
    }

    [AvaloniaFact]
    public void ABlurExitBlursTheGhostAndLeavesTheElementUntouched()
    {
        var item = new Border { Width = 40, Height = 20, Background = Brushes.Red };
        var (window, _) = Show(item);

        PrestoAvalonia.AnimateExit(item, Presto.Build().Blur(to: 10).Duration(200).Ease(Eases.None));
        Frames.Advance(100, 16);
        Tick();

        var ghost = Assert.Single(GhostImages(window));
        Assert.InRange(Assert.IsType<BlurEffect>(ghost.Effect).Radius, 3, 7);
        Assert.Null(item.Effect);
    }

    [AvaloniaFact]
    public void AGhostIsDrawnWhereTheElementsRenderTransformHadMovedIt()
    {
        var item = Leaving();
        var (window, panel) = Show(item);
        PrestoAvalonia.Set(item, new() { ["X"] = 20, ["Scale"] = .5 });
        Tick();
        var drawn = Box(window);

        panel.Children.Remove(item);
        Tick();

        Assert.Equal(drawn, Box(window));
    }

    [AvaloniaFact]
    public void AClippingAncestorShrinkingAsTheElementLeavesKeepsItsExitStartSizeForTheGhost()
    {
        var item = Leaving();
        var clip = new Border { ClipToBounds = true, VerticalAlignment = VerticalAlignment.Top, Child = new StackPanel { Children = { new Border { Height = 30 }, item } } };
        var (window, _) = Show(clip);
        var slot = SlotOf(item);

        ((Panel)item.Parent!).Children.Remove(item);
        Tick();

        Assert.Equal(30, clip.Bounds.Height);
        Assert.Equal(slot, Box(window));
    }

    [AvaloniaFact]
    public void AZeroSizedElementLeavesNoGhost()
    {
        var item = Leaving();
        item.Width = 0;
        var (window, panel) = Show(item, new Border { Height = 20 });

        Assert.Null(PrestoAvalonia.AnimateExit(item, Fade));
        panel.Children.Remove(item);
        Tick();

        Assert.Empty(Ghosts(window));
    }

    [AvaloniaFact]
    public void TheExitCarriesThePresenceOrigin()
    {
        List<Timer> created = [];
        Presto.Engine.Diagnostics.Enabled = true;
        Presto.Engine.Diagnostics.TimerCreated += created.Add;
        try
        {
            var item = Leaving();
            var (_, panel) = Show(item, new Border { Height = 20 });

            panel.Children.Remove(item);
            Tick();

            Assert.Equal("Presence", Assert.Single(created).Origin);
        }
        finally
        {
            Presto.Engine.Diagnostics.TimerCreated -= created.Add;
        }
    }

    [AvaloniaFact]
    public void AnimateExitGhostsAPageAPrestoTransitionHosts()
    {
        var page = new Border { Width = 40, Height = 20, Background = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Left };
        var host = new TransitioningContentControl { PageTransition = new PrestoPageTransition(), Content = page };
        var (window, _) = Show(host);
        var slot = SlotOf(page);

        Assert.NotNull(PrestoAvalonia.AnimateExit(page, Fade));
        Tick();

        Assert.Single(Ghosts(window));
        Assert.Equal(slot, Box(window));
    }

    [AvaloniaFact]
    public void WithoutAnExitADepartureLeavesNoGhost()
    {
        var item = new Border { Width = 40, Height = 20, Background = Brushes.Red };
        Presence.SetEnter(item, Presto.Build().Opacity(from: 0).Duration(100));
        var (window, panel) = Show(new Border { Height = 20 }, item);
        Frames.Advance(200, 16);

        panel.Children.Remove(item);
        Tick();

        Assert.Empty(Ghosts(window));
    }

    public static MatrixTheoryData<string, AnimationThread> EndsAndThreads =>
        new(["complete", "muted", "cancel", "revert", "takeover"], [AnimationThread.UIThread, AnimationThread.PreferCompositor]);

    [AvaloniaTheory]
    [MemberData(nameof(EndsAndThreads))]
    public void AGhostIsDismissedOnceHoweverItsExitEnds(string how, AnimationThread thread)
    {
        var leaving = Leaving();
        var slower = Leaving();
        Presence.SetExit(slower, Fade.With(b => b.Duration(1000)));
        var host = new StackPanel { [PrestoAvalonia.ThreadProperty] = thread, Children = { leaving, slower } };
        Presence.SetMode(host, PresenceMode.Wait);
        var (window, _) = Show(host);
        var incoming = new Border { Width = 40, Height = 20, Background = Brushes.Blue };
        Presence.SetEnter(incoming, Presto.Build().Opacity(from: 0).Duration(100));
        host.Children.Clear();
        host.Children.Add(incoming);
        Tick();
        var ghost = GhostImages(window)[0];
        var bitmap = Assert.IsType<WriteableBitmap>(ghost.Source);
        var exit = ExitOf(ghost, thread);
        var compositor = FadeOf(ghost);
        Frames.Advance(100, 16);
        Assert.Equal(2, Ghosts(window).Count);

        switch (how)
        {
            case "complete":
                Frames.Advance(150, 16);
                break;
            case "muted" when compositor is not null:
                compositor.Seek(200, muteCallbacks: true);
                Frames.Advance(16);
                break;
            case "muted":
                exit.Complete(muteCallbacks: true);
                break;
            case "cancel":
                new ThreadedAnimation(exit, compositor).Cancel();
                break;
            case "revert":
                new ThreadedAnimation(exit, compositor).Revert();
                break;
            default:
                PrestoAvalonia.Animate(ghost, new AnimationParams { ["Opacity"] = 1, Duration = 100 }, thread);
                break;
        }
        new ThreadedAnimation(exit, compositor).Cancel();

        Assert.Single(Ghosts(window));
        Assert.Throws<ObjectDisposedException>(() => bitmap.Lock());
        Assert.Equal(0, incoming.Opacity);
        RunUntil(() => Ghosts(window).Count == 0);
        Frames.Advance(200, 16);
        Assert.Equal(1, OpacityOf(incoming));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, false)]
    [InlineData(AnimationThread.PreferCompositor, false)]
    [InlineData(AnimationThread.UIThread, true)]
    [InlineData(AnimationThread.PreferCompositor, true)]
    public void ExitGhostDisposesBitmapWhenOverlayIsClearedBeforeDismiss(AnimationThread thread, bool beforeItStarts)
    {
        var host = new ContentControl { Content = Leaving(), [PrestoAvalonia.ThreadProperty] = thread };
        Presence.SetMode(host, PresenceMode.Wait);
        var (window, _) = Show(host);
        var incoming = new Border { Width = 40, Height = 20, Background = Brushes.Blue };

        host.Content = incoming;
        if (!beforeItStarts)
            Tick();

        Assert.Equal(0, incoming.Opacity);
        var ghost = Assert.Single(GhostImages(window));
        var bitmap = Assert.IsType<WriteableBitmap>(ghost.Source);

        if (!beforeItStarts)
            ExitOf(ghost, thread);

        OverlayLayer.GetOverlayLayer(window)!.Children.Clear();
        if (beforeItStarts)
        {
            Tick();
            ExitOf(ghost, AnimationThread.UIThread);
        }
        Frames.Advance(250, 16);
        Tick();

        Assert.Null(ghost.Source);
        Assert.Throws<ObjectDisposedException>(() => bitmap.Lock());
        Assert.Equal(1, incoming.Opacity);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    [InlineData(AnimationThread.Compositor)]
    public void ExitGhostStartExceptionDisposesBitmapRemovesHostAndReleasesWait(AnimationThread thread)
    {
        var badExit = Presto.Build().Property("NoSuchProperty", 1).Duration(100);
        var leaving = new Border { Width = 40, Height = 20, Background = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Left };
        Presence.SetExit(leaving, badExit);
        var host = new ContentControl { Content = leaving, [PrestoAvalonia.ThreadProperty] = thread };
        Presence.SetMode(host, PresenceMode.Wait);
        var (window, _) = Show(host);
        var incoming = new Border { Width = 40, Height = 20, Background = Brushes.Blue };

        host.Content = incoming;

        Assert.Equal(0, incoming.Opacity);
        var ghost = Assert.Single(GhostImages(window));
        var bitmap = Assert.IsType<WriteableBitmap>(ghost.Source);

        Assert.ThrowsAny<Exception>(() => Dispatcher.UIThread.RunJobs());

        Assert.Empty(Ghosts(window));
        Assert.Null(ghost.Source);
        Assert.Throws<ObjectDisposedException>(() => bitmap.Lock());
        Assert.Equal(1, incoming.Opacity);
    }

    [AvaloniaFact]
    public void MultiGhostBatchStartExceptionStartsRemainingGhostsReleasesWaitAndRunsShown()
    {
        var badExit = Presto.Build().Property("NoSuchProperty", 1).Duration(100);
        var enter = Presto.Build().Opacity(from: 0).Duration(100).Ease("linear");
        var bad = new Border { Width = 40, Height = 20, Background = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Left };
        Presence.SetExit(bad, badExit);
        var good = Leaving();
        var shown = new Border { Width = 40, Height = 20, Background = Brushes.Green, IsVisible = false };
        Presence.SetEnter(shown, enter);
        var otherShown = new Border { Width = 40, Height = 20, Background = Brushes.Yellow, IsVisible = false };
        Presence.SetEnter(otherShown, enter);
        var otherHost = new Border { Child = otherShown };
        Presence.SetMode(otherHost, PresenceMode.Wait);
        var secondBatchGood = Leaving();
        var secondPanel = new StackPanel { Children = { secondBatchGood } };
        var (window, panel) = Show(bad, good, shown, otherHost, secondPanel);
        Presence.SetMode(panel, PresenceMode.Wait);

        // Queue shown entries before any exit runs so both land in s_shown for EndTurn().
        shown.IsVisible = true;
        otherShown.IsVisible = true;
        panel.Children.Remove(bad);
        panel.Children.Remove(good);
        secondPanel.Children.Remove(secondBatchGood);

        var ghosts = GhostImages(window);
        Assert.Equal(3, ghosts.Count);
        var bitmaps = ghosts.ConvertAll(ghost => Assert.IsType<WriteableBitmap>(ghost.Source));

        Assert.ThrowsAny<Exception>(() => Dispatcher.UIThread.RunJobs());

        // The throwing first ghost was dismissed; remaining ghosts in this batch and the next batch still started.
        Assert.Equal(2, Ghosts(window).Count);
        Assert.Null(ghosts[0].Source);
        Assert.Throws<ObjectDisposedException>(() => bitmaps[0].Lock());
        Assert.NotNull(ghosts[1].Source);
        Assert.NotNull(ghosts[2].Source);
        Assert.Equal(0, shown.Opacity);
        // EndTurn() still drained s_shown: otherShown (under a host with no exits) started its entrance.
        Assert.Equal(0, otherShown.Opacity);
        Frames.Advance(100, 16);
        Assert.Equal(1, otherShown.Opacity);
        // good is halfway through its 200ms fade, so Wait on panel is still active.
        Assert.Equal(0, shown.Opacity);

        // Once the remaining exits finish, their ghosts and bitmaps are cleaned up, Wait releases, and shown enters.
        Frames.Advance(150, 16);
        Tick();

        Assert.Empty(Ghosts(window));
        Assert.Null(ghosts[1].Source);
        Assert.Throws<ObjectDisposedException>(() => bitmaps[1].Lock());
        Assert.Null(ghosts[2].Source);
        Assert.Throws<ObjectDisposedException>(() => bitmaps[2].Lock());
        Frames.Advance(120, 16);
        Tick();
        Assert.Equal(1, shown.Opacity);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, false)]
    [InlineData(AnimationThread.PreferCompositor, false)]
    [InlineData(AnimationThread.UIThread, true)]
    [InlineData(AnimationThread.PreferCompositor, true)]
    public void ClosingTheWindowMidExitOrBeforeItStartsStillDismissesTheGhost(AnimationThread thread, bool beforeItStarts)
    {
        var item = Leaving();
        var (window, panel) = Show(item);
        PrestoAvalonia.SetThread(panel, thread);
        panel.Children.Remove(item);
        var ghost = Assert.Single(GhostImages(window));
        if (!beforeItStarts)
        {
            Tick();
            Run(3);
            ExitOf(ghost, thread);
        }

        window.Close();
        Dispatcher.UIThread.RunJobs();
        if (beforeItStarts)
            ExitOf(ghost, AnimationThread.UIThread);
        Frames.Advance(250, 16);

        Assert.Null(ghost.Source);
        Assert.Null(FadeOf(ghost));
    }

    public static MatrixTheoryData<FlowDirection, FlowDirection, AnimationThread> Directions => new(
        [FlowDirection.LeftToRight, FlowDirection.RightToLeft],
        [FlowDirection.LeftToRight, FlowDirection.RightToLeft],
        [AnimationThread.UIThread, AnimationThread.PreferCompositor]);

    [AvaloniaTheory]
    [MemberData(nameof(Directions))]
    public void AnExitStandsOnItsElementUnderEitherFlowDirection(FlowDirection window, FlowDirection panel, AnimationThread thread)
    {
        foreach (var hidden in (bool[])[false, true])
        {
            var item = Striped();
            Presence.SetExit(item, Presto.Build().Opacity(from: 1, to: 1).Duration(2000));
            Presence.SetExitOnHide(item, hidden);
            Presence.SetHideMode(item, PresenceHideMode.Ghost);
            var (shown, parent) = ShowDirected(window, panel, item);
            PrestoAvalonia.SetThread(parent, thread);
            var drawn = Capture(shown);

            if (hidden)
                item.IsVisible = false;
            else
                parent.Children.Remove(item);
            Tick();

            ExitOf(Assert.Single(GhostImages(shown)), thread);
            Assert.Equal(drawn, Capture(shown));
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Directions))]
    public void AnExitMovesItsGhostTheWayItWouldHaveMovedTheElement(FlowDirection window, FlowDirection panel, AnimationThread thread)
    {
        var item = Striped();
        Presence.SetExit(item, Presto.Build().X(from: 20, to: 20).Opacity(from: 1, to: 1).Duration(2000));
        var (shown, parent) = ShowDirected(window, panel, item);
        PrestoAvalonia.SetThread(parent, thread);
        var rest = Box(shown);
        PrestoAvalonia.Set(item, new() { ["X"] = 20 });
        Tick();
        var moved = Capture(shown);
        Assert.Equal(panel == FlowDirection.RightToLeft ? -20 : 20, Box(shown).X - rest.X);
        PrestoAvalonia.Set(item, new() { ["X"] = 0 });
        Tick();

        parent.Children.Remove(item);
        Tick();

        ExitOf(Assert.Single(GhostImages(shown)), thread);
        Assert.Equal(moved, Capture(shown));
    }

    [AvaloniaTheory]
    [InlineData(FlowDirection.LeftToRight, false)]
    [InlineData(FlowDirection.LeftToRight, true)]
    [InlineData(FlowDirection.RightToLeft, false)]
    [InlineData(FlowDirection.RightToLeft, true)]
    public void ARemovedItemsGhostStandsOnItsRowAndMovesItsWay(FlowDirection direction, bool listBox)
    {
        var items = new ObservableCollection<string> { "leaves" };
        var row = Striped();
        Presence.SetExit(row, Presto.Build().X(from: 10, to: 10).Opacity(from: 1, to: 1).Duration(2000));
        var list = listBox ? new ListBox() : new ItemsControl();
        (list.ItemsSource, list.ItemTemplate) = (items, new FuncDataTemplate<string>((_, _) => row));
        var (window, _) = ShowDirected(direction, direction, list);
        PrestoAvalonia.Set(row, new() { ["X"] = 10 });
        Tick();
        var (red, blue) = (Box(window), Extent(window, Colors.Blue));
        PrestoAvalonia.Set(row, new() { ["X"] = 0 });
        Tick();

        items.Clear();
        Tick();

        Assert.Single(GhostImages(window));
        Assert.Equal((red, blue), (Box(window), Extent(window, Colors.Blue)));
    }
    [AvaloniaTheory]
    [InlineData(FlowDirection.RightToLeft, TextAlignment.Start)]
    [InlineData(FlowDirection.LeftToRight, TextAlignment.Center)]
    [InlineData(FlowDirection.LeftToRight, TextAlignment.Right)]
    public void AGhostKeepsTheAlignmentOfItsText(FlowDirection direction, TextAlignment alignment)
    {
        var item = new Border { Height = 20, Child = new TextBlock { Text = "ab", TextAlignment = alignment } };
        Presence.SetExit(item, Presto.Build().Opacity(from: 1, to: 1).Duration(2000));
        var (window, panel) = ShowDirected(direction, direction, item);
        window.Foreground = Brushes.Red;
        Tick();
        var drawn = Ink();

        panel.Children.Remove(item);
        Tick();

        Assert.Single(GhostImages(window));
        Assert.Equal(drawn.X, Ink().X, 1d);
        Assert.Equal(drawn.Width, Ink().Width, 2d);

        Rect Ink() => Extent(window, pixel => pixel.G < 160)!.Value;
    }

    /// <summary>A red bar with a blue strip at its start, so a picture of it that is mirrored shows.</summary>
    private static Border Striped() => new()
    {
        Width = 40, Height = 20, Background = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Left,
        Child = new Border { Width = 10, Background = Brushes.Blue, HorizontalAlignment = HorizontalAlignment.Left },
    };

    private static (Window Window, StackPanel Panel) ShowDirected(FlowDirection direction, FlowDirection panelDirection, Control item)
    {
        var (window, panel) = Show(item);
        window.FlowDirection = direction;
        (panel.FlowDirection, panel.Width, panel.ClipToBounds, panel.Margin) = (panelDirection, 80, true, new Thickness(5, 10, 0, 0));
        Tick();
        return (window, panel);
    }

    private static Border Leaving()
    {
        var item = new Border { Width = 40, Height = 20, Background = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Left };
        Presence.SetExit(item, Fade);
        return item;
    }

    private static (Window Window, StackPanel Panel) Show(params Control[] children)
    {
        var panel = new StackPanel();
        panel.Children.AddRange(children);
        var window = new Window { Content = panel, Background = Brushes.White, Width = 100, Height = 100 };
        window.Show();
        Tick();
        return (window, panel);
    }
}
