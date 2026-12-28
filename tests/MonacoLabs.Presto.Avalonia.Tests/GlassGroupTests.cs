using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="GlassGroup"/>: red-tinted panels over a white 200x200 window, 50 high and in line, so row 45 tells where there is glass.</summary>
public sealed class GlassGroupTests : CompositorTestBase
{
    private const int Middle = 45;

    private readonly Canvas _canvas = new();

    private static Glass Pane(double left, double width = 60, Color? tint = null) => new()
    {
        Width = width, Height = 50, CornerRadius = default, Thickness = 0, Dispersion = 0, Frost = 0, Rim = 0, Tint = tint ?? Colors.Red,
        [Canvas.LeftProperty] = left, [Canvas.TopProperty] = 20d,
    };

    private Window Show(params Control[] panels) => ShowIn(new GlassGroup { Child = _canvas }, panels);

    private Window ShowIn(Control root, params Control[] panels)
    {
        _canvas.Children.AddRange(panels);
        var window = new Window { Content = root, Background = Brushes.White, Width = 200, Height = 200 };
        window.Show();
        Tick();
        return window;
    }

    private bool IsGlass(int x) => Row(_canvas, Middle)[x].G < 128;

    [AvaloniaFact]
    public void DistantPanelsAreDrawnAsTheyWouldBeAlone()
    {
        static Glass[] Panels() =>
        [
            new() { Width = 70, Height = 60, [Canvas.LeftProperty] = 10d, [Canvas.TopProperty] = 10d },
            new()
            {
                Width = 60, Height = 50, [Canvas.LeftProperty] = 124d, [Canvas.TopProperty] = 14d, CornerRadius = new CornerRadius(25, 0, 10, 40),
                Thickness = 12, Bevel = 8, Dispersion = .4, Tint = Color.FromArgb(90, 0, 0, 255), LightAngle = 20, Opacity = .5,
            },
            new()
            {
                Width = 40, Height = 40, [Canvas.LeftProperty] = 40d, [Canvas.TopProperty] = 130d, CornerRadius = new CornerRadius(4, 16, 0, 0),
                RenderTransform = new RotateTransform(90),
            },
            new()
            {
                Width = 30, Height = 20, [Canvas.LeftProperty] = 135d, [Canvas.TopProperty] = 140d, CornerRadius = new CornerRadius(4, 10, 0, 0), Rim = 0, Frost = 1,
                RenderTransform = new ScaleTransform(-2, 2),
            },
        ];
        static byte[] Draw(bool grouped)
        {
            var canvas = new Canvas();
            for (var x = 0; x < 200; x += 20)
                canvas.Children.Add(new Border { Width = 9, Height = 200, Background = Brushes.Green, [Canvas.LeftProperty] = (double)x });
            var panels = new Canvas();
            panels.Children.AddRange(Panels());
            canvas.Children.Add(grouped ? new GlassGroup { Width = 200, Height = 200, Child = panels } : panels);
            new Window { Content = canvas, Background = Brushes.White, Width = 200, Height = 200 }.Show();
            Tick();
            return Capture(canvas);
        }

        var (alone, grouped) = (Draw(false), Draw(true));

        // The corners and the rotated panel's edges are antialiased by the program and not by Skia, which differs by shades.
        var off = Enumerable.Range(0, alone.Length).Count(i => Math.Abs(alone[i] - grouped[i]) > 40);
        Assert.True(off < 40, $"{off} of {alone.Length} bytes differ");
        Assert.InRange(Difference(alone, grouped), 0, .3);
    }

    [AvaloniaFact]
    public void PanelsFlowTogetherAsTheyComeCloseAndPartAgain()
    {
        var right = Pane(120);
        Show(Pane(20), right);
        Assert.False(IsGlass(81) || IsGlass(100));

        // Within the merge distance of 32 they bulge toward each other, and at half of it they touch.
        Canvas.SetLeft(right, 104);
        Tick();
        Assert.True(IsGlass(80) && IsGlass(103) && !IsGlass(92));
        Canvas.SetLeft(right, 92);
        Tick();
        Assert.All(Enumerable.Range(20, 132), x => Assert.True(IsGlass(x), $"no glass at {x}"));
        Assert.False(IsGlass(152));

        Canvas.SetLeft(right, 120);
        Tick();
        Assert.False(IsGlass(80) || IsGlass(100));
    }

