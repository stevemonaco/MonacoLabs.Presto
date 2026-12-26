using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Threading;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// Covers <see cref="PrestoAvalonia.ScrollToIndex(Avalonia.Controls.ItemsControl, int, ScrollAlignment, AnimationBuilder?)"/>
/// on <see cref="VirtualListStage"/>, items 20 to 60 high, averaging 40.
/// </summary>
public sealed class ScrollToIndexTests : BridgeTestBase
{
    private const double Viewport = VirtualListStage.ViewportSize;

    [AvaloniaTheory]
    [InlineData(ScrollAlignment.Start)]
    [InlineData(ScrollAlignment.Center)]
    [InlineData(ScrollAlignment.End)]
    [InlineData(ScrollAlignment.Nearest)]
    public void AFarIndexLandsWithTheItemAligned(ScrollAlignment alignment)
    {
        var stage = VirtualListStage.Show(Varied);

        var animation = PrestoAvalonia.ScrollToIndex(stage.List, 3001, alignment);
        Run();

        Assert.True(animation.Completed);
        Assert.Equal(Aligned(alignment, Varied(3001)), stage.Top(3001));
    }

    [AvaloniaFact]
    public void ANearIndexAnimatesTheWholeWayWithoutAJump()
    {
        var stage = VirtualListStage.Show(Varied);

        PrestoAvalonia.ScrollToIndex(stage.List, 8);
        Assert.Equal(0, stage.Scroller.Offset.Y);
        var offsets = new List<double>();
        for (var i = 0; i < 60; i++)
        {
            Step();
            offsets.Add(stage.Scroller.Offset.Y);
        }

        Assert.InRange(offsets[0], 1, 290 / 4d);
        // The panel shifts realized slots by a fraction of a pixel as items leave the top, and the aim follows.
        Assert.All(offsets.Zip(offsets.Skip(1)), step => Assert.True(step.Second >= step.First - .5, $"{step.First} -> {step.Second}"));
        Assert.Equal(0, stage.Top(8));
    }

    [AvaloniaFact]
    public void AFarIndexJumpsFirstThenAnimatesAboutAViewport()
    {
        var stage = VirtualListStage.Show(Varied);

        PrestoAvalonia.ScrollToIndex(stage.List, 3000);
        var jumped = stage.Scroller.Offset.Y;
        Run();

        Assert.True(jumped > 100_000);
        Assert.InRange(stage.Scroller.Offset.Y - jumped, 0, 1.5 * Viewport);
        Assert.Equal(0, stage.Top(3000));
    }

    [AvaloniaFact]
    public void TheLastIndexAtTheEndAndIndexZeroAtTheStartLandAtTheExtremes()
    {
        var stage = VirtualListStage.Show(Varied);

        PrestoAvalonia.ScrollToIndex(stage.List, VirtualListStage.Count - 1, ScrollAlignment.End);
        Run();
        Assert.Equal(stage.Scroller.ScrollBarMaximum.Y, stage.Scroller.Offset.Y);
        Assert.Equal(Viewport - Varied(VirtualListStage.Count - 1), stage.Top(VirtualListStage.Count - 1));

        PrestoAvalonia.ScrollToIndex(stage.List, 0);
        Run();
        Assert.Equal(0, stage.Scroller.Offset.Y);
        Assert.Equal(0, stage.Top(0));
    }

    [AvaloniaFact]
    public void AWheelMidFlightCancels()
    {
        var stage = VirtualListStage.Show(Varied);
        var animation = PrestoAvalonia.ScrollToIndex(stage.List, 3000);
        Step();
        Step();

        stage.Window.MouseWheel(new Point(100, 100), new Vector(0, -1));
        Dispatcher.UIThread.RunJobs();
        var left = stage.Scroller.Offset.Y;
        Run();

        Assert.Equal(left, stage.Scroller.Offset.Y);
        Assert.False(animation.Completed);
        Assert.Empty(Presto.GetAnimations(stage.Scroller, "ScrollY"));
    }

    [AvaloniaFact]
    public void ItemsInsertedBeforeTheTargetMidFlightStillLandOnTheTargetItem()
    {
        var stage = VirtualListStage.Show(Varied);
        PrestoAvalonia.ScrollToIndex(stage.List, 3000);
        Step();
        Step();

        for (var i = 0; i < 5; i++)
            stage.Items.Insert(2990, 10_000 + i);
        stage.Items.Insert(0, 20_000);
        Run();

        Assert.Equal(3000, stage.Items[3006]);
        Assert.Equal(0, stage.Top(3006));
    }

    [AvaloniaFact]
    public void ReducedMotionLandsAlignedAndTheEngineIdles()
    {
        var stage = VirtualListStage.Show(Varied);
        Presto.Defaults.ReducedMotion = true;

        PrestoAvalonia.ScrollToIndex(stage.List, 3001, ScrollAlignment.Center);
        Step();

        Assert.Equal(Aligned(ScrollAlignment.Center, Varied(3001)), stage.Top(3001));
        Step();
        Assert.False(Presto.Engine.IsRunning);
    }

