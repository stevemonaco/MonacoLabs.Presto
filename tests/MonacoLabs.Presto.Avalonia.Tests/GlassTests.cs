using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="Glass"/>: a 100x100 pane at (20, 20) of a white 200x200 window, over what a test lays under it.</summary>
public sealed class GlassTests : CompositorTestBase
{
    // Bends nothing until a test says so.
    private static Glass Clear() => new()
    {
        Width = 100, Height = 100, CornerRadius = default,
        Thickness = 0, Bevel = 16, Dispersion = 0, Frost = 0, Tint = Colors.Transparent, Rim = 0,
    };

    private static Border Bar(double left, double width, IBrush brush) =>
        new() { Width = width, Height = 200, Background = brush, [Canvas.LeftProperty] = left };

    private static Window ShowOver(Control glass, params Control[] under) => ShowOver(20, glass, under);

    private static Window ShowOver(double left, Control glass, params Control[] under)
    {
        Place(glass, left, 20);
        var canvas = new Canvas();
        canvas.Children.AddRange([.. under, glass]);
        var window = new Window { Content = canvas, Background = Brushes.White, Width = 200, Height = 200 };
        window.Show();
        Tick();
        return window;
    }

    [AvaloniaFact]
    public void TheEdgeShowsWhatLiesFurtherInAndTheFlatMiddleWhatIsUnderIt()
    {
        var glass = Clear();
        glass.Thickness = 24;
        ShowOver(glass, Bar(30, 24, Brushes.Red), Bar(80, 10, Brushes.Blue));

        var row = Row(glass, 70);
        AssertNear(Colors.Red, row[20]);
        Assert.Equal(Colors.White, row[19]);
        for (var x = 36; x < 104; x++)
            AssertNear(x < 54 ? Colors.Red : x is >= 80 and < 90 ? Colors.Blue : Colors.White, row[x]);
    }

    [AvaloniaTheory]
    [InlineData(0, 16)]
    [InlineData(24, 0)]
    public void WithoutThicknessOrBevelNothingBends(double thickness, double bevel)
    {
        var glass = Clear();
        (glass.Thickness, glass.Bevel) = (thickness, bevel);
        ShowOver(glass, Bar(30, 24, Brushes.Red));

        var row = Row(glass, 70);
        for (var x = 20; x < 120; x++)
            AssertNear(x is >= 30 and < 54 ? Colors.Red : Colors.White, row[x]);
    }

    [AvaloniaFact]
    public void TheEdgeNeverShowsWhatLiesPastTheGlass()
    {
        var glass = Clear();
        glass.Thickness = 500;
        ShowOver(glass, Bar(120, 80, Brushes.Red), Bar(0, 20, Brushes.Red));

        Assert.All(Row(glass, 70)[20..120], pixel => AssertNear(Colors.White, pixel));
    }

    [AvaloniaFact]
    public void DispersionFringesTheEdgeAndNotTheMiddle()
    {
        static bool IsGray(Color pixel) => Math.Abs(pixel.R - pixel.B) <= 2 && Math.Abs(pixel.R - pixel.G) <= 2;
        var glass = Clear();
        glass.Thickness = 24;
        ShowOver(glass, Bar(34, 3, Brushes.Black), Bar(60, 20, Brushes.Black));
        Assert.All(Row(glass, 70), pixel => Assert.True(IsGray(pixel)));

        glass.Dispersion = .5;
        Tick();

        var row = Row(glass, 70);
        Assert.Contains(row[20..36], pixel => !IsGray(pixel));
        Assert.All(row[36..104], pixel => Assert.True(IsGray(pixel)));
    }

    [AvaloniaFact]
    public void FrostBlursTheBackdrop()
    {
        var glass = Clear();
        ShowOver(glass, Bar(0, 70, Brushes.Black));
        Assert.Equal(Colors.Black, Row(glass, 70)[66]);

        glass.Frost = 12;
        Tick();

        Assert.InRange(Row(glass, 70)[66].G, 10, 120);
    }

