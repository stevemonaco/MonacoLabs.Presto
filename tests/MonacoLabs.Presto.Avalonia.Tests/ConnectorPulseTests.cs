using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;

namespace MonacoLabs.Presto.Tests;

/// <summary>Light along a lime line of 100 DIPs, from (60, 40) at the right of a red card to (160, 40) at the left of a blue one, in a white 200x200 window.</summary>
public sealed class ConnectorPulseTests : CompositorTestBase
{
    private const double Length = 20;
    private const double Duration = 320;

    private readonly Border _card = new() { Width = 40, Height = 20, Background = Brushes.Red };
    private readonly Border _other = new() { Width = 40, Height = 20, Background = Brushes.Blue };
    private readonly Connector _connector;
    private readonly Panel _panel;

    public ConnectorPulseTests()
    {
        Place(_card, 20, 30);
        Place(_other, 160, 30);
        _connector = new Connector { From = _card, To = _other, Shape = ConnectorShape.Straight, Stroke = Brushes.Lime, StrokeThickness = 4, PulseColor = Colors.Fuchsia };
        _panel = new Panel { Children = { new Canvas { Children = { _card, _other } }, _connector } };
        new Window { Content = _panel, Background = Brushes.White, Width = 200, Height = 200 }.Show();
        Tick();
    }

    private IReadOnlyList<ScenePoint> Light => _connector.LightPoints;

    [AvaloniaFact]
    public void APulseIsACometThatRunsTheLineOnceAndTapersTowardItsTail()
    {
        var pulse = _connector.Pulse(length: Length, duration: Duration);
        Run(10);

        var head = 60 + (pulse.Progress * 120);
        Assert.InRange(head, 90, 150);
        Assert.Equal([(new Point(head - Length, 40), 0d, 0d), (new Point(head, 40), 8d, 1d)], Rounded());
        Assert.True(Row(_connector, 40)[(int)head - 3] is { R: > 180, G: < 80 });
        Assert.Equal(Colors.Lime, Row(_connector, 40)[(int)head + 4]);

        Run(20);
        Assert.True(pulse.Completed);
        Assert.Empty(Light);
        Assert.False(Presto.Engine.IsRunning);
    }

    [AvaloniaTheory]
    [InlineData(ConnectorShape.Curve)]
    [InlineData(ConnectorShape.Elbow)]
    public void APulseKeepsItsLengthAndSpeedRoundABend(ConnectorShape shape)
    {
        Canvas.SetTop(_other, 150);
        _connector.Shape = shape;
        Tick();
        var line = LengthOf(_connector.DrawnPoints);
        var pulse = _connector.Pulse(length: Length, duration: Duration);

        for (var frame = 0; frame < 15; frame++)
        {
            Run(1);
            var run = pulse.Progress * (line + Length);
            Assert.Equal(Math.Min(run, Length), LengthOf([.. Light.Select(point => point.Position)]), .1);
            Assert.Equal(Math.Min(run, line), Along(_connector.DrawnPoints, Light[^1].Position), .1);
        }
    }

    [AvaloniaFact]
    public void ThePulsesSettingsAreItsOwn()
    {
        var pulse = _connector.Pulse(Colors.Black, 40, 100, Eases.In(2));
        pulse.Pause();
        pulse.Seek(50);
        Run(1);

        Assert.Equal(100, pulse.Duration);
        Assert.Equal(60 + (.25 * 140), Light[^1].Position.X, 3);
        Assert.Equal(60, Light[0].Position.X, 3);
        Assert.InRange(Row(_connector, 40)[93].G, 0, 60);
    }

    [AvaloniaTheory]
    [InlineData(TimeUnit.Milliseconds, 1000)]
    [InlineData(TimeUnit.Seconds, 1)]
    public void APulseTakesASecondWhenNoDurationIsSet(TimeUnit unit, double expected)
    {
        Presto.Engine.TimeUnit = unit;

        Assert.Equal(expected, _connector.Pulse().Duration);
    }

