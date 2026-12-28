using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;

namespace MonacoLabs.Presto.Tests;

/// <summary>A lime line from the right side of a red card to the top of a blue one, in a white 200x200 window.</summary>
public sealed class ConnectorTests : CompositorTestBase
{
    private const double Duration = 320;

    private readonly Border _card = new() { Width = 40, Height = 20, Background = Brushes.Red };
    private readonly Border _other = new() { Width = 40, Height = 20, Background = Brushes.Blue };
    private readonly Canvas _group = new() { Width = 100, Height = 100 };
    private readonly Canvas _root = new();
    private readonly Connector _connector;
    private readonly Window _window;

    public ConnectorTests()
    {
        _connector = new Connector
        {
            From = _card,
            To = _other,
            FromSide = ConnectorSide.Right,
            ToSide = ConnectorSide.Top,
            Shape = ConnectorShape.Straight,
            Stroke = Brushes.Lime,
            StrokeThickness = 4,
        };
        Place(_card, 20, 30);
        Place(_other, 140, 150);
        _group.Children.Add(_card);
        _root.Children.AddRange([_group, _other]);
        _window = new Window { Content = new Panel { Children = { _root, _connector } }, Background = Brushes.White, Width = 200, Height = 200 };
        _window.Show();
        Tick();
        Presto.Engine.Defaults.Ease = Eases.None;
    }

    [AvaloniaFact]
    public void TheLineRunsFromOneControlToTheOtherAndTakesNoRoomAndNoHits()
    {
        AssertJoined();
        Assert.Equal([new Point(60, 40), new Point(160, 150)], _connector.DrawnPoints);
        Assert.Equal(default, _connector.DesiredSize);
        Assert.NotSame(_connector, _window.InputHitTest(new Point(110, 95)));
    }

    [AvaloniaTheory]
    [InlineData(ConnectorShape.Straight)]
    [InlineData(ConnectorShape.Curve)]
    [InlineData(ConnectorShape.Elbow)]
    public void ANewShapeOrSideIsDrawnInTheNextFrame(ConnectorShape shape)
    {
        (_connector.Shape, _connector.FromSide, _connector.ToSide) = (shape, ConnectorSide.Bottom, ConnectorSide.Left);
        Tick();

        Assert.Equal(new Point(40, 50), _connector.DrawnPoints[0]);
        Assert.Equal(new Point(140, 160), _connector.DrawnPoints[^1]);
        Assert.Equal(shape == ConnectorShape.Straight, _connector.DrawnPoints.Count == 2);
        // An elbow turns in the corner below the card, which a curve cuts and a segment misses.
        Assert.Equal(shape == ConnectorShape.Elbow, Row(_card, 140)[40] == Colors.Lime);
    }

    [AvaloniaFact]
    public void AnElbowsCornerStartsTwelveDipsBeforeTheTurn()
    {
        _connector.Shape = ConnectorShape.Elbow;
        Tick();

        Assert.InRange(Point.Distance(new(148, 40), _connector.DrawnPoints[1]), 0, 1e-6);
        Assert.InRange(Point.Distance(new(160, 52), _connector.DrawnPoints[^2]), 0, 1e-6);
    }

    [AvaloniaFact]
    public void EndsNamedInXamlAreJoined()
    {
        var view = new ConnectorXamlView();
        new Window { Content = view, Width = 400, Height = 200 }.Show();
        Tick();

        Assert.Equal((view.Build, view.Deploy), (view.Line.From, view.Line.To));
        Assert.Equal(new Point(40, 10), view.Line.DrawnPoints[0]);
        Assert.Equal(new Point(300, 130), view.Line.DrawnPoints[^1]);
    }

    [AvaloniaFact]
    public void ANewEndIsJoinedInTheNextFrameAndTheOldOneIsLetGo()
    {
        var third = new Border { Width = 20, Height = 20 };
        Place(third, 10, 150);
        _root.Children.Add(third);
        _connector.To = third;
        Tick();
        Assert.Equal(new Point(20, 150), _connector.DrawnPoints[^1]);

        Canvas.SetLeft(_other, 100);
        Canvas.SetLeft(third, 30);
        Tick();
        Assert.Equal(new Point(40, 150), _connector.DrawnPoints[^1]);
    }

    [AvaloniaFact]
    public void AnUnsetSideFacesTheOtherControlAndTheLineIsAGrayCurve()
    {
        var connector = new Connector { From = _card, To = _other };
        _root.Children.Add(connector);
        Tick();

        Assert.Equal((ConnectorSide.Auto, ConnectorSide.Auto), (connector.FromSide, connector.ToSide));
        Assert.Equal((ConnectorShape.Curve, .5), (connector.Shape, connector.Curvature));
        Assert.Equal((Brushes.Gray, 2), (connector.Stroke, connector.StrokeThickness));
        Assert.Equal(new Point(40, 50), connector.DrawnPoints[0]);
        Assert.Equal(new Point(160, 150), connector.DrawnPoints[^1]);
    }

