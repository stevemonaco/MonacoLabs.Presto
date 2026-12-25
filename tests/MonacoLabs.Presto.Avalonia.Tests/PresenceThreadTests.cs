using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Logging;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="PrestoAvalonia.ThreadProperty"/> on <see cref="Presence"/>: arrivals and exits play on the render thread, and an exit takes over from where the render thread drew them.</summary>
public sealed class PresenceThreadTests : CompositorTestBase
{
    private static AnimationBuilder Arrival(double x = 100) => Presto.Build().X(from: x, to: 0).Opacity(from: 0, to: 1).Duration(200).Ease("linear");

    private static AnimationBuilder Exit => Presto.Build().X(to: 100).Duration(200).Ease("linear");

    // The same move on an exit the compositor cannot carry.
    private static AnimationBuilder BlurExit => Exit.Blur(to: 1);

    private static CompositorAnimation? OnCompositor(Visual visual) =>
        CompositorRegistry.Holder(visual, CompositorTrackKind.Translation) as CompositorAnimation;

    private static Border Bar() => new() { Width = 50, Height = 20, Background = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Left };

    /// <summary>A loaded white 200x200 window whose panel asks for <paramref name="thread"/>, with a bar that has arrived into it with <paramref name="arrive"/> set.</summary>
    private static (StackPanel Panel, Border Bar) Arrive(AnimationBuilder? arrive = null, Action<Border>? decorate = null, AnimationThread thread = AnimationThread.PreferCompositor)
    {
        var panel = new StackPanel { [PrestoAvalonia.ThreadProperty] = thread, Children = { new Border { Height = 10 } } };
        ShowWhite(panel);
        var bar = Bar();
        Presence.SetArrive(bar, arrive ?? Arrival());
        decorate?.Invoke(bar);
        panel.Children.Add(bar);
        Tick();
        return (panel, bar);
    }

    // Green of a red bar at opacity o over white is 255 * (1 - o).
    private static double Drawn(Visual visual, int x, int y) => 1 - (Row(visual, y)[x].G / 255d);

    private static int Left(Visual visual, int y = 15) => Array.FindIndex(Row(visual, y), pixel => pixel != Colors.White);

