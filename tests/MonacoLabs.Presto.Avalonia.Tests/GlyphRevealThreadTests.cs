using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Logging;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="PrestoAvalonia.ThreadProperty"/> on an <see cref="AnimatedText"/>: its reveals and effects on the render thread, drawn against the same on the UI thread.</summary>
public sealed class GlyphRevealThreadTests : CompositorTestBase
{
    private static readonly AnimationBuilder Rise = Linear(320).Opacity(from: 0).Y(from: 20).Delay(Presto.Stagger(32));
    private static readonly AnimationBuilder Sink = Linear(320).Opacity(to: 0).Y(to: 20).Delay(Presto.Stagger(32));

    private static AnimationBuilder Linear(double duration) => Presto.Build().Duration(duration).Ease("linear");

    private static AnimatedText Text(AnimationThread thread, TextPieces pieces = TextPieces.Chars, string text = "FOFO FOFO") => new()
    {
        Text = text, FontFamily = Inter, FontSize = 40, Foreground = Brushes.Black, TextWrapping = TextWrapping.Wrap,
        [TextReveal.PiecesProperty] = pieces, [PrestoAvalonia.ThreadProperty] = thread,
    };

    // Takes back the 12 ms a UI-thread animation starts ahead, so the threads start alike.
    private static void Commit(AnimatedText text)
    {
        Tick();
        foreach (var animation in text.Glyphs.Concat(text.Words).Concat(text.Lines).SelectMany(piece => Presto.GetAnimations(piece)).Distinct())
            animation.ResetTime();
    }

    private static GlyphTracks? OnCompositor(GlyphPiece piece) =>
        GlyphPiece.Slots.Select(piece.HolderOf).FirstOrDefault(track => track is { OnUIThread: false })?.Tracks;

    private static double Value(GlyphPiece piece, string member) => Convert.ToDouble(Presto.Get(piece, member));

    private static (double X, double Y, double Opacity) StandOf(GlyphPiece piece) => (Value(piece, "X"), Value(piece, "Y"), Value(piece, "Opacity"));

    private void AssertAtRest(AnimatedText text)
    {
        Run(2);
        Assert.Equal(1, text.Opacity);
        Assert.False(text.MasksLines);
        Assert.All(text.Glyphs.Concat(text.Words).Concat(text.Lines), piece =>
        {
            Assert.Null(OnCompositor(piece));
            Assert.Equal((0, 0, 1), StandOf(piece));
            Assert.Equal(new Vector3D(0, 0, 0), piece.Visual!.Translation);
            Assert.Equal(1, piece.Visual.Opacity);
        });
        Assert.Null(Presto.Engine._head);
    }

    private List<byte[]> Play(AnimationThread thread, int frames, Action<AnimatedText, int> act, TextPieces pieces = TextPieces.Chars)
    {
        var text = Text(thread, pieces);
        ShowWhite(text);
        var drawn = new List<byte[]>();
        for (var frame = 0; frame < frames; frame++)
        {
            act(text, frame);
            Run(1);
            drawn.Add(Capture(text));
        }
        AssertAtRest(text);
        return drawn;
    }

    private void AssertDrawsAsOnTheUIThread(int frames, Action<AnimatedText, int> act, TextPieces pieces = TextPieces.Chars)
    {
        var expected = Play(AnimationThread.UIThread, frames, act, pieces);
        Assert.True(expected.Max(frame => Difference(expected[^1], frame)) > 1, "nothing shows");
        foreach (var thread in (AnimationThread[])[AnimationThread.PreferCompositor, AnimationThread.Compositor])
        {
            var drawn = Play(thread, frames, act, pieces);
            for (var frame = 0; frame < frames; frame++)
            {
                var difference = Difference(expected[frame], drawn[frame]);
                Assert.True(difference <= .4, $"{thread}: frame {frame} differs by {difference:0.###}");
            }
        }
    }

    private static void Attach(AnimatedText text)
    {
        var panel = (Panel)text.Parent!;
        panel.Children.Remove(text);
        panel.Children.Add(text);
        Commit(text);
    }

