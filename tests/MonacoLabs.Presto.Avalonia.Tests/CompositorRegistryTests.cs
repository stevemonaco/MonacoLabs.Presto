using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Logging;
using Avalonia.Media;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// The compositor-only registry of COMPOSITOR-PLAN §4.3 step 5, ported from upstream's <c>waapi/composition.js</c>: one
/// animation per composition property, replaced rather than composed, and reachable from <see cref="Presto.Remove"/>.
/// </summary>
public sealed class CompositorRegistryTests : CompositorTestBase
{
    [AvaloniaFact]
    public async Task ASecondAnimationOnOnePropertyCancelsTheFirst()
    {
        var bar = ShowBar();
        var first = bar.AnimateOnCompositor(new() { ["X"] = 40, Duration = 4000, Ease = "linear" });
        Assert.True(Pump(() => Extent(bar, Colors.Red)?.Left > 32), "the first animation never started");

        var second = bar.AnimateOnCompositor(new() { ["X"] = -20, Duration = 200, Ease = "linear" });
        var replaced = first.Then();

        Assert.True(Pump(() => Extent(bar, Colors.Red)?.Left == 10), "the pixels did not follow the second animation");
        Frames.Advance(5000);
        Assert.Same(second, await second.Then());
        Assert.False(first.Completed, "the replaced animation kept running");
        Assert.False(replaced.IsCompleted, "the replaced animation resolved its Then");
    }

    [AvaloniaFact]
    public void ATakeoverStartsFromWhereTheRunningAnimationsMirrorStands()
    {
        var bar = ShowBar();
        _ = bar.AnimateOnCompositor(new() { ["X"] = 40, Duration = 1000, Ease = "linear" });
        Frames.Advance(500);

        var (_, tracks) = CompositorCompiler.Compile(0, [bar], new() { ["X"] = 0, Duration = 400, Ease = "linear" });

        Assert.Equal(20, Assert.Single(tracks).Values[0][0], 0.5);
        Assert.Equal(0d, X(bar));
    }

    [AvaloniaTheory]
    [InlineData("complete")]
    [InlineData("cancel")]
    [InlineData("revert")]
    [InlineData("takeover")]
    [InlineData("remove")]
    public async Task TheEndCallbackRunsOnceAfterOnCompleteHoweverTheAnimationEnds(string how)
    {
        var bar = ShowBar();
        var log = new List<string>();
        var animation = bar.AnimateOnCompositor(new() { ["X"] = 40, ["Background"] = "#0000ff", Duration = 200, Ease = "linear", OnComplete = _ => log.Add("complete") });
        var then = animation.Then();
        animation.WhenEnded(() =>
        {
            log.Add("end");
            animation.Revert();
        });
        Frames.Advance(50);
        Assert.Empty(log);

        switch (how)
        {
            case "complete":
                break;
            case "cancel":
                _ = animation.Cancel();
                break;
            case "revert":
                _ = animation.Revert();
                break;
            case "takeover":
                _ = bar.AnimateOnCompositor(new() { ["X"] = 0, Duration = 200 });
                Assert.Empty(log);
                _ = bar.AnimateOnCompositor(new() { ["Background"] = "#00ff00", Duration = 200 });
                break;
            default:
                Presto.Remove(bar);
                break;
        }
        Frames.Advance(200);
        _ = animation.Cancel();

        Assert.Equal(how == "complete" ? ["complete", "end"] : ["end"], log);
        Assert.Equal(how == "complete", then.IsCompleted);
        if (how == "complete")
            Assert.Same(animation, await then);
    }

    [AvaloniaFact]
    public void TheEndCallbackOfAnAnimationThatCompletedInsideItsCreationRunsAtOnce()
    {
        Presto.Defaults.ReduceAll = true;
        var ended = 0;

        ShowBar().AnimateOnCompositor(new() { ["X"] = 40, Duration = 200 }).WhenEnded(() => ended++);

        Assert.Equal(1, ended);
    }

    [AvaloniaFact]
    public void RevertingAnAnimationLeavesThePropertiesAnotherHasTakenOver()
    {
        var bar = ShowBar();
        var first = bar.AnimateOnCompositor(new() { ["X"] = 10, ["Scale"] = 1.5, Duration = 2000, Ease = "linear" });
        Frames.Advance(50);
        _ = bar.AnimateOnCompositor(new() { ["X"] = 20, ["Scale"] = 0.5, Duration = 200, Ease = "linear" });
        Tick();

        first.Revert();

        Assert.True(Pump(() => Extent(bar, Colors.Red) == new Rect(60, 45, 20, 10)), "the revert stopped the animation that took the properties over");
    }

