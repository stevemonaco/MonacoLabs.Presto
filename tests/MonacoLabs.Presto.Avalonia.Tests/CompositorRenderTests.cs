using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Tests;

/// <summary>Covers what a scene draws: the cached immutable brushes and the pixels the render loop puts on screen.</summary>
public sealed class CompositorRenderTests : CompositorTestBase
{
    [AvaloniaFact]
    public void TheBrushCacheReusesInstancesAndQuantizesOpacity()
    {
        var scene = new PixelScene(animate: false);

        Assert.Same(scene.BrushFor(Colors.Lime, 0.5), scene.BrushFor(Colors.Lime, 0.5));
        Assert.Same(scene.BrushFor(Colors.Lime, 0.5), scene.BrushFor(Colors.Lime, 0.5001));
        Assert.NotSame(scene.BrushFor(Colors.Lime, 0.5), scene.BrushFor(Colors.Lime, 0.6));
    }

    [AvaloniaFact]
    public void ABrushWithoutAnOpacityIsFullyOpaque()
    {
        var scene = new PixelScene(animate: false);

        var brush = scene.DefaultBrushFor(Colors.Lime);

        Assert.Equal(1, ((ISolidColorBrush)brush).Opacity);
        Assert.Same(scene.BrushFor(Colors.Lime, 1), brush);
    }

    [AvaloniaFact]
    public void AnAnimatingSceneRedrawsItselfEveryFrame()
    {
        var scene = new PixelScene(animate: true);
        var (_, canvas) = ShowScene(scene);

        Assert.True(Pump(() => scene.X > 4), "the scene animation never advanced");
        var first = Capture(canvas);
        Assert.True(Pump(() => scene.X > 24), "the scene animation stopped advancing");

        Assert.NotEqual(first, Capture(canvas));
    }

    [AvaloniaFact]
    public void ASceneThatNeverInvalidatesLeavesThePixelsAlone()
    {
        var (_, canvas) = ShowScene(new PixelScene(animate: false));
        Tick();

        var first = Capture(canvas);
        Tick();
        Tick();

        Assert.True(Contains(first, Colors.Lime), "the scene never drew its rectangle");
        Assert.Equal(first, Capture(canvas));
    }

    [AvaloniaFact]
    public void InvalidateRedrawsAnIdleSceneAndNothingElseDoes()
    {
        var (_, canvas) = ShowScene(new FieldScene());
        Tick();
        var first = Capture(canvas);

        canvas.Post(new FieldScene.MoveTo(24, Redraw: false));
        Tick();
        Tick();
        var unredrawn = Capture(canvas);

        canvas.Post(new FieldScene.MoveTo(24, Redraw: true));
        Tick();
        Tick();

        Assert.True(Contains(first, Colors.Lime), "the scene never drew its rectangle");
        Assert.Equal(first, unredrawn);
        Assert.NotEqual(first, Capture(canvas));
    }

    [AvaloniaTheory]
    [InlineData(Blend.Normal, 100, 100, 200)]
    [InlineData(Blend.Add, 255, 200, 250)]
    public void ALineInsideAPushedBlendBlendsWithTheControlUnderTheCanvasAndOneAfterItDoesNot(Blend blend, byte red, byte green, byte blue)
    {
        var canvas = new CompositorCanvas { Scene = new LineScene(blend) };
        new Window { Content = canvas, Background = new SolidColorBrush(Color.FromRgb(200, 100, 50)), Width = 64, Height = 64 }.Show();
        Tick();
        Tick();

        AssertNear(Color.FromRgb(red, green, blue), Row(canvas, 16)[32]);
        AssertNear(LineScene.Color, Row(canvas, 48)[32]);
    }

    [AvaloniaFact]
    public void WithoutBlendingAPushedBlendDrawsAsNormal()
    {
        var (_, canvas) = ShowScene(new LineScene(Blend.Add));
        List<string> calls = [];
        bool? supported = null;

        canvas.Invoke<LineScene>(s =>
        {
            s.Render(DistortTests.NoLease.Create(calls));
            supported = s.SupportsBlending;
        });
        Tick();

        Assert.Equal(["DrawLine", "DrawLine"], calls.Where(call => call != "GetFeature" && !call.StartsWith("get_", StringComparison.Ordinal)));
        Assert.False(supported);
    }

