using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Logging;
using Avalonia.Media;
using Avalonia.Threading;
using MonacoLabs.Presto.Events;
using MonacoLabs.Presto.Transforms;

namespace MonacoLabs.Presto.Tests;

/// <summary>A <see cref="Parallax"/> scene in a scroller: its <see cref="ParallaxScene.Scroll"/> input, written without advancing a frame, and its rest while out of view.</summary>
/// <remarks>
/// The host is 100 units long, 300 units into a 200 unit viewport's content, so it is centered at an offset of 250, out of
/// view below at 100 and above at 400. It starts centered; whether it is in view is read again by each layout pass.
/// </remarks>
public sealed class ParallaxScrollTests : BridgeTestBase
{
    private const double Centered = 250;

    private static (ScrollStage Stage, Border Layer) Show(ParallaxScene scene, Orientation orientation = Orientation.Vertical, double depth = 1)
    {
        var layer = new Border();
        Parallax.SetDepth(layer, depth);
        var host = new Border { Child = layer };
        Parallax.SetScene(host, scene);
        var stage = ScrollStage.Show(orientation, 600, host);
        ScrollStage.ScrollTo(stage.Scroller, Centered, orientation);
        return (stage, layer);
    }

    private static double Y(Visual visual) => Math.Round(RenderTransformComposer.Get(visual, TransformShorthand.Y), 6);

    private static double Scale(Visual visual) => RenderTransformComposer.Get(visual, TransformShorthand.Scale);

    private static double X(Visual visual) => Math.Round(RenderTransformComposer.Get(visual, TransformShorthand.X), 6);

    [AvaloniaTheory]
    [InlineData(Orientation.Vertical)]
    [InlineData(Orientation.Horizontal)]
    public void ANearLayerPassesFasterThanThePageAndRestsWithTheHostCentered(Orientation orientation)
    {
        var (stage, near) = Show(new ParallaxScene { Scroll = 30 }, orientation, .5);
        var horizontal = orientation == Orientation.Horizontal;

        foreach (var (offset, expected) in new[] { (Centered, 0d), (175, 7.5), (325, -7.5), (100, 15), (0, 15), (400, -15), (700, -15) })
        {
            stage.Scroller.Offset = horizontal ? new Vector(offset, 0) : new Vector(0, offset);
            Assert.Equal(horizontal ? (expected, 0) : (0, expected), (X(near), Y(near)));
        }
    }

    [AvaloniaFact]
    public void ASceneTallerThanTheViewportReachesItsTravelAsItLeaves()
    {
        var (stage, layer) = Show(new ParallaxScene { Scroll = 30 });
        stage.Target.Height = 500;
        Dispatcher.UIThread.RunJobs();

        foreach (var (offset, expected) in new[] { (100d, 30d), (275, 15), (450, 0), (800, -30) })
        {
            stage.Scroller.Offset = new Vector(0, offset);
            Assert.Equal(expected, Y(layer));
        }
    }

    [AvaloniaFact]
    public void AHostAtTheTopOfThePageStartsShortOfTheCenter()
    {
        var (stage, layer) = Show(new ParallaxScene { Scroll = 30 });
        ((Border)stage.Panel.Children[0]).Height = 0;
        ScrollStage.ScrollTo(stage.Scroller, 0);

        Assert.Equal(-10, Y(layer));
    }

    [AvaloniaFact]
    public void AViewportResizeAndALayoutChangeMeasureTheHostAgain()
    {
        var (stage, layer) = Show(new ParallaxScene { Scroll = 30 });
        var (lead, scroller) = ((Border)stage.Panel.Children[0], stage.Scroller);
        scroller.Offset = new Vector(0, Centered);

        scroller.Height = 100;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(15, Y(layer));

        scroller.Height = ScrollStage.ViewportSize;
        lead.Height += 30;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(6, Y(layer));
    }

    [AvaloniaFact]
    public void AHostMovedByAnAncestorWhileTheExtentStaysIsMeasuredAgain()
    {
        var (stage, layer) = Show(new ParallaxScene { Scroll = 30 });
        stage.Scroller.Offset = new Vector(0, Centered);
        var host = stage.Target;
        stage.Panel.Children.Remove(host);
        stage.Panel.Children.Insert(1, new Border { Child = host });
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(0, Y(layer));

        ((Border)stage.Panel.Children[0]).Height += 75;
        stage.Trail.Height -= 75;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(15, Y(layer));
    }

    [AvaloniaFact]
    public void AnOffsetClampedByShrunkenContentIsFollowed()
    {
        var (stage, layer) = Show(new ParallaxScene { Scroll = 30 });
        stage.Scroller.Offset = new Vector(0, 700);

        stage.Trail.Height = 25;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(225, stage.Scroller.Offset.Y);
        Assert.Equal(5, Y(layer));
    }

