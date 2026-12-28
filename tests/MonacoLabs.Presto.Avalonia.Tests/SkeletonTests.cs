using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Logging;
using Avalonia.Media;
using Avalonia.Styling;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Tests;

public sealed class SkeletonTests : CompositorTestBase
{
    private static readonly double Period = 2 * MotionTokens.Standard.Long;

    [AvaloniaFact]
    public void OneAnimationOnTheCompositorSweepsEveryBoneOfTheSpanAndNoneOutsideIt()
    {
        var (first, outside, plain) = (Bone(0, 0), Bone(0, 150), Bone(100, 100));
        Skeleton.SetIsBone(plain, false);
        var shape = new Rectangle { Width = 40, Height = 20, Fill = Brushes.Red };
        Skeleton.SetIsBone(shape, true);
        var nested = new Decorator { Child = shape };
        var span = Span(first, plain, nested);
        Show(new Canvas { Children = { span, outside } });
        Tick();

        var animation = AnimationOf(first);
        Assert.Same(animation, CompositorRegistry.Holder(shape, CompositorTrackKind.Brush, Shape.FillProperty));
        Assert.False(animation.Paused);
        Assert.All(new[] { outside, plain }, control => Assert.Empty(Holders(control)));
    }

    [AvaloniaFact]
    public void EveryBoneShowsItsPartOfOneBandAlsoUnderATranslatedAndScaledParent()
    {
        var (plain, moved) = (Bone(10, 20), Bone(5, 5));
        var parent = new Canvas { Children = { moved }, RenderTransform = new MatrixTransform(Matrix.CreateScale(2, 2) * Matrix.CreateTranslation(30, 40)) };
        var span = Span(plain, parent);
        Show(span);
        Tick();
        AssertBandCrosses(span, 0, plain, moved);
        Assert.Equal(new Point(-10, -20), StartOf(plain) - StartIn(span, plain));

        Run(20);

        AssertBandCrosses(span, AnimationOf(plain).CurrentTime, plain, moved);
        Assert.InRange(AnimationOf(plain).CurrentTime, 19 * Frame, 20 * Frame);
    }

    [AvaloniaFact]
    public void TheBandIsDrawnAcrossTheBonesAsOneLight()
    {
        var bones = Enumerable.Range(0, 5).Select(i => Bone(i * 40, 0)).ToArray();
        var span = Span(bones);
        span.HorizontalAlignment = HorizontalAlignment.Left;
        Skeleton.SetHighlight(span, Colors.White);
        ShowWhite(span);
        Run((int)(Period / 2 / Frame));

        AssertDrawn();
        span.Width = 180;
        Tick();
        AssertDrawn();

        void AssertDrawn()
        {
            var light = Row(span, 10)[(int)SlotOf(bones[0]).Left..(int)SlotOf(bones[4]).Right].Select(pixel => (int)pixel.G).ToArray();
            var middle = (StartIn(span, bones[0]) + InSpan(span, bones[0], Gradient(bones[0]).EndPoint.Point)) / 2;
            // The band leans, so on this row its middle lies off the axis; the render thread runs a frame ahead of the engine here.
            var peak = middle.X + ((middle.Y - 10.5) * Math.Tan(Math.PI / 9));
            Assert.InRange(Array.IndexOf(light, light.Max()), peak - 1, peak + 10);
            Assert.InRange(light.Max(), 240, 255);
            Assert.All(light.Zip(light.Skip(1)), pair => Assert.InRange(Math.Abs(pair.First - pair.Second), 0, 12));
        }
    }

    [AvaloniaFact]
    public void ABoneAddedMidSweepJoinsInPhase()
    {
        var first = Bone(0, 0);
        var span = Span(first);
        Show(span);
        Tick();
        Run(100); // into the second pass
        var time = AnimationOf(first).CurrentTime;

        var late = Bone(100, 60);
        span.Children.Add(late);
        Tick();

        Assert.Same(AnimationOf(first), AnimationOf(late));
        AssertBandCrosses(span, time, first, late);
        Run(10);
        AssertBandCrosses(span, time + (10 * Frame), first, late);
    }

