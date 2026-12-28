using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Shaders;
using PrestoGallery.Showcase;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

/// <summary>
/// Lantern lake: the lanterns' own motion never holds still and a formation switch lands each one on its new home, while
/// the touch gestures, all offsets, are measured against the ghosts, which get the own motion alone. Under reduced motion
/// the lanterns hold still and the gestures only brighten them or land at once.
/// </summary>
public sealed class LanternLakePageTests
{
    private const double Width = 1280;
    private const double Height = 1000;
    private const double MaxBob = 7;
    private const double MaxDrift = 18;
    private const int SwitchFrames = 120; // 1400 ms plus the 360 ms sweep, and a little more
    private const double RippleReach = 260;
    private const double StirReach = 90;
    private const double MaxSway = 4;
    private const int Near = 20; // mid-lake in Scatter, with lanterns all around it
    private static readonly (double Offset, Color Color)[] Gradient = [(0, Palette.Amber.Color), (1, Palette.Coral.Color)];
    private static readonly (string Name, Color Color)[] WaterPalette =
    [
        ("night", Palette.Background.Color), ("deep", Palette.AccentDeep.Color), ("dim", Palette.AccentDim.Color),
        ("pale", Palette.AccentPale.Color), ("warm", Palette.Amber.Color),
    ];

