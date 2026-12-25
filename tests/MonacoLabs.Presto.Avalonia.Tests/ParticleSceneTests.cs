using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Rendering.Skia;
using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto.Tests;

/// <summary>Emitted particles stepped and drawn on the render thread by a <see cref="ParticleScene"/>.</summary>
public sealed class ParticleSceneTests : CompositorTestBase
{
    private static readonly EmitterParams Still = new()
    {
        Speed = (0, 0),
        Size = new(8, 8),
        Opacity = new(1, 1),
        Lifetime = (60000, 60000),
        Seed = 1,
    };

    private static readonly Point Origin = new(32, 32);

    [AvaloniaFact]
    public void ABurstDrawsAroundItsOriginAndNothingOnceItFinishes()
    {
        var scene = new ParticleScene();
        var canvas = ShowParticles(scene);
        var finished = false;

        canvas.Invoke<ParticleScene>(s => s.Add(Still with { Burst = 12, Lifetime = (500, 500) }, new Point(20, 24), () => finished = true));

        Assert.True(Pump(() => CountPixels(canvas, new Rect(10, 14, 20, 20), Colors.Black) > 0), "the burst never drew");
        Assert.Equal(0, CountPixels(canvas, new Rect(40, 0, 24, 64), Colors.Black));
        Assert.True(Pump(() => finished, 300), "the burst never finished");
        Tick();
        Assert.Equal(0, CountPixels(canvas, new Rect(canvas.Bounds.Size), Colors.Black));
    }

    [AvaloniaFact]
    public void EmptyParticleSceneStopsRequestingRenderFrames()
    {
        var scene = new ParticleScene();
        var canvas = ShowParticles(scene);
        Pump(static () => false, 3);
        Assert.False(scene.Engine.IsRunning);

        TickFor(5000);
        canvas.Invoke<ParticleScene>(s => s.Add(Still with { Burst = 12, Lifetime = (100, 100) }, Origin));
        Assert.True(Pump(() => CountPixels(canvas, new Rect(28, 28, 8, 8), Colors.Black) > 0, 3), "a burst after an idle gap aged by the whole gap");
        Assert.True(scene.Engine.IsRunning);

        Assert.True(Pump(() => !scene.Engine.IsRunning, 30), "the scene kept ticking after its burst finished");
        Assert.Equal(0, CountPixels(canvas, new Rect(canvas.Bounds.Size), Colors.Black));
        var idle = scene.Engine._lastTickTime;
        Pump(static () => false, 5);
        Assert.Equal(idle, scene.Engine._lastTickTime);

        canvas.Invoke<ParticleScene>(s => s.AddFormation([Origin], Colors.White, 8));
        Assert.True(Pump(() => CountPixels(canvas, new Rect(28, 28, 8, 8), Colors.Black) > 0, 3), "the formation never drew");
        Assert.True(scene.Engine.IsRunning);
    }

    [AvaloniaFact]
    public void SeveralSystemsNeverExceedTheSceneCap()
    {
        var scene = new ParticleScene { MaxLive = 50 };
        var canvas = ShowParticles(scene);

        for (var i = 0; i < 3; i++)
            canvas.Invoke<ParticleScene>(s => s.Add(Still with { Burst = 40, Rate = 2000 }, Origin));
        Tick();

        Assert.Equal(50, scene.Live);
        for (var i = 0; i < 10; i++)
        {
            Tick();
            Assert.True(scene.Live <= 50, $"{scene.Live} live");
        }
        Assert.Equal(4000, new ParticleScene().MaxLive);
    }

    [AvaloniaTheory]
    [InlineData("Rect")]
    [InlineData("RoundedRect")]
    [InlineData("Circle")]
    [InlineData("Streak")]
    [InlineData("Glyph")]
    [InlineData("Bitmap")]
    [InlineData("FromGeometry")]
    [InlineData("Glow")]
    public void EveryShapeDraws(string name)
    {
        var scene = new ParticleScene();
        var canvas = ShowParticles(scene);

        canvas.Invoke<ParticleScene>(s => s.Add(Still with { Burst = 1, Size = new(16, 16), Spin = (0.1, 0.1), Shape = Shape(name) }, Origin));

        Assert.True(Pump(() => CountPixels(canvas, new Rect(8, 8, 48, 48), Colors.Black) > 0), $"{name} drew nothing");
    }

