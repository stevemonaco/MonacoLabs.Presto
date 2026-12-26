using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Events;
using MonacoLabs.Presto.Transforms;

namespace MonacoLabs.Presto.Tests;

/// <summary>Covers <see cref="Scroll.ProgressForProperty"/>.</summary>
/// <remarks>The scroller holds 700 units in a 200 unit viewport, so it scrolls to 500.</remarks>
public sealed class ScrollProgressTests : BridgeTestBase
{
    private const double End = 500;

    private static ScrollViewer Scroller(Orientation orientation = Orientation.Vertical)
    {
        var horizontal = orientation == Orientation.Horizontal;
        return new ScrollViewer
        {
            Width = 200,
            Height = 200,
            HorizontalScrollBarVisibility = horizontal ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = horizontal ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto,
            Content = horizontal ? new Border { Width = 700 } : new Border { Height = 700 },
        };
    }

    private static T ShowBar<T>(ScrollViewer scroller, T bar) where T : Control
    {
        Scroll.SetProgressFor(bar, scroller);
        Show(new Panel { Children = { scroller, bar } });
        return bar;
    }

    private static double ScaleX(Visual visual) => RenderTransformComposer.Get(visual, TransformShorthand.ScaleX);

    [AvaloniaFact]
    public void AProgressBarsValueSpansItsRangeAndFollowsARangeChangeAtOnce()
    {
        var scroller = Scroller();
        var bar = ShowBar(scroller, new ProgressBar { Minimum = 10, Maximum = 30 });
        Assert.Equal(10, bar.Value);

        scroller.Offset = new Vector(0, 250);
        Assert.Equal(20, bar.Value);
        scroller.Offset = new Vector(0, End);
        Assert.Equal(30, bar.Value);

        bar.Maximum = 50;
        Assert.Equal(50, bar.Value);
        scroller.Offset = new Vector(0, 250);
        bar.Minimum = 0;
        Assert.Equal(25, bar.Value);
    }

    [AvaloniaFact]
    public void AnotherElementsScaleXFollowsTheProgressWithoutAFrame()
    {
        var scroller = Scroller();
        var rail = ShowBar(scroller, new Border());
        Assert.Equal(0, ScaleX(rail));

        scroller.Offset = new Vector(0, 125);
        Assert.Equal(.25, ScaleX(rail));
        scroller.Offset = new Vector(0, End);
        Assert.Equal(1, ScaleX(rail));
    }

    [AvaloniaFact]
    public void AScrollerThatOnlyScrollsSidewaysGivesItsHorizontalProgress()
    {
        var scroller = Scroller(Orientation.Horizontal);
        var rail = ShowBar(scroller, new Border());

        scroller.Offset = new Vector(250, 0);

        Assert.Equal(.5, ScaleX(rail));
    }

    [AvaloniaFact]
    public void AListBoxBarFollowsItsTemplatedScroller()
    {
        var list = new ListBox { Height = 200, ItemsSource = Enumerable.Range(0, 20).ToArray(), ItemTemplate = new FuncDataTemplate<int>((_, _) => new Border { Height = 50 }) };
        var rail = new Border();
        Scroll.SetProgressFor(rail, list);
        Show(new Panel { Children = { list, rail } });
        var scroller = list.GetVisualDescendants().OfType<ScrollViewer>().Single(scroller => scroller.TemplatedParent == list);

        scroller.Offset = new Vector(0, (scroller.Extent.Height - scroller.Viewport.Height) / 2);

        Assert.Equal(.5, ScaleX(rail), 2);
    }

    [AvaloniaFact]
    public void AnExtentChangeRewritesTheProgressAtOnce()
    {
        var scroller = Scroller();
        var rail = ShowBar(scroller, new Border());
        scroller.Offset = new Vector(0, 250);

        ((Border)scroller.Content!).Height = 1200;
        scroller.UpdateLayout();

        Assert.Equal(.25, ScaleX(rail));
    }