    [AvaloniaFact]
    public void TheScrollAddsToThePointerAndTheShift()
    {
        var (stage, layer) = Show(new ParallaxScene { Pointer = 20, Scroll = 30, Shift = 10 });
        Parallax.SetShiftY(stage.Target, .5);
        stage.Scroller.Offset = new Vector(0, 325);
        Dispatcher.UIThread.RunJobs();
        stage.Window.MouseMove(new Point(150, 35));
        Frames.Advance(3000, 16);
        Assert.Equal((-10, -4 - 15 + 5), (X(layer), Y(layer)));

        stage.Scroller.Offset = new Vector(0, Centered);
        Assert.Equal((-10, -4 + 5), (X(layer), Y(layer)));
    }

    [AvaloniaFact]
    public void ScrollingASceneDoesNotWakeTheEngineAndDetachingTheHostReleasesTheContainer()
    {
        var (stage, layer) = Show(new ParallaxScene { Scroll = 30 });
        Assert.True(ScrollContainer.Containers.TryGetValue(stage.Scroller, out _));
        Frames.Advance(1000, 16);
        stage.Scroller.Offset = new Vector(0, 175);
        Assert.False(Presto.Engine.IsRunning);

        stage.Panel.Children.Remove(stage.Target);

        Assert.Null(layer.RenderTransform);
        Assert.False(ScrollContainer.Containers.TryGetValue(stage.Scroller, out _));
    }

    [AvaloniaFact]
    public void ASceneClearedWhileItsLayerScrollsLeavesTheOthersMoving()
    {
        var (stage, first) = Show(new ParallaxScene { Scroll = 30 });
        var second = new Border();
        Parallax.SetDepth(second, 1);
        var host = new Border { Height = ScrollStage.TargetSize, Child = second };
        Parallax.SetScene(host, new ParallaxScene { Scroll = 30 });
        stage.Panel.Children.Insert(2, host);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((0, 20), (Y(first), Y(second)));
        ((TransformGroup)first.RenderTransform!).Children.OfType<TranslateTransform>().Single().PropertyChanged += (_, _) => Parallax.SetScene(stage.Target, null);

        stage.Scroller.Offset = new Vector(0, 325);

        Assert.Null(first.RenderTransform);
        Assert.Equal(5, Y(second));
    }

    [AvaloniaFact]
    public void ACoveredLayersEdgesNeverShowWithEveryInputAtItsExtreme()
    {
        var (far, near) = (new Border(), new Border());
        Parallax.SetDepth(far, -1);
        Parallax.SetDepth(near, .5);
        var host = new Border { Child = new Panel { Children = { far, near } } };
        Parallax.SetScene(host, new ParallaxScene { Pointer = 12, Scroll = 30, Drift = 6, Shift = 8, Seed = 4 });
        foreach (var layer in new[] { far, near })
            Parallax.SetCover(layer, true);
        var stage = ScrollStage.Show(trail: 600, target: host);
        var furthest = 0d;

        // One unit short of leaving the viewport, with the pointer on the host's edge: below the scroller, or on its top edge.
        foreach (var (offset, pointerY, shiftY) in new[] { (101d, 199d, 1d), (399, 1, -1) })
        {
            foreach (var side in new[] { 1, -1 })
            {
                ScrollStage.ScrollTo(stage.Scroller, offset);
                stage.Window.MouseMove(new Point(side > 0 ? 0 : 200, pointerY));
                Parallax.SetShiftX(host, side);
                Parallax.SetShiftY(host, shiftY);
                for (var i = 0; i < 1250; i++)
                {
                    Frames.Advance(16);
                    foreach (var layer in new[] { far, near })
                        AssertCovers(layer);
                    furthest = Math.Max(furthest, Math.Abs(Y(far)));
                }
            }
        }

        Assert.InRange(furthest, 54, 56);
        // The height is the tighter axis, and the scroll counts on it.
        Assert.Equal(1 + (2 * 56 / 100d), Scale(far), 9);
        Assert.Equal(1 + (2 * 28 / 100d), Scale(near), 9);

        void AssertCovers(Border layer)
        {
            foreach (var (size, at) in new[] { (layer.Bounds.Width, X(layer)), (layer.Bounds.Height, Y(layer)) })
                Assert.True((size * (Scale(layer) - 1) / 2) >= Math.Abs(at) - 1e-6, $"{size} scaled by {Scale(layer)} shows an edge at {at}");
        }
    }

