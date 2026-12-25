using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Events;
using MonacoLabs.Presto.Transforms;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="Parallax"/>: a host's camera and the layers below it that move by their depth.</summary>
/// <remarks>The host spans 50 to 150 of a 200 by 200 window on both axes, so its center is at 100.</remarks>
public sealed class ParallaxTests : BridgeTestBase
{
    private static Panel Host(ParallaxScene? scene, params Control[] children)
    {
        var host = new Panel { Width = 100, Height = 100, Background = Brushes.Blue };
        host.Children.AddRange(children);
        Parallax.SetScene(host, scene);
        return host;
    }

    private static Border Layer(double depth)
    {
        var layer = new Border();
        Parallax.SetDepth(layer, depth);
        return layer;
    }

    private static (double X, double Y) At(Visual visual) =>
        (Math.Round(RenderTransformComposer.Get(visual, TransformShorthand.X), 6), Math.Round(RenderTransformComposer.Get(visual, TransformShorthand.Y), 6));

    private static double Scale(Visual visual) => RenderTransformComposer.Get(visual, TransformShorthand.Scale);

    private static (Panel Host, Border Layer) Covered(ParallaxScene scene)
    {
        var layer = Layer(1);
        Parallax.SetCover(layer, true);
        return (Host(scene, layer), layer);
    }

    private List<(double X, double Y)> Drifted(Visual layer, double ms)
    {
        var path = new List<(double, double)>();
        for (var t = 0d; t < ms; t += 16)
        {
            Frames.Advance(16);
            path.Add(At(layer));
        }
        return path;
    }

    private static double Furthest(IEnumerable<(double X, double Y)> path) => path.Max(p => Math.Max(Math.Abs(p.X), Math.Abs(p.Y)));

    private void Point(Window window, Point at)
    {
        window.MouseMove(at);
        Frames.Advance(3000, 16);
    }

    [AvaloniaFact]
    public void EachLayerMovesByItsDepthAgainstThePointerAndRestsAtItsLayoutPosition()
    {
        var (far, near, untouched) = (Layer(-1), Layer(.5), new Border());
        var window = Show(Host(new ParallaxScene { Pointer = 20 }, far, near, untouched));
        Assert.Equal((0, 0), At(far));
        Assert.Equal((0, 0), At(near));

        foreach (var (pointer, x, y) in new[] { (new Point(150, 100), 1d, 0d), (new Point(50, 100), -1, 0), (new Point(100, 150), 0, 1), (new Point(100, 50), 0, -1), (new Point(125, 75), .5, -.5) })
        {
            Point(window, pointer);
            Assert.Equal((20 * x, 20 * y), At(far));
            Assert.Equal((-10 * x, -10 * y), At(near));
        }

        Point(window, new Point(100, 100));
        Assert.Equal((0, 0), At(far));
        Assert.Null(untouched.RenderTransform);
    }

    [AvaloniaFact]
    public void ThePointerIsFollowedThroughTheSpringAndLeavingTheHostSpringsBack()
    {
        var layer = Layer(-1);
        var window = Show(Host(new ParallaxScene { Pointer = 20, Spring = "0,2000" }, layer));

        window.MouseMove(new Point(150, 100));
        Frames.Advance(160, 16);
        Assert.InRange(At(layer).X, .01, 10);
        Frames.Advance(5000, 16);
        Assert.Equal((20, 0), At(layer));

        window.MouseMove(new Point(160, 100));
        Frames.Advance(160, 16);
        Assert.InRange(At(layer).X, 10, 19.99);
        Frames.Advance(5000, 16);
        Assert.Equal((0, 0), At(layer));
    }

    [AvaloniaFact]
    public void ASpringThatOvershootsIsHeldWithinTheTravel()
    {
        var layer = Layer(-1);
        var window = Show(Host(new ParallaxScene { Pointer = 20, Spring = "0.8,400" }, layer));
        Point(window, new Point(50, 100));

        window.MouseMove(new Point(150, 100));
        var reached = new List<double>();
        for (var i = 0; i < 100; i++)
        {
            Frames.Advance(16, 16);
            reached.Add(At(layer).X);
        }

        Assert.Equal(20, reached.Max());
        Assert.Contains(reached.SkipWhile(x => x < 20), x => x < 20);
    }

    [AvaloniaFact]
    public void ASpringThatIsNoSpringThrows() =>
        Assert.Throws<FormatException>(() => new ParallaxScene { Spring = "wobbly" });

