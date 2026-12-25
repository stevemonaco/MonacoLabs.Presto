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

        canvas.Invoke<LineScene>(s => s.Render(DistortTests.NoLease.Create(calls)));
        Tick();

        Assert.Equal(["DrawLine", "DrawLine"], calls.Where(call => call != "GetFeature" && !call.StartsWith("get_", StringComparison.Ordinal)));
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

    private static CompositorCanvas ShowOnWhite(CompositorScene scene)
    {
        var canvas = new CompositorCanvas { Scene = scene };
        new Window { Content = canvas, Background = Brushes.White, Width = 64, Height = 64 }.Show();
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