    private static void Start(AnimatedText text, string trigger)
    {
        switch (trigger)
        {
            case "Enter":
                Presence.SetEnter(text, Rise);
                Attach(text);
                break;
            case "OnAttached":
                Animate.SetOnAttached(text, Rise.OnComplete(_ => Dispatcher.UIThread.Post(() => Animate.SetOnAttached(text, null))));
                break;
            case "OnTapped":
                Animate.SetOnTapped(text, Rise);
                Press(WindowOf(text), new Point(10, 10));
                break;
            default:
                Presence.SetExit(text, Sink);
                Presence.SetHideMode(text, PresenceHideMode.Hold);
                text.IsVisible = false;
                break;
        }
        Commit(text);
        Assert.All(text.Glyphs, glyph => Assert.Equal(PrestoAvalonia.GetThread(text) != AnimationThread.UIThread, OnCompositor(glyph) is not null));
    }

    [AvaloniaTheory]
    [InlineData("Enter")]
    [InlineData("OnAttached")]
    [InlineData("OnTapped")]
    [InlineData("Exit")]
    public void ARevealPlaysOnTheThreadItsControlAsksForAndDrawsAsOnTheUIThread(string trigger) =>
        AssertDrawsAsOnTheUIThread(45, (text, frame) =>
        {
            if (frame == 0)
                Start(text, trigger);
            if (frame == 10)
                Assert.InRange(Value(text.Glyphs[0], "Opacity"), .4, .6);
            if (frame == 44)
                Assert.Equal(trigger != "Exit", text.IsVisible);
        });

    [AvaloniaFact]
    public void AMaskedLineRevealDrawsAsOnTheUIThread() =>
        AssertDrawsAsOnTheUIThread(40, (text, frame) =>
        {
            if (frame != 0)
                return;
            TextReveal.SetMask(text, true);
            Animate.SetOnTapped(text, Linear(320).Y(from: 48).Delay(Presto.Stagger(64)));
            Press(WindowOf(text), new Point(10, 10));
            Commit(text);
            Assert.True(text.MasksLines);
        }, TextPieces.Lines);

    [AvaloniaFact]
    public void ARevealGoesOnThroughAFreeze()
    {
        var drawn = new List<byte[]>();
        foreach (var freeze in (bool[])[false, true])
        {
            var text = Text(AnimationThread.PreferCompositor);
            ShowWhite(text);
            Start(text, "Enter");
            Run(5);
            if (freeze)
                TickFor(240);
            else
                Run(15);
            drawn.Add(Capture(text));
            if (freeze)
                Frames.Advance(240);
            Run(5);
            drawn.Add(Capture(text));
            Run(30);
            AssertAtRest(text);
        }

        Assert.NotEqual(drawn[0], drawn[1]);
        Assert.Equal(drawn[0], drawn[2]);
        Assert.Equal(drawn[1], drawn[3]);
    }

    [AvaloniaTheory]
    [InlineData("reveal", "width")]
    [InlineData("reveal", "text")]
    [InlineData("reveal", "font")]
    [InlineData("effect", "width")]
    [InlineData("effect", "text")]
    [InlineData("loop", "width")]
    [InlineData("loop", "text")]
    public void NewGlyphsGoOnAtTheTimeTheOldOnesHadReached(string kind, string change)
    {
        var drawn = new List<byte[]>();
        foreach (var thread in (AnimationThread[])[AnimationThread.UIThread, AnimationThread.PreferCompositor])
        {
            var text = Text(thread);
            ShowWhite(text);
            var fade = Linear(640).Opacity(from: 0).Delay(Presto.Stagger(32));
            if (kind == "reveal")
                Animate.SetOnAttached(text, fade);
            else
                text.AddEffect(control => PrestoAvalonia.Animate(control.Glyphs, kind == "loop" ? fade.Loop().Alternate() : fade, thread));
            Commit(text);
            var old = text.Glyphs;
            Run(15);

            if (change == "text")
            {
                text.Text = "OFOF OF";
            }
            else if (change == "font")
            {
                text.FontSize = 38;
            }
            else
            {
                // One pass after another, as a window being dragged lays out: one line, then two, which the next frame cuts.
                for (var width = 260; width > 120; width -= 60)
                {
                    text.Width = width;
                    WindowOf(text).UpdateLayout();
                }
            }
            Commit(text);

            Assert.NotSame(old, text.Glyphs);
            Assert.Equal(thread != AnimationThread.UIThread, OnCompositor(text.Glyphs[0]) is not null);
            AssertWave(240);
            Run(5);
            AssertWave(320);
            drawn.Add(Capture(text));
            if (kind == "reveal")
            {
                Run(45);
                AssertAtRest(text);
            }

            void AssertWave(double time) => Assert.All(text.Glyphs, glyph => Assert.Equal(Math.Clamp((time - (32 * glyph.Index)) / 640, 0, 1), Value(glyph, "Opacity"), .03));
        }
        Assert.InRange(Difference(drawn[0], drawn[1]), 0, .4);
    }