    [AvaloniaFact]
    public void ATouchDoesNotMoveTheLayers()
    {
        var layer = Layer(-1);
        var window = Show(Host(new ParallaxScene { Pointer = 20 }, layer));
        var touch = new Touch(window);

        touch.Press(1, new Point(140, 100));
        Frames.Advance(1000, 16);
        touch.Move(1, new Point(145, 140));
        Frames.Advance(1000, 16);
        Assert.Equal((0, 0), At(layer));
        touch.Up(1, new Point(145, 140));
        Frames.Advance(1000, 16);
        Assert.Equal((0, 0), At(layer));

        touch.Press(2, new Point(150, 100), PointerType.Pen);
        Frames.Advance(3000, 16);
        Assert.Equal((20, 0), At(layer));
    }

    [AvaloniaFact]
    public void AHostWithNoSizeReadsNoPointer()
    {
        var layer = Layer(-1);
        var host = Host(new ParallaxScene { Pointer = 20 }, layer);
        host.Width = 0;
        var window = Show(host);

        Point(window, new Point(100, 100));

        Assert.Equal((0, 0), At(layer));
    }

    [AvaloniaFact]
    public void AWindowCanBeTheHost()
    {
        var layer = Layer(-1);
        var window = Show(layer);
        Parallax.SetScene(window, new ParallaxScene { Pointer = 20 });

        Point(window, new Point(150, 100));

        Assert.Equal((10, 0), At(layer));
    }

    [AvaloniaFact]
    public void ScenesOverOneWindowShareOneTrackerRemovedWithTheLast()
    {
        var first = Host(new ParallaxScene { Pointer = 20 });
        var second = Host(new ParallaxScene { Pointer = 20 });
        var window = Show(new Panel { Children = { first, second, Host(new ParallaxScene { Shift = 20 }) } });

        var tracker = window.GetValue(PointerTracker.TrackerProperty);
        Assert.NotNull(tracker);
        Parallax.SetScene(first, null);
        Assert.Same(tracker, window.GetValue(PointerTracker.TrackerProperty));
        Parallax.SetScene(second, null);
        Assert.Null(window.GetValue(PointerTracker.TrackerProperty));
    }

    [AvaloniaFact]
    public void AShiftIsANumberOrAMotionValueClampedAndAppliedAtOnce()
    {
        var layer = Layer(.5);
        var host = Host(new ParallaxScene { Shift = 10 }, layer);
        Parallax.SetShiftX(host, 1);
        Parallax.SetShiftY(host, "-0.5");
        Show(host);
        Assert.Equal((5, -2.5), At(layer));

        Parallax.SetShiftX(host, -3d);
        var shift = Presto.CreateMotionValue(.2);
        Parallax.SetShiftY(host, shift);
        Assert.Equal((-5, 1), At(layer));

        shift.Set(.6);
        Frames.Advance(16);
        Assert.Equal((-5, 3), At(layer));
        shift.Set(7);
        Frames.Advance(16);
        Assert.Equal((-5, 5), At(layer));

        Parallax.SetShiftX(host, null);
        Parallax.SetShiftY(host, null);
        shift.Set(.1);
        Frames.Advance(16);
        Assert.Equal((0, 0), At(layer));
    }

    [AvaloniaFact]
    public void AShiftThatIsNoNumberThrowsAndKeepsTheOldValue()
    {
        var host = Host(new ParallaxScene { Shift = 10 });
        Parallax.SetShiftX(host, .5);

        Assert.Throws<FormatException>(() => Parallax.SetShiftX(host, "50%"));
        Assert.Throws<ArgumentException>(() => Parallax.SetShiftX(host, double.NaN));

        Assert.Equal(.5, Parallax.GetShiftX(host));
    }

    [AvaloniaFact]
    public void AShiftValueIsFollowedOnlyWhileTheHostIsAttached()
    {
        var layer = Layer(1);
        var host = Host(new ParallaxScene { Shift = 10 }, layer);
        var shift = Presto.CreateMotionValue(.2);
        Parallax.SetShiftX(host, shift);
        var window = Show(host);

        window.Content = null;
        shift.Set(.5);
        Frames.Advance(16);
        Assert.Null(layer.RenderTransform);

        window.Content = host;
        Assert.Equal((5, 0), At(layer));
        shift.Set(.7);
        Frames.Advance(16);
        Assert.Equal((7, 0), At(layer));
    }