    [AvaloniaFact]
    public void TheTintLiesOverTheBackdropAtItsOwnAlpha()
    {
        var glass = Clear();
        glass.Tint = Color.FromArgb(128, 255, 0, 0);
        ShowOver(glass, Bar(0, 200, Brushes.Black));

        AssertNear(Color.FromRgb(128, 0, 0), Row(glass, 70)[70]);
    }

    [AvaloniaTheory]
    [InlineData(180, 20, 119)]
    [InlineData(0, 119, 20)]
    public void TheRimIsBrightestWhereItFacesTheLight(double angle, int lit, int dark)
    {
        var glass = Clear();
        (glass.Rim, glass.LightAngle) = (1, angle);
        ShowOver(glass, Bar(0, 200, Brushes.Black));

        var row = Row(glass, 70);
        Assert.True(row[lit].G > 120 && row[dark].G < 5, $"lit {row[lit]}, dark {row[dark]}");
        Assert.Equal(Colors.Black, row[70]);
    }

    [AvaloniaFact]
    public void EachCornerHasItsOwnRadius()
    {
        var glass = Clear();
        (glass.CornerRadius, glass.Tint) = (new CornerRadius(40, 0, 0, 20), Colors.Red);
        ShowOver(glass);

        Assert.Equal((Colors.White, Colors.Red), (Row(glass, 25)[25], Row(glass, 25)[114]));
        Assert.Equal((Colors.White, Colors.Red), (Row(glass, 117)[22], Row(glass, 117)[117]));
        Assert.Equal(Colors.Red, Row(glass, 106)[33]);
    }

    [AvaloniaFact]
    public void TheUniformsFollowThePropertiesTheSizeAndTheCorners()
    {
        var glass = new Glass { Thickness = 30, Bevel = 40, Dispersion = .25, Rim = .5, LightAngle = 90, Tint = Color.FromArgb(51, 255, 0, 102) };

        var uniforms = GlassProgram.UniformsOf(glass, new RoundedRect(new Rect(0, 0, 100, 50), new CornerRadius(80, 40, 0, 10)));

        // The left side's radii add up to 90 of its 50 DIPs, so all four shrink by that, and the bevel stops at the middle.
        const float Fit = 50 / 90f;
        float[] expected = [100, 50, 80 * Fit, 40 * Fit, 0, 10 * Fit, 30, 25, .25f, .5f, 0, 1, 1, 0, .4f, .2f];
        Assert.Equal(expected.Length, GlassProgram.Program.Uniforms.Sum(uniform => uniform.Components));
        Assert.Equal(expected, uniforms, (a, b) => Math.Abs(a - b) < 1e-4);
    }

    [AvaloniaFact]
    public void TheLookAnimatesByName()
    {
        var glass = Clear();
        ShowOver(glass, Bar(0, 200, Brushes.Black));

        Seeked(glass, new()
        {
            ["Thickness"] = 20, ["Bevel"] = 26, ["Dispersion"] = 1, ["Frost"] = 4, ["Rim"] = .5, ["LightAngle"] = 45, ["Tint"] = TweenValue.FromTo("#FF0000", "#0000FF"),
        }, .5);
        Tick();

        Assert.Equal((10d, 21d, .5, 2d, .25, 135d), (glass.Thickness, glass.Bevel, glass.Dispersion, glass.Frost, glass.Rim, glass.LightAngle));
        AssertNear(glass.Tint, Row(glass, 70)[70]);
        Assert.NotEqual(Colors.Red, glass.Tint);
    }

    [AvaloniaFact]
    public void TheDefaultsAreClearGlassAndBadValuesAreClampedOrRejected()
    {
        var glass = new Glass();
        Assert.Equal((new CornerRadius(20), 24d, 16d, .1, 2d), (glass.CornerRadius, glass.Thickness, glass.Bevel, glass.Dispersion, glass.Frost));
        Assert.Equal((Color.Parse("#30FFFFFF"), .7, 225d), (glass.Tint, glass.Rim, glass.LightAngle));

        (glass.Thickness, glass.Bevel, glass.Frost, glass.Dispersion, glass.Rim) = (-1, -1, -1, 2, -1);
        Assert.Equal((0d, 0d, 0d, 1d, 0d), (glass.Thickness, glass.Bevel, glass.Frost, glass.Dispersion, glass.Rim));
        Assert.Throws<ArgumentException>(() => glass.LightAngle = double.NaN);
    }

