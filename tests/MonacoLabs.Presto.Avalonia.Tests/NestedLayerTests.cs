using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace MonacoLabs.Presto.Tests;

/// <summary>What Avalonia and Presto draw outside an element when a <see cref="VisualLayerManager"/> is nested above it.</summary>
public sealed class NestedLayerTests : CompositorTestBase
{
    private static readonly AnimationBuilder Long = Presto.Build().Opacity(to: .5).Duration(2000).Ease("linear");

    private static readonly Point Outside = new(180, 180);

    [AvaloniaFact]
    public void AGhostAndAMorphStandInTheNestedLayersUnderASiblingDrawnAfter()
    {
        var leaving = Leaving();
        var block = new TextBlock { Text = "ab", FontFamily = Inter, FontSize = 24, Foreground = Brushes.Black, VerticalAlignment = VerticalAlignment.Bottom };
        var panel = new Panel { Children = { leaving, block } };
        var (window, manager) = Stage(panel, new Border { Width = 25, Background = Brushes.Lime, HorizontalAlignment = HorizontalAlignment.Left });

        panel.Children.Remove(leaving);
        Recipes.MorphGlyphs(block, "cd");
        Tick();

        Assert.Empty(Ghosts(window));
        Assert.True(manager.IsVisualAncestorOf(Assert.Single(GhostImages(panel))));
        Assert.Empty(AdornerLayer.GetAdornerLayer(window)!.Children);
        Assert.True(manager.IsVisualAncestorOf(Assert.Single(AdornerLayer.GetAdornerLayer(block)!.Children)));
        Assert.Equal(new Rect(25, 0, 25, 50), Extent(window, Colors.Red));
        Assert.True(Extent(window, pixel => pixel is { R: < 100, G: < 100, B: < 100 })?.X >= 25);
        Assert.Equal(new Rect(0, 0, 25, 200), Extent(window, Colors.Lime));
    }

    [AvaloniaTheory]
    [InlineData("ghost")]
    [InlineData("morph")]
    [InlineData("shatter")]
    public void ALayerInAScrollerTakesWhatIsDrawnInIt(string drawn)
    {
        var leaving = Leaving();
        var block = new TextBlock { Text = "ab", FontFamily = Inter, FontSize = 24, Foreground = Brushes.Black };
        var panel = new StackPanel { Children = { leaving, block } };
        var manager = new VisualLayerManager { EnableOverlayLayer = true, Child = panel };
        var window = Show(new ScrollViewer { Content = manager });

        if (drawn == "ghost")
            panel.Children.Remove(leaving);
        else if (drawn == "morph")
            Recipes.MorphText(block, "cd");
        else
            Recipes.Shatter(block);
        manager.InvalidateMeasure();
        Tick();

        Assert.NotEmpty(OverlayLayer.GetOverlayLayer(panel)!.Children);
        Assert.True(manager.Bounds.Height is > 0 and <= 200);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData("flyout")]
    [InlineData("menu")]
    [InlineData("context")]
    [InlineData("popup")]
    [InlineData("tooltip")]
    [InlineData("combo")]
    public void APopupOpenedInsideShowsAboveASiblingDrawnAfter(string owner)
    {
        var (window, manager, content, open) = PopupIn(owner, new Border { Background = Brushes.Lime, IsHitTestVisible = false });

        open();
        TickFor(300);

        Assert.False(manager.IsVisualAncestorOf(content));
        Assert.Contains(content.GetVisualAncestors(), visual => visual.GetType().Name == "PopupOverlayLayer");
        Assert.NotNull(Extent(window, pixel => pixel is { R: > 200, G: < 100, B: < 100 }));
    }

    [AvaloniaFact]
    public void TextSelectionHandlesStandInTheWindowsLayer()
    {
        var text = new TextBox { Text = "abc" };
        var (window, _) = Stage(new Panel { Children = { text } });

        var layer = TextSelectorLayer.GetTextSelectorLayer(text);

        Assert.NotNull(layer);
        Assert.Same(TextSelectorLayer.GetTextSelectorLayer(window), layer);
    }

    [AvaloniaTheory]
    [InlineData("flyout")]
    [InlineData("menu")]
    [InlineData("context")]
    [InlineData("combo")]
    public void APressInsideOrOutsideTheManagerDismissesAPopupOpenedInside(string owner)
    {
        Assert.False(StaysOpen(owner, new Point(20, 90)));
        Assert.False(StaysOpen(owner, Outside));
    }

