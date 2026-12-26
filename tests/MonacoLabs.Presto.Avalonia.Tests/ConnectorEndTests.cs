using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;

namespace MonacoLabs.Presto.Tests;

/// <summary>Holds where a <see cref="ConnectorEnd"/> says a red card is against where the rendered frame shows it.</summary>
public sealed class ConnectorEndTests : CompositorTestBase
{
    private const double Duration = 320;

    private readonly Border _card = new() { Width = 40, Height = 20, Background = Brushes.Red };
    private readonly Canvas _group = new() { Width = 100, Height = 100 };
    private readonly Canvas _surface = new();
    private readonly Canvas _root = new();
    private ConnectorEnd? _end;

    public override void Dispose()
    {
        _end?.Dispose();
        base.Dispose();
    }

    [AvaloniaFact]
    public void AnEndIsSeenThroughTransformsScaledAncestorsAndScrolling()
    {
        var scroller = new ScrollViewer { Width = 150, Height = 150, Content = new Border { Height = 600, Child = _group } };
        _group.VerticalAlignment = VerticalAlignment.Top;
        Show(scroller);
        _group.RenderTransform = new ScaleTransform(1.5, 2);
        _group.RenderTransformOrigin = RelativePoint.TopLeft;
        _card.RenderTransform = new TranslateTransform(12, 6);
        scroller.Offset = new Vector(0, 40);
        Tick();
        AssertDrawnWhereMeasured();

        _card.RenderTransform = new RotateTransform(90);
        Tick();
        AssertDrawnWhereMeasured();
    }

    [AvaloniaFact]
    public void AnEndIsMeasuredInTheCoordinatesOfAScaledLine()
    {
        Show(_group);
        _surface.RenderTransform = new ScaleTransform(2, 2);
        _surface.RenderTransformOrigin = RelativePoint.TopLeft;
        Tick();

        Assert.Equal(new Rect(10, 15, 20, 10), _end!.Measure());
    }

    [AvaloniaFact]
    public void WhileTheUIThreadIsBlockedAConnectedControlStandsStillWithItsLine()
    {
        Show(_group);
        _ = _card.AnimateLayout(Duration, Eases.None);
        Canvas.SetLeft(_card, 100);
        FollowsFor(5);
        var before = Box(_card);

        TickFor(Duration);

        Assert.Equal(before, Box(_card));
        AssertDrawnWhereMeasured();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAncestorThatCarriesOnlyTheEndOrOnlyTheLineKeepsThemTogether(bool line)
    {
        Show(_group);
        Control carrier = line ? _surface : _group;
        _ = carrier.AnimateLayout(Duration, Eases.None);

        Canvas.SetLeft(carrier, 60);
        for (var frame = 0; frame < 25; frame++)
        {
            Run(1);
            var surface = line ? 60 + LayoutTransition.Live(_surface)!.Offset.X : 0;
            Assert.InRange(_end!.Measure()!.Value.X + surface - Box(_card).X, -1, 1);
        }
        Assert.Equal(line ? -40 : 80, _end!.Measure()!.Value.X);
    }

    [AvaloniaFact]
    public void ATransitionThatMovesNoEndOrBothAlikeStaysOnTheRenderThread()
    {
        Show(_group);
        _ = _root.AnimateLayout(Duration, Eases.None);
        _root.Margin = new Thickness(60, 0, 0, 0);
        Tick();
        Tick(Duration / 2);
        Assert.InRange(Box(_card).X, 40, 60);
        Tick(Duration);

        _end!.Dispose();
        _ = _card.AnimateLayout(Duration, Eases.None);
        Canvas.SetLeft(_card, 60);
        Tick();
        Tick(Duration / 2);
        Assert.InRange(Box(_card).X, 90, 110);
    }

    [AvaloniaFact]
    public void ACounterScaledChildIsMeasuredAsItIsDrawn()
    {
        var frame = new Border { Width = 60, Height = 40, Child = _card };
        Show(_group, frame);
        _ = frame.AnimateLayout(Duration, Eases.None, LayoutAnimateMode.PositionAndSizeCorrected);

        frame.Width = 120;
        frame.Height = 80;

        FollowsFor(30);
        Assert.Equal(_card.Bounds.Size, _end!.Measure()!.Value.Size);
    }

    [AvaloniaFact]
    public void AChildStaysCounterScaledWhenAConnectorComesOrGoesMidMove()
    {
        var frame = new Border { Width = 60, Height = 40, Child = _card };
        Show(_group, frame);
        _ = frame.AnimateLayout(Duration, Eases.None, LayoutAnimateMode.PositionAndSizeCorrected);

        foreach (var (width, connected) in ((double, bool)[])[(120, false), (80, true), (140, false), (60, true)])
        {
            _end!.Dispose();
            if (connected)
                _end = new ConnectorEnd(_card, _surface);
            frame.Width = width;
            for (var i = 0; i < 6; i++)
            {
                Run(1);
                Assert.InRange(Box(_card).Width, 38, 41);
            }
        }
    }

    [AvaloniaFact]
    public void ACompositorAnimationIsReadFromItsMirror()
    {
        Show(_group);
        _card.AnimateOnCompositor(new() { ["X"] = 60, ["Scale"] = 1.5, ["Rotate"] = 90, Duration = Duration, Ease = Eases.None });

        Play(Duration / 2);
        AssertDrawnWhereMeasured(tolerance: 3);
        Play(Duration);
        AssertDrawnWhereMeasured();
    }

    [AvaloniaFact]
    public void AFlatLineSurfaceHasNoPlaceForAnEnd()
    {
        Show(_group);

        _surface.RenderTransform = new ScaleTransform(0, 1);

        Assert.Null(_end!.Measure());
    }

    [AvaloniaFact]
    public void MovingAndMeasuringAnEndAllocatesNothingPerFrame()
    {
        Show(_group);
        _group.RenderTransform = new ScaleTransform(1.5, 1.5);
        _ = _card.AnimateLayout(Held, Eases.None);
        _group.AnimateOnCompositor(new() { ["Y"] = 60, Duration = Held });
        Canvas.SetLeft(_card, 100);
        Run(2);
        _end!.Measure();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
            _end.Measure();

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
            Frames.Advance(Frame);

        // Less than the smallest object a tick.
        Assert.InRange((GC.GetAllocatedBytesForCurrentThread() - before) / 100, 0, 23);
    }

    /// <summary>Shows the card at (20, 30) of <see cref="_group"/>, or <paramref name="holder"/> there with the card in it, beside the line's surface.</summary>
    private void Show(Control content, Control? holder = null)
    {
        var placed = holder ?? _card;
        Place(placed, 20, 30);
        _group.Children.Add(placed);
        _root.Children.AddRange([content, _surface]);
        new Window { Content = new Panel { Children = { _root } }, Background = Brushes.White, Width = 200, Height = 200 }.Show();
        Tick();
        _end = new ConnectorEnd(_card, _surface);
    }

    private void FollowsFor(int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            Run(1);
            AssertDrawnWhereMeasured();
        }
    }

    private void AssertDrawnWhereMeasured(double tolerance = 1)
    {
        var (drawn, measured) = (Box(_card), _end!.Measure()!.Value);
        Assert.True(
            Math.Abs(drawn.Left - measured.Left) <= tolerance && Math.Abs(drawn.Top - measured.Top) <= tolerance
                && Math.Abs(drawn.Right - measured.Right) <= tolerance && Math.Abs(drawn.Bottom - measured.Bottom) <= tolerance,
            $"the end is drawn at {drawn} and measured at {measured}");
    }
}