    [AvaloniaFact]
    public void TheLineFollowsAMoveByLayoutInTheSameFrame()
    {
        Canvas.SetLeft(_card, 50);
        _card.Width = 60;
        Tick();
        AssertJoined();

        Canvas.SetTop(_group, 40);
        Tick();
        AssertJoined();
        Assert.Equal(new Point(110, 80), _connector.DrawnPoints[0]);
    }

    [AvaloniaFact]
    public void TheLineFollowsRenderTransformsOfAnEndAndItsAncestorsInTheSameFrame()
    {
        var shift = new TranslateTransform(10, 0);
        _card.RenderTransform = shift;
        Tick();
        AssertJoined();

        shift.X = 25;
        Tick();
        AssertJoined();

        _group.RenderTransformOrigin = RelativePoint.TopLeft;
        _group.RenderTransform = new ScaleTransform(1.5, 1.5);
        Tick();
        AssertJoined();

        _card.RenderTransform = null;
        shift.X = 0;
        Tick();
        AssertJoined();
        Assert.Equal(new Point(90, 60), _connector.DrawnPoints[0]);
    }

    [AvaloniaFact]
    public void TheLineFollowsTheTransformShorthandsInEveryFrame()
    {
        _card.Animate(b => b.X(60).Y(20).Scale(1.5).Duration(Duration));
        _group.Animate(b => b.Y(30).Duration(Duration));

        FollowsFor(25);

        Assert.Equal(new Point(130, 90), _connector.DrawnPoints[0]);
    }

    [AvaloniaFact]
    public void TheLineFollowsADragInTheSameFrame()
    {
        var draggable = PrestoAvalonia.CreateDraggable(_card);
        _window.MouseDown(new Point(40, 40), MouseButton.Left);
        for (var step = 1; step <= 5; step++)
        {
            _window.MouseMove(new Point(40 + (10 * step), 40 + (5 * step)));
            FollowsFor(1);
        }

        Assert.InRange(_connector.DrawnPoints[0].X, 90, 110);
        draggable.Revert();
    }

    [AvaloniaFact]
    public void TheLineFollowsAReparentedCardThroughItsFlight()
    {
        var draggable = PrestoAvalonia.CreateDraggable(_card);
        var bin = new Canvas { Width = 60, Height = 60 };
        Place(bin, 80, 10);
        _root.Children.Add(bin);

        draggable.Reparent(bin);
        FollowsFor(10);
        Assert.InRange(_connector.DrawnPoints[0].X, 60, 140);
        FollowsFor(100);

        Assert.Equal(new Point(140, 50), _connector.DrawnPoints[0]);
        draggable.Revert();
    }

    [AvaloniaTheory]
    [InlineData(LayoutAnimateMode.Position)]
    [InlineData(LayoutAnimateMode.PositionAndSize)]
    public void TheLineFollowsALayoutTransitionInEveryFrameThroughARetarget(LayoutAnimateMode mode)
    {
        _ = _card.AnimateLayout(Duration, Eases.None, mode);

        Canvas.SetLeft(_card, 100);
        _card.Width = 60;
        FollowsFor(10);
        Assert.InRange(_connector.DrawnPoints[0].X, 90, 140);

        Canvas.SetLeft(_card, 20);
        FollowsFor(30);
        Assert.Equal(new Point(80, 40), _connector.DrawnPoints[0]);
    }

    [AvaloniaFact]
    public void TheLineFollowsALayoutTransitionOfAnAncestorInEveryFrame()
    {
        _ = _group.AnimateLayout(Duration, Eases.None);

        Canvas.SetLeft(_group, 60);
        FollowsFor(10);
        Assert.InRange(_connector.DrawnPoints[0].X, 80, 100);
        FollowsFor(20);

        Assert.Equal(new Point(120, 40), _connector.DrawnPoints[0]);
    }

    [AvaloniaFact]
    public void TheLineFollowsACompositorAnimationFromStartToRevert()
    {
        var animation = _card.AnimateOnCompositor(new() { ["X"] = 60, Duration = Duration, Ease = Eases.None });
        Play(Duration / 2);
        Assert.InRange(_connector.DrawnPoints[0].X, 85, 95);
        Play(Duration);
        AssertJoined();
        Assert.Equal(120, _connector.DrawnPoints[0].X);

        animation.Revert();
        Tick();
        AssertJoined();
    }

