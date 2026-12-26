using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class LiquidPageTests
{
    [AvaloniaFact]
    public void ThePillSettlesOnTheClickedTabsSlot()
    {
        var page = new LiquidPage();
        var window = SceneHarness.Show(page, 712, 440);
        var pill = page.GetControl<Border>("Pill");

        SceneHarness.Click(window, Tab(page, 4));
        TestFrames.Tick(60);

        Assert.Equal(4 * 60 + 6, Canvas.GetLeft(pill), 1);
        Assert.Equal(48, pill.Width, 1);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ThePillStretchesWhileItTravels()
    {
        var page = new LiquidPage();
        var window = SceneHarness.Show(page, 712, 440);
        var pill = page.GetControl<Border>("Pill");
        var rest = pill.Width;

        SceneHarness.Click(window, Tab(page, 4));
        TestFrames.Tick(5);

        Assert.True(pill.Width > rest + 20, $"width {pill.Width} at rest {rest}");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheHazeRisesAndAClickDropsARingThatSpreadsFromThePointAndFades()
    {
        var page = new LiquidPage();
        var window = SceneHarness.Show(page, 712, 900);
        var haze = page.GetControl<Distort>("Haze");
        var effect = haze.ShaderEffect!;
        TestFrames.Tick(10);
        Assert.True(effect["time"] > 0, "the haze is still");

        Drop(window, haze, new Point(80, 60));
        TestFrames.Tick(3);
        var center = Assert.IsType<Point>(Presto.Get(effect, "ringCenter"));
        Assert.Equal(80, center.X, 0.5);
        Assert.Equal(60, center.Y, 0.5);
        var (radius, strength) = (effect["ringRadius"], effect["ringStrength"]);

        TestFrames.Tick(20);
        Assert.True(effect["ringRadius"] > radius + 30, $"radius {effect["ringRadius"]} from {radius}");
        Assert.True(effect["ringStrength"] < strength, $"strength {effect["ringStrength"]} from {strength}");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void WithReducedMotionTheHazeHoldsStillAndARingOnlyFadesInPlace()
    {
        using var reduced = ReducedMotion.On();
        var page = new LiquidPage();
        var window = SceneHarness.Show(page, 712, 900);
        var haze = page.GetControl<Distort>("Haze");
        var effect = haze.ShaderEffect!;
        TestFrames.Tick(10);
        Assert.Equal(0, effect["time"]);

        Drop(window, haze, new Point(200, 90));
        TestFrames.Tick(5);
        Assert.Equal(36, effect["ringRadius"], 0.01);
        Assert.InRange(effect["ringStrength"], 0.01, 0.6);

        TestFrames.Tick(30);
        Assert.Equal(36, effect["ringRadius"], 0.01);
        Assert.Equal(0, effect["ringStrength"], 0.01);
        SceneHarness.Close(window);
    }

    private static void Drop(Window window, Distort haze, Point at)
    {
        var point = haze.TranslatePoint(at, window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
    }

    private static Button Tab(LiquidPage page, int index) => (Button)page.GetControl<StackPanel>("Tabs").Children[index];
}
