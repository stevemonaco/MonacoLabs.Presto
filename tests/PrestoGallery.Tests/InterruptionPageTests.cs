using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using MonacoLabs.Presto;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

/// <summary>
/// SAMPLES-PLAN §4.8: what each composition leaves alive behind a burst, what canceling the newest retarget reveals,
/// that a click in one pane is mirrored into the other two, and what the rings, ghosts and trails draw. The clicks are here because the DevTools MCP drives a
/// Button through its automation peer and has no pointer input at all.
/// </summary>
public sealed class InterruptionPageTests
{
    private const double Width = 1000;
    private const double Height = 820;
    private const int BurstFrames = 44;
    private const int RetargetFrames = 70;
    private const double HoverJump = 0.02;
    private const int HoverFrames = 3; // early, while OutQuint still rises steeply, or restart's snap is under a frame's travel

    private static readonly Composition[] Modes = [Composition.Replace, Composition.Overlap, Composition.Additive];

    [AvaloniaFact]
    public void ABurstLeavesReplaceHoldingOneAnimationAndOverlapHoldingAllFiveUntilTheyComplete()
    {
        var page = new InterruptionPage();
        var window = SceneHarness.Show(page, Width, Height);

        page.Burst();
        TestFrames.Tick(BurstFrames);

        Assert.Equal(1, page.Alive(Composition.Replace));
        Assert.Equal(5, page.Alive(Composition.Overlap));

        TestFrames.Tick(RetargetFrames);
        foreach (var mode in Modes)
            Assert.Equal(0, page.Alive(mode));

        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void CancelingTheNewestYanksOverlapBackTowardTheOlderTargetsAndStopsReplaceWhereItIs()
    {
        var page = new InterruptionPage();
        var window = SceneHarness.Show(page, Width, Height);
        Point[] script = [new(0.2, 0.2), new(0.8, 0.8), new(0.2, 0.8), new(0.8, 0.2), new(0.2, 0.2)];

        foreach (var relative in script)
        {
            ClickAt(window, page, Composition.Overlap, relative);
            TestFrames.Tick(10);
        }

        var last = Mirrored(page, Composition.Overlap, script[^1]);
        var overlapBefore = Point.Distance(page.Drawn(Composition.Overlap), last);
        var replaceBefore = page.Drawn(Composition.Replace);

        page.CancelNewest();
        TestFrames.Tick(4);

        var overlapAfter = Point.Distance(page.Drawn(Composition.Overlap), last);
        Assert.True(overlapAfter > overlapBefore + 4, $"overlap went from {overlapBefore:0.#}px to {overlapAfter:0.#}px off the last target");
        for (var frame = 0; frame < 10; frame++)
        {
            Assert.True(Point.Distance(page.Drawn(Composition.Replace), replaceBefore) < 1, "replace kept moving after its only animation was canceled");
            TestFrames.Tick();
        }

        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ClickingOnePaneSendsAllThreePucksToTheSameRelativePoint()
    {
        var page = new InterruptionPage();
        var window = SceneHarness.Show(page, Width, Height);
        var relative = new Point(0.7, 0.4);

        ClickAt(window, page, Composition.Additive, relative);
        TestFrames.Tick(RetargetFrames);

        foreach (var mode in Modes)
        {
            var target = Mirrored(page, mode, relative);
            var drawn = page.Drawn(mode);
            Assert.Equal(target.X, drawn.X, 1);
            Assert.Equal(target.Y, drawn.Y, 1);
        }

        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AClickRingsItsTargetInEveryPaneUntilTheMoveEndsAndResetClearsTheRings()
    {
        var page = new InterruptionPage();
        var window = SceneHarness.Show(page, Width, Height);
        var relative = new Point(0.3, 0.6);

        ClickAt(window, page, Composition.Replace, relative);
        TestFrames.Tick();
        foreach (var mode in Modes)
        {
            var ring = Assert.Single(Shown(page, mode, "ring"));
            var target = Mirrored(page, mode, relative);
            Assert.Equal(target.X, Center(ring).X, 6);
            Assert.Equal(target.Y, Center(ring).Y, 6);
        }
        TestFrames.Tick(RetargetFrames);
        foreach (var mode in Modes)
            Assert.Empty(Shown(page, mode, "ring"));

        page.Burst();
        TestFrames.Tick(BurstFrames);
        Assert.Equal(5, Shown(page, Composition.Overlap, "ring").Count());
        SceneHarness.Click(window, page.GetControl<Button>("ResetPucks"));
        TestFrames.Tick();
        foreach (var mode in Modes)
        {
            Assert.Empty(Shown(page, mode, "ring"));
            Assert.Empty(Ghosts(page, mode));
        }
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void RingsShowWhatIsStillRunningSoReplaceKeepsOneWhileOverlapAndAdditiveKeepEveryMove()
    {
        var page = new InterruptionPage();
        var window = SceneHarness.Show(page, Width, Height);

        page.Burst();
        TestFrames.Tick(BurstFrames);

        Assert.Single(Shown(page, Composition.Replace, "ring"));
        Assert.Equal(5, Shown(page, Composition.Overlap, "ring").Count());
        Assert.Equal(5, Shown(page, Composition.Additive, "ring").Count());

        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void OnlyOverlapGhostsTheOlderMovesTheNewestOneOverwrites()
    {
        var page = new InterruptionPage();
        var window = SceneHarness.Show(page, Width, Height);

        page.Burst();
        TestFrames.Tick(BurstFrames);

        Assert.Empty(Ghosts(page, Composition.Replace));
        Assert.Empty(Ghosts(page, Composition.Additive));
        var ghosts = Ghosts(page, Composition.Overlap).ToList();
        Assert.Equal(4, ghosts.Count);
        var puck = page.Drawn(Composition.Overlap);
        Assert.All(ghosts, ghost => Assert.True(Point.Distance(Center(ghost), puck) > 2, "a ghost sits on the puck"));

        page.CancelNewest();
        TestFrames.Tick();
        Assert.Equal(3, Ghosts(page, Composition.Overlap).Count());

        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void RingsAndGhostsAreReusedAcrossBursts()
    {
        var page = new InterruptionPage();
        var window = SceneHarness.Show(page, Width, Height);

        for (var round = 0; round < 3; round++)
        {
            page.Burst();
            TestFrames.Tick(BurstFrames + RetargetFrames);
        }

        Assert.Equal(5, All(page, Composition.Overlap, "ring").Count());
        Assert.Equal(5, All(page, Composition.Overlap, "ghost").Count());
        Assert.Equal(2, All(page, Composition.Replace, "ring").Count());

        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void EachPuckDrawsAFixedTrailThatFollowsItsPathFadesAndClearsOnReset()
    {
        var page = new InterruptionPage();
        var window = SceneHarness.Show(page, Width, Height);
        var trailLength = All(page, Composition.Replace, "trail").Count();

        page.Burst();
        TestFrames.Tick(20);

        foreach (var mode in Modes)
        {
            var dots = All(page, mode, "trail").ToList();
            Assert.Equal(trailLength, dots.Count);
            var lit = dots.Where(dot => dot.Opacity > 0).ToList();
            Assert.True(lit.Count > 10, $"{mode} lit {lit.Count} dots");
            Assert.True(lit.Max(dot => dot.Opacity) - lit.Min(dot => dot.Opacity) > 0.1, $"{mode}'s trail does not fade");
            Assert.True(lit.Select(dot => Center(dot)).Distinct().Count() > 10, $"{mode}'s trail does not follow the puck");
        }

        TestFrames.Tick(RetargetFrames + 60);
        AssertTrailsGathered(page);

        page.Burst();
        TestFrames.Tick(20);
        SceneHarness.Click(window, page.GetControl<Button>("ResetPucks"));
        TestFrames.Tick();
        AssertTrailsGathered(page);
        foreach (var mode in Modes)
            Assert.Equal(trailLength, All(page, mode, "trail").Count());

        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AtRestThePageLetsTheEngineSleepUntilTheNextMove()
    {
        var page = new InterruptionPage();
        var window = SceneHarness.Show(page, Width, Height);
        TestFrames.Tick(80);
        Assert.False(Presto.Engine.IsRunning, "the page kept the engine awake before the first move");

        ClickAt(window, page, Composition.Replace, new Point(0.7, 0.4));
        TestFrames.Tick(20);
        Assert.True(Presto.Engine.IsRunning);
        Assert.Contains(All(page, Composition.Replace, "trail"), dot => dot.Opacity > 0);

        TestFrames.Tick(RetargetFrames + 60);
        Assert.False(Presto.Engine.IsRunning, "the page kept the engine awake after the move");
        foreach (var mode in Modes)
            Assert.All(All(page, mode, "trail"), dot => Assert.Equal(0, dot.Opacity));

        SceneHarness.Close(window);
    }

    private static void AssertTrailsGathered(InterruptionPage page)
    {
        foreach (var mode in Modes)
        {
            var puck = page.Drawn(mode);
            Assert.All(All(page, mode, "trail").Where(dot => dot.Opacity > 0), dot => Assert.True(Point.Distance(Center(dot), puck) < 0.5, "a lit trail dot is away from a resting puck"));
        }
    }

    [AvaloniaFact]
    public void ResetTakesEveryCountToZeroAndPutsThePucksBackHome()
    {
        var page = new InterruptionPage();
        var window = SceneHarness.Show(page, Width, Height);

        page.Burst();
        TestFrames.Tick(BurstFrames);
        Assert.True(page.Alive(Composition.Overlap) > 0, "the burst never retargeted anything");

        SceneHarness.Click(window, page.GetControl<Button>("ResetPucks"));
        TestFrames.Tick(2);

        foreach (var mode in Modes)
        {
            Assert.Equal(0, page.Alive(mode));
            Assert.Equal(0d, Presto.Get(Puck(page, mode), "X"));
            Assert.Equal(0d, Presto.Get(Puck(page, mode), "Y"));
        }

        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void LeavingAHalfRaisedTileUnderRetargetCarriesOnFromTheCurrentScaleWithoutAJump()
    {
        var (before, after) = ScaleAcrossALeave(restart: false);

        Assert.True(after <= before, $"the scale went back up from {before:0.###} to {after:0.###} on the leave");
    }

    [AvaloniaFact]
    public void LeavingAHalfRaisedTileUnderRestartJumpsItToTheHoveredScaleFirst()
    {
        var (before, after) = ScaleAcrossALeave(restart: true);

        Assert.True(after - before > HoverJump, $"the scale went from {before:0.###} to {after:0.###} on the leave");
    }

    private static (double Before, double After) ScaleAcrossALeave(bool restart)
    {
        var page = new InterruptionPage();
        var window = SceneHarness.Show(page, Width, Height);
        page.GetControl<ToggleSwitch>("HoverMode").IsChecked = restart;
        var tile = page.GetControl<UniformGrid>("Tiles").Children[1];

        window.MouseMove(SceneHarness.Center(tile, window));
        TestFrames.Tick(HoverFrames);
        var before = (double)Presto.Get(tile, "Scale")!;
        window.MouseMove(new Point(Width - 1, Height - 1));
        TestFrames.Tick();
        var after = (double)Presto.Get(tile, "Scale")!;

        SceneHarness.Close(window);
        return (before, after);
    }

    private static Border Puck(InterruptionPage page, Composition mode) => page.GetControl<Border>($"{mode}Puck");

    private static Canvas Pane(InterruptionPage page, Composition mode) => page.GetControl<Canvas>($"{mode}Pane");

    private static IEnumerable<Ellipse> All(InterruptionPage page, Composition mode, string kind) =>
        Pane(page, mode).Children.OfType<Ellipse>().Where(ellipse => ellipse.Classes.Contains(kind));

    private static IEnumerable<Ellipse> Shown(InterruptionPage page, Composition mode, string kind) =>
        All(page, mode, kind).Where(ellipse => ellipse.IsVisible);

    private static IEnumerable<Ellipse> Ghosts(InterruptionPage page, Composition mode) =>
        Shown(page, mode, "ghost").Where(ghost => ghost.Opacity > 0);

    private static Point Center(Ellipse ellipse) =>
        new Rect(Canvas.GetLeft(ellipse), Canvas.GetTop(ellipse), ellipse.Width, ellipse.Height).Center;

    private static Point Mirrored(InterruptionPage page, Composition mode, Point relative)
    {
        var size = Pane(page, mode).Bounds.Size;
        return new Point(relative.X * size.Width, relative.Y * size.Height);
    }

    private static void ClickAt(Window window, InterruptionPage page, Composition mode, Point relative)
    {
        var pane = Pane(page, mode);
        var point = pane.TranslatePoint(Mirrored(page, mode, relative), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
    }
}