    [AvaloniaFact]
    public void ReplacingEveryBoneInOnePassKeepsThePhase()
    {
        var first = Bone(0, 0);
        var span = Span(first, Bone(60, 0));
        Show(span);
        Tick();
        Run(20);
        var time = AnimationOf(first).CurrentTime;

        var (third, fourth) = (Bone(30, 40), Bone(100, 60));
        span.Children.Clear();
        span.Children.AddRange([third, fourth]);
        Tick();

        AssertBandCrosses(span, time, third, fourth);
        Run(10);
        AssertBandCrosses(span, time + (10 * Frame), third, fourth);
    }

    [AvaloniaFact]
    public void AResizeRebuildsOnceAFrameAndKeepsThePhase()
    {
        var (first, second) = (Bone(0, 0), Bone(60, 0));
        var span = Span(first, second);
        var window = Show(span);
        Tick();
        Run(20);
        var before = AnimationOf(first);
        var time = before.CurrentTime;
        var built = CountBuilt();

        foreach (var width in new[] { 150, 100 })
        {
            span.Width = width;
            window.UpdateLayout();
        }
        Tick();

        Assert.Equal(2, built());
        Assert.NotSame(before, AnimationOf(first));
        // The second size came after the frame's rebuild, so the next frame fits it.
        Tick();
        Assert.Equal(4, built());
        AssertBandCrosses(span, time, first, second);

        for (var i = 1; i <= 10; i++)
        {
            Frames.Advance(Frame);
            span.Width += 5;
            Tick(Frame);
            Assert.Equal(4 + (2 * i), built());
        }
        AssertBandCrosses(span, time + (10 * Frame), first, second);
    }

    [AvaloniaFact]
    public void AMovedBoneRebuildsAndAResizedOneDoesNot()
    {
        var bone = Bone(0, 0);
        var wrapper = new Canvas { Children = { bone } };
        var span = Span(wrapper);
        Show(span);
        Tick();
        Run(20);
        var time = AnimationOf(bone).CurrentTime;
        var built = CountBuilt();

        bone.Width = 80;
        Tick();
        Assert.Equal(0, built());

        Canvas.SetLeft(wrapper, 50);
        Tick();
        Assert.Equal(1, built());
        AssertBandCrosses(span, time, bone);
    }