    [AvaloniaFact]
    public void AGroupsProgramIsMadeForItsPanelsAndFadesOnlyWhenTheyDiffer()
    {
        static GlassPanel[] Panels(params double[] opacities) =>
            [.. opacities.Select(opacity => new GlassPanel(new Glass(), new RoundedRect(new Rect(0, 0, 40, 40)), Matrix.Identity, opacity))];

        Assert.All(Enumerable.Range(1, GlassProgram.MaxPanels), count =>
        {
            var (plain, fading) = (Panels([.. Enumerable.Repeat(.5, count)]), Panels([.. Enumerable.Range(1, count).Select(i => i * .1)]));
            foreach (var panels in new[] { plain, fading })
            {
                var program = GlassProgram.GroupOf(panels);
                Assert.True(ShaderSupport.CanDraw(program));
                Assert.Equal(program.Uniforms.Sum(uniform => uniform.Components), GlassProgram.UniformsOf(panels, new Size(100, 100), 32, 1).Length);
                Assert.Same(program, GlassProgram.GroupOf(panels));
            }
            Assert.Equal(count == 1, GlassProgram.GroupOf(plain) == GlassProgram.GroupOf(fading));
        });
    }

    [AvaloniaFact]
    public void TheMergeDistanceSetsHowFarPanelsReach()
    {
        Show(Pane(20), Pane(92));
        var group = (GlassGroup)_canvas.Parent!;
        Assert.Equal(32, group.MergeDistance);
        Assert.True(IsGlass(86));

        group.MergeDistance = -5;
        Tick();
        Assert.Equal(0, group.MergeDistance);
        Assert.False(IsGlass(80) || IsGlass(86) || IsGlass(91));
        Assert.Throws<ArgumentException>(() => group.MergeDistance = double.NaN);
    }

    [AvaloniaFact]
    public void TheRimRunsAroundTheJoinedOutlineAndNotAcrossTheGap()
    {
        Glass[] panels = [Pane(20), Pane(86)];
        foreach (var panel in panels)
            (panel.Tint, panel.Rim) = (Colors.Black, 1);
        Show(panels);

        Assert.All(Row(_canvas, Middle)[70..95], pixel => AssertNear(Colors.Black, pixel, 4));
        var rim = Enumerable.Range(5, 25).Select(y => Row(_canvas, y)[82]).Where(pixel => pixel != Colors.White);
        Assert.Contains(rim, pixel => pixel.R > 60);
    }

