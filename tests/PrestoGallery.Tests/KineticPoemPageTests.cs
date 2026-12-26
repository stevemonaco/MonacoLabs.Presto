using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Text;
using PrestoGallery.Showcase;
using PrestoGallery.Showcase.Pages;
using Path = Avalonia.Controls.Shapes.Path;

namespace PrestoGallery.Tests;

public sealed class KineticPoemPageTests
{
    private static readonly string[] Phrases = ["Feel", "Stretch", "Ride", "Fall", "Break", "Melt", "Again"];

    [AvaloniaFact]
    public void EachSeekButtonShowsItsPhraseAndHidesTheOthers()
    {
        var page = new KineticPoemPage();
        var window = SceneHarness.Show(page, 1000, 900, frames: 2);
        var timeline = Timeline(page);
        timeline.Pause();

        for (var p = 0; p < Phrases.Length; p++)
        {
            var label = Phrases[p].ToLowerInvariant();
            SceneHarness.Click(window, page.GetLogicalDescendants().OfType<Button>().Single(button => button.Tag as string == label));
            Assert.Equal(timeline.Labels[label], timeline.CurrentTime, 3);
            timeline.Seek(timeline.Labels[label] + 1000);
            for (var other = 0; other < Phrases.Length; other++)
            {
                var pieces = Pieces(page, Phrases[other]);
                if (other == p)
                    Assert.Contains(pieces, piece => Shown(piece) > .5);
                else
                    Assert.All(pieces, piece => Assert.Equal(0, Shown(piece), 3));
            }
        }
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void EveryLaterPhraseIsHiddenOnTheFirstFrame()
    {
        var page = new KineticPoemPage();
        var window = SceneHarness.Show(page, 1000, 900);

        Assert.All(Phrases.Skip(1), phrase => Assert.All(Pieces(page, phrase), piece => Assert.Equal(0, Shown(piece), 3)));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ReversedFromItsEndEveryPieceReturnsToItsStartValues()
    {
        var page = new KineticPoemPage();
        var window = SceneHarness.Show(page, 1000, 900, frames: 2);
        var timeline = Timeline(page);
        timeline.Pause().Seek(0);
        var pieces = Phrases.SelectMany(phrase => Pieces(page, phrase)).ToList();
        var start = pieces.Select(StartValues).ToList();

        timeline.Seek(timeline.Duration);
        timeline.Reverse();
        for (var frame = 0; frame < 1000 && timeline.IterationCurrentTime > 0; frame++)
            TestFrames.Tick();

        Assert.Equal(0, timeline.IterationCurrentTime, 3);
        Assert.Equal(string.Join("\n", start), string.Join("\n", pieces.Select(StartValues)));
        SceneHarness.Close(window);

        static string StartValues(Control piece) =>
            piece is Path path ? $"{Snapshot(path)} {string.Join(" ", (double[])Presto.Get(path, "Draw")!)} {path.StrokeThickness} {path.Fill}" : $"{Snapshot(piece)}";
    }

    [AvaloniaFact]
    public void UnderReducedMotionOnlyOpacityChangesWhilePlaying()
    {
        using var reduced = ReducedMotion.On();
        var page = new KineticPoemPage();
        var window = SceneHarness.Show(page, 1000, 900, frames: 2);
        var timeline = Timeline(page);
        var watched = Phrases.SelectMany(phrase => Pieces(page, phrase)).Append(page.GetControl<Control>("BeatDot")).ToList();
        var shown = new HashSet<Control>();

        for (var frame = 0; frame < 900 && !timeline.Completed; frame++)
        {
            TestFrames.Tick();
            foreach (var control in watched)
            {
                var s = Snapshot(control);
                Assert.Equal((0d, 0d, 1d, 0d), (s.X, s.Y, s.Scale, s.Rotate));
                if (Shown(control) > .5)
                    shown.Add(control);
            }
        }

        Assert.True(timeline.Completed, "the poem never finished");
        Assert.All(Phrases, phrase => Assert.Contains(Pieces(page, phrase), shown.Contains));
        Assert.Contains(page.GetControl<TextBlock>("Broken"), shown);
        Assert.Empty(Shards(page));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void UnderReducedMotionEveryPhraseIsGoneByTheNextOnesBeatAtAnyDuration()
    {
        using var reduced = ReducedMotion.On();
        // A page opened well after the app started, as in the gallery: a timeline's offset is the engine time it was made at.
        Presto.Engine.Step(30000);
        var page = new KineticPoemPage();
        var window = SceneHarness.Show(page, 1000, 900, frames: 2);
        var timeline = Timeline(page);
        var slider = page.GetControl<TransportBar>("Bar").GetControl<Slider>("StretchSlider");
        timeline.Pause();

        for (var step = 1; step <= 50; step++)
        {
            slider.Value = 1 + (step * .02);
            AssertEachPhraseAlone(slider.Value);
        }
        slider.Value = .5;
        AssertEachPhraseAlone(.5);
        SceneHarness.Close(window);

        void AssertEachPhraseAlone(double factor)
        {
            for (var p = 0; p < Phrases.Length; p++)
            {
                timeline.Seek(timeline.Labels[Phrases[p].ToLowerInvariant()] + 1000 * factor);
                for (var other = 0; other < Phrases.Length; other++)
                {
                    var pieces = Pieces(page, Phrases[other]);
                    if (other == p)
                        Assert.Contains(pieces, piece => Shown(piece) > .5);
                    else
                        Assert.All(pieces, piece => Assert.True(Shown(piece) < .001, $"{Phrases[other]} shows at {Phrases[p]}'s beat at {factor:0.00}x"));
                }
            }
        }
    }

    [AvaloniaFact]
    public void BreakShattersIntoVectorShardsOnTheBeatAndASeekBackBeforeItRestoresTheWord()
    {
        var page = new KineticPoemPage();
        var window = SceneHarness.Show(page, 1000, 900, frames: 2);
        var timeline = Timeline(page);
        var word = Letters(page.GetControl<TextBlock>("Break"));
        var copy = page.GetControl<TextBlock>("Broken");
        var shards = Shards(page);
        Assert.All(word, piece => Assert.IsType<Path>(piece));
        Assert.True(shards.Count >= 5 * 8, $"only {shards.Count} shards for BREAK");

        timeline.Pause().Seek(timeline.Labels["break"] + 1560);
        var flying = shards.Select(Snapshot).ToList();
        Assert.All(word.Append(copy), piece => Assert.Equal(0, Shown(piece), 3));
        Assert.Contains(shards, shard => Shown(shard) > .1 && Snapshot(shard) is var at && Math.Abs(at.X) + Math.Abs(at.Y) > 20);

        timeline.Seek(timeline.Labels["break"] + 1000);
        Assert.All(word, piece => Assert.Equal(1, Shown(piece), 3));
        Assert.All(shards.Append(copy), piece => Assert.Equal(0, Shown(piece), 3));

        timeline.Seek(timeline.Labels["break"] + 1560);
        Assert.Equal(string.Join("\n", flying), string.Join("\n", shards.Select(Snapshot)));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void LeavingMidShatterLeavesNothingInTheAdornerOrOverlayLayers()
    {
        var page = new KineticPoemPage();
        var window = SceneHarness.Show(page, 1000, 900, frames: 2);
        var timeline = Timeline(page);
        timeline.Pause().Seek(timeline.Labels["break"] + 1560);
        var stage = AdornerLayer.GetAdornerLayer(page.GetControl<TextBlock>("Broken"))!;
        var adorners = AdornerLayer.GetAdornerLayer(page)!;
        Assert.NotEmpty(stage.Children);

        window.Content = null;
        TestFrames.Tick();

        Assert.Empty(stage.Children);
        Assert.Empty(adorners.Children);
        Assert.Empty(OverlayLayer.GetOverlayLayer(window)!.Children);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheMeltPhraseDripsDownwardsMidPhraseAndStraightensWhenSeekedBack()
    {
        var page = new KineticPoemPage();
        var window = SceneHarness.Show(page, 1000, 900, frames: 2);
        var timeline = Timeline(page);
        var melt = Pieces(page, "Melt").Cast<Path>().ToList();

        double Bottom()
        {
            TestFrames.Tick();
            return melt.Max(piece => piece.Data!.Bounds.Bottom);
        }

        timeline.Pause().Seek(timeline.Labels["melt"] + 500);
        var straight = Bottom();
        timeline.Seek(timeline.Labels["melt"] + 1500);
        Assert.True(Bottom() > straight + 50, "the melt phrase did not drip");

        timeline.Seek(timeline.Labels["melt"] + 500);
        Assert.Equal(straight, Bottom(), 3);
        SceneHarness.Close(window);
    }

    private static List<Control> Shards(KineticPoemPage page) =>
        [.. AdornerLayer.GetAdornerLayer(page.GetControl<TextBlock>("Broken"))!.GetVisualDescendants().OfType<Path>()];

    private static double Shown(Control piece) => piece.GetSelfAndVisualAncestors().Aggregate(1d, (opacity, visual) => opacity * visual.Opacity);

    private static (double X, double Y, double Scale, double Rotate, double Opacity) Snapshot(Control piece)
    {
        double Read(string property) => Math.Round(Convert.ToDouble(Presto.Get(piece, property, withUnit: false)), 3);
        return (Read("X"), Read("Y"), Read("Scale"), Read("Rotate"), Math.Round(piece.Opacity, 3));
    }

    private static List<Control> Pieces(KineticPoemPage page, string phrase) =>
        phrase == "Break"
            ? [.. Letters(page.GetControl<TextBlock>("Break")), page.GetControl<TextBlock>("Broken"), .. Shards(page)]
            : Letters(page.GetControl<TextBlock>(phrase));

    // A phrase that reduced motion leaves whole is its own only piece.
    private static List<Control> Letters(TextBlock phrase)
    {
        var pieces = phrase.GetVisualDescendants().OfType<Control>()
            .Where(piece => piece is Path || (piece is TextPiece text && !string.IsNullOrWhiteSpace(text.Text))).ToList();
        return pieces.Count > 0 ? pieces : [phrase];
    }

    private static Timeline Timeline(KineticPoemPage page) =>
        (Timeline)page.GetControl<TransportBar>("Bar").Timer!;
}
