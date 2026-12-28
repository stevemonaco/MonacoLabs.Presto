using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.Tests;

/// <summary>Covers glyphs, words and lines on the render thread, drawn frame by frame against the same animation on the UI thread.</summary>
public sealed class GlyphThreadTests : CompositorTestBase
{
    private static readonly Point At = new(70, 60);

    private static AnimatedText ShowGlyphs(string text = "OF")
    {
        var glyphs = new AnimatedText
        {
            Text = text, FontFamily = Inter, FontSize = 48, Foreground = Brushes.Black, UseLayoutRounding = false,
            [Canvas.LeftProperty] = At.X, [Canvas.TopProperty] = At.Y,
        };
        new Window { Content = new Canvas { UseLayoutRounding = false, Children = { glyphs } }, Background = Brushes.White, Width = 300, Height = 240 }.Show();
        Tick();
        return glyphs;
    }

    internal static IReadOnlyList<GlyphPiece> PiecesOf(AnimatedText text, string level) => level switch
    {
        "glyph" => text.Glyphs,
        "word" => text.Words,
        _ => text.Lines,
    };

    internal static AnimationParams Mix(string mix, double duration = 320)
    {
        var parameters = new AnimationParams { Duration = duration, Ease = "linear" };
        foreach (var member in mix.Split(' ').Select(pair => pair.Split(':')))
            parameters.Properties[member[0]] = double.TryParse(member[1], out var number) ? number : member[1];
        return parameters;
    }

    private List<byte[]> PlayFrames(AnimatedText text, IReadOnlyList<GlyphPiece> pieces, AnimationParams parameters, AnimationThread thread, int frames, Action<ThreadedAnimation, int>? act = null)
    {
        var animation = PrestoAvalonia.Animate(pieces, parameters, thread);
        Assert.Equal(thread != AnimationThread.UIThread, animation.OnCompositor);
        Tick();
        // Takes back the 12 ms a UI-thread animation starts ahead, so the threads start alike.
        animation.UIThread?.ResetTime();
        var drawn = new List<byte[]>();
        for (var frame = 0; frame < frames; frame++)
        {
            act?.Invoke(animation, frame);
            Run(1);
            drawn.Add(Capture(text));
        }
        return drawn;
    }

    private void AssertDrawsAsTheUIThread(string text, string level, AnimationParams parameters, int frames = 26, Action<ThreadedAnimation, int>? act = null, double tolerance = .35)
    {
        var expected = ShowGlyphs(text);
        var rest = Capture(expected);
        var onUI = PlayFrames(expected, PiecesOf(expected, level), parameters, AnimationThread.UIThread, frames, act);
        var actual = ShowGlyphs(text);
        var onCompositor = PlayFrames(actual, PiecesOf(actual, level), parameters, AnimationThread.Compositor, frames, act);
        var drawn = parameters.Properties.Keys.Any(member => member is "SkewX" or "SkewY" or "Foreground");
        Assert.True(onUI.Max(frame => Difference(rest, frame)) > .4, "the animation shows nothing");
        for (var frame = 0; frame < frames; frame++)
        {
            // A drawn member shows a frame late on the UI thread, where the compositor has it in step.
            var difference = Math.Min(Difference(onUI[frame], onCompositor[frame]), Difference(onUI[drawn ? Math.Min(frame + 1, frames - 1) : frame], onCompositor[frame]));
            Assert.True(difference <= tolerance, $"frame {frame} differs by {difference:0.###}");
        }
    }

    [AvaloniaTheory]
    [InlineData("X:40")]
    [InlineData("Y:40")]
    [InlineData("Scale:2")]
    [InlineData("ScaleX:.3")]
    [InlineData("ScaleY:2")]
    [InlineData("Rotate:120")]
    [InlineData("Rotate:1turn")]
    [InlineData("RotateX:70")]
    [InlineData("RotateY:70")]
    [InlineData("SkewX:40")]
    [InlineData("SkewY:40")]
    [InlineData("Opacity:0")]
    [InlineData("Foreground:#ff0000")]
    [InlineData("X:30 Y:-20 Scale:1.4 ScaleX:.7 Rotate:60 RotateX:40 RotateY:35 SkewX:20 SkewY:10 Opacity:.5 Foreground:#00ff00")]
    public void EveryMemberDrawsAsOnTheUIThread(string mix)
    {
        foreach (var level in (string[])["glyph", "word", "line"])
            AssertDrawsAsTheUIThread(level switch { "glyph" => "OF", "word" => "O F", _ => "O\nF" }, level, Mix(mix) with { Delay = Presto.Stagger(64) });
    }