    [AvaloniaFact]
    public void AMergedShapeBlendsThePanelsLooksByNearness()
    {
        Show(Pane(20), Pane(90, tint: Colors.Blue));

        var row = Row(_canvas, Middle);
        AssertNear(Colors.Red, row[40]);
        AssertNear(Color.FromRgb(128, 0, 128), row[85], 12);
        AssertNear(Colors.Blue, row[130]);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnAnimatedPanelMergesFrameByFrameInStepWithItsChild(bool byLayout)
    {
        var panel = Pane(120);
        panel.Child = new Border { Background = Brushes.Lime, Width = 20, Height = 20 };
        Show(Pane(20), panel);
        if (byLayout)
        {
            _ = panel.AnimateLayout(320, Eases.None);
            Canvas.SetLeft(panel, 20);
        }
        else
        {
            panel.Animate(b => b.X(-100).Duration(320).Ease(Eases.None));
        }

        var gap = int.MaxValue;
        for (var frame = 0; frame < 20; frame++)
        {
            Run(1);
            var child = Extent(_canvas, Colors.Lime)!.Value;
            var right = Extent(_canvas, pixel => pixel is { R: > 200, G: < 100 })!.Value.Right;
            Assert.Equal(child.Center.X + 30, Math.Max(right, 80), 1.5);
            var open = Enumerable.Range(80, Math.Max(0, (int)child.Center.X - 110)).Count(x => !IsGlass(x));
            Assert.True(open <= gap, $"the gap opens from {gap} to {open}");
            gap = open;
            if (child.Center.X <= 80)
                return;
        }
        Assert.Fail("the panel never arrived");
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void APanelFadingOnEitherThreadLetsGoWithoutAJump(bool compositor)
    {
        var fading = Pane(92);
        var carrier = new Canvas { Children = { fading } };
        PrestoAvalonia.SetThread(carrier, compositor ? AnimationThread.Compositor : AnimationThread.UIThread);
        Show(Pane(20), carrier);
        Assert.True(IsGlass(86));

        carrier.Animate(b => b.Opacity(0).Duration(480).Ease(Eases.None));
        var last = Row(_canvas, Middle);
        for (var frame = 0; frame < 32; frame++)
        {
            Run(1);
            var row = Row(_canvas, Middle);
            for (var x = 0; x < row.Length; x++)
                Assert.InRange(row[x].G - last[x].G, 0, 24);
            last = row;
        }

        Assert.False(IsGlass(80) || IsGlass(86) || IsGlass(120));
        Assert.True(IsGlass(79));
    }

    [AvaloniaFact]
    public void AFadedPanelLeavesTheOneItOverlapsWhole()
    {
        var faint = Pane(50);
        faint.Opacity = .25;
        Show(Pane(20), faint);

        var row = Row(_canvas, Middle);
        Assert.All(row[20..80], pixel => AssertNear(Colors.Red, pixel));
        AssertNear(Color.FromRgb(255, 191, 191), row[105]);
    }

    [AvaloniaTheory]
    [InlineData("removed")]
    [InlineData("hidden")]
    [InlineData("flat")]
    [InlineData("transparent")]
    public void APanelThatLeavesMidMergeLeavesTheOthersAsTheyWouldBeWithoutIt(string how)
    {
        var leaving = Pane(92);
        Show(Pane(20), leaving);
        Assert.True(IsGlass(86));

        switch (how)
        {
            case "removed":
                _canvas.Children.Remove(leaving);
                break;
            case "hidden":
                leaving.IsVisible = false;
                break;
            case "flat":
                leaving.RenderTransform = new ScaleTransform(0, 1);
                break;
            default:
                leaving.Opacity = 0;
                break;
        }
        Tick();

        Assert.Equal(new Rect(20, 20, 60, 50), Extent(_canvas, pixel => pixel != Colors.White));
    }

    [AvaloniaFact]
    public void ARemovedPanelIsNotKeptAliveByItsGroup()
    {
        var reference = Leave();
        for (var i = 0; i < 5 && reference.IsAlive; i++)
        {
            Tick();
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        Assert.False(reference.IsAlive);
        Assert.True(_canvas.IsLoaded);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        WeakReference Leave()
        {
            var panel = Pane(92);
            Show(Pane(20), panel);
            _canvas.Children.Remove(panel);
            Tick();
            return new WeakReference(panel);
        }
    }

    [AvaloniaFact]
    public void APanelDrawsAloneOutsideAndMergesWithTheNearestGroup()
    {
        var inner = new Canvas();
        var moving = Pane(92);
        var root = new Panel { Children = { new GlassGroup { Child = new Panel { Children = { _canvas, new GlassGroup { Child = inner } } } } } };
        ShowIn(root, Pane(20));

        inner.Children.Add(moving);
        Tick();
        Assert.True(IsGlass(93) && !IsGlass(86));

        inner.Children.Remove(moving);
        _canvas.Children.Add(moving);
        Tick();
        Assert.True(IsGlass(86));

        _canvas.Children.Remove(moving);
        root.Children.Add(new Canvas { Children = { moving } });
        Tick();
        Assert.True(IsGlass(93) && !IsGlass(86));
    }

    [AvaloniaFact]
    public void PanelsPastTheLimitDrawAloneUntilThereIsRoom()
    {
        var first = Pane(0, 10);
        Show([first, .. Enumerable.Range(1, 6).Select(i => Pane(i * 5, 10)), Pane(50, 40), Pane(100, 40)]);
        // The eighth and the ninth are 10 apart.
        Assert.True(IsGlass(89) && IsGlass(100) && !IsGlass(95));

        _canvas.Children.Remove(first);
        Tick();
        Assert.True(IsGlass(95));
    }

    [AvaloniaFact]
    public void APanelWithAShaderEffectStaysOutOfTheMerge()
    {
        var own = Pane(92);
        own.ShaderEffect = new ShaderEffect(ShaderProgram.Shader("uniform shader content; half4 main(float2 p) { return half4(0, content.eval(p).g, 0, 1); }"));
        Show(Pane(20), own);
        Assert.False(IsGlass(80) || IsGlass(86));
        AssertNear(Colors.Lime, Row(_canvas, Middle)[120]);

        own.ShaderEffect = null;
        Tick();
        Assert.True(IsGlass(86) && IsGlass(120));
    }

    [AvaloniaFact]
    public void PanelsAndTheirChildrenTakeInputAndTheGapLetsItThrough()
    {
        var clicks = 0;
        var button = new Button { Width = 30, Height = 30 };
        button.Click += (_, _) => clicks++;
        var (left, right) = (Pane(20), Pane(92));
        (left.CornerRadius, right.Child) = (new CornerRadius(25), button);
        var under = new Border { Background = Brushes.White };
        var window = ShowIn(new Panel { Children = { under, new GlassGroup { Child = _canvas } } }, left, right);

        Press(window, new Point(107, Middle));
        Assert.Equal(1, clicks);
        Assert.Same(left, window.InputHitTest(new Point(40, Middle)));
        Assert.Same(under, window.InputHitTest(new Point(22, 22)));
        Assert.True(IsGlass(86));
        Assert.Same(under, window.InputHitTest(new Point(86, Middle)));
    }

    [AvaloniaFact]
    public void AChangedLookShowsInTheNextFrame()
    {
        var panel = Pane(20);
        Show(panel, Pane(92));

        panel.Tint = Colors.Blue;
        Tick();

        AssertNear(Colors.Blue, Row(_canvas, Middle)[40]);
    }

    [AvaloniaFact]
    public void TheFrostOfAGroupIsItsPanelsAveragedByTheirSizeAndOpacity()
    {
        var (sharp, frosted) = (Pane(20, tint: Colors.Transparent), Pane(120, tint: Colors.Transparent));
        frosted.Frost = 24;
        var under = new Border { Width = 50, Background = Brushes.Black, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
        ShowIn(new Panel { Children = { under, new GlassGroup { Child = _canvas } } }, sharp, frosted);
        Assert.InRange(Row(_canvas, Middle)[47].G, 10, 120);

        frosted.Opacity = 0;
        Tick();
        AssertNear(Colors.Black, Row(_canvas, Middle)[47]);
    }

    [AvaloniaFact]
    public void InsideALayerEachPanelIsItsOwnFrostedPanel()
    {
        var right = Pane(46, 30, Color.FromArgb(128, 255, 0, 0));
        (right.RenderTransform, right.Opacity) = (new ScaleTransform(2, 1), .5);
        ShowIn(new Panel { OpacityMask = Brushes.Black, Children = { new Border { Background = Brushes.White }, new GlassGroup { Child = _canvas } } }, Pane(0, 20), right);

        var row = Row(_canvas, Middle);
        AssertNear(Colors.Red, row[19]);
        Assert.All(row[20..31], pixel => AssertNear(Colors.White, pixel));
        Assert.All(row[31..91], pixel => AssertNear(Color.FromRgb(255, 191, 191), pixel, 3));
        AssertNear(Colors.White, row[91]);
    }

    [AvaloniaFact]
    public void AnUncompiledProgramGivesEachPanelItsFrostedPanel()
    {
        const string Lime = "uniform shader content; half4 main(float2 p) { return half4(0, 1, 0, 1); }";

        AssertNear(Colors.Lime, Draw(ShaderProgram.Shader(Lime)));
        AssertNear(Colors.Red, Draw(ShaderProgramTests.WithoutTheNativeLibrary(() => ShaderProgram.Shader(Lime))));

        static Color Draw(ShaderProgram program)
        {
            var bounds = new Rect(0, 0, 40, 40);
            var bitmap = new RenderTargetBitmap(new PixelSize(40, 40));
            using (var context = bitmap.CreateDrawingContext())
                context.Custom(new GlassGroupDrawOperation(bounds, program, [], 0, [(bounds, Matrix.Identity, 1, 0, Colors.Red)]));
            return Row(ShowInWindow(new Image { Source = bitmap }), 100)[50];
        }
    }

    [AvaloniaFact]
    public void ContentChangingUnderAGroupShowsAsAFullRedrawWould()
    {
        static (Canvas Canvas, Border Bar) Stage(double left)
        {
            var panels = new Canvas();
            panels.Children.AddRange([new Glass { Width = 60, Height = 60, [Canvas.LeftProperty] = 20d }, new Glass { Width = 60, Height = 60, [Canvas.LeftProperty] = 90d }]);
            var bar = new Border { Width = 12, Height = 12, Background = Brushes.Red };
            Place(bar, left, 24);
            var canvas = new Canvas { Children = { bar, new GlassGroup { Width = 200, Height = 100, Child = panels } } };
            new Window { Content = canvas, Background = Brushes.White, Width = 200, Height = 200 }.Show();
            Tick();
            return (canvas, bar);
        }
        var (canvas, bar) = Stage(20);
        for (var left = 40; left <= 100; left += 20)
        {
            Canvas.SetLeft(bar, left);
            Tick();
            Assert.Equal(0, Difference(Capture(Stage(left).Canvas), Capture(canvas)));
        }
    }
}
