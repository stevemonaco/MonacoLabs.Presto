using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using MonacoLabs.Presto.Diagnostics;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// <see cref="Presence.ExitOnHideProperty"/>: hiding a host plays the exits inside it as one batch on the live elements,
/// timed against its own by <see cref="Presence.HideOrderProperty"/>.
/// </summary>
public sealed class PresenceExitOnHideTests : CompositorTestBase
{
    private static readonly AnimationThread[] s_threads = [AnimationThread.UIThread, AnimationThread.PreferCompositor];

    public static TheoryData<AnimationThread> Threads => new(s_threads);

    public static MatrixTheoryData<MotionOrder, AnimationThread> Orders => new([MotionOrder.Together, MotionOrder.BeforeChildren, MotionOrder.AfterChildren], s_threads);

    public static MatrixTheoryData<string, AnimationThread> Moments => new(["content", "host", "before", "together"], s_threads);

    public static MatrixTheoryData<string, AnimationThread> Ends => new(["detach", "detach above", "clear", "row cleared", "cancel", "scope"], s_threads);

    private static AnimationBuilder Fade(double duration = 160) => Presto.Build().Opacity(to: 0).X(to: 40).Duration(duration).Ease("linear");

    private static AnimationBuilder Staggered(StaggerFrom? from = null) => Fade().Delay(Presto.Stagger(160, new() { From = from ?? StaggerFrom.First }));

    private static Border Row(AnimationBuilder? exit)
    {
        var row = new Border { Width = 40, Height = 20, Background = Brushes.Red };
        Presence.SetExit(row, exit);
        return row;
    }

    private static (StackPanel Host, Border[] Rows) ShowRows(AnimationBuilder? exit, AnimationBuilder? own = null, AnimationThread thread = AnimationThread.UIThread, MotionOrder? order = null)
    {
        Border[] rows = [Row(exit), Row(exit), Row(exit)];
        var host = new StackPanel { Children = { rows[0], rows[1], rows[2] } };
        ShowHost(host, own, thread, order);
        return (host, rows);
    }

    private static void ShowHost(Control host, AnimationBuilder? own = null, AnimationThread thread = AnimationThread.UIThread, MotionOrder? order = null)
    {
        Presence.SetExitOnHide(host, true);
        Presence.SetExit(host, own);
        if (order is { } set)
            Presence.SetHideOrder(host, set);
        PrestoAvalonia.SetThread(host, thread);
        ShowWhite(host);
    }

    private static double[] Opacities(params Visual[] visuals) => Array.ConvertAll(visuals, OpacityOf);