    [AvaloniaFact]
    public void AnUnsetConnectorHasNoFlowAndSendsABlueCometOfEightyDips()
    {
        var connector = new Connector { From = _card, To = _other, Shape = ConnectorShape.Straight };
        _panel.Children.Add(connector);
        Assert.Equal((ConnectorFlow.None, Colors.DeepSkyBlue), (connector.Flow, connector.PulseColor));

        var pulse = connector.Pulse();
        pulse.Pause();
        pulse.Seek(500);
        Run(1);

        Assert.Equal(80, LengthOf([.. connector.LightPoints.Select(point => point.Position)]), 6);
        AssertNear(Colors.DeepSkyBlue, Row(connector, 40)[148], 12);
    }

    [AvaloniaFact]
    public void RevertingTheScopeAPulseStartedInTakesItBack()
    {
        Timer pulse = null!;
        var scope = Presto.CreateScope().Execute(_ => pulse = _connector.Pulse(duration: Duration));
        Run(5);
        Assert.NotEmpty(Light);

        scope.Revert();
        Run(1);

        Assert.True(pulse.Canceled);
        Assert.Empty(Light);
    }

    [AvaloniaFact]
    public void SeveralPulsesRunAtOnceEachOnItsOwnCourse()
    {
        var first = _connector.Pulse(length: Length, duration: Duration);
        Run(6);
        var second = _connector.Pulse(length: Length, duration: Duration);
        Run(6);

        Assert.Equal([60 + (first.Progress * 120), 60 + (second.Progress * 120)], [Math.Round(Light[1].Position.X, 3), Math.Round(Light[3].Position.X, 3)], (a, b) => Math.Abs(a - b) < .01);
        Assert.True(first.Progress > second.Progress + .2);

        first.Cancel();
        Run(1);
        Assert.Equal(2, Light.Count);
        Run(20);
        Assert.True(second.Completed);
    }

    [AvaloniaFact]
    public async Task APulseCanBeAwaitedAndCanceled()
    {
        var pulse = _connector.Pulse(duration: 100);
        var landed = pulse.Then();
        Run(3);
        Assert.False(landed.IsCompleted);
        Run(10);
        Assert.Same(pulse, await landed);

        var canceled = _connector.Pulse(duration: 100);
        var wait = canceled.ThenOrCancel(TestContext.Current.CancellationToken);
        Run(3);
        _ = canceled.Cancel();
        Run(1);

        Assert.True(wait.IsCanceled);
        Assert.Empty(Light);
    }

    [AvaloniaFact]
    public void APulseSyncedToATimelineIsPlayedSoughtAndTakenBackWithIt()
    {
        var pulse = _connector.Pulse(length: Length, duration: 100);
        var timeline = Presto.CreateTimeline(new() { Autoplay = false }).Sync(pulse, 50);
        Run(3);
        Assert.Empty(Light);

        timeline.Seek(100);
        Run(1);
        Assert.Equal(60 + 60, Light[^1].Position.X, 3);

        timeline.Seek(0);
        Run(1);
        Assert.Empty(Light);

        timeline.Play();
        Run(6);
        Assert.NotEmpty(Light);
        Run(10);
        Assert.True(timeline.Completed && pulse.Completed);
        Assert.Empty(Light);

        timeline.Seek(100);
        Run(1);
        Assert.NotEmpty(Light);
        timeline.Revert();
        Run(1);
        Assert.Empty(Light);
    }