    public static TheoryData<string, AnimationThread> Waves()
    {
        var waves = new TheoryData<string, AnimationThread>();
        foreach (var wave in (string[])["X", "Y", "Rotate", "Opacity", "X Y Opacity"])
        {
            foreach (var thread in Enum.GetValues<AnimationThread>())
            {
                // Forced on the render thread, an X wave takes the whole position over, so the rise stops where it was.
                if (wave != "X" || thread != AnimationThread.Compositor)
                    waves.Add(wave, thread);
            }
        }
        return waves;
    }

    [AvaloniaTheory]
    [MemberData(nameof(Waves))]
    public void AHoverWaveThatMeetsAnEntranceJumpsNowhereAndLeavesEveryGlyphAtRest(string members, AnimationThread waveThread)
    {
        var (stands, drawn) = (new List<List<(double X, double Y, double Opacity)>>(), new List<List<byte[]>>());
        foreach (var entranceThread in (AnimationThread[])[AnimationThread.UIThread, AnimationThread.PreferCompositor])
        {
            using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
            var text = Text(entranceThread);
            ShowWhite(text);
            Start(text, "Enter");
            var frames = new List<(double X, double Y, double Opacity)>();
            stands.Add(frames);
            drawn.Add([]);
            for (var frame = 0; frame < 60; frame++)
            {
                if (frame == 12)
                {
                    var before = text.Glyphs.Select(StandOf).ToList();
                    var shown = Capture(text);
                    var wave = new AnimationParams { Duration = 160, Delay = Presto.Stagger(8), Ease = "linear" };
                    foreach (var member in members.Split(' '))
                        wave.Properties[member] = new TweenValue[] { new TweenParams { To = member == "Opacity" ? .3 : -8 }, new TweenParams { To = member == "Opacity" ? 1 : 0 } };
                    var hover = waveThread == AnimationThread.UIThread ? new ThreadedAnimation(Presto.Animate(text.Glyphs, wave), null) : PrestoAvalonia.Animate(text.Glyphs, wave, waveThread);
                    hover.UIThread?.ResetTime();

                    Assert.Equal(before, text.Glyphs.Select(StandOf), Near(.01));
                    Tick();
                    Assert.InRange(Difference(shown, Capture(text)), 0, .4);
                    // A wave that plays on the UI thread has the entrance there too, and one that prefers the other joins it.
                    Assert.Equal(hover.OnCompositor, OnCompositor(text.Glyphs[0]) is not null);
                    if (waveThread == AnimationThread.PreferCompositor)
                        Assert.Equal(entranceThread != AnimationThread.UIThread && members is not "X", hover.OnCompositor);
                }
                Run(1);
                frames.AddRange(text.Glyphs.Select(StandOf));
                drawn[^1].Add(Capture(text));
            }
            Assert.Empty(log.Entries);

            var count = text.Glyphs.Count;
            for (var i = count; i < frames.Count; i++)
                Assert.Equal(frames[i - count], frames[i], Near(6));
            Assert.All(text.Glyphs, glyph =>
            {
                Assert.Equal((0, 0, 1), StandOf(glyph), Near(1e-6));
                Assert.Equal(0, (double)Presto.Get(glyph, "Rotate", withUnit: false)!, 6);
            });
        }
        Assert.Equal(stands[0], stands[1], Near(2.5));
        Assert.All(drawn[0].Zip(drawn[1]), frame => Assert.InRange(Difference(frame.First, frame.Second), 0, .6));

        static Func<(double X, double Y, double Opacity), (double X, double Y, double Opacity), bool> Near(double moved) =>
            (a, b) => Math.Abs(a.X - b.X) <= moved && Math.Abs(a.Y - b.Y) <= moved && Math.Abs(a.Opacity - b.Opacity) <= Math.Min(moved / 20, .15);
    }