    [AvaloniaFact]
    public void EachSystemReportsItsFinishOnTheUIThreadAndIsDropped()
    {
        var scene = new ParticleScene();
        var canvas = ShowParticles(scene);
        var finishes = new List<(string Name, bool OnUIThread)>();

        canvas.Invoke<ParticleScene>(s => s.Add(Still with { Burst = 1, Lifetime = (100, 100) }, Origin, () => finishes.Add(("short", Dispatcher.UIThread.CheckAccess()))));
        canvas.Invoke<ParticleScene>(s => s.Add(Still with { Burst = 1, Lifetime = (400, 400) }, Origin, () => finishes.Add(("long", Dispatcher.UIThread.CheckAccess()))));

        Assert.True(Pump(() => finishes.Count == 2, 300), "a system never finished");
        Assert.Equal([("short", true), ("long", true)], finishes);
        Assert.Equal(0, scene.SystemCount);
    }

    [AvaloniaFact]
    public void APausedSystemIsNeitherSteppedNorDroppedAndKeepsDrawingWhereItIs()
    {
        var scene = new ParticleScene();
        var canvas = ShowParticles(scene);
        ParticleSystem? system = null;
        canvas.Invoke<ParticleScene>(s => system = s.Add(Still with { Burst = 1, Speed = (0.02, 0.02), Lifetime = (100, 100) }, Origin));
        Tick();
        canvas.Invoke<ParticleScene>(_ => system!.Paused = true);
        Tick();
        var before = system!.Particles[0];

        TickFor(300);

        var after = system.Particles[0];
        Assert.Equal(1, scene.SystemCount);
        Assert.Equal((before.X, before.Y, before.Age), (after.X, after.Y, after.Age));
        Assert.True(CountPixels(canvas, new Rect(after.X - 3, after.Y - 3, 6, 6), Colors.Black) > 0, "the paused particle is not drawn");

        canvas.Invoke<ParticleScene>(_ => system.Paused = false);
        Assert.True(Pump(() => scene.SystemCount == 0, 30), "the resumed system never finished");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShapesTurnByTheParticlesRotationAndFlutterNarrowsThemByTheCosineOfItsPhase(bool flutter)
    {
        var scene = new ParticleScene();
        var canvas = ShowParticles(scene);
        ParticleSystem? system = null;
        var parameters = Still with { Burst = 1, Size = new(24, 24), Shape = ParticleShape.Rect, Seed = 3 };
        parameters = flutter ? parameters with { Flutter = 1e-9 } : parameters with { Spin = (1e-9, 1e-9) };

        canvas.Invoke<ParticleScene>(s => system = s.Add(parameters, Origin));
        Tick();
        Tick();

        var particle = system!.Particles[0];
        var turn = Utils.DegToRad(particle.Rotation);
        var (width, height) = flutter
            ? (24 * Math.Abs(Math.Cos(particle.FlutterPhase)), 24d)
            : (24 * (Math.Abs(Math.Cos(turn)) + Math.Abs(Math.Sin(turn))), 24 * (Math.Abs(Math.Cos(turn)) + Math.Abs(Math.Sin(turn))));
        Assert.True(Math.Abs(width - 24) > 3, $"seed 3 gives a width of {width}, too close to the unturned square");
        var drawn = Drawn(canvas);
        Assert.InRange(drawn.Width, width - 1, width + 2);
        Assert.InRange(drawn.Height, height - 1, height + 2);
    }

    [AvaloniaTheory]
    [InlineData(false, false, 100)]
    [InlineData(true, false, 100)]
    [InlineData(true, true, 102)]
    public void AColorMixedTowardsAnEndColorIsQuantizedToFourBitsPerChannel(bool mix, bool end, byte shown)
    {
        var gray = new PrestoColor(100, 100, 100);
        var scene = new ParticleScene();
        var canvas = ShowParticles(scene);

        canvas.Invoke<ParticleScene>(s => s.Add(Still with
        {
            Burst = 1,
            Size = new(16, 16),
            Shape = ParticleShape.Rect,
            Colors = [gray],
            ColorMix = mix ? new(0, 0) : null,
            EndColor = end ? gray : null,
        }, Origin));

        Assert.True(Pump(() => Row(canvas, 32)[32] != Colors.Black), "the particle never drew");
        Assert.Equal(Color.FromRgb(shown, shown, shown), Row(canvas, 32)[32]);
    }

    [AvaloniaFact]
    public void ARampedColorIsQuantizedToFourBitsPerChannel()
    {
        var gray = new PrestoColor(100, 100, 100);
        var canvas = ShowParticles(new ParticleScene());

        canvas.Invoke<ParticleScene>(s => s.Add(Still with { Burst = 1, Size = new(16, 16), Shape = ParticleShape.Rect, ColorOverLife = new((0, gray)) }, Origin));

        Assert.True(Pump(() => Row(canvas, 32)[32] != Colors.Black), "the particle never drew");
        Assert.Equal(Color.FromRgb(102, 102, 102), Row(canvas, 32)[32]);
    }

    [AvaloniaFact]
    public void ARampOverManyFramesReusesItsBrushes()
    {
        var scene = new ParticleScene();
        var canvas = ShowParticles(scene);
        ParticleSystem? system = null;

        canvas.Invoke<ParticleScene>(s => system = s.Add(Still with { Burst = 1, Lifetime = (4000, 4000), ColorOverLife = new((0, new(255, 255, 255)), (1, new(0, 0, 0))) }, Origin));
        var colors = new HashSet<PrestoColor>();
        Assert.True(Pump(() =>
        {
            if (system is { Live: > 0 })
                colors.Add(system.Particles[0].Color);
            return system is { IsFinished: true };
        }, 600), "the particle never finished");

        Assert.True(colors.Count > 100, $"{colors.Count} colors");
        Assert.InRange(scene.CachedBrushCount, 8, 16);
    }

    [AvaloniaTheory]
    [InlineData(' ')]
    [InlineData('')]
    [InlineData('é')]
    public void AGlyphOutsidePrintableAsciiIsRejected(char glyph) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ParticleShape.Glyph(glyph));

