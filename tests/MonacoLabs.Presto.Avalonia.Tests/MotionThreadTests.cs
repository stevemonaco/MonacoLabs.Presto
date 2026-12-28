using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Logging;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Rendering.Composition;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="PrestoAvalonia.ThreadProperty"/> on <see cref="Motion"/> states: the one thread an element's states share, what they leave behind on the render thread, and how they move between threads.</summary>
public sealed class MotionThreadTests : CompositorTestBase
{
    private static readonly Rect AtRest = new(30, 40, 40, 20);

    private static AnimationBuilder Linear() => Presto.Build().Duration(160).Ease(Eases.None);

    private static AnimationBuilder Springy() => Presto.Build().Ease(Eases.Spring(stiffness: 120, damping: 12));

    private static MotionState State(string when, AnimationBuilder motion, AnimationBuilder? leave = null) => new() { When = when, Motion = motion, Leave = leave };

    private static Border Bar(AnimationThread thread, params MotionState[] states)
    {
        var bar = ShowBar();
        PrestoAvalonia.SetThread(bar, thread);
        Motion.SetStates(bar, [.. states]);
        return bar;
    }

    private static CompositorAnimation? On(Visual visual, CompositorTrackKind kind) => CompositorRegistry.Holder(visual, kind) as CompositorAnimation;

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    [InlineData(AnimationThread.Compositor)]
    public void StatesPlayOnTheThreadTheirElementAsksFor(AnimationThread thread)
    {
        var bar = Bar(thread, State(".on", Linear().X(20).Rotate(90).Opacity(.5)), State(".hot", Linear().Keyframes(k => k.Frame(f => f.Scale(1.5)).Frame(f => f.Scale(1.2))).Composition(Composition.Replace)));
        bar.Classes.AddRange(["on", "hot"]);
        Tick();
        Run(5);

        Assert.Equal(thread == AnimationThread.UIThread ? 0 : 2, Holders(bar).Count);
        Assert.Equal(thread == AnimationThread.UIThread ? 2 : 0, Presto.GetAnimations(bar).Count);
        Assert.InRange(XOf(bar), 5, 15);
        Run(20);
        Assert.Equal((20, 90, 1.2, .5), (MirrorOf(bar).X, MirrorOf(bar).Rotate, MirrorOf(bar).Scale, OpacityOf(bar)));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AStateDimsWithAScrimAndTakesItsOverlayAwayAtRest(AnimationThread thread)
    {
        var bar = Bar(thread, State(".dim", Linear().Scrim(.5)));
        bar.Classes.Add("dim");
        Tick();
        Run(20);

        Assert.Equal(thread != AnimationThread.UIThread, On(bar, CompositorTrackKind.Scrim) != null);
        Assert.Equal(.5, (double)Presto.Get(bar, "Scrim")!, 6);
        AssertNear(Color.FromRgb(128, 0, 0), Center(bar));

        bar.Classes.Remove("dim");
        Tick();
        Run(20);

        Assert.Equal(0d, Presto.Get(bar, "Scrim"));
        Assert.Null(ElementComposition.GetElementChildVisual(bar));
        Assert.Equal(Colors.Red, Center(bar));
    }

    public static TheoryData<string, string> Unfit => new()
    {
        { "property", "Width" },
        { "setting", "OnUpdate" },
        { "reduced", "SkewX" },
        { "leave", "OnUpdate" },
        { "keyframed brush", "Background" },
        { "channels", "states that move different parts of Translation (X, Y)" },
    };

    private static MotionState[] UnfitStates(string which) =>
    [
        State(".on", Linear().X(20)),
        which switch
        {
            "property" => State(".off", Linear().Width(90)),
            "setting" => State(".off", Linear().OnUpdate(_ => { })),
            "reduced" => State(".off", Linear().Opacity(.5).WhenReduced(reduced => reduced.SkewX(5))),
            "leave" => State(".off", Linear().Opacity(.5), Linear().OnUpdate(_ => { })),
            "keyframed brush" => State(".off", Linear().Keyframes(k => k.Frame(f => f.Background(Brushes.Blue)).Frame(f => f.Background(Brushes.Lime)))),
            _ => State(".off", Linear().Y(5)),
        },
    ];

    [AvaloniaTheory]
    [MemberData(nameof(Unfit))]
    public void OneStateTheCompositorCannotCarryMovesEveryStateToTheUIThreadAndIsNotedOnce(string which, string reason)
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var states = UnfitStates(which);
        var bar = Bar(AnimationThread.PreferCompositor, states);
        _ = Bar(AnimationThread.PreferCompositor, states);
        bar.Classes.Add("on");
        Run(5);

        Assert.Empty(Holders(bar));
        Assert.InRange(X(bar), 5, 15);
        Assert.Equal(["Border", "Motion", reason], Assert.Single(log.Entries).Values);
    }