    [AvaloniaFact]
    public void AnIndexOutOfRangeThrows()
    {
        var stage = VirtualListStage.Show(Varied);

        Assert.Throws<ArgumentOutOfRangeException>(() => PrestoAvalonia.ScrollToIndex(stage.List, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => PrestoAvalonia.ScrollToIndex(stage.List, VirtualListStage.Count));
    }

    [AvaloniaFact]
    public void ScrollToItemOnACueBringsAnAddedLastItemIntoViewIgnoresAValueThatIsNotAnItemAndThrowsOffAList()
    {
        var stage = VirtualListStage.Show(Varied);
        var cue = new Cue<int>();
        var action = (CueAction)new ScrollToItemExtension().ProvideValue(null!);
        Animate.SetCue(stage.List, cue);
        Animate.SetDoOnCue(stage.List, action);
        Assert.Throws<InvalidOperationException>(() => action.Invoke(new Border(), 0, first: false));

        cue.Raise(-1);
        Run();
        Assert.Equal(0, stage.Scroller.Offset.Y);

        stage.Items.Add(VirtualListStage.Count);
        cue.Raise(VirtualListStage.Count);
        Run();
        Assert.Equal(Viewport - Varied(VirtualListStage.Count), stage.Top(VirtualListStage.Count));
    }

    private static double Varied(int index) => 20 + (index % 5 * 10);

    private static double Aligned(ScrollAlignment alignment, double height) => alignment switch
    {
        ScrollAlignment.Start => 0,
        ScrollAlignment.Center => (Viewport - height) / 2,
        _ => Viewport - height,
    };

    private void Step()
    {
        Frames.Advance(16);
        Dispatcher.UIThread.RunJobs();
    }

    private void Run()
    {
        for (var i = 0; i < 60; i++)
            Step();
    }

    [AvaloniaFact]
    public void AListOnAnotherPanelScrollsTheIndexsContainerIntoView()
    {
        var list = new ItemsControl
        {
            ItemsSource = Enumerable.Range(0, 20).ToList(),
            ItemTemplate = new FuncDataTemplate<int>((_, _) => new Border { Height = 40 }),
        };
        var scroller = new ScrollViewer { Height = Viewport, VerticalAlignment = VerticalAlignment.Top, Content = list };
        new Window { Content = scroller, Width = 300, Height = 300 }.Show();
        Dispatcher.UIThread.RunJobs();

        var animation = PrestoAvalonia.ScrollToIndex(list, 10, ScrollAlignment.End);
        Run();

        Assert.True(animation.Completed);
        Assert.Equal((11 * 40) - Viewport, scroller.Offset.Y);
    }

    [AvaloniaFact]
    public void AListOnAnotherPanelWithoutTheIndexsContainerThrows()
    {
        var list = new ItemsControl { ItemsSource = Enumerable.Range(0, 20).ToList() };

        Assert.Throws<InvalidOperationException>(() => PrestoAvalonia.ScrollToIndex(list, 10));
    }

    [AvaloniaFact]
    public void AVirtualizingPanelWithoutAScrollViewerThrows()
    {
        var list = new ItemsControl
        {
            ItemsSource = Enumerable.Range(0, 20).ToList(),
            ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel()),
            ItemTemplate = new FuncDataTemplate<int>((_, _) => new Border { Height = 40 }),
        };
        new Window { Content = list, Width = 300, Height = 300 }.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.IsType<VirtualizingStackPanel>(list.ItemsPanelRoot);
        Assert.Throws<InvalidOperationException>(() => PrestoAvalonia.ScrollToIndex(list, 10));
    }

    [AvaloniaFact]
    public void NearestAlignsTheEndOfAnItemFromBelowAndTheStartOfOneFromAbove()
    {
        var stage = VirtualListStage.Show(Varied);

        PrestoAvalonia.ScrollToIndex(stage.List, 3001, ScrollAlignment.Nearest);
        Run();
        Assert.Equal(Viewport - Varied(3001), stage.Top(3001));

        PrestoAvalonia.ScrollToIndex(stage.List, 2990, ScrollAlignment.Nearest);
        Run();
        Assert.Equal(0, stage.Top(2990));
    }

    [AvaloniaFact]
    public void AnAlreadyAlignedItemReturnsACompletedAnimation()
    {
        var stage = VirtualListStage.Show(Varied);

        var animation = PrestoAvalonia.ScrollToIndex(stage.List, 0);

        Assert.True(animation.Completed);
        Assert.Empty(Presto.GetAnimations(stage.Scroller, "ScrollY"));
        Assert.Equal(0, stage.Scroller.Offset.Y);
    }
}