    /// <summary>Avalonia dismisses through a layer of the nearest manager, which a clip above it and a sibling over it keep a press from. A context menu does not depend on it.</summary>
    [AvaloniaTheory]
    [InlineData("flyout", true)]
    [InlineData("menu", true)]
    [InlineData("combo", true)]
    [InlineData("context", false)]
    public void APressOutsideAClippedManagerOrOnASiblingDrawnAfterItLeavesAPopupOpenedInsideOpen(string owner, bool staysOpen)
    {
        Assert.Equal(staysOpen, StaysOpen(owner, Outside, clipped: true));
        Assert.Equal(staysOpen, StaysOpen(owner, Outside, over: new Border { Background = Brushes.Lime, Margin = new Thickness(100, 100, 0, 0) }));
    }

    private static bool StaysOpen(string owner, Point press, bool clipped = false, params Control[] over)
    {
        var (window, manager, content, open) = PopupIn(owner, over);
        manager.ClipToBounds = clipped;
        open();
        Tick();
        Assert.True(content.IsAttachedToVisualTree());

        Press(window, press);
        Tick();
        return content.IsAttachedToVisualTree();
    }

    [AvaloniaTheory]
    [InlineData("translated")]
    [InlineData("scaled")]
    [InlineData("moved")]
    [InlineData("slid in")]
    public void AGhostStandsOnItsElementWhereverItsLayerIs(string layer)
    {
        var leaving = Leaving();
        leaving.Margin = new Thickness(10, 20, 0, 0);
        var card = new Panel { Width = 45, ClipToBounds = true, HorizontalAlignment = HorizontalAlignment.Left, Children = { leaving } };
        var (window, manager) = Stage(card);
        if (layer == "translated")
            manager.RenderTransform = new TranslateTransform(30, 40);
        if (layer == "slid in")
            manager.RenderTransform = new TranslateTransform(180, 0);
        if (layer == "scaled")
        {
            var root = (Panel)window.Content!;
            root.Children.Clear();
            root.Children.Add(new Viewbox { Child = manager });
        }
        Tick();
        var drawn = Extent(window, Colors.Red);

        card.Children.Remove(leaving);
        Tick();
        Assert.Equal(drawn, Extent(window, Colors.Red));
        if (layer is "translated" or "scaled")
            return;

        manager.RenderTransform = new TranslateTransform(layer == "moved" ? 50 : 0, 0);
        Tick();

        Assert.Equal(new Rect(layer == "moved" ? 60 : 10, 20, 35, 50), Extent(window, Colors.Red));
    }

