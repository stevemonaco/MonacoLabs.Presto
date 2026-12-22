using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Compositor;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class ArenaPageTests
{
    [AvaloniaFact]
    public void AShotOnThePannedAndZoomedBoardHitsAtTheTargetsBoardPositionAndTheTargetRisesOnceTheSmokeFades()
    {
        var page = new ArenaPage();
        var window = SceneHarness.Show(page, 900, 700);
        var board = page.GetControl<Panel>("Board");
        var center = SceneHarness.Center(board, window);
        SceneHarness.Drag(window, center, new Vector(60, 40));
        window.MouseWheel(center, new Vector(0, 3), RawInputModifiers.Control);
        TestFrames.Tick(60);
        Assert.True(board.TransformToVisual(window)!.Value.M11 > 1.3, "the board did not zoom");
        Assert.NotEqual(center, SceneHarness.Center(board, window));
        Assert.Empty(Systems(page));
        var target = Target(page);

        SceneHarness.Click(window, target);
        var impact = Impact(page, target);

        Assert.True(impact.Count >= 2, "no smoke and debris at the target");
        Assert.Contains(Systems(page), system => system.Params.Burst == 1 && Near(system, target, 40));
        Assert.Empty(SceneHarness.ParticleOverlays(page));
        TestFrames.Tick(20);
        Assert.Equal(0, target.Opacity);

        Assert.True(SceneHarness.Pump(() => impact.All(system => system.IsFinished), rounds: 150).Result);
        TestFrames.Tick(40);
        Assert.Equal(1, target.Opacity);
        Assert.Equal(1, SceneHarness.At(target, "Scale"));
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData("Shell")]
    [InlineData("Laser")]
    public void UnderReducedMotionAShotBlinksTheTargetAndDrawsNothing(string weapon)
    {
        using var reduced = ReducedMotion.On();
        var page = new ArenaPage();
        var window = SceneHarness.Show(page, 900, 700);
        var target = Target(page);
        Choose(page, window, weapon);

        SceneHarness.Click(window, target);
        TestFrames.Tick(12);
        Assert.InRange(target.Opacity, .3, .95);
        Assert.Empty(Beams(page));
        TestFrames.Tick(60);

        Assert.Equal(1, target.Opacity);
        Assert.Empty(Systems(page));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void LeavingThePageMidShotEndsEveryEffectAndRestoresTheTarget()
    {
        var page = new ArenaPage();
        var window = SceneHarness.Show(page, 900, 700);
        var target = Target(page);
        SceneHarness.Click(window, target);
        Assert.NotEmpty(Impact(page, target));
        TestFrames.Tick(10);
        var systems = Systems(page);
        Assert.NotEmpty(systems);

        SceneHarness.Close(window);
        TestFrames.Tick(60);

        Assert.All(systems, system => Assert.True(system.IsFinished, "an effect outlived the page"));
        Assert.Equal(1, target.Opacity);
        Assert.Empty(Presto.GetAnimations(target));
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(9)]
    public void TheFlamerEmitsOneRampedJetFromTheMuzzleThatReachesTheTargetAsTheImpactPlays(int index)
    {
        var page = new ArenaPage();
        var window = SceneHarness.Show(page, 1700, 1300);
        var target = page.GetControl<Canvas>("Targets").Children[index];
        Choose(page, window, "Flamer");
        Assert.Empty(Systems(page));

        SceneHarness.Click(window, target);
        Assert.True(SceneHarness.Pump(() => Systems(page).Count > 0).Result);
        var jet = Assert.Single(Systems(page));

        Assert.NotNull(jet.Params.ColorOverLife);
        Assert.Equal(ParticleShape.Glow() with { Blend = Blend.Add }, jet.Params.Shape);
        var muzzle = new Point(jet.X, jet.Y);
        var turret = NearestTurret(page, target);
        Assert.Equal(40, Point.Distance(muzzle, turret.Bounds.Center), 3);
        Vector aim = target.Bounds.Center - muzzle;
        Assert.Equal(Math.Atan2(aim.Y, aim.X) * 180 / Math.PI, jet.Params.Angle, 3);

        var impact = Impact(page, target);
        Assert.NotEmpty(impact);
        Assert.Single(Systems(page), system => system.Params.ColorOverLife is not null);
        var reach = 0d;
        foreach (var flame in jet.Particles) reach = Math.Max(reach, Point.Distance(muzzle, new Point(flame.X, flame.Y)));
        Assert.InRange(reach / aim.Length, .85, 1.2);

        Assert.True(SceneHarness.Pump(() => impact.All(system => system.IsFinished), rounds: 150).Result);
        TestFrames.Tick(40);
        Assert.Equal(1, target.Opacity);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheLaserDrawsOneBeamFromTheMuzzleToTheTargetAndTheImpactPlaysAsItHits()
    {
        var page = new ArenaPage();
        var window = SceneHarness.Show(page, 900, 700);
        var target = Target(page);
        Choose(page, window, "Laser");

        SceneHarness.Click(window, target);
        Assert.True(SceneHarness.Pump(() => Beams(page).Count > 0).Result);
        var beam = Assert.Single(Beams(page));

        var turret = NearestTurret(page, target);
        Assert.Equal(target.Bounds.Center, beam.To);
        Assert.Equal(40, Point.Distance(beam.From, turret.Bounds.Center), 3);
        Assert.Equal(Point.Distance(turret.Bounds.Center, beam.To) - 40, Point.Distance(beam.From, beam.To), 3);
        Assert.Empty(Systems(page));

        Assert.NotEmpty(Impact(page, target));
        Assert.Same(beam, Assert.Single(Beams(page)));
        Assert.InRange(beam.Strength, .5, 1);
        var (pixels, stride) = SceneHarness.Capture(page);
        var middle = page.GetControl<Panel>("Board").TranslatePoint(beam.From + ((beam.To - beam.From) / 2), window)!.Value;
        Assert.InRange(SceneHarness.Luminance(SceneHarness.PixelAt(pixels, ((int)middle.Y * stride / 4) + (int)middle.X)), .5, 1);

        Assert.True(SceneHarness.Pump(() => Beams(page).Count == 0).Result);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void LaserShotsFiredTogetherEachKeepTheirBeam()
    {
        var page = new ArenaPage();
        var window = SceneHarness.Show(page, 1700, 1300);
        var targets = page.GetControl<Canvas>("Targets").Children;
        Choose(page, window, "Laser");

        SceneHarness.Click(window, targets[1]);
        SceneHarness.Click(window, targets[5]);

        Assert.True(SceneHarness.Pump(() => Beams(page).Count == 2).Result);
        Assert.Equal([targets[1].Bounds.Center, targets[5].Bounds.Center], Beams(page).Select(beam => beam.To));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void LeavingThePageMidShotLeavesNoBeam()
    {
        var page = new ArenaPage();
        var window = SceneHarness.Show(page, 900, 700);
        Choose(page, window, "Laser");
        SceneHarness.Click(window, Target(page));
        Assert.True(SceneHarness.Pump(() => Beams(page).Count > 0).Result);

        SceneHarness.Close(window);
        TestFrames.Tick();

        Assert.Empty(Beams(page));
    }

    private static void Choose(ArenaPage page, Window window, string weapon)
    {
        var tab = page.GetControl<TabStrip>("Weapons").Items.Cast<TabStripItem>().Single(tab => (string)tab.Content! == weapon);
        SceneHarness.Click(window, tab);
        Assert.True(tab.IsSelected);
    }

    private static IReadOnlyList<BeamScene.Beam> Beams(ArenaPage page) => ((BeamScene)page.GetControl<CompositorCanvas>("Beams").Scene!).Beams;

    private static Control Target(ArenaPage page) => page.GetControl<Canvas>("Targets").Children[0];

    private static Control NearestTurret(ArenaPage page, Control target) =>
        page.GetControl<Canvas>("Turrets").Children.MinBy(turret => Point.Distance(turret.Bounds.Center, target.Bounds.Center))!;

    /// <summary>Ticks until the smoke and debris start at <paramref name="target"/>'s center, and returns their systems.</summary>
    private static List<ParticleSystem> Impact(ArenaPage page, Control target)
    {
        List<ParticleSystem> found = [];
        SceneHarness.Pump(() => (found = [.. Systems(page).Where(system => system.Params.Burst > 1 && Near(system, target, .001))]).Count > 0, rounds: 90);
        return found;
    }

    private static bool Near(ParticleSystem system, Control target, double distance) =>
        Point.Distance(new Point(system.X, system.Y), target.Bounds.Center) <= distance;

    private static List<ParticleSystem> Systems(ArenaPage page) =>
        SceneHarness.ParticleSystems(page.GetControl<CompositorCanvas>("Effects"));
}
