using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace MonacoLabs.Presto.Tests;

/// <summary>A Presence exit ghost follows its anchor and its clipping ancestors when they scroll mid-exit (PLAN Phase 67).</summary>
public sealed class PresenceGhostScrollTests : BridgeTestBase
{
    private const double Scrolled = 60;

    private static readonly AnimationBuilder Long = Presto.Build().Opacity(to: 0).Duration(2000).Ease("linear");

    private static void AssertRect(Rect expected, Rect actual)
    {
        // The overlay rounds layout to whole pixels and the scrolled content does not.
        Assert.Equal(expected.X, actual.X, 1d);
        Assert.Equal(expected.Y, actual.Y, 1d);
        Assert.Equal(expected.Width, actual.Width, 1d);
        Assert.Equal(expected.Height, actual.Height, 1d);
    }

    [AvaloniaTheory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    public void ScrollingMidExitMovesTheGhostWithItsAnchorAndReclipsIt(bool pieces, bool nested, bool rightToLeft)
    {
        Control element = pieces ? TextRevealTests.Block(TextPieces.Words) : Box();
        Presence.SetExit(element, Long);
        var anchor = new Panel { Children = { element } };
        var card = new Border { Width = 240, Height = 120, ClipToBounds = true, Child = anchor };
        var scroll = new ScrollViewer { Content = new StackPanel { Children = { new Border { Height = 40 }, card, new Border { Height = 400 } } } };
        var window = new Window { Content = nested ? new VisualLayerManager { EnableOverlayLayer = true, Child = scroll, Margin = new Thickness(10) } : scroll, Width = 260, Height = 200 };
        window.FlowDirection = rightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var drawn = WindowRect(element, window);

        anchor.Children.Remove(element);
        Dispatcher.UIThread.RunJobs();
        var box = Assert.IsType<Canvas>(Assert.Single(Assert.Single(OverlayLayer.GetOverlayLayer(anchor)!.Children.OfType<Canvas>()).Children));
        var ghosts = box.GetVisualDescendants().OfType<Image>().ToArray();
        Assert.Equal(pieces, ghosts.Length > 1);
        if (!pieces)
            AssertRect(drawn, WindowRect(ghosts[0], window));
        var before = ghosts.Select(ghost => ghost.TranslatePoint(default, window)!.Value).ToArray();
        Frames.Advance(500, 50);

        scroll.Offset = new Vector(0, Scrolled);
        Dispatcher.UIThread.RunJobs();
        Frames.Advance(100, 50);

        Assert.True(ghosts[0].Opacity is > 0 and < 1);
        for (var i = 0; i < ghosts.Length; i++)
        {
            var at = ghosts[i].TranslatePoint(default, window)!.Value;
            Assert.Equal(before[i].X, at.X, 1d);
            Assert.Equal(before[i].Y - Scrolled, at.Y, 1d);
        }
        var viewport = WindowRect(scroll.GetVisualDescendants().OfType<ScrollContentPresenter>().Single(), window);
        AssertRect(WindowRect(card, window).Intersect(viewport), WindowRect(box, window));
    }

    [AvaloniaTheory]
    [InlineData(FlowDirection.LeftToRight, 0)]
    [InlineData(FlowDirection.RightToLeft, 310)]
    public void AGhostKeepsToTheStartEdgeOfAWindowThatGrows(FlowDirection direction, double left)
    {
        var element = Box();
        Presence.SetExit(element, Long);
        var anchor = new Panel { ClipToBounds = true, Children = { element } };
        var window = new Window { Content = anchor, Width = 260, Height = 200, FlowDirection = direction };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        anchor.Children.Remove(element);
        Dispatcher.UIThread.RunJobs();
        var box = Assert.Single(OverlayLayer.GetOverlayLayer(anchor)!.Children.OfType<Canvas>()).Children[0];
        var ghost = box.GetVisualDescendants().OfType<Image>().Single();

        window.Width = 360;
        Dispatcher.UIThread.RunJobs();

        AssertRect(new Rect(left, 0, 50, 50), WindowRect(ghost, window));
        Assert.True(WindowRect(box, window).Contains(WindowRect(ghost, window)));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAncestorThatStartsToSlideInTheSameTurnLeavesTheGhostWhereItsElementWasDrawn(bool clipped)
    {
        var element = Box();
        Presence.SetExit(element, Long);
        var anchor = new Panel { ClipToBounds = clipped, Children = { element } };
        var window = new Window { Content = new Panel { Children = { anchor } }, Width = 260, Height = 200 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var drawn = element.TranslatePoint(default, window)!.Value;

        anchor.Children.Remove(element);
        anchor.Animate(b => b.X(from: -48, to: 0).Duration(400).Ease("linear"));
        Dispatcher.UIThread.RunJobs();

        for (var i = 0; i < 6; i++)
        {
            var ghost = OverlayLayer.GetOverlayLayer(anchor)!.GetVisualDescendants().OfType<Image>().Single();
            var at = ghost.TranslatePoint(default, window)!.Value;
            Assert.Equal(drawn.X, at.X, 1d);
            Assert.Equal(drawn.Y, at.Y, 1d);
            anchor.InvalidateArrange();
            window.InvalidateMeasure();
            Dispatcher.UIThread.RunJobs();
            Frames.Advance(50);
        }
        window.Close();
    }
}