    [AvaloniaFact]
    public void AFormationSwitchLandsEachLanternOnItsNewHomeWithinItsLoopsAndOnItsGhost()
    {
        var (page, window) = Show();

        page.Choose(LanternFormation.Heart);
        TestFrames.Tick(SwitchFrames);

        Assert.Equal(LanternFormation.Heart, page.Formation);
        for (var i = 0; i < page.Count; i++)
        {
            var drawn = page.Drawn(i);
            var home = page.Home(i);
            Assert.True(Math.Abs(drawn.X - home.X) <= MaxDrift && Math.Abs(drawn.Y - home.Y) <= MaxBob,
                $"lantern {i} is drawn at {drawn}, off its home {home}");
            Assert.True(Point.Distance(drawn, page.GhostDrawn(i)) < 0.5, $"lantern {i} at {drawn} is off its ghost at {page.GhostDrawn(i)}");
        }
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ARippleLiftsAndBrightensANearLanternAndSettlesItBackOntoItsGhostInAmberAndCoral()
    {
        var (page, window) = Show();
        var ghostBefore = page.GhostDrawn(Near);

        page.Ripple(page.Drawn(Near) + new Vector(0, 20));
        var peak = 0.0;
        var lift = 0.0;
        for (var f = 0; f < 40; f++)
        {
            TestFrames.Tick();
            peak = Math.Max(peak, page.GhostDrawn(Near).Y - page.Drawn(Near).Y);
            lift = Math.Max(lift, Lift(page, Near));
        }
        TestFrames.Tick(80);

        Assert.True(peak > 10, $"the lantern rose only {peak:0.0} DIP above its ghost");
        Assert.True(OffGhost(page, Near) < 0.5, $"the lantern is {OffGhost(page, Near):0.00} DIP off its ghost after the wave");
        Assert.True(Point.Distance(page.GhostDrawn(Near), ghostBefore) > 0.5, "the ghost held still, so the lantern did not settle onto moving motion");
        Assert.True(lift > 20, $"the body's stops brightened by only {lift:0}");
        Assert.Equal(Gradient, BodyStops(page, Near));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ARipplesWaveReachesNearerLanternsFirst()
    {
        var (page, window) = Show();
        var at = page.Drawn(Near) + new Vector(0, 20);
        var reached = Enumerable.Range(0, page.Count).Select(i => (i, d: Point.Distance(page.Drawn(i), at))).Where(n => n.d < RippleReach - 40).ToArray();

        page.Ripple(at);
        var started = new int?[page.Count];
        for (var f = 0; f < 40; f++)
        {
            TestFrames.Tick();
            foreach (var (i, _) in reached)
                started[i] ??= OffGhost(page, i) > 0.5 ? f : null;
        }

        Assert.True(reached.Length > 4, $"only {reached.Length} lanterns lie within reach");
        Assert.All(reached, n => Assert.True(started[n.i] != null, $"lantern {n.i}, {n.d:0} DIP from the tap, never left its ghost"));
        // 60 DIP is 100 ms of wave at 0.6 px/ms, six frames.
        var outOfOrder = reached.SelectMany(a => reached.Where(b => b.d > a.d + 60 && started[b.i] <= started[a.i]).Select(b => $"{b.i} before {a.i}")).ToList();
        Assert.True(outOfOrder.Count == 0, $"farther lanterns started first: {string.Join(", ", outOfOrder)}");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void LanternsOutOfARipplesReachStayOnTheirGhosts()
    {
        var (page, window) = Show();
        var at = page.Drawn(Near) + new Vector(0, 20);
        var beyond = Enumerable.Range(0, page.Count).Where(i => Point.Distance(page.Drawn(i), at) > RippleReach + 1).ToArray();

        page.Ripple(at);
        var worst = 0.0;
        for (var f = 0; f < 100; f++)
        {
            TestFrames.Tick();
            foreach (var i in beyond)
                worst = Math.Max(worst, OffGhost(page, i));
        }

        Assert.NotEmpty(beyond);
        Assert.True(worst < 0.5, $"a lantern out of reach left its ghost by {worst:0.00} DIP");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AGustLeansAndBrightensTheLanternsInOrderOfXAndReturnsThemOntoTheirGhostsInAmberAndCoral()
    {
        var (page, window) = Show();
        var byX = Enumerable.Range(0, page.Count).OrderBy(i => page.Drawn(i).X).ToArray();

        page.Gust();
        var leaned = new int?[page.Count];
        var lift = new double[page.Count];
        for (var f = 0; f < 80; f++)
        {
            TestFrames.Tick();
            for (var i = 0; i < page.Count; i++)
            {
                leaned[i] ??= page.Tilt(i) > MaxSway + 3 ? f : null;
                lift[i] = Math.Max(lift[i], Lift(page, i));
            }
        }
        TestFrames.Tick(60);

        Assert.All(byX, i => Assert.True(leaned[i] != null, $"lantern {i} never leaned"));
        Assert.True(byX[..5].Max(i => leaned[i]) < byX[^5..].Min(i => leaned[i]), "the gust did not sweep from left to right");
        var off = Enumerable.Range(0, page.Count).Where(i => OffGhost(page, i) >= 0.5).ToList();
        Assert.True(off.Count == 0, $"lanterns {string.Join(", ", off)} did not return onto their ghosts");
        Assert.All(Enumerable.Range(0, page.Count), i => Assert.True(lift[i] > 15, $"lantern {i}'s body brightened by only {lift[i]:0}"));
        Assert.All(Enumerable.Range(0, page.Count), i => Assert.Equal(Gradient, BodyStops(page, i)));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AStirLeavesTheLanternsItTouchedApartFromTheirGhostsStillBobbing()
    {
        var (page, window) = Show();
        var at = page.Drawn(Near);
        var untouched = Enumerable.Range(0, page.Count).Where(i => Point.Distance(page.Drawn(i), at) > StirReach + 1).ToArray();

        page.Stir(at - new Vector(30, 0), at);
        TestFrames.Tick(40);
        var ys = new List<double>();
        for (var f = 0; f < 30; f++)
        {
            TestFrames.Tick();
            ys.Add(page.Drawn(Near).Y);
            var apart = page.Drawn(Near) - page.GhostDrawn(Near);
            Assert.True(Math.Abs(apart.X - 30) < 0.5 && Math.Abs(apart.Y) < 0.5, $"the stirred lantern lies {apart} from its ghost, not the 30 DIP nudge");
        }

        Assert.True(ys.Max() - ys.Min() > 0.5, "the stirred lantern stopped bobbing");
        var off = untouched.Where(i => OffGhost(page, i) >= 0.5).ToList();
        Assert.True(off.Count == 0, $"untouched lanterns {string.Join(", ", off)} left their ghosts");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AGlowPoolSlidesWithItsLanternThroughARippleAGustAndAStirButStaysOnTheWaterAsItRises()
    {
        var (page, window) = Show();
        var under = page.PoolDrawn(Near).X - page.Drawn(Near).X;
        var water = page.PoolDrawn(Near).Y;
        void AssertUnder(string when)
        {
            var off = page.PoolDrawn(Near).X - page.Drawn(Near).X - under;
            Assert.True(Math.Abs(off) < 0.5, $"{when}, the pool is {off:0.00} DIP beside its lantern");
        }

        page.Ripple(page.Drawn(Near) + new Vector(-20, 20));
        for (var f = 0; f < 40; f++)
        {
            TestFrames.Tick();
            AssertUnder($"{f} frames into the ripple");
        }
        Assert.True(Math.Abs(page.PoolDrawn(Near).Y - water) < 0.5, "the pool rose with its lantern");
        TestFrames.Tick(80);

        page.Gust();
        for (var f = 0; f < 60; f++)
        {
            TestFrames.Tick();
            AssertUnder($"{f} frames into the gust");
        }
        TestFrames.Tick(80);

        var before = page.PoolDrawn(Near);
        var at = page.Drawn(Near);
        page.Stir(at - new Vector(0, 24), at);
        TestFrames.Tick(40);
        AssertUnder("after a stir");
        Assert.True(Math.Abs(page.PoolDrawn(Near).Y - before.Y - 24) < 0.5, $"the pool moved {page.PoolDrawn(Near).Y - before.Y:0.0} DIP down the lake, not the 24 DIP stir");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AFormationSwitchAfterAStirBringsEveryLanternBackOntoItsGhost()
    {
        var (page, window) = Show();
        var at = page.Drawn(Near);
        page.Stir(at - new Vector(30, 0), at);
        TestFrames.Tick(40);

        page.Choose(LanternFormation.Ring);
        TestFrames.Tick(SwitchFrames);

        var off = Enumerable.Range(0, page.Count).Where(i => OffGhost(page, i) >= 0.5).ToList();
        Assert.True(off.Count == 0, $"lanterns {string.Join(", ", off)} kept their stir through the switch");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AFormationSwitchDuringARippleEndsWithEveryLanternOnItsGhost()
    {
        var (page, window) = Show();
        page.Ripple(page.Drawn(Near) + new Vector(0, 20));
        TestFrames.Tick(10);

        page.Choose(LanternFormation.River);
        TestFrames.Tick(SwitchFrames);

        var off = Enumerable.Range(0, page.Count).Where(i => OffGhost(page, i) >= 0.5).ToList();
        Assert.True(off.Count == 0, $"lanterns {string.Join(", ", off)} are off their ghosts once the ripple and the switch have finished");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void WithShowOwnMotionOnTheGhostsShowAndAHairlineJoinsOnlyALanternApartFromItsGhost()
    {
        var (page, window) = Show();
        var at = page.Drawn(Near);
        page.Stir(at - new Vector(30, 0), at);
        TestFrames.Tick(40);

        Assert.False(page.GetControl<Canvas>("Ghosts").IsEffectivelyVisible);
        page.ShowOwnMotion = true;
        TestFrames.Tick();

        Assert.True(page.GetControl<Canvas>("Ghosts").IsEffectivelyVisible);
        var lines = Hairlines(page);
        Assert.True(lines[Near].IsEffectivelyVisible, "the stirred lantern has no hairline to its ghost");
        for (var i = 0; i < page.Count; i++)
        {
            var apart = OffGhost(page, i);
            if (apart > 1.2)
                Assert.True(lines[i].IsEffectivelyVisible, $"lantern {i}, {apart:0.0} DIP off its ghost, has no hairline");
            if (apart < 0.8)
                Assert.False(lines[i].IsEffectivelyVisible, $"lantern {i}, on its ghost, has a hairline");
        }
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ResetLeavesEveryLanternOnItsGhostInScatterWithNoOffsetsInFlight()
    {
        var (page, window) = Show();
        page.Choose(LanternFormation.Heart);
        TestFrames.Tick(30);
        var at = page.Drawn(Near);
        page.Stir(at - new Vector(30, 0), at);
        page.Ripple(at);
        page.Gust();
        TestFrames.Tick(5);

        page.Reset();
        var worst = 0.0;
        for (var f = 0; f < 60; f++)
        {
            TestFrames.Tick();
            for (var i = 0; i < page.Count; i++)
                worst = Math.Max(worst, OffGhost(page, i));
        }

        Assert.Equal(LanternFormation.Scatter, page.Formation);
        Assert.Equal(0, page.GetControl<TabStrip>("Picker").SelectedIndex);
        Assert.True(worst < 0.5, $"a lantern left its ghost by {worst:0.00} DIP after Reset");
        Assert.All(Enumerable.Range(0, page.Count), i => Assert.True(Math.Abs(page.Drawn(i).X - page.Home(i).X) <= MaxDrift
            && Math.Abs(page.Drawn(i).Y - page.Home(i).Y) <= MaxBob, $"lantern {i} at {page.Drawn(i)} is off its Scatter home {page.Home(i)}"));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ResetAndAReducedMotionFlipEndTheGustsBandsOnTheWater()
    {
        AssertBandEndedBy(page =>
        {
            page.Reset();
            return null;
        });
        AssertBandEndedBy(_ => ReducedMotion.On());
    }

    [AvaloniaFact]
    public void AReducedMotionFlipMidRippleLeavesTheWaterStill()
    {
        var (page, window) = Show();
        var water = page.GetControl<ShaderCanvas>("Water");
        page.Ripple(page.Drawn(Near) + new Vector(0, 20));
        TestFrames.Tick(5);

        using var reduced = ReducedMotion.On();
        TestFrames.Tick(10);
        var before = SceneHarness.Pixels(water, window);
        SceneHarness.AdvanceCompositorOnly(15);

        Assert.True(SceneHarness.Pixels(water, window).SequenceEqual(before), "the ripple's slot kept aging after the flip");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void UnderReducedMotionATapBrightensTheLanternsInReachWithoutMovingThem()
    {
        using var reduced = ReducedMotion.On();
        var (page, window) = Show();
        var at = page.Drawn(Near) + new Vector(0, 20);
        var reached = Enumerable.Range(0, page.Count).Where(i => Point.Distance(page.Drawn(i), at) < RippleReach - 40).ToArray();
        var before = Enumerable.Range(0, page.Count).Select(i => (drawn: page.Drawn(i), glow: page.Brightness(i))).ToArray();

        page.Ripple(at);
        var brightest = before.Select(b => b.glow).ToArray();
        var moved = 0.0;
        var lift = 0.0;
        for (var f = 0; f < 60; f++)
        {
            TestFrames.Tick();
            lift = Math.Max(lift, Lift(page, Near));
            for (var i = 0; i < page.Count; i++)
            {
                brightest[i] = Math.Max(brightest[i], page.Brightness(i));
                moved = Math.Max(moved, Point.Distance(page.Drawn(i), before[i].drawn));
            }
        }

        Assert.True(moved < 0.01, $"a lantern moved {moved:0.00} DIP under reduced motion");
        Assert.True(reached.Length > 4, $"only {reached.Length} lanterns lie within reach");
        Assert.All(reached, i => Assert.True(brightest[i] > before[i].glow + 0.03, $"lantern {i} never brightened"));
        Assert.True(lift > 20, $"the body's stops brightened by only {lift:0}");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void UnderReducedMotionAStirPlacesItsAmountAtOnce()
    {
        using var reduced = ReducedMotion.On();
        var (page, window) = Show();
        var at = page.Drawn(Near);

        page.Stir(at - new Vector(30, 0), at);

        var apart = page.Drawn(Near) - page.GhostDrawn(Near);
        Assert.True(Math.Abs(apart.X - 30) < 0.5 && Math.Abs(apart.Y) < 0.5, $"the stirred lantern lies {apart} from its ghost, not the 30 DIP nudge");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void UnderReducedMotionAFormationSwitchLandsWithinOneFrame()
    {
        using var reduced = ReducedMotion.On();
        var (page, window) = Show();

        page.Choose(LanternFormation.Heart);
        TestFrames.Tick();

        Assert.All(Enumerable.Range(0, page.Count), i => Assert.True(Point.Distance(page.Drawn(i), page.Home(i)) < 0.5,
            $"lantern {i} at {page.Drawn(i)} has not landed on its Heart home {page.Home(i)}"));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void FlippingReducedMotionWithThePageOpenStopsTheLoopsAndStartsThemAgain()
    {
        var (page, window) = Show();

        using (ReducedMotion.On())
        {
            TestFrames.Tick();
            var held = Enumerable.Range(0, page.Count).Select(page.Drawn).ToArray();
            TestFrames.Tick(30);
            Assert.All(Enumerable.Range(0, page.Count), i => Assert.True(Point.Distance(page.Drawn(i), held[i]) < 0.01, $"lantern {i} kept moving under reduced motion"));
        }
        TestFrames.Tick();
        var before = Enumerable.Range(0, page.Count).Select(page.Drawn).ToArray();
        TestFrames.Tick(60);

        var still = Enumerable.Range(0, page.Count).Where(i => Point.Distance(page.Drawn(i), before[i]) < 0.5).ToList();
        Assert.True(still.Count == 0, $"lanterns {string.Join(", ", still)} held still once full motion came back");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheWaterIsLakeSkslWithItsUniformsAndThePalette()
    {
        var (page, window) = Show();
        var effect = page.GetControl<ShaderCanvas>("Water").ShaderEffect!;

        Assert.Same(LanternLakePage.WaterProgram, effect.Program);
        Assert.True(ShaderSupport.CanDraw(effect.Program));
        Assert.All(WaterPalette, entry => Assert.Equal(entry.Color, Presto.Get(effect, entry.Name)));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheReflectionsAreBrokenByLakeBandsSkslMultipliedOverThem()
    {
        var (page, window) = Show();
        var bands = page.GetControl<ShaderCanvas>("Bands");
        var program = bands.ShaderEffect!.Program;

        Assert.StartsWith("// Assets/Shaders/lake-bands.sksl:", program.Sksl);
        Assert.Equal(Blend.Multiply, bands.Blend);
        Assert.Null(bands.Background);
        var lake = page.GetControl<Panel>("Lake").Children;
        Assert.Equal(lake.IndexOf(page.GetControl<Canvas>("Pools")) + 1, lake.IndexOf(bands));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AReflectionStreakIsTallerThanItIsWideAndHangsFromItsLanternsWaterline()
    {
        using var reduced = ReducedMotion.On();
        var (page, window) = Show();
        var lake = page.GetControl<Panel>("Lake");
        Rect Drawn(Control control) => new Rect(control.Bounds.Size).TransformToAABB(control.TransformToVisual(lake)!.Value);
        var lanterns = page.GetControl<Canvas>("Lanterns").Children;
        var streaks = page.GetControl<Canvas>("Pools").Children.Select(Drawn).ToArray();

        for (var i = 0; i < page.Count; i++)
        {
            var (lantern, streak) = (Drawn(lanterns[i]), streaks[i]);
            Assert.True(streak.Height > 3 * streak.Width, $"reflection {i} is {streak.Width:0} by {streak.Height:0} DIP");
            Assert.True(Math.Abs(streak.Top - lantern.Bottom) < 0.5 && Math.Abs(streak.Center.X - lantern.Center.X) < 0.5,
                $"reflection {i} at {streak} does not hang from lantern {i} at {lantern}");
        }
        var byDepth = Enumerable.Range(0, page.Count).OrderBy(i => page.Home(i).Y).ToArray();
        Assert.True(streaks[byDepth[0]].Height < streaks[byDepth[^1]].Height * .7, "the far shore's reflection is not much shorter than the nearest");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AFormationSwitchGlidesTheWashToTheNewFormationsCentroidAndSpread()
    {
        var (page, window) = Show();
        var placed = page.WashGlide;

        page.Choose(LanternFormation.Heart);

        var homes = Enumerable.Range(0, page.Count).Select(page.Home).ToArray();
        var centroid = new Point(homes.Average(home => home.X), homes.Average(home => home.Y));
        var spread = Math.Sqrt(homes.Average(home => Vector.Dot(home - centroid, home - centroid)));
        Assert.NotNull(placed);
        Assert.NotSame(placed, page.WashGlide);
        Assert.True(Point.Distance(page.WashTarget.At, centroid) < 0.01, $"the wash heads for {page.WashTarget.At}, not the Heart's centroid {centroid}");
        Assert.Equal(spread, page.WashTarget.Spread, 0.01);
        var glide = page.WashGlide!.Then();
        TestFrames.Tick(SwitchFrames);
        Assert.True(glide.IsCompletedSuccessfully, "the wash glide never finished on the render thread");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void UnderReducedMotionTheWaterStandsStill()
    {
        using var reduced = ReducedMotion.On();
        var (page, window) = Show();
        var water = page.GetControl<ShaderCanvas>("Water");
        var before = SceneHarness.Pixels(water, window);

        SceneHarness.AdvanceCompositorOnly(30);

        Assert.True(SceneHarness.Pixels(water, window).SequenceEqual(before), "the water moved under reduced motion");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ATapSendsARingAcrossTheWaterInTheNextRippleSlotAndTheFifthTapReusesTheFirst()
    {
        var (page, window) = Show();
        var taps = Enumerable.Repeat(page.Drawn(Near) + new Vector(0, 20), 5);

        var ripples = taps.Select(tap =>
        {
            page.Ripple(tap);
            return page.LastRipple!.Value;
        }).ToArray();
        var replaced = ripples[0].Wave.ThenOrCancel();
        var last = ripples[^1].Wave.Then();
        TestFrames.Tick(60);

        Assert.Equal([0, 1, 2, 3, 0], ripples.Select(ripple => ripple.Slot));
        Assert.True(replaced.IsCanceled, "the fifth tap did not take over the first tap's slot");
        Assert.True(last.IsCompletedSuccessfully, "the fifth tap's ring never finished on the render thread");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AGustSweepsABandAcrossTheWaterAndAGustOnItsHeelsTakesTheOtherSlot()
    {
        var (page, window) = Show();

        page.Gust();
        var first = page.LastGust!.Value;
        page.Gust();
        var second = page.LastGust!.Value;
        var bands = Task.WhenAll(first.Band.Then(), second.Band.Then());
        TestFrames.Tick(140); // 1960 ms of band, and a little more

        Assert.Equal((0, 1), (first.Slot, second.Slot));
        Assert.True(bands.IsCompletedSuccessfully, "the gusts' bands never finished on the render thread");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void UnderReducedMotionATapGlowsOnTheWaterWhereItLandsAndSendsNoRingOut()
    {
        using var reduced = ReducedMotion.On();
        var (page, window) = Show();
        var lake = page.GetControl<Panel>("Lake");
        var at = page.Drawn(Near) + new Vector(0, 20);
        Rect Box(double x, double y, double width, double height) =>
            new(lake.TranslatePoint(at + new Vector(x, y), window)!.Value, lake.TranslatePoint(at + new Vector(x + width, y + height), window)!.Value);
        // 18 frames at 0.6 px/ms would carry a ring 170 DIP out, through the ring box.
        var (tap, ring) = (Box(-20, -8, 40, 16), Box(140, -10, 60, 20));

        page.Ripple(at);
        TestFrames.Tick(); // delivers the ripple to the render thread; the lanterns' brightening then holds still
        SceneHarness.AdvanceCompositorOnly(2);
        var early = SceneHarness.Capture(window);
        SceneHarness.AdvanceCompositorOnly(15);
        var later = SceneHarness.Capture(window);

        Assert.False(SceneHarness.Crop(later, tap).SequenceEqual(SceneHarness.Crop(early, tap)), $"the glow at the tap did not fade");
        Assert.True(SceneHarness.Crop(later, ring).SequenceEqual(SceneHarness.Crop(early, ring)), "a ring travelled out under reduced motion");
        SceneHarness.Close(window);
    }

    private static void AssertBandEndedBy(Func<LanternLakePage, IDisposable?> idle)
    {
        var (page, window) = Show();
        // Left open by a failure, the page would follow the reduced-motion flips of later tests.
        try
        {
            page.Gust();
            var band = page.LastGust!.Value.Band.ThenOrCancel();
            TestFrames.Tick(5);

            using var undo = idle(page);

            // The cancellation comes back from the render thread by way of the thread pool, which test frames do not wait for.
            Assert.True(SceneHarness.WaitFor(() => band.IsCanceled), "the gust's band kept running on the water");
        }
        finally
        {
            SceneHarness.Close(window);
        }
    }

    private static (double Offset, Color Color)[] BodyStops(LanternLakePage page, int i)
    {
        var body = Assert.IsType<LinearGradientBrush>(page.Body(i));
        Assert.Equal((new RelativePoint(.5, 0, RelativeUnit.Relative), new RelativePoint(.5, 1, RelativeUnit.Relative)), (body.StartPoint, body.EndPoint));
        var stops = body.GradientStops.Select(stop => (stop.Offset, stop.Color)).ToArray();
        Assert.Equal(Gradient.Select(stop => stop.Offset), stops.Select(stop => stop.Offset));
        return stops;
    }

    // How far every stop's green and blue rise above the gradient's; red is already 255.
    private static double Lift(LanternLakePage page, int i) => BodyStops(page, i).Zip(Gradient,
        (now, was) => Math.Min(now.Color.G - was.Color.G, now.Color.B - was.Color.B)).Min();

    private static Control[] Hairlines(LanternLakePage page) => [.. page.GetControl<Canvas>("Hairlines").Children];

    private static (LanternLakePage Page, Window Window) Show()
    {
        var page = new LanternLakePage();
        var window = SceneHarness.Show(page, Width, Height);
        TestFrames.Tick(10);
        return (page, window);
    }

    private static double OffGhost(LanternLakePage page, int i) => Point.Distance(page.Drawn(i), page.GhostDrawn(i));
}
