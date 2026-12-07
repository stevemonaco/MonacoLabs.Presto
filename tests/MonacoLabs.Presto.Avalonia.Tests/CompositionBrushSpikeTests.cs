using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.Composition.Animations;
using MonacoLabs.Presto.Targets;
using AvaloniaCompositor = Avalonia.Rendering.Composition.Compositor;

namespace MonacoLabs.Presto.Tests;

/// <summary>Pins what Avalonia's composition brushes draw, animate, reject and keep alive, which the compositor's brush tracks rest on.</summary>
public sealed class CompositionBrushSpikeTests : CompositorTestBase
{
    [AvaloniaTheory]
    [InlineData("Background")]
    [InlineData("BorderBrush")]
    [InlineData("Foreground")]
    [InlineData("Fill")]
    public void ACompositionSolidColorBrushDrawsOnEachBrushProperty(string property)
    {
        var (control, key) = property switch
        {
            "Background" => (new Border { Width = 40, Height = 20 }, Border.BackgroundProperty),
            "BorderBrush" => (new Border { Width = 40, Height = 20, BorderThickness = new Thickness(5) }, Border.BorderBrushProperty),
            "Foreground" => (new TextBlock { Text = "M", FontFamily = Inter, FontSize = 40, FontWeight = FontWeight.Black }, TextBlock.ForegroundProperty),
            _ => ((Control)new Rectangle { Width = 40, Height = 20 }, Shape.FillProperty),
        };
        ShowWhite(control);

        control.SetValue(key, CompositorOf(control).CreateSolidColorBrush(Colors.Lime));
        Tick();

        Assert.NotNull(Extent(control, Colors.Lime));
    }

    [AvaloniaFact]
    public void ACompositionLinearGradientDrawsItsStops()
    {
        var bar = ShowBar();
        var compositor = CompositorOf(bar);
        var brush = compositor.CreateLinearGradientBrush();
        brush.StartPoint = new RelativePoint(0, .5, RelativeUnit.Relative);
        brush.EndPoint = new RelativePoint(1, .5, RelativeUnit.Relative);
        brush.GradientStops = [compositor.CreateGradientStop(0, Colors.Lime), compositor.CreateGradientStop(1, Colors.Blue)];

        bar.Background = brush;
        Tick();

        var row = Row(bar, 50);
        AssertNear(Colors.Lime, row[30], 6);
        AssertNear(Colors.Blue, row[69], 6);
    }

    [AvaloniaFact]
    public void AColorKeyFrameAnimationMovesThePixelsAsAnSrgbLerp()
    {
        var bar = ShowBar();
        var brush = CompositorOf(bar).CreateSolidColorBrush(Colors.Lime);
        bar.Background = brush;
        Tick();

        brush.StartAnimation("Color", LimeToBlue(brush.Compositor, forever: false));
        Tick();
        var start = Center(bar);
        Tick(500);

        AssertNear(Colors.Lime, start);
        AssertNear(Color.FromRgb(0, 128, 128), Center(bar), 3);
    }

    [AvaloniaFact]
    public void StoppingTheColorAnimationLeavesThePixelsWhereTheyStand()
    {
        var bar = ShowBar();
        var brush = CompositorOf(bar).CreateSolidColorBrush(Colors.Lime);
        bar.Background = brush;
        Tick();
        brush.StartAnimation("Color", LimeToBlue(brush.Compositor, forever: false));
        Tick();
        Tick(500);
        var stopped = Center(bar);

        brush.StopAnimation("Color");
        TickFor(300);

        Assert.Equal(stopped, Center(bar));
        Assert.NotEqual(Colors.Lime, stopped);
        Assert.NotEqual(Colors.Blue, stopped);
    }

    [AvaloniaFact]
    public void ACompositionBrushAsAnOpacityMaskThrowsWhenTheVisualSyncs()
    {
        var bar = ShowBar();

        bar.OpacityMask = CompositorOf(bar).CreateSolidColorBrush(Colors.Black);

        Assert.Throws<InvalidCastException>(() => Tick());
    }

    [AvaloniaFact]
    public void ABrushFromAnotherCompositorThrowsWhenDrawn()
    {
        var bar = ShowBar();
        var foreign = NewCompositor(null, false);

        bar.Background = foreign.CreateSolidColorBrush(Colors.Lime);

        var error = Assert.Throws<InvalidOperationException>(() => Tick());
        Assert.Contains("belongs to a different compositor", error.Message);
    }

    [AvaloniaFact]
    public void ABrushTransitionDoesNotReplaceABrushHeldAtAnimationPriority()
    {
        var (bar, brush) = HeldUnderATransition();

        TickFor(300);

        Assert.Same(brush, bar.Background);
        AssertNear(Colors.Lime, Center(bar));
    }

    [AvaloniaFact]
    public void ABaseValueChangeUnderTheHoldStartsABrushTransitionThatReplacesTheHeldBrush()
    {
        var (bar, brush) = HeldUnderATransition();

        bar.Background = Brushes.Blue;
        TickFor(300);

        Assert.NotSame(brush, bar.Background);
        Assert.IsNotType<CompositionSolidColorBrush>(bar.Background);
    }

    [AvaloniaFact]
    public void AForeverAnimationOnADetachedBrushKeepsTheCompositorClockBusyUntilStopped()
    {
        var bar = ShowBar();
        var brush = CompositorOf(bar).CreateSolidColorBrush(Colors.Lime);
        bar.Background = brush;
        Tick();
        Assert.False(CompositorClock.IsAnimating());
        brush.StartAnimation("Color", LimeToBlue(brush.Compositor, forever: true));
        Tick();

        ((Canvas)bar.Parent!).Children.Remove(bar);
        TickFor(300);
        Assert.True(CompositorClock.IsAnimating());

        brush.StopAnimation("Color");
        Tick();
        Assert.False(CompositorClock.IsAnimating());
    }

    // Public in the implementation assembly but [PrivateApi] in the reference assembly the tests compile against.
    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    private static extern AvaloniaCompositor NewCompositor(IPlatformGraphics? gpu, bool useUiThreadForSynchronousCommits);

    private static AvaloniaCompositor CompositorOf(Visual visual) => ElementComposition.GetElementVisual(visual)!.Compositor;

    private static (Border Bar, CompositionSolidColorBrush Brush) HeldUnderATransition()
    {
        var bar = ShowBar();
        bar.Transitions = [new BrushTransition { Property = Border.BackgroundProperty, Duration = TimeSpan.FromSeconds(1) }];
        var brush = CompositorOf(bar).CreateSolidColorBrush(Colors.Lime);
        new AnimatedValue<IBrush?>(bar, Border.BackgroundProperty).Push(brush);
        return (bar, brush);
    }

    private static ColorKeyFrameAnimation LimeToBlue(AvaloniaCompositor compositor, bool forever)
    {
        var animation = compositor.CreateColorKeyFrameAnimation();
        animation.InsertKeyFrame(0, Colors.Lime, new LinearEasing());
        animation.InsertKeyFrame(1, Colors.Blue, new LinearEasing());
        animation.Duration = TimeSpan.FromSeconds(1);
        animation.IterationBehavior = forever ? AnimationIterationBehavior.Forever : AnimationIterationBehavior.Count;
        return animation;
    }
}