    /// <summary>Asserts that the hide has let go of <paramref name="host"/> and <paramref name="rows"/>, which stand at their base values.</summary>
    private void AssertClean(bool visible, Control host, params Control[] rows)
    {
        Run(1);
        Assert.Equal(visible, host.IsVisible);
        foreach (var control in rows.Prepend(host))
        {
            Assert.False(control.IsAnimating(Visual.IsVisibleProperty));
            AssertNothingLeft(control);
            Assert.Equal(1, control.Opacity);
        }
        Assert.Empty(Ghosts(WindowOf(host)));
        Assert.Null(Presto.Engine._head);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void HidingTheHostPlaysItsContentsExitsInPlaceInTreeOrderAndThenHidesIt(AnimationThread thread)
    {
        var (host, rows) = ShowRows(Staggered(), thread: thread);
        Presto.Engine.Diagnostics.Enabled = true;

        host.IsVisible = false;
        Assert.True(host.IsVisible);
        Tick();
        Run(5);

        Assert.Equal(thread == AnimationThread.PreferCompositor, FadeOf(rows[0]) is not null);
        if (thread == AnimationThread.UIThread)
            Assert.Equal("Presence", Assert.Single(Presto.GetAnimations(rows[0])).Origin);
        Assert.InRange(OpacityOf(rows[0]), .3, .7);
        Assert.InRange(XOf(rows[0]), 12, 28);
        Assert.Equal([1d, 1d], Opacities(rows[1], rows[2]));
        Assert.Empty(Ghosts(host));

        Run(10);
        Assert.Equal(0, OpacityOf(rows[0]));
        Assert.InRange(OpacityOf(rows[1]), .3, .7);
        Assert.Equal(1, OpacityOf(rows[2]));
        Assert.Equal(40, rows[2].Bounds.Y);

        var drawn = int.MaxValue;
        while (host.IsVisible)
        {
            Run(1);
            var now = CountPixels(WindowOf(host), new Rect(0, 0, 200, 200), Colors.White);
            Assert.True(now <= drawn, "A frame showed a row at rest again.");
            drawn = now;
        }
        AssertClean(visible: false, host, rows);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARowHeldByAUIThreadStateLeavesThereAndTheOthersOnTheCompositor(bool midBatch)
    {
        var (host, rows) = ShowRows(Staggered(), thread: AnimationThread.PreferCompositor);
        Motion.SetStates(rows[1], [new MotionState { When = ".on", Motion = Presto.Build().Scale(1.2).ShadowBlur(0).Duration(50) }]);
        if (!midBatch)
            rows[1].Classes.Add("on");
        Run(5);

        host.IsVisible = false;
        Tick();
        Run(12);
        if (midBatch)
            rows[1].Classes.Add("on");
        Run(3);

        Assert.Null(FadeOf(rows[1]));
        Assert.NotEmpty(Presto.GetAnimations(rows[1]));
        Assert.All([rows[0], rows[2]], row => Assert.NotNull(FadeOf(row)));
        Assert.Equal((0d, 1d), (OpacityOf(rows[0]), OpacityOf(rows[2])));
        Assert.InRange(OpacityOf(rows[1]), .3, .7);
        Run(10);
        Assert.Equal(0, OpacityOf(rows[1]));
        RunUntil(() => !host.IsVisible);
        Assert.All(rows, row => Assert.Equal(1, row.Opacity));
    }

    [AvaloniaTheory]
    [MemberData(nameof(Orders))]
    public void TheHideOrderTimesTheHostsOwnExitAgainstItsContent(MotionOrder order, AnimationThread thread)
    {
        var (host, rows) = ShowRows(Fade(), Fade(), thread, order);

        host.IsVisible = false;
        Tick();
        Run(5);

        var (own, content) = (OpacityOf(host), OpacityOf(rows[0]));
        if (order == MotionOrder.AfterChildren)
            Assert.Equal(1, own);
        else
            Assert.InRange(own, .3, .7);
        if (order == MotionOrder.BeforeChildren)
            Assert.Equal(1, content);
        else
            Assert.InRange(content, .3, .7);

        Run(10);
        Assert.Equal(order != MotionOrder.Together, host.IsVisible);
        if (host.IsVisible)
        {
            Visual[] played = order == MotionOrder.AfterChildren ? [rows[0], host] : [host, rows[0]];
            Assert.Equal(0, OpacityOf(played[0]));
            Assert.InRange(OpacityOf(played[1]), .2, .8);
            Run(10);
        }
        AssertClean(visible: false, host, rows);
    }

    [AvaloniaFact]
    public void ExitOnHideIsOffAndTheHostWaitsForItsContentByDefault()
    {
        Assert.False(Presence.GetExitOnHide(new Border()));
        Assert.Equal(MotionOrder.AfterChildren, Presence.GetHideOrder(new Border()));
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void AStaggerFromTheLastRowLeavesInReverse(AnimationThread thread)
    {
        var (host, rows) = ShowRows(Staggered(StaggerFrom.Last), thread: thread);

        host.IsVisible = false;
        Tick();
        Run(15);

        Assert.Equal(1, OpacityOf(rows[0]));
        Assert.InRange(OpacityOf(rows[1]), .3, .7);
        Assert.Equal(0, OpacityOf(rows[2]));
    }

    [AvaloniaTheory]
    [InlineData("no exits")]
    [InlineData("content at opacity 0")]
    [InlineData("host not drawn")]
    public void AHostWithNothingToPlayHidesAtOnce(string why)
    {
        var (host, rows) = ShowRows(why == "no exits" ? null : Fade());
        if (why == "content at opacity 0")
        {
            foreach (var row in rows)
                row.Opacity = 0;
        }

        if (why == "host not drawn")
            ((Visual)host.Parent!).Opacity = 0;

        host.IsVisible = false;

        Assert.False(host.IsVisible);
        Assert.False(host.IsAnimating(Visual.IsVisibleProperty));
        Assert.Null(Presto.Engine._head);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Moments))]
    public void ShownAgainEveryExitPlaysBackTogetherFromWhereItStands(string moment, AnimationThread thread)
    {
        var order = moment switch { "before" => MotionOrder.BeforeChildren, "together" => MotionOrder.Together, _ => MotionOrder.AfterChildren };
        var (host, rows) = ShowRows(Fade(), Fade(), thread, order);
        var entered = 0;
        Presence.SetEnterOnShow(host, true);
        foreach (var row in rows)
            Presence.SetEnter(row, Presto.Build().Opacity(from: 0).OnBegin(_ => entered++));
        host.IsVisible = false;
        Tick();
        Run(moment is "content" or "together" ? 5 : 15);
        Assert.InRange(OpacityOf(moment is "host" or "together" ? host : rows[0]), .2, .8);

        host.IsVisible = true;
        Run(1);
        var (own, content) = (OpacityOf(host), OpacityOf(rows[0]));
        Assert.InRange(content, 0, .8);
        Run(3);

        Assert.True(host.IsVisible);
        Assert.Equal(Math.Min(1, own + .3), OpacityOf(host), .05);
        Assert.Equal(Math.Min(1, content + .3), OpacityOf(rows[0]), .05);
        Run(15);
        Assert.Equal(0, entered);
        AssertClean(visible: true, host, rows);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void ShownAgainExitsStillInsideTheirDelayAreRevertedAtOnce(AnimationThread thread)
    {
        var (host, rows) = ShowRows(Staggered(), thread: thread);
        host.IsVisible = false;
        Tick();
        Run(5);

        host.IsVisible = true;
        Run(1);

        Assert.NotEmpty(PlayingOn(rows[0]));
        Assert.Empty(PlayingOn(rows[1]));
        for (var i = 0; i < 30; i++)
        {
            Run(1);
            Assert.Equal([1d, 1d], Opacities(rows[1], rows[2]));
        }
        AssertClean(visible: true, host, rows);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void HiddenAgainTheExitsPlayForwardAndTheHostsOwnStartsInItsOrder(AnimationThread thread)
    {
        var (host, rows) = ShowRows(Staggered(), Fade(), thread);
        host.IsVisible = false;
        Tick();
        Run(15);
        host.IsVisible = true;
        Run(3);
        var back = Opacities(rows);
        Assert.InRange(back[0], .1, .4);

        host.IsVisible = false;
        Run(2);

        Assert.True(host.IsVisible);
        Assert.InRange(OpacityOf(rows[0]), 0, back[0] - .01);
        Assert.InRange(OpacityOf(rows[1]), .1, back[1] - .01);
        // The last row, reverted inside its delay, starts anew.
        Run(13);
        Assert.Equal([0d, 0d, 1d], Opacities(rows));
        Run(10);
        Assert.InRange(OpacityOf(rows[2]), .2, .8);
        Assert.Equal(1, OpacityOf(host));
        Run(10);
        Assert.Equal(0, OpacityOf(rows[2]));
        Assert.InRange(OpacityOf(host), .2, .9);
        Run(12);
        AssertClean(visible: false, host, rows);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void HiddenAgainInTheHostsPhaseEveryExitPlaysForwardFromWhereItStands(AnimationThread thread)
    {
        var (host, rows) = ShowRows(Fade(), Fade(), thread);
        host.IsVisible = false;
        Tick();
        Run(15);
        // Before a frame has moved the content's completed exits back.
        host.IsVisible = true;
        host.IsVisible = false;
        Run(1);
        Assert.Equal(0, OpacityOf(rows[0]));
        host.IsVisible = true;
        Run(3);
        var (own, content) = (OpacityOf(host), OpacityOf(rows[0]));
        Assert.InRange(content, .1, .4);

        host.IsVisible = false;
        Run(2);

        Assert.InRange(OpacityOf(host), 0, own - .01);
        Assert.InRange(OpacityOf(rows[0]), 0, content - .01);
        Run(12);
        AssertClean(visible: false, host, rows);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void AnExitFullyWoundBackStartsAnewWhenTheHostIsHiddenAgain(AnimationThread thread)
    {
        var (host, rows) = ShowRows(Staggered(), thread: thread);
        host.IsVisible = false;
        Tick();
        Run(15);
        host.IsVisible = true;
        Run(8);
        Assert.InRange(OpacityOf(rows[0]), .5, .95);
        Assert.Empty(PlayingOn(rows[1]));

        host.IsVisible = false;
        Run(9);

        Assert.Equal([0d, 1d, 1d], Opacities(rows));
        Run(6);
        Assert.InRange(OpacityOf(rows[1]), .2, .8);
        Run(25);
        AssertClean(visible: false, host, rows);
    }

    [AvaloniaFact]
    public void AHostShownAgainInTheSameTurnDropsItsHold()
    {
        var began = 0;
        var (host, rows) = ShowRows(Fade().OnBegin(_ => began++), Fade().OnBegin(_ => began++));

        host.IsVisible = false;
        host.IsVisible = true;
        Tick();
        Run(5);

        Assert.Equal(0, began);
        AssertClean(visible: true, host, rows);
        host.IsVisible = false;
        Tick();
        Run(5);
        Assert.InRange(rows[0].Opacity, .3, .7);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void AChildAddedMidBatchDoesNotJoinAndOnesRemovedLeaveItWithNoGhost(AnimationThread thread)
    {
        var (host, rows) = ShowRows(Staggered(), thread: thread);
        host.IsVisible = false;
        Tick();
        Run(15);

        var added = Row(Fade());
        host.Children.Add(added);
        host.Children.Remove(rows[1]);
        Tick();
        Assert.True(host.IsVisible);
        host.Children.Remove(rows[2]);
        Tick();

        Assert.Equal([1d, 1d], Opacities(rows[1], rows[2]));
        AssertClean(visible: false, host, rows[0], added);
    }

    [AvaloniaTheory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void ANestedHostHiddenInTheSamePassLeavesWithTheOuterOne(bool innerFirst, bool ownExit)
    {
        Border[] rows = [Row(Staggered()), Row(Staggered()), Row(Staggered())];
        var inner = new StackPanel { Children = { rows[1] } };
        Presence.SetExitOnHide(inner, true);
        if (ownExit)
            Presence.SetExit(inner, Staggered());
        var outer = new StackPanel { Children = { rows[0], inner, rows[2] } };
        ShowHost(outer);
        void Set(bool visible)
        {
            foreach (var host in innerFirst ? [inner, outer] : (Control[])[outer, inner])
                host.IsVisible = visible;
        }

        Set(false);
        Tick();
        Run(15);

        Assert.True(inner.IsVisible);
        Assert.Equal(0, rows[0].Opacity);
        Assert.InRange((ownExit ? (Control)inner : rows[1]).Opacity, .3, .7);
        if (ownExit)
            Assert.Equal(1, rows[1].Opacity);

        Set(true);
        Run(3);
        Set(false);
        Run(1);
        Assert.True(inner.IsVisible);

        Set(true);
        Run(20);
        Assert.True(inner.IsVisible);
        AssertClean(visible: true, outer, [.. rows, inner]);

        Set(false);
        Tick();
        Run(45);
        Assert.False(inner.IsVisible);
        AssertClean(visible: false, outer, [.. rows, inner]);
    }

    [AvaloniaFact]
    public void AHiddenChildIsSkippedWithItsSubtreeAndOneHidingItselfKeepsItsOwnHide()
    {
        var began = new List<string>();
        Border Named(string name, double duration = 160) => Row(Fade(duration).Delay(Presto.Stagger(1)).OnBegin(_ => began.Add(name)));
        var hidden = new StackPanel { IsVisible = false, Children = { Named("inside hidden") } };
        var hiding = Named("hiding", 480);
        var transparent = new StackPanel { Opacity = 0, Children = { Named("inside transparent") } };
        var nested = new StackPanel { Children = { Named("nested") } };
        Presence.SetExitOnHide(nested, true);
        var host = new StackPanel { Children = { hidden, hiding, transparent, nested, Named("last") } };
        ShowHost(host);
        hiding.IsVisible = false;
        Run(3);

        host.IsVisible = false;
        Tick();
        Run(2);

        Assert.Equal(["hiding", "nested", "last"], began);
        Assert.InRange(hiding.Opacity, .7, .95);
        Run(12);
        Assert.False(host.IsVisible);
        Run(30);
        Assert.Equal(3, began.Count);
        Assert.False(hiding.IsVisible);
        AssertClean(visible: false, host, hiding, nested);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void AChildMidEntranceLeavesFromWhereItIsDrawnAndOneNotYetSeenStaysUnseen(AnimationThread thread)
    {
        var enter = Presto.Build().Opacity(from: 0, to: 1).X(from: 100, to: 0).Duration(160).Ease("linear").Delay(Presto.Stagger(160));
        Border[] rows = [Row(Fade(320)), Row(Fade(320))];
        foreach (var row in rows)
            Presence.SetEnter(row, enter);
        var host = new StackPanel { IsVisible = false, Children = { rows[0], rows[1] } };
        Presence.SetEnterOnShow(host, true);
        ShowHost(host, thread: thread);
        host.IsVisible = true;
        Tick();
        Run(6);
        var (opacity, x) = (OpacityOf(rows[0]), XOf(rows[0]));
        Assert.InRange(opacity, .3, .8);

        host.IsVisible = false;
        Tick();

        Assert.Equal(opacity, OpacityOf(rows[0]), .001);
        Assert.Equal(x, XOf(rows[0]), .1);
        Run(12);
        Assert.InRange(OpacityOf(rows[0]), .05, opacity - .1);
        Assert.Equal(0, OpacityOf(rows[1]));
        Run(12);
        AssertClean(visible: false, host, rows);

        host.IsVisible = true;
        Tick();
        Run(5);
        Assert.InRange(OpacityOf(rows[0]), .2, .7);
        Assert.Equal(0, OpacityOf(rows[1]));
    }

    [AvaloniaTheory]
    [MemberData(nameof(Threads))]
    public void AnEntranceAHideHeldBackGoesOnWhenTheHostIsShownAgain(AnimationThread thread)
    {
        var late = Row(Fade());
        Presence.SetEnter(late, Presto.Build().Opacity(from: 0, to: 1).Duration(160).Ease("linear").Delay(160));
        var host = new StackPanel { IsVisible = false, Children = { Row(Fade(480)), late } };
        Presence.SetEnterOnShow(host, true);
        ShowHost(host, thread: thread);
        host.IsVisible = true;
        Tick();
        Run(2);
        host.IsVisible = false;
        Tick();
        Run(15);
        Assert.Equal(0, OpacityOf(late));

        host.IsVisible = true;
        Run(1);
        Assert.Equal(0, OpacityOf(late));
        Run(13);

        Assert.InRange(OpacityOf(late), .2, .8);
    }

    [AvaloniaFact]
    public void AnEntranceReplacedDuringAHideStaysCanceledWhenTheHostIsShownAgain()
    {
        var late = Row(Fade());
        Presence.SetEnter(late, Presto.Build().Opacity(from: 0, to: 1).Duration(160).Ease("linear").Delay(160));
        var host = new StackPanel { IsVisible = false, Children = { Row(Fade(480)), late } };
        Presence.SetEnterOnShow(host, true);
        ShowHost(host);
        host.IsVisible = true;
        Tick();
        Run(2);
        var arrival = Assert.Single(Presto.GetAnimations(late));
        host.IsVisible = false;
        Tick();
        Run(10);

        Presto.Animate(late, new() { ["Opacity"] = .25, Duration = 400 });
        Assert.True(arrival.Canceled);
        host.IsVisible = true;
        Run(1);
        Assert.True(arrival.Canceled);
        for (var i = 0; i < 40; i++)
        {
            var before = OpacityOf(late);
            Run(1);
            Assert.True(OpacityOf(late) >= before, "The entrance wrote over the newer animation.");
        }

        Assert.Equal(.25, OpacityOf(late), .001);
    }

    [AvaloniaFact]
    public void ASplitBlockLeavesOnItsPieces()
    {
        var block = TextRevealTests.Block(TextPieces.Words);
        Presence.SetExit(block, Fade());
        var host = new StackPanel { Children = { block } };
        ShowHost(host, thread: AnimationThread.PreferCompositor);

        host.IsVisible = false;
        Tick();
        Run(5);

        Assert.All(TextSplitter.Of(block)!.Words, piece => Assert.InRange(piece.Opacity, .3, .7));
        TextSplitter.Of(block)!.Refresh();
        Run(1);
        Assert.True(host.IsVisible);
        Assert.NotNull(block.Inlines);
        host.IsVisible = true;
        Run(12);
        Assert.Null(block.Inlines);

        host.IsVisible = false;
        Tick();
        Run(12);
        Assert.Null(block.Inlines);
        AssertClean(visible: false, host, block);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void AStateThatHoldsIsBackOnItsThreadOnceTheHostHasHidden(bool blur)
    {
        var row = Row(blur ? Fade().Blur(0) : Fade());
        Motion.SetStates(row, [new MotionState { When = ".on", Motion = Presto.Build().Scale(1.5).Duration(16) }]);
        var host = new StackPanel { Children = { row } };
        ShowHost(host, thread: AnimationThread.PreferCompositor);
        row.Classes.Add("on");
        Run(3);

        host.IsVisible = false;
        Tick();
        Run(5);
        Assert.Equal(1.5, MirrorOf(row).Scale);
        Assert.Equal(blur, row.RenderTransform is not null);
        Run(10);

        Assert.False(host.IsVisible);
        Assert.Null(row.RenderTransform);
        Assert.Equal(1.5, MirrorOf(row).Scale);
        Assert.Single(Holders(row));
    }

    [AvaloniaTheory]
    [MemberData(nameof(Ends))]
    public void HoweverTheHideEndsNothingIsLeftAndTheEngineIdles(string how, AnimationThread thread)
    {
        var row = Row(Fade());
        var host = new Border { Child = row };
        Presence.SetExitOnHide(host, true);
        if (how != "clear")
            Presence.SetExit(host, Fade());
        var page = new Border { Child = host };
        PrestoAvalonia.SetThread(page, thread);
        ShowWhite(page);
        var panel = (Panel)page.Parent!;
        var window = WindowOf(page);
        var scope = Presto.CreateScope();
        scope.Execute(_ => host.IsVisible = false);
        Tick();
        Run(5);
        Assert.True(host.IsVisible);
        Assert.InRange(OpacityOf(row), .3, .7);

        switch (how)
        {
            case "detach":
                page.Child = null;
                break;
            case "detach above":
                panel.Children.Remove(page);
                break;
            case "clear":
                Presence.SetExitOnHide(host, false);
                break;
            case "row cleared":
                Presence.SetExit(row, null);
                break;
            case "cancel" when FadeOf(row) is { } exit:
                exit.Cancel();
                break;
            case "cancel":
                Assert.Single(Presto.GetAnimations(row)).Cancel();
                break;
            default:
                scope.Revert();
                break;
        }
        if (how is "row cleared" or "cancel")
        {
            // The host's own exit is what is left to play.
            Assert.True(host.IsVisible);
            Run(12);
        }

        Assert.False(host.IsVisible);
        Assert.False(host.IsAnimating(Visual.IsVisibleProperty));
        Run(1);
        Assert.Empty(Ghosts(window));
        Assert.Equal([1d, 1d], Opacities(host, row));
        Assert.Empty(PlayingOn(row));
        Assert.Null(Presto.Engine._head);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStrictThreadThatThrowsRevertsTheBatchAndHidesTheHost(bool own)
    {
        var (host, rows) = ShowRows(Fade(), own ? Fade().Blur(to: 1) : null, AnimationThread.Compositor);
        if (!own)
            Presence.SetExit(rows[2], Fade().Blur(to: 1));

        host.IsVisible = false;
        Assert.ThrowsAny<NotSupportedException>(() =>
        {
            Dispatcher.UIThread.RunJobs();
            Frames.Advance(200, 16);
        });

        Run(1);
        AssertClean(visible: false, host, rows);
    }

    [AvaloniaFact]
    public void UnderReducedMotionEachExitPlaysItsReducedForm()
    {
        Presto.Defaults.ReducedMotion = true;
        var exit = Fade().WhenReduced(reduced => reduced.Opacity(to: 0));
        var (host, rows) = ShowRows(exit, exit, order: MotionOrder.Together);

        host.IsVisible = false;
        Tick();
        Run(5);

        Assert.All(rows.Prepend<Control>(host), control =>
        {
            Assert.InRange(control.Opacity, .3, .7);
            Assert.Equal(0d, X(control));
        });
        Run(8);
        AssertClean(visible: false, host, rows);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Orders))]
    public void UnderReduceAllTheHostHidesInTheSameCall(MotionOrder order, AnimationThread thread)
    {
        Presto.Defaults.ReduceAll = true;
        var (host, rows) = ShowRows(Staggered(), Fade(), thread, order);

        host.IsVisible = false;

        Assert.False(host.IsVisible);
        AssertClean(visible: false, host, rows);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGhostHideTakesTheContentWithThePicture(bool ownExit)
    {
        var (host, rows) = ShowRows(Fade(), ownExit ? Fade() : null);
        Presence.SetHideMode(host, PresenceHideMode.Ghost);

        host.IsVisible = false;
        Tick();

        Assert.False(host.IsVisible);
        Assert.Equal(ownExit ? 1 : 0, Ghosts(host).Count);
        Assert.All(rows, row => Assert.Empty(PlayingOn(row)));
    }

    [AvaloniaFact]
    public void AHostRemovedFromTheTreePlaysNothingInside()
    {
        var (host, rows) = ShowRows(Fade());
        var window = WindowOf(host);

        ((Panel)host.Parent!).Children.Remove(host);
        Tick();

        Assert.Empty(Ghosts(window));
        Assert.All(rows, row => Assert.Empty(PlayingOn(row)));
    }

    [AvaloniaFact]
    public void ARowHiddenMidBatchStaysUntilTheHostHidesAndIsTrackedAfterwards()
    {
        var (host, rows) = ShowRows(Fade());
        host.IsVisible = false;
        Tick();
        Run(3);

        rows[0].IsVisible = false;
        Run(2);

        Assert.True(rows[0].IsVisible);
        Run(10);
        Assert.False(rows[0].IsVisible);
        AssertClean(visible: false, host, rows);

        (host.IsVisible, rows[0].IsVisible) = (true, true);
        Tick();
        rows[0].IsVisible = false;
        Assert.True(rows[0].IsVisible);
    }

    [AvaloniaFact]
    public void OneWatcherServesTheBatchAndAllocatesNothingPerFrame()
    {
        var (host, rows) = ShowRows(Presto.Build().Opacity(to: 1).Duration(100000));

        host.IsVisible = false;
        Tick();

        Assert.Equal(0, BytesPerTick());
        Assert.True(host.IsVisible);
        host.IsVisible = true;
        Frames.Advance(16);
        Assert.False(host.IsAnimating(Visual.IsVisibleProperty));
        Assert.All(rows, row => Assert.Single(Presto.GetAnimations(row)));
    }
}