    [AvaloniaFact]
    public void ARunningPulseFollowsTheLineAsAnEndMoves()
    {
        var pulse = _connector.Pulse(length: Length, duration: Duration);
        Run(8);
        Canvas.SetTop(_card, 130);
        Run(1);

        var (from, to) = (_connector.DrawnPoints[0], _connector.DrawnPoints[^1]);
        Assert.Equal(new Point(60, 140), from);
        var length = Point.Distance(from, to);
        var head = from + ((to - from) * (pulse.Progress * (length + Length) / length));
        Assert.InRange(Point.Distance(head, Light[^1].Position), 0, .1);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void LeavingTheScreenCompletesAPlayingPulse(bool hidden)
    {
        var pulse = _connector.Pulse(duration: Duration);
        var landed = pulse.Then();
        var paused = _connector.Pulse(duration: Duration);
        Run(5);
        paused.Pause();

        if (hidden)
            _panel.IsVisible = false;
        else
            _panel.Children.Remove(_connector);
        Tick();

        Assert.True(landed.IsCompletedSuccessfully);
        Assert.False(paused.Completed);
        Run(2);
        Assert.False(Presto.Engine.IsRunning);
    }

    [AvaloniaFact]
    public void AMoveToAnotherParentKeepsThePulseRunning()
    {
        var pulse = _connector.Pulse(length: Length, duration: Duration);
        Run(5);
        _panel.Children.Remove(_connector);
        ((Canvas)_panel.Children[0]).Children.Add(_connector);
        Run(1);

        Assert.False(pulse.Completed);
        Assert.NotEmpty(Light);
    }

    [AvaloniaFact]
    public void APulseOnAConnectorOffScreenCompletesAtOnce()
    {
        var landed = new Connector { From = _card, To = _other }.Pulse().Then();
        Assert.False(landed.IsCompleted);
        Tick();

        Assert.True(landed.IsCompletedSuccessfully);
    }

    [AvaloniaFact]
    public void DashesTravelAlongTheLineAndBreakIt()
    {
        _connector.Flow = ConnectorFlow.Dashes;
        Tick();
        var before = Dashes();
        Assert.InRange(before.Count(on => on), 40, 60);

        // 5 frames and the 12 ms a timer starts ahead by are 92 ms, at 80 DIPs a second.
        Run(5);
        var after = Dashes();
        Assert.InRange(Enumerable.Range(0, 16).MinBy(shift => Enumerable.Range(20, 70).Count(x => after[x] != before[x - shift])), 6, 9);

        _connector.Flow = ConnectorFlow.None;
        Runs(false);
        Assert.All(Dashes(), Assert.True);
    }

    [AvaloniaFact]
    public void DashesStayPutWhileDrawMovesTheStartOfTheLine()
    {
        Presto.Engine.Defaults.ReducedMotion = true;
        _connector.Flow = ConnectorFlow.Dashes;
        Tick();
        var whole = Dashes();

        _connector.Drawn = (.3, .8);
        Tick();
        var drawn = Dashes();

        Assert.Equal(whole[32..78], drawn[32..78]);
        Assert.DoesNotContain(true, drawn[..29]);
        Assert.DoesNotContain(true, drawn[82..]);
    }

    [AvaloniaFact]
    public void FlowingPulsesAreEvenlySpacedAndTravel()
    {
        Canvas.SetLeft(_card, -400);
        _connector.Flow = ConnectorFlow.Pulses;
        Run(2);
        var before = Heads();
        Assert.True(before.Length >= 3);
        Assert.All(before.Zip(before.Skip(1)).SkipLast(1), pair => Assert.Equal(160, pair.Second - pair.First, 3));

        Run(5);
        Assert.Equal(before[0] + (5 * Frame * .08), Heads()[0], .01);

        double[] Heads() => [.. Light.Where((_, i) => i % 2 == 1).Select(point => point.Position.X)];
    }

    [AvaloniaTheory]
    [InlineData(ConnectorFlow.Dashes)]
    [InlineData(ConnectorFlow.Pulses)]
    public void AFlowRequestsNoFramesWhileThereIsNothingToSee(ConnectorFlow flow)
    {
        _connector.Flow = flow;
        Runs(true);

        _panel.IsVisible = false;
        Runs(false);
        _panel.IsVisible = true;
        Runs(true);

        _panel.Children.Remove(_connector);
        Runs(false);
        _panel.Children.Add(_connector);
        Runs(true);

        _card.IsVisible = false;
        Runs(false);
        _card.IsVisible = true;
        Runs(true);

        _connector.To = null;
        Runs(false);
        _connector.To = _other;
        Runs(true);

        _connector.Drawn = (0, 0);
        Runs(false);
        _connector.Drawn = (0, .5);
        Runs(true);
    }

    [AvaloniaTheory]
    [InlineData(ConnectorFlow.Dashes)]
    [InlineData(ConnectorFlow.Pulses)]
    public void AFlowStandsStillWhileTheReducedMotionFlagIsSet(ConnectorFlow flow)
    {
        _connector.Flow = flow;
        Runs(true);

        Presto.Engine.Defaults.ReducedMotion = true;
        Runs(false);
        Assert.Empty(Light);
        Assert.Equal(flow == ConnectorFlow.Dashes, Dashes().Contains(false));

        Presto.Engine.Defaults.ReducedMotion = false;
        Runs(true);
    }

    [AvaloniaFact]
    public void LightShowsOnlyOnTheDrawnSlice()
    {
        _connector.Flow = ConnectorFlow.Pulses;
        _connector.Drawn = (0, .3);
        var pulse = _connector.Pulse(length: 60, duration: Duration);

        for (var frame = 0; frame < 25; frame++)
        {
            Run(1);
            Assert.All(Light, point => Assert.InRange(point.Position.X, 60, 90 + 1e-6));
        }
        Assert.True(pulse.Completed);
    }

    [AvaloniaFact]
    public void UnderReducedMotionAPulseLightsTheWholeLineAndFades()
    {
        Presto.Engine.Defaults.ReducedMotion = true;
        var pulse = _connector.Pulse(duration: Duration);
        Run(2);
        var opacity = 1 - pulse.Progress;
        Assert.Equal([(new Point(60, 40), 4d, opacity), (new Point(160, 40), 4d, opacity)], Rounded());

        Run(10);
        Assert.InRange(Light[0].Opacity, 0, opacity - .3);
        Run(12);
        Assert.True(pulse.Completed);
        Assert.Empty(Light);
    }

    [AvaloniaFact]
    public void WithoutVaryingLinesTheLightIsDrawnSegmentBySegment()
    {
        List<object?[]> drawn = [];

        new ConnectorLightDrawOperation([new(new(0, 8), 0, 0), new(new(32, 8), 4, .5), new(new(64, 8), 8)], [new(0, 3, Colors.Red)])
            .Render(DistortTests.NoLease.Create([], drawn));

        Assert.Equal([(2d, .25), (6d, .75)], drawn.Select(args => (((IPen)args[0]!).Thickness, ((IPen)args[0]!).Brush!.Opacity)));
    }

    private void Runs(bool expected)
    {
        Run(3);
        Assert.Equal(expected, Presto.Engine.IsRunning);
    }

    // Whether each pixel of the 100 along the line is drawn.
    private bool[] Dashes() => [.. Row(_connector, 40)[60..160].Select(pixel => pixel is { G: > 200, R: < 128 })];

    private (Point, double, double)[] Rounded() =>
        [.. Light.Select(point => (new Point(Math.Round(point.Position.X, 6), Math.Round(point.Position.Y, 6)), Math.Round(point.Width, 6), Math.Round(point.Opacity, 6)))];

    // How far along the line a point on it lies.
    private static double Along(IReadOnlyList<Point> line, Point at)
    {
        var length = 0d;
        for (var i = 1; i < line.Count; i++)
        {
            var run = Point.Distance(line[i - 1], line[i]);
            var there = Point.Distance(line[i - 1], at);
            if (there + Point.Distance(at, line[i]) <= run + 1e-6)
                return length + there;
            length += run;
        }
        throw new InvalidOperationException($"{at} is not on the line.");
    }
}