    [AvaloniaTheory]
    [InlineData("Initial")]
    [InlineData("Enter")]
    [InlineData("Arrive")]
    public void AnArrivalPlaysOnTheThreadItsElementAsksFor(string property)
    {
        var bar = Bar();
        switch (property)
        {
            case "Initial":
                Presence.SetInitial(bar, Arrival());
                break;
            case "Enter":
                Presence.SetEnter(bar, Arrival());
                break;
            default:
                Presence.SetArrive(bar, Arrival());
                break;
        }
        var panel = new StackPanel { [PrestoAvalonia.ThreadProperty] = AnimationThread.PreferCompositor, Children = { new Border { Height = 10 } } };
        if (property != "Enter")
            panel.Children.Add(bar);
        ShowWhite(panel);
        if (property == "Enter")
            panel.Children.Add(bar);
        Tick();

        Assert.NotNull(OnCompositor(bar));
        Assert.Empty(Presto.GetAnimations(bar));
        Assert.InRange(Drawn(bar, 125, 15), 0, .05);
        Run(6);
        Assert.InRange(Drawn(bar, 80, 15), .4, .7);
        Run(10);
        Assert.Equal(new Rect(0, 10, 50, 20), Box(bar));
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread)]
    [InlineData(AnimationThread.PreferCompositor)]
    public void AListStaggersByArrivalOrderOnEitherThread(AnimationThread thread)
    {
        var rows = new List<Border>();
        var staggered = Presto.Build().X(from: 100, to: 0).Duration(100).Delay(Presto.Stagger(100)).Ease("linear");
        var items = new ObservableCollection<string>();
        var list = new ItemsControl
        {
            [PrestoAvalonia.ThreadProperty] = thread,
            ItemsSource = items,
            ItemTemplate = new FuncDataTemplate<string>((_, _) =>
            {
                var row = Bar();
                Presence.SetEnter(row, staggered);
                rows.Add(row);
                return row;
            }),
        };
        ShowWhite(list);

        items.Add("a");
        items.Add("b");
        items.Add("c");
        Tick();
        Run(9);

        Assert.Equal(thread == AnimationThread.PreferCompositor, OnCompositor(rows[0]) != null);
        Assert.Equal(0, XOf(rows[0]));
        Assert.InRange(XOf(rows[1]), 40, 80);
        Assert.Equal(100, XOf(rows[2]));
    }

    [AvaloniaTheory]
    [InlineData("arrival")]
    [InlineData("arrival from the last")]
    [InlineData("exit")]
    [InlineData("hide")]
    public void ABatchOfFortyRowsCompilesOnce(string batch)
    {
        var overshoot = Eases.OutBack();
        var eased = 0;
        var arrives = batch.StartsWith("arrival", StringComparison.Ordinal);
        var from = batch == "arrival from the last" ? StaggerFrom.Last : StaggerFrom.First;
        var builder = Presto.Build().X(100).Y(50).Duration(200).Delay(Presto.Stagger(10, new() { From = from })).Ease((Ease)(p =>
        {
            eased++;
            return overshoot(p);
        }));

        var alone = Eased(1);
        var member = Eased(2) - alone;

        Assert.InRange(member, 1, alone / 10);
        Assert.Equal(alone + (39 * member), Eased(40));

        int Eased(int rows)
        {
            var panel = new StackPanel { [PrestoAvalonia.ThreadProperty] = AnimationThread.PreferCompositor, Children = { new Border { Height = 10 } } };
            ShowWhite(panel);
            eased = 0;
            for (var i = 0; i < rows; i++)
            {
                var row = new Border { Height = 4, Background = Brushes.Red };
                if (arrives)
                    Presence.SetEnter(row, builder);
                else
                    Presence.SetExit(row, builder);
                panel.Children.Add(row);
            }
            Dispatcher.UIThread.RunJobs();
            if (arrives)
                return eased;

            Assert.Equal(0, eased);
            if (batch == "hide")
            {
                Presence.SetExitOnHide(panel, true);
                panel.IsVisible = false;
                Dispatcher.UIThread.RunJobs();
                return eased;
            }
            panel.Children.Clear();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(rows, Ghosts(panel).Count);
            return eased;
        }
    }

    [AvaloniaFact]
    public void ReversingOneMemberOfABatchLeavesTheOthersAsTheyWere()
    {
        var panel = new StackPanel { [PrestoAvalonia.ThreadProperty] = AnimationThread.PreferCompositor, Children = { new Border { Height = 10 } } };
        ShowWhite(panel);
        var arrival = Presto.Build().X(from: 100, to: 20).Y(from: 0, to: 0).Duration(160).Delay(Presto.Stagger(160)).Ease("linear");
        Border[] rows = [Bar(), Bar(), Bar()];
        foreach (var row in rows)
            Presence.SetEnter(row, arrival);
        panel.Children.AddRange(rows);
        Tick();
        int[] Lefts() => Array.ConvertAll(rows, row => Left(row, 20 + (20 * Array.IndexOf(rows, row))));

        Run(5);
        Assert.InRange(Lefts()[0], 50, 75);
        Assert.Equal([100, 100], Lefts()[1..]);

        OnCompositor(rows[0])!.Reverse();
        Run(10);
        Assert.Equal(100, Lefts()[0]);
        Assert.InRange(Lefts()[1], 50, 75);
        Assert.Equal(100, Lefts()[2]);

        Run(20);
        Assert.Equal([100, 20, 20], Lefts());
    }

    [AvaloniaFact]
    public void LeavingOrReplayingRevertsTheArrivalAndRemoveCancelsIt()
    {
        var (panel, bar) = Arrive();
        Run(3);
        var first = OnCompositor(bar)!;

        Presence.SetArrive(bar, Arrival(50));
        var second = OnCompositor(bar)!;
        Assert.NotSame(first, second);
        Assert.Equal(50, second.ScratchOf(bar)!.X);
        Assert.Equal(0, first.CurrentTime);

        panel.Children.Remove(bar);
        Assert.Null(OnCompositor(bar));
        Assert.Equal(1, bar.Opacity);

        panel.Children.Add(bar);
        Assert.NotNull(OnCompositor(bar));
        Presto.Remove(bar);
        Assert.Null(OnCompositor(bar));

        Presence.SetArrive(bar, null);
        panel.Children.Remove(bar);
        panel.Children.Add(bar);
        Tick();
        Assert.Equal(new Rect(0, 10, 50, 20), Box(bar));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AHeldExitStartsWhereTheArrivalWasDrawn(bool blur)
    {
        var (_, bar) = Arrive(decorate: bar => Presence.SetExit(bar, blur ? BlurExit : Exit));
        Run(6);
        var arrival = OnCompositor(bar)!;
        var mirror = arrival.ScratchOf(bar)!;
        var (x, opacity) = (mirror.X, mirror.Opacity);
        Assert.InRange(x, 30, 80);

        bar.IsVisible = false;

        Assert.True(bar.IsVisible);
        if (blur)
        {
            Assert.Null(OnCompositor(bar));
            Assert.Equal(x, X(bar), 1d);
            Assert.Equal(opacity, bar.Opacity, .01);
        }
        else
        {
            Assert.NotSame(arrival, OnCompositor(bar));
            Assert.Equal(x, OnCompositor(bar)!.ScratchOf(bar)!.X, 1d);
            Assert.Equal(0d, X(bar));
        }
        Tick();
        Assert.Equal(opacity, Drawn(bar, (int)x + 25, 15), .05);

        RunUntil(() => !bar.IsVisible);
        Assert.Null(OnCompositor(bar));
        Assert.Equal(0d, X(bar));
        Assert.Equal(1, bar.Opacity);
    }

    [AvaloniaFact]
    public void AnExitOfSomePropertiesLeavesTheRestToTheArrivalUntilTheElementHides()
    {
        var (_, bar) = Arrive(decorate: bar => Presence.SetExit(bar, Presto.Build().Opacity(to: 0).Duration(200).Ease("linear")));
        Run(6);
        var arrival = OnCompositor(bar)!;

        bar.IsVisible = false;
        Run(3);

        Assert.Same(arrival, OnCompositor(bar));
        Assert.NotSame(arrival, CompositorRegistry.Holder(bar, CompositorTrackKind.Opacity));
        Assert.InRange(arrival.ScratchOf(bar)!.X, 5, 50);

        RunUntil(() => !bar.IsVisible);
        Assert.Null(OnCompositor(bar));
        Assert.Null(CompositorRegistry.Holder(bar, CompositorTrackKind.Opacity));
        Assert.Equal(1, bar.Opacity);
    }

    [AvaloniaFact]
    public void AnElementItsArrivalStillDrawsAtOpacityZeroHidesAtOnce()
    {
        var (_, bar) = Arrive(Arrival().Delay(1000), bar => Presence.SetExit(bar, Exit));
        Run(3);
        Assert.Equal(1, bar.Opacity);

        bar.IsVisible = false;

        Assert.False(bar.IsVisible);
    }

    [AvaloniaFact]
    public void NoFrameShowsTheElementAtRestWhenItsHeldExitEnds()
    {
        var (_, bar) = Arrive(decorate: bar => Presence.SetExit(bar, Presto.Build().Opacity(to: 0).Duration(100).Ease("linear")));
        Run(15);
        Assert.Equal(1, Drawn(bar, 25, 15), .01);

        bar.IsVisible = false;
        var drawn = 1.1;
        for (var i = 0; i < 12; i++)
        {
            Run(1);
            var now = Drawn(bar, 25, 15);
            Assert.True(now <= drawn, $"Frame {i} drew {now} after {drawn}.");
            drawn = now;
        }
        Assert.False(bar.IsVisible);
        Assert.Equal(0, drawn);
    }

    [AvaloniaFact]
    public void AStrictThreadThrowsForAHeldExitTheCompositorCannotCarryAndHoldsNothing()
    {
        var (panel, bar) = Arrive(decorate: bar => Presence.SetExit(bar, BlurExit));
        panel.SetValue(PrestoAvalonia.ThreadProperty, AnimationThread.Compositor);
        Run(15);

        Assert.Throws<NotSupportedException>(() => bar.IsVisible = false);

        Assert.False(bar.IsVisible);
        Assert.False(bar.IsAnimating(Visual.IsVisibleProperty));
        Assert.Null(Presto.Engine._head);
    }

    [AvaloniaFact]
    public void AHeldTextExitStaysOnTheUIThread()
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var block = new TextBlock { Text = "Hello there", [TextReveal.PiecesProperty] = TextPieces.Words, [PrestoAvalonia.ThreadProperty] = AnimationThread.PreferCompositor };
        Presence.SetExit(block, Presto.Build().Opacity(to: 0).Duration(100));
        ShowWhite(block);

        block.IsVisible = false;

        Assert.True(block.IsVisible);
        Assert.Contains(block.GetVisualDescendants().OfType<TextPiece>(), piece => Presto.GetAnimations(piece).Count > 0);
        Assert.All(block.GetVisualDescendants().Prepend(block), visual => Assert.Null(CompositorRegistry.Holder(visual, CompositorTrackKind.Opacity)));
        Assert.Empty(log.Entries);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASplitBlocksPieceGhostsStayOnTheUIThreadAndItsWholeGhostDoesNot(bool reduced)
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        Presto.Defaults.ReducedMotion = reduced;
        var block = new TextBlock { Text = "Hello there", [TextReveal.PiecesProperty] = TextPieces.Words, [PrestoAvalonia.ThreadProperty] = AnimationThread.PreferCompositor };
        Presence.SetExit(block, Presto.Build().Opacity(to: 0).Duration(100).WhenReduced(b => b.Opacity(to: 0)));
        var panel = new StackPanel { Children = { block } };
        ShowWhite(panel);

        panel.Children.Remove(block);
        Tick();

        var ghosts = Assert.Single(Ghosts(panel)).GetVisualDescendants().OfType<Image>().ToList();
        Assert.Equal(reduced ? 1 : 2, ghosts.Count);
        Assert.All(ghosts, ghost => ExitOf(ghost, reduced ? AnimationThread.PreferCompositor : AnimationThread.UIThread));
        Assert.Empty(log.Entries);
    }

    [AvaloniaTheory]
    [InlineData("inherited")]
    [InlineData("style")]
    [InlineData("item")]
    public void AGhostPlaysOnTheThreadItsElementAskedForAsItLeft(string from)
    {
        var bar = Bar();
        Presence.SetExit(bar, Presto.Build().Opacity(to: 0).Duration(200));
        var items = new ObservableCollection<string> { "a" };
        Control host = from == "item" ? new ItemsControl { ItemsSource = items, ItemTemplate = new FuncDataTemplate<string>((_, _) => bar) } : new StackPanel { Children = { bar } };
        if (from == "style")
            host.Styles.Add(new Style(x => x.OfType<Border>()) { Setters = { new Setter(PrestoAvalonia.ThreadProperty, AnimationThread.PreferCompositor) } });
        else
            PrestoAvalonia.SetThread(host, AnimationThread.PreferCompositor);
        ShowWhite(host);

        if (from == "item")
            items.Clear();
        else
            ((Panel)host).Children.Clear();
        Tick();

        ExitOf(Assert.Single(GhostImages(host)), AnimationThread.PreferCompositor);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnExitTheCompositorCannotCarryFallsBackAndIsNotedForItsElement(bool hide)
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var (panel, bar) = Arrive(decorate: bar => Presence.SetExit(bar, BlurExit));
        Run(15);

        if (hide)
            bar.IsVisible = false;
        else
            panel.Children.Remove(bar);
        Tick();

        Assert.Single(Presto.GetAnimations(hide ? bar : Assert.Single(GhostImages(panel))));
        Assert.Equal(["Border", "Presence", "Blur"], Assert.Single(log.Entries).Values);
    }

    [AvaloniaFact]
    public void AnimateExitOnTheCompositorCanBeAwaitedAfterItsGhostHasGone()
    {
        var (panel, bar) = Arrive(Presto.Build().Opacity(to: 1).Duration(1));
        var exit = PrestoAvalonia.AnimateExit(bar, Presto.Build().Opacity(to: 0).Duration(100))!;
        panel.Children.Remove(bar);
        var ghost = Assert.Single(GhostImages(panel));

        Run(10);

        Assert.True(exit.OnCompositor);
        Assert.Empty(Ghosts(panel));
        Assert.Null(FadeOf(ghost));
        Assert.True(exit.Then().IsCompletedSuccessfully);
    }

    [AvaloniaTheory]
    [InlineData("X")]
    [InlineData("Scale")]
    [InlineData("Rotate")]
    public void AGhostOfATransformedElementDrawsTheSameMidExitOnEitherThread(string property)
    {
        var ui = MidExit(AnimationThread.UIThread);
        var compositor = MidExit(AnimationThread.PreferCompositor);

        Assert.InRange(Difference(ui, compositor), 0, .05);

        byte[] MidExit(AnimationThread thread)
        {
            var bar = Bar();
            bar.RenderTransformOrigin = new RelativePoint(.2, 1, RelativeUnit.Relative);
            var panel = new StackPanel { [PrestoAvalonia.ThreadProperty] = thread, Children = { new Border { Height = 80 }, bar } };
            ShowWhite(panel);
            PrestoAvalonia.Set(bar, new() { ["X"] = 40, ["Y"] = 10, ["ScaleX"] = 1.5, ["ScaleY"] = .5 });

            var exit = PrestoAvalonia.AnimateExit(bar, Presto.Build().Property(property, property switch { "X" => 60, "Scale" => 2, _ => 90 }).Duration(200).Ease("linear"))!;
            panel.Children.Remove(bar);
            Tick();
            var start = Capture(panel);
            exit.UIThread?.Seek(100);
            exit.Compositor?.Seek(100);
            exit.Pause();
            Tick();

            Assert.Equal(thread == AnimationThread.PreferCompositor, exit.OnCompositor);
            var mid = Capture(panel);
            Assert.True(Difference(start, mid) > 1);
            return mid;
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGhostIsDrawnWhereTheArrivalWasDrawn(bool hide)
    {
        var (panel, bar) = Arrive(decorate: bar =>
        {
            Presence.SetExit(bar, Presto.Build().Opacity(to: 0).Duration(Held));
            Presence.SetHideMode(bar, PresenceHideMode.Ghost);
        });
        Run(6);
        var mirror = OnCompositor(bar)!.ScratchOf(bar)!;
        var (x, opacity) = (mirror.X, mirror.Opacity);

        if (hide)
            bar.IsVisible = false;
        else
            panel.Children.Remove(bar);
        Tick();

        Assert.Single(Ghosts(panel));
        Assert.Equal(opacity, Drawn(panel, (int)x + 25, 15), .05);
        Assert.Equal(0, Drawn(panel, (int)x - 5, 15), .05);
        Assert.Equal(0d, X(bar));
        Assert.Equal(1, bar.Opacity);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnExitAfterACompletedArrivalStartsFromWhereItEnded(bool blur)
    {
        var (_, bar) = Arrive(Presto.Build().X(40).Duration(50).Ease("linear"), bar => Presence.SetExit(bar, blur ? BlurExit : Exit));
        Run(10);
        Assert.Equal(40, Box(bar).Left, 1d);

        bar.IsVisible = false;
        Tick();

        Assert.Equal(blur, OnCompositor(bar) is null);
        Assert.Equal(40, Box(bar).Left, 2d);
    }

    [AvaloniaTheory]
    [InlineData(AnimationThread.UIThread, false, false)]
    [InlineData(AnimationThread.UIThread, true, false)]
    [InlineData(AnimationThread.UIThread, false, true)]
    [InlineData(AnimationThread.PreferCompositor, false, false)]
    [InlineData(AnimationThread.PreferCompositor, true, false)]
    public void AHideShownAgainRestsWhereTheArrivalEndedAndCanBeHiddenAgain(AnimationThread thread, bool partial, bool width)
    {
        var arrival = Presto.Build().X(40).Property("Background", "#ff0000").Duration(50).Ease("linear");
        var (panel, bar) = Arrive(
            width ? arrival.Property("Width", 80) : arrival,
            bar =>
            {
                bar.Background = Brushes.Blue;
                Presence.SetExit(bar, partial ? Presto.Build().Opacity(to: .5).Duration(200).Ease("linear") : Exit.Property("Background", "#00ff00"));
            },
            thread);
        var arrived = new Rect(40, 10, width ? 80 : 50, 20);
        Run(10);
        Assert.Equal(arrived, Box(bar));

        for (var round = 0; round < 2; round++)
        {
            bar.IsVisible = false;
            Tick();
            Run(6);
            Assert.InRange(Left(bar), partial ? 40 : 55, partial ? 40 : 85);

            bar.IsVisible = true;
            for (var i = 0; i < 12; i++)
            {
                Frames.Advance(Frame);
                // Drawn right at the commit too, where a track starting from the base value would show it.
                Tick();
                Assert.True(Left(bar) >= 40, $"Frame {i} drew the bar at {Left(bar)}.");
                Tick(Frame);
            }
            Assert.Equal(arrived, Box(bar));
        }

        Presence.SetExit(bar, null);
        panel.Children.Remove(bar);
        Assert.Null(OnCompositor(bar));
        Assert.Equal(Brushes.Blue, bar.Background);
        Assert.Equal(50, bar.Width);
    }

    [AvaloniaFact]
    public void AnEntranceHeldByWaitFadesInOnceReleased()
    {
        var host = new ContentControl { [PrestoAvalonia.ThreadProperty] = AnimationThread.PreferCompositor };
        Presence.SetMode(host, PresenceMode.Wait);
        var old = Bar();
        Presence.SetExit(old, Presto.Build().Opacity(to: 0).Duration(50));
        host.Content = old;
        ShowWhite(host);
        var next = Bar();
        Presence.SetEnter(next, Presto.Build().Opacity(from: .2, to: 1).Duration(1000).Ease("linear"));

        host.Content = next;
        Tick();
        Assert.Equal(0, next.Opacity);
        Run(4);
        Assert.Empty(Ghosts(host));
        Tick();

        Assert.NotNull(CompositorRegistry.Holder(next, CompositorTrackKind.Opacity));
        Assert.InRange(Drawn(host, 25, 10), .15, .4);
    }

    [AvaloniaFact]
    public void AScrollRevealFadesInOnTheRenderThread()
    {
        var bar = Bar();
        Presence.SetReveal(bar, Presto.Build().Opacity(from: .2, to: 1).Duration(1000).Ease("linear"));
        ShowWhite(new ScrollViewer { [PrestoAvalonia.ThreadProperty] = AnimationThread.PreferCompositor, Height = 100, Content = bar });

        Run(4);

        Assert.NotNull(CompositorRegistry.Holder(bar, CompositorTrackKind.Opacity));
        Assert.InRange(Drawn(bar, 25, 50), .15, .4);
    }

    [AvaloniaFact]
    public void ATextRevealArrivalStaysOnTheUIThread()
    {
        var block = new TextBlock { Text = "Hello there", [TextReveal.PiecesProperty] = TextPieces.Words, [PrestoAvalonia.ThreadProperty] = AnimationThread.PreferCompositor };
        Presence.SetArrive(block, Presto.Build().Opacity(from: 0).Duration(100));
        ShowWhite(block);

        var pieces = block.GetVisualDescendants().OfType<TextPiece>().ToList();
        Assert.Contains(pieces, piece => Presto.GetAnimations(piece).Count > 0);
        Assert.All(pieces, piece => Assert.Null(CompositorRegistry.Holder(piece, CompositorTrackKind.Opacity)));
    }

    [AvaloniaFact]
    public void AnArrivalTheCompositorCannotCarryFallsBackAndIsNotedAsPresence()
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var (_, bar) = Arrive(Presto.Build().Property("Width", 60).Duration(100));

        Assert.Single(Presto.GetAnimations(bar));
        Assert.Equal(["Border", "Presence", "Width"], Assert.Single(log.Entries).Values);
    }
}