    [AvaloniaFact]
    public void ALaterDotCoversTheOnesBeforeIt()
    {
        var row = Row(ShowOnWhite(new DotsScene(Blend.Normal, new(new(24, 32), 12, Colors.Red), new(new(40, 32), 12, Colors.Blue))), 32);

        AssertNear(Colors.White, row[8]);
        AssertNear(Colors.Red, row[20]);
        AssertNear(Colors.Blue, row[32]);
        AssertNear(Colors.Blue, row[44]);
        AssertNear(Colors.White, row[56]);
    }

    [AvaloniaTheory]
    [InlineData(255, 0.5, 127)]
    [InlineData(128, 0.5, 191)]
    [InlineData(128, 4, 127)]
    [InlineData(255, -1, 255)]
    public void ADotsOpacityMultipliesItsColorsAlpha(byte alpha, double opacity, byte shade)
    {
        var row = Row(ShowOnWhite(new DotsScene(Blend.Normal, new SceneDot(new(32, 32), 12, new Color(alpha, 0, 0, 0), opacity))), 32);

        AssertNear(Color.FromRgb(shade, shade, shade), row[32]);
    }

    [AvaloniaTheory]
    [InlineData(Blend.Add, "#C896FF", "#FFFAFF")]
    [InlineData(Blend.Screen, "#A182DE", "#C6B3EB")]
    [InlineData(Blend.Multiply, "#27144E", "#0F081F")]
    public void OverlappingDotsBlendWithEachOtherAndTheControlUnderTheCanvas(Blend blend, string once, string twice)
    {
        var gray = Color.FromRgb(100, 100, 100);
        var row = Row(ShowOn(new SolidColorBrush(Color.FromRgb(100, 50, 200)), new DotsScene(blend, new(new(24, 32), 12, gray), new(new(40, 32), 12, gray))), 32);

        AssertNear(Color.Parse(once), row[20]);
        AssertNear(Color.Parse(twice), row[32]);
        AssertNear(Color.Parse(once), row[44]);
    }