    [AvaloniaFact]
    public void ParticleShapeGlyphReusesASharedSceneText()
    {
        var a = ParticleShape.Glyph('A');
        var z = ParticleShape.Glyph('Z');

        Assert.NotNull(a.Text);
        Assert.Same(a.Text, z.Text);
        Assert.Equal(ParticleShape.Glyph('A'), a);

        a.Dispose();
        Assert.True(z.Text!.RunCount > 0);
    }

    [AvaloniaFact]
    public void DisposingFromGeometryShapeDisposesOwnedBitmapWithoutDisposingCallerBitmap()
    {
        var triangle = Geometry.Parse("M 0,0 L 10,0 L 5,10 Z");
        foreach (var bad in (Size[])[new(0, 10), new(10, 0), new(-4, 10), new(10, -4), new(double.NaN, 10), new(10, double.PositiveInfinity)])
            Assert.Throws<ArgumentOutOfRangeException>(() => ParticleShape.FromGeometry(triangle, bad));

        var owned = ParticleShape.FromGeometry(triangle, new Size(10, 10));
        var ownedBitmap = Assert.IsType<RenderTargetBitmap>(owned.Image);
        var hashBefore = owned.GetHashCode();

        owned.Dispose();
        owned.Dispose();

        Assert.Equal(hashBefore, owned.GetHashCode());
        Assert.Throws<ObjectDisposedException>(() => ownedBitmap.CreateDrawingContext());

        using var callerBitmap = WhiteSquare();
        var wrapped = ParticleShape.Bitmap(callerBitmap);
        wrapped.Dispose();
        wrapped.Dispose();

        using (var context = callerBitmap.CreateDrawingContext())
            context.FillRectangle(Brushes.White, new Rect(0, 0, 8, 8));
        ParticleShape.Rect.Dispose();
    }

    [AvaloniaFact]
    public void ADisposedFromGeometryShapeAndItsCopiesDrawNothing()
    {
        var shape = ParticleShape.FromGeometry(Geometry.Parse("M 0,0 L 10,0 L 5,10 Z"), new Size(10, 10));
        var scene = new ShapeScene(shape with { });
        var canvas = new CompositorCanvas { Scene = scene, Width = 64, Height = 64 };
        new Window { Content = canvas, Background = Brushes.Black, Width = 64, Height = 64 }.Show();
        Tick();
        Assert.True(Pump(() => scene.Draws > 0), "the scene never rendered");
        Assert.True(CountPixels(canvas, new Rect(canvas.Bounds.Size), Colors.Black) > 0);

        shape.Dispose();
        var draws = scene.Draws;
        Assert.True(Pump(() => scene.Draws > draws), "the scene never rendered after the dispose");

        Assert.Null(scene.Failure);
        Assert.Equal(0, CountPixels(canvas, new Rect(canvas.Bounds.Size), Colors.Black));
    }