    [AvaloniaFact]
    public void ALayerAtAnyDepthOfTheTreeAndOneAddedLaterMove()
    {
        var deep = Layer(1);
        var host = Host(new ParallaxScene { Shift = 10 }, new Button { Content = new Border { Child = deep } });
        Parallax.SetShiftX(host, 1);
        Show(host);
        Assert.Equal((10, 0), At(deep));

        var late = Layer(-1);
        host.Children.Add(late);
        Assert.Equal((-10, 0), At(late));

        var plain = new Border();
        host.Children.Add(plain);
        Parallax.SetDepth(plain, .5);
        Assert.Equal((5, 0), At(plain));
        Parallax.SetDepth(plain, 2);
        Assert.Equal((20, 0), At(plain));
    }

    [AvaloniaFact]
    public void ALayerBelongsToTheNearestHostAboveItAndAHostCanBeALayerOfAnother()
    {
        var (outerLayer, innerLayer) = (Layer(1), Layer(1));
        var inner = Host(new ParallaxScene { Shift = 3 }, innerLayer);
        Parallax.SetDepth(inner, -1);
        var outer = Host(new ParallaxScene { Shift = 10 }, outerLayer, inner);
        Parallax.SetShiftX(inner, 1);
        Parallax.SetShiftX(outer, 1);
        Show(outer);

        Assert.Equal((10, 0), At(outerLayer));
        Assert.Equal((-10, 0), At(inner));
        Assert.Equal((3, 0), At(innerLayer));
    }

    [AvaloniaFact]
    public void SettingReplacingAndClearingASceneReHomesItsLayers()
    {
        var layer = Layer(1);
        var inner = Host(null, layer);
        var outer = Host(null, inner);
        Parallax.SetShiftX(inner, 1);
        Parallax.SetShiftX(outer, 1);
        Show(outer);
        Assert.Null(layer.RenderTransform);

        Parallax.SetScene(outer, new ParallaxScene { Shift = 10 });
        Assert.Equal((10, 0), At(layer));

        Parallax.SetScene(inner, new ParallaxScene { Shift = 3 });
        Assert.Equal((3, 0), At(layer));
        Parallax.SetScene(inner, new ParallaxScene { Shift = 4 });
        Assert.Equal((4, 0), At(layer));

        Parallax.SetScene(inner, null);
        Assert.Equal((10, 0), At(layer));

        Parallax.SetScene(outer, null);
        Assert.Null(layer.RenderTransform);
    }

    [AvaloniaFact]
    public void ReplacingASceneKeepsThePointerAndAppliesAtOnce()
    {
        var layer = Layer(-1);
        var host = Host(new ParallaxScene { Pointer = 20 }, layer);
        var window = Show(host);
        Point(window, new Point(150, 100));

        Parallax.SetScene(host, new ParallaxScene { Pointer = 40 });

        Assert.Equal((40, 0), At(layer));
    }

    [AvaloniaFact]
    public void AnAnimationPlaysOverTheParallaxAndRevertingItReturnsToIt()
    {
        var layer = Layer(1);
        var host = Host(new ParallaxScene { Shift = 10 }, layer);
        Parallax.SetShiftX(host, 1);
        Show(host);

        var animation = Seeked(layer, new AnimationParams { ["X"] = 100, ["Y"] = 40 }, .5);
        Assert.Equal((55, 20), At(layer));
        Parallax.SetShiftX(host, -.5);
        Assert.Equal((55, 20), At(layer));

        animation.Revert();
        Assert.Equal((-5, 0), At(layer));
    }

    [AvaloniaTheory]
    [InlineData("Follow.X")]
    [InlineData("Follow.Y")]
    [InlineData("Magnetic.Enabled")]
    public void ADepthAndAnotherBaseOnOneElementThrowWhicheverComesSecond(string other)
    {
        void SetOther(Control control)
        {
            if (other == "Follow.X")
                Follow.SetX(control, 5);
            else if (other == "Follow.Y")
                Follow.SetY(control, 5);
            else
                Magnetic.SetEnabled(control, true);
        }

        var (first, second) = (Layer(1), new Border());
        SetOther(second);
        var host = Host(new ParallaxScene { Shift = 10 }, first, second);
        Parallax.SetShiftX(host, 1);
        Show(host);
        var before = At(second);

        var thrown = Assert.Throws<InvalidOperationException>(() => SetOther(first));
        Assert.Contains(other, thrown.Message);
        Assert.Contains("wrapper", thrown.Message);
        Assert.Equal((10, 0), At(first));

        Assert.Contains(other, Assert.Throws<InvalidOperationException>(() => Parallax.SetDepth(second, 1)).Message);
        Assert.Equal(1, Parallax.GetDepth(second));
        Assert.Equal(before, At(second));
    }

