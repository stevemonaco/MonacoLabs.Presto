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
            if (frame == hovered) Hover(bar, over: false);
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
            foreach (var exit in (string[])["held", "held blur", "ghost hide", "removed", "AnimateExit"])
            foreach (var order in (string[])["motion first", "presence first", "styled", "no arrival", "mid hover"])
            {
                // Those two differ only in what the detach does.
                if (exit != "removed" && (order is "presence first" or "styled")) continue;
                data.Add(thread, exit, order);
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
        if (order is "motion first" or "mid hover") Motion.SetHover(bar, hover);
        if (order != "no arrival") Presence.SetArrive(bar, Linear(48).Scale(from: .5, to: 1).Background("#00ff00").Y(10));
        if (how == "ghost hide") Presence.SetHideMode(bar, PresenceHideMode.Ghost);
        var leave = how == "held blur" ? Linear(1600).Y(100).Blur(0) : Linear(1600).Y(100);
        if (how != "AnimateExit") Presence.SetExit(bar, leave);
        if (order is "presence first" or "no arrival") Motion.SetHover(bar, hover);
        var canvas = new Canvas { Width = 200, Height = 200 };
        if (order == "styled") canvas.Styles.Add(new Style(x => x.OfType<Border>()) { Setters = { new Setter(Motion.HoverProperty, hover) } });
        PrestoAvalonia.SetThread(canvas, thread);
        ShowWhite(canvas);
        canvas.Children.Add(bar);
        Tick();
        Run(5);
        Hover(bar);
        Run(order == "mid hover" ? 5 : 15);
        var before = Capture(canvas);

        if (how == "AnimateExit") Assert.NotNull(PrestoAvalonia.AnimateExit(bar, leave));
        if (how is "removed" or "AnimateExit") canvas.Children.Remove(bar);
        else bar.IsVisible = false;
        Tick();

        Assert.InRange(Difference(before, Capture(canvas)), 0, .6);
        Run(3);
        Assert.InRange(Difference(before, Capture(canvas)), 0, 12);
        if (how != "held blur") Assert.Empty(log.Entries);
        else Assert.DoesNotContain(log.Entries, entry => entry.Message.Contains("multiply"));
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
        if (motionFirst) Motion.SetStates(bar, states);
        Presence.SetArrive(bar, Linear().Scale(from: .5, to: 1).X(from: -48, to: 0).Delay(delay));
        if (!motionFirst) Motion.SetStates(bar, states);
        Add(thread, bar);

        for (var frame = 0; frame < 25; frame++)
        {
            Assert.Equal(60, Box(bar).Width, 1d);
            if (frame == 3) Assert.InRange(Box(bar).X, 20, 60);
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
        if (returning) bar.Classes.Add("on");
        else bar.Classes.Remove("on");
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
