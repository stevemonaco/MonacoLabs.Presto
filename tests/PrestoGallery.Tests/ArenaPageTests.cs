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
    [InlineData("Missiles")]
    [InlineData("Tracer")]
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
        foreach (var flame in jet.Particles)
            reach = Math.Max(reach, Point.Distance(muzzle, new Point(flame.X, flame.Y)));
        Assert.InRange(reach / aim.Length, .85, 1.2);

        Assert.True(SceneHarness.Pump(() => impact.All(system => system.IsFinished), rounds: 150).Result);
        TestFrames.Tick(40);
        Assert.Equal(1, target.Opacity);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData("Missiles", 0, 8, false)]
    [InlineData("Missiles", 9, 8, true)]
    [InlineData("Tracer", 0, 10, false)]
    public void EachRoundLeavesTheMuzzleWithATrailAndTheImpactPlaysAsTheLastOneLands(string weapon, int index, int rounds, bool lob)
    {
        var page = new ArenaPage();
        var window = SceneHarness.Show(page, 1700, 1300);
        var target = page.GetControl<Canvas>("Targets").Children[index];
        Choose(page, window, weapon);
        SceneHarness.Click(window, target);

        HashSet<ParticleSystem> flown = [];
        Assert.True(SceneHarness.Pump(() =>
        {
            flown.UnionWith(Systems(page).Where(system => system.Params.Along is not null));
            var landed = flown.Count(system => system.Params.Attached && system.IsFinished);
            Assert.True(landed >= rounds - 1 || Impact(page, target, rounds: 0).Count == 0, "the target blew up with rounds still in the air");
            return landed == rounds;
        }, rounds: 200).Result);
        Assert.NotEmpty(Impact(page, target, rounds: 3));

        var turret = NearestTurret(page, target);
        Assert.Equal(rounds * 2, flown.Count);
        Assert.All(flown, system =>
        {
            var path = system.Params.Along!.Path;
            var (from, to) = (At(path, 0), At(path, path.Length));
            Assert.Equal(40, Point.Distance(from, turret.Bounds.Center), 3);
            Assert.InRange(Point.Distance(to, target.Bounds.Center), 0, 30);
            Assert.Equal(lob, path.Length > Point.Distance(from, to) * 1.05);
        });
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData("Missiles")]
    [InlineData("Tracer")]
    public void LeavingThePageMidFlightLandsNoRound(string weapon)
    {
        var page = new ArenaPage();
        var window = SceneHarness.Show(page, 1700, 1300);
        var target = page.GetControl<Canvas>("Targets").Children[9];
        Choose(page, window, weapon);
        SceneHarness.Click(window, target);
        Assert.True(SceneHarness.Pump(() => Systems(page).Count(system => system.Params.Attached) > 2).Result);
        var systems = Systems(page);

        SceneHarness.Close(window);
        TestFrames.Tick(100);

        Assert.All(systems, system => Assert.True(system.IsFinished, "a round outlived the page"));
        Assert.Equal(1, target.Opacity);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DraggingTheCardOnTheZoomedBoardTrailsSparksUntilReleasedAndNeitherPansNorFires(bool touch)
    {
        var page = new ArenaPage();
        var window = SceneHarness.Show(page, 900, 700);
        var board = page.GetControl<Panel>("Board");
        var card = page.GetControl<Border>("Card");
        window.MouseWheel(SceneHarness.Center(board, window), new Vector(0, 3), RawInputModifiers.Control);
        TestFrames.Tick(60);
        var zoom = board.TransformToVisual(window)!.Value;
        Assert.True(zoom.M11 > 1.3, "the board did not zoom");
        var start = card.Bounds.Center;
        var toTarget = SceneHarness.Center(Target(page), window) - SceneHarness.Center(card, window);

        SceneHarness.Drag(window, SceneHarness.Center(card, window), toTarget, touch);

        Assert.Equal(zoom, board.TransformToVisual(window)!.Value);
        Assert.InRange(Point.Distance(Target(page).Bounds.Center, card.Bounds.Center), 0, .01);
        var sparks = Assert.Single(Systems(page));
        Assert.InRange(Point.Distance(card.Bounds.Center, new Point(sparks.X, sparks.Y)), 0, .01);
        var reach = sparks.Particles.ToArray().Max(spark => Point.Distance(card.Bounds.Center, new Point(spark.X, spark.Y)));
        Assert.True(reach > Point.Distance(start, card.Bounds.Center) / 2, "the sparks did not stay behind along the way");

        Assert.True(SceneHarness.Pump(() => sparks.IsFinished).Result);
        SceneHarness.Click(window, card);
        TestFrames.Tick(60);
        Assert.Empty(Systems(page));
        Assert.Equal(1, Target(page).Opacity);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void UnderReducedMotionTheCardDragsWithoutSparks()
    {
        using var reduced = ReducedMotion.On();
        var page = new ArenaPage();
        var window = SceneHarness.Show(page, 900, 700);
        var card = page.GetControl<Border>("Card");
        var start = card.Bounds.Center;

        SceneHarness.Drag(window, SceneHarness.Center(card, window), new Vector(60, 0));

        Assert.Equal(start + new Vector(60, 0), card.Bounds.Center);
        Assert.Empty(Systems(page));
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

    /// <summary>Ticks until the smoke and debris, larger bursts than a round's own dust, start at <paramref name="target"/>'s center, and returns their systems.</summary>
    private static List<ParticleSystem> Impact(ArenaPage page, Control target, int rounds = 90)
    {
        List<ParticleSystem> found = [];
        SceneHarness.Pump(() => (found = [.. Systems(page).Where(system => system.Params.Burst > 5 && Near(system, target, .001))]).Count > 0, rounds);
        return found;
    }

    private static Point At(MotionPath path, double distance)
    {
        path.Sample(distance, out var x, out var y, out _);
        return new Point(x, y);
    }

    private static bool Near(ParticleSystem system, Control target, double distance) =>
        Point.Distance(new Point(system.X, system.Y), target.Bounds.Center) <= distance;

    private static List<ParticleSystem> Systems(ArenaPage page) =>
        SceneHarness.ParticleSystems(page.GetControl<CompositorCanvas>("Effects"));
}