    [AvaloniaFact]
    public void ADepthAndAnotherFollowedShorthandShareAnElement()
    {
        var layer = Layer(1);
        Follow.SetScale(layer, 1.2);
        var host = Host(new ParallaxScene { Shift = 10 }, layer);
        Parallax.SetShiftX(host, 1);
        Show(host);

        Assert.Equal((10, 0), At(layer));
        Assert.Equal(1.2, RenderTransformComposer.Get(layer, TransformShorthand.Scale));
    }

    [AvaloniaFact]
    public void ACoversFactorFollowsTheSizeTheDepthAndTheSceneAndNoInput()
    {
        var (host, layer) = Covered(new ParallaxScene { Pointer = 10, Drift = 5 });
        var window = Show(host);
        Assert.Equal(1.3, Scale(layer), 9);
        var writes = 0;
        ((TransformGroup)layer.RenderTransform!).Children.OfType<ScaleTransform>().Single().PropertyChanged += (_, _) => writes++;

        Point(window, new Point(150, 50));
        Assert.NotEqual((0, 0), At(layer));
        Assert.Equal(0, writes);

        host.Width = 50;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1.6, Scale(layer), 9);
        Parallax.SetDepth(layer, -.5);
        Assert.Equal(1.3, Scale(layer), 9);
        Parallax.SetScene(host, new ParallaxScene { Pointer = 20, Shift = -5 });
        Frames.Advance(3000, 16);
        Assert.Equal(1.5, Scale(layer), 9);

