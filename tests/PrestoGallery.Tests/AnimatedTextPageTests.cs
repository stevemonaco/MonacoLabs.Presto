using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using PrestoGallery.Pages;
using PrestoGallery.Showcase;

namespace PrestoGallery.Tests;

public sealed class AnimatedTextPageTests
{
    [AvaloniaTheory]
    [InlineData("GlyphWave", "GlyphCost")]
    [InlineData("GlyphReveal", "GlyphCost")]
    [InlineData("SplitWave", "SplitCost")]
    [InlineData("SplitReveal", "SplitCost")]
    public void EachSidePlaysItsMotionsShowsItsFrameTimeAndComesToRest(string button, string cost)
    {
        var page = new AnimatedTextPage();
        var window = SceneHarness.Show(page, 1100, 1000);
        string[] readouts = ["GlyphCost", "SplitCost"];
        page.GetControl<ToggleSwitch>("RenderThread").IsChecked = false;

        SceneHarness.Click(window, page.GetControl<Button>(button));
        var played = page.Playing!.UIThread!;
        var pieces = played.Targets;
        Assert.True(pieces.Count > 1600, $"only {pieces.Count} pieces play");
        TestFrames.Tick(70);

        Assert.Contains(pieces, piece => Y(piece) != 0);
        Assert.All(readouts, name => Assert.Equal(name == cost, page.GetControl<TextBlock>(name).Text?.StartsWith("UI thread ") == true));
        TestFrames.Tick(900);

        Assert.True(played.Completed, "the motion never ended");
        Assert.All(pieces, piece => Assert.Equal((0, 1), (Y(piece), Convert.ToDouble(Presto.Get(piece, "Opacity")))));
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData("GlyphWave")]
    [InlineData("SplitWave")]
    public void TheWaveGoesOnOverThePiecesAResizeMakes(string button)
    {
        var page = new AnimatedTextPage();
        var window = SceneHarness.Show(page, 1100, 1000);
        page.GetControl<ToggleSwitch>("RenderThread").IsChecked = false;
        SceneHarness.Click(window, page.GetControl<Button>(button));
        var played = page.Playing!.UIThread!;
        TestFrames.Tick(70);
        var reached = played.CurrentTime;

        window.Width = 900;
        TestFrames.Tick(20);

        var playing = page.Playing!.UIThread!;
        Assert.NotSame(played, playing);
        Assert.True(playing.CurrentTime > reached, $"started again at {playing.CurrentTime} ms after {reached} ms");
        Assert.Contains(playing.Targets, piece => Y(piece) != 0);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheWavePlaysOnTheRenderThreadUntilTheSwitchMovesIt()
    {
        var page = new AnimatedTextPage();
        var window = SceneHarness.Show(page, 1100, 1000);
        var renderThread = page.GetControl<ToggleSwitch>("RenderThread");
        var paragraph = page.GetControl<AnimatedText>("GlyphParagraph");
        SceneHarness.Click(window, page.GetControl<Button>("GlyphWave"));
        Assert.True(page.Playing!.OnCompositor);
        TestFrames.Tick(20);
        var drawn = Drawn(paragraph, window);
        TestFrames.Tick(20);

        Assert.NotEqual(drawn, Drawn(paragraph, window));

        renderThread.IsChecked = false;
        Assert.False(page.Playing.OnCompositor);
        renderThread.IsChecked = true;
        Assert.True(page.Playing.OnCompositor);

        SceneHarness.Click(window, page.GetControl<Button>("SplitWave"));
        Assert.All(paragraph.Glyphs, glyph => Assert.Equal(0, Y(glyph)));
        var split = page.Playing;
        renderThread.IsChecked = false;
        Assert.Same(split, page.Playing);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheCodeShowsWhatEachSideRan()
    {
        var page = new AnimatedTextPage();
        var code = page.GetControl<CodeTabs>("Code");

        Assert.Equal(Snippets.AnimatedTextMarkup, code.Xaml);
        Assert.All(
            new[] { Snippets.AnimatedTextMotions, Snippets.AnimatedTextSplit, Snippets.AnimatedTextPlay },
            snippet => Assert.Contains(snippet, code.CSharp));
    }

    // The first lines of both paragraphs, of which only the one given moves.
    private static byte[] Drawn(AnimatedText paragraph, Window window)
    {
        var (pixels, stride) = SceneHarness.Capture(window);
        var top = (int)SceneHarness.Slot(paragraph, window).Y;
        return pixels[(top * stride)..((top + 100) * stride)];
    }

    private static double Y(object piece) => Convert.ToDouble(Presto.Get(piece, "Y", withUnit: false));
}
