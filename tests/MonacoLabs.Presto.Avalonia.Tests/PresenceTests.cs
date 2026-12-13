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

    [AvaloniaFact]
    public void ARemovedPanelChildLeavesAGhostInItsSlotUntilItsExitEnds()
    {
        var item = Leaving();
        var (window, panel) = Show(new Border { Height = 30 }, item);
        var slot = SlotOf(item);

        panel.Children.Remove(item);
        Tick();

        Assert.Equal(slot, Box(window));
        Assert.Single(Ghosts(window));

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

    [AvaloniaFact]
    public void CancelingTheExitRemovesTheGhost()
    {
        var item = new Border { Width = 40, Height = 20, Background = Brushes.Red };
        var (window, _) = Show(item);

        PrestoAvalonia.AnimateExit(item, Fade)!.Cancel();
        Tick();

        Assert.Empty(Ghosts(window));
    }

    [AvaloniaFact]
    public void TheExitPlaysOnTheGhost()
    {
        var item = Leaving();
        var (window, panel) = Show(item);

        panel.Children.Remove(item);
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(100, 16);
        Tick();

        var ghost = Assert.IsType<Image>(Assert.Single(((Canvas)Assert.Single(Ghosts(window)).Children[0]).Children));
        Assert.InRange(ghost.Opacity, .3, .7);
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

        var ghost = Assert.IsType<Image>(Assert.Single(((Canvas)Assert.Single(Ghosts(window)).Children[0]).Children));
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

    [AvaloniaFact]
    public void ExitGhostDisposesBitmapWhenOverlayIsClearedBeforeDismiss()
    {
        var host = new ContentControl { Content = Leaving() };
        Presence.SetMode(host, PresenceMode.Wait);
        var (window, _) = Show(host);
        var incoming = new Border { Width = 40, Height = 20, Background = Brushes.Blue };

        host.Content = incoming;
        Tick();

        Assert.Equal(0, incoming.Opacity);
        var ghost = Assert.IsType<Image>(Assert.Single(((Canvas)Assert.Single(Ghosts(window)).Children[0]).Children));
        var bitmap = Assert.IsType<WriteableBitmap>(ghost.Source);

        OverlayLayer.GetOverlayLayer(window)!.Children.Clear();
        Frames.Advance(250, 16);
        Tick();

        Assert.Null(ghost.Source);
        Assert.Throws<ObjectDisposedException>(() => bitmap.Lock());
        Assert.Equal(1, incoming.Opacity);
    }

    [AvaloniaFact]
    public void ExitGhostStartExceptionDisposesBitmapRemovesHostAndReleasesWait()
    {
        var badExit = Presto.Build().Property("NoSuchProperty", 1).Duration(100);
        var leaving = new Border { Width = 40, Height = 20, Background = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Left };
        Presence.SetExit(leaving, badExit);
        var host = new ContentControl { Content = leaving };
        Presence.SetMode(host, PresenceMode.Wait);
        var (window, _) = Show(host);
        var incoming = new Border { Width = 40, Height = 20, Background = Brushes.Blue };

        host.Content = incoming;

        Assert.Equal(0, incoming.Opacity);
        var ghost = Assert.IsType<Image>(Assert.Single(((Canvas)Assert.Single(Ghosts(window)).Children[0]).Children));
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

        var ghosts = Ghosts(window).Select(host => Assert.IsType<Image>(Assert.Single(((Canvas)host.Children[0]).Children))).ToArray();
        Assert.Equal(3, ghosts.Length);
        var bitmaps = ghosts.Select(ghost => Assert.IsType<WriteableBitmap>(ghost.Source)).ToArray();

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
