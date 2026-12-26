using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using PrestoGallery.Showcase;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class KineticPosterPageTests
{
    private const int Width = 1400;

    private static readonly Color Paper = Color.Parse("#F2E8D5");

    private static readonly (string Name, string Text)[] Lines =
        [("Signal", "Signal"), ("Count", "B"), ("TheLine", "THE LINE"), ("Bends", "BENDS"), ("Breaks", "UNTIL IT BREAKS"), ("Noise", "NOISE")];

    private static readonly (string Label, string[] Lines)[] Acts =
        [("ink", ["Signal"]), ("count", ["Count"]), ("bend", ["TheLine", "Bends"]), ("break", ["Breaks"]), ("dust", ["Noise"]), ("melt", [])];

    public static TheoryData<string, bool> ActsInBothModes => new(Acts.SelectMany(act => new[] { (act.Label, false), (act.Label, true) }));

    [AvaloniaTheory]
    [InlineData(1400, 1000)]
    [InlineData(400, 850)]
    public void EveryLineIsDrawnWholeOnThePaper(double width, double height)
    {
        var (page, window, timeline) = Open(width, height);
        timeline.Seek(timeline.Duration);
        TestFrames.Tick();
        var poster = page.GetControl<Canvas>("Poster");
        var paper = new Rect(poster.Bounds.Size).TransformToAABB(poster.TransformToVisual(window)!.Value);

        Assert.All(Lines, line =>
        {
            var ink = InkBounds(page, line.Name, window);
            Assert.True(paper.Contains(ink), $"{line.Name} at {ink} leaves the paper at {paper}");
            Assert.True(Drawn(new Rect(ink.X, ink.Y, 3, ink.Height)), $"{line.Name} is cut off at its left");
            Assert.True(Drawn(new Rect(ink.Right - 3, ink.Y, 3, ink.Height)), $"{line.Name} is cut off at its right");
        });
        SceneHarness.Close(window);

        bool Drawn(Rect box) => SceneHarness.CountPixels(window, box, Paper) > 0;
    }

    [AvaloniaTheory]
    [InlineData(1400, 1000)]
    [InlineData(400, 850)]
    public void TheLinesShareTheirEdgesAndBaselines(double width, double height)
    {
        var (page, window, timeline) = Open(width, height);
        timeline.Seek(timeline.Duration);
        TestFrames.Tick();
        var tolerance = 2 * page.GetControl<Canvas>("Poster").TransformToVisual(window)!.Value.M11;

        AssertAligned(ink => ink.Left, "Signal", "Count", "Breaks", "Noise");
        AssertAligned(ink => ink.Right, "Signal", "TheLine", "Bends", "Breaks", "Noise");
        AssertAligned(ink => ink.Left, "TheLine", "Bends");
        AssertAligned(ink => ink.Bottom, "Count", "Bends");
        SceneHarness.Close(window);

        void AssertAligned(Func<Rect, double> edge, params string[] names)
        {
            var edges = names.Select(name => edge(InkBounds(page, name, window))).ToList();
            Assert.True(edges.Max() - edges.Min() <= tolerance, $"{string.Join(", ", names)} are at {string.Join(", ", edges)}");
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void EachActDrawsItsTextOverWhatTheOneBeforeLeft(bool reduce)
    {
        using var reduced = reduce ? ReducedMotion.On() : null;
        var (page, window, timeline) = Open(Width, 1000);
        double[] bounds = [.. Acts.Select(act => timeline.Labels[act.Label]), timeline.Duration];

        // Melt draws no text of its own.
        for (var i = 0; i < Acts.Length - 1; i++)
        {
            var end = Frame(window, timeline, bounds[i + 1]);
            var early = Frame(window, timeline, bounds[i] + 500);
            var start = Frame(window, timeline, bounds[i]);
            Assert.Equal(0, Changes(Frame(window, timeline, Math.Max(0, bounds[i] - 1)), start));
            Assert.True(Changes(start, early) > 1000, $"{Acts[i].Label} draws nothing half a second in");
            Assert.All(Acts[i].Lines, line => Assert.True(Changes(start, end, InkBounds(page, line, window)) > 1000, $"{line} is not drawn at the end of its act"));
        }
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ATimeReachedBackwardsDrawsWhatItDrewForwards(bool reduce)
    {
        using var reduced = reduce ? ReducedMotion.On() : null;
        var (_, window, timeline) = Open(Width, 1000);
        var times = Enumerable.Range(0, (int)(timeline.Duration / 190)).Select(i => i * 190d).Concat(timeline.Labels.Values).Append(timeline.Duration).Order().ToList();

        var forwards = times.ConvertAll(time => Frame(window, timeline, time));

        for (var i = times.Count - 1; i >= 0; i--)
        {
            var changes = Changes(forwards[i], Frame(window, timeline, times[i]));
            Assert.True(changes == 0, $"{times[i]} ms differs in {changes} color values on the way back");
        }
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheAmpersandSwapsBetweenTwoFramesThatDrawTheSame(bool reduce)
    {
        using var reduced = reduce ? ReducedMotion.On() : null;
        var (page, window, timeline) = Open(Width, 1000);
        var (eight, count) = (page.GetControl<TextBlock>("Eight"), page.GetControl<TextBlock>("Count"));
        var at = timeline.Labels["count"] + 1600;

        var drawn = Frame(window, timeline, at);
        Assert.Equal((1, 0), (eight.Opacity, count.Opacity));
        Assert.Equal(0, Changes(drawn, Frame(window, timeline, at + 1)));
        Assert.Equal((0, 1), (eight.Opacity, count.Opacity));
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void EachChipLandsOnItsActAndTheCaptionFollowsThePlayheadBothWays(bool reduce)
    {
        using var reduced = reduce ? ReducedMotion.On() : null;
        var (page, window, timeline) = Open(Width, 1400, controls: true);
        var caption = page.GetControl<TextBlock>("Caption");

        foreach (var (label, _) in Acts)
        {
            SceneHarness.Click(window, page.GetLogicalDescendants().OfType<Button>().Single(button => button.Tag as string == label));
            Assert.Equal(timeline.Labels[label], timeline.CurrentTime, 3);
            Assert.StartsWith(label, caption.Text, StringComparison.OrdinalIgnoreCase);
            if (timeline.CurrentTime == 0)
                continue;
            timeline.Seek(timeline.CurrentTime - 1);
            TestFrames.Tick();
            Assert.False(caption.Text!.StartsWith(label, StringComparison.OrdinalIgnoreCase));
        }

        timeline.Seek(timeline.Duration);
        page.GetControl<TransportBar>("Bar").GetControl<Slider>("Scrubber").Value = 0;
        TestFrames.Tick();
        Assert.StartsWith("Ink", caption.Text);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void PrintHidesTheControlsUntilAPressOnThePosterOrEscape()
    {
        var (page, window, timeline) = Open(Width, 1400, controls: true);
        var controls = page.GetControl<Control>("Controls");
        timeline.Seek(3000);

        Print();
        SceneHarness.Click(window, page.GetControl<Canvas>("Poster"));
        Assert.True(controls.IsVisible);
        Print();
        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        Assert.True(controls.IsVisible);
        Assert.Equal(3000, timeline.CurrentTime, 3);
        SceneHarness.Close(window);

        void Print()
        {
            SceneHarness.Click(window, page.GetControl<Button>("PrintButton"));
            Assert.False(controls.IsVisible);
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void BreaksAndNoiseGoAndComeBack(bool reduce)
    {
        using var reduced = reduce ? ReducedMotion.On() : null;
        var (page, window, timeline) = Open(Width, 1000);

        AssertGoes("Breaks", timeline.Labels["break"] + 550, timeline.Labels["break"] + 1150, timeline.Labels["dust"]);
        AssertGoes("Noise", timeline.Labels["dust"] + 500, timeline.Labels["dust"] + 1500, timeline.Labels["melt"]);
        SceneHarness.Close(window);

        void AssertGoes(string line, double before, double gone, double after)
        {
            var whole = Frame(window, timeline, before);
            Assert.True(Changes(whole, Frame(window, timeline, gone), InkBounds(page, line, window)) > 1000, $"{line} is not gone");
            Assert.Equal(0, Changes(whole, Frame(window, timeline, after)));
            Assert.Equal(1, page.GetControl<TextBlock>(line).Opacity);
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DustShowsParticlesOnlyWhenPlayed(bool reduce)
    {
        using var reduced = reduce ? ReducedMotion.On() : null;
        var (page, window, timeline) = Open(Width, 1000);
        var noise = page.GetControl<TextBlock>("Noise");
        var gone = Frame(window, timeline, timeline.Labels["dust"] + 1200);

        Frame(window, timeline, timeline.Labels["dust"] + 500);
        PlayTo(timeline.Labels["dust"] + 1200);
        Assert.Equal(0, noise.Opacity);
        Assert.Equal(reduce, SceneHarness.ParticleOverlays(page).Length == 0);
        Assert.Equal(reduce, Changes(gone, SceneHarness.Capture(window).Pixels) == 0);

        PlayTo(timeline.Labels["melt"]);
        Assert.Equal(1, noise.Opacity);
        SceneHarness.Close(window);

        void PlayTo(double time)
        {
            timeline.Play();
            while (timeline.CurrentTime < time)
                TestFrames.Tick();
            timeline.Pause();
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MeltDistortsThePosterAndGivesThePrintBack(bool reduce)
    {
        using var reduced = reduce ? ReducedMotion.On() : null;
        var (page, window, timeline) = Open(Width, 1000);
        var sheet = page.GetControl<Distort>("Sheet");

        var before = Frame(window, timeline, timeline.Labels["melt"]);
        Assert.Equal(0, sheet.Turbulence);
        Assert.Equal(reduce, Changes(before, Frame(window, timeline, (timeline.Labels["melt"] + timeline.Duration) / 2)) == 0);
        Assert.NotEqual(0, sheet.Turbulence);
        Assert.Equal(0, Changes(before, Frame(window, timeline, timeline.Duration)));
        Assert.Equal(0, sheet.Turbulence);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItEndsOnThePrintInPlainText(bool reduce)
    {
        using var reduced = reduce ? ReducedMotion.On() : null;
        var (page, window, timeline) = Open(Width, 1000);
        var end = Frame(window, timeline, timeline.Duration);
        var print = page.Content;
        window.Content = null;
        page.Content = null;
        page.GetControl<TextBlock>("Eight").IsVisible = false;
        page.GetControl<TextBlock>("Count").Text = "B";
        Assert.All(Lines, line => SceneHarness.AssertPlain(page.GetControl<TextBlock>(line.Name), line.Text));

        window.Content = print;
        TestFrames.Tick();

        // Outlines and text are antialiased differently along their edges; a missing line changes tens of thousands.
        Assert.InRange(Changes(end, SceneHarness.Capture(window).Pixels), 0, 2000);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [MemberData(nameof(ActsInBothModes))]
    public void LeavingMidActRevertsThePosterAndEmptiesTheAdornerAndOverlayLayers(string act, bool reduce)
    {
        using var reduced = reduce ? ReducedMotion.On() : null;
        var (page, window, timeline) = Open(Width, 1000);
        timeline.Seek(timeline.Labels[act] + 500);
        timeline.Play();
        TestFrames.Tick(20);
        var poster = AdornerLayer.GetAdornerLayer(page.GetControl<Canvas>("Poster"))!;
        var shell = AdornerLayer.GetAdornerLayer(page)!;
        Assert.NotSame(shell, poster);
        Assert.Equal(reduce, poster.Children.Count == 0);
        if (act == "dust" && !reduce)
            Assert.NotEmpty(SceneHarness.ParticleOverlays(page));

        window.Content = null;
        // The particle overlay stays for a second after its last particle.
        TestFrames.Tick(90);

        Assert.Empty(poster.Children);
        Assert.Empty(shell.Children);
        Assert.Empty(OverlayLayer.GetOverlayLayer(window)!.Children);
        Assert.All([("Eight", "8"), ("Count", "&"), .. Lines.Where(line => line.Name != "Count")], ((string Name, string Text) line) =>
        {
            var block = page.GetControl<TextBlock>(line.Name);
            SceneHarness.AssertPlain(block, line.Text);
            Assert.Equal(1, block.Opacity);
        });
        Assert.Equal(0, page.GetControl<Distort>("Sheet").Turbulence);
        SceneHarness.Close(window);
    }

    // Paused, so the only frames drawn are those a test seeks to; without its controls, which show the time, they differ by the poster alone.
    private static (KineticPosterPage Page, Window Window, Timeline Timeline) Open(double width, double height, bool controls = false)
    {
        var page = new KineticPosterPage();
        var window = SceneHarness.Show(page, width, height, frames: 2);
        page.GetControl<Control>("Controls").IsVisible = controls;
        var timeline = (Timeline)page.GetControl<TransportBar>("Bar").Timer!;
        timeline.Pause();
        return (page, window, timeline);
    }

    private static byte[] Frame(Window window, Timeline timeline, double time)
    {
        timeline.Seek(time);
        TestFrames.Tick();
        return SceneHarness.Capture(window).Pixels;
    }

    // Only the changed region is redrawn, which leaves faint seams along its edges, so a small difference is no change.
    private static int Changes(byte[] from, byte[] to, Rect? box = null)
    {
        var count = 0;
        for (var i = 0; i < from.Length; i++)
        {
            if (Math.Abs(from[i] - to[i]) > 96 && box?.Contains(new Point(i / 4 % Width, i / 4 / Width)) != false)
                count++;
        }
        return count;
    }

    private static Rect InkBounds(KineticPosterPage page, string name, Window window)
    {
        var block = page.GetControl<TextBlock>(name);
        var typeface = new Typeface(block.FontFamily, block.FontStyle, block.FontWeight, block.FontStretch);
        return PrestoAvalonia.TextOutline(Lines.Single(line => line.Name == name).Text, typeface, block.FontSize).Bounds.TransformToAABB(block.TransformToVisual(window)!.Value);
    }
}