    [AvaloniaFact]
    public void AnimationsOnDifferentPropertiesOfOneControlCoexist()
    {
        var bar = ShowBar();

        _ = bar.AnimateOnCompositor(new() { ["X"] = 40, Duration = 2000, Ease = "linear" });
        _ = bar.AnimateOnCompositor(new() { ["Rotate"] = 90, Duration = 2000, Ease = "linear" });

        Assert.True(
            Pump(() => Extent(bar, Colors.Red) is { Height: > 24 } turning && turning.Center.X > 52),
            "the translation and the rotation did not run at once");
    }

    [AvaloniaFact]
    public async Task ASecondAnimationOnABrushTakesItOverFromWhereTheFirstsMirrorStands()
    {
        var bar = ShowBar();
        var first = bar.AnimateOnCompositor(new() { ["Background"] = "#0000ff", Duration = 1000, Ease = "linear" });
        Frames.Advance(500);
        var standing = ((ISolidColorBrush)PrestoAvalonia.Get(bar, "Background")!).Color;
        var replaced = first.Then();

        var second = bar.AnimateOnCompositor(new() { ["Background"] = "#00ff00", Duration = 1000, Ease = "linear" });
        Tick();

        AssertNear(standing, Center(bar), 3);
        Assert.True(Pump(() => Center(bar) == Colors.Lime), "the pixels did not follow the second animation");
        Frames.Advance(2000);
        Assert.Same(second, await second.Then());
        Assert.False(first.Completed, "the replaced animation kept running");
        Assert.False(replaced.IsCompleted, "the replaced animation resolved its Then");
    }

    [AvaloniaFact]
    public void ABrushAndATranslationOnOneControlRunSideBySide()
    {
        var bar = ShowBar();

        var move = bar.AnimateOnCompositor(new() { ["X"] = 40, Duration = 200, Ease = "linear" });
        var recolor = bar.AnimateOnCompositor(new() { ["Background"] = "#0000ff", Duration = 200, Ease = "linear" });
        Frames.Advance(400);

        Assert.True(move.Completed && recolor.Completed, "one animation canceled the other");
        Assert.True(Pump(() => Extent(bar, Colors.Blue)?.Left == 70), "the bar did not end moved and recolored");
    }