    [AvaloniaFact]
    public void AStrictThreadThrowsWhereTheStateIsSet()
    {
        var bar = Bar(AnimationThread.Compositor);

        var thrown = Assert.Throws<NotSupportedException>(() => Motion.SetStates(bar, [.. UnfitStates("channels")]));
        Assert.Contains("states that move different parts of Translation (X, Y)", thrown.Message);

        bar.Classes.Add("on");
        Run(2);
        Assert.Empty(PlayingOn(bar));
    }

    [AvaloniaFact]
    public void AStrictThreadThrowsForACodeStateAndLeavesTheOthersPlaying()
    {
        var bar = Bar(AnimationThread.Compositor, State(".on", Linear().X(20)));

        Assert.Throws<NotSupportedException>(() => bar.While(".on", Linear().Width(90)));

        bar.Classes.Add("on");
        Run(15);
        Assert.Equal(20, On(bar, CompositorTrackKind.Translation)!.ScratchOf(bar)!.X);
        Assert.Equal(40, bar.Width);
    }

    [AvaloniaFact]
    public void AStrictThreadInheritedAtTheAttachThrowsThere()
    {
        var host = new Canvas();
        PrestoAvalonia.SetThread(host, AnimationThread.Compositor);
        ShowWhite(host);
        var bar = new Border();
        Motion.SetStates(bar, [State(".on", Linear().Width(90))]);

        Assert.Throws<NotSupportedException>(() => host.Children.Add(bar));
    }

    [AvaloniaFact]
    public void AStateAddedFromCodeOrAThreadSetLaterMovesTheHeldStatesAtTheNextRebuild()
    {
        var bar = Bar(AnimationThread.UIThread, State(".on", Linear().X(20)));
        bar.Classes.Add("on");
        Run(15);
        PrestoAvalonia.SetThread(bar, AnimationThread.PreferCompositor);
        Assert.Empty(Holders(bar));

        bar.While(".hot", Linear().Opacity(.5));
        Assert.NotNull(On(bar, CompositorTrackKind.Translation));
        Assert.Null(bar.RenderTransform);

        bar.While(".hot", Linear().SkewX(5));
        Assert.Empty(Holders(bar));
        Assert.Equal(20, X(bar));
    }

    [AvaloniaFact]
    public void AWinnerChangeStartsWhereTheElementIsDrawn()
    {
        var bar = Bar(AnimationThread.PreferCompositor, State(".on", Linear().X(32)), State(".hot", Linear().X(-32)));
        bar.Classes.Add("on");
        Tick();
        Run(5);
        var drawn = Box(bar).X;
        Assert.InRange(drawn, 42, 50);

        bar.Classes.Add("hot");
        Tick();
        Assert.Equal(drawn, Box(bar).X, 2d);
        Run(5);
        Assert.InRange(Box(bar).X, 15, 35);

        bar.Classes.Remove("hot");
        Run(15);
        Assert.Equal(62, Box(bar).X);
    }

    [AvaloniaFact]
    public void AFinishedReturnLeavesNothingAndTheElementsOwnValuesApply()
    {
        var bar = Bar(AnimationThread.PreferCompositor, State(".on", Linear().X(20).Scale(1.5).Rotate(45).Opacity(.5).Background(Brushes.Blue)));
        bar.Classes.Add("on");
        Run(15);
        Assert.Single(Holders(bar));

        bar.Classes.Remove("on");
        Run(15);

        AssertNothingLeft(bar);
        Assert.Equal(AtRest, Box(bar));
        bar.RenderTransform = new TranslateTransform(10, 0);
        bar.Opacity = 0;
        bar.Background = Brushes.Lime;
        Run(1);
        Assert.Equal(Colors.White, Center(bar));
        bar.Opacity = 1;
        Run(1);
        Assert.Equal(AtRest.Translate(new Vector(10, 0)), Extent(bar, Colors.Lime));
    }

