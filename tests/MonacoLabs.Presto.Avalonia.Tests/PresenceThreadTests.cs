using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Logging;
using Avalonia.Media;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="PrestoAvalonia.ThreadProperty"/> on <see cref="Presence"/>: arrivals play on the render thread, and an exit takes over from where the render thread drew them.</summary>
public sealed class PresenceThreadTests : CompositorTestBase
{
    private static AnimationBuilder Arrival(double x = 100) => Presto.Build().X(from: x, to: 0).Opacity(from: 0, to: 1).Duration(200).Ease("linear");

    private static AnimationBuilder Exit => Presto.Build().X(to: 100).Duration(200).Ease("linear");

    private static CompositorAnimation? OnCompositor(Visual visual) =>
        CompositorRegistry.Holder(visual, CompositorTrackKind.Translation) as CompositorAnimation;

    private static Border Bar() => new() { Width = 50, Height = 20, Background = Brushes.Red, HorizontalAlignment = HorizontalAlignment.Left };

    /// <summary>A loaded white 200x200 window whose panel prefers the compositor, with a bar that has arrived into it with <paramref name="arrive"/> set.</summary>
    private static (StackPanel Panel, Border Bar) Arrive(AnimationBuilder? arrive = null, Action<Border>? decorate = null)
    {
        var panel = new StackPanel { [PrestoAvalonia.ThreadProperty] = AnimationThread.PreferCompositor, Children = { new Border { Height = 10 } } };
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

    [AvaloniaTheory]
    [InlineData("Initial")]
    [InlineData("Enter")]
    [InlineData("Arrive")]
    public void AnArrivalPlaysOnTheThreadItsElementAsksFor(string property)
    {
        var bar = Bar();
        switch (property)
        {
            case "Initial": Presence.SetInitial(bar, Arrival()); break;
            case "Enter": Presence.SetEnter(bar, Arrival()); break;
            default: Presence.SetArrive(bar, Arrival()); break;
        }
        var panel = new StackPanel { [PrestoAvalonia.ThreadProperty] = AnimationThread.PreferCompositor, Children = { new Border { Height = 10 } } };
        if (property != "Enter") panel.Children.Add(bar);
        ShowWhite(panel);
        if (property == "Enter") panel.Children.Add(bar);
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

        double At(int row) => OnCompositor(rows[row])?.ScratchOf(rows[row])!.X ?? X(rows[row]);
        Assert.Equal(thread == AnimationThread.PreferCompositor, OnCompositor(rows[0]) != null);
        Assert.Equal(0, At(0));
        Assert.InRange(At(1), 40, 80);
        Assert.Equal(100, At(2));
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

    [AvaloniaFact]
    public void AHeldExitStartsWhereTheArrivalWasDrawn()
    {
        var (_, bar) = Arrive(decorate: bar => Presence.SetExit(bar, Exit));
        Run(6);
        var mirror = OnCompositor(bar)!.ScratchOf(bar)!;
        var (x, opacity) = (mirror.X, mirror.Opacity);
        Assert.InRange(x, 30, 80);

        bar.IsVisible = false;

        Assert.True(bar.IsVisible);
        Assert.Null(OnCompositor(bar));
        Assert.Equal(x, X(bar), 1d);
        Assert.Equal(opacity, bar.Opacity, .01);
        Tick();
        Assert.Equal(opacity, Drawn(bar, (int)x + 25, 15), .05);

        RunUntil(() => !bar.IsVisible);
        Assert.Equal(0d, X(bar));
        Assert.Equal(1, bar.Opacity);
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

        if (hide) bar.IsVisible = false;
        else panel.Children.Remove(bar);
        Tick();

        Assert.Single(Ghosts(panel));
        Assert.Equal(opacity, Drawn(panel, (int)x + 25, 15), .05);
        Assert.Equal(0, Drawn(panel, (int)x - 5, 15), .05);
        Assert.Equal(0d, X(bar));
        Assert.Equal(1, bar.Opacity);
    }

    [AvaloniaFact]
    public void AnExitAfterACompletedArrivalStartsFromWhereItEnded()
    {
        var (_, bar) = Arrive(Presto.Build().X(40).Duration(50).Ease("linear"), bar => Presence.SetExit(bar, Exit));
        Run(10);
        Assert.Equal(40, Box(bar).Left, 1d);

        bar.IsVisible = false;
        Tick();

        Assert.Equal(40, Box(bar).Left, 2d);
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
