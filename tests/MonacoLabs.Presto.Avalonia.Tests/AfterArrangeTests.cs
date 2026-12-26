using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;

namespace MonacoLabs.Presto.Tests;

/// <summary>Covers <see cref="PrestoAvalonia.AfterArrange"/>: one run after a pass that sizes the control, inside the caller's scope (BRIDGE-HELPERS).</summary>
public sealed class AfterArrangeTests : BridgeTestBase
{
    [AvaloniaFact]
    public void RunsAfterTheFirstPassThatGivesTheControlASize()
    {
        var panel = new StackPanel();
        var window = Show(panel);
        var box = Box();
        box.IsVisible = false;
        panel.Children.Add(box);
        var runs = 0;
        var width = 0d;

        PrestoAvalonia.AfterArrange(box, () => { runs++; width = box.Bounds.Width; });
        Assert.Equal(0, runs);
        window.UpdateLayout();
        Assert.Equal(0, runs);

        box.IsVisible = true;
        window.UpdateLayout();
        box.Width = 80;
        window.UpdateLayout();

        Assert.Equal(1, runs);
        Assert.Equal(50, width);
    }

    [AvaloniaFact]
    public void WaitsForAPassEvenWhenTheControlKeepsItsOldBounds()
    {
        var panel = new StackPanel { Children = { Box() } };
        Show(panel);
        var box = panel.Children[0];
        panel.Children.Remove(box);
        panel.Children.Add(box);
        var runs = 0;

        PrestoAvalonia.AfterArrange(box, () => runs++);
        Assert.Equal(50, box.Bounds.Width);
        Assert.Equal(0, runs);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, runs);

        PrestoAvalonia.AfterArrange(box, () => runs++);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, runs);
    }

    [AvaloniaFact]
    public void NeverRunsOnceTheControlDetaches()
    {
        var panel = new StackPanel();
        var window = Show(panel);
        var box = Box();
        panel.Children.Add(box);
        var runs = 0;

        PrestoAvalonia.AfterArrange(box, () => runs++);
        panel.Children.Remove(box);
        panel.Children.Add(box);
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(0, runs);
    }

    [AvaloniaFact]
    public void RunsInsideTheScopeCurrentAtTheCallAndARevertDropsIt()
    {
        var box = Box();
        var window = Show(new StackPanel { Children = { box } });
        var scope = Presto.CreateScope();
        Animation? animation = null;

        scope.Execute(_ => PrestoAvalonia.AfterArrange(box, () => animation = box.Animate(new() { ["X"] = 100, Duration = 100 })));
        window.UpdateLayout();
        Assert.NotNull(animation);
        Frames.Advance(200, 16);
        Assert.Equal(100d, PrestoAvalonia.Get(box, "X"));
        scope.Revert();
        Assert.Equal(0d, PrestoAvalonia.Get(box, "X"));

        var runs = 0;
        scope.Execute(_ => PrestoAvalonia.AfterArrange(box, () => runs++));
        scope.Revert();
        window.UpdateLayout();
        Assert.Equal(0, runs);
    }

    [AvaloniaFact]
    public void RevertingTheHandleStopsTheWait()
    {
        var panel = new StackPanel { Children = { Box() } };
        var window = Show(panel);
        var runs = 0;

        var wait = PrestoAvalonia.AfterArrange(panel.Children[0], () => runs++);
        wait.Revert();
        window.UpdateLayout();

        Assert.Equal(0, runs);
        Assert.True(((IReleasable)wait).IsReleased);
    }
}
