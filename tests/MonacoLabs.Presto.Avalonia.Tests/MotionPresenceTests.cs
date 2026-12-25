using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Logging;
using Avalonia.Media;
using Avalonia.Styling;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="Motion"/> states beside what else moves their element: <see cref="Presence"/> arrivals and exits, and layout transitions.</summary>
public sealed class MotionPresenceTests : CompositorTestBase
{
    private static readonly Rect AtRest = new(80, 80, 40, 40);
    private static readonly Point Inside = new(100, 100);
    private static readonly Point Outside = new(5, 5);

    private static AnimationBuilder Linear(double duration = 160) => Presto.Build().Duration(duration).Ease(Eases.None);

    private static Border Bar()
    {
        var bar = new Border { Width = 40, Height = 40, Background = Brushes.Red };
        Canvas.SetLeft(bar, AtRest.X);
        Canvas.SetTop(bar, AtRest.Y);
        return bar;
    }

    /// <summary>Adds <paramref name="bar"/> to a loaded white 200x200 window that plays on <paramref name="thread"/>.</summary>
    private static Canvas Add(AnimationThread thread, Border bar)
    {
        var canvas = new Canvas { Width = 200, Height = 200 };
        PrestoAvalonia.SetThread(canvas, thread);
        ShowWhite(canvas);
        canvas.Children.Add(bar);
        Tick();
        return canvas;
    }