    [AvaloniaFact]
    public void OnlyTheGlyphsAWaveReachesMoveToTheUIThread()
    {
        var text = Text(AnimationThread.PreferCompositor);
        ShowWhite(text);
        Start(text, "Enter");
        Run(8);

        var hover = Presto.Animate(text.Glyphs[0], new() { ["X"] = 8, Duration = 640, Ease = "linear" });

        Assert.Null(OnCompositor(text.Glyphs[0]));
        Assert.All(text.Glyphs.Skip(1), glyph => Assert.NotNull(OnCompositor(glyph)));
        Run(4);
        Assert.Equal(text.Glyphs[0].Visual!.Translation, new Vector3D(Value(text.Glyphs[0], "X"), Value(text.Glyphs[0], "Y"), 0));
        Assert.InRange(Value(text.Glyphs[0], "Y"), 6, 10);
        Presto.Remove(text.Glyphs[0], property: "X");
        Run(2);
        Assert.True(hover.Canceled);
        Assert.InRange(Value(text.Glyphs[0], "Y"), 3, 6);
        Assert.False(PrestoAvalonia.Animate(text.Glyphs[0], new AnimationParams { ["Rotate"] = 8 }, AnimationThread.PreferCompositor).OnCompositor);
        Assert.True(PrestoAvalonia.Animate(text.Glyphs[1], new AnimationParams { ["Rotate"] = 8 }, AnimationThread.PreferCompositor).OnCompositor);
    }

    [AvaloniaFact]
    public void ARevealThatStartsBesideAWaveOnTheUIThreadJoinsItWithoutANote()
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var text = Text(AnimationThread.PreferCompositor);
        ShowWhite(text);
        Presto.Animate(text.Glyphs, new() { ["Rotate"] = 8, Duration = 2000 });

        Animate.SetOnAttached(text, Rise);

