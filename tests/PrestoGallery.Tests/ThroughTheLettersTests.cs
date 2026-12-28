using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Tests;
using PrestoGallery.Showcase.Scenes;

namespace PrestoGallery.Tests;

public sealed class ThroughTheLettersTests
{
    private static readonly Color s_sheet = Color.Parse("#F3ECDD");

    [AvaloniaFact]
    public void AtTheCenterTheWallsOfMirroredEdgesMatch()
    {
        var (window, _) = Show();
        var (left, right) = OuterWalls(window);
        // The word is centered, so both edges are half its width from the viewer.
        Assert.Equal(ThroughTheLetters.Word.Bounds.Width / 2 * (1 - WindowCamera.Scale(CutOut.Thickness)), left, 1d);
        Assert.Equal(left, right, 1d);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AnEmptyWordHasNoWalls()
    {
        using var other = OtherSkiaBindings.Enter();

        Assert.Empty(CutOut.Faces(new StreamGeometry()));
    }

    [AvaloniaFact]
    public void LeaningToOneSideNarrowsTheWallsThereAndTheRearOutlineGoesWithTheLand()
    {
        var (window, picture) = Show();
        var center = OuterWalls(window);
        const double stem = 55;
        foreach (var side in (int[])[1, -1])
        {
            Point(window, .5 + (side * .5), .5);
            var (left, right) = OuterWalls(window);
            var (near, far) = side == 1 ? (right, left) : (left, right);
            Assert.True(far > 2 * near, $"{far} against {near}");
            Assert.InRange(far, 0, stem * .8);

            // The rear edges stand a wall's width inside the front ones, so both go the way the viewer does.
            Assert.Equal(WindowCamera.Reach * (1 - WindowCamera.Scale(CutOut.Thickness)), side * (left - center.Left), 1d);
            Assert.Equal(WindowCamera.Reach * (1 - WindowCamera.Scale(CutOut.Thickness)), side * (center.Right - right), 1d);
            Assert.Equal(WindowCamera.Reach * (1 - WindowCamera.Scale(TrainLand.Strips[0].Behind)), side * Shift(picture).X, 1d);
        }
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void NothingIsDrawnOutsideTheFrontOutline()
    {
        var (window, picture) = Show();
        picture.GetControl<Control>("Pause").IsVisible = false;
        var edge = Outline(3);
        int[] outside = [.. Pixels(pixel => !ThroughTheLetters.Word.FillContains(pixel) && !edge.FillContains(pixel))];
        Assert.True(outside.Length > 300_000);

        foreach (var (x, y) in Extremes)
        {
            Point(window, x, y);
            var pixels = SceneHarness.Capture(window).Pixels;
            Assert.DoesNotContain(outside, i => SceneHarness.PixelAt(pixels, i) != s_sheet);
        }
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheFrontEdgeContrastsWithTheSheetWhereverTheViewerStandsAndWhateverGoesBy()
    {
        var (window, picture) = Show();
        var near = StripOf(Marquees(picture)[^1]);
        var passes = 0;
        var (bevel, blurred) = (Outline(4), Outline(2));
        // Clear of the antialiased edge and within the bevel.
        int[] inside = [.. Pixels(pixel => ThroughTheLetters.Word.FillContains(pixel) && bevel.FillContains(pixel) && !blurred.FillContains(pixel))];
        Assert.True(inside.Length > 2000);

        foreach (var (x, y) in Extremes)
        {
            Point(window, x, y);
            for (var moment = 0; moment < 2; moment++)
            {
                TestFrames.Tick(40);
                var pixels = SceneHarness.Capture(window).Pixels;
                var contrast = SceneHarness.Contrast(s_sheet, pixels, inside);
                Assert.True(contrast >= 4.5, $"{contrast:0.00} at ({x}, {y})");
                if (near.GetVisualDescendants().OfType<Border>().Any(thing => SceneHarness.Slot(thing, window) is { X: > 200, X: < 800 }))
                    passes++;
            }
        }
        Assert.True(passes > 2, $"{passes}");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheViewerSettlesBackInTheMiddleWhenThePointerLeaves()
    {
        var (window, picture) = Show();
        var center = OuterWalls(window);
        Point(window, 1, 1);
        Assert.NotEqual(center.Left, OuterWalls(window).Left, 2d);

        window.MouseMove(new Point(-10, -10));
        TestFrames.Tick(150);
        Assert.Equal(default, Shift(picture));
        AssertWalls(center, window);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ShownAgainItStillFollowsThePointer()
    {
        var (window, picture) = Show();
        window.Content = null;
        TestFrames.Tick();
        window.Content = picture;
        TestFrames.Tick(3);

        Point(window, 1, .5);
        var (left, right) = OuterWalls(window);
        Assert.True(left > 2 * right && Shift(picture).X > 100);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ATouchMovesNothing()
    {
        var (window, picture) = Show();
        var center = OuterWalls(window);
        var touch = new Touch(window);
        touch.Press(1, new Point(900, 400));
        TestFrames.Tick(60);
        touch.Move(1, new Point(1000, 500));
        TestFrames.Tick(60);
        Assert.Equal(default, Shift(picture));
        AssertWalls(center, window);
        touch.Up(1, new Point(1000, 500));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void EachStripsSpeedAndDepthAgreeWithHowFarOffItLies()
    {
        var (window, picture) = Show();
        var strips = Marquees(picture);
        var from = strips.Select(Phase).ToArray();
        TestFrames.Tick(60);
        double[] gone = [.. strips.Zip(from, (strip, phase) => phase - Phase(strip))];
        Point(window, 1, 1);

        Assert.Equal(TrainLand.Strips.Count, strips.Length);
        Assert.True(gone[0] > 5);
        foreach (var ((land, strip), distance) in TrainLand.Strips.Zip(strips).Zip(gone))
        {
            var scale = WindowCamera.Distance / (WindowCamera.Distance + land.Behind);
            Assert.Equal(gone[0] * scale / WindowCamera.Scale(TrainLand.Strips[0].Behind), distance, .1);
            Assert.Equal(scale - 1, Parallax.GetDepth(strip), 6);
            Assert.Equal(WindowCamera.Reach * (1 - scale), SceneHarness.At(strip), 1d);
            Assert.Equal(WindowCamera.Reach / 4 * (1 - scale), SceneHarness.At(strip, "Y"), 1d);
        }
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheStripsCoverTheWindowAtTheViewersExtremesOverAWholeLoop()
    {
        var (window, picture) = Show();
        var strips = Marquees(picture);
        Assert.Equal(strips.Length, TrainLand.Strips.DistinctBy(land => land.Length).Count());
        Presto.Engine.Speed = 20;
        try
        {
            foreach (var corner in (double[])[0, 1])
            {
                Point(window, corner, corner);
                var loops = new int[strips.Length];
                var last = strips.Select(Phase).ToArray();
                // From one wrap of the slowest strip to its next.
                while (loops.Min() < 2)
                {
                    TestFrames.Tick();
                    AssertCovered(picture);
                    for (var i = 0; i < strips.Length; i++)
                    {
                        if (Phase(strips[i]) > last[i])
                            loops[i]++;
                        last[i] = Phase(strips[i]);
                    }
                }
            }
        }
        finally
        {
            Presto.Engine.Speed = 1;
        }
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void EachRidgeEndsAtTheHeightItStartsAt()
    {
        Assert.All(TrainLand.Strips.SkipLast(1), land => Assert.Equal(Crest(land.Things[0].Shape, .1), Crest(land.Things[0].Shape, land.Length - .1), 1d));

        static double Crest(Geometry land, double x) => Enumerable.Range(0, 520).First(y => land.FillContains(new Point(x, y)));
    }

    [AvaloniaFact]
    public void NearThingsPassMoreThanASecondApartAndNeverInARhythm()
    {
        var near = TrainLand.Strips[^1];
        var passes = near.Things.Select(thing => (From: thing.X + thing.Shape.Bounds.Left, To: thing.X + thing.Shape.Bounds.Right)).ToArray();
        double[] pauses = [.. passes[1..].Select(pass => pass.From).Append(passes[0].From + near.Length).Zip(passes, (next, pass) => (next - pass.To) / near.Speed)];
        Assert.All(pauses, pause => Assert.InRange(pause, 1, 8));
        Assert.All(pauses.Zip(pauses[1..]), pair => Assert.NotEqual(pair.First, pair.Second, .1));
    }

    [AvaloniaFact]
    public void ThePauseButtonRollsTheTrainToAStopAndStartsItAgain()
    {
        var (window, picture) = Show();
        var pause = picture.GetControl<ToggleButton>("Pause");
        Assert.Equal("Pause the train", AutomationProperties.GetName(pause));

        SceneHarness.Click(window, pause);
        Assert.True(Rides(picture));
        AssertStands(picture);
        // The viewer still moves.
        Point(window, 0, .5);
        Assert.True(Shift(picture).X < -100);

        window.MouseMove(new Point(-10, -10));
        pause.Focus(NavigationMethod.Tab);
        window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
        Assert.True(Rides(picture));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void OnANarrowPageThePauseButtonKeepsItsSizeAndStandsClearOfTheWord()
    {
        var picture = new ThroughTheLetters();
        var window = SceneHarness.Show(picture, 360, 600, frames: 3);
        var pause = SceneHarness.Slot(picture.GetControl<ToggleButton>("Pause"), window);
        Assert.Equal(new Size(32, 32), pause.Size);
        var word = ThroughTheLetters.Word.Bounds.TransformToAABB(picture.GetControl<Control>("Scene").TransformToVisual(window)!.Value);
        Assert.False(pause.Intersects(word));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheTrainStopsOutOfViewAndGoesOnWhenBackUnlessItWasPaused()
    {
        var picture = new ThroughTheLetters();
        var scroller = new ScrollViewer { Content = new StackPanel { Children = { new Border { Height = 900 }, picture, new Border { Height = 900 } } } };
        var window = SceneHarness.Show(scroller, 1040, 600, frames: 3);
        var pause = picture.GetControl<ToggleButton>("Pause");

        AssertStands(picture);
        Scroll(850);
        Assert.True(Rides(picture));
        Scroll(0);
        AssertStands(picture);
        Assert.False(pause.IsChecked);

        Scroll(850);
        pause.IsChecked = true;
        AssertStands(picture);
        Scroll(0);
        Scroll(850);
        Assert.True(pause.IsChecked);
        AssertStands(picture);

        Scroll(0);
        pause.IsChecked = false;
        AssertStands(picture);
        window.Content = null;
        TestFrames.Tick();
        window.Content = scroller;
        AssertStands(picture);
        Scroll(850);
        Assert.True(Rides(picture));
        window.Content = null;
        TestFrames.Tick(2);
        Assert.False(Presto.Engine.IsRunning);
        SceneHarness.Close(window);

        void Scroll(double offset)
        {
            scroller.Offset = new Vector(0, offset);
            Dispatcher.UIThread.RunJobs();
        }
    }

    [AvaloniaFact]
    public void UnderReducedMotionNothingMovesAndTheWallsKeepTheirPerspective()
    {
        using var _ = ReducedMotion.On();
        var (window, picture) = Show();
        Point(window, 1, 1);
        Assert.Equal(default, Shift(picture));
        var (left, right) = OuterWalls(window);
        Assert.Equal(ThroughTheLetters.Word.Bounds.Width / 2 * (1 - WindowCamera.Scale(CutOut.Thickness)), left, 1d);
        Assert.Equal(left, right, 1d);
        Assert.False(Presto.Engine.IsRunning);
        Assert.All(Marquees(picture), strip => Assert.Equal(0, Phase(strip)));
        AssertCovered(picture);
        Assert.False(picture.GetControl<ToggleButton>("Pause").IsVisible);
        // A still is of the land, with nothing close in front of it.
        Assert.DoesNotContain(StripOf(Marquees(picture)[^1]).GetVisualDescendants().OfType<Border>(), thing => SceneHarness.Slot(thing, window).X < 1060);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheTrainFollowsTheMotionSwitchOnAnOpenPage()
    {
        var (window, picture) = Show();
        var pause = picture.GetControl<ToggleButton>("Pause");
        using (ReducedMotion.On())
        {
            AssertStands(picture);
            Assert.False(pause.IsVisible);
        }
        Assert.True(pause.IsVisible);
        Assert.True(Rides(picture));
        SceneHarness.Close(window);
    }

    private static (double X, double Y)[] Extremes => [(.5, .5), (0, .5), (1, .5), (0, 0), (1, 0), (0, 1), (1, 1)];

    private static (Window Window, ThroughTheLetters Picture) Show()
    {
        var picture = new ThroughTheLetters();
        return (SceneHarness.Show(picture, 1040, 520, frames: 3), picture);
    }

    private static Geometry Outline(double width) => ThroughTheLetters.Word.GetWidenedGeometry(new Pen(Brushes.Black, width));

    // Short of the border, whose own corners are round.
    private static IEnumerable<int> Pixels(Func<Point, bool> wanted) =>
        from y in Enumerable.Range(10, 500) from x in Enumerable.Range(10, 1020) where wanted(new Point(x + .5, y + .5)) select (y * 1040) + x;

    private static void Point(Window window, double x, double y)
    {
        window.MouseMove(new Point(x * 1039, y * 519));
        TestFrames.Tick(150);
    }

    private static (int Left, int Right) OuterWalls(Window window)
    {
        var pixels = SceneHarness.Capture(window).Pixels;
        var row = Enumerable.Range(0, 1040).Select(x => SceneHarness.PixelAt(pixels, (200 * 1040) + x)).ToArray();
        return (Wall(row), Wall(row.Reverse()));

        static int Wall(IEnumerable<Color> inwards) => inwards.SkipWhile(color => !IsWall(color)).TakeWhile(IsWall).Count();
        // The walls are red, the sheet and the land are not.
        static bool IsWall(Color color) => color.R > 2 * color.G;
    }

    private static void AssertWalls((double Left, double Right) expected, Window window)
    {
        // The land behind a wall tints its antialiased edge.
        var (left, right) = OuterWalls(window);
        Assert.Equal(expected.Left, left, 1d);
        Assert.Equal(expected.Right, right, 1d);
    }

    private static void AssertStands(ThroughTheLetters picture)
    {
        TestFrames.Tick(60);
        var phases = Marquees(picture).Select(Phase).ToArray();
        Assert.False(Presto.Engine.IsRunning);
        TestFrames.Tick(30);
        Assert.Equal(phases, Marquees(picture).Select(Phase));
    }

    private static bool Rides(ThroughTheLetters picture)
    {
        var phases = Marquees(picture).Select(Phase).ToArray();
        TestFrames.Tick(10);
        return Marquees(picture).Zip(phases).All(pair => Phase(pair.First) != pair.Second);
    }

    private static void AssertCovered(ThroughTheLetters picture)
    {
        var scene = picture.GetControl<Control>("Scene");
        var sight = new Rect(scene.Bounds.Size);
        foreach (var strip in Marquees(picture))
        {
            Assert.True(SceneHarness.Slot(strip, scene).Contains(sight));
            Rect[] copies = [.. StripOf(strip).Children.Select(copy => SceneHarness.Slot(copy, scene)).OrderBy(box => box.X)];
            Assert.True(copies[0].X <= 0 && copies[^1].Right >= sight.Right, $"{copies[0].X} to {copies[^1].Right}");
            Assert.All(copies.Zip(copies.Skip(1)), pair => Assert.Equal(pair.First.Right, pair.Second.X, 1e-6));
        }
    }

    private static Vector Shift(ThroughTheLetters picture) => new(SceneHarness.At(Marquees(picture)[0]), SceneHarness.At(Marquees(picture)[0], "Y"));

    // Farthest first.
    private static Marquee[] Marquees(ThroughTheLetters picture) => [.. picture.GetControl<Panel>("Land").Children.Cast<Marquee>()];

    private static Panel StripOf(Marquee marquee) => (Panel)marquee.GetVisualChildren().Single();

    private static double Phase(Marquee marquee) => SceneHarness.At(StripOf(marquee));
}
