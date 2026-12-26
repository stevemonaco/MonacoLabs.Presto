using System.Globalization;
using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using PrestoGallery.Pages;

namespace PrestoGallery.Tests;

/// <summary>The Timeline page's pause point at "flash" and its To flash button, read through the page's readout.</summary>
public sealed class TimelinePageTests
{
    private const double Flash = 2200;
    private const double End = 2800;

    [AvaloniaFact]
    public void PlayStopsAtTheFlashLabelAndPlayAgainContinuesPastIt()
    {
        var page = new TimelinePage();
        var window = SceneHarness.Show(page, 900, 1600);

        SceneHarness.Click(window, ButtonNamed(page, "Play"));
        TestFrames.Tick(180);
        Assert.Equal(Flash, Time(page));
        Assert.Contains("stopped at flash", Readout(page));

        SceneHarness.Click(window, ButtonNamed(page, "Play"));
        TestFrames.Tick(10);
        Assert.InRange(Time(page), Flash + 1, End);
        Assert.DoesNotContain("stopped at flash", Readout(page));

        TestFrames.Tick(40);
        Assert.Equal(End, Time(page));
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(0d)]
    [InlineData(1d)]
    public void ToFlashLandsOnTheFlashLabelFromEitherSide(double progress)
    {
        var page = new TimelinePage();
        var window = SceneHarness.Show(page, 900, 1600);
        page.GetControl<Slider>("ScrubSlider").Value = progress;
        Assert.Equal(progress * End, Time(page));

        SceneHarness.Click(window, ButtonNamed(page, "To flash"));
        TestFrames.Tick(10);
        var moving = Time(page);
        Assert.True(moving > 0 && moving < End && moving != Flash, $"the playhead is at {moving} ms 10 frames in");

        TestFrames.Tick(150);
        Assert.Equal(Flash, Time(page));
        Assert.DoesNotContain("stopped at flash", Readout(page));
        SceneHarness.Close(window);
    }

    private static string Readout(TimelinePage page) => page.GetControl<TextBlock>("ReadoutText").Text!;

    private static double Time(TimelinePage page) =>
        double.Parse(Regex.Match(Readout(page), @"^\s*(\d+) /").Groups[1].Value, CultureInfo.InvariantCulture);

    private static Button ButtonNamed(Control page, string content) =>
        page.GetLogicalDescendants().OfType<Button>().First(button => Equals(button.Content, content));
}