    [AvaloniaFact]
    public void TheLineFollowsScrollingAndIsDrawnUnderAScaledAncestor()
    {
        _root.Children.Remove(_group);
        var scroller = new ScrollViewer { Width = 100, Height = 100, Content = new Canvas { Height = 600, Children = { _group } } };
        _root.Children.Add(new Viewbox { Width = 150, Height = 150, Child = scroller });
        Tick();
        AssertJoined();

        scroller.Offset = new Vector(0, 10);
        Tick();

        AssertJoined();
        Assert.Equal(new Point(90, 45), _connector.DrawnPoints[0]);
    }

    [AvaloniaFact]
    public void AConnectorUnderItsOwnTransformStillJoinsItsEnds()
    {
        _connector.RenderTransformOrigin = RelativePoint.TopLeft;
        _connector.RenderTransform = new ScaleTransform(2, 2);
        _connector.Margin = new Thickness(10, 0, 0, 0);
        Tick();

        Assert.Equal(new Point(25, 20), _connector.DrawnPoints[0]);
        Assert.Equal(new Point(75, 75), _connector.DrawnPoints[^1]);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHiddenEndTakesTheLineWithItUntilItIsShown(bool ancestor)
    {
        Control hidden = ancestor ? _group : _card;

        hidden.IsVisible = false;
        AssertNotDrawn();

        hidden.IsVisible = true;
        Tick();
        AssertJoined();
    }

    [AvaloniaFact]
    public void ALineHiddenWithItsEndsIsDrawnAgainWithThem()
    {
        var panel = (Panel)_window.Content!;
        panel.IsVisible = false;
        Canvas.SetLeft(_card, 40);
        Tick();
        Assert.Null(Extent(_connector, Colors.Lime));

        panel.IsVisible = true;
        Tick();
        AssertJoined();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADetachedEndTakesTheLineWithItUntilItIsBack(bool ancestor)
    {
        if (ancestor)
            _root.Children.Remove(_group);
        else
            _group.Children.Remove(_card);
        AssertNotDrawn();

        _group.Children.Clear();
        _root.Children.Add(_card);
        Tick();
        AssertJoined();

        Canvas.SetLeft(_card, 60);
        Tick();
        AssertJoined();
    }

    [AvaloniaFact]
    public void AnUnsetEndOrOneInAnotherWindowDrawsNothing()
    {
        _connector.To = null;
        AssertNotDrawn();

        var elsewhere = new Border { Width = 20, Height = 20 };
        Show(elsewhere);
        _connector.To = elsewhere;
        AssertNotDrawn();

        _connector.To = _other;
        Tick();
        AssertJoined();
    }

    [AvaloniaFact]
    public void AConnectorThatLeavesAndReturnsFollowsAgain()
    {
        var panel = (Panel)_window.Content!;
        panel.Children.Remove(_connector);
        Canvas.SetLeft(_card, 50);
        Tick();
        Assert.False(ConnectorEnd.IsCarriedBy(_card));

        panel.Children.Add(_connector);
        Tick();
        AssertJoined();
        Canvas.SetLeft(_card, 80);
        Tick();
        AssertJoined();
    }

    [AvaloniaFact]
    public void DrawShowsAGrowingSliceOfTheLineAndARevertTheWholeOfIt()
    {
        var whole = LengthOf(_connector.DrawnPoints);
        var animation = _connector.Animate(b => b.Draw(0, 1).Duration(100));
        Tick();
        Assert.Empty(_connector.DrawnPoints);
        Assert.Null(Extent(_connector, Colors.Lime));

        animation.Seek(50);
        Tick();
        Assert.Equal(whole / 2, LengthOf(_connector.DrawnPoints), 6);
        Assert.Equal(new Point(60, 40), _connector.DrawnPoints[0]);

        animation.Seek(100);
        Tick();
        Assert.Equal(whole, LengthOf(_connector.DrawnPoints), 6);

        _connector.Animate(new() { ["Draw"] = "1 .25", Duration = 100 }).Seek(100);
        Tick();
        Assert.Equal(whole * .75, LengthOf(_connector.DrawnPoints), 6);
        Assert.Equal(new Point(160, 150), _connector.DrawnPoints[^1]);

        var reverted = _connector.Animate(b => b.Draw(0, .5).Duration(100));
        reverted.Revert();
        Tick();
        Assert.Equal(whole, LengthOf(_connector.DrawnPoints), 6);
    }

    [AvaloniaFact]
    public void TheDrawnSliceHoldsItsShareWhileTheLineChangesLength()
    {
        _connector.Animate(b => b.Draw(0, 1).Duration(100)).Seek(50);
        Tick();
        var before = LengthOf(_connector.DrawnPoints);

        Canvas.SetTop(_card, 90);
        Tick();

        Assert.True(LengthOf(_connector.DrawnPoints) < before);
        Assert.Equal(Point.Distance(new(60, 100), new(160, 150)) / 2, LengthOf(_connector.DrawnPoints), 6);
        Assert.Equal(new Point(60, 100), _connector.DrawnPoints[0]);
    }

    [AvaloniaFact]
    public void StrokeThicknessAndCurvatureAnimateLikeAnyControlsProperties()
    {
        _connector.Shape = ConnectorShape.Curve;
        Tick();
        var bent = LengthOf(_connector.DrawnPoints);

        _connector.Animate(new() { ["Stroke"] = "#FF00FF", ["StrokeThickness"] = 10, ["Curvature"] = 0, Duration = 100 });
        Play(200);

        Assert.Equal((10, 0), (_connector.StrokeThickness, _connector.Curvature));
        Assert.InRange(LengthOf(_connector.DrawnPoints), 100, bent - 1);
        Assert.Equal(Point.Distance(new(60, 40), new(160, 150)), LengthOf(_connector.DrawnPoints), 6);
        Assert.Null(Extent(_connector, Colors.Lime));
        Assert.InRange(Row(_connector, 95).Count(pixel => pixel == Colors.Fuchsia), 10, 15);
    }

    [AvaloniaFact]
    public void AConnectorAtRestRequestsNoFramesAndKeepsItsGeometry()
    {
        _ = _card.AnimateLayout(Duration, Eases.None);
        Canvas.SetLeft(_card, 60);
        Run(30);
        AssertJoined();

        Assert.False(Presto.Engine.IsRunning);
        Assert.False(CompositorClock.IsAnimating());
        var geometry = Geometry(_connector);
        _connector.InvalidateVisual();
        Tick();
        Assert.Same(geometry, Geometry(_connector));
    }

    [AvaloniaFact]
    public void ARemovedConnectorIsNotKeptAliveByItsEnds()
    {
        var connector = AttachAndDetach();

        FlushAndCollect(_window);

        Assert.False(connector.IsAlive);
    }

    [AvaloniaFact]
    public void ARemovedEndIsNotKeptAliveByTheConnectorThatHasLetGoOfIt()
    {
        var end = JoinAndRemove();
        FlushAndCollect(_window);

        Assert.False(end.IsAlive);
    }

    [AvaloniaFact]
    public void ItIsNoAutomationElementAtRestOrWithLightRunning()
    {
        var peer = AutomationTree.Peer(_connector);
        Assert.False(peer.IsControlElement());

        _connector.Flow = ConnectorFlow.Pulses;
        _connector.Pulse();
        Run(10);

        Assert.NotEmpty(_connector.LightPoints);
        Assert.False(peer.IsControlElement());
        Assert.Empty(peer.GetChildren());
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_geometry")]
    private static extern ref StreamGeometry? Geometry(Connector connector);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference AttachAndDetach()
    {
        var connector = new Connector { From = _card, To = _other };
        _root.Children.Add(connector);
        Tick();
        _root.Children.Remove(connector);
        return new WeakReference(connector);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference JoinAndRemove()
    {
        var end = new Border { Width = 10, Height = 10, RenderTransform = new TranslateTransform(5, 5) };
        _root.Children.Add(end);
        _connector.To = end;
        Tick();
        _root.Children.Remove(end);
        _connector.To = _other;
        return new WeakReference(end);
    }

    private void FollowsFor(int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            Run(1);
            AssertJoined();
        }
    }

    /// <summary>Holds the line's ends against the pixels: it starts at the middle of the card's right side and ends at the middle of the other's top.</summary>
    private void AssertJoined()
    {
        var card = Box(_card);
        var line = Extent(_connector, Colors.Lime) ?? throw new InvalidOperationException("The line is not in the rendered frame.");
        var (start, end) = (_connector.DrawnPoints[0], _connector.DrawnPoints[^1]);
        Assert.True(
            Math.Abs(start.X - card.Right) <= 1 && Math.Abs(start.Y - card.Center.Y) <= 1 && Math.Abs(line.Left - start.X) <= 3,
            $"the card is drawn at {card} and the line at {line}, from {start}");
        Assert.InRange(Point.Distance(new(160, 150), end), 0, 1e-6);
        Assert.InRange(line.Bottom, 146, 152);
    }

    private void AssertNotDrawn()
    {
        Tick();
        Assert.Empty(_connector.DrawnPoints);
        Assert.Null(Extent(_connector, Colors.Lime));
    }
}