    [AvaloniaFact]
    public void ContentChangingUnderTheGlassShowsAsAFullRedrawWould()
    {
        static (Glass Glass, Border Bar) Stage(double left)
        {
            var glass = new Glass { Width = 100, Height = 100 };
            var bar = new Border { Width = 12, Height = 12, Background = Brushes.Red };
            Place(bar, left, 64);
            ShowOver(glass, Bar(90, 5, Brushes.Blue), bar);
            return (glass, bar);
        }
        var (glass, bar) = Stage(20);
        for (var left = 30; left <= 70; left += 10)
        {
            Canvas.SetLeft(bar, left);
            Tick();
            Assert.Equal(0, Difference(Capture(Stage(left).Glass), Capture(glass)));
        }
        Assert.NotEqual(0, Difference(Capture(Stage(20).Glass), Capture(glass)));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMovingGlassShowsAsAFullRedrawWould(bool overlapping)
    {
        Glass Stage(double left)
        {
            var glass = new Glass { Width = 100, Height = 100 };
            var other = new Glass { Width = 60, Height = 60, IsVisible = overlapping };
            Place(other, 100, 70);
            ShowOver(left, glass, Bar(40, 12, Brushes.Red), Bar(90, 5, Brushes.Blue), other);
            return glass;
        }
        var glass = Stage(20);
        for (var left = 30; left <= 70; left += 10)
        {
            Canvas.SetLeft(glass, left);
            Tick();
            Assert.Equal(0, Difference(Capture(Stage(left)), Capture(glass)));
        }
        Assert.NotEqual(0, Difference(Capture(Stage(20)), Capture(glass)));
    }

    [AvaloniaFact]
    public void AResizedGlassBendsAtItsNewEdge()
    {
        var glass = Clear();
        glass.Thickness = 24;
        ShowOver(glass, Bar(130, 24, Brushes.Red));

        glass.Width = 140;
        Tick();

        AssertNear(Colors.Red, Row(glass, 70)[159]);
    }

    [AvaloniaFact]
    public void AGlassOverStillContentRedrawsNothing()
    {
        var under = new Counted { Width = 50, Height = 50 };
        Place(under, 40, 40);
        var glass = new Glass { Width = 100, Height = 100 };
        var beside = Bar(180, 10, Brushes.Red);
        ShowOver(glass, under, beside);
        var drawn = under.Draws;

        TickFor(200);
        beside.Background = Brushes.Blue;
        Tick();
        Assert.Equal(drawn, under.Draws);

        glass.Rim = 0;
        Tick();
        Assert.Equal(drawn + 1, under.Draws);
    }

    [AvaloniaFact]
    public void TheChildIsDrawnOverTheGlassUnbentAndUnclipped()
    {
        var child = new Border { Background = Brushes.Lime };
        var glass = new Glass { Width = 100, Height = 100, Padding = new Thickness(0, 10), Child = child };
        ShowOver(glass);

        Assert.Equal(new Rect(20, 30, 100, 80), Extent(glass, Colors.Lime));
        glass.Child = null;
        Tick();
        Assert.Null(Extent(glass, Colors.Lime));
    }

    [AvaloniaFact]
    public void TheGlassIsHitInItsRoundedShapeAndItsChildTakesInput()
    {
        var clicks = 0;
        var button = new Button { Width = 30, Height = 30, HorizontalAlignment = HorizontalAlignment.Center };
        button.Click += (_, _) => clicks++;
        var glass = new Glass { Width = 100, Height = 100, CornerRadius = new CornerRadius(40), Child = button };
        var under = Bar(0, 200, Brushes.Black);
        var window = ShowOver(glass, under);

        Assert.Same(glass, window.InputHitTest(new Point(30, 70)));
        Assert.Same(under, window.InputHitTest(new Point(23, 23)));
        Press(window, new Point(70, 70));
        Assert.Equal(1, clicks);
    }

    [AvaloniaFact]
    public void InsideALayerTheGlassIsAFrostedPanel()
    {
        var glass = Clear();
        glass.CornerRadius = new CornerRadius(40);
        (glass.Thickness, glass.Rim, glass.Tint) = (24, 1, Color.FromArgb(128, 255, 0, 0));
        var split = new Border { Width = 50, Background = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Left };
        var layer = new Panel { Width = 100, Height = 100, Background = Brushes.White, OpacityMask = Brushes.Black, Children = { split, glass } };
        ShowOver(layer);

        // Neither the bend nor the rim shows, and only the layer's own content is under the tint.
        var row = Row(glass, 70);
        AssertNear(Color.FromRgb(128, 0, 0), row[20]);
        AssertNear(Color.FromRgb(128, 0, 0), row[68]);
        AssertNear(Colors.Black, Row(glass, 23)[23]);

        glass.Frost = 12;
        Tick();
        Assert.True(Row(glass, 70)[68].G > 10, $"the layer's content is not blurred: {Row(glass, 70)[68]}");
    }

    [AvaloniaFact]
    public void WithoutShadersOrABackdropTheTintIsDrawnAlone()
    {
        List<string> calls = [];
        var shape = new RoundedRect(new Rect(0, 0, 100, 100), new CornerRadius(20));

        new GlassDrawOperation(shape, GlassProgram.Program, GlassProgram.UniformsOf(new Glass(), shape), ShaderTileMode.Clamp, 8, Colors.Red)
            .Render(DistortTests.NoLease.Create(calls));

        Assert.Equal(["PushClip", "DrawRectangle", "PopClip"], calls.Where(call => call != "GetFeature" && !call.StartsWith("get_", StringComparison.Ordinal)));
    }

    [AvaloniaFact]
    public void AnUncompiledProgramGivesTheFrostedPanel()
    {
        var glass = Clear();
        (glass.Tint, glass.Frost) = (Color.FromArgb(128, 255, 0, 0), 12);
        glass.ShaderEffect = new ShaderEffect(ShaderProgramTests.WithoutTheNativeLibrary(() => ShaderProgram.Shader(Sampled)));
        ShowOver(glass, Bar(0, 70, Brushes.Black));

        AssertNear(Color.FromRgb(128, 0, 0), Row(glass, 70)[30]);
        Assert.InRange(Row(glass, 70)[68].G, 10, 120);
    }

    private const string Sampled = "uniform shader content; half4 main(float2 p) { return content.eval(p); }";

    [AvaloniaFact]
    public void AShaderEffectReplacesTheLookAndKeepsTheCornersAndTheFrost()
    {
        var effect = new ShaderEffect(ShaderProgram.Shader(
            "uniform shader content; uniform float level; uniform float2 size; half4 main(float2 p) { return half4(level, size.x / 200, content.eval(p).b, 1); }"));
        effect["level"] = .25;
        var glass = new Glass { Width = 100, Height = 100, CornerRadius = new CornerRadius(40), Frost = 0, Tint = Colors.Red, Rim = 1, ShaderEffect = effect };
        ShowOver(glass, Bar(0, 70, Brushes.Black));

        AssertNear(Color.FromRgb(64, 128, 0), Row(glass, 70)[66]);
        AssertNear(Color.FromRgb(64, 128, 255), Row(glass, 70)[90]);
        AssertNear(Colors.Black, Row(glass, 23)[23]);

        effect["level"] = .75;
        glass.Frost = 12;
        Tick();
        var frosted = Row(glass, 70)[66];
        Assert.Equal(191, frosted.R, 2.0);
        Assert.InRange(frosted.B, 10, 120);
        Assert.Equal(0, effect.Snapshot[1]);
    }

    [AvaloniaTheory]
    [InlineData(ShaderTileMode.Clamp, 255)]
    [InlineData(ShaderTileMode.Decal, 0)]
    public void PastTheBackdropAShaderEffectsTileModeApplies(ShaderTileMode mode, byte alpha)
    {
        var glass = Clear();
        glass.ShaderEffect = new ShaderEffect(ShaderProgram.Shader(
            "uniform shader content; half4 main(float2 p) { return half4(content.eval(p + float2(500, 0)).aaa, 1); }"))
        { TileMode = mode };
        ShowOver(glass);

        AssertNear(Color.FromRgb(alpha, alpha, alpha), Row(glass, 70)[70]);
    }

    [AvaloniaFact]
    public void AnEffectThatIsNoSourceProgramIsRejected()
    {
        var glass = new Glass();

        Assert.Throws<ArgumentException>(() => glass.ShaderEffect = new ShaderEffect(ShaderProgram.ColorFilter(ShaderProgramTests.Invert)));
        Assert.Throws<ArgumentException>(() => glass.ShaderEffect = new ShaderEffect(ShaderProgram.Shader("half4 main(float2 p) { return half4(1); }")));
        Assert.Null(glass.ShaderEffect);
    }

    [AvaloniaFact]
    public void ADetachedGlassHoldsNoHandlerAndAReattachedOneBendsAndRedrawsAgain()
    {
        var effect = new ShaderEffect(ShaderProgram.Shader("uniform shader content; uniform float level; half4 main(float2 p) { return half4(level, content.eval(p).gb, 1); }"));
        var glass = Clear();
        glass.ShaderEffect = effect;
        var bar = Bar(0, 60, Brushes.Black);
        var canvas = (Canvas)ShowOver(glass, bar).Content!;
        Assert.Single(Handlers(effect)!.GetInvocationList());

        canvas.Children.Remove(glass);
        Tick();
        Assert.Null(Handlers(effect));

        canvas.Children.Add(glass);
        Tick();
        effect["level"] = 1;
        Tick();
        AssertNear(Colors.Red, Row(glass, 70)[40]);
        bar.Background = Brushes.Blue;
        Tick();
        AssertNear(Colors.Magenta, Row(glass, 70)[40]);

        glass.ShaderEffect = null;
        Assert.Null(Handlers(effect));
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "Changed")]
    private static extern ref Action<ShaderEffect>? Handlers(ShaderEffect effect);

