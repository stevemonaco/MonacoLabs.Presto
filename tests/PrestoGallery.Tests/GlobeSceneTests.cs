using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Tests;
using PrestoGallery.Showcase.Pages;
using Vector = Avalonia.Vector;

namespace PrestoGallery.Tests;

public sealed class GlobeSceneTests
{
    private const double Side = 400;
    private const int OpeningFrames = 160;
    private const double Frame = 16;

    private static readonly City Lagos = Named("Lagos");
    private static readonly City Casablanca = Named("Casablanca");
    private static readonly City Sydney = Named("Sydney");
    private static readonly City Auckland = Named("Auckland");

    [AvaloniaFact]
    public void ThePostedBatchDrawsItsArcAndThenItsLandingRing()
    {
        var (scene, canvas, window) = ShowOpenAndStill();
        var before = SceneHarness.Capture(canvas);

        canvas.Post(new[] { OrderTo(Casablanca, Lagos) });
        TestFrames.Tick(1 + (int)(OrderStream.OrderFlight / 2 / Frame));
        var flying = SceneHarness.Capture(canvas);

        Assert.Equal(1, scene.ArcCount);
        var arc = new GlobeArc(Casablanca.Point, Lagos.Point, GlobeScene.OrderHeight);
        Assert.True(Changed(before, flying, Around(arc.At(.45), 4)) > 8, "no arc on the way");
        Assert.Equal(0, Changed(before, flying, Around(Lagos.Point, 4)));

        TestFrames.Tick((int)((OrderStream.OrderFlight / 2 / Frame) + 25));
        var landed = SceneHarness.Capture(canvas);

        Assert.True(Changed(before, landed, Around(Lagos.Point, 14)) > 30, "no ring where it landed");
        TestFrames.Tick(80);
        Assert.Equal(0, scene.ArcCount);
        Assert.Equal(0, Changed(before, SceneHarness.Capture(canvas), new Rect(0, 0, Side, Side)));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheGlobeHidesAnArcAndItsRingBehindIt()
    {
        var (scene, canvas, window) = ShowOpenAndStill();
        var before = SceneHarness.Capture(canvas);

        canvas.Post(new[] { OrderTo(Sydney, Auckland) });
        for (var i = 0; i < 9; i++)
        {
            TestFrames.Tick(18);
            Assert.Equal(1, scene.ArcCount);
            Assert.Equal(0, Changed(before, SceneHarness.Capture(canvas), new Rect(0, 0, Side, Side)));
        }
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AnArcCrossingTheLimbShowsOnlyOutsideTheDisc()
    {
        var (_, canvas, window) = ShowOpenAndStill();
        var before = SceneHarness.Capture(canvas);

        // This path runs behind the pole all the way.
        canvas.Post(new[] { OrderTo(Named("Los Angeles"), Named("Bangkok")) });
        var outside = 0;
        for (var i = 0; i < 6; i++)
        {
            TestFrames.Tick(18);
            var now = SceneHarness.Capture(canvas);
            outside += Changed(before, now, new Rect(0, 0, Side, Side));
            Assert.Equal(0, Changed(before, now, new Rect(0, 0, Side, Side), at => Distance(at) < (GlobeScene.DiscShare * Side) - 3));
        }

        Assert.True(outside > 30, "the arc never rose past the limb");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ThePoolsStayWithinTheirCapacityAndEveryOrderPastItIsAGlint()
    {
        var (scene, canvas, window) = ShowOpenAndStill();
        var stream = new OrderStream(3) { Rate = 2000, Budget = 10_000, ShowsShipments = true };
        var (arcs, glints) = (0, 0);
        for (var i = 0; i < 300; i++)
        {
            canvas.Post(stream.Step(Frame).ToArray());
            TestFrames.Tick();
            (arcs, glints) = (Math.Max(arcs, scene.ArcCount), Math.Max(glints, scene.GlintCount));
        }

        Assert.Equal(GlobeScene.MaxTrips, arcs);
        Assert.InRange(glints, 1000, GlobeScene.MaxGlints);

        canvas.Post(Enumerable.Range(1, GlobeScene.MaxGlints + 500).Select(i => OrderTo(Lagos, Casablanca) with { Sequence = i, HasArc = false }).ToArray());
        TestFrames.Tick();

        Assert.Equal(GlobeScene.MaxGlints, scene.GlintCount);
        SceneHarness.Close(window);
    }

    /// <remarks>
    /// Priced as <c>BridgeAllocationTests.AssertDrawsWithin</c>: a frame that draws dots and lines minus one that draws only the halo and
    /// the disc, in alternating blocks with the median kept. A block counts its median frame, not its mean: now and then a single frame
    /// allocates 5 to 50 KB, which would add over 100 bytes to the mean.
    /// </remarks>
    [AvaloniaFact]
    public void AWarmFrameStaysWithinTheSceneAllocationBudget()
    {
        const int blocks = 7;
        var frames = new long[40];
        var (scene, canvas, window) = ShowOpenAndStill();
        SceneHarness.Capture(canvas);
        scene.State.Spin = GlobeScene.IdleSpin;
        var orders = Enumerable.Range(0, 100).Select(i => OrderTo(City.All[i % 41], City.All[(i + 7) % 41])).ToArray();

        long BytesPerFrame(bool drawn)
        {
            scene.State.Wave = drawn ? 1 : 0;
            if (drawn)
                canvas.Post(orders);
            else
                CompositorClock.Advance(5000);
            TestFrames.Tick(15);
            Assert.Equal(drawn ? orders.Length : 0, scene.ArcCount);
            for (var i = 0; i < frames.Length; i++)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                TestFrames.Tick();
                frames[i] = GC.GetAllocatedBytesForCurrentThread() - before;
            }
            Array.Sort(frames);
            return frames[frames.Length / 2];
        }

        BytesPerFrame(true);
        BytesPerFrame(false);
        var differences = Enumerable.Range(0, blocks).Select(_ => BytesPerFrame(true) - BytesPerFrame(false)).Order().ToArray();
        var bytes = differences[blocks / 2];

        // measured 320: 120 for the dots and 200 for the lines; the scene's own frame allocates nothing.
        Assert.True(bytes <= 64 + 128 + 208, $"{bytes} bytes per frame, median of {string.Join(", ", differences)}");
        SceneHarness.Close(window);
    }

    [Fact]
    public void QualityWantsTwoSecondsOfLongFrames()
    {
        var quality = new GlobeQuality();

        Assert.False(Feed(quality, 5.6, 10_000));
        Assert.False(Feed(quality, 16.7, 10_000));
        Assert.False(quality.RanLong(200));
        Assert.False(Feed(quality, 16.7, 10_000));
        Assert.False(Feed(quality, 33, 1900));
        Assert.False(quality.RanLong(60_000));
        Assert.False(Feed(quality, 33, 1900));
        Assert.True(Feed(quality, 33, 200));
        Assert.False(Feed(quality, 33, 1800));
        Assert.True(Feed(quality, 33, 200));
    }

    [AvaloniaFact]
    public void LongFramesHalveTheDotsThenTheArcsAndNothingComesBack()
    {
        var (dotsHalved, halved) = (0, 0);
        var (scene, _, window) = ShowOpenAndStill(new GlobeScene(reduced: false) { DotsHalved = () => dotsHalved++, ArcsHalved = () => halved++ });
        var full = scene.LandDots.Length;
        Assert.InRange(full, 5500, 6500);

        Run(1, 200);
        Run(150, 16);
        Assert.Equal(full, scene.LandDots.Length);

        Run(1, 60_000);
        Run(62, 33);
        Assert.InRange(scene.LandDots.Length, (full / 2) - 60, (full / 2) + 60);
        Assert.Equal((1, 0), (dotsHalved, halved));

        var half = scene.LandDots.Length;
        Run(62, 33);
        Assert.Equal(1, halved);
        Run(130, 33);
        Run(300, 16);
        Assert.Equal((half, 1, 1), (scene.LandDots.Length, dotsHalved, halved));
        SceneHarness.Close(window);

        static void Run(int frames, double ms)
        {
            for (var i = 0; i < frames; i++)
            {
                CompositorClock.Advance(ms - Frame);
                TestFrames.Tick();
            }
        }
    }

    [AvaloniaFact]
    public void TheOpeningSweepsFromTheNorthPoleAndEndsWithEveryDotAtFullStrength()
    {
        var (scene, canvas, window) = Show(new GlobeScene(reduced: false));
        TestFrames.Tick(50);

        Assert.Equal(1, scene.Arrived(1));
        Assert.Equal(0, scene.Arrived(-1));
        canvas.Post(new[] { OrderTo(Lagos, Casablanca) });
        TestFrames.Tick();
        Assert.Equal((0, 1), (scene.ArcCount, scene.GlintCount));

        TestFrames.Tick(OpeningFrames);

        Assert.True(scene.IsOpen);
        Assert.Equal(1, scene.State.Halo);
        Assert.All(scene.LandDots.ToArray(), dot => Assert.Equal(1, scene.Arrived(dot.Y)));
        canvas.Post(new[] { OrderTo(Lagos, Casablanca) });
        TestFrames.Tick();
        Assert.Equal(1, scene.ArcCount);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AShipmentPulsesItsFulfillmentCenter()
    {
        var (scene, canvas, window) = ShowOpenAndStill();

        canvas.Post(new[] { OrderTo(Named("Rotterdam"), Lagos) with { Kind = OrderKind.Shipment } });
        TestFrames.Tick(10);

        Assert.Equal((1, 1), (scene.ArcCount, scene.PulseCount));
        TestFrames.Tick(100);
        Assert.Equal((1, 0), (scene.ArcCount, scene.PulseCount));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheReducedGlobeIsThereAtOnceStandsStillAndShowsOnlyGlints()
    {
        var (scene, canvas, window) = Show(new GlobeScene(reduced: true));
        var orientation = scene.State.Orientation;
        var before = SceneHarness.Capture(canvas);

        Assert.All(scene.LandDots.ToArray(), dot => Assert.Equal(1, scene.Arrived(dot.Y)));
        Assert.Equal(1, scene.State.Halo);

        canvas.Post(new[] { OrderTo(Casablanca, Lagos), OrderTo(Named("Rotterdam"), Lagos) with { Kind = OrderKind.Shipment } });
        TestFrames.Tick(10);

        Assert.Equal((0, 2, 0), (scene.ArcCount, scene.GlintCount, scene.PulseCount));
        Assert.True(Changed(before, SceneHarness.Capture(canvas), new Rect(0, 0, Side, Side)) > 0, "the glints did not draw");
        TestFrames.Tick(60);
        Assert.Equal(orientation, scene.State.Orientation);
        Assert.Equal(0, Changed(before, SceneHarness.Capture(canvas), new Rect(0, 0, Side, Side)));
        SceneHarness.Close(window);
    }

    private static (GlobeScene Scene, CompositorCanvas Canvas, Window Window) Show(GlobeScene scene)
    {
        var canvas = new CompositorCanvas { Scene = scene, Width = Side, Height = Side };
        var window = SceneHarness.Show(canvas);
        TestFrames.Tick();
        return (scene, canvas, window);
    }

    // Facing latitude and longitude 0, so the test knows where a place is drawn.
    private static (GlobeScene Scene, CompositorCanvas Canvas, Window Window) ShowOpenAndStill(GlobeScene? scene = null)
    {
        var shown = Show(scene ?? new GlobeScene(reduced: false));
        TestFrames.Tick(OpeningFrames);
        shown.Scene.State.Spin = 0;
        shown.Scene.State.Orientation = Quaternion.Identity;
        TestFrames.Tick();
        return shown;
    }

    private static bool Feed(GlobeQuality quality, double frame, double length)
    {
        var ranLong = false;
        for (var time = 0d; time < length; time += frame)
            ranLong |= quality.RanLong(frame);
        return ranLong;
    }

    private static City Named(string name) => City.All.Single(city => city.Name == name);

    private static Order OrderTo(City from, City to) => new(1, from, to, 10, OrderKind.Order, HasArc: true, Offset: 0);

    private static Rect Around(Vector3 at, double reach)
    {
        const double radius = GlobeScene.DiscShare * Side;
        return new Rect((Side / 2) + (at.X * radius), (Side / 2) - (at.Y * radius), 0, 0).Inflate(reach);
    }

    private static double Distance(Point at) => ((Vector)(at - new Point(Side / 2, Side / 2))).Length;

    private static int Changed((byte[] Pixels, int Stride) before, (byte[] Pixels, int Stride) after, Rect box, Func<Point, bool>? where = null)
    {
        var count = 0;
        for (var y = (int)box.Y; y < (int)box.Bottom; y++)
        {
            for (var x = (int)box.X; x < (int)box.Right; x++)
            {
                var i = (y * before.Stride) + (x * 4);
                if (!before.Pixels.AsSpan(i, 4).SequenceEqual(after.Pixels.AsSpan(i, 4)) && where?.Invoke(new Point(x, y)) != false)
                    count++;
            }
        }
        return count;
    }
}