    private sealed class ShapeScene(ParticleShape shape) : CompositorScene
    {
        public int Draws { get; private set; }

        public Exception? Failure { get; private set; }

        protected override void OnAttached() => Presto.CreateTimer(new() { Duration = 600000 });

        protected override void OnRender(ImmediateDrawingContext context, Size size)
        {
            try
            {
                using (context.PushPreTransform(Matrix.CreateTranslation(size.Width / 2, size.Height / 2)))
                    shape.DrawImage(context, 20, 1);
            }
            catch (Exception e)
            {
                Failure = e;
            }
            Draws++;
        }
    }

    private static readonly Color Backdrop = Color.FromRgb(200, 100, 50);

    [AvaloniaTheory]
    [InlineData(Blend.Normal, 100, 100, 200)]
    [InlineData(Blend.Add, 255, 255, 255)]
    [InlineData(Blend.Screen, 235, 198, 245)]
    [InlineData(Blend.Multiply, 31, 15, 31)]
    public void OverlappingParticlesBlendWithEachOtherAndTheControlUnderTheCanvas(Blend blend, byte red, byte green, byte blue)
    {
        var canvas = ShowParticles(new ParticleScene(), Backdrop);

        canvas.Invoke<ParticleScene>(s => s.Add(Square(2, new(100, 100, 200), blend), Origin));

        Assert.True(Pump(() => Row(canvas, 32)[32] != Backdrop), "the particles never drew");
        AssertNear(Color.FromRgb(red, green, blue), Row(canvas, 32)[32]);
        Assert.Equal(Backdrop, Row(canvas, 32)[4]);
    }