        layer.Width = 0;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1.25, Scale(layer), 9);
    }

    [AvaloniaFact]
    public void ClearingACoverOrLeavingTheSceneReleasesTheScale()
    {
        var (host, layer) = Covered(new ParallaxScene { Shift = 10 });
        var window = Show(host);
        Assert.Equal(1.2, Scale(layer), 9);

        Parallax.SetCover(layer, false);
        Assert.Equal(1, Scale(layer));
        Parallax.SetCover(layer, true);
        Assert.Equal(1.2, Scale(layer), 9);

        window.Content = null;
        Assert.Null(layer.RenderTransform);
        window.Content = host;
        Assert.Equal(1.2, Scale(layer), 9);
        Parallax.SetDepth(layer, 0);
        Assert.Null(layer.RenderTransform);
    }

    [AvaloniaFact]
    public void AScaleAnimationPlaysOverTheCoverAndRevertsToIt()
    {
        var (host, layer) = Covered(new ParallaxScene { Shift = 10 });
        Show(host);

        var animation = Seeked(layer, new AnimationParams { ["Scale"] = 2 }, .5);
        Assert.Equal(1.6, Scale(layer), 9);

        animation.Revert();
        Assert.Equal(1.2, Scale(layer), 9);
    }

    [AvaloniaFact]
    public void ACoverKeepsItsScaleWhenReducedMotionFlips()
    {
        var (host, layer) = Covered(new ParallaxScene { Pointer = 5, Drift = 5 });
        Show(host);
        Frames.Advance(3000, 16);

        Presto.Defaults.ReducedMotion = true;
        Assert.Equal((0, 0), At(layer));
        Assert.Equal(1.2, Scale(layer), 9);
        Presto.Defaults.ReducedMotion = false;
        Assert.Equal(1.2, Scale(layer), 9);
    }

    [AvaloniaTheory]
    [InlineData("Enter")]
    [InlineData("Initial")]
    [InlineData("OnAttached")]
    public void DepthInSettlesALayerByItsDepthOverACameraThatGoesOnMovingIt(string trigger)
    {
        var depthIn = Recipes.DepthIn(duration: 400, ease: "linear");
        (Border Layer, Border Twin) Pair(double depth)
        {
            var (layer, twin) = (Layer(depth), Layer(depth));
            if (trigger == "Enter")
                Presence.SetEnter(layer, depthIn);
            else if (trigger == "Initial")
                Presence.SetInitial(layer, depthIn);
            else
                Animate.SetOnAttached(layer, depthIn);
            Parallax.SetCover(layer, true);
            Parallax.SetCover(twin, true);
            return (layer, twin);
        }

        var pairs = new[] { Pair(1), Pair(-.5), Pair(-2) };
        var host = Host(new ParallaxScene { Pointer = 20, Scroll = 30, Drift = 5, Shift = 10 });
        if (trigger == "Initial")
            Add();
        var scroller = new ScrollViewer { Content = new StackPanel { Children = { host, new Border { Height = 600 } } } };
        var window = Show(scroller);
        if (trigger != "Initial")
        {
            Point(window, new Point(120, 20));
            Add();
        }

        void Add()
        {
            foreach (var (layer, twin) in pairs)
                host.Children.AddRange([twin, layer]);
        }

        // Where the entrance still holds a layer, as a share of its depth, beside one the camera alone moves.
        double Left((Border Layer, Border Twin) pair)
        {
            Assert.Equal(At(pair.Twin).X, At(pair.Layer).X);
            var left = (At(pair.Layer).Y - At(pair.Twin).Y) / Parallax.GetDepth(pair.Layer);
            Assert.True(Scale(pair.Layer) >= Scale(pair.Twin) * (1 + (.1 * Math.Abs(Parallax.GetDepth(pair.Layer)) * left / 24)) - 1e-6);
            return left;
        }

        Assert.All(pairs, pair => Assert.Equal(24, Left(pair), 5));
        var last = 24d;
        for (var t = 0; t < 400; t += 16)
        {
            Parallax.SetShiftY(host, Math.Sin(t));
            scroller.Offset = new Vector(0, t / 8d);
            Frames.Advance(16);
            Dispatcher.UIThread.RunJobs();
            Assert.All(pairs, pair => Assert.InRange(Left(pair), Math.Max(0, last - 2), last));
            last = Left(pairs[0]);
        }
        Frames.Advance(100, 16);
        Assert.All(pairs, pair => Assert.Equal((0, Scale(pair.Twin)), (Left(pair), Scale(pair.Layer))));

        var landed = At(pairs[0].Layer);
        Point(window, new Point(90, 40));
        scroller.Offset = new Vector(0, 10);
        Dispatcher.UIThread.RunJobs();
        Assert.NotEqual(landed, At(pairs[0].Layer));
        Assert.All(pairs, pair => Assert.Equal(At(pair.Twin), At(pair.Layer)));
    }

    [AvaloniaFact]
    public void ACoveredLayersEdgesStayHiddenWhileItSettles()
    {
        var (host, layer) = Covered(new ParallaxScene { Shift = 10 });
        Parallax.SetShiftY(host, 1);
        Presence.SetInitial(layer, Recipes.DepthIn(distance: 60, duration: 200));
        Show(host);

        Assert.Equal(70, At(layer).Y);
        for (var t = 0; t < 300; t += 16)
        {
            Assert.True((Scale(layer) - 1) * 50 >= At(layer).Y - 1e-6);
            Frames.Advance(16);
        }
        Assert.Equal((10, 1.2), (At(layer).Y, Scale(layer)));
    }

    [AvaloniaFact]
    public void DepthInOnlyFadesAtDepthZeroAndLeavesNoTransformOutsideAScene()
    {
        var (flat, lone, cleared, removed) = (new Border(), Layer(2), Layer(1), Layer(1));
        var panel = new Panel { Children = { flat, lone, cleared, removed } };
        foreach (var child in panel.Children)
            Presence.SetInitial(child, Recipes.DepthIn(duration: 200, ease: "linear"));
        Show(panel);
        Frames.Advance(96, 16);

        Assert.InRange(flat.Opacity, .01, .99);
        Assert.Null(flat.RenderTransform);
        Assert.InRange(At(lone).Y, 1, 47);
        Assert.InRange(Scale(lone), 1.01, 1.19);
        Parallax.SetDepth(cleared, 0);
        Assert.Null(cleared.RenderTransform);
        panel.Children.Remove(removed);
        Assert.Null(removed.RenderTransform);

        Frames.Advance(300, 16);
        Assert.Null(lone.RenderTransform);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void DepthOutPlaysOnAGhostFromWhereTheSceneHadTheLayer(bool exitFirst, bool windowIsHost)
    {
        var layer = new Border { Background = Brushes.Red };
        var exit = Recipes.DepthOut(duration: 200, ease: "linear");
        if (exitFirst)
            Presence.SetExit(layer, exit);
        Parallax.SetDepth(layer, -2);
        Parallax.SetCover(layer, true);
        if (!exitFirst)
            Presence.SetExit(layer, exit);
        var scene = new ParallaxScene { Shift = 10 };
        var panel = Host(windowIsHost ? null : scene, layer);
        var window = Show(panel);
        Control host = windowIsHost ? window : panel;
        Parallax.SetScene(host, scene);
        Parallax.SetShiftY(host, 1);
        var drawn = layer.RenderTransform!.Value;
        Assert.Equal((-20, 1.4), (At(layer).Y, Math.Round(Scale(layer), 6)));

        panel.Children.Remove(layer);
        Dispatcher.UIThread.RunJobs();

        var ghost = Assert.Single(OverlayLayer.GetOverlayLayer(window)!.GetVisualDescendants().OfType<Image>());
        Assert.Equal(drawn, ghost.RenderTransform!.Value);
        Assert.Single(Presto.GetAnimations(ghost)).Seek(100);
        Assert.Equal((0, -24), At(ghost));
        Assert.Equal(1.1, Scale(ghost), 6);
        Frames.Advance(200, 16);
        Assert.Empty(OverlayLayer.GetOverlayLayer(window)!.GetVisualDescendants().OfType<Image>());
    }

    [AvaloniaFact]
    public void DepthOutOnAHeldHideStartsWhereTheSceneHasTheLayerAndAShowReturnsItToTheScene()
    {
        var (host, layer) = Covered(new ParallaxScene { Shift = 10 });
        Parallax.SetShiftY(host, 1);
        Presence.SetExit(layer, Recipes.DepthOut(duration: 200, ease: "linear"));
        Presence.SetEnter(layer, Recipes.DepthIn(duration: 200, ease: "linear"));
        Show(host);

        layer.IsVisible = false;
        Assert.Equal(10, At(layer).Y);
        Assert.Single(Presto.GetAnimations(layer)).Seek(100);
        Assert.Equal(22, At(layer).Y);
        Assert.Equal(1.2 * 1.05, Scale(layer), 6);
        Frames.Advance(200, 16);
        Assert.False(layer.IsVisible);

        layer.IsVisible = true;
        Assert.Equal(34, At(layer).Y);
        Frames.Advance(300, 16);
        Assert.Equal((10, 1.2), (At(layer).Y, Scale(layer)));
        Parallax.SetShiftY(host, -1);
        Assert.Equal(-10, At(layer).Y);
    }

    [AvaloniaFact]
    public void ADriftStartsAtTheCenterEasesInAndStaysWithinItsAmountOnBothAxes()
    {
        var layer = Layer(1);
        Show(Host(new ParallaxScene { Drift = 10, Seed = 1 }, layer));
        Assert.Equal((0, 0), At(layer));

        Assert.InRange(Furthest(Drifted(layer, 160)), .0001, .2);

        var path = Drifted(layer, 60000);
        Assert.InRange(path.Max(p => p.X), 9.9, 10);
        Assert.InRange(path.Min(p => p.X), -10, -9.9);
        Assert.InRange(path.Max(p => p.Y), 9.9, 10);
        Assert.InRange(path.Min(p => p.Y), -10, -9.9);
        // Once eased in, X comes back every 12 s, and Y has a period of its own.
        var (now, later) = (path[200], path[200 + (12000 / 16)]);
        Assert.Equal(now.X, later.X, .01);
        Assert.True(Math.Abs(now.Y - later.Y) > 1);
    }

    [AvaloniaFact]
    public void ADriftRepeatsFromItsSeedAndDiffersBetweenScenes()
    {
        Border[] layers = [Layer(1), Layer(1), Layer(1), Layer(1)];
        int?[] seeds = [7, 7, null, null];
        var stage = new Panel();
        for (var i = 0; i < layers.Length; i++)
            stage.Children.Add(Host(new ParallaxScene { Drift = 10, Seed = seeds[i] }, layers[i]));
        Show(stage);

        Frames.Advance(5000, 16);

        Assert.NotEqual((0, 0), At(layers[0]));
        Assert.Equal(At(layers[0]), At(layers[1]));
        Assert.NotEqual(At(layers[2]), At(layers[3]));
    }

    [AvaloniaFact]
    public void ARemovedDriftEasesOutUnderItsCoverAndThenRunsNoTimer()
    {
        var (host, layer) = Covered(new ParallaxScene { Drift = 10, Seed = 1 });
        Show(host);
        var path = Drifted(layer, 4000);

        Parallax.SetScene(host, new ParallaxScene());
        Assert.Equal(1.2, Scale(layer), 9);
        path.AddRange(Drifted(layer, 2100));

        Assert.InRange(path.Zip(path.Skip(1), (a, b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y))).Max(), .01, .25);
        Assert.Equal((0, 0), At(layer));
        Assert.Equal(1, Scale(layer));
        Frames.Advance(1000, 16);
        Assert.False(Presto.Engine.IsRunning);
    }

    [AvaloniaFact]
    public void ANewDriftInPlaceOfAnotherAppliesAtOnceAndCarriesThePathOn()
    {
        var layer = Layer(1);
        var host = Host(new ParallaxScene { Drift = 10, Seed = 1 }, layer);
        Show(host);
        var before = Drifted(layer, 4000)[^1];

        Parallax.SetScene(host, new ParallaxScene { Drift = 5, Seed = 1 });

        var after = At(layer);
        Assert.NotEqual((0, 0), before);
        Assert.Equal(before.X / 2, after.X, 5);
        Assert.Equal(before.Y / 2, after.Y, 5);
        var next = Drifted(layer, 16)[0];
        Assert.InRange(Math.Max(Math.Abs(next.X - after.X), Math.Abs(next.Y - after.Y)), .0001, .05);
    }

    [AvaloniaFact]
    public void ReducedMotionStopsTheDriftAtOnceAndItStartsFromTheCenterAgain()
    {
        var layer = Layer(1);
        Show(Host(new ParallaxScene { Drift = 10, Seed = 1 }, layer));
        Frames.Advance(5000, 16);

        Presto.Defaults.ReducedMotion = true;
        Assert.Equal((0, 0), At(layer));
        Frames.Advance(1000, 16);
        Assert.Equal((0, 0), At(layer));
        Assert.False(Presto.Engine.IsRunning);

        Presto.Defaults.ReducedMotion = false;
        Assert.InRange(Furthest(Drifted(layer, 160)), .0001, .2);
    }

    [AvaloniaFact]
    public void AHiddenSceneWritesNothingAndStopsTheEngineUntilItShows()
    {
        var layer = Layer(1);
        var host = Host(new ParallaxScene { Drift = 10, Shift = 10, Seed = 1 }, layer);
        var parent = new Border { Child = host };
        Show(parent);
        Frames.Advance(5000, 16);

        parent.IsVisible = false;
        var hidden = At(layer);
        Parallax.SetShiftX(host, 1);
        Frames.Advance(5000, 16);
        Assert.Equal(hidden, At(layer));
        Assert.False(Presto.Engine.IsRunning);

        parent.IsVisible = true;
        Assert.Equal((hidden.X + 10, hidden.Y), At(layer));
        Assert.InRange(Math.Abs(Drifted(layer, 16)[0].X - hidden.X - 10), .0001, .2);
        Assert.True(Presto.Engine.IsRunning);
    }

    [AvaloniaFact]
    public void AParallaxValueWeighsEachInputByItsAmount()
    {
        var host = Host(new ParallaxScene { Pointer = 30, Shift = 10 });
        Parallax.SetShiftX(host, 1);
        var window = Show(host);
        var (x, y) = (PrestoAvalonia.ParallaxValue(host, Orientation.Horizontal), PrestoAvalonia.ParallaxValue(host, Orientation.Vertical));
        Assert.Equal((.25, 0), (x.Value, y.Value));

        // The pointer at the left and the top moves near layers right and down.
        Point(window, new Point(50, 50));
        Assert.Equal((1, .75), (x.Value, y.Value));
        Point(window, new Point(150, 100));
        Assert.Equal((-.5, 0), (x.Value, y.Value));

        Parallax.SetScene(host, new ParallaxScene { Shift = 10 });
        Assert.Equal(1, x.Value);
        Parallax.SetScene(host, new ParallaxScene());
        Assert.Equal(0, x.Value);
    }

    [AvaloniaFact]
    public void AParallaxValueIsZeroWithoutASceneOrUnderReducedMotion()
    {
        var host = Host(null);
        Parallax.SetShiftX(host, 1);
        Show(host);
        var value = PrestoAvalonia.ParallaxValue(host, Orientation.Horizontal);
        Assert.Equal(0, value.Value);

        Parallax.SetScene(host, new ParallaxScene { Shift = 10 });
        Assert.Equal(1, value.Value);
        Presto.Defaults.ReducedMotion = true;
        Assert.Equal(0, value.Value);
        Presto.Defaults.ReducedMotion = false;
        Assert.Equal(1, value.Value);

        Parallax.SetScene(host, null);
        Assert.Equal(0, value.Value);
    }

    [AvaloniaFact]
    public void AParallaxValueStopsWithItsScopeOrWhenItsHostDetaches()
    {
        var host = Host(new ParallaxScene { Shift = 10 });
        var window = Show(host);
        var scope = new Scope();
        var scoped = scope.Execute(_ => PrestoAvalonia.ParallaxValue(host, Orientation.Horizontal));
        var detached = PrestoAvalonia.ParallaxValue(host, Orientation.Horizontal);
        Parallax.SetShiftX(host, .5);

        scope.Revert();
        Parallax.SetShiftX(host, 1);
        Assert.Equal((.5, 1), (scoped.Value, detached.Value));

        window.Content = null;
        window.Content = host;
        Parallax.SetShiftX(host, .25);
        Assert.Equal((.5, 1), (scoped.Value, detached.Value));
    }

    [AvaloniaFact]
    public void UnderReducedMotionEveryLayerStandsAtItsLayoutPositionAndAChangeShowsAtOnce()
    {
        var layer = Layer(-1);
        var host = Host(new ParallaxScene { Pointer = 20, Shift = 10 }, layer);
        Parallax.SetShiftX(host, 1);
        Presto.Defaults.ReducedMotion = true;
        var window = Show(host);
        Point(window, new Point(150, 150));
        Assert.Equal((0, 0), At(layer));

        Presto.Defaults.ReducedMotion = false;
        Assert.Equal((10, 20), At(layer));

        Presto.Defaults.ReducedMotion = true;
        Assert.Equal((0, 0), At(layer));

        window.Content = null;
        Assert.Empty(Followers(Presto.Engine));
    }

    [AvaloniaFact]
    public void DoesNothingInDesignMode()
    {
        var isDesignMode = typeof(Design).GetProperty(nameof(Design.IsDesignMode))!; // The setter is internal.
        Border layer;
        Panel host;
        isDesignMode.SetValue(null, true);
        try
        {
            layer = Layer(1);
            host = Host(new ParallaxScene { Shift = 10 }, layer);
            Parallax.SetShiftX(host, 1);
        }
        finally
        {
            isDesignMode.SetValue(null, false);
        }
        Show(host);

        Assert.Null(layer.RenderTransform);
    }

    [AvaloniaFact]
    public void DetachingOrClearingLeavesTheLayersOwnTransform()
    {
        var own = new RotateTransform(5);
        var layer = Layer(1);
        layer.RenderTransform = own;
        var scene = new ParallaxScene { Shift = 10 };
        var host = Host(scene, layer);
        Parallax.SetShiftX(host, 1);
        var window = Show(host);
        Assert.NotSame(own, layer.RenderTransform);

        host.Children.Remove(layer);
        Assert.Same(own, layer.RenderTransform);
        host.Children.Add(layer);
        Assert.Equal((10, 0), At(layer));

        window.Content = null;
        Assert.Same(own, layer.RenderTransform);
        window.Content = host;
        Assert.Equal((10, 0), At(layer));

        Parallax.SetDepth(layer, 0);
        Assert.Same(own, layer.RenderTransform);
        Parallax.SetDepth(layer, 1);
        Assert.Equal((10, 0), At(layer));

        Parallax.SetScene(host, null);
        Assert.Same(own, layer.RenderTransform);
    }

    [AvaloniaFact]
    public void TheMarkupSetsASceneItsShiftAndDepths()
    {
        var view = new ParallaxXamlView();
        Show(view);

        Assert.Equal(new ParallaxScene { Pointer = 24, Scroll = 90, Drift = 5, Shift = 10, Spring = "0,900" }, Parallax.GetScene(view.FindControl<Panel>("Host")!));
        Assert.Equal((-5, 0), At(view.FindControl<Border>("Far")!));
        Assert.Equal((2, 0), At(view.FindControl<Border>("Near")!));
        Assert.True(Parallax.GetCover(view.FindControl<Border>("Far")!));
    }

    [AvaloniaFact]
    public void UnsetADepthAndEveryAmountAreZeroAndTheSpringIsGentle()
    {
        var scene = new ParallaxScene();
        Assert.Equal((0, 0, 0, 0, null), (scene.Pointer, scene.Scroll, scene.Drift, scene.Shift, scene.Spring));
        Assert.Equal((0, false), (Parallax.GetDepth(new Border()), Parallax.GetCover(new Border())));

        var (unset, gentle) = (Layer(-1), Layer(-1));
        var window = Show(new Panel { Children = { Host(new ParallaxScene { Pointer = 20 }, unset), Host(new ParallaxScene { Pointer = 20, Spring = "Gentle" }, gentle) } });
        window.MouseMove(new Point(150, 100));
        Frames.Advance(160, 16);

        Assert.InRange(At(unset).X, .01, 19.99);
        Assert.Equal(At(gentle), At(unset));
    }
}