    [AvaloniaFact]
    public void TwoBrushPropertiesOfOneControlRunSideBySide()
    {
        var bar = ShowBar();
        bar.BorderBrush = Brushes.Lime;
        bar.BorderThickness = new Thickness(4);
        Tick();

        var background = bar.AnimateOnCompositor(new() { ["Background"] = "#0000ff", Duration = 200, Ease = "linear" });
        var border = bar.AnimateOnCompositor(new() { ["BorderBrush"] = "#ffff00", Duration = 200, Ease = "linear" });
        Frames.Advance(400);

        Assert.True(background.Completed && border.Completed, "one brush animation canceled the other");
        Assert.True(Pump(() => Row(bar, 50) is var row && row[31] == Colors.Yellow && row[50] == Colors.Blue), "the brushes did not both end recolored");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemovingABrushPropertyCancelsOnlyItsTrack(bool typed)
    {
        var bar = ShowBar();
        _ = bar.AnimateOnCompositor(new() { ["X"] = 40, ["Background"] = "#0000ff", Duration = 2000, Ease = "linear" });
        Run(30);
        Assert.NotEqual(Colors.Red, Center(bar));

        _ = typed ? PrestoAvalonia.Remove(bar, Border.BackgroundProperty) : PrestoAvalonia.Remove(bar, property: "Background");
        Tick();
        var left = Extent(bar, Colors.Red)!.Value.Left;

        Assert.Same(Brushes.Red, bar.Background);
        Assert.True(Pump(() => Extent(bar, Colors.Red)?.Left > left + 2), "removing Background stopped the move too");
    }

    [AvaloniaFact]
    public void RemoveCancelsACompositorAnimation()
    {
        var bar = ShowBar();
        _ = bar.AnimateOnCompositor(new() { ["X"] = 40, Duration = 2000, Ease = "linear" });
        Assert.True(Pump(() => Extent(bar, Colors.Red)?.Left > 32), "the translation never started");

        Presto.Remove(bar);
        var frozen = Extent(bar, Colors.Red);

        Assert.False(Pump(() => Extent(bar, Colors.Red) != frozen, rounds: 8), "the removed animation kept running");
    }

    [AvaloniaFact]
    public void RemovingOnePropertyLeavesTheOtherRunning()
    {
        var bar = ShowBar();
        _ = bar.AnimateOnCompositor(new() { ["X"] = 40, Duration = 2000, Ease = "linear" });
        _ = bar.AnimateOnCompositor(new() { ["Rotate"] = 90, Duration = 2000, Ease = "linear" });
        Assert.True(Pump(() => Extent(bar, Colors.Red)?.Center.X > 52), "the translation never started");

        PrestoAvalonia.Remove(bar, property: "X");
        Tick();
        var stopped = Extent(bar, Colors.Red)!.Value.Center.X;

        Assert.True(Pump(() => Extent(bar, Colors.Red)?.Height > 30), "removing X stopped the rotation too");
        Assert.InRange(Extent(bar, Colors.Red)!.Value.Center.X, stopped - 1, stopped + 1);
    }

    /// <summary>
    /// COMPOSITOR-PLAN §4.4: a layout transition and a compositor animation drive the same server property, so they replace
    /// each other through the registry whichever starts second.
    /// </summary>
    [AvaloniaFact]
    public void ACompositorAnimationTakesTheTranslationFromALayoutTransition()
    {
        var bar = ShowBar();
        _ = bar.AnimateLayout(60000, Eases.None);
        Canvas.SetTop(bar, 80);
        Tick();
        Assert.Equal(40, Extent(bar, Colors.Red)?.Top);

        _ = bar.AnimateOnCompositor(new() { ["Y"] = -20, Duration = 200, Ease = "linear" });

        Assert.True(Pump(() => Extent(bar, Colors.Red)?.Top == 60), "the held translation never followed the compositor animation");
    }

    /// <inheritdoc cref="ACompositorAnimationTakesTheTranslationFromALayoutTransition"/>
    [AvaloniaFact]
    public void ALayoutTransitionTakesTheTranslationFromACompositorAnimation()
    {
        var bar = ShowBar();
        var replaced = bar.AnimateOnCompositor(new() { ["Y"] = 40, Duration = 200, Ease = "linear" });
        Assert.True(Pump(() => Extent(bar, Colors.Red)?.Top > 48), "the compositor animation never started");

        _ = bar.AnimateLayout(60000, Eases.None);
        Canvas.SetTop(bar, 80);
        Tick();

        Assert.Equal(40, Extent(bar, Colors.Red)?.Top);
        Frames.Advance(5000);
        Assert.False(replaced.Completed, "the replaced compositor animation kept running");
    }

    [AvaloniaFact]
    public void RemoveEndsALayoutTransition()
    {
        var bar = ShowBar();
        _ = bar.AnimateLayout(2000, Eases.None);
        Canvas.SetTop(bar, 80);
        Assert.True(Pump(() => Extent(bar, Colors.Red)?.Top > 44, rounds: 60), "the move never started");

        Presto.Remove(bar);
        Tick();
        var frozen = Extent(bar, Colors.Red);

        Assert.InRange(frozen!.Value.Top, 41, 79);
        Assert.False(Pump(() => Extent(bar, Colors.Red) != frozen, rounds: 8), "the removed transition kept moving the control");
    }

#if DEBUG
    [AvaloniaFact]
    public void MixingAShorthandAndACompositorAnimationWarnsOnceEitherWayRound()
    {
        var shorthandFirst = ShowBar();
        var compositorFirst = ShowBar();
        using var warnings = new LogSink(LogArea.Animations, LogEventLevel.Warning);

        _ = shorthandFirst.Animate(new() { ["X"] = 40, Duration = 2000 });
        Frames.Advance(16);
        _ = shorthandFirst.AnimateOnCompositor(new() { ["Rotate"] = 90, Duration = 2000 });

        _ = compositorFirst.AnimateOnCompositor(new() { ["X"] = 40, Duration = 2000 });
        _ = compositorFirst.Animate(new() { ["Rotate"] = 90, Duration = 2000 });
        Frames.Advance(16);

        Assert.Equal(2, warnings.Entries.Count);
        Frames.Advance(160);
        Assert.Equal(2, warnings.Entries.Count);
    }

    /// <summary>The transition keeps the translation across later layout passes, so taking it over — and warning — happens once.</summary>
    [AvaloniaFact]
    public void MixingAShorthandAndALayoutTransitionWarnsOnceHoweverOftenLayoutMoves()
    {
        var bar = ShowBar();
        using var warnings = new LogSink(LogArea.Animations, LogEventLevel.Warning);

        _ = bar.Animate(new() { ["X"] = 40, Duration = 2000 });
        Frames.Advance(16);
        _ = bar.AnimateLayout(2000, Eases.None);

        Canvas.SetTop(bar, 60);
        Tick();
        Canvas.SetTop(bar, 80);
        Tick();

        Assert.Single(warnings.Entries);
    }

    [AvaloniaFact]
    public void AShorthandThatHasEndedDoesNotWarnWhenALayoutTransitionMoves()
    {
        var bar = ShowBar();
        using var warnings = new LogSink(LogArea.Animations, LogEventLevel.Warning);

        _ = bar.Animate(new() { ["X"] = 40, Duration = 200 });
        Frames.Advance(400);
        _ = bar.AnimateLayout(2000, Eases.None);
        Canvas.SetTop(bar, 60);
        Tick();

        Assert.Empty(warnings.Entries);
    }
#endif
}