    [AvaloniaFact]
    public void TheGlassLeavesItsOwnBackdropEffectToTheApp()
    {
        var glass = Clear();
        ShowOver(glass, Bar(0, 70, Brushes.Black));
        Assert.Null(glass.BackdropEffect);

        Seeked(glass, new() { ["BackdropBlur"] = 12 });
        Tick();

        Assert.Equal(12, Assert.IsType<BlurEffect>(glass.BackdropEffect).Radius);
        Assert.InRange(Row(glass, 70)[66].G, 10, 120);
    }

    [AvaloniaFact]
    public void InXamlTheLookIsSetByAttributes()
    {
        var view = new GlassXamlView();
        ShowInWindow(view);

        var pane = view.GetControl<Glass>("Pane");
        Assert.Equal((new CornerRadius(24, 0, 24, 0), 30d, 12d, .2, 6d), (pane.CornerRadius, pane.Thickness, pane.Bevel, pane.Dispersion, pane.Frost));
        Assert.Equal((Color.FromArgb(128, 255, 255, 255), .5, 270d), (pane.Tint, pane.Rim, pane.LightAngle));
        Assert.Same(view.GetControl<TextBlock>("Label"), pane.Child);
        AssertNear(Color.FromRgb(128, 128, 128), Row(view, 150)[50]);
    }

    private sealed class Counted : Control
    {
        public int Draws { get; private set; }

        public override void Render(DrawingContext context) => context.Custom(new Operation(this, new Rect(Bounds.Size)));

        private sealed class Operation(Counted owner, Rect bounds) : ICustomDrawOperation
        {
            public Rect Bounds => bounds;

            public bool HitTest(Point p) => false;

            public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);

            public void Render(ImmediateDrawingContext context) => owner.Draws++;

            public void Dispose()
            {
            }
        }
    }
}
