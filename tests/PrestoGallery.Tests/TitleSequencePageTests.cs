using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using PrestoGallery.Showcase.Pages;
using Path = Avalonia.Controls.Shapes.Path;

namespace PrestoGallery.Tests;

public sealed class TitleSequencePageTests
{
    [AvaloniaFact]
    public void CardsFlipInOnceWithoutEverDimmingAndStartHiddenAgainAfterARestart()
    {
        var page = new TitleSequencePage();
        var window = SceneHarness.Show(page, 1200, 900);
        var cards = page.GetControl<StackPanel>("Cards").Children;
        Assert.Equal(4, cards.Count);
        Assert.All(cards, card => Assert.Equal(0, card.Opacity));

        var timeline = Timeline(page);
        var previous = new double[cards.Count];
        for (var frame = 0; frame < 700 && !timeline.Completed; frame++)
        {
            TestFrames.Tick();
            for (var i = 0; i < cards.Count; i++)
            {
                Assert.True(
                    cards[i].Opacity >= previous[i],
                    $"card {i} dimmed from {previous[i]:0.000} to {cards[i].Opacity:0.000} at {timeline.CurrentTime:0} ms");
                previous[i] = cards[i].Opacity;
            }
        }
        Assert.True(timeline.Completed, "the sequence never finished");
        Assert.All(cards, card =>
        {
            Assert.Equal(1, card.Opacity, 3);
            Assert.Equal(0, Read(card, "RotateY"), 3);
            Assert.Equal(0, Read(card, "Y"), 3);
            Assert.Equal(14, Read(card, "BackdropBlur"), 3);
        });

        SceneHarness.Click(window, page.GetControl<Button>("ReplayButton"));
        TestFrames.Tick();
        Assert.All(cards, card => Assert.Equal(0, card.Opacity));

        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheTitleLandsUprightUnblurredAndUnwarpedAndIsHiddenAgainWhenSeekedToOpen()
    {
        var page = new TitleSequencePage();
        var window = SceneHarness.Show(page, 1200, 900);
        var headline = page.GetControl<TextBlock>("Headline");
        var pieces = headline.GetVisualDescendants().OfType<Path>().ToList();
        Assert.Equal("PRESTO".Length, pieces.Count);

        var timeline = Timeline(page);
        for (var frame = 0; frame < 700 && !timeline.Completed; frame++)
            TestFrames.Tick();
        Assert.True(timeline.Completed, "the sequence never finished");
        Assert.All(pieces, piece =>
        {
            Assert.Equal(1, piece.Opacity, 3);
            Assert.Equal(0, Read(piece, "RotateX"), 3);
            Assert.Equal(0, Read(piece, "Blur"), 3);
        });
        Assert.Equal(0, Read(headline, "Warp"), 3);
        var shine = page.GetControl<Shine>("TitleShine");
        Assert.NotNull(shine.Data);
        Assert.Equal(0, shine.Opacity, 3);

        timeline.Pause().Seek(0);
        Assert.All(pieces, piece => Assert.Equal(0, piece.Opacity));
        Assert.Equal(0, shine.Opacity, 3);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void SeekingToTheCardsLabelLandsOnItAfterTheSubtitleHasLanded()
    {
        var page = new TitleSequencePage();
        var window = SceneHarness.Show(page, 1200, 900, frames: 10);
        var timeline = Timeline(page);
        timeline.Pause();

        timeline.Seek(timeline.Labels["cards"]);

        Assert.Equal(timeline.Labels["cards"], timeline.CurrentTime, 3);
        Assert.Equal(1, page.GetControl<TextBlock>("Subtitle").Opacity, 3);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ScrubbingAFinishedSequenceBackToZeroResetsTheBarAndReplaysOnPlay()
    {
        var page = new TitleSequencePage();
        var window = SceneHarness.Show(page, 1200, 900, frames: 10);
        var timeline = Timeline(page);
        timeline.Seek(timeline.Duration);
        TestFrames.Tick();
        var scrubber = page.GetControl<Slider>("Scrubber");
        Assert.Equal(1, scrubber.Value, 3);
        Assert.Equal("Play", page.GetControl<Button>("PlayPauseButton").Content);

        scrubber.Value = 0;

        Assert.Equal(0, timeline.CurrentTime, 3);
        Assert.StartsWith("0.0 s / ", page.GetControl<TextBlock>("TimeText").Text);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void UnderReducedMotionTheSequenceLandsOnItsFinalFrameUntilReplayed()
    {
        using var reduced = ReducedMotion.On();
        var page = new TitleSequencePage();
        var window = SceneHarness.Show(page, 1200, 900, frames: 2);
        var cards = page.GetControl<StackPanel>("Cards").Children;
        var frame = page.GetControl<Path>("OuterFrame");
        var pieces = page.GetControl<TextBlock>("Headline").GetVisualDescendants().OfType<Path>().ToList();
        var scale = Read(frame, "Scale");

        TestFrames.Tick(60);

        Assert.True(Timeline(page).Completed);
        Assert.All(cards, card => Assert.Equal(1, card.Opacity, 3));
        Assert.All(pieces, piece =>
        {
            Assert.Equal(1, piece.Opacity, 3);
            Assert.Equal(0, Read(piece, "RotateX"), 3);
        });
        Assert.Equal(scale, Read(frame, "Scale"));
        Assert.Equal(1, page.GetControl<FilteredImage>("BackdropArt").Brightness, 3);

        Timeline(page).Restart();
        TestFrames.Tick();
        Assert.False(Timeline(page).Completed);
        Assert.All(cards, card => Assert.Equal(0, card.Opacity));
        Assert.All(pieces, piece => Assert.Equal(0, piece.Opacity));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void UnderTheSoftwareRendererTheSequencePlaysThroughWithoutItsShaders()
    {
        var shaded = new TitleSequencePage();
        Assert.NotNull(shaded.GetControl<ShaderCanvas>("Backdrop").ShaderEffect);
        Assert.NotNull(shaded.GetControl<Shine>("TitleShine").ShaderEffect);

        App.Launch = new LaunchOptions(SoftwareRendering: true);
        try
        {
            var page = new TitleSequencePage();
            var window = SceneHarness.Show(page, 1200, 900);
            Assert.Null(page.GetControl<ShaderCanvas>("Backdrop").ShaderEffect);
            Assert.Null(page.GetControl<Shine>("TitleShine").ShaderEffect);

            var timeline = Timeline(page);
            for (var frame = 0; frame < 700 && !timeline.Completed; frame++)
                TestFrames.Tick();

            Assert.True(timeline.Completed, "the sequence never finished");
            Assert.All(page.GetControl<StackPanel>("Cards").Children, card => Assert.Equal(1, card.Opacity, 3));
            SceneHarness.Close(window);
        }
        finally
        {
            App.Launch = new LaunchOptions();
        }
    }

    [AvaloniaFact]
    public void ReversedFromItsEndTheCardsAreHiddenBeforeTheirLabel()
    {
        var page = new TitleSequencePage();
        var window = SceneHarness.Show(page, 1200, 900);
        var cards = page.GetControl<StackPanel>("Cards").Children;
        for (var frame = 0; frame < 700 && !Timeline(page).Completed; frame++)
            TestFrames.Tick();
        var timeline = Timeline(page);
        Assert.True(timeline.Completed);

        timeline.Reverse();
        while (timeline.IterationCurrentTime >= timeline.Labels["cards"])
            TestFrames.Tick();

        Assert.All(cards, card => Assert.Equal(0, card.Opacity));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AtTheIgniteLabelTheCometHasLandedOnTheKeyframesTopAndItsTrailIsErased()
    {
        var page = new TitleSequencePage();
        var window = SceneHarness.Show(page, 1200, 900, frames: 10);
        var timeline = Timeline(page);
        timeline.Pause().Seek(timeline.Labels["ignite"]);

        var camera = page.GetControl<Panel>("Camera");
        var comet = page.GetControl<Ellipse>("Comet");
        var landed = comet.TranslatePoint(new Point(comet.Bounds.Width / 2, comet.Bounds.Height / 2), camera)!.Value;
        var start = page.GetControl<Path>("Monogram").TranslatePoint(new Point(64, 26), camera)!.Value;
        Assert.True(Point.Distance(landed, start) < 1.5, $"the comet landed at {landed}, the monogram starts at {start}");
        Assert.Equal([1, 1], (double[])PrestoAvalonia.Get(page.GetControl<Path>("Trail"), "Draw")!);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheSquircleFramePulseSettlesBackOntoItsAdditiveBreath()
    {
        var page = new TitleSequencePage();
        var window = SceneHarness.Show(page, 1200, 900);
        var timeline = Timeline(page);
        var outer = page.GetControl<Path>("OuterFrame");
        while (timeline.CurrentTime < timeline.Labels["morph"] + 460)
            TestFrames.Tick();
        var peak = Read(outer, "Scale");
        Assert.True(peak > 1.15, $"expected pulse above 1.15, got {peak}");

        while (!timeline.Completed)
            TestFrames.Tick();
        Assert.Equal(1, Read(outer, "Scale"), 3);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void SeekingBackThroughTheSameTimesWritesTheSameStateAsSeekingForward()
    {
        var page = new TitleSequencePage();
        var window = SceneHarness.Show(page, 1200, 900, frames: 10);
        var timeline = Timeline(page);
        timeline.Pause();
        var headline = page.GetControl<TextBlock>("Headline");
        var pieces = headline.GetVisualDescendants().OfType<Path>().ToList();
        var shine = page.GetControl<Shine>("TitleShine");
        var art = page.GetControl<FilteredImage>("BackdropArt");
        var badge = page.GetControl<Border>("BadgeSurface");
        var topStreak = page.GetControl<Path>("TopStreak");
        var bottomStreak = page.GetControl<Path>("BottomStreak");
        var cards = page.GetControl<StackPanel>("Cards").Children;
        var frames = new[] { page.GetControl<Path>("OuterFrame"), page.GetControl<Path>("InnerFrame") };
        var times = timeline.Labels.Values
            .SelectMany(label => new[] { label, label + 150, label + 400 })
            .Append(timeline.IterationDuration)
            .Where(time => time <= timeline.IterationDuration)
            .Distinct()
            .Order()
            .ToList();

        var forward = times.Select(Sample).ToList();
        var backward = Enumerable.Reverse(times).Select(Sample).Reverse().ToList();

        for (var t = 0; t < times.Count; t++)
        {
            for (var v = 0; v < forward[t].Count; v++)
            {
                Assert.True(
                    Math.Abs(forward[t][v] - backward[t][v]) < 1e-6,
                    $"value {v} at {times[t]:0} ms was {forward[t][v]} forward and {backward[t][v]} backward");
            }
        }

        SceneHarness.Close(window);

        List<double> Sample(double time)
        {
            timeline.Seek(time);
            var values = new List<double>
            {
                Read(headline, "Warp"), art.Brightness, art.Saturate, shine.Position, shine.Opacity,
                badge.Opacity, Read(badge, "Scale"), topStreak.Opacity, Read(topStreak, "X"), bottomStreak.Opacity, Read(bottomStreak, "X"),
            };
            foreach (var piece in pieces)
                values.AddRange([piece.Opacity, Read(piece, "RotateX"), Read(piece, "Blur")]);
            foreach (var card in cards)
                values.AddRange([card.Opacity, Read(card, "RotateY"), Read(card, "Y"), Read(card, "BackdropBlur")]);
            foreach (var frame in frames)
                values.Add(Read(frame, "Scale"));
            return values;
        }
    }

    private static double Read(Visual visual, string property) => Convert.ToDouble(Presto.Get(visual, property, withUnit: false));

    private static Timeline Timeline(TitleSequencePage page) => page.Sequence!;
}