        Assert.All(text.Glyphs, glyph => Assert.Null(OnCompositor(glyph)));
        Assert.Empty(log.Entries);
    }

    [AvaloniaFact]
    public void WhatTheCompositorCannotCarryFallsBackWithANoteOrThrows()
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var unfit = Linear(100).Opacity(from: 0).OnUpdate(_ => { });
        for (var i = 0; i < 2; i++)
        {
            var text = Text(AnimationThread.PreferCompositor);
            ShowWhite(text);
            Animate.SetOnAttached(text, unfit);
            Assert.NotEmpty(Presto.GetAnimations(text.Glyphs[0]));
        }
        Assert.Equal(["AnimatedText", "Animate", "OnUpdate"], Assert.Single(log.Entries).Values);

        var forced = Text(AnimationThread.Compositor);
        ShowWhite(forced);
        Assert.Contains("OnUpdate", Assert.Throws<NotSupportedException>(() => Animate.SetOnAttached(forced, unfit)).Message);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, 6)]
    [InlineData(AnimationThread.PreferCompositor, 6)]
    [InlineData(AnimationThread.PreferCompositor, 12)]
    public void ShownAgainMidHeldHideTheExitPlaysBackFromWhereItStands(AnimationThread thread, int frames)
    {
        var text = Text(thread);
        ShowWhite(text);
        Start(text, "Exit");
        var hidden = false;
        text.PropertyChanged += (_, e) => hidden |= e.Property == Visual.IsVisibleProperty && !text.IsVisible;
        Run(frames);
        var standing = text.Glyphs.Select(glyph => Value(glyph, "Opacity")).ToList();
        Assert.InRange(standing[0], 0, .75);
        Assert.Equal(1, standing[^1]);

        // The hide notices on its next frame.
        text.IsVisible = true;
        Run(1);
        Assert.Equal(standing, text.Glyphs.Select(glyph => Value(glyph, "Opacity")), (a, b) => Math.Abs(a - b) < .06);
        Run(4);
        Assert.All(text.Glyphs, glyph => Assert.InRange(Value(glyph, "Opacity"), Math.Min(standing[glyph.Index] + .08, 1), 1));

        // New glyphs play back too.
        standing = [.. text.Glyphs.Select(glyph => Value(glyph, "Opacity"))];
        text.Text = "OFOF OFOF";
        Commit(text);
        Assert.Equal(standing, text.Glyphs.Select(glyph => Value(glyph, "Opacity")), (a, b) => Math.Abs(a - b) < .06);
        Run(3);
        Assert.All(text.Glyphs, glyph => Assert.InRange(Value(glyph, "Opacity"), Math.Min(standing[glyph.Index] + .08, 1), 1));

        Run(30);
        Assert.False(hidden);
        AssertAtRest(text);
    }

    [AvaloniaFact]
    public void ARevealPausesWhileHidden()
    {
        var text = Text(AnimationThread.PreferCompositor);
        ShowWhite(text);
        Animate.SetOnAttached(text, Rise);
        Commit(text);
        Run(8);
        var standing = text.Glyphs.Select(StandOf).ToList();

        text.IsVisible = false;
        Run(20);
        Assert.Equal(standing, text.Glyphs.Select(StandOf));
        text.IsVisible = true;
        Tick();
        Run(5);

        Assert.Equal(standing[0].Opacity + .25, Value(text.Glyphs[0], "Opacity"), .06);
        Run(40);
        AssertAtRest(text);
    }

    [AvaloniaFact]
    public void ATapMidRevealRestartsIt()
    {
        var text = Text(AnimationThread.PreferCompositor);
        ShowWhite(text);
        Start(text, "OnTapped");
        Run(10);

        // Somewhere else, or it would be a double tap.
        Press(WindowOf(text), new Point(60, 60));
        Commit(text);
        Run(2);

        Assert.InRange(Value(text.Glyphs[0], "Opacity"), .05, .15);
        Run(45);
        AssertAtRest(text);
    }

    [AvaloniaTheory]
    [InlineData("detach")]
    [InlineData("null")]
    [InlineData("scope")]
    public void ARevealThatEndsEarlyLeavesTheGlyphsAtRest(string end)
    {
        var text = Text(AnimationThread.PreferCompositor);
        ShowWhite(text);
        var scope = new Scope();
        scope.Execute(_ => Animate.SetOnAttached(text, Rise));
        Commit(text);
        Run(10);
        var panel = (Panel)text.Parent!;

        if (end == "detach")
            panel.Children.Clear();
        else if (end == "null")
            Animate.SetOnAttached(text, null);
        else
            scope.Revert();

        Assert.All(text.Glyphs, glyph => Assert.Equal((0, 0, 1), StandOf(glyph)));
        if (end == "detach")
        {
            Animate.SetOnAttached(text, null);
            panel.Children.Add(text);
        }
        // Nor do new glyphs play it.
        text.Text = "OFO";
        AssertAtRest(text);
    }

    [AvaloniaFact]
    public void ReducedMotionPlaysTheReducedFormOnTheWholeControl()
    {
        Presto.Defaults.ReducedMotion = true;
        var text = Text(AnimationThread.PreferCompositor);
        ShowWhite(text);

        Animate.SetOnAttached(text, Recipes.CharCascade());

        Assert.All(text.Glyphs, glyph => Assert.Null(OnCompositor(glyph)));
        Assert.NotNull(CompositorRegistry.Holder(text, CompositorTrackKind.Opacity));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void UnderReduceAllARevealIsAtRestAtOnce(AnimationThread thread)
    {
        Presto.Defaults.ReduceAll = true;
        var text = Text(thread);
        ShowWhite(text);

        Animate.SetOnAttached(text, Linear(100).Y(to: 20));

        AssertAtRest(text);
    }

    [AvaloniaFact]
    public void ARevealOfNoTextIsOverAtOnceOnEitherThread()
    {
        foreach (var thread in Enum.GetValues<AnimationThread>())
        {
            var text = Text(thread, text: "");
            ShowWhite(text);
            Animate.SetOnAttached(text, Rise);

            text.Text = "FOF";
            Tick();

            AssertAtRest(text);
        }
    }

    [AvaloniaFact]
    public void PieceGhostsStayOnTheUIThread()
    {
        var text = Text(AnimationThread.Compositor);
        ShowWhite(text);
        Presence.SetExit(text, Sink);
        var window = WindowOf(text);

        ((Panel)text.Parent!).Children.Clear();
        Dispatcher.UIThread.RunJobs();

        var ghosts = Ghosts(window).SelectMany(host => host.GetVisualDescendants().OfType<Image>()).ToList();
        Assert.Equal(text.Glyphs.Count, ghosts.Count);
        Assert.All(ghosts, ghost => Assert.NotEmpty(Presto.GetAnimations(ghost)));
    }
}