    [AvaloniaFact]
    public void NoDotsDrawNothingAndAskForNoBackend()
    {
        List<string> calls = [];

        new DotsScene(Blend.Add).Draw(DistortTests.NoLease.Create(calls));

        Assert.DoesNotContain(calls, call => call == "GetFeature" || call.StartsWith("Draw", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void ADotWithoutARadiusDrawsNothing()
    {
        var scene = new DotsScene(Blend.Normal, new(new(32, 32), 0, Colors.Red), new(new(32, 32), -8, Colors.Red));
        List<string> calls = [];

        scene.Draw(DistortTests.NoLease.Create(calls));

        Assert.DoesNotContain(calls, call => call.StartsWith("Draw", StringComparison.Ordinal));
        Assert.Null(Extent(ShowOnWhite(scene), pixel => pixel != Colors.White));
    }

    [AvaloniaTheory]
    [InlineData(Blend.Normal, true)]
    [InlineData(Blend.Add, false)]
    public void WithoutBlendingDotsDrawOneAtATimeAsNormal(Blend blend, bool supported)
    {
        var scene = new DotsScene(blend, new(new(24, 32), 12, Colors.Red), new(new(40, 32), 8, Colors.Blue, .6));
        List<string> calls = [];
        List<object?[]> drawn = [];

        scene.Draw(DistortTests.NoLease.Create(calls, drawn));

        Assert.Equal(["DrawEllipse", "DrawEllipse"], calls.Where(call => call != "GetFeature" && !call.StartsWith("get_", StringComparison.Ordinal)));
        Assert.Equal([(Colors.Red, 1d, new Rect(12, 20, 24, 24)), (Colors.Blue, .6, new Rect(32, 24, 16, 16))], drawn.Select(Ellipse));
        Assert.Equal(supported, scene.SupportsBlending);

        static (Color, double, Rect) Ellipse(object?[] args)
        {
            var brush = (ISolidColorBrush)args[0]!;
            return (brush.Color, brush.Opacity, (Rect)args[2]!);
        }
    }

    [AvaloniaFact]
    public void ALineTapersFromItsWidthAtOneEndToNothingAtTheOther()
    {
        var canvas = ShowOnWhite(new StrokeScene([new(new(4, 32), 24), new(new(60, 32), 0)], [new(0, 2, Colors.Black)]));

        Assert.Equal((23, 12, 0), (Darkened(6), Darkened(32), Darkened(60)));

        int Darkened(int x) => (int)Math.Round(Enumerable.Range(0, 64).Sum(y => (255 - Row(canvas, y)[x].R) / 255.0));
    }

    [AvaloniaFact]
    public void ALineFadesFromOpaqueToNothing()
    {
        var row = Row(ShowOnWhite(new StrokeScene([new(new(0, 32), 10), new(new(64, 32), 10, 0)], [new(0, 2, Colors.Black)])), 32);

        Assert.InRange(row[1].R, 0, 12);
        Assert.InRange(row[32].R, 124, 134);
        Assert.InRange(row[62].R, 243, 255);
    }

    [AvaloniaTheory]
    [InlineData(1, 64)]
    [InlineData(2, 128)]
    [InlineData(0.5, 32)]
    public void AThinSlantedLineCoversAsMuchAsItsWidth(double width, double covered)
    {
        var canvas = ShowOnWhite(new StrokeScene([new(new(0, 20.3), width), new(new(64, 31.6), width)], [new(0, 2, Colors.Black)]));

        var ink = Enumerable.Range(0, 64).Sum(y => Row(canvas, y).Sum(pixel => (255 - pixel.R) / 255.0));

        // Its vertical cut is its width over the cosine of its slope.
        Assert.Equal(covered * Math.Sqrt(1 + Math.Pow(11.3 / 64, 2)), ink, covered * 0.04);
        Assert.Contains(Row(canvas, 26), pixel => pixel.R is > 20 and < 235);
    }

    [AvaloniaTheory]
    [InlineData(Blend.Normal, "#646464", "#969696")]
    [InlineData(Blend.Add, "#C896FF", "#FFFFFF")]
    [InlineData(Blend.Multiply, "#27144E", "#170C2E")]
    public void LinesDrawInOrderAndBlendWithEachOtherAndTheControlUnderTheCanvas(Blend blend, string first, string both)
    {
        ScenePoint[] points = [new(new(0, 32), 12), new(new(48, 32), 12), new(new(16, 32), 12), new(new(64, 32), 12)];
        var scene = new StrokeScene(points, [new(0, 2, Color.FromRgb(100, 100, 100)), new(2, 2, Color.FromRgb(150, 150, 150))], blend);

        var row = Row(ShowOn(new SolidColorBrush(Color.FromRgb(100, 50, 200)), scene), 32);

        AssertNear(Color.Parse(first), row[8]);
        AssertNear(Color.Parse(both), row[32]);
    }

    [AvaloniaFact]
    public void ATranslucentLineCoversItselfAgainWhereItCrossesItselfButNotAtItsTurns()
    {
        ScenePoint[] points = [new(new(8, 16), 8, .5), new(new(48, 48), 8, .5), new(new(48, 16), 8, .5), new(new(8, 48), 8, .5)];

        var canvas = ShowOnWhite(new StrokeScene(points, [new(0, 4, Colors.Black)]));

        AssertNear(Color.FromRgb(63, 63, 63), Row(canvas, 32)[28]);
        Assert.All(Enumerable.Range(0, 64), y => Assert.All(Row(canvas, y)[38..], pixel => Assert.InRange(pixel.R, 125, 255)));
        // Rounded to half the width beyond the corners, where a miter would reach on to 10 and more.
        var extent = Extent(canvas, pixel => pixel.R < 250)!.Value;
        Assert.InRange(extent.Bottom, 51, 53);
        Assert.InRange(extent.Right, 51, 53);
    }

    [AvaloniaTheory]
    [InlineData(32)]
    [InlineData(8)]
    public void PointsAtOnePlaceDrawAsOne(double y)
    {
        ScenePoint start = new(new(8, 8), 6, .5), corner = new(new(32, y), 6, .5), end = new(new(56, 8), 6, .5);

        var once = ShowOnWhite(new StrokeScene([start, corner, end], [new(0, 3, Colors.Black)]));
        var repeated = ShowOnWhite(new StrokeScene([start, start, corner, corner, corner, end, end], [new(0, 7, Colors.Black)]));

        Assert.NotNull(Extent(once, pixel => pixel != Colors.White));
        Assert.Equal(Capture(once), Capture(repeated));
    }

    [AvaloniaFact]
    public void NoLinesDrawNothingAndAskForNoBackend()
    {
        List<string> calls = [];

        new StrokeScene([new(new(0, 32), 10), new(new(64, 32), 10)], [], Blend.Add).Draw(DistortTests.NoLease.Create(calls));

        Assert.DoesNotContain(calls, call => call == "GetFeature" || call.StartsWith("Draw", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void ALineOfFewerThanTwoPointsDrawsNothing()
    {
        var scene = new StrokeScene([new(new(32, 32), 10), new(new(32, 32), 10)], [new(0, 0, Colors.Red), new(0, 1, Colors.Red), new(0, 2, Colors.Red)]);

        Assert.Null(Extent(ShowOnWhite(scene), pixel => pixel != Colors.White));
    }

    [AvaloniaTheory]
    [InlineData(1, 2)]
    [InlineData(-1, 1)]
    [InlineData(0, -1)]
    public void ALineOutsideThePointsThrowsBeforeAnythingIsDrawn(int start, int count)
    {
        List<string> calls = [];
        var scene = new StrokeScene([new(new(0, 32), 10), new(new(64, 32), 10)], [new(0, 2, Colors.Red), new(start, count, Colors.Red)]);
        var context = DistortTests.NoLease.Create(calls);

        Assert.Throws<ArgumentOutOfRangeException>(() => scene.Draw(context));

        Assert.DoesNotContain(calls, call => call == "GetFeature" || call.StartsWith("Draw", StringComparison.Ordinal));
    }

    [AvaloniaTheory]
    [InlineData(Blend.Normal, true)]
    [InlineData(Blend.Add, false)]
    public void WithoutStrokesLinesDrawSegmentBySegmentAsNormal(Blend blend, bool supported)
    {
        ScenePoint[] points = [new(new(0, 8), 4), new(new(32, 8), 2, .6), new(new(48, 8), 0, .2), new(new(64, 8), 0), new(new(0, 40), 4), new(new(64, 40), 4, .2)];
        var scene = new StrokeScene(points, [new(0, 4, Colors.Red), new(4, 2, Colors.Blue), new(5, 1, Colors.Lime)], blend);
        List<string> calls = [];
        List<object?[]> drawn = [];

        scene.Draw(DistortTests.NoLease.Create(calls, drawn));

        Assert.Equal(["DrawLine", "DrawLine", "DrawLine"], calls.Where(call => call != "GetFeature" && !call.StartsWith("get_", StringComparison.Ordinal)));
        Assert.Equal(
        [
            (Colors.Red, .8, 3d, new Point(0, 8), new Point(32, 8)),
            (Colors.Red, .4, 1d, new Point(32, 8), new Point(48, 8)),
            (Colors.Blue, .6, 4d, new Point(0, 40), new Point(64, 40)),
        ], drawn.Select(Line));
        Assert.Equal(supported, scene.SupportsBlending);

        static (Color, double, double, Point, Point) Line(object?[] args)
        {
            var pen = (IPen)args[0]!;
            var brush = (ISolidColorBrush)pen.Brush!;
            return (brush.Color, brush.Opacity, pen.Thickness, (Point)args[1]!, (Point)args[2]!);
        }
    }

    [AvaloniaFact]
    public void FillShaderPaintsTheProgramOverTheCanvas()
    {
        var scene = new ShaderScene(ShaderProgram.Shader(ShaderScene.Blue));
        var canvas = ShowOnWhite(scene);

        Assert.True(scene.Filled);
        AssertNear(Colors.Blue, Row(canvas, 32)[16]);
        AssertNear(Colors.White, Row(canvas, 32)[48]);
    }

    [AvaloniaFact]
    public void FillShaderDrawsNothingAndReturnsFalseWithoutShadersOrACompiledProgram()
    {
        var uncompiled = new ShaderScene(ShaderProgramTests.WithoutTheNativeLibrary(() => ShaderProgram.Shader(ShaderScene.Blue)));
        var canvas = ShowOnWhite(uncompiled);
        List<string> calls = [];

        var withoutShaders = new ShaderScene(ShaderProgram.Shader(ShaderScene.Blue)).Fill(DistortTests.NoLease.Create(calls));

        Assert.False(uncompiled.Filled);
        Assert.Null(Extent(canvas, pixel => pixel != Colors.White));
        Assert.False(withoutShaders);
        Assert.DoesNotContain(calls, call => call.StartsWith("Draw", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void FillShaderThrowsForAProgramOfAnotherKind() =>
        Assert.Throws<ArgumentException>(() => new ShaderScene(ShaderProgram.ColorFilter(ShaderProgramTests.Invert)).Fill(DistortTests.NoLease.Create([])));

    private static CompositorCanvas ShowOnWhite(CompositorScene scene) => ShowOn(Brushes.White, scene);

    private static CompositorCanvas ShowOn(IBrush background, CompositorScene scene)
    {
        var canvas = new CompositorCanvas { Scene = scene };
        new Window { Content = canvas, Background = background, Width = 64, Height = 64 }.Show();
        Tick();
        Tick();
        return canvas;
    }

    private static bool Contains(byte[] pixels, Color color)
    {
        for (var i = 0; i + 3 < pixels.Length; i += 4)
        {
            if (pixels[i] == color.R && pixels[i + 1] == color.G && pixels[i + 2] == color.B)
                return true;
        }
        return false;
    }

    private sealed class PixelScene(bool animate) : CompositorScene
    {
        private readonly Mover _mover = new();

        public double X => _mover.X;

        public IImmutableBrush BrushFor(Color color, double opacity) => Brush(color, opacity);

        public IImmutableBrush DefaultBrushFor(Color color) => Brush(color);

        protected override void OnAttached()
        {
            if (animate)
                Presto.Animate(_mover, new() { ["X"] = 40, Duration = 2000, Ease = "linear" });
        }

        protected override void OnRender(ImmediateDrawingContext context, Size size) =>
            context.DrawRectangle(Brush(Colors.Lime), null, new Rect(_mover.X, 8, 20, 20));

        private sealed class Mover
        {
            public double X { get; set; }
        }
    }

    /// <summary>One line inside a pushed blend, and one after it.</summary>
    private sealed class LineScene(Blend blend) : CompositorScene
    {
        public static readonly Color Color = Color.FromRgb(100, 100, 200);

        protected override void OnRender(ImmediateDrawingContext context, Size size)
        {
            var pen = new ImmutablePen(Brush(Color), 10);
            using (PushBlend(context, blend))
                context.DrawLine(pen, new Point(0, 16), new Point(64, 16));
            context.DrawLine(pen, new Point(0, 48), new Point(64, 48));
        }
    }

    private sealed class DotsScene(Blend blend, params SceneDot[] dots) : CompositorScene
    {
        public void Draw(ImmediateDrawingContext context) => FillDots(context, dots, blend);

        protected override void OnRender(ImmediateDrawingContext context, Size size) => Draw(context);
    }

    private sealed class StrokeScene(ScenePoint[] points, SceneLine[] lines, Blend blend = Blend.Normal) : CompositorScene
    {
        public void Draw(ImmediateDrawingContext context) => StrokeLines(context, points, lines, blend);

        protected override void OnRender(ImmediateDrawingContext context, Size size) => Draw(context);
    }

    /// <summary>Fills the left half of its canvas through a program.</summary>
    private sealed class ShaderScene(ShaderProgram program) : CompositorScene
    {
        public const string Blue = "half4 main(float2 p) { return half4(0, 0, 1, 1); }";

        private readonly ShaderEffect _effect = new(program);

        public bool? Filled { get; private set; }

        public bool Fill(ImmediateDrawingContext context) => FillShader(context, _effect, new Rect(0, 0, 32, 64));

        protected override void OnRender(ImmediateDrawingContext context, Size size) => Filled = Fill(context);
    }

    /// <summary>Draws from a field nothing animates, so the only thing that can repaint it is <c>Invalidate</c>.</summary>
    private sealed class FieldScene : CompositorScene
    {
        private double _x;

        protected override void OnMessage(object message)
        {
            if (message is not MoveTo move)
                return;
            _x = move.X;
            if (move.Redraw)
                Invalidate();
        }

        protected override void OnRender(ImmediateDrawingContext context, Size size) =>
            context.DrawRectangle(Brush(Colors.Lime), null, new Rect(_x, 8, 20, 20));

        internal sealed record MoveTo(double X, bool Redraw);
    }
}
