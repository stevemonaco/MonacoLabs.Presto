using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class CanvasPageTests
{
    [AvaloniaTheory]
    [InlineData(900, 700)]
    [InlineData(312, 700)]
    [InlineData(1900, 1200)]
    public void ThePageOpensOnTheWholeBoardAsBlocksAndAClusterFlightLandsOnCards(double width, double height)
    {
        var (page, window) = Show(width, height);
        AssertShowsAll(page);
        Assert.Equal((25, 0, 0), Visible(page));
        Assert.False(Presto.Engine.IsRunning);

        var cluster = CanvasLayout.Clusters[12];
        Click(page, window, cluster.Bounds.Center);
        Land();

        Assert.True(View(page).Contains(cluster.Bounds), "the cluster is not in view");
        var (blocks, titles, details) = Visible(page);
        Assert.Equal(0, blocks);
        Assert.InRange(titles + details, 20, 150);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(900, 700)]
    [InlineData(312, 700)]
    public void AClickOnACardFliesToItAndShowsItsFullContentAloneInTheMiddle(double width, double height)
    {
        var (page, window) = Show(width, height);
        Click(page, window, CanvasLayout.Clusters[12].Bounds.Center);
        Land();
        var card = CanvasLayout.Cards.First(card => card.Cluster == CanvasLayout.Clusters[12]);

        Click(page, window, card.Bounds.Center);
        Assert.Same(card, Board(page).Current);
        Assert.True(Point.Distance(View(page).Center, card.Bounds.Center) > 50, "the view jumped");
        Land();

        AssertFrames(page, card);
        var (blocks, titles, details) = Visible(page);
        Assert.Equal((0, 0), (blocks, titles));
        Assert.InRange(details, 1, 25);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheArrowsFlyToTheNeighborsAcrossClustersAndEscapeShowsEverything()
    {
        var (page, window) = Show();
        Press(window, page, PhysicalKey.ArrowRight);
        Land();
        var middle = CanvasLayout.Cards.MinBy(card => Point.Distance(card.Bounds.Center, new Rect(CanvasLayout.Board).Center))!;
        Assert.Same(middle, Board(page).Current);
        AssertFrames(page, middle);

        var card = middle;
        foreach (var (key, across, down) in new[]
                 {
                     (PhysicalKey.ArrowRight, 1, 0), (PhysicalKey.ArrowDown, 0, 1), (PhysicalKey.ArrowRight, 1, 0),
                     (PhysicalKey.ArrowRight, 1, 0), (PhysicalKey.ArrowUp, 0, -1), (PhysicalKey.ArrowLeft, -1, 0),
                 })
        {
            Press(window, page, key);
            card = CanvasLayout.Neighbor(card, across, down)!;
            Land();
            Assert.Same(card, Board(page).Current);
            AssertFrames(page, card);
            Assert.Equal(card.Bounds, Ring(page));
        }

        Press(window, page, PhysicalKey.Escape);
        Land();
        AssertShowsAll(page);
        Assert.Equal((25, 0, 0), Visible(page));
        Assert.Equal(card.Cluster.Bounds, Ring(page));
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADragPansWithoutFlying(bool touch)
    {
        var (page, window) = Show();
        Click(page, window, CanvasLayout.Clusters[12].Bounds.Center);
        Land();
        var (scale, view) = (Scale(page), View(page));

        SceneHarness.Drag(window, ToWindow(page, window, view.Center), new Vector(-80, 40), touch);
        Land();

        Assert.Equal(scale, Scale(page), 6);
        Assert.Equal(view.X + (80 / scale), View(page).X, 0);
        Assert.Equal(view.Y - (40 / scale), View(page).Y, 0);
        Assert.Null(Board(page).Current);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheWheelTakesOverInMidFlight()
    {
        var (page, window) = Show();
        Press(window, page, PhysicalKey.ArrowRight);
        TestFrames.Tick(15);
        var scale = Scale(page);
        Assert.InRange(scale, .13, 1.9);

        window.MouseWheel(SceneHarness.Center(Stage(page), window), new Vector(0, 1));

        Assert.Equal(scale * 1.15, Scale(page), 3);
        Land();
        Assert.Equal(scale * 1.15, Scale(page), 3);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheLevelOfDetailFollowsTheZoomFadesAndReturns()
    {
        var (page, window) = Show();
        WheelTo(CanvasBoard.CardsFrom - .02);
        Land();
        Assert.Equal((0, 0), (Visible(page).Titles, Visible(page).Details));

        WheelTo(CanvasBoard.CardsFrom + .02);
        TestFrames.Tick(4);
        var fading = Visible(page);
        Assert.True(fading is { Blocks: > 0, Titles: > 0 }, "the levels did not fade");
        Land();
        Assert.True(Visible(page) is { Blocks: 0, Titles: > 0, Details: 0 });

        WheelTo(CanvasBoard.DetailsFrom - .02);
        Land();
        Assert.True(Visible(page) is { Blocks: 0, Titles: > 0, Details: 0 });

        WheelTo(CanvasBoard.DetailsFrom + .02);
        Land();
        Assert.True(Visible(page) is { Blocks: 0, Titles: 0, Details: > 0 });

        WheelTo(.1);
        Land();
        Assert.True(Visible(page) is { Blocks: > 0, Titles: 0, Details: 0 });
        SceneHarness.Close(window);

        void WheelTo(double scale)
        {
            window.MouseWheel(SceneHarness.Center(Stage(page), window), new Vector(0, Math.Log(scale / Scale(page), 1.15)));
            TestFrames.Tick();
        }
    }

    [AvaloniaFact]
    public void OnlyTheCardsInViewAreVisibleAllThroughAFlight()
    {
        var (page, window) = Show();
        Press(window, page, PhysicalKey.ArrowRight);

        for (var i = 0; i < 90; i++)
        {
            TestFrames.Tick();
            var view = View(page);
            foreach (var card in CardViews(page).Where(card => card.IsEffectivelyVisible))
                Assert.True(view.Inflate(1).Intersects(Box(card)), $"a card out of view is visible in frame {i}");
        }
        var final = View(page);
        Assert.Equal(CanvasLayout.Cards.Count(card => final.Intersects(card.Bounds)), CardViews(page).Count(card => card.IsEffectivelyVisible));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void UnderReducedMotionAFlightLandsAtOnceAndTheLevelsSwap()
    {
        using var reduced = ReducedMotion.On();
        var (page, window) = Show();
        AssertShowsAll(page);

        Press(window, page, PhysicalKey.ArrowRight);
        TestFrames.Tick(2);

        AssertFrames(page, Board(page).Current!);
        Assert.True(Visible(page) is { Blocks: 0, Titles: 0, Details: > 0 });
        Land();
        Assert.Equal(1, Board(page).Opacity);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void LeavingInMidFlightLeavesNothingRunningAndComingBackOpensOnTheWholeBoard()
    {
        var (page, window) = Show();
        Press(window, page, PhysicalKey.ArrowRight);
        TestFrames.Tick(15);
        var content = window.Content;

        window.Content = null;
        TestFrames.Tick(2);
        Assert.False(Presto.Engine.IsRunning);
        Assert.Empty(Presto.GetAnimations(Board(page)));

        window.Content = content;
        TestFrames.Tick(2);
        AssertShowsAll(page);
        Assert.Equal((25, 0, 0), Visible(page));
        Assert.Null(Board(page).Current);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(900, 700)]
    [InlineData(312, 700)]
    public void TheMinimapFramesWhatTheViewShowsThroughAPanAZoomAndAFlight(double width, double height)
    {
        var (page, window) = Show(width, height);
        AssertFollows();

        Press(window, page, PhysicalKey.ArrowRight);
        for (var i = 0; i < 30; i++)
        {
            TestFrames.Tick();
            AssertFollows();
        }
        Land();
        AssertFollows();

        window.MouseWheel(SceneHarness.Center(Stage(page), window), new Vector(0, -3));
        AssertFollows();
        SceneHarness.Drag(window, SceneHarness.Center(Stage(page), window), new Vector(-80, 40));
        AssertFollows();
        Land();
        AssertFollows();
        SceneHarness.Close(window);

        void AssertFollows() => Assert.Equal(View(page), Minimap(page).View);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DraggingTheMinimapsRectanglePansTheBoardAndLettingGoEndsIt(bool touch)
    {
        var (page, window) = Show();
        Click(page, window, CanvasLayout.Clusters[12].Bounds.Center);
        Land();
        var (scale, view) = (Scale(page), View(page));

        // Off the rectangle's middle, which must not jump to the pointer.
        var grab = OnMinimap(page, window, view.Center + new Point(view.Width / 5, 0));
        SceneHarness.Drag(window, grab, new Vector(20, -10), touch);
        window.MouseMove(grab);
        TestFrames.Tick();

        var perUnit = Minimap(page).Bounds.Width / CanvasLayout.Board.Width;
        Assert.Equal(scale, Scale(page), 6);
        Assert.InRange(Point.Distance(view.Center + (new Point(20, -10) / perUnit), View(page).Center), 0, 1);
        Assert.Null(Board(page).Current);
        Assert.False(Presto.Engine.IsRunning);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void PressingTheMinimapBringsTheViewThereInMidFlightAndStaysOnTheBoard()
    {
        var (page, window) = Show();
        Click(page, window, CanvasLayout.Clusters[12].Bounds.Center);
        Land();
        Press(window, page, PhysicalKey.ArrowRight);
        TestFrames.Tick(5);
        var scale = Scale(page);

        var at = CanvasLayout.Clusters[8].Bounds.Center;
        ClickMinimap(page, window, at);
        Assert.InRange(Point.Distance(at, View(page).Center), 0, 1);
        Assert.Equal(scale, Scale(page), 6);
        Land();
        Assert.InRange(Point.Distance(at, View(page).Center), 0, 1);

        ClickMinimap(page, window, new Point(100, 100));
        // The edge of the board, just inside the stage's border.
        Assert.InRange(View(page).X, -2, 0);
        Assert.InRange(View(page).Y, -2, 0);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTourHoldsAtItsFiveStopsInOrderAndEnds(bool isReduced)
    {
        using var reduced = isReduced ? ReducedMotion.On() : null;
        var (page, window) = Show();
        ClickTour(page, window);
        Assert.Equal("Stop the tour", TourButton(page).Content);

        List<Rect> stops = [];
        List<double> scales = [];
        var (last, still) = (View(page), 0);
        SceneHarness.Pump(() =>
        {
            still = View(page) == last ? still + 1 : 0;
            last = View(page);
            // The hold is 75 frames; reduced, a fade comes before it.
            if (still == 70)
            {
                stops.Add(last);
                scales.Add(Scale(page));
            }
            return !Presto.Engine.IsRunning;
        }, rounds: 2000);
        TestFrames.Tick(2);

        Assert.False(Presto.Engine.IsRunning);
        // It ends as it reaches the fifth.
        stops.Add(View(page));
        scales.Add(Scale(page));
        Assert.Equal(CanvasLayout.Tour.Count, stops.Count);
        foreach (var (stop, view, scale) in CanvasLayout.Tour.Zip(stops, scales))
        {
            Assert.True(view.Contains(stop), $"{stop} is not in view");
            Assert.True(scale == 2 || Math.Max(stop.Width / view.Width, stop.Height / view.Height) > .8, $"{stop} is smaller than it could be");
        }
        Assert.Equal(1, Board(page).Opacity);
        Assert.Equal("Play the tour", TourButton(page).Content);
        SceneHarness.Close(window);
    }

    public static MatrixTheoryData<string, bool> Takeovers { get; } =
        new(["grab", "touch", "wheel", "minimap", "arrow", "escape", "card", "button"], [false, true]);

    [AvaloniaTheory]
    [MemberData(nameof(Takeovers))]
    public void WhateverTakesOverEndsTheTourForGood(string kind, bool inAHold)
    {
        var (page, window) = Show();
        ClickTour(page, window);
        TestFrames.Tick(20);
        if (inAHold)
            Assert.True(SceneHarness.Pump(() => View(page).Contains(CanvasLayout.Tour[0]) && !IsMoving(page), rounds: 300).Result);
        else
            Assert.True(IsMoving(page));
        var before = View(page);
        var middle = SceneHarness.Center(Stage(page), window);

        switch (kind)
        {
            case "grab":
                window.MouseDown(middle, MouseButton.Left);
                break;
            case "touch":
                window.TouchBegin(middle);
                break;
            case "wheel":
                window.MouseWheel(middle, new Vector(0, 1));
                break;
            case "minimap":
                ClickMinimap(page, window, CanvasLayout.Clusters[18].Bounds.Center);
                break;
            case "arrow":
                window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);
                break;
            case "escape":
                window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                break;
            case "card":
                Click(page, window, View(page).Center);
                break;
            case "button":
                SceneHarness.Click(window, TourButton(page));
                break;
        }

        Assert.Equal("Play the tour", TourButton(page).Content);
        if (kind is "grab" or "touch" or "button")
            Assert.Equal(before, View(page));
        Land();
        var landed = View(page);
        TestFrames.Tick(400);
        Assert.Equal(landed, View(page));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheTourPlaysAgainFromWhereItWasStopped()
    {
        var (page, window) = Show();
        ClickTour(page, window);
        TestFrames.Tick(20);
        SceneHarness.Click(window, TourButton(page));
        var view = View(page);

        ClickTour(page, window);
        Assert.InRange(Point.Distance(view.Center, View(page).Center), 0, 100);
        Land(rounds: 2000);

        AssertShowsAll(page);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(20)]
    [InlineData(500)]
    public void LeavingMidTourLeavesNothingRunningAndComingBackOffersTheTourAgain(int frames)
    {
        var (page, window) = Show();
        ClickTour(page, window);
        TestFrames.Tick(frames);
        Assert.Equal("Stop the tour", TourButton(page).Content);
        var content = window.Content;

        window.Content = null;
        TestFrames.Tick(2);
        Assert.False(Presto.Engine.IsRunning);
        Assert.Empty(Presto.GetAnimations(Board(page)));

        window.Content = content;
        TestFrames.Tick(2);
        AssertShowsAll(page);
        Assert.Equal("Play the tour", TourButton(page).Content);
        Land();
        SceneHarness.Close(window);
    }

    private static (CanvasPage Page, Window Window) Show(double width = 900, double height = 700)
    {
        var page = new CanvasPage();
        return (page, SceneHarness.Show(page, width, height, frames: 2));
    }

    private static CanvasBoard Board(CanvasPage page) => page.GetControl<CanvasBoard>("Board");

    private static Control Stage(CanvasPage page) => page.GetControl<Control>("Stage");

    private static CanvasMinimap Minimap(CanvasPage page) => page.GetControl<CanvasMinimap>("Minimap");

    private static Button TourButton(CanvasPage page) => page.GetControl<Button>("TourButton");

    private static Point OnMinimap(CanvasPage page, Window window, Point at) =>
        Minimap(page).TranslatePoint(at * (Minimap(page).Bounds.Width / CanvasLayout.Board.Width), window)!.Value;

    private static void ClickMinimap(CanvasPage page, Window window, Point at) => SceneHarness.Click(window, OnMinimap(page, window, at));

    private static void ClickTour(CanvasPage page, Window window)
    {
        SceneHarness.Click(window, TourButton(page));
        Assert.True(TourButton(page).IsFocused);
    }

    private static bool IsMoving(CanvasPage page)
    {
        var view = View(page);
        TestFrames.Tick();
        return View(page) != view;
    }

    private static double Scale(CanvasPage page) => Board(page).TransformToVisual(Stage(page))!.Value.M11;

    private static Rect View(CanvasPage page) => new Rect(Stage(page).Bounds.Size).TransformToAABB(Stage(page).TransformToVisual(Board(page))!.Value);

    private static Point ToWindow(CanvasPage page, Window window, Point at) => Board(page).TranslatePoint(at, window)!.Value;

    private static void Click(CanvasPage page, Window window, Point at) => SceneHarness.Click(window, ToWindow(page, window, at));

    private static void Press(Window window, CanvasPage page, PhysicalKey key)
    {
        Stage(page).Focus();
        window.KeyPressQwerty(key, RawInputModifiers.None);
        TestFrames.Tick();
    }

    private static void Land(int rounds = 300)
    {
        SceneHarness.Pump(() => !Presto.Engine.IsRunning, rounds);
        TestFrames.Tick(2);
        Assert.False(Presto.Engine.IsRunning);
    }

    private static void AssertFrames(CanvasPage page, CanvasCard card)
    {
        var view = View(page);
        Assert.True(view.Contains(card.Bounds), $"{card.Title} is not in view");
        Assert.InRange(Point.Distance(view.Center, card.Bounds.Center), 0, 1);
        Assert.True(Scale(page) > 1);
    }

    private static void AssertShowsAll(CanvasPage page)
    {
        var (view, board) = (View(page), CanvasLayout.Board);
        Assert.True(view.Contains(new Rect(board)), "the board is not all in view");
        Assert.True(Math.Min(view.Width / board.Width, view.Height / board.Height) < 1.1, "the board is smaller than it could be");
    }

    private static IEnumerable<CanvasCardView> CardViews(CanvasPage page) => Board(page).GetVisualDescendants().OfType<CanvasCardView>();

    private static Rect Ring(CanvasPage page) => Box(Assert.Single(((Canvas)Board(page).Children[^1]).Children, ring => ring.IsVisible));

    private static Rect Box(Control control) => new(Canvas.GetLeft(control), Canvas.GetTop(control), control.Width, control.Height);

    // The board holds its layers in the order frames, titles, details, blocks.
    private static (int Blocks, int Titles, int Details) Visible(CanvasPage page)
    {
        var layers = Board(page).Children.Cast<Canvas>().Select(layer => layer.Children.Count(child => child.IsEffectivelyVisible)).ToList();
        return (layers[3], layers[1], layers[2]);
    }
}