    [AvaloniaFact]
    public void AReturnOfSomePropertiesLeavesTheLowerStatesHeld()
    {
        var bar = Bar(
            AnimationThread.PreferCompositor,
            State(".on", Linear().Scale(1.5)),
            State(".hot", Linear().Scale(.5).Opacity(.5).X(10).Background(Brushes.Blue)));
        bar.Classes.AddRange(["on", "hot"]);
        Run(15);

        bar.Classes.Remove("hot");
        Run(15);

        Assert.Equal(1.5, Assert.Single(Holders(bar)).ScratchOf(bar)!.Scale);
        Assert.Null(On(bar, CompositorTrackKind.Opacity));
        Assert.Equal(new Rect(20, 35, 60, 30), Box(bar));

        bar.Classes.Remove("on");
        Run(15);
        AssertNothingLeft(bar);
        Assert.Equal(AtRest, Box(bar));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStateTakingPartOfACompositionPropertyBringsTheRestOfItToRest(bool loops)
    {
        var motion = Linear().Y(-16);
        if (loops)
            motion.Loop().Alternate();
        var bar = Bar(AnimationThread.PreferCompositor, State(".on", motion));
        _ = bar.AnimateOnCompositor(new() { ["X"] = TweenValue.FromTo(32, 0), Duration = 320, Ease = Eases.None });
        Tick();
        Run(10);
        var x = XOf(bar);
        Assert.InRange(x, 12, 20);

        bar.Classes.Add("on");
        Tick();
        Run(5);
        Assert.Equal(loops ? 0 : x / 2, XOf(bar), 2d);
        Assert.InRange(MirrorOf(bar).Y, -11, -5);
        Run(loops ? 10 : 15);
        Assert.Equal(0, XOf(bar));

        bar.Classes.Remove("on");
        Run(15);
        AssertNothingLeft(bar);
    }

    [AvaloniaFact]
    public void AListSwapToAnotherPartOfACompositionPropertyReturnsTheOldPart()
    {
        var bar = Bar(AnimationThread.PreferCompositor, State(".on", Linear().X(20)));
        bar.Classes.Add("on");
        Run(15);

        Motion.SetStates(bar, [State(".on", Linear().Y(-10))]);
        Assert.Equal(20, XOf(bar));
        Run(15);

        Assert.Equal((0, -10), (XOf(bar), MirrorOf(bar).Y));
        bar.Classes.Remove("on");
        Run(15);
        AssertNothingLeft(bar);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ABrushReturnsToABaseThatIsMissingOrSet(bool missing)
    {
        var bar = Bar(AnimationThread.PreferCompositor, State(".on", Linear().Background(Brushes.Blue)));
        if (missing)
            bar.Background = null;
        bar.Classes.Add("on");
        Run(15);
        Assert.Equal(Colors.Blue, Center(bar));

        bar.Classes.Remove("on");
        Run(15);

        AssertNothingLeft(bar);
        Assert.Equal(missing ? Colors.White : Colors.Red, Center(bar));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ABaseBrushThatCannotBeTweenedIsShownAtOnce(AnimationThread thread)
    {
        var bar = Bar(thread, State(".on", Linear().Background(Brushes.Blue).X(20)));
        bar.Classes.Add("on");
        Run(15);
        var image = new ImageBrush(new RenderTargetBitmap(new PixelSize(4, 4)));
        bar.Background = image;

        bar.Classes.Remove("on");

        Assert.Same(image, bar.Background);
        Assert.Equal(20, XOf(bar));
        Run(15);
        AssertNothingLeft(bar);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, true)]
    [InlineData(AnimationThread.UIThread, false)]
    [InlineData(AnimationThread.PreferCompositor, true)]
    [InlineData(AnimationThread.PreferCompositor, false)]
    public void EnteringABrushStateOverABaseThatCannotBeTweenedShowsItsBrushAtOnce(AnimationThread thread, bool beforeStates)
    {
        var image = new ImageBrush(new RenderTargetBitmap(new PixelSize(4, 4)));
        var bar = ShowBar();
        PrestoAvalonia.SetThread(bar, thread);
        if (beforeStates)
            bar.Background = image;
        Motion.SetStates(bar, [State(".on", Linear().Background(Brushes.Blue).X(20))]);
        if (!beforeStates)
            bar.Background = image;

        bar.Classes.Add("on");
        Tick();
        Run(1);
        Assert.Equal(Colors.Blue, Center(bar));
        Run(4);
        Assert.InRange(XOf(bar), 5, 15);
        Run(15);
        Assert.Equal(20, XOf(bar));

        bar.Classes.Remove("on");
        Assert.Same(image, bar.Background);
        Run(15);
        AssertNothingLeft(bar);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ALoopingBrushStateEnteredOverABaseThatCannotBeTweenedHoldsItsBrush(AnimationThread thread)
    {
        var image = new ImageBrush(new RenderTargetBitmap(new PixelSize(4, 4)));
        var bar = Bar(thread, State(".on", Linear().Background(Brushes.Blue).Loop().Alternate()));
        bar.Background = image;

        bar.Classes.Add("on");
        for (var frame = 0; frame < 4; frame++)
        {
            Run(7);
            Assert.Equal(Colors.Blue, Center(bar));
        }

        bar.Classes.Remove("on");
        Assert.Same(image, bar.Background);
        Run(15);
        AssertNothingLeft(bar);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void ABaseBrushThatCannotBeTweenedIsShownAtOnceWhenItsStateIsReplacedByOneForTheOtherThread(AnimationThread from)
    {
        var bar = Bar(from, State(".on", Linear().Background(Brushes.Blue)));
        bar.Classes.Add("on");
        Run(15);
        var image = new ImageBrush(new RenderTargetBitmap(new PixelSize(4, 4)));
        bar.Background = image;
        PrestoAvalonia.SetThread(bar, from == AnimationThread.UIThread ? AnimationThread.PreferCompositor : AnimationThread.UIThread);

        Motion.SetStates(bar, [State(".on", Linear().X(20))]);

        Assert.Same(image, bar.Background);
        Run(15);
        Assert.Equal(20, X(bar));
        Assert.Empty(Holders(bar));
    }

    [AvaloniaFact]
    public void ABaseBrushTheCompositorCannotReachWhenTheStateIsSetKeepsTheUIThread()
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var bar = Bar(AnimationThread.PreferCompositor);
        bar.Background = new ImageBrush(new RenderTargetBitmap(new PixelSize(4, 4)));

        Motion.SetStates(bar, [State(".on", Linear().Background(Brushes.Blue))]);

        Assert.Equal("Background", Assert.Single(log.Entries).Values[2]);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ARebuildThatChangesTheThreadGoesOnFromWhereTheElementIsDrawn(bool toCompositor)
    {
        // Skew, which only the UI thread carries, stays out of play.
        MotionState[] carried = [State(".on", Linear().X(32).Background(Brushes.Blue)), State(".hot", Linear().Opacity(.5))];
        MotionState[] uncarried = [.. carried, State(".off", Linear().SkewX(5))];
        var bar = Bar(AnimationThread.PreferCompositor, toCompositor ? uncarried : carried);
        bar.Classes.AddRange(["on", "hot"]);
        Run(15);
        bar.Classes.Remove("hot");
        bar.Classes.Add("cold");
        Tick();
        Run(5);
        var opacity = OpacityOf(bar);
        Assert.InRange(opacity, .6, .9);

        Motion.SetStates(bar, [.. toCompositor ? carried : uncarried, State(".cold", Linear().Rotate(90))]);
        Assert.Equal(toCompositor, On(bar, CompositorTrackKind.Translation) != null);
        Assert.Equal(toCompositor, bar.RenderTransform == null);
        Assert.Equal((32, opacity), (XOf(bar), OpacityOf(bar)));
        Run(1);
        var drawn = Row(bar, 50)[80];
        Assert.Equal((255, true), (drawn.B, drawn.R < 120));
        Assert.InRange(OpacityOf(bar), opacity, opacity + .1);
        Run(15);
        Assert.Equal((32, 1), (XOf(bar), OpacityOf(bar)));

        bar.Classes.Remove("on");
        bar.Classes.Remove("cold");
        Run(15);
        AssertNothingLeft(bar);
        Assert.Equal(AtRest, Box(bar));
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void AThreadChangeDuringAReturnInSlowMotionEndsAtRest(bool springy)
    {
        MotionState[] states = [State(".on", (springy ? Springy() : Linear()).Scale(1.5))];
        Presto.Engine.Speed = .1;
        try
        {
            var bar = Bar(AnimationThread.UIThread, states);
            bar.Classes.Add("on");
            Run(springy ? 150 : 40);
            bar.Classes.Remove("on");
            Run(10);

            PrestoAvalonia.SetThread(bar, AnimationThread.PreferCompositor);
            Motion.SetStates(bar, [.. states]);
            Presto.Engine.Speed = 1;
            Run(250);

            AssertNothingLeft(bar);
            Assert.Equal(AtRest, Box(bar));
        }
        finally
        {
            Presto.Engine.Speed = 1;
        }
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, "opted out")]
    [InlineData(AnimationThread.UIThread, "leave opted out")]
    [InlineData(AnimationThread.UIThread, "delayed")]
    [InlineData(AnimationThread.UIThread, "leave delayed")]
    [InlineData(AnimationThread.UIThread, "two changes in one frame")]
    [InlineData(AnimationThread.UIThread, "thread change")]
    [InlineData(AnimationThread.Compositor, "opted out")]
    [InlineData(AnimationThread.Compositor, "leave opted out")]
    [InlineData(AnimationThread.Compositor, "delayed")]
    [InlineData(AnimationThread.Compositor, "leave delayed")]
    [InlineData(AnimationThread.Compositor, "two changes in one frame")]
    [InlineData(AnimationThread.Compositor, "thread change")]
    public void ASpringyStateStartsFromRestWhen(AnimationThread thread, string kind)
    {
        var hot = Springy().X(0);
        var leave = Springy();
        _ = kind switch
        {
            "opted out" => hot.PreserveVelocity(false),
            "leave opted out" => leave.PreserveVelocity(false),
            "delayed" => hot.Delay(100),
            "leave delayed" => leave.Delay(100),
            _ => hot,
        };
        MotionState[] states = [State(".on", Springy().X(100), leave), State(".mid", Springy().X(50)), State(".hot", hot)];
        var bar = Bar(thread, states);
        bar.Classes.Add("on");
        Play(100);
        var stood = XOf(bar);

        if (kind == "two changes in one frame")
            bar.Classes.Add("mid");
        if (kind == "thread change")
        {
            PrestoAvalonia.SetThread(bar, thread == AnimationThread.UIThread ? AnimationThread.Compositor : AnimationThread.UIThread);
            Motion.SetStates(bar, [.. states]);
        }
        if (kind.StartsWith("leave"))
            bar.Classes.Remove("on");
        else
            bar.Classes.Add("hot");

        for (var i = 0; i < 20; i++)
        {
            Play(10);
            Assert.InRange(XOf(bar), 0, stood);
        }
        Assert.InRange(XOf(bar), 0, stood - 5);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.Compositor)]
    public void AReducedFormThatIsNotASpringPlaysAsItWould(AnimationThread thread)
    {
        Presto.Defaults.ReducedMotion = true;
        var bar = Bar(thread, State(".on", Linear().X(100)), State(".hot", Springy().X(0).WhenReduced(reduced => reduced.X(0).Duration(160).Ease(Eases.None))));
        bar.Classes.Add("on");
        Play(80);
        var stood = XOf(bar);

        bar.Classes.Add("hot");
        Play(80);
        Assert.InRange(XOf(bar), stood * .4, stood * .52);
        Play(90);
        Assert.Equal(0, XOf(bar));
    }

    [AvaloniaFact]
    public void ALoopingSpringyStateStillsTheChannelItTakesAlong()
    {
        var bar = Bar(AnimationThread.Compositor, State(".on", Springy().Y(-16).Loop().Alternate()));
        _ = bar.AnimateOnCompositor(new() { ["X"] = TweenValue.FromTo(32, 0), Duration = 320, Ease = Eases.None });
        Run(10);

        bar.Classes.Add("on");
        for (var i = 0; i < 20; i++)
        {
            Run(1);
            Assert.Equal(0, XOf(bar));
        }
    }

    [AvaloniaFact]
    public void AnUncarriablePropertyLeftByARemovedStateReturnsOnTheUIThread()
    {
        var bar = Bar(AnimationThread.PreferCompositor, State(".on", Linear().Width(80)));
        bar.Classes.Add("on");
        Run(15);

        Motion.SetStates(bar, [State(".on", Linear().X(20))]);
        Run(5);

        Assert.InRange(bar.Width, 50, 75);
        Run(10);
        Assert.Equal(40, bar.Width);
        Assert.Equal(20, X(bar));
    }

    [AvaloniaFact]
    public void AStateThatHoldsAtTheAttachIsDrawnInTheFirstFrameAndPlaysNothing()
    {
        var canvas = new Canvas();
        ShowWhite(new Border { Width = 200, Height = 100, Child = canvas });
        PrestoAvalonia.SetThread(canvas, AnimationThread.PreferCompositor);
        var bar = new Border { Width = 40, Height = 20, Background = Brushes.Red };
        bar.Classes.Add("on");
        Motion.SetStates(bar, [State(".on", Linear().X(20).Opacity(.5)), State(".hot", Linear().Background(Brushes.Blue))]);

        canvas.Children.Add(bar);
        for (var frame = 0; frame < 5; frame++)
        {
            Tick(frame == 0 ? 0 : Frame);
            var row = Row(bar, 10);
            Assert.Equal((Colors.White, Colors.White), (row[19], row[60]));
            Assert.Equal(128, row[20].G, 2d);
            Assert.Equal(128, row[59].G, 2d);
            Frames.Advance(Frame);
        }

        Assert.Single(Holders(bar));
        Assert.Empty(PlayingOn(bar));
    }
}
