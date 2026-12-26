using System.Collections;
using System.Globalization;
using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Tests;
using PrestoGallery.Showcase.Pages;
using Vector = Avalonia.Vector;

namespace PrestoGallery.Tests;

public sealed class LiveOrdersPageTests
{
    private const int OpeningFrames = 160;
    private const int FlightFrames = (int)(GlobeScene.FlightTime / 16) + 4;
    private const int SpinUpFrames = 116;

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheCounterShowsEveryOrderAtAnyRate(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Show();

        foreach (var (power, text, atLeast) in new[] { (0d, "1 / s", 0), (1.69897, "50 / s", 90), (3.30103, "2,000 / s", 3900) })
        {
            page.GetControl<Slider>("RateSlider").Value = power;
            var before = page.Stream.Count;
            TestFrames.Tick(125);
            Assert.Equal(text, page.GetControl<TextBlock>("RateText").Text);
            Assert.InRange(page.Stream.Count - before, atLeast, (atLeast * 1.2) + 10);
            Assert.Equal(page.Stream.Count, Count(page));
        }
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheFeedTakesTwoRowsASecondAndTheChartFollowsTheRate()
    {
        var (page, window) = Show();
        var feed = page.GetControl<ListBox>("Feed");
        page.GetControl<Slider>("RateSlider").Value = 3.30103;

        TestFrames.Tick(63);
        Assert.InRange(feed.ItemCount, 1, 3);
        TestFrames.Tick(300);
        Assert.Equal(LiveOrdersPage.FeedRows, feed.ItemCount);
        Assert.InRange(double.Parse(page.GetControl<TextBlock>("PeakText").Text!.Split(' ')[1], NumberStyles.Number, CultureInfo.InvariantCulture), 1990, 2010);

        // Under the pointer the rows hold still.
        var first = FirstRow(feed);
        window.MouseMove(SceneHarness.Center(feed, window));
        TestFrames.Tick(100);
        Assert.Equal(first, FirstRow(feed));
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChoosingAnOrderAndThenACityFacesEachWithItsCardAtTheSpot(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Show();
        TestFrames.Tick(OpeningFrames);
        var feed = page.GetControl<ListBox>("Feed");
        var order = FirstRow(feed);

        SceneHarness.Click(window, feed.ContainerFromIndex(0)!);
        TestFrames.Tick(reduced ? 3 : FlightFrames);

        AssertOpen(page, order.To);
        Assert.StartsWith("Order #", page.GetControl<TextBlock>("CardTitle").Text);
        Assert.Contains($"{order.From.Name} to {order.To.Name}", page.GetControl<TextBlock>("CardDetails").Text);

        Choose(page, "Auckland");
        if (!reduced)
            Assert.False(Card(page).IsVisible);
        TestFrames.Tick(reduced ? 3 : FlightFrames);

        AssertOpen(page, Named("Auckland"));
        Assert.Equal("Auckland", page.GetControl<TextBlock>("CardTitle").Text);
        Assert.Null(feed.SelectedItem);
        TestFrames.Tick(60);
        AssertOpen(page, Named("Auckland"));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AFlightStartsWhereAnotherOneIs()
    {
        var (page, window) = Show();
        TestFrames.Tick(OpeningFrames);
        Choose(page, "Tokyo");
        TestFrames.Tick(FlightFrames / 2);
        var before = page.Scene!.State.Orientation;

        Choose(page, "Lima");
        TestFrames.Tick();

        // The first flight has one more frame, at its fastest, before the second one takes over.
        Assert.InRange(Between(before, page.Scene.State.Orientation), 0, 7);
        TestFrames.Tick(FlightFrames);
        AssertOpen(page, Named("Lima"));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ADragDuringAFlightTakesOverWhereTheGlobeStandsAndTheCardFollowsUntilItsSpotIsBehind()
    {
        var (page, window) = Show();
        var scene = page.Scene!;
        var grab = SceneHarness.Center(Stage(page), window);
        TestFrames.Tick(OpeningFrames);
        Choose(page, "London");
        TestFrames.Tick(FlightFrames * 2 / 3);
        var flown = scene.State.Orientation;

        window.MouseDown(grab, MouseButton.Left);
        TestFrames.Tick();

        Assert.True(scene.Held);
        Assert.InRange(Between(flown, scene.State.Orientation), 0, 3);
        var held = scene.State.Orientation;
        TestFrames.Tick(30);
        Assert.Equal(held, scene.State.Orientation);
        Assert.True(Card(page).IsVisible);

        window.MouseMove(grab + new Vector(20, 10));
        TestFrames.Tick(2);
        AssertPinned(page, Named("London"));

        for (var i = 1; i <= 12; i++)
        {
            window.MouseMove(grab + new Vector(20 + (i * 40), 10));
            TestFrames.Tick();
        }
        TestFrames.Tick(2);
        Assert.False(Card(page).IsVisible);
        Assert.Null(page.GetControl<ComboBox>("CityBox").SelectedItem);
        Assert.Equal(0, scene.State.Spin);
        window.MouseUp(grab + new Vector(500, 10), MouseButton.Left);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void EscapeAndTheCloseButtonCloseTheCardAndTheGlobeGoesBackToItsTurn(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var (page, window) = Show();
        var scene = page.Scene!;
        TestFrames.Tick(OpeningFrames);

        foreach (var escape in new[] { true, false })
        {
            Choose(page, "Paris");
            TestFrames.Tick(FlightFrames);
            Assert.Equal(GlobeScene.PlaceZoom, scene.State.Zoom, 6);
            Assert.True(Card(page).IsVisible);

            if (escape)
            {
                page.GetControl<ComboBox>("CityBox").Focus();
                window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            }
            else
            {
                SceneHarness.Click(window, page.GetControl<Button>("CardClose"));
            }
            Assert.False(Card(page).IsVisible);
            TestFrames.Tick(SpinUpFrames);

            Assert.Equal(1, scene.State.Zoom);
            Assert.Equal(reduced ? 0 : GlobeScene.IdleSpin, scene.State.Spin);
        }
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AThrowCoastsToRestAndAfterAWhileTheTurnComesBack()
    {
        var (page, window) = Show();
        var scene = page.Scene!;
        TestFrames.Tick(OpeningFrames);

        Throw(page, window);
        var thrown = scene.State.Orientation;
        TestFrames.Tick(10);
        Assert.True(Between(thrown, scene.State.Orientation) > 10, "the throw did not coast");

        TestFrames.Tick(290);
        var rest = scene.State.Orientation;
        TestFrames.Tick(20);
        Assert.Equal((rest, 0d), (scene.State.Orientation, scene.State.Spin));

        TestFrames.Tick((int)(GlobeScene.RestBeforeSpin / 16) + SpinUpFrames);
        Assert.Equal(GlobeScene.IdleSpin, scene.State.Spin);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void APointerThatRestedThrowsNothing()
    {
        var (page, window) = Show();
        TestFrames.Tick(OpeningFrames);
        var before = page.Scene!.State.Orientation;

        SceneHarness.Drag(window, SceneHarness.Center(Stage(page), window), new Vector(80, 0));

        var dropped = page.Scene.State.Orientation;
        Assert.True(Between(before, dropped) > 10, "the drag did not turn the globe");
        TestFrames.Tick(20);
        Assert.Equal(dropped, page.Scene.State.Orientation);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ATouchDragTurnsTheGlobeAndDoesNotScrollThePage()
    {
        var page = new LiveOrdersPage();
        var window = SceneHarness.Show(page, 360, 740);
        TestFrames.Tick(OpeningFrames);
        var scroller = (ScrollViewer)window.Content!;
        Assert.True(scroller.Extent.Height > scroller.Viewport.Height);
        var before = page.Scene!.State.Orientation;

        SceneHarness.Drag(window, SceneHarness.Center(Stage(page), window), new Vector(0, -90), touch: true);

        Assert.True(Between(before, page.Scene.State.Orientation) > 20, "the drag did not turn the globe");
        Assert.Equal(0, scroller.Offset.Y);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AFlashSaleAddsItsOrdersAndShipmentsPulseUntilSwitchedOff()
    {
        var (page, window) = Show();
        TestFrames.Tick(OpeningFrames + 20);
        Assert.InRange(page.Scene!.ArcCount, 20, 60);
        var before = Count(page);

        SceneHarness.Click(window, page.GetControl<Button>("SaleButton"));
        TestFrames.Tick(270);
        Assert.InRange(Count(page) - before, OrderStream.FlashSaleOrders + 200, OrderStream.FlashSaleOrders + 240);

        Assert.Equal(0, page.Scene.PulseCount);
        var toggle = page.GetControl<ToggleButton>("ShipmentsToggle");
        SceneHarness.Click(window, toggle);
        TestFrames.Tick(60);
        Assert.True(page.Scene.PulseCount > 0, "no parcel left");
        SceneHarness.Click(window, toggle);
        TestFrames.Tick(100);
        Assert.Equal(0, page.Scene.PulseCount);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ReducedTheGlobeStandsStillTurnsOnlyUnderADragAndTheFeedStillFills()
    {
        using var motion = ReducedMotion.On();
        var (page, window) = Show();
        var scene = page.Scene!;
        var start = scene.State.Orientation;
        TestFrames.Tick(100);
        Assert.Equal(start, scene.State.Orientation);
        Assert.InRange(page.GetControl<ListBox>("Feed").ItemCount, 2, 4);
        Assert.InRange(Count(page), 70, 90);

        Throw(page, window);
        var dropped = scene.State.Orientation;
        Assert.True(Between(start, dropped) > 10, "the drag did not turn the globe");
        TestFrames.Tick((int)(GlobeScene.RestBeforeSpin / 16) + SpinUpFrames);
        Assert.Equal(dropped, scene.State.Orientation);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void DetachingMidFlightLeavesNothingRunningAndComingBackStartsAfresh()
    {
        var (page, window) = Show();
        var scene = page.Scene!;
        TestFrames.Tick(OpeningFrames);
        Choose(page, "Tokyo");
        TestFrames.Tick(20);
        var (host, count) = (window.Content, page.Stream.Count);

        window.Content = null;
        TestFrames.Tick(2);
        var stopped = scene.State.Orientation;
        TestFrames.Tick(60);

        Assert.Equal((stopped, count), (scene.State.Orientation, page.Stream.Count));
        Assert.False(Presto.Engine.IsRunning);
        Assert.False(scene.Engine.IsRunning);

        window.Content = host;
        TestFrames.Tick(3);
        Assert.NotSame(scene, page.Scene);
        Assert.False(Card(page).IsVisible);
        Assert.Null(page.GetControl<ComboBox>("CityBox").SelectedItem);
        Assert.InRange(Count(page), 0, 5);
        TestFrames.Tick(OpeningFrames);
        Assert.Equal((GlobeScene.IdleSpin, 1d), (page.Scene!.State.Spin, page.Scene.State.Zoom));
        SceneHarness.Close(window);
    }

    private static (LiveOrdersPage Page, Window Window) Show()
    {
        var page = new LiveOrdersPage();
        return (page, SceneHarness.Show(page, 1100, 900));
    }

    private static CompositorCanvas Stage(LiveOrdersPage page) => page.GetControl<CompositorCanvas>("Stage");

    private static Border Card(LiveOrdersPage page) => page.GetControl<Border>("Card");

    private static double Count(LiveOrdersPage page) => SceneHarness.Number(page.GetControl<TextBlock>("Counter"));

    private static Order FirstRow(ListBox feed) => ((IEnumerable)feed.ItemsSource!).Cast<Order>().First();

    private static City Named(string name) => City.All.Single(city => city.Name == name);

    private static void Choose(LiveOrdersPage page, string city) => page.GetControl<ComboBox>("CityBox").SelectedItem = Named(city);

    // Lets go on the frame of the last move, so the release carries its speed.
    private static void Throw(LiveOrdersPage page, Window window)
    {
        var grab = SceneHarness.Center(Stage(page), window);
        window.MouseDown(grab, MouseButton.Left);
        TestFrames.Tick();
        for (var i = 1; i <= 8; i++)
        {
            window.MouseMove(grab + new Vector(i * 12, 0));
            TestFrames.Tick();
        }
        window.MouseUp(grab + new Vector(96, 0), MouseButton.Left);
        TestFrames.Tick();
    }

    private static void AssertOpen(LiveOrdersPage page, City place)
    {
        Assert.InRange(Between(GlobeTurn.Facing(place.Latitude, place.Longitude), page.Scene!.State.Orientation), 0, .1);
        AssertPinned(page, place);
    }

    private static void AssertPinned(LiveOrdersPage page, City place)
    {
        var (card, stage) = (Card(page), Stage(page).Bounds.Size);
        var geometry = new GlobeGeometry();
        geometry.Update(page.Scene!.State.Orientation, new Point(stage.Width / 2, stage.Height / 2),
            Math.Min(stage.Width, stage.Height) * GlobeScene.DiscShare, page.Scene.State.Zoom);
        var spot = geometry.Project(place.Point, out _);
        Assert.True(card.IsVisible, "no card");
        Assert.Equal(spot.X, card.Bounds.Center.X, 1.5);
        Assert.Equal(spot.Y - 16, card.Bounds.Bottom, 1.5);
    }

    // In degrees.
    private static double Between(Quaternion from, Quaternion to)
    {
        var turn = to * Quaternion.Inverse(from);
        return 2 * Math.Atan2(new Vector3(turn.X, turn.Y, turn.Z).Length(), Math.Abs(turn.W)) * 180 / Math.PI;
    }
}