    private static void Hover(Visual visual, bool over = true) => WindowOf(visual).MouseMove(over ? Inside : Outside);

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, 0)]
    [InlineData(AnimationThread.UIThread, 480)]
    [InlineData(AnimationThread.PreferCompositor, 0)]
    [InlineData(AnimationThread.PreferCompositor, 480)]
    public void AHoverDuringTheEntranceDrawsOneScaleAndLeavesTheRestToTheArrival(AnimationThread thread, double delay)
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var bar = Bar();
        Presence.SetArrive(bar, Linear(480).Delay(delay).Scale(from: .5, to: 1).X(from: -8, to: 0));
        Motion.SetHover(bar, Linear().Scale(1.5));
        Add(thread, bar);
        Run(15);
        Assert.Equal(delay == 0 ? 30 : 20, Box(bar).Width, 2d);

        Hover(bar);
        Run(1);
        for (var frame = 0; frame < 60; frame++)
        {
            Run(1);
            var box = Box(bar);
            Assert.Equal(40 * MirrorOf(bar).Scale, box.Width, 3d);
            Assert.Equal(100 + XOf(bar), box.Center.X, 3d);
        }
        Assert.Equal(new Rect(70, 70, 60, 60), Box(bar));

        Hover(bar, over: false);
        Run(15);
        Assert.Equal(AtRest, Box(bar));
        Assert.Empty(log.Entries);
    }

    /// <summary>Takes a <see cref="CompositorTestBase.PlayCard"/> card out and puts it back, so it enters.</summary>
    private static void Enter(Border card)
    {
        var canvas = (Canvas)card.Parent!;
        canvas.Children.Remove(card);
        canvas.Children.Add(card);
    }

    /// <summary>An entrance the compositor cannot carry, for the blur.</summary>
    private static AnimationBuilder Grow() => Linear(480).Scale(from: .5, to: 1).Blur(0);

    /// <summary>Asserts that the states logged no fallback, and nothing a mix of threads.</summary>
    private static void AssertJoinedUnnoted(LogSink log) =>
        Assert.DoesNotContain(log.Entries, entry => entry.Values.Contains("Motion") || entry.Message.Contains("multiply"));

    private static void SetOn(Border bar, AnimationBuilder motion) => Motion.SetStates(bar, [new MotionState { When = ".on", Motion = motion }]);

    [AvaloniaTheory]
    [InlineData("before the arrival")]
    [InlineData("after the arrival")]
    [InlineData("list during the arrival")]
    [InlineData("code during the arrival")]
    public void AHoverDuringAUIThreadEntranceDrawsWhatTheUIThreadDraws(string set)
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var card = new List<CardFrame>();
        AssertDrawsAsTheUIThread(45, (bar, frame) =>
        {
            if (frame == 0)
            {
                if (set == "before the arrival")
                    Motion.SetHover(bar, Linear().Scale(1.5));
                Presence.SetEnter(bar, Grow());
                Enter(bar);
                if (set == "after the arrival")
                    Motion.SetHover(bar, Linear().Scale(1.5));
            }
            if (frame == 5 && set == "list during the arrival")
                Motion.SetStates(bar, [new MotionState { When = ":pointerover", Motion = Linear().Scale(1.5) }]);
            if (frame == 5 && set == "code during the arrival")
                bar.WhileHover(Linear().Scale(1.5));
            if (frame == 10)
                Hover(bar);
            if (frame is 10 or 11 or 25)
                card.Add(FrameOf(bar));
        });

        Assert.Equal([26, 32, 60], card.TakeLast(3).Select(frame => frame.Box.Width), (a, b) => Math.Abs(a - b) <= 2);
        AssertJoinedUnnoted(log);
    }

    [AvaloniaFact]
    public void AHoverInAndOutDuringAUIThreadEntranceLeavesTheNextOneToTheCompositor()
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        Border card = null!;
        AssertDrawsAsTheUIThread(32, (bar, frame) =>
        {
            card = bar;
            if (frame == 0)
            {
                Motion.SetHover(bar, Linear().Scale(1.5));
                Presence.SetEnter(bar, Grow());
                Enter(bar);
            }
            if (frame is 8 or 15)
                Hover(bar, over: frame == 8);
            if (frame == 25)
                Assert.Empty(Holders(bar));
        });
        Assert.Equal(AtRest, Box(card));

        Hover(card);
        Run(1);
        Assert.Single(Holders(card));
        Run(12);
        Assert.Equal(new Rect(70, 70, 60, 60), Box(card));
        Hover(card, over: false);
        Run(12);
        Assert.Equal(AtRest, Box(card));
        Assert.Empty(Holders(card));
        AssertJoinedUnnoted(log);
    }

    [AvaloniaTheory]
    [InlineData("X")]
    [InlineData("Opacity")]
    [InlineData("Background")]
    public void AnEntranceThatEndsAwayFromTheBaseKeepsTheStatesUntilItIsReverted(string property)
    {
        var bar = Bar();
        var (enter, state) = property switch
        {
            "X" => (Linear(80).X(40).Blur(0), Linear().Scale(1.5)),
            "Opacity" => (Linear(80).Opacity(.5).Blur(0), Linear().Opacity(0)),
            _ => (Linear(80).Background(Brushes.Lime).Blur(0), Linear().Background(Brushes.Blue)),
        };
        Presence.SetArrive(bar, enter);
        SetOn(bar, state);
        Add(AnimationThread.PreferCompositor, bar);
        Run(10);

        bar.Classes.Add("on");
        Run(5);
        Assert.Empty(Holders(bar));
        if (property == "X")
            Assert.Equal(new Point(140, 100), Box(bar).Center);

        Presence.SetArrive(bar, null);
        Run(12);
        Assert.Single(Holders(bar));
        if (property == "X")
            Assert.Equal(new Rect(70, 70, 60, 60), Box(bar));
        bar.Classes.Remove("on");
        Run(15);
        AssertNothingLeft(bar);
    }

    [AvaloniaTheory]
    [InlineData(5)]
    [InlineData(10)]
    public void AnElementTakenOutDuringAUIThreadEntranceLeavesNothingBehind(int left)
    {
        var bar = Bar();
        Presence.SetArrive(bar, Grow());
        SetOn(bar, Linear().Scale(1.5));
        var canvas = Add(AnimationThread.PreferCompositor, bar);
        Run(5);
        bar.Classes.Add("on");
        Run(left);

        canvas.Children.Remove(bar);
        Run(1);
        Assert.Empty(Presto.GetAnimations(bar));
        Assert.Null(bar.RenderTransform);

        Presence.SetArrive(bar, null);
        canvas.Children.Add(bar);
        Run(1);
        Assert.Equal(new Rect(70, 70, 60, 60), Box(bar));
        Assert.Single(Holders(bar));
        Assert.Null(bar.RenderTransform);
        bar.Classes.Remove("on");
        Run(15);
        AssertNothingLeft(bar);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEntranceAndAHoverThatDoNotCombineKeepTheirOwnThreads(bool glow)
    {
        var bar = Bar();
        var (enter, hover) = glow ? (Arrival, Recipes.Glow()) : (Linear(480).Blur(from: 4, to: 0).Opacity(from: .5, to: 1), Linear().Scale(1.5));
        Presence.SetArrive(bar, enter);
        Motion.SetHover(bar, hover);
        Add(AnimationThread.PreferCompositor, bar);
        Run(5);

        Hover(bar);
        Run(5);

        Assert.NotEmpty(Presto.GetAnimations(bar));
        Assert.Single(Holders(bar));
        Assert.Null(bar.RenderTransform);
    }

    [AvaloniaFact]
    public void AStateThatDoesNotCombineJoinsTheArrivalWithTheRestOfItsList()
    {
        var bar = Bar();
        Presence.SetArrive(bar, Grow());
        Motion.SetStates(bar, [new MotionState { When = ".on", Motion = Linear().Opacity(.5) }, new MotionState { When = ".off", Motion = Linear().Y(5) }]);
        Add(AnimationThread.PreferCompositor, bar);
        bar.Classes.Add("on");
        Run(5);
        Assert.Empty(Holders(bar));

        Run(30);
        Assert.Single(Holders(bar));
        Assert.Equal(.5, MirrorOf(bar).Opacity, 2);
    }

    [AvaloniaFact]
    public void AStateWhosePropertyAUIThreadArrivalTookGetsItBackAsItReturns()
    {
        var bar = Bar();
        SetOn(bar, Linear().Scale(1.5));
        Add(AnimationThread.PreferCompositor, bar);
        bar.Classes.Add("on");
        Run(12);

        Presence.SetEnter(bar, Linear(160).Scale(from: .5, to: 1).Blur(0));
        bar.IsVisible = false;
        bar.IsVisible = true;
        Run(9);
        Assert.InRange(Box(bar).Width, 35, 40);

        Run(15);
        Assert.Equal(new Rect(70, 70, 60, 60), Box(bar));
        Assert.Single(Holders(bar));
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void AHoverAndAnEntranceThatCombineStandStillTogetherInAFreeze(bool entranceOnUIThread)
    {
        var frozen = new List<(CardFrame Before, CardFrame After)>();
        AssertDrawsAsTheUIThread(40, (bar, frame) =>
        {
            if (frame == 0)
            {
                var hover = Linear(400).Scale(1.5);
                var enter = Linear(800).Scale(from: .5, to: 1).X(from: -8, to: 0);
                Motion.SetHover(bar, entranceOnUIThread ? hover : hover.ShadowBlur(0));
                Presence.SetEnter(bar, entranceOnUIThread ? enter.Blur(0) : enter);
                Enter(bar);
                Commit(bar);
            }
            if (frame == 5)
                Hover(bar);
            if (frame == 10)
                frozen.Add((FrameOf(bar), Freeze(bar)));
        });

        Assert.All(frozen, freeze => Assert.Equal(freeze.Before, freeze.After));
    }

    [AvaloniaTheory]
    [InlineData("show")]
    [InlineData("EnterOnShow")]
    [InlineData("Wait")]
    [InlineData("Reveal")]
    [InlineData("restart")]
    public void AUIThreadArrivalTakesAStateMidwayAlongAndGivesItBack(string how)
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var bar = Bar();
        var slide = Linear(320).X(from: 40, to: 0).Blur(0);
        Control content = new Canvas { Width = 200, Height = 200, Children = { bar } };
        var leaving = new Border { Width = 5, Height = 5 };
        if (how == "Reveal")
            content = new ScrollViewer { Width = 200, Height = 200, Content = new StackPanel { Children = { new Border { Height = 300 }, content } } };
        if (how == "Wait")
        {
            Presence.SetMode(content, PresenceMode.Wait);
            Presence.SetExit(leaving, Linear(48).Opacity(0));
            ((Canvas)content).Children.Add(leaving);
        }
        PrestoAvalonia.SetThread(content, AnimationThread.PreferCompositor);
        SetOn(bar, Linear().Scale(1.5));
        if (how == "restart")
            Presence.SetArrive(bar, Linear(320).Blur(0));
        ShowWhite(content);
        if (how == "Reveal")
            Presence.SetReveal(bar, slide);
        else if (how != "restart")
            Presence.SetEnter(bar, slide);
        if (how == "EnterOnShow")
            Presence.SetEnterOnShow(content, true);
        if (how == "Reveal")
        {
            Enter(bar);
            Run(2);
        }
        bar.Classes.Add("on");
        Run(4);
        Assert.Single(Holders(bar));

        switch (how)
        {
            case "show" or "Wait":
                bar.IsVisible = false;
                if (how == "Wait")
                    ((Canvas)content).Children.Remove(leaving);
                bar.IsVisible = true;
                break;
            case "EnterOnShow":
                content.IsVisible = false;
                content.IsVisible = true;
                break;
            case "Reveal":
                ((ScrollViewer)content).Offset = new Vector(0, 300);
                break;
            default:
                Presence.SetArrive(bar, slide);
                break;
        }
        RunUntil(() =>
        {
            Tick();
            return XOf(bar) is > 10 and < 35;
        });

        Assert.Empty(Holders(bar));
        Run(5);
        Assert.Equal(100 + XOf(bar), Box(bar).Center.X, 1d);
        Assert.InRange(XOf(bar), 1, 35);
        Run(25);
        Assert.Single(Holders(bar));
        Assert.Equal(60, Box(bar).Width);
        Assert.Equal(0, XOf(bar));
        AssertJoinedUnnoted(log);
    }

    /// <summary>An entrance the compositor carries.</summary>
    private static AnimationBuilder Arrival => Linear(480).Scale(from: .5, to: 1).X(from: -8, to: 0);

    /// <summary>A hover the compositor cannot carry, for the shadow.</summary>
    private static AnimationBuilder Raise => Linear().Scale(1.5).ShadowBlur(0);

    private static bool PrefersCompositor(Visual visual) => PrestoAvalonia.GetThread(visual) == AnimationThread.PreferCompositor;

    [AvaloniaTheory]
    [InlineData("shadow", 10)]
    [InlineData("shadow", 35)]
    [InlineData("Lift", 10)]
    [InlineData("Lift", 35)]
    public void AHoverOnTheUIThreadTakesTheCompositorEntranceAlong(string recipe, int hovered)
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var began = new List<string>();
        AssertDrawsAsTheUIThread(60, (bar, frame) =>
        {
            if (frame == 0)
            {
                Motion.SetHover(bar, recipe == "Lift" ? Recipes.Lift() : Raise);
                Presence.SetEnter(bar, Arrival.OnBegin(_ => began.Add("begin")).OnComplete(_ => began.Add("complete")));
                Enter(bar);
                Assert.Equal(PrefersCompositor(bar), Holders(bar).Count == 1);
                Commit(bar);
            }
            if (frame == hovered)
            {
                Hover(bar);
                Assert.Empty(Holders(bar));
            }
            if (frame == hovered + 15)
                Hover(bar, over: false);
        });

        Assert.Equal(["begin", "complete", "begin", "complete"], began);
        Assert.DoesNotContain(log.Entries, entry => entry.Values.Contains("Presence") || entry.Message.Contains("multiply"));
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(80)]
    public void AStateThatHoldsOnTheUIThreadAtTheAttachTakesTheArrivalThereInTheSameTurn(double delay) =>
        AssertDrawsAsTheUIThread(45, (bar, frame) =>
        {
            if (frame == 0)
            {
                SetOn(bar, Raise);
                Presence.SetEnter(bar, Arrival.Delay(delay));
                bar.Classes.Add("on");
                Enter(bar);
                Assert.Empty(Holders(bar));
            }
            if (frame is > 0 and <= 25)
                Assert.Equal(60, Box(bar).Width, 1d);
            if (frame == 25)
                bar.Classes.Remove("on");
        });

    [AvaloniaTheory]
    [InlineData("X")]
    [InlineData("Opacity")]
    [InlineData("Background")]
    public void ACompletedArrivalThatRestsAwayFromTheBaseMovesWithAStateItCombinesWith(string property)
    {
        Border card = null!;
        AssertDrawsAsTheUIThread(50, (bar, frame) =>
        {
            card = bar;
            if (frame == 0)
            {
                Presence.SetEnter(bar, property switch
                {
                    "X" => Linear(80).X(20),
                    "Opacity" => Linear(80).Opacity(.5),
                    _ => Linear(80).Background(Brushes.Lime),
                });
                SetOn(bar, property switch
                {
                    "X" => Raise,
                    "Opacity" => Linear().Opacity(.2).ShadowBlur(0),
                    _ => Linear().Background(Brushes.Blue).ShadowBlur(0),
                });
                Enter(bar);
                Commit(bar);
            }
            if (frame == 10)
                bar.Classes.Add("on");
            if (frame == 11)
                Assert.Empty(Holders(bar));
            if (frame == 30)
                bar.Classes.Remove("on");
        });

        if (property != "X")
            return;
        // What the moved arrival holds keeps states that fit the compositor with it.
        SetOn(card, Linear().Scale(1.5));
        card.Classes.Add("on");
        Run(12);
        Assert.Empty(Holders(card));
        Assert.Equal(new Rect(90, 70, 60, 60), Box(card));
        Presence.SetEnter(card, null);
        Run(12);
        Assert.Single(Holders(card));
        Assert.Equal(new Rect(70, 70, 60, 60), Box(card));
    }

    [AvaloniaTheory]
    [InlineData(5, 6)]
    [InlineData(35, 42)]
    public void AHeldExitRightAfterItsArrivalMovedPlaysOnTheUIThreadAndBack(int hovered, int hidden)
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        AssertDrawsAsTheUIThread(hidden + 60, (bar, frame) =>
        {
            if (frame == 0)
            {
                Motion.SetHover(bar, Raise);
                Presence.SetEnter(bar, Arrival);
                Presence.SetExit(bar, Linear(320).Opacity(0).Y(40));
                Enter(bar);
                Commit(bar);
            }
            if (frame == hovered)
                Hover(bar);
            if (frame == hidden)
                bar.IsVisible = false;
            if (frame == hidden + 1)
                Assert.Empty(Holders(bar));
            if (frame == hidden + 8)
                bar.IsVisible = true;
            if (frame == hidden + 12)
                bar.IsVisible = false;
            if (frame == hidden + 50)
                Assert.False(bar.IsVisible);
        });
        Assert.DoesNotContain(log.Entries, entry => entry.Values.Contains("Presence") || entry.Message.Contains("multiply"));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHeldExitThatMovedOrFollowsAMovedArrivalStandsStillWithTheStateInAFreeze(bool afterArrival)
    {
        var frozen = new List<(CardFrame Before, CardFrame After)>();
        AssertDrawsAsTheUIThread(45, (bar, frame) =>
        {
            if (frame == 0)
            {
                SetOn(bar, Raise.Duration(400));
                Presence.SetExit(bar, Linear(800).X(40));
                if (afterArrival)
                    Presence.SetEnter(bar, Linear(800).Scale(from: .5, to: 1).X(from: -8, to: 0));
                Enter(bar);
                Commit(bar);
            }
            if (frame == (afterArrival ? 10 : 5))
            {
                bar.IsVisible = false;
                // Both start on the UI thread after the arrival, which moved.
                if (!afterArrival)
                    Commit(bar);
            }
            if (frame == (afterArrival ? 8 : 10))
                bar.Classes.Add("on");
            if (frame == 15)
            {
                Assert.Empty(Holders(bar));
                frozen.Add((FrameOf(bar), Freeze(bar)));
            }
        });

        Assert.All(frozen, freeze => Assert.Equal(freeze.Before, freeze.After));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACompositorHeldExitJoinsAStateOnTheUIThread(bool shown)
    {
        Border card = null!;
        AssertDrawsAsTheUIThread(40, (bar, frame) =>
        {
            card = bar;
            if (frame == 0)
            {
                SetOn(bar, Raise);
                Presence.SetExit(bar, Linear(320).X(40));
            }
            if (frame == 2)
            {
                bar.IsVisible = false;
                Commit(bar);
            }
            if (frame == 7)
            {
                Assert.Equal(PrefersCompositor(bar), Holders(bar).Count == 1);
                bar.Classes.Add("on");
                Assert.Empty(Holders(bar));
            }
            if (frame == 12 && shown)
                bar.IsVisible = true;
            if (frame == 25 && shown)
                bar.Classes.Remove("on");
        });

        Assert.Equal(shown, card.IsVisible);
        Run(1);
        if (shown)
            AssertNothingLeft(card);
    }

    [AvaloniaFact]
    public void AnArrivalThatMovesTakesTheExitItCombinesWithAlong()
    {
        var bar = Bar();
        Presence.SetArrive(bar, Linear(480).X(from: -20, to: 0).Opacity(from: .5, to: 1));
        Presence.SetExit(bar, Linear(480).Rotate(90));
        SetOn(bar, Linear().Opacity(.8).ShadowBlur(0));
        Add(AnimationThread.PreferCompositor, bar);
        Run(5);
        bar.IsVisible = false;
        Run(5);
        Assert.Equal(2, Holders(bar).Count);

        bar.Classes.Add("on");

        Assert.Empty(Holders(bar));
        Assert.Equal(3, Presto.GetAnimations(bar).Count);
    }

    [AvaloniaFact]
    public void ARebuildThatSendsAHeldStateToTheUIThreadTakesTheArrivalAlong()
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var bar = Bar();
        Presence.SetArrive(bar, Linear(480).X(from: -48, to: 0));
        SetOn(bar, Linear(80).Scale(1.5));
        bar.Classes.Add("on");
        Add(AnimationThread.PreferCompositor, bar);
        Run(10);
        Assert.Equal(2, Holders(bar).Count);

        SetOn(bar, Raise);
        Assert.Empty(Holders(bar));
        for (var frame = 0; frame < 25; frame++)
        {
            Run(1);
            Assert.Equal(60, Box(bar).Width, 1d);
            Assert.Equal(100 + XOf(bar), Box(bar).Center.X, 1d);
        }

        Assert.Equal(new Rect(70, 70, 60, 60), Box(bar));
        Assert.DoesNotContain(log.Entries, entry => entry.Message.Contains("multiply"));
    }

    [AvaloniaFact]
    public void AHideShownAgainAfterItMovedRestsWhereTheArrivalEnded()
    {
        var bar = Bar();
        bar.Background = Brushes.Blue;
        Presence.SetArrive(bar, Linear(48).X(40).Background(Brushes.Red));
        Presence.SetExit(bar, Linear().X(60).Background(Brushes.Lime));
        SetOn(bar, Raise);
        Add(AnimationThread.PreferCompositor, bar);
        Run(8);
        bar.IsVisible = false;
        Run(4);
        bar.Classes.Add("on");
        Run(1);
        Assert.Empty(Holders(bar));
        bar.IsVisible = true;
        Run(15);
        Assert.Equal(new Rect(110, 70, 60, 60), Box(bar));
        bar.Classes.Remove("on");
        Run(15);
        Assert.Equal(AtRest.Translate(new Vector(40, 0)), Box(bar));

        // It rests on the UI thread, where a compositor exit's offset would add to its own.
        bar.IsVisible = false;
        Run(5);
        Assert.Empty(Holders(bar));
        Assert.InRange(bar.TranslatePoint(default, WindowOf(bar))!.Value.X, 121, 139);
        Run(10);
        Assert.False(bar.IsVisible);
        AssertNothingLeft(bar);
    }

    [AvaloniaFact]
    public void AnEntranceHeldByWaitPlaysWithTheUIThreadStateThatHolds()
    {
        var bar = Bar();
        var calls = new List<string>();
        var leaving = new Border { Width = 5, Height = 5 };
        Presence.SetExit(leaving, Linear(80).Opacity(0));
        Presence.SetEnter(bar, Arrival.OnBegin(_ => calls.Add("begin")).OnComplete(_ => calls.Add("complete")));
        SetOn(bar, Linear().X(10).ShadowBlur(0));
        bar.Classes.Add("on");
        var canvas = Add(AnimationThread.PreferCompositor, leaving);
        Presence.SetMode(canvas, PresenceMode.Wait);

        canvas.Children.Remove(leaving);
        canvas.Children.Add(bar);
        Run(3);
        Assert.Equal(0, bar.Opacity);
        Assert.Empty(calls);
        Run(5);
        Assert.Equal(1, bar.Opacity);
        Assert.Empty(Holders(bar));
        Assert.Equal(40 * MirrorOf(bar).Scale, Box(bar).Width, 1d);

        Run(40);
        Assert.Equal(40, Box(bar).Width);
        Assert.Equal(["begin", "complete"], calls);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, "state", true)]
    [InlineData(AnimationThread.UIThread, "state", false)]
    [InlineData(AnimationThread.UIThread, "arrival", true)]
    [InlineData(AnimationThread.UIThread, "arrival", false)]
    [InlineData(AnimationThread.PreferCompositor, "state", true)]
    [InlineData(AnimationThread.PreferCompositor, "state", false)]
    [InlineData(AnimationThread.PreferCompositor, "arrival", true)]
    [InlineData(AnimationThread.PreferCompositor, "arrival", false)]
    [InlineData(AnimationThread.UIThread, "trigger", true)]
    [InlineData(AnimationThread.UIThread, "trigger", false)]
    [InlineData(AnimationThread.PreferCompositor, "trigger", true)]
    [InlineData(AnimationThread.PreferCompositor, "trigger", false)]
    public void AnElementsOwnMotionBesideALayoutMoveLogsNoMix(AnimationThread thread, string own, bool moveFirst)
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var bar = Bar();
        SetOn(bar, Raise);
        Add(thread, bar);
        if (own == "arrival")
            Presence.SetEnter(bar, Linear(320).Scale(from: .5, to: 1).ShadowBlur(0));
        _ = bar.AnimateLayout(320, Eases.None);

        if (!moveFirst)
            Play();
        Canvas.SetLeft(bar, 100);
        Run(3);
        if (moveFirst)
            Play();
        Run(5);

        Assert.IsType<LayoutTransition>(CompositorRegistry.Holder(bar, CompositorTrackKind.Translation));
        Assert.Contains(Presto.GetAnimations(bar, "Scale"), animation => !animation.Completed);
        Assert.DoesNotContain(log.Entries, entry => entry.Message.Contains("multiply"));

        void Play()
        {
            if (own == "state")
            {
                bar.Classes.Add("on");
            }
            else if (own == "trigger")
            {
                Animate.SetOnAttached(bar, Linear(320).Scale(1.5).ShadowBlur(0));
            }
            else
            {
                bar.IsVisible = false;
                bar.IsVisible = true;
            }
            Run(1);
        }
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, 3)]
    [InlineData(AnimationThread.UIThread, 25)]
    [InlineData(AnimationThread.PreferCompositor, 3)]
    [InlineData(AnimationThread.PreferCompositor, 25)]
    public void AHoverTakingOneChannelOfTheArrivalsMoveLeavesNothingStuckAndDoesNotJump(AnimationThread thread, int hovered)
    {
        var bar = Bar();
        Presence.SetArrive(bar, Linear(320).X(from: -60, to: 0).Y(from: 60, to: 0));
        Motion.SetHover(bar, Linear().Y(-10));
        Add(thread, bar);
        Run(8);
        Hover(bar);
        var last = Box(bar);
        for (var frame = 0; frame < hovered + 25; frame++)
        {
            if (frame == hovered)
                Hover(bar, over: false);
            Run(1);
            var box = Box(bar);
            Assert.InRange(Math.Abs(box.X - last.X) + Math.Abs(box.Y - last.Y), 0, 12);
            last = box;
        }
        Assert.Equal(AtRest, last);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AStateThatTookOverACompletedArrivalReturnsToTheBase(AnimationThread thread)
    {
        var bar = Bar();
        Presence.SetArrive(bar, Linear().X(10).Rotate(from: 90, to: 0));
        Motion.SetHover(bar, Linear().X(-10).Scale(1.5));
        Add(thread, bar);
        Run(15);
        Assert.Equal(AtRest.Translate(new Vector(10, 0)), Box(bar));

        Hover(bar);
        Run(15);
        Assert.Equal(new Rect(60, 70, 60, 60), Box(bar));
        Hover(bar, over: false);
        Run(15);

        Assert.Equal(AtRest, Box(bar));
    }

    public static TheoryData<AnimationThread, string, string> Exits
    {
        get
        {
            var data = new TheoryData<AnimationThread, string, string>();
            foreach (var thread in (AnimationThread[])[AnimationThread.UIThread, AnimationThread.PreferCompositor])
            {
                foreach (var exit in (string[])["held", "held blur", "ghost hide", "removed", "AnimateExit"])
                {
                    foreach (var order in (string[])["motion first", "presence first", "styled", "no arrival", "mid hover"])
                    {
                        // Those two differ only in what the detach does.
                        if (exit != "removed" && (order is "presence first" or "styled"))
                            continue;
                        data.Add(thread, exit, order);
                    }
                }
            }

            return data;
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Exits))]
    public void AnExitStartsWhereTheStateHasTheElement(AnimationThread thread, string how, string order)
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var bar = Bar();
        var hover = Linear().Scale(1.5).Background(Brushes.Blue).X(20);
        if (order is "motion first" or "mid hover")
            Motion.SetHover(bar, hover);
        if (order != "no arrival")
            Presence.SetArrive(bar, Linear(48).Scale(from: .5, to: 1).Background("#00ff00").Y(10));
        if (how == "ghost hide")
            Presence.SetHideMode(bar, PresenceHideMode.Ghost);
        var leave = how == "held blur" ? Linear(1600).Y(100).Blur(0) : Linear(1600).Y(100);
        if (how != "AnimateExit")
            Presence.SetExit(bar, leave);
        if (order is "presence first" or "no arrival")
            Motion.SetHover(bar, hover);
        var canvas = new Canvas { Width = 200, Height = 200 };
        if (order == "styled")
            canvas.Styles.Add(new Style(x => x.OfType<Border>()) { Setters = { new Setter(Motion.HoverProperty, hover) } });
        PrestoAvalonia.SetThread(canvas, thread);
        ShowWhite(canvas);
        canvas.Children.Add(bar);
        Tick();
        Run(5);
        Hover(bar);
        Run(order == "mid hover" ? 5 : 15);
        var before = Capture(canvas);

        if (how == "AnimateExit")
            Assert.NotNull(PrestoAvalonia.AnimateExit(bar, leave));
        if (how is "removed" or "AnimateExit")
            canvas.Children.Remove(bar);
        else
            bar.IsVisible = false;
        Tick();

        Assert.InRange(Difference(before, Capture(canvas)), 0, .6);
        Run(3);
        Assert.InRange(Difference(before, Capture(canvas)), 0, 12);
        if (how != "held blur")
            Assert.Empty(log.Entries);
        else
            Assert.DoesNotContain(log.Entries, entry => entry.Message.Contains("multiply"));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, true, 0)]
    [InlineData(AnimationThread.UIThread, false, 0)]
    [InlineData(AnimationThread.UIThread, true, 80)]
    [InlineData(AnimationThread.UIThread, false, 80)]
    [InlineData(AnimationThread.PreferCompositor, true, 0)]
    [InlineData(AnimationThread.PreferCompositor, false, 0)]
    [InlineData(AnimationThread.PreferCompositor, true, 80)]
    [InlineData(AnimationThread.PreferCompositor, false, 80)]
    public void AStateThatHoldsAsTheElementArrivesKeepsItsPropertiesFromTheArrival(AnimationThread thread, bool motionFirst, double delay)
    {
        var bar = Bar();
        bar.Classes.Add("on");
        MotionStates states = [new MotionState { When = ".on", Motion = Linear().Scale(1.5) }];
        if (motionFirst)
            Motion.SetStates(bar, states);
        Presence.SetArrive(bar, Linear().Scale(from: .5, to: 1).X(from: -48, to: 0).Delay(delay));
        if (!motionFirst)
            Motion.SetStates(bar, states);
        Add(thread, bar);

        for (var frame = 0; frame < 25; frame++)
        {
            Assert.Equal(60, Box(bar).Width, 1d);
            if (frame == 3)
                Assert.InRange(Box(bar).X, 20, 60);
            Run(1);
        }
        Assert.Equal(new Rect(70, 70, 60, 60), Box(bar));
        bar.Classes.Remove("on");
        Run(15);
        Assert.Equal(AtRest, Box(bar));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, false)]
    [InlineData(AnimationThread.UIThread, true)]
    [InlineData(AnimationThread.PreferCompositor, false)]
    [InlineData(AnimationThread.PreferCompositor, true)]
    public void AHideShownAgainMidExitKeepsTheStatesThatHold(AnimationThread thread, bool blur)
    {
        var bar = Bar();
        Presence.SetArrive(bar, Linear(48).Scale(from: .5, to: 1).Background(Brushes.Lime));
        Presence.SetExit(bar, blur ? Linear().X(40).Blur(0) : Linear().X(40));
        Motion.SetStates(bar, [new MotionState { When = ".on", Motion = Linear().Scale(1.5).Background(Brushes.Blue) }]);
        Add(thread, bar);
        Run(5);
        bar.Classes.Add("on");
        Run(15);

        bar.IsVisible = false;
        Tick();
        Run(5);
        Assert.InRange(Extent(bar, Colors.Blue)!.Value.X, 85, 100);
        bar.IsVisible = true;
        for (var frame = 0; frame < 15; frame++)
        {
            Run(1);
            Assert.Equal(60, Extent(bar, Colors.Blue)!.Value.Width, 1d);
        }

        Assert.Equal(new Rect(70, 70, 60, 60), Extent(bar, Colors.Blue));
        Assert.Equal(thread == AnimationThread.UIThread, bar.RenderTransform != null);
        bar.Classes.Remove("on");
        Run(15);
        Assert.Equal(AtRest, Box(bar));
    }

    [AvaloniaFact]
    public void AHideShownAgainMidExitLeavesALoopingRecolorRunning()
    {
        var bar = Bar();
        Presence.SetArrive(bar, Linear(48).Background(Brushes.Lime));
        Presence.SetExit(bar, Linear().X(40));
        Motion.SetStates(bar, [new MotionState { When = ".on", Motion = Linear().Background(Brushes.Blue).Loop().Alternate() }]);
        Add(AnimationThread.PreferCompositor, bar);
        Run(5);
        bar.Classes.Add("on");
        Run(5);

        bar.IsVisible = false;
        Run(5);
        bar.IsVisible = true;
        Run(15);

        Assert.Single(PlayingOn(bar));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AStateLeftDuringAnExitOnTheUIThreadDrawsOneScale(AnimationThread thread)
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var bar = Bar();
        Presence.SetExit(bar, Linear(480).X(40).Blur(0));
        Motion.SetStates(bar, [new MotionState { When = ".moved", Motion = Linear().X(-20) }, new MotionState { When = ".on", Motion = Linear().Scale(1.5) }]);
        Add(thread, bar);
        bar.Classes.AddRange(["moved", "on"]);
        Run(15);

        bar.IsVisible = false;
        Run(3);
        bar.Classes.Remove("on");
        Run(5);
        Assert.InRange(Box(bar).Width, 45, 55);
        Run(10);
        Assert.Equal(40, Box(bar).Width, 1d);
        Run(10);
        Assert.InRange(Box(bar).X, 110, 120);
        Assert.DoesNotContain(log.Entries, entry => entry.Message.Contains("multiply"));

        Run(10);
        Assert.False(bar.IsVisible);
        bar.Classes.Remove("moved");
        bar.IsVisible = true;
        Run(15);
        AssertNothingLeft(bar);
        Assert.Equal(AtRest, Box(bar));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AGhostHideLeavesTheStatesHeldOnTheirThread(AnimationThread thread)
    {
        var bar = Bar();
        Presence.SetExit(bar, Linear().X(40));
        Presence.SetHideMode(bar, PresenceHideMode.Ghost);
        Motion.SetStates(bar, [new MotionState { When = ".on", Motion = Linear().Scale(1.5) }]);
        Add(thread, bar);
        bar.Classes.Add("on");
        Run(15);

        bar.IsVisible = false;
        Run(15);
        bar.IsVisible = true;
        Run(1);

        Assert.Equal(new Rect(70, 70, 60, 60), Box(bar));
        Assert.Equal(thread == AnimationThread.PreferCompositor, Holders(bar).Count == 1);
        bar.Classes.Remove("on");
        Run(15);
        AssertNothingLeft(bar);
    }

    [AvaloniaFact]
    public void AnimateExitLeavesTheStatesOfAControlThatStaysOnTheirThread()
    {
        var bar = Bar();
        Motion.SetStates(bar, [new MotionState { When = ".on", Motion = Linear().Scale(1.5).X(20) }]);
        Add(AnimationThread.PreferCompositor, bar);
        bar.Classes.Add("on");
        Run(5);
        var scale = MirrorOf(bar).Scale;
        Assert.InRange(scale, 1.1, 1.3);

        PrestoAvalonia.AnimateExit(bar, Linear().Opacity(0));

        Assert.Null(bar.RenderTransform);
        Assert.Equal(scale, MirrorOf(bar).Scale, 6);
        Run(15);
        Assert.Equal(new Rect(90, 70, 60, 60), Box(bar));
        Assert.Single(Holders(bar));
        bar.Classes.Remove("on");
        Run(15);
        AssertNothingLeft(bar);
    }

    [AvaloniaFact]
    public void AnElementThatLeftInAStateAndComesBackIsOnTheCompositorAgain()
    {
        var bar = Bar();
        Presence.SetExit(bar, Linear().X(40));
        Motion.SetStates(bar, [new MotionState { When = ".on", Motion = Linear().Scale(1.5) }]);
        var canvas = Add(AnimationThread.PreferCompositor, bar);
        bar.Classes.Add("on");
        Run(15);

        canvas.Children.Remove(bar);
        Tick();
        canvas.Children.Add(bar);
        Run(1);

        Assert.Equal(new Rect(70, 70, 60, 60), Box(bar));
        Assert.Single(Holders(bar));
        Assert.Null(bar.RenderTransform);
    }

    [AvaloniaFact]
    public void APressOnScaleRunsBesideALayoutMove()
    {
        var bar = Bar();
        Motion.SetPress(bar, Linear().Scale(.5));
        Add(AnimationThread.PreferCompositor, bar);
        _ = bar.AnimateLayout(320, Eases.None);
        Canvas.SetLeft(bar, 100);
        Tick();
        WindowOf(bar).MouseDown(Inside, MouseButton.Left);
        Run(10);

        Assert.Equal(new Rect(100, 90, 20, 20), Box(bar));
        Run(12);
        Assert.Equal(new Rect(110, 90, 20, 20), Box(bar));
        WindowOf(bar).MouseUp(Inside, MouseButton.Left);
        Run(12);
        Assert.Equal(new Rect(100, 80, 40, 40), Box(bar));
        Assert.Empty(Holders(bar));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStateAndALayoutMoveTakeTheTranslationFromEachOther(bool returning)
    {
        var bar = Bar();
        // The turn lands upright; on a return it outlives the translation, so the return still settles.
        Motion.SetStates(bar, [new MotionState { When = ".on", Motion = Linear().Y(-20).Rotate(360) }]);
        Add(AnimationThread.PreferCompositor, bar);
        _ = bar.AnimateLayout(320, Eases.None);
        bar.Classes.Add("on");
        Run(15);
        if (returning)
        {
            bar.Classes.Remove("on");
            Run(3);
        }

        Canvas.SetLeft(bar, 130);
        Tick();
        Run(10);
        Assert.Equal(new Rect(105, 80, 40, 40), Box(bar));
        Assert.IsType<LayoutTransition>(CompositorRegistry.Holder(bar, CompositorTrackKind.Translation));

        // Mid-move, so the state starts where the move has the element.
        if (returning)
            bar.Classes.Add("on");
        else
            bar.Classes.Remove("on");
        Tick();
        Assert.Equal(105, Box(bar).X, 2d);
        Run(20);
        Assert.Equal(new Rect(130, returning ? 60 : 80, 40, 40), Box(bar));
        bar.Classes.Remove("on");
        Run(15);
        Assert.Equal(new Rect(130, 80, 40, 40), Box(bar));
        Assert.Empty(Holders(bar));
        Assert.Empty(Followers(Presto.Engine));
    }
}