    [AvaloniaFact]
    public void TheScrollEnlargesACoveredLayerOnlyForTheScrollersAxis()
    {
        var (vertical, layer) = Show(new ParallaxScene { Scroll = 30 });
        Parallax.SetCover(layer, true);
        Assert.Equal(1.6, Scale(layer), 9);

        vertical.Target.Height = 600;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1.1, Scale(layer), 9);
    }

    [AvaloniaFact]
    public void AParallaxValueCountsTheScrollOnlyOnTheScrollersAxis()
    {
        var (stage, _) = Show(new ParallaxScene { Scroll = 30, Shift = 10 });
        Parallax.SetShiftX(stage.Target, 1);
        var (x, y) = (PrestoAvalonia.ParallaxValue(stage.Target, Orientation.Horizontal), PrestoAvalonia.ParallaxValue(stage.Target, Orientation.Vertical));
        Assert.Equal((1, 0), (x.Value, y.Value));

        stage.Scroller.Offset = new Vector(0, 100);
        Assert.Equal((1, .75), (x.Value, y.Value));
    }

    [AvaloniaFact]
    public void ADriftingSceneScrolledOutOfViewStopsTheEngineAndCarriesOnWhenBack()
    {
        var (stage, layer) = Show(new ParallaxScene { Drift = 10, Scroll = 30, Seed = 1 });
        Frames.Advance(4000, 16);
        Assert.True(Presto.Engine.IsRunning);

        ScrollStage.ScrollTo(stage.Scroller, 700);
        var left = (X: X(layer), Y: Y(layer));
        Frames.Advance(5000, 16);
        Assert.False(Presto.Engine.IsRunning);
        stage.Scroller.Offset = new Vector(0, 600);
        Assert.Equal(left, (X(layer), Y(layer)));

        ScrollStage.ScrollTo(stage.Scroller, Centered);
        Assert.Equal((left.X, Math.Round(left.Y + 30, 6)), (X(layer), Y(layer)));
        Frames.Advance(16);
        Assert.True(Presto.Engine.IsRunning);
        Assert.NotEqual(left.X, X(layer));
        Assert.Equal(left.X, X(layer), .2);
    }

    [AvaloniaFact]
    public void AScenesPointerRestsWhileScrolledOutOfViewAndIsReadAtOnceWhenBack()
    {
        var (stage, layer) = Show(new ParallaxScene { Pointer = 20 });
        ScrollStage.ScrollTo(stage.Scroller, 90);
        Frames.Advance(1000, 16);
        Assert.False(Presto.Engine.IsRunning);

        // Over the host's slot, which the viewport ends short of.
        stage.Window.MouseMove(new Point(150, 260));
        Assert.False(Presto.Engine.IsRunning);
        Assert.Equal((0, 0), (X(layer), Y(layer)));

        ScrollStage.ScrollTo(stage.Scroller, 110);
        Assert.Equal((-10, -8), (X(layer), Y(layer)));
    }

    [AvaloniaTheory]
    [InlineData(Orientation.Vertical)]
    [InlineData(Orientation.Horizontal)]
    public void AnOuterScrollerTakesASceneOutOfViewToo(Orientation inner)
    {
        var host = new Border { Width = 100, Height = 100 };
        Parallax.SetScene(host, new ParallaxScene { Drift = 10 });
        var horizontal = inner == Orientation.Horizontal;
        var scroller = new ScrollViewer
        {
            HorizontalScrollBarVisibility = horizontal ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = horizontal ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto,
            Content = host,
        };
        var outer = ScrollStage.Show(target: new Border { Child = scroller });
        Frames.Advance(1000, 16);
        Assert.False(Presto.Engine.IsRunning);

        ScrollStage.ScrollTo(outer.Scroller, 200);
        Frames.Advance(1000, 16);
        Assert.True(Presto.Engine.IsRunning);

        ScrollStage.ScrollTo(outer.Scroller, 500);
        Frames.Advance(1000, 16);
        Assert.False(Presto.Engine.IsRunning);
    }

    [AvaloniaFact]
    public void AScenePinnedOrTranslatedIntoViewKeepsRunning()
    {
        var (stage, layer) = Show(new ParallaxScene { Shift = 10 });
        PrestoAvalonia.Set(stage.Target, new() { ["Y"] = 400 });
        ScrollStage.ScrollTo(stage.Scroller, 600);
        Parallax.SetShiftX(stage.Target, 1);
        Assert.Equal(10, X(layer));

        // Its slot is in view, so an entrance that starts beyond the viewport's edge finds it running.
        ScrollStage.ScrollTo(stage.Scroller, Centered);
        Parallax.SetShiftX(stage.Target, .5);
        Assert.Equal(5, X(layer));
    }

#if DEBUG
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ASpeedOnALayerOfAScrolledSceneHidesTheSceneOnThatAxisAndWarnsOnce(bool speedFirst)
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var (stage, layer) = Show(new ParallaxScene { Scroll = 30, Shift = 10 }, depth: speedFirst ? 0 : 1);
        Parallax.SetShiftX(stage.Target, 1);
        Scroll.SetSpeed(layer, .5);
        Parallax.SetDepth(layer, 1);

        foreach (var offset in new[] { 150d, 200, Centered }) stage.Scroller.Offset = new Vector(0, offset);

        Assert.Equal((10, .5 * (Centered - 100)), (X(layer), Y(layer)));
        Assert.Contains("only Scroll.Speed moves it", Assert.Single(log.Entries).Message);
    }

    [AvaloniaFact]
    public void ASpeedOnALayerOfASceneWithoutScrollDoesNotWarn()
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var (stage, layer) = Show(new ParallaxScene { Shift = 10 });
        Scroll.SetSpeed(layer, .5);
        Parallax.SetShiftX(stage.Target, 1);

        Assert.Empty(log.Entries);
    }
#endif
}