    [AvaloniaFact]
    public void TwoBonesJoiningInOneFrameCauseOneRebuild()
    {
        var span = Span(Bone(0, 0));
        Show(span);
        Tick();
        var built = CountBuilt();

        span.Children.Add(Bone(50, 0));
        span.Children.Add(Bone(100, 0));
        Tick();

        Assert.Equal(3, built());
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TurningTheSpanOffOrDetachingItRevertsEveryBoneAndItStartsAgain(bool detach)
    {
        var bones = new[] { Bone(0, 0), Bone(60, 0) };
        var span = Span(bones);
        var host = new Canvas { Children = { span } };
        Show(host);
        Tick();
        Run(5);

        if (detach)
            host.Children.Remove(span);
        else
            Skeleton.SetIsActive(span, false);

        Assert.All(bones, bone => Assert.Same(Brushes.Red, bone.Background));
        Assert.All(bones, bone => Assert.Empty(Holders(bone)));
        Assert.Empty(Followers(Presto.Engine));
        Run(2);
        Assert.Null(Presto.Engine._head);

        if (detach)
            host.Children.Add(span);
        else
            Skeleton.SetIsActive(span, true);
        Tick();
        AssertBandCrosses(span, 0, bones);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABoneThatLeavesRevertsAloneWithoutTouchingItsNeighbors(bool remove)
    {
        var (leaving, staying) = (Bone(0, 0), Bone(60, 0));
        var span = Span(leaving, staying);
        Show(span);
        Tick();
        Run(20);
        var animation = AnimationOf(staying);
        var time = animation.CurrentTime;

        if (remove)
            span.Children.Remove(leaving);
        else
            Skeleton.SetIsBone(leaving, false);

        Assert.Same(Brushes.Red, leaving.Background);
        Assert.Empty(Holders(leaving));
        Run(5);
        Assert.Same(animation, AnimationOf(staying));
        AssertBandCrosses(span, time + (5 * Frame), staying);

        // The first bone led the animation, whose position the next rebuild goes on from.
        span.Children.Add(Bone(100, 0));
        Tick();
        AssertBandCrosses(span, time + (5 * Frame), staying);
    }

    [AvaloniaFact]
    public void ABoneBelongsToItsNearestActiveSpan()
    {
        var (outer, inner) = (Bone(0, 0), Bone(10, 10));
        var section = Span(inner);
        Skeleton.SetIsActive(section, false);
        (section.Width, section.Height) = (100, 50);
        Canvas.SetLeft(section, 60);
        var page = Span(outer, section);
        Show(page);
        Tick();
        Run(20);
        Assert.Same(AnimationOf(outer), AnimationOf(inner));
        var time = AnimationOf(outer).CurrentTime;

        Skeleton.SetIsActive(section, true);
        Tick();
        Assert.NotSame(AnimationOf(outer), AnimationOf(inner));
        AssertBandCrosses(section, 0, inner);
        AssertBandCrosses(page, time, outer);

        Skeleton.SetIsActive(section, false);
        Tick();
        Assert.Same(AnimationOf(outer), AnimationOf(inner));
        AssertBandCrosses(page, time, outer, inner);
    }

    [AvaloniaFact]
    public void ABoneWithoutASolidFillSweepsFromGrayAndWarnsOnce()
    {
        using var log = new LogSink(LogArea.Animations, LogEventLevel.Warning);
        var solid = Bone(0, 0);
        var gradient = Bone(60, 0);
        gradient.Background = new LinearGradientBrush { GradientStops = { new(Colors.Blue, 0), new(Colors.Lime, 1) } };
        var drawn = Bone(120, 0);
        drawn.Background = new VisualBrush();
        var bare = new Decorator { Width = 10, Height = 10 };
        Skeleton.SetIsBone(bare, true);
        var span = Span(solid, gradient, drawn, bare);
        Show(span);
        Tick();
        span.Width = 150;
        Tick();

        Assert.Equal(3, log.Entries.Count);
        Assert.All(log.Entries, entry => Assert.StartsWith("Skeleton.IsBone", entry.Message));
        Assert.Equal(Colors.Red, Gradient(solid).GradientStops[0].Color);
        Assert.All(new[] { gradient, drawn }, bone => Assert.Equal(Colors.Gray, Gradient(bone).GradientStops[0].Color));
        AssertBandCrosses(span, 0, solid, gradient, drawn);
    }

    [AvaloniaFact]
    public void ReducedMotionPulsesTheBonesInPhaseAndTheFormFollowsTheFlag()
    {
        var first = Bone(0, 0);
        var span = Span(first);
        Show(span);
        Tick();
        Run(20);

        Presto.Defaults.ReducedMotion = true;
        Tick();
        Run(150); // on the way back from the first dip
        Assert.Same(Brushes.Red, first.Background);
        var before = OpacityOf(first);
        Assert.InRange(before, .61, .99);

        var late = Bone(60, 0);
        span.Children.Add(late);
        Tick();
        Assert.Same(FadeOf(first), FadeOf(late));
        Assert.Equal(before, OpacityOf(first), 3);
        Assert.Equal(before, OpacityOf(late), 3);
        Run(5);
        Assert.True(OpacityOf(first) > before);
        Assert.Equal(OpacityOf(first), OpacityOf(late), 6);

        Presto.Defaults.ReducedMotion = false;
        Tick();
        Assert.Equal(1, first.Opacity);
        AssertBandCrosses(span, 0, first, late);
    }

    [AvaloniaFact]
    public void HighlightOverridesTheDerivedColor()
    {
        var bone = Bone(0, 0);
        var span = Span(bone);
        Show(span);
        Tick();
        Assert.Equal([Colors.Red, Colors.Red.ToPresto().ShiftOklch(0.06).ToAvalonia(), Colors.Red], Stops());

        Skeleton.SetHighlight(span, Colors.Gold);
        Tick();
        Assert.Equal([Colors.Red, Colors.Gold, Colors.Red], Stops());

        IEnumerable<Color> Stops() => Gradient(bone).GradientStops.Select(stop => stop.Color);
    }

    [AvaloniaFact]
    public void AStyleSetterMakesBones()
    {
        var bone = Bone(0, 0);
        bone.ClearValue(Skeleton.IsBoneProperty);
        var span = Span(bone);
        span.Styles.Add(new Style(x => x.OfType<Border>().Class("bone")) { Setters = { new Setter(Skeleton.IsBoneProperty, true) } });
        Show(span);
        Tick();
        Assert.Empty(Holders(bone));

        bone.Classes.Add("bone");
        Tick();
        AssertBandCrosses(span, 0, bone);

        bone.Classes.Remove("bone");
        Assert.Same(Brushes.Red, bone.Background);
    }

    [AvaloniaFact]
    public void AScopeItIsTurnedOnInDoesNotRevertIt()
    {
        var bone = Bone(0, 0);
        var span = Span(bone);
        Skeleton.SetIsActive(span, false);
        var window = Show(span);
        Tick();
        var scope = new Scope();
        scope.Execute(_ =>
        {
            Skeleton.SetIsActive(span, true);
            window.UpdateLayout();
        });
        Tick();
        Tick();

        scope.Revert();

        AssertBandCrosses(span, 0, bone);
    }

    [AvaloniaFact]
    public void ADetachedSpanCanBeCollected()
    {
        var host = new Canvas();
        var window = Show(host);
        Tick();
        var references = ShowAndRemove(host);

        FlushAndCollect(window);

        Assert.All(references, reference => Assert.False(reference.IsAlive));

        [MethodImpl(MethodImplOptions.NoInlining)]
        WeakReference[] ShowAndRemove(Canvas host)
        {
            var bone = Bone(0, 0);
            var span = Span(bone);
            host.Children.Add(span);
            Tick();
            Assert.NotEmpty(Holders(bone));
            host.Children.Remove(span);
            Run(2);
            return [new(span), new(bone)];
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheBonesAndTheirLightAddNothingToTheAutomationTree(bool reduced)
    {
        Presto.Defaults.ReducedMotion = reduced;
        var span = Span(Bone(0, 0), Bone(50, 0), new TextBlock { Text = "Loading" });
        Show(span);
        Run(5);

        Assert.Equal(["Text Loading"], AutomationTree.Elements(span));
    }

    private static Border Bone(double x, double y)
    {
        var bone = new Border { Width = 40, Height = 20, Background = Brushes.Red, [Canvas.LeftProperty] = x, [Canvas.TopProperty] = y };
        Skeleton.SetIsBone(bone, true);
        return bone;
    }

    private static Canvas Span(params Control[] children)
    {
        var span = new Canvas { Width = 200, Height = 100 };
        span.Children.AddRange(children);
        Skeleton.SetIsActive(span, true);
        return span;
    }

    private static CompositorAnimation AnimationOf(Border bone) => Assert.Single(Holders(bone));

    private static ILinearGradientBrush Gradient(Border bone) => Assert.IsAssignableFrom<ILinearGradientBrush>(Presto.Get(bone, "Background"));

    private static Point StartOf(Border bone) => Gradient(bone).StartPoint.Point;

    private static Point StartIn(Visual span, Border bone) => InSpan(span, bone, StartOf(bone));

    private static Point InSpan(Visual span, Border bone, Point point) => point * bone.TransformToVisual(span)!.Value;

    private static void AssertBandCrosses(Control span, double time, params Border[] bones)
    {
        var band = 2 * MotionTokens.Standard.Distance;
        var axis = new Vector(Math.Cos(Math.PI / 9), Math.Sin(Math.PI / 9));
        var (x, y) = (span.Bounds.Width * axis.X, span.Bounds.Height * axis.Y);
        var at = -band + (Eases.InOutSine(time % Period / Period) * ((x * 4 / 3) + y + band));
        foreach (var bone in bones)
        {
            AssertClose(axis * at, StartIn(span, bone));
            AssertClose(axis * (at + band), InSpan(span, bone, Gradient(bone).EndPoint.Point));
        }

        static void AssertClose(Vector expected, Point actual)
        {
            Assert.Equal(expected.X, actual.X, 0.01);
            Assert.Equal(expected.Y, actual.Y, 0.01);
        }
    }

    // One mirror per bone and rebuild.
    private static Func<int> CountBuilt()
    {
        var (built, track) = (0, Presto.Engine.TimerCreated);
        Presto.Engine.TimerCreated = timer =>
        {
            built++;
            track?.Invoke(timer);
        };
        return () => built;
    }
}
