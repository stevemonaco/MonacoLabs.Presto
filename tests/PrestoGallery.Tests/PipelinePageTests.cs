using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using PrestoGallery.Showcase;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class PipelinePageTests
{
    private const int LongestRun = 700;

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFullRunPassesTheWorkThroughEveryJobAndEachStartsAsItsPulsesArrive(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Open(failing: false);
        List<PipelineNode> started = [];
        var fullyLit = false;
        Press(page, window, "RunButton");

        Assert.True(SceneHarness.Pump(() =>
        {
            foreach (var node in Jobs(page).Where(node => node.Status == PipelineStatus.Running && !started.Contains(node)))
            {
                started.Add(node);
                Assert.All(Lines(page).Where(line => line.To == node), line => Assert.Equal(PipelineStatus.Passed, ((PipelineNode)line.From!).Status));
            }
            fullyLit |= Lines(page).Any(line => Light(line) is { Count: > 1 } light && light[0].Position == Drawn(line)[0] && light[^1].Position == Drawn(line)[^1]);
            return Jobs(page).All(node => node.Status == PipelineStatus.Passed);
        }, LongestRun).Result);
        TestFrames.Tick(60);

        Assert.Equal(6, started.Count);
        Assert.Equal(reduced, fullyLit);
        Assert.All(Lines(page), line =>
        {
            Assert.Equal(Palette.Aqua.Color, ColorOf(line.Stroke));
            Assert.Equal(ConnectorFlow.None, line.Flow);
            Assert.Empty(Light(line));
        });
        Assert.True(page.GetControl<Button>("RunButton").IsEnabled);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ADraggedJobKeepsItsLinesInEveryFrameAlsoDuringARun(bool reduced, bool touch)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Open(failing: false);
        Press(page, window, "RunButton");
        var build = (PipelineNode)Lines(page)[0].To!;
        var start = SceneHarness.Center(build, window);

        SceneHarness.Drag(window, start, new Vector(40, 90), touch);

        Assert.Equal(start + new Vector(40, 90), SceneHarness.Center(build, window));
        AssertAttached(page, window);
        Assert.True(SceneHarness.Pump(() => Jobs(page).All(node => node.Status == PipelineStatus.Passed), LongestRun).Result);
        AssertAttached(page, window);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFailedJobTurnsItsLineRedAndHoldsTheRestAndARetryRecovers(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Open(failing: true);
        var button = page.GetControl<Button>("RunButton");
        Press(page, window, "RunButton");
        Assert.True(SceneHarness.Pump(() => button.IsEnabled, LongestRun).Result);
        TestFrames.Tick(2);

        var failed = Assert.Single(Jobs(page), node => node.Status == PipelineStatus.Failed);
        Assert.Equal(3, Jobs(page).Count(node => node.Status == PipelineStatus.Passed));
        Assert.Equal(2, Jobs(page).Count(node => node.Status == PipelineStatus.Waiting));
        var line = Assert.Single(Lines(page), line => line.To == failed);
        Assert.Equal(Palette.Coral.Color, ColorOf(line.Stroke));
        Assert.Equal(Palette.Coral.Color, ColorOf(failed.BorderBrush));
        Assert.Equal("Retry", button.Content);

        Press(page, window, "RunButton");
        Assert.True(SceneHarness.Pump(() => button.IsEnabled, LongestRun).Result);
        TestFrames.Tick(2);
        Assert.All(Jobs(page), node => Assert.Equal(PipelineStatus.Passed, node.Status));
        Assert.All(Lines(page), line => Assert.Equal(Palette.Aqua.Color, ColorOf(line.Stroke)));
        Assert.Equal("Run", button.Content);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(1200, false)]
    [InlineData(1200, true)]
    [InlineData(360, false)]
    public void AnAddedJobEasesTheOthersApartWithTheirLinesAndItsOwnLinesDrawThemselvesOn(double width, bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Open(failing: false, width);
        var kept = Lines(page).ToList();
        var last = kept.Single(line => !kept.Any(other => other.From == line.To));

        Press(page, window, "ScanButton");
        TestFrames.Tick(5);

        var added = Lines(page).Except(kept).ToList();
        Assert.Equal(3, added.Count);
        Assert.Equal(4, Lines(page).Intersect(kept).Count());
        var scan = Assert.Single(added.Select(line => line.To).Distinct(), node => added.Any(line => line.From == node));
        if (!reduced)
        {
            Assert.All(added, line => Assert.True(Gaps(line, window).To > 5, "a new line did not draw itself on"));
            // The last line is drawn where its ends are on their way, not where layout has put them.
            var slot = SceneHarness.Slot((Control)last.To!, window);
            var end = last.TranslatePoint(Drawn(last)[^1], window)!.Value;
            Assert.True(Math.Abs(width > 700 ? end.X - slot.X : end.Y - slot.Y) > 2, "the last job did not ease to its new place");
        }

        TestFrames.Tick(90);
        AssertAttached(page, window);

        Press(page, window, "RunButton");
        Assert.True(SceneHarness.Pump(() => Jobs(page).All(node => node.Status == PipelineStatus.Passed), LongestRun).Result);
        Assert.Contains(scan, Jobs(page));
        Assert.True(SceneHarness.Pump(() => page.GetControl<Button>("ScanButton").IsEnabled).Result);

        Press(page, window, "ScanButton");
        TestFrames.Tick(90);
        Assert.Equal(6, Jobs(page).Count);
        Assert.Equal(6, Lines(page).Count);
        AssertAttached(page, window);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AJobDraggedToTheEdgeStaysOnTheStageAsItMakesRoom()
    {
        var (page, window) = Open(failing: false);
        var board = SceneHarness.Slot(page.GetControl<Panel>("Board"), window);
        var last = Jobs(page).Single(node => !Lines(page).Any(line => line.From == node));
        SceneHarness.Drag(window, SceneHarness.Center(last, window), new Vector(300, 0));
        Assert.Equal(board.Right, SceneHarness.Slot(last, window).Right, 1);

        Press(page, window, "ScanButton");
        TestFrames.Tick(90);

        Assert.InRange(SceneHarness.Slot(last, window).Right, board.Left, board.Right + .5);
        AssertAttached(page, window);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void LeavingMidRunRevertsEverythingAndComingBackStartsAfresh(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Open(failing: false);
        var idle = ColorOf(Lines(page)[0].Stroke);
        Press(page, window, "ScanButton");
        Press(page, window, "RunButton");
        Assert.True(SceneHarness.Pump(() => Lines(page).Any(line => Light(line).Count > 0)).Result);
        TestFrames.Tick(20);
        var (nodes, lines) = (Jobs(page), Lines(page));

        window.Content = null;
        TestFrames.Tick(60);

        Assert.All(lines, line => Assert.Equal(idle, ColorOf(line.Stroke)));
        Assert.All(nodes, node => Assert.Equal(Palette.Border.Color, ColorOf(node.BorderBrush)));
        Assert.All(lines.Cast<Control>().Concat(nodes), control => Assert.Empty(Presto.GetAnimations(control)));

        ((ContentControl)page.Parent!).Content = null;
        window.Content = page;
        TestFrames.Tick(90);
        Assert.Equal(6, Jobs(page).Count);
        Assert.All(Jobs(page), node => Assert.Equal(PipelineStatus.Waiting, node.Status));
        Assert.True(page.GetControl<Button>("RunButton").IsEnabled);
        AssertAttached(page, window);
        SceneHarness.Close(window);
    }

    private static (PipelinePage Page, Window Window) Open(bool failing, double width = 1200)
    {
        var page = new PipelinePage();
        page.GetControl<CheckBox>("FailBox").IsChecked = failing;
        var window = SceneHarness.Show(page, width, 900, frames: 90);
        AssertAttached(page, window);
        return (page, window);
    }

    private static void Press(PipelinePage page, Window window, string button) => SceneHarness.Click(window, page.GetControl<Button>(button));

    private static List<PipelineNode> Jobs(PipelinePage page) => [.. page.GetControl<Grid>("Nodes").Children.Cast<PipelineNode>()];

    private static List<Connector> Lines(PipelinePage page) => [.. page.GetControl<Panel>("Lines").Children.Cast<Connector>()];

    private static Color ColorOf(IBrush? brush) => ((ISolidColorBrush)brush!).Color;

    // Every line runs whole, from the middle of the side of one job to that of the next.
    private static void AssertAttached(PipelinePage page, Window window) => Assert.All(Lines(page), line =>
    {
        var (from, to) = Gaps(line, window);
        Assert.InRange(from, 0, .1);
        Assert.InRange(to, 0, .1);
    });

    /// <summary>How far the drawn part of <paramref name="line"/> stops from the middle of each side it joins.</summary>
    private static (double From, double To) Gaps(Connector line, Window window)
    {
        var across = line.FromSide == ConnectorSide.Right;
        var (from, to) = (line.From!, line.To!);
        var start = from.TranslatePoint(across ? new(from.Bounds.Width, from.Bounds.Height / 2) : new(from.Bounds.Width / 2, from.Bounds.Height), window)!.Value;
        var end = to.TranslatePoint(across ? new(0, to.Bounds.Height / 2) : new(to.Bounds.Width / 2, 0), window)!.Value;
        return (Point.Distance(start, line.TranslatePoint(Drawn(line)[0], window)!.Value), Point.Distance(end, line.TranslatePoint(Drawn(line)[^1], window)!.Value));
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_DrawnPoints")]
    private static extern IReadOnlyList<Point> Drawn(Connector line);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_LightPoints")]
    private static extern IReadOnlyList<ScenePoint> Light(Connector line);
}