    [AvaloniaFact]
    public void ARowOfAVirtualizedListInASlidingLayerIsGhostedWhereItIsDrawn()
    {
        ObservableCollection<string> items = ["a", "b", "c"];
        var list = VirtualizedList(items, decorate: row => Presence.SetExit(row, Long));
        var (window, manager) = Stage(list);
        var row = list.ContainerFromIndex(1)!.GetVisualDescendants().OfType<Border>().First(border => Presence.GetExit(border) is not null);
        manager.RenderTransform = new TranslateTransform(0, 60);
        var drawn = row.TranslatePoint(default, window);

        items.RemoveAt(1);
        Tick();

        Assert.Equal(drawn, Assert.Single(GhostImages(list)).TranslatePoint(default, window));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, false, false, false)]
    [InlineData(AnimationThread.UIThread, true, false, false)]
    [InlineData(AnimationThread.UIThread, false, true, false)]
    [InlineData(AnimationThread.UIThread, true, true, false)]
    [InlineData(AnimationThread.PreferCompositor, false, false, false)]
    [InlineData(AnimationThread.PreferCompositor, true, false, false)]
    [InlineData(AnimationThread.PreferCompositor, false, true, false)]
    [InlineData(AnimationThread.PreferCompositor, true, true, false)]
    [InlineData(AnimationThread.UIThread, false, false, true)]
    [InlineData(AnimationThread.UIThread, true, false, true)]
    public void ALayerThatLeavesOrHidesEndsItsGhostsAtOnce(AnimationThread thread, bool detach, bool beforeItStarts, bool pieces)
    {
        var completed = 0;
        Control leaving = pieces ? TextRevealTests.Block(TextPieces.Words) : Box();
        Presence.SetExit(leaving, Presto.Build().Opacity(to: 0).Duration(2000).OnComplete(_ => completed++));
        var host = new ContentControl { Content = leaving, [PrestoAvalonia.ThreadProperty] = thread };
        Presence.SetMode(host, PresenceMode.Wait);
        var (window, manager) = Stage(host);
        var incoming = Lime();
        host.Content = incoming;
        if (!beforeItStarts)
            Tick();
        var layer = OverlayLayer.GetOverlayLayer(host)!;
        var ghosts = GhostImages(host);
        var bitmaps = ghosts.ConvertAll(ghost => (WriteableBitmap)ghost.Source!);
        Assert.Equal(pieces, ghosts.Count > 1);
        Assert.Equal(0, incoming.Opacity);

        if (detach)
            ((Panel)window.Content!).Children.Remove(manager);
        else
            manager.IsVisible = false;

        Assert.Empty(layer.Children);
        Assert.All(ghosts, ghost => Assert.Null(ghost.Source));
        Assert.All(bitmaps, bitmap => Assert.Throws<ObjectDisposedException>(() => bitmap.Lock()));
        Assert.Equal(beforeItStarts ? 0 : 1, completed);
        Tick();
        Assert.Equal(1, incoming.Opacity);
        Assert.All(ghosts, ghost => Assert.Empty(PlayingOn(ghost)));
    }

    [AvaloniaFact]
    public void MinimizingTheWindowKeepsAGhost()
    {
        var leaving = Leaving();
        var panel = new Panel { Children = { leaving } };
        var (window, _) = Stage(panel);
        panel.Children.Remove(leaving);
        Tick();

        window.WindowState = WindowState.Minimized;
        Tick();

        Assert.Single(GhostImages(panel));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ContentUnderAManagerClassifiesTheSameWhateverLayersItHolds(bool layers)
    {
        var moments = new List<PresenceMoment>();
        Border Tracked()
        {
            var border = Lime();
            border.AttachedToVisualTree += (_, _) => moments.Add(Presence.ClassifyArrival(border));
            Presence.SetExit(border, Long);
            return border;
        }
        var manager = new VisualLayerManager { EnableOverlayLayer = true, Child = Tracked() };
        if (layers)
        {
            OverlayLayer.GetOverlayLayer(manager);
            AdornerLayer.GetAdornerLayer(manager);
        }
        Assert.Equal(layers ? 3 : 1, manager.GetVisualChildren().Count());
        var host = new ContentControl { Content = manager };
        var window = Show(host);
        Tick();

        manager.Child = null;
        manager.Child = Tracked();
        Tick();
        host.Content = null;
        Assert.Single(GhostImages(window));
        host.Content = manager;
        Tick();

        Assert.Equal([PresenceMoment.Initial, PresenceMoment.Enter, PresenceMoment.Enter], moments);
    }

    /// <summary>A white 200x200 window whose top left 100x100 is a manager with both layers on around <paramref name="child"/>, with <paramref name="over"/> drawn after it.</summary>
    private static (Window Window, VisualLayerManager Manager) Stage(Control child, params Control[] over)
    {
        var manager = new VisualLayerManager
        {
            EnableOverlayLayer = true, Child = child, Width = 100, Height = 100,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        };
        var root = new Panel { Children = { manager } };
        root.Children.AddRange(over);
        var window = new Window { Content = root, Background = Brushes.White, Width = 200, Height = 200 };
        window.Show();
        Tick();
        return (window, manager);
    }

    private static (Window Window, VisualLayerManager Manager, Control Content, Action Open) PopupIn(string owner, params Control[] over)
    {
        var content = new Border { Width = 40, Height = 20, Background = Brushes.Red };
        Control anchor = owner == "combo" ? new ComboBox { Items = { new ComboBoxItem { Content = content } } } : new Button();
        (anchor.Width, anchor.Height, anchor.VerticalAlignment) = (60, 30, VerticalAlignment.Top);
        var (window, manager) = Stage(new Panel { Background = Brushes.White, Children = { anchor } }, over);
        // The Fluent tooltip fades in over the real clock.
        window.Styles.Add(new Style(x => x.OfType<ToolTip>()) { Setters = { new Setter(Visual.TransitionsProperty, null) } });
        return (window, manager, content, anchor is ComboBox combo ? () => combo.IsDropDownOpen = true : PopupSpikeTests.Owner(owner, window, anchor, content).Open);
    }
}