    [AvaloniaTheory]
    [InlineData("Rect")]
    [InlineData("RoundedRect")]
    [InlineData("Circle")]
    [InlineData("Streak")]
    [InlineData("Glyph")]
    [InlineData("Bitmap")]
    [InlineData("FromGeometry")]
    public void EveryShapeAddsEachParticleToTheOnesUnderIt(string name)
    {
        var canvas = ShowParticles(new ParticleScene(), Color.FromRgb(20, 40, 60));

        canvas.Invoke<ParticleScene>(s => s.Add(Still with { Burst = 2, Spread = 0, Size = new(24, 24), Opacity = new(0.2, 0.2), Colors = [new(255, 255, 255)], Shape = Shape(name) with { Blend = Blend.Add } }, Origin));

        // Two white particles at 0.2 add 51 each.
        Assert.True(Pump(() => Extent(canvas, pixel => Math.Abs(pixel.R - 122) <= 2 && Math.Abs(pixel.G - 142) <= 2 && Math.Abs(pixel.B - 162) <= 2) is not null), $"{name} never added up");
        Assert.Null(Extent(canvas, pixel => pixel.R > 124));
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABlendedShapeKeepsItsRotationFlutterAndSize(bool flutter)
    {
        var parameters = Still with { Burst = 1, Size = new(24, 24), Seed = 3 };
        parameters = flutter ? parameters with { Flutter = 1e-9 } : parameters with { Spin = (1e-9, 1e-9) };

        Assert.Equal(Box(Blend.Normal), Box(Blend.Add));

        Rect Box(Blend blend)
        {
            var canvas = ShowParticles(new ParticleScene());
            canvas.Invoke<ParticleScene>(s => s.Add(parameters with { Shape = ParticleShape.Rect with { Blend = blend } }, Origin));
            Assert.True(Pump(() => CountPixels(canvas, new Rect(canvas.Bounds.Size), Colors.Black) > 0), "the particle never drew");
            return Drawn(canvas);
        }
    }

    [AvaloniaTheory]
    [InlineData(false, 100, 100)]
    [InlineData(true, 100, 0)]
    public void SystemsDrawInTheOrderAddedEachWithItsOwnBlend(bool addFirst, byte red, byte green)
    {
        var canvas = ShowParticles(new ParticleScene());
        EmitterParams[] systems = [Square(1, new(100, 0, 0), Blend.Normal), Square(1, new(0, 100, 0), Blend.Add)];
        if (addFirst)
            Array.Reverse(systems);

        canvas.Invoke<ParticleScene>(s =>
        {
            foreach (var system in systems)
                s.Add(system, Origin);
        });

        Assert.True(Pump(() => Row(canvas, 32)[32] != Colors.Black), "the particles never drew");
        AssertNear(Color.FromRgb(red, green, 0), Row(canvas, 32)[32]);
    }

    [AvaloniaTheory]
    [InlineData("Circle")]
    [InlineData("Glyph")]
    [InlineData("Bitmap")]
    [InlineData("Glow")]
    public void WithoutBlendingABlendedSystemDrawsAsNormal(string name)
    {
        var shape = Shape(name);

        var (normal, _) = Calls(shape);
        var (blended, supported) = Calls(shape with { Blend = Blend.Add });

        Assert.Contains(normal, call => call.StartsWith("Draw", StringComparison.Ordinal));
        Assert.Equal(normal, blended);
        Assert.False(supported);

        static (List<string> Calls, bool Supported) Calls(ParticleShape shape)
        {
            var scene = new ParticleScene();
            var canvas = ShowParticles(scene);
            canvas.Invoke<ParticleScene>(s => s.Add(Still with { Burst = 2, Shape = shape }, Origin));
            Assert.True(Pump(() => scene.Live == 2), "the system never emitted");
            Assert.True(scene.SupportsBlending);
            List<string> calls = [];
            bool? supported = null;
            canvas.Invoke<ParticleScene>(s =>
            {
                s.Render(DistortTests.NoLease.Create(calls));
                supported = s.SupportsBlending;
            });
            Assert.True(Pump(() => supported is not null), "the scene never rendered");
            return ([.. calls.Where(call => call != "GetFeature")], supported!.Value);
        }
    }

    [AvaloniaFact]
    public void ShapesThatDifferOnlyInBlendAreNotEqual()
    {
        var add = ParticleShape.Circle with { Blend = Blend.Add };

        Assert.NotEqual(ParticleShape.Circle, add);
        Assert.Equal(ParticleShape.Circle with { Blend = Blend.Add }, add);
        Assert.Equal(Blend.Normal, ParticleShape.Circle.Blend);
    }

    [AvaloniaTheory]
    [InlineData(Blend.Normal, 1, 1, 149, 73)]
    [InlineData(Blend.Add, 1, 1, 149, 73)]
    [InlineData(Blend.Add, 2, 1, 255, 147)]
    [InlineData(Blend.Normal, 1, 0.25, 153, 153)]
    [InlineData(Blend.Add, 1, 0.25, 153, 153)]
    public void AGlowFallsFromItsOpacityInTheCenterToNothingAtItsEdge(Blend blend, int count, double falloff, byte center, byte halfway)
    {
        var row = GlowRow(blend, count, falloff);

        // The pixels' own centers are 0.5 and 12.5 of the 24 from the glow's, whose opacity is 153.
        AssertNear(Color.FromRgb(center, 0, 0), row[32]);
        AssertNear(Color.FromRgb(halfway, 0, 0), row[44]);
        Assert.True(row[55].R < row[52].R && row[52].R < row[50].R, $"{row[50]}, {row[52]}, {row[55]}");
        Assert.InRange(row[55].R, 0, (byte)(count * 14));
        Assert.Equal(Colors.Black, row[57]);
    }

    [AvaloniaTheory]
    [InlineData(Blend.Normal)]
    [InlineData(Blend.Add)]
    public void AGlowWithoutFalloffIsAFlatDisc(Blend blend)
    {
        var row = GlowRow(blend, 1, 0);

        Assert.All(row[9..55], pixel => AssertNear(Color.FromRgb(153, 0, 0), pixel));
        Assert.Equal(Colors.Black, row[57]);
    }

    private static Color[] GlowRow(Blend blend, int count, double falloff)
    {
        var canvas = ShowParticles(new ParticleScene());
        canvas.Invoke<ParticleScene>(s => s.Add(
            Still with { Burst = count, Size = new(48, 48), Opacity = new(0.6, 0.6), Colors = [new(255, 0, 0)], Shape = ParticleShape.Glow(falloff) with { Blend = blend } }, Origin));
        Assert.True(Pump(() => Row(canvas, 32)[32] != Colors.Black), "the glow never drew");
        return Row(canvas, 32);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    [InlineData(double.NaN)]
    public void AGlowsFalloffOutsideZeroToOneIsRejected(double falloff) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => ParticleShape.Glow(falloff));

    [Fact]
    public void GlowsAreEqualWhenTheirFalloffIs()
    {
        Assert.Equal(ParticleShape.Glow(1), ParticleShape.Glow());
        Assert.Equal(ParticleShape.Glow(0.5).GetHashCode(), ParticleShape.Glow(0.5).GetHashCode());
        Assert.NotEqual(ParticleShape.Glow(0.5), ParticleShape.Glow());
        Assert.NotEqual(ParticleShape.Circle, ParticleShape.Glow());
    }

    [AvaloniaFact]
    public void GlowsOfManyColorsStayWithinTheCacheBound()
    {
        var scene = new ParticleScene();
        var canvas = ShowParticles(scene);
        var colors = Enumerable.Range(0, 1500).Select(i => new PrestoColor(255, (byte)(i / 256), (byte)i)).ToArray();

        canvas.Invoke<ParticleScene>(s => s.Add(
            Still with { Burst = 4000, MaxParticles = 4000, Colors = colors, Shape = ParticleShape.Glow() }, Origin));

        Assert.True(Pump(() => CountPixels(canvas, new Rect(canvas.Bounds.Size), Colors.Black) > 0), "the glows never drew");
        Assert.InRange(scene.CachedBrushCount, 1, CompositorScene.BrushCacheLimit);
    }

    [Fact]
    public void AFullGlowCacheDisposesItsShaders()
    {
        var first = SkiaRenderBackend.Glow(Colors.Red, 1);
        Assert.Same(first, SkiaRenderBackend.Glow(Colors.Red, 1));

        for (var i = 0; i < CompositorScene.BrushCacheLimit; i++)
            SkiaRenderBackend.Glow(Color.FromUInt32((uint)i), 1);

        Assert.Equal(0, first.Handle);
        Assert.InRange(SkiaRenderBackend.CachedGlowCount, 1, CompositorScene.BrushCacheLimit);
    }

    private static EmitterParams Square(int count, PrestoColor color, Blend blend) =>
        Still with { Burst = count, Size = new(16, 16), Colors = [color], Shape = ParticleShape.Rect with { Blend = blend } };

    private static ParticleShape Shape(string name) => name switch
    {
        "Rect" => ParticleShape.Rect,
        "RoundedRect" => ParticleShape.RoundedRect(4),
        "Circle" => ParticleShape.Circle,
        "Streak" => ParticleShape.Streak,
        "Glyph" => ParticleShape.Glyph('W'),
        "Bitmap" => ParticleShape.Bitmap(WhiteSquare()),
        "Glow" => ParticleShape.Glow(),
        _ => ParticleShape.FromGeometry(Geometry.Parse("M 0,0 L 10,0 L 5,10 Z"), new Size(10, 10)),
    };

    private static Rect Drawn(Visual visual)
    {
        double left = int.MaxValue, top = int.MaxValue, right = -1, bottom = -1;
        for (var y = 0; y < (int)visual.Bounds.Height; y++)
        {
            var row = Row(visual, y);
            for (var x = 0; x < (int)visual.Bounds.Width; x++)
            {
                if (row[x] == Colors.Black)
                    continue;
                (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x + 1), Math.Max(bottom, y + 1));
            }
        }
        return new Rect(left, top, right - left, bottom - top);
    }

    private static CompositorCanvas ShowParticles(ParticleScene scene, Color? background = null)
    {
        var canvas = new CompositorCanvas { Scene = scene, Width = 64, Height = 64 };
        new Window { Content = canvas, Background = new SolidColorBrush(background ?? Colors.Black), Width = 64, Height = 64 }.Show();
        Tick();
        return canvas;
    }

    private static RenderTargetBitmap WhiteSquare()
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(8, 8));
        using (var context = bitmap.CreateDrawingContext())
            context.FillRectangle(Brushes.White, new Rect(0, 0, 8, 8));
        return bitmap;
    }
}
