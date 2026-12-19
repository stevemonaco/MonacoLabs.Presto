using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using MonacoLabs.Presto;
using PrestoGallery.Showcase;
using PrestoGallery.Showcase.Pages;
using PrestoGallery.Showcase.Scenes;

namespace PrestoGallery.Tests;

public sealed class ParallaxPageTests
{
    [AvaloniaFact]
    public void TheLandscapeAndTheOutlineMoveOppositeWaysAndSettleBackInPlace()
    {
        var (window, page) = Show();
        var letters = page.GetControl<ThroughTheLetters>("Letters");
        var (landscape, outline) = (letters.GetControl<Control>("Landscape"), letters.GetControl<Control>("Outline"));
        letters.BringIntoView();
        TestFrames.Tick();
        Assert.Equal((0, 0), (At(landscape), At(outline)));

        Point(window, letters, 1, .5);
        Assert.InRange(At(landscape), 20, 24);
        Assert.Equal(-.4 * At(landscape), At(outline), 3);

        Point(window, letters, 0, .5);
        Assert.InRange(At(landscape), -24, -20);
        Assert.Equal(-.4 * At(landscape), At(outline), 3);

        window.MouseMove(new Point(2, 2));
        TestFrames.Tick(120);
        Assert.Equal((0, 0), (At(landscape), At(outline)));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void FarLayersGoWithThePointerAndNearOnesAgainstItWhileTheTitleStands()
    {
        var (window, crossing) = ShowCrossing(new ParallaxScene { Pointer = 24 });
        var layers = Layers(crossing);

        Point(window, crossing.GetControl<Panel>("Scene"), 1, .5);
        Assert.Equal([-1, -.9, -.8, -.6, -.35, 0, .1, .2, .35, .5, .8, 1], layers.Select(Parallax.GetDepth));
        var travel = -At(layers[0]);
        Assert.InRange(travel, -24, -20);
        Assert.All(layers, layer => Assert.Equal(Parallax.GetDepth(layer) * travel, At(layer), 2));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void EveryLayerOfTheCenteredPanoramaStandsAtItsLayoutPositionOnceAssembled()
    {
        var (window, crossing) = ShowCrossing();
        var scene = crossing.GetControl<Panel>("Scene");
        Assert.True(Parallax.GetScene(scene) is { Pointer: > 0, Scroll: > 0, Drift: > 0 });
        // The contents, 60 above the picture and 60 below it, put its center in the middle of the window.
        Assert.Equal(new Point(window.Width / 2, window.Height / 2), SceneHarness.Center(scene, window));

        Parallax.SetScene(scene, Parallax.GetScene(scene)! with { Drift = 0 });
        TestFrames.Tick(260);

        Assert.All(Layers(crossing), layer => Assert.Equal((0, 0, 1), (At(layer), At(layer, "Y"), layer.Opacity)));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheTitleContrastsWithWhatIsBehindItAtEveryCameraPositionAndTime()
    {
        // A shift of 99 stands in for the pointer, the scroll and the drift at their extremes together.
        var (window, crossing) = ShowCrossing(new ParallaxScene { Shift = 99 });
        var (scene, title, night) = (crossing.GetControl<Panel>("Scene"), crossing.GetControl<TextBlock>("Title"), crossing.GetControl<Slider>("Night"));
        var ink = ((ISolidColorBrush)title.Foreground!).Color;
        Parallax.SetShiftY(scene, 1);
        TestFrames.Tick();
        var (shown, _) = SceneHarness.Capture(window);
        var letters = Inked(ink, shown);
        Assert.True(letters.Length > 10_000);
        title.Foreground = Brushes.Transparent;
        // They fly in front of the letters, so they are not their background.
        foreach (var lights in (string[])["FarFireflies", "NearFireflies"]) crossing.GetControl<Control>(lights).IsVisible = false;

        foreach (var (x, y) in from x in (double[])[-.3, .3] from y in (double[])[-1, 0, 1] select (x, y))
        {
            Parallax.SetShiftX(scene, x);
            Parallax.SetShiftY(scene, y);
            foreach (var time in (double[])[0, .25, .5, .75, 1])
            {
                night.Value = time;
                TestFrames.Tick();
                var (behind, _) = SceneHarness.Capture(window);
                var contrast = Contrast(ink, behind, letters);
                Assert.True(contrast >= 4.5, $"{contrast:0.00} at ({x}, {y}), {time}");
            }
        }
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheSliderRecolorsTheSkyTheLandTheFogAndTheMoon()
    {
        var (window, crossing) = ShowCrossing();
        var night = crossing.GetControl<Slider>("Night");
        night.Value = 0;
        var dusk = Colors();
        night.Value = 1;
        Assert.All(dusk.Zip(Colors()), pair => Assert.NotEqual(pair.First, pair.Second));
        SceneHarness.Close(window);

        Color[] Colors() =>
        [
            ((GradientBrush)crossing.GetControl<Border>("Sky").Background!).GradientStops[^1].Color,
            .. ((string[])["Range", "Hills", "Moor", "Knoll", "Halo"]).Select(name => ((GradientBrush)crossing.GetControl<Shape>(name).Fill!).GradientStops[0].Color),
            ((GradientBrush)((Shape)crossing.GetControl<Canvas>("Fog").Children[0]).Fill!).GradientStops[0].Color,
            ((ISolidColorBrush)crossing.GetControl<Shape>("Disc").Fill!).Color,
        ];
    }

    [AvaloniaFact]
    public void ShadowsSlideAgainstTheTiltUnderAFixedLightFurtherForAHigherSheet()
    {
        var (window, box) = ShowBox();
        var (wall, frame, moon, fern) = (box.GetControl<Panel>("Wall"), box.GetControl<Panel>("Frame"), box.GetControl<Panel>("Moon"), box.GetControl<Panel>("Fern"));
        var (haze, core, low) = ((Control)fern.Children[0], (Control)fern.Children[1], (Control)moon.Children[1]);
        var (restX, restY, restLow) = (At(core), At(core, "Y"), At(low));
        Assert.True(restX > restLow && restLow > 0 && restY > 0);
        Assert.Equal((0, 0), Angles(frame));

        foreach (var side in (int[])[1, -1])
        {
            Point(window, wall, .5 + (side * .49), .5 + (side * .49));

            Assert.InRange(side * At(moon), .85 * 20, .85 * 22);
            // The side under the pointer comes forward.
            Assert.Equal((side * 7, -side * 7), Angles(frame));
            var (slideX, slideY) = (At(core) - restX, At(core, "Y") - restY);
            Assert.InRange(-side * slideX, 8, 11);
            Assert.InRange(-side * slideY, 8, 11);
            Assert.Equal((At(low) - restLow) * .83 / .15, slideX, 1);
            // Haze past the core is the soft part of the edge.
            Assert.Equal(.5 * At(core), At(haze) - At(core), 2);
        }
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheDiveStaysPutWhileItsWaterRisesByDepthAndSinksBackTheSameWay()
    {
        var (window, page, sink) = ShowDive();
        var dive = page.GetControl<TheDive>("Dive");
        var layers = DiveLayers(dive);
        var shoals = Shoals(dive);
        Assert.Equal([.1, .15, .3, .4, .5, .7, .75, 1, .2], layers.Select(Parallax.GetDepth));

        var place = new Point();
        var down = new Dictionary<double, double[]>();
        foreach (var progress in (double[])[0, .25, .5, .75, 1, .75, .5, .25, 0])
        {
            sink(progress);
            if (down.Count == 0) place = SceneHarness.Center(dive, window);
            Assert.Equal(window.Height / 2, place.Y, 5d);
            Assert.Equal(place, SceneHarness.Center(dive, window));
            Assert.All(layers, layer => Assert.Equal(Parallax.GetDepth(layer) * 600 * (1 - (2 * progress)), At(layer, "Y"), 2));
            double[] crossing = [.. shoals.Select(shoal => At(shoal))];
            if (!down.TryAdd(progress, crossing)) Assert.Equal(down[progress], crossing);
        }
        Assert.All(shoals.Index(), shoal => Assert.True(Math.Abs(down[0][shoal.Index] - down[1][shoal.Index]) > 300));

        sink(.5);
        window.Height -= 120;
        Dispatcher.UIThread.RunJobs();
        // Before the scroller measures again on its own, 250 ms after a resize.
        TestFrames.Tick(2);
        Assert.Equal(place.Y - 60, SceneHarness.Center(dive, window).Y, 1d);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheWaterDarkensAllTheWayToTheFloorWhereTheLampIsOnAndBubblesRise()
    {
        var (window, page, sink) = ShowDive();
        var dive = page.GetControl<TheDive>("Dive");
        var (shafts, beam, bubbles) = (dive.GetControl<Control>("Shafts"), dive.GetControl<Control>("Beam"), dive.GetControl<Canvas>("Bubbles"));
        var lights = new List<(double Water, double Shafts, double Beam)>();
        foreach (var progress in (double[])[0, .25, .5, .75, 1])
        {
            sink(progress);
            lights.Add((Brightness(dive), shafts.Opacity, beam.Opacity));
            Assert.Equal($"{40 * progress:0} m", dive.GetControl<TextBlock>("Gauge").Text);
            Assert.Equal(progress == 1, bubbles.IsVisible);
        }
        Assert.All(lights.Zip(lights.Skip(1)), step => Assert.True(step.Second.Water < step.First.Water));
        Assert.Equal((1, 0), (lights[0].Shafts, lights[0].Beam));
        Assert.Equal((0, 1), (lights[^1].Shafts, lights[^1].Beam));

        TestFrames.Tick(300);
        Assert.Equal(1, bubbles.Opacity);
        var before = bubbles.Children.Select(bubble => At(bubble, "Y")).ToArray();
        TestFrames.Tick(6);
        Assert.Contains(bubbles.Children.Zip(before), pair => At(pair.First, "Y") is var y && y < pair.Second && y > -700);

        sink(.25);
        Assert.False(bubbles.IsVisible);
        TestFrames.Tick(60);
        Assert.Equal(lights[1], (Brightness(dive), shafts.Opacity, beam.Opacity));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheDepthGaugeContrastsWithWhatIsBehindItAllTheWayDown()
    {
        var (window, page, sink) = ShowDive();
        var gauge = page.GetControl<TheDive>("Dive").GetControl<TextBlock>("Gauge");
        var brush = (ISolidColorBrush)gauge.Foreground!;
        for (var progress = 0d; progress <= 1; progress += .0625)
        {
            sink(progress);
            gauge.Foreground = brush;
            TestFrames.Tick();
            var area = SceneHarness.Slot(gauge, window);
            var (shown, stride) = SceneHarness.Capture(window);
            var letters = Inked(brush.Color, shown).Where(i => area.Contains(new Point(i % (stride / 4), i / (stride / 4)))).ToArray();
            Assert.True(letters.Length > 300, $"{letters.Length} at {progress}");
            gauge.Foreground = Brushes.Transparent;
            TestFrames.Tick();
            var contrast = Contrast(brush.Color, SceneHarness.Capture(window).Pixels, letters);
            Assert.True(contrast >= 4.5, $"{contrast:0.00} at {progress}");
        }
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void UnderReducedMotionTheDiveDarkensWhileItsLayersRest()
    {
        using var _ = ReducedMotion.On();
        var (window, page, sink) = ShowDive();
        var dive = page.GetControl<TheDive>("Dive");
        var bubbles = dive.GetControl<Canvas>("Bubbles");
        var light = double.MaxValue;
        foreach (var progress in (double[])[0, .5, 1])
        {
            sink(progress);
            Assert.All(DiveLayers(dive), layer => Assert.Equal(0, At(layer, "Y")));
            Assert.All(Shoals(dive), shoal => Assert.Equal(0, At(shoal)));
            var now = Brightness(dive);
            Assert.True(now < light);
            light = now;
        }
        Assert.Equal((true, 1, 1), (bubbles.IsVisible, bubbles.Opacity, dive.GetControl<Control>("Beam").Opacity));
        Assert.All(bubbles.Children, bubble => Assert.InRange(At(bubble, "Y"), -620, -120));
        TestFrames.Tick(60);
        Assert.False(Presto.Engine.IsRunning);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void UnderReducedMotionTheShadowBoxHangsFlatWithItsShadowsAtRest()
    {
        using var _ = ReducedMotion.On();
        var (window, box) = ShowBox();
        var frame = box.GetControl<Panel>("Frame");
        Control[] sheets = [.. box.GetControl<Panel>("Sheets").Children];
        Control[] shadows = [box.GetControl<Control>("WallShadow"), .. sheets.SelectMany(sheet => ((Panel)sheet).Children.SkipLast(1))];
        var rest = Places();
        Assert.All(rest, place => Assert.True(place is { X: > 0, Y: > 0 }));

        Point(window, box.GetControl<Panel>("Wall"), .95, .1);
        Assert.Equal(rest, Places());
        Assert.All(sheets, sheet => Assert.Equal((0, 0), (At(sheet), At(sheet, "Y"))));
        Assert.Equal((0, 0), Angles(frame));
        SceneHarness.Close(window);

        (double X, double Y)[] Places() => [.. shadows.Select(shadow => (At(shadow), At(shadow, "Y")))];
    }

    [AvaloniaFact]
    public void UnderReducedMotionThePanoramaStandsStillAndItsFirefliesGlow()
    {
        using var _ = ReducedMotion.On();
        var (window, crossing) = ShowCrossing();
        Point(window, crossing.GetControl<Panel>("Scene"), .9, .1);

        Assert.All(Layers(crossing), layer => Assert.Equal((0, 0, 1), (At(layer), At(layer, "Y"), layer.Opacity)));
        Assert.All(crossing.GetControl<Canvas>("FarFireflies").Children, firefly => Assert.Equal(1, firefly.Opacity));
        Assert.False(Presto.Engine.IsRunning);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheControlsChangeTheLiveSceneAndThePrintedXaml()
    {
        var (window, page) = Show();
        var (demo, far, near, code) = (page.GetControl<Panel>("Demo"), page.GetControl<Border>("Far"), page.GetControl<Border>("Near"), page.GetControl<CodePanel>("LiveCode"));
        demo.BringIntoView();
        foreach (var (slider, value) in ((string, double)[])[("FarDepth", -.5), ("MiddleDepth", .1), ("NearDepth", .6), ("PointerAmount", 12), ("ScrollAmount", 0), ("DriftAmount", 0), ("ShiftAmount", 40), ("ShiftX", -.5)])
        {
            page.GetControl<Slider>(slider).Value = value;
        }
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new ParallaxScene { Pointer = 12, Shift = 40 }, Parallax.GetScene(demo));
        Assert.Equal((10, -12), (At(far), At(near)));
        Assert.True(Scale(far) > 1);
        Assert.Equal("""
            <Panel ClipToBounds="True" presto:Parallax.ShiftX="-0.5"
                   presto:Parallax.Scene="{presto:ParallaxScene Pointer=12, Scroll=0, Drift=0, Shift=40}">
                <Border x:Name="Far" presto:Parallax.Depth="-0.5" presto:Parallax.Cover="True" />
                <Border x:Name="Middle" presto:Parallax.Depth="0.1" />
                <Border x:Name="Near" presto:Parallax.Depth="0.6" />
            </Panel>
            """, code.Code, ignoreLineEndingDifferences: true);

        page.GetControl<ToggleSwitch>("CoverFar").IsChecked = false;
        Assert.Equal(1, Scale(far));
        Assert.Contains("presto:Parallax.Cover=\"False\"", code.Code);
        SceneHarness.Close(window);
    }

    private static (Window Window, ParallaxPage Page) Show()
    {
        var page = new ParallaxPage();
        return (SceneHarness.Show(page, 1100, 1300, frames: 3), page);
    }

    private static (Window Window, NightCrossing Crossing) ShowCrossing(ParallaxScene? scene = null)
    {
        var crossing = new NightCrossing();
        if (scene != null) Parallax.SetScene(crossing.GetControl<Panel>("Scene"), scene);
        var window = SceneHarness.Show(new ScrollViewer { Content = new Border { Padding = new Thickness(0, 60, 0, 200), Child = crossing } }, 1040, 640);
        TestFrames.Tick(150);
        return (window, crossing);
    }

    private static (Window Window, ShadowBox Box) ShowBox()
    {
        var box = new ShadowBox();
        return (SceneHarness.Show(box, 1040, 520, frames: 3), box);
    }

    private static (Window Window, ParallaxPage Page, Action<double> Sink) ShowDive()
    {
        var (window, page) = Show();
        var scroller = page.GetControl<ScrollViewer>("Scroller");
        var start = SceneHarness.Center(page.GetControl<Control>("DiveBlock"), window).Y - 40 - (window.Height / 2);
        return (window, page, progress =>
        {
            scroller.Offset = new Vector(0, start + (1200 * progress));
            Dispatcher.UIThread.RunJobs();
            TestFrames.Tick(3);
        });
    }

    private static Control[] DiveLayers(TheDive dive) => [.. dive.GetControl<Panel>("Scene").Children.Where(layer => Parallax.GetDepth(layer) != 0)];

    private static Control[] Shoals(TheDive dive) => [.. ((string[])["FarShoal", "MiddleShoal", "NearShoal"]).Select(name => dive.GetControl<Canvas>(name).Children[0])];

    private static double Brightness(TheDive dive) =>
        ((GradientBrush)dive.GetControl<Border>("Water").Background!).GradientStops.Sum(stop => Luminance(stop.Color.R, stop.Color.G, stop.Color.B));

    private static int[] Inked(Color ink, byte[] pixels) =>
        [.. Enumerable.Range(0, pixels.Length / 4).Where(i => (pixels[i * 4], pixels[(i * 4) + 1], pixels[(i * 4) + 2]) == (ink.R, ink.G, ink.B))];

    private static double Contrast(Color ink, byte[] behind, int[] letters) =>
        (Luminance(ink.R, ink.G, ink.B) + .05) / (letters.Max(i => Luminance(behind[i * 4], behind[(i * 4) + 1], behind[(i * 4) + 2])) + .05);

    private static double Luminance(byte r, byte g, byte b)
    {
        return (.2126 * Linear(r)) + (.7152 * Linear(g)) + (.0722 * Linear(b));

        static double Linear(byte channel) => channel / 255d is var c && c <= .04045 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4);
    }

    private static Control[] Layers(NightCrossing crossing) => [.. crossing.GetControl<Panel>("Scene").Children];

    private static void Point(Window window, Control picture, double x, double y)
    {
        window.MouseMove(picture.TranslatePoint(new Point(x * (picture.Bounds.Width - 1), y * picture.Bounds.Height), window)!.Value);
        TestFrames.Tick(120);
    }

    private static double At(Control layer, string axis = "X") => Math.Round(Convert.ToDouble(Presto.Get(layer, axis, withUnit: false)), 3);

    private static (double X, double Y) Angles(Control tilted) => (At(tilted, "RotateX"), At(tilted, "RotateY"));

    private static double Scale(Control layer) => Convert.ToDouble(PrestoAvalonia.Get(layer, "Scale"));
}