    [AvaloniaFact]
    public void ClearingOrChangingProgressForRestoresTheLocalValueAndReleasesTheContainer()
    {
        var scroller = Scroller();
        var other = Scroller();
        var bar = new ProgressBar { Value = 7 };
        Scroll.SetProgressFor(bar, scroller);
        Show(new Panel { Children = { scroller, other, bar } });
        scroller.Offset = new Vector(0, 250);
        Assert.Equal(50, bar.Value);

        Scroll.SetProgressFor(bar, other);
        Assert.False(ScrollContainer.Containers.TryGetValue(scroller, out _));
        Assert.Equal(0, bar.Value);
        other.Offset = new Vector(0, End);
        Assert.Equal(100, bar.Value);

        bar.ClearValue(Scroll.ProgressForProperty);

        Assert.Equal(7, bar.Value);
        Assert.False(ScrollContainer.Containers.TryGetValue(other, out _));
    }

    [AvaloniaFact]
    public void DetachingDropsTheScaleXAndReleasesTheContainer()
    {
        var scroller = Scroller();
        var rail = ShowBar(scroller, new Border());
        scroller.Offset = new Vector(0, 250);

        ((Panel)rail.Parent!).Children.Remove(rail);

        Assert.Null(rail.RenderTransform);
        Assert.False(ScrollContainer.Containers.TryGetValue(scroller, out _));
    }

    [AvaloniaFact]
    public void AScaleXAnimationOverridesTheProgressAndHandsBackTheLatestOne()
    {
        var scroller = Scroller();
        var rail = ShowBar(scroller, new Border());
        scroller.Offset = new Vector(0, 250);

        var animation = rail.Animate(new() { ["ScaleX"] = 2, Duration = 100 });
        Frames.Advance(200, 16);
        scroller.Offset = new Vector(0, End);
        Assert.Equal(2, ScaleX(rail));

        animation.Revert();

        Assert.Equal(1, ScaleX(rail));
    }

    [AvaloniaFact]
    public void UnderReducedMotionTheProgressStillFollows()
    {
        Presto.Defaults.ReducedMotion = true;
        var scroller = Scroller();
        var bar = ShowBar(scroller, new ProgressBar());

        scroller.Offset = new Vector(0, 125);

        Assert.Equal(25, bar.Value);
    }

    [AvaloniaFact]
    public void TheBarCanBeSetInXamlAndStyles()
    {
        var view = new ScrollEdgeCueXamlView();
        Show(view);
        var scroller = view.FindControl<ScrollViewer>("Scroller")!;
        var rail = view.FindControl<Border>("Rail")!;
        var bar = view.FindControl<ProgressBar>("Bar")!;

        scroller.Offset = new Vector(0, 125);

        Assert.Equal(.25, ScaleX(rail));
        Assert.Equal(25, bar.Value);
    }

    [AvaloniaFact]
    public void ProgressForAndFollowScaleXOnOneElementThrowWhicheverComesSecond()
    {
        var scroller = Scroller();
        var followed = new Border();
        Follow.SetScaleX(followed, 2);
        var rail = new Border();
        Scroll.SetProgressFor(rail, scroller);
        Show(new Panel { Children = { scroller, followed, rail } });
        scroller.Offset = new Vector(0, 250);

        var thrown = Assert.Throws<InvalidOperationException>(() => Scroll.SetProgressFor(followed, scroller));
        Assert.Contains("Scroll.ProgressFor", thrown.Message);
        Assert.Contains("Follow.ScaleX", thrown.Message);
        Assert.Contains("Follow.ScaleX", Assert.Throws<InvalidOperationException>(() => Follow.SetScaleX(rail, 2)).Message);

        scroller.Offset = new Vector(0, End);
        Assert.Equal(2, ScaleX(followed));
        Assert.Equal(1, ScaleX(rail));
    }
}