    [AvaloniaTheory]
    [InlineData("glyph")]
    [InlineData("line")]
    public void AGradientForegroundDrawsAsOnTheUIThread(string level)
    {
        var gradient = new LinearGradientBrush
        {
            StartPoint = RelativePoint.TopLeft, EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Colors.Red, 0), new GradientStop(Colors.Lime, 1) },
        };
        AssertDrawsAsTheUIThread("OF", level, new() { ["Foreground"] = TweenValue.Of(gradient), Duration = 320, Ease = "linear" }, tolerance: .02);
    }

    /// <summary>With only the compositor's clock running, a drawn skew and a composed translation of one glyph are where the UI thread has them.</summary>
    [AvaloniaFact]
    public void ADrawnSkewKeepsStepWithATranslationInAFreeze()
    {
        var parameters = Mix("X:60 SkewX:40", 640);
        var expected = ShowGlyphs("F");
        var onUI = PlayFrames(expected, expected.Glyphs, parameters, AnimationThread.UIThread, 36);

        var text = ShowGlyphs("F");
        PrestoAvalonia.Animate(text.Glyphs, parameters, AnimationThread.Compositor);
        Tick();
        for (var frame = 0; frame < 35; frame++)
        {
            Tick(Frame);
            var (expectedBox, box) = (InkOf(onUI[frame]), InkOf(Capture(text)));
            Assert.InRange(box.Left, expectedBox.Left - 1, expectedBox.Left + 1);
            Assert.InRange(box.Right, expectedBox.Right - 1, expectedBox.Right + 1);
        }
    }

    [AvaloniaFact]
    public void AWaveGoesOnWhileTheUIThreadIsBlocked()
    {
        var drawn = new List<byte[]>();
        var parameters = Mix("Y:-40 Rotate:30 SkewX:30 Foreground:#ff0000") with { Delay = Presto.Stagger(40), Loop = true, Alternate = true, Ease = "inOutSine" };
        foreach (var freeze in (bool[])[false, true])
        {
            var text = ShowGlyphs("OFF");
            PrestoAvalonia.Animate(text.Glyphs, parameters, AnimationThread.PreferCompositor);
            Tick();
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
        }

        Assert.Equal(drawn[0], drawn[2]);
        Assert.Equal(drawn[1], drawn[3]);
        Assert.NotEqual(drawn[0], drawn[1]);
    }

    [AvaloniaTheory]
    [InlineData("delay")]
    [InlineData("loop")]
    [InlineData("loop delay")]
    [InlineData("there and back")]
    [InlineData("there, back and there")]
    [InlineData("there and back with a loop delay")]
    [InlineData("forever there and back")]
    [InlineData("reversed")]
    [InlineData("reversed there and back")]
    [InlineData("speed")]
    [InlineData("eased")]
    [InlineData("spring")]
    [InlineData("keyframes")]
    [InlineData("per property")]
    public void EveryTimingDrawsAsOnTheUIThread(string timing)
    {
        foreach (var mix in (string[])["Y:40 X:-20 RotateY:50 Opacity:.5", "SkewX:30 SkewY:-10"])
            AssertDrawsAsTheUIThread("F", "glyph", With(Mix(mix, 128)));

        AnimationParams With(AnimationParams parameters) => timing switch
        {
            "delay" => parameters with { Delay = 96 },
            "loop" => parameters with { Loop = 2 },
            "loop delay" => parameters with { Loop = 1, LoopDelay = 64 },
            "there and back" => parameters with { Loop = 1, Alternate = true },
            "there, back and there" => parameters with { Loop = 2, Alternate = true },
            "there and back with a loop delay" => parameters with { Loop = 1, Alternate = true, LoopDelay = 64 },
            "forever there and back" => parameters with { Loop = true, Alternate = true },
            "reversed" => parameters with { Reversed = true },
            "reversed there and back" => parameters with { Reversed = true, Loop = 1, Alternate = true },
            "speed" => parameters with { PlaybackRate = .5, Delay = 32 },
            "eased" => parameters with { Loop = 1, Alternate = true, Ease = "outBack" },
            "spring" => parameters with { Ease = Springs.Bouncy },
            "keyframes" => EachAs(parameters, to => new TweenValue[] { to, -20, 0 }),
            _ => EachAs(parameters, to => new TweenParams { From = 10, To = to, Delay = to > 0 ? 64 : 16, Ease = to > 0 ? "outQuad" : "linear" }),
        };

        static AnimationParams EachAs(AnimationParams parameters, Func<double, TweenValue> value)
        {
            var each = new AnimationParams { Duration = 160, Ease = "linear" };
            foreach (var (member, to) in parameters.Properties)
                each.Properties[member] = member == "Opacity" ? to : value(Convert.ToDouble(to.Raw));
            return each;
        }
    }

    [AvaloniaTheory]
    [InlineData("pause")]
    [InlineData("seek")]
    [InlineData("seek while paused")]
    [InlineData("reverse")]
    [InlineData("reverse and back")]
    [InlineData("reverse a loop")]
    [InlineData("speed")]
    [InlineData("complete")]
    [InlineData("replay")]
    [InlineData("turn and restart")]
    [InlineData("complete and seek back")]
    [InlineData("revert")]
    [InlineData("cancel")]
    public void PlaybackControlDrawsAsOnTheUIThread(string control)
    {
        foreach (var mix in (string[])["Y:40 Opacity:.4", "SkewX:40"])
            AssertDrawsAsTheUIThread("F", "glyph", Mix(mix) with { Loop = control == "reverse a loop" ? true : null, Alternate = control == "reverse a loop" }, 36, Steer);

        void Steer(ThreadedAnimation animation, int frame)
        {
            switch (control, frame)
            {
                case ("pause", 6) or ("seek while paused", 6):
                    animation.Pause();
                    break;
                case ("pause", 12) or ("seek while paused", 14):
                    animation.Resume();
                    break;
                case ("seek", 4) or ("seek while paused", 10):
                    animation.Seek(200);
                    break;
                case ("reverse", 12) or ("turn and restart", 12) or ("reverse and back", 12) or ("reverse a loop", 12):
                    animation.Reverse();
                    break;
                case ("reverse and back", 18):
                    animation.Play();
                    break;
                case ("speed", 6):
                    animation.Speed = 2;
                    break;
                case ("complete", 6):
                    animation.Complete();
                    break;
                case ("replay", 26) or ("turn and restart", 16):
                    animation.Restart();
                    break;
                case ("complete and seek back", 6):
                    animation.Complete().Seek(160).Resume();
                    break;
                case ("revert", 14):
                    animation.Revert();
                    break;
                case ("cancel", 14):
                    animation.Cancel();
                    break;
            }
        }
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, 8)]
    [InlineData(AnimationThread.UIThread, 32)]
    [InlineData(AnimationThread.Compositor, 8)]
    [InlineData(AnimationThread.Compositor, 32)]
    public void ARestartedStaggerStartsEachPieceAfterItsDelayAgain(AnimationThread thread, int at)
    {
        var text = ShowGlyphs("OF");
        var animation = PrestoAvalonia.Animate(text.Glyphs, Mix("Y:40") with { Delay = Presto.Stagger(96) }, thread);
        Run(at);

        animation.Restart();

        Run(4);
        Assert.Equal((8, 0d), (YOf(text.Glyphs[0]), YOf(text.Glyphs[1])), (a, b) => Math.Abs(a.Item1 - b.Item1) <= 2 && a.Item2 == b.Item2);
        Run(8);
        Assert.Equal(12, YOf(text.Glyphs[0]) - YOf(text.Glyphs[1]), .1);
        Settle(() => animation.Completed);
        Assert.Equal([40, 40], text.Glyphs.Select(YOf));
    }

    [AvaloniaFact]
    public void AUIThreadAnimationTakesAMemberOverFromWhereItIsDrawn()
    {
        var text = ShowGlyphs("FF");
        var wave = PrestoAvalonia.Animate(text.Glyphs, Mix("Y:40 Rotate:90 SkewX:20"), AnimationThread.Compositor).Compositor!;
        Tick();
        Run(10);
        var (glyph, other) = (text.Glyphs[0], text.Glyphs[1]);
        Assert.Equal(20, YOf(glyph), 1d);
        Assert.Equal(0, glyph.Visual!.Translation.Y);

        var hover = Presto.Animate(glyph, new() { ["Y"] = 0, Duration = 160, Ease = "linear" });
        Assert.Equal(20, glyph.Visual!.Translation.Y, 1d);
        Run(5);
        Assert.Equal(10, YOf(glyph), 2d);
        Assert.Equal(YOf(glyph), glyph.Visual!.Translation.Y);
        Assert.Equal(45 + 22.5, AngleOf(glyph), 3d);
        Assert.Equal(30, YOf(other), 2d);

        Settle(() => wave.Completed && hover.Completed);
        Assert.Equal((0, 90d), (YOf(glyph), AngleOf(glyph)));

        wave.Revert();
        Assert.Equal((0, 0d), (YOf(glyph), AngleOf(glyph)));
        Assert.Equal(0, YOf(other));
    }

    [AvaloniaTheory]
    [InlineData("Rotate:90")]
    [InlineData("X:-20")]
    [InlineData("Opacity:1")]
    public void WhatAUIThreadAnimationTakesAlongDrawsAsOnTheUIThread(string hover)
    {
        var drawn = new List<List<byte[]>>();
        foreach (var thread in (AnimationThread[])[AnimationThread.UIThread, AnimationThread.Compositor])
        {
            var text = ShowGlyphs("F");
            drawn.Add(PlayFrames(text, text.Glyphs, Mix("X:40 Y:30 SkewX:40 Opacity:.4 Foreground:#ff0000", 480), thread, 36, (_, frame) =>
            {
                if (frame != 8)
                    return;
                Presto.Animate(text.Glyphs, Mix(hover)).ResetTime();
                Assert.DoesNotContain(GlyphPiece.Slots, slot => text.Glyphs[0].HolderOf(slot) is { OnUIThread: false });
            }));
        }
        for (var frame = 0; frame < 36; frame++)
            Assert.InRange(Math.Min(Difference(drawn[0][frame], drawn[1][frame]), Difference(drawn[0][Math.Min(frame + 1, 35)], drawn[1][frame])), 0, .2);
    }

    [AvaloniaFact]
    public void ACompositorAnimationTakesAMemberOverFromWhereTheUIThreadHasIt()
    {
        var text = ShowGlyphs("FF");
        var glyph = text.Glyphs[0];
        var ended = false;
        Presto.Animate(glyph, new() { ["Y"] = 40, Duration = 320, Ease = "linear" }).WhenEnded(() => ended = true);
        var both = Presto.Animate(text.Glyphs, new() { ["X"] = 40, ["Opacity"] = 0, Duration = 320, Ease = "linear" });
        Run(10);
        var (x, y) = (glyph.Visual!.Translation.X, glyph.Visual.Translation.Y);
        var before = InkOf(Capture(text));

        PrestoAvalonia.Animate(glyph, new AnimationParams { ["Y"] = 0, Duration = 320, Ease = "linear" }, AnimationThread.Compositor);
        Tick();

        Assert.True(ended);
        Assert.Equal(before.Top, InkOf(Capture(text)).Top, 1d);
        Run(10);
        Assert.Equal((x, y / 2), (Convert.ToDouble(Presto.Get(glyph, "X")), YOf(glyph)), (a, b) => Math.Abs(a.Item1 - b.Item1) < .01 && Math.Abs(a.Item2 - b.Item2) < 2);
        // What it does not drive goes on.
        Settle(() => both.Completed);
        Assert.Equal(0, glyph.Visual.Opacity);
        Assert.Equal(40, text.Glyphs[1].Visual!.Translation.X);
    }

    [AvaloniaFact]
    public void ACompositorAnimationThatLosesEveryMemberEndsWithoutCompleting()
    {
        var text = ShowGlyphs();
        var first = PrestoAvalonia.Animate(text.Glyphs, Mix("Y:40 Scale:2"), AnimationThread.Compositor).Compositor!;
        var ended = false;
        first.WhenEnded(() => ended = true);
        Tick();
        Run(10);

        var second = PrestoAvalonia.Animate(text.Glyphs, Mix("X:40"), AnimationThread.Compositor).Compositor!;
        Assert.True(first.Running);
        // The translation is one property, so the other axis stays where it was.
        Assert.All(text.Glyphs, glyph => Assert.Equal(20, YOf(glyph), 1d));

        Presto.Set(text.Glyphs, new() { ["Scale"] = 1 });
        Assert.False(first.Running);
        Assert.False(first.Completed);
        Assert.True(ended);

        first.Revert();
        Assert.True(second.Running);
        Assert.All(text.Glyphs, glyph => Assert.Equal(20, YOf(glyph), 1d));
    }

    [AvaloniaFact]
    public void RemovingPiecesOrAMemberStopsTheirTracksWhereTheyAre()
    {
        var text = ShowGlyphs("FFF");
        var wave = PrestoAvalonia.Animate(text.Glyphs, Mix("Y:40 Opacity:0"), AnimationThread.Compositor).Compositor!;
        Tick();
        Run(10);

        Presto.Remove(text.Glyphs[0]);
        Presto.Remove(text.Glyphs[1], property: "Y");
        Run(5);

        Assert.Equal([20, 20, 30], text.Glyphs.Select(YOf), (a, b) => Math.Abs(a - b) < 1.5);
        Assert.Equal([.5, .25, .25], text.Glyphs.Select(glyph => (double)Presto.Get(glyph, "Opacity")!), (a, b) => Math.Abs(a - b) < .05);
        Presto.Remove(text.Glyphs);
        Assert.False(wave.Running);
        Assert.False(wave.Completed);
    }

    [AvaloniaFact]
    public void PiecesPlayASpringThatWouldKeepItsSpeedFromRest()
    {
        var glyphs = ShowGlyphs().Glyphs;
        var spring = new Spring(stiffness: 120, damping: 12);
        PrestoAvalonia.Animate(glyphs, Mix("X:40"), AnimationThread.Compositor);
        Run(8);

        var next = PrestoAvalonia.Animate(glyphs, new AnimationParams { ["X"] = 0, Ease = spring, PreserveVelocity = true }, AnimationThread.PreferCompositor);

        Assert.True(next.OnCompositor);
        Assert.Equal(spring.SettlingDuration, next.Compositor!.Clock!.Duration);
    }

    [AvaloniaFact]
    public void TheThreadIsChosenAsForVisuals()
    {
        var text = ShowGlyphs("FFF");
        var glyph = text.Glyphs[0];
        Assert.False(Start(Mix("SkewX:20 RotateY:20"), AnimationThread.UIThread));
        Assert.True(Start(Mix("SkewX:20 RotateY:20 Foreground:#ff0000"), AnimationThread.PreferCompositor));
        Assert.True(PrestoAvalonia.AnimateOnCompositor(text.Lines, build => build.SkewX(20).RotateX(20)).Running);

        Assert.False(Start(Mix("Y:20") with { OnUpdate = _ => { } }, AnimationThread.PreferCompositor));
        Assert.Contains("Cannot decompose", Assert.Throws<NotSupportedException>(() => Start(new() { ["Foreground"] = TweenValue.Of(new VisualBrush()) }, AnimationThread.PreferCompositor)).Message);
        Assert.Contains("OnUpdate", Assert.Throws<NotSupportedException>(() => Start(Mix("Y:20") with { OnUpdate = _ => { } }, AnimationThread.Compositor)).Message);
        Assert.Contains("Foreground", Assert.Throws<NotSupportedException>(() => Start(new() { ["Foreground"] = TweenValue.Of(new VisualBrush()) }, AnimationThread.Compositor)).Message);
        Assert.Contains("X, Y, Scale", Assert.Throws<ArgumentException>(() => Start(Mix("Blur:2"), AnimationThread.Compositor)).Message);
        Assert.Contains("X, Y, Scale", Assert.Throws<ArgumentException>(() => Start(Mix("Blur:2"), AnimationThread.PreferCompositor)).Message);
        Assert.Contains("X, Y, Scale", Assert.Throws<ArgumentException>(() => Start(Mix("Scrim:1"), AnimationThread.Compositor)).Message);
        Assert.Contains("X, Y, Scale", Assert.Throws<ArgumentException>(() => Start(Mix("Scrim:1"), AnimationThread.PreferCompositor)).Message);

        var waiting = Mix("Y:20") with { Delay = 100, ImmediateRender = false };
        Assert.False(Start(waiting, AnimationThread.PreferCompositor));
        Assert.True(Start(waiting with { Delay = 0 }, AnimationThread.PreferCompositor));
        Assert.Equal("ImmediateRender has no counterpart on the compositor.", Assert.Throws<NotSupportedException>(() => Start(waiting, AnimationThread.Compositor)).Message);

        // A control still has no skew there, with or without pieces beside it.
        Assert.False(PrestoAvalonia.CanAnimateOnCompositor(Mix("SkewX:20"), out var reason));
        Assert.Equal("SkewX", reason);
        Assert.Contains("'SkewX'", Assert.Throws<NotSupportedException>(() => PrestoAvalonia.Animate(new object[] { text, glyph }, Mix("SkewX:20"), AnimationThread.Compositor)).Message);
        Assert.False(PrestoAvalonia.Animate(new object[] { text, glyph }, Mix("SkewX:20"), AnimationThread.PreferCompositor).OnCompositor);
        Assert.True(PrestoAvalonia.Animate(new object[] { text, text.Glyphs[1] }, Mix("Y:20"), AnimationThread.PreferCompositor).OnCompositor);

        bool Start(AnimationParams parameters, AnimationThread thread)
        {
            var animation = PrestoAvalonia.Animate(glyph, parameters, thread);
            var onCompositor = animation.OnCompositor;
            animation.Revert();
            return onCompositor;
        }
    }

    [AvaloniaTheory]
    [InlineData("SkewX", "Y", false)]
    [InlineData("Y", "Opacity", true)]
    [InlineData("Opacity", "Opacity", false)]
    [InlineData("Foreground", "Opacity", true)]
    [InlineData("Foreground", "Foreground", false)]
    public void PreferringTheCompositorJoinsWhatItCombinesWithOnTheUIThread(string playing, string starting, bool onCompositor)
    {
        var text = ShowGlyphs("FFFF");
        var first = Presto.Animate(text.Glyphs.Take(2), Params(playing));
        Run(2);

        Assert.Equal(onCompositor, PrestoAvalonia.Animate(text.Glyphs.Skip(1).Take(2), Params(starting), AnimationThread.PreferCompositor).OnCompositor);
        Assert.True(PrestoAvalonia.Animate(text.Glyphs[3], Params(starting), AnimationThread.PreferCompositor).OnCompositor);

        first.Complete();
        Assert.True(PrestoAvalonia.Animate(text.Glyphs[0], Params(starting), AnimationThread.PreferCompositor).OnCompositor);

        static AnimationParams Params(string member) => Mix($"{member}:{(member == "Foreground" ? "#ff0000" : ".5")}");
    }

    [AvaloniaFact]
    public void GlyphsThatDifferOnlyInDelayShareTheirTracks()
    {
        var text = ShowGlyphs("FFFFFF");

        Assert.Equal(1, Groups(Mix("Y:40 Opacity:0") with { Delay = Presto.Stagger(30) }));
        Assert.Equal(6, Groups(new() { ["Y"] = Presto.Stagger(10) }));
        Assert.Equal(6, Groups(Mix("Y:40") with { Duration = Presto.Stagger(10, new() { Start = 100 }) }));
        // The distance of a property with a delay of its own to the others differs per glyph.
        Assert.Equal(6, Groups(new() { ["X"] = 5, ["Y"] = new TweenParams { To = 9, Delay = 50 }, Delay = Presto.Stagger(30) }));

        Presto.Set(text.Glyphs[2], new() { ["X"] = 12 });
        Assert.Equal(2, Groups(Mix("Y:40") with { Delay = Presto.Stagger(30) }));

        int Groups(AnimationParams parameters)
        {
            var animation = PrestoAvalonia.Animate(text.Glyphs, parameters, AnimationThread.Compositor);
            Tick();
            var groups = text.Glyphs.Select(glyph => glyph.HolderOf(CompositorTrackKind.Translation)!.Group).Distinct().Count();
            animation.Revert();
            return groups;
        }
    }

    [AvaloniaFact]
    public void OneClockTicksHoweverManyGlyphsPlay()
    {
        var text = ShowGlyphs("FFFFFF");
        var begun = 0;
        var completed = 0;
        var parameters = new AnimationParams { ["Y"] = Presto.Stagger(10), Duration = 160, Delay = Presto.Stagger(32), OnBegin = _ => begun++, OnComplete = _ => completed++ };
        var animation = PrestoAvalonia.Animate(text.Glyphs, parameters, AnimationThread.Compositor).Compositor!;
        Tick();

        Assert.Same(Presto.Engine._head, Presto.Engine._tail);
        Run(18);
        Assert.Equal((1, 0), (begun, completed));
        Assert.False(animation.Completed);
        Run(4);
        Assert.Equal((1, 1), (begun, completed));
        Assert.True(animation.Completed);
        Run(1);
        Assert.Null(Presto.Engine._head);
    }

    [AvaloniaFact]
    public void AGlyphAsksForNoFramesOnceItsDrawnMembersAreDoneOrOutOfSight()
    {
        var text = ShowGlyphs();
        PrestoAvalonia.Animate(text.Glyphs[0], Mix("SkewX:30 Foreground:#ff0000", 100), AnimationThread.Compositor);
        PrestoAvalonia.Animate(text.Glyphs[1], Mix("SkewX:30") with { Loop = true }, AnimationThread.Compositor);
        Tick();
        Run(10);
        Assert.True(CompositorClock.IsAnimating());

        ((Canvas)text.Parent!).Children.Clear();
        Run(2);
        Assert.False(CompositorClock.IsAnimating());
    }

    [AvaloniaFact]
    public void ReduceAllLandsEveryGlyphAtOnceDespiteItsDelay()
    {
        var text = ShowGlyphs("FFF");
        Presto.Defaults.ReduceAll = true;

        var wave = PrestoAvalonia.Animate(text.Glyphs, Mix("Y:40") with { Delay = Presto.Stagger(200) }, AnimationThread.Compositor).Compositor!;
        Tick();
        Run(1);

        Assert.True(wave.Completed);
        Assert.All(text.Glyphs, glyph => Assert.Equal(40, YOf(glyph)));
    }

    [AvaloniaFact]
    public void ReversingAWaveWalksEveryGlyphHomeFromWhereItIs()
    {
        var text = ShowGlyphs("FFFF");
        var wave = PrestoAvalonia.Animate(text.Glyphs, Mix("Y:40 SkewX:30", 160) with { Delay = Presto.Stagger(80) }, AnimationThread.Compositor).Compositor!;
        var rest = Capture(text);
        Tick();
        Run(14);
        Assert.Equal([40, 36, 16, 0], text.Glyphs.Select(YOf), (a, b) => Math.Abs(a - b) < 1);

        wave.Reverse();
        Assert.Equal([40, 36, 16, 0], text.Glyphs.Select(YOf), (a, b) => Math.Abs(a - b) < 1);
        Tick();
        Run(4);
        Assert.Equal([24, 20, 0, 0], text.Glyphs.Select(YOf), (a, b) => Math.Abs(a - b) < 1);
        Assert.False(wave.Completed);

        Run(8);
        Assert.True(wave.Completed);
        Assert.Equal(rest, Capture(text));
    }

    [AvaloniaFact]
    public async Task ItsScopeRevertsItAndThenResolvesWhenTheLastGlyphIsDone()
    {
        var text = ShowGlyphs("FFF");
        var rest = Capture(text);
        ThreadedAnimation animation = null!;
        var scope = Presto.CreateScope().Add(_ => animation = PrestoAvalonia.Animate(text.Glyphs, Mix("Y:40 SkewX:30 Foreground:#ff0000") with { Delay = Presto.Stagger(40) }, AnimationThread.Compositor));
        Tick();
        var done = animation.Then();
        Settle(() => done.IsCompleted);
        await done;
        Run(1);
        Assert.NotEqual(rest, Capture(text));

        scope.Revert();
        Run(2);
        Assert.Equal(rest, Capture(text));
        Assert.All(text.Glyphs, glyph => Assert.Null(glyph.HolderOf(CompositorTrackKind.Translation)));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AttachingAgainStartsTheTracksFromTheClock(bool loops)
    {
        var parameters = Mix("Y:40 SkewX:30 Opacity:.4") with { Duration = 800, Loop = loops ? true : null };
        var text = ShowGlyphs("F");
        var canvas = (Canvas)text.Parent!;
        var top = InkOf(Capture(text)).Top;
        var wave = PrestoAvalonia.Animate(text.Glyphs, parameters, AnimationThread.Compositor).Compositor!;
        Tick();
        Run(10);
        var (at, glyphs) = (YOf(text.Glyphs[0]), text.Glyphs);

        canvas.Children.Clear();
        Run(10);
        // A loop waits, as nothing would stop its clock otherwise; any other run has an end to reach.
        Assert.Equal(loops, wave.Paused);
        canvas.Children.Add(text);
        Tick();
        Run(2);

        Assert.False(wave.Paused);
        Assert.Same(glyphs, text.Glyphs);
        Assert.Equal(at + (loops ? 1.6 : 9.6), YOf(text.Glyphs[0]), 1.7);
        Assert.Equal(top + YOf(text.Glyphs[0]), InkOf(Capture(text)).Top, 1.5);
    }

    [AvaloniaFact]
    public void AnAnimationThatStartsWhileTheControlIsDetachedWaitsForIt()
    {
        var text = ShowGlyphs("F");
        var canvas = (Canvas)text.Parent!;
        canvas.Children.Clear();
        var slide = PrestoAvalonia.Animate(text.Glyphs, Mix("Y:40"), AnimationThread.Compositor).Compositor!;
        Run(10);
        Assert.Equal(0, slide.CurrentTime);

        canvas.Children.Add(text);
        Tick();
        Run(10);

        Assert.Equal(20, YOf(text.Glyphs[0]), 1d);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReplacedPiecesLetGoOfTheirAnimations(bool loops)
    {
        var text = ShowGlyphs("FF");
        var wave = PrestoAvalonia.Animate(text.Glyphs, Mix("Y:40 SkewX:30") with { Loop = loops ? true : null }, AnimationThread.Compositor).Compositor!;
        Tick();
        Run(5);

        text.Text = "OO";
        Run(1);
        var rest = Capture(text);
        Run(5);
        Assert.Equal(rest, Capture(text));
        Assert.Equal(loops, wave.Paused);

        Run(20);
        Assert.Equal(!loops, wave.Completed);
        Assert.Null(Presto.Engine._head);
        wave.Revert();
        Assert.Equal(rest, Capture(text));
    }

    [AvaloniaFact]
    public void ReadingAndSnapshotsShowWhereThePieceIsDrawn()
    {
        var text = ShowGlyphs("F");
        PrestoAvalonia.Animate(text.Glyphs, Mix("Y:40 Opacity:0 SkewX:40 RotateX:80"), AnimationThread.Compositor);
        PrestoAvalonia.Animate(text.Lines, Mix("Foreground:#ff0000"), AnimationThread.Compositor);
        Tick();
        Run(10);

        var glyph = text.Glyphs[0];
        Assert.Equal(20, YOf(glyph), 1d);
        Assert.Equal(.5, (double)Presto.Get(glyph, "Opacity")!, .03);
        Assert.Equal(20, (double)Presto.Get(glyph, "SkewX", withUnit: false)!, 1d);
        Assert.InRange(((ISolidColorBrush)Presto.Get(glyph, "Foreground")!).Color.R, 160, 200);

        using var snapshot = VisualSnapshot.Render((Visual)text.Parent!, 1);
        var (pixels, stride) = PixelsOf(snapshot);
        var (still, drawn) = (Extent(pixels, stride, pixel => pixel.A != 0)!.Value, InkOf(Capture(text)));
        Assert.Equal(drawn.Top, still.Top, 1.5);
        Assert.Equal(drawn.Right, still.Right, 1.5);
    }

    private static double YOf(GlyphPiece piece) => Convert.ToDouble(Presto.Get(piece, "Y"));

    private static double AngleOf(GlyphPiece piece) => (double)Presto.Get(piece, "Rotate", withUnit: false)!;

    private static Rect InkOf(byte[] frame) => Extent(frame, 300 * 4, pixel => pixel != Colors.White)!.Value;
}
