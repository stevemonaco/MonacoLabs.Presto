using System.Reflection;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Rendering;
using MonacoLabs.Presto.Rendering.Skia;
using MonacoLabs.Presto.Text;
using MonacoLabs.Presto.Values;
using SkiaSharp;
using Vector2 = System.Numerics.Vector2;

namespace MonacoLabs.Presto.Tests;

/// <summary>The render backend seam: which backend a context gets, what the effects ask of it, and what the Skia one draws.</summary>
public sealed partial class RenderBackendTests : CompositorTestBase
{
    [GeneratedRegex(@"SkiaSharp|Avalonia\.Skia|\bSK[A-Z]")]
    private static partial Regex SkiaReference();

    [Fact]
    public void OnlyTheSkiaBackendReferencesSkia()
    {
        var bridge = Path.Combine(SpecCatalog.Root, "MonacoLabs.Presto.Avalonia");
        var files = Directory.EnumerateFiles(bridge, "*.cs", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(bridge, path).Replace('\\', '/'))
            .Where(file => !file.StartsWith("bin/", StringComparison.Ordinal) && !file.StartsWith("obj/", StringComparison.Ordinal)
                && !file.StartsWith("Rendering/Skia/", StringComparison.Ordinal))
            .Where(file => SkiaReference().IsMatch(File.ReadAllText(Path.Combine(bridge, file))));

        SpecCatalog.AssertNone(files.Select(file => $"{file}: references Skia outside Rendering/Skia/"));
    }

    [AvaloniaFact]
    public void AContextWithASkiaLeaseSelectsTheSkiaBackend()
    {
        IRenderBackend? backend = null;
        Show(context => backend = RenderBackends.For(context));

        Assert.IsType<SkiaRenderBackend>(backend);
        Assert.All(Enum.GetValues<RenderFeature>(), feature => Assert.True(backend.Supports(feature)));
    }

    [AvaloniaFact]
    public void AContextWithoutASkiaLeaseSelectsTheNeutralBackendWhichSupportsNoFeature()
    {
        var backend = RenderBackends.For(DistortTests.NoLease.Create([]));

        Assert.IsType<NeutralRenderBackend>(backend);
        Assert.All(Enum.GetValues<RenderFeature>(), feature => Assert.False(backend.Supports(feature)));
    }

    [AvaloniaFact]
    public void AFilterLayerCompilesOnceAndReleasesItsFilterWhenDisposed()
    {
        List<string> calls = [];
        var backend = new RecordingBackend(calls);
        var context = DistortTests.NoLease.Create(calls);
        calls.Clear();
        using var bitmap = Square();
        using (var layer = new FilterLayer(new FilterChain([]), Bounds))
        {
            for (var i = 0; i < 2; i++) layer.Draw(backend, context, bitmap, Bounds, Bounds);
        }

        Assert.Equal(["Compile", "Push", "DrawBitmap", "Pop", "Push", "DrawBitmap", "Pop", "Dispose"], calls);
    }

    private sealed class RecordingBackend(List<string> calls) : IRenderBackend, IDisposable
    {
        public bool Supports(RenderFeature feature) => true;

        public IDisposable Compile(FilterChain chain, Rect bounds)
        {
            calls.Add("Compile");
            return this;
        }

        public void PushFilterLayer(Rect bounds, IDisposable filter) => calls.Add("Push");

        public void Pop() => calls.Add("Pop");

        public void Fill(ReadOnlySpan<RoundedFill> fills, Blend blend) => throw new NotSupportedException();

        public void PushBlend(Blend blend) => throw new NotSupportedException();

        public OutlineSegment[] ReadOutline(TextLayout layout, int start, int length) => throw new NotSupportedException();

        public OutlineSegment[]? ReadOutline(Geometry geometry) => throw new NotSupportedException();

        public void Dispose() => calls.Add("Dispose");
    }

    [Fact]
    public void AnImageEffectIsAMatrixRipplePixelateDissolveAndWipeChain()
    {
        var matrix = ColorMatrix.Invert(1);
        var effect = new ImageEffect(matrix, 4, 32, 8, 0.5, 24, 0.1, 7) { Wipe = 0.25, WipeAngle = 90, WipeFeather = 0.2 };

        Assert.Equal(
        [
            new FilterElement.Matrix(matrix),
            new FilterElement.Displace(4, 32, 7, 0),
            new FilterElement.Pixelate(8),
            new FilterElement.Dissolve(0.5, 24, 0.1, 7),
            new FilterElement.Wipe(0.25, 90, 0.2),
        ], effect.ToFilterChain().Elements);
    }

    [Fact]
    public void AnImageEffectLeavesOutTheStagesAtIdentity()
    {
        var identity = new ImageEffect(ColorMatrix.Identity, 0, 32, 1, 0, 24, 0.1, 0);

        Assert.Empty(identity.ToFilterChain().Elements);
        Assert.Equal([new FilterElement.Pixelate(8)], (identity with { Pixelate = 8 }).ToFilterChain().Elements);
    }

    [Fact]
    public void ADistortIsATurbulenceGooAndGlitchChain()
    {
        var elements = DistortDrawOperation.CreateChain((8, 32, 0.5, 16, 6)).Elements;

        Assert.Equal(5, elements.Count);
        Assert.Equal(new FilterElement.Displace(8, 32, 0, 16), elements[0]);
        Assert.Equal(new FilterElement.Blur(16), elements[1]);
        Assert.Equal([1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 19, -9],
            Assert.IsType<FilterElement.Matrix>(elements[2]).Value.AsSpan().ToArray());
        AssertGlitchBands(Assert.IsType<FilterElement.BandShift>(elements[3]).Bands, 6);
        Assert.Equal(new FilterElement.ChannelOffset(6), elements[4]);
    }

    private static void AssertGlitchBands(IReadOnlyList<(float Top, float Bottom, float Offset)> bands, float strength)
    {
        Assert.Equal(8, bands.Count);
        Assert.Equal((0f, 1f), (bands[0].Top, bands[^1].Bottom));
        for (var i = 1; i < bands.Count; i++) Assert.Equal(bands[i - 1].Bottom, bands[i].Top);
        Assert.All(bands, band => Assert.InRange(band.Offset, -strength, strength));
    }

    [Fact]
    public void ADistortLeavesOutTheStagesAtIdentity()
    {
        Assert.Empty(DistortDrawOperation.CreateChain((0, 32, 0.5, -4, 0)).Elements);
        Assert.Equal([new FilterElement.Displace(8, 32, 0, 16)], DistortDrawOperation.CreateChain((8, 32, 0.5, 0, 0)).Elements);
        Assert.Collection(DistortDrawOperation.CreateChain((0, 32, 0, 0, 6)).Elements,
            element => Assert.IsType<FilterElement.BandShift>(element),
            element => Assert.IsType<FilterElement.ChannelOffset>(element));
    }

    private static readonly Rect Bounds = new(0, 0, 40, 40);
    private static readonly Rect Plain = new(10, 10, 20, 20);

    [AvaloniaFact]
    public void AMatrixMapsTheColors() =>
        Assert.Equal(Plain, Extent(Draw(new FilterElement.Matrix(ColorMatrix.Tint(1, Colors.Red))), Colors.Red));

    [AvaloniaFact]
    public void ADisplacementFraysTheEdgesWithinTheAmount()
    {
        var stage = Draw(new FilterElement.Displace(8, 6, 0, 0));

        Assert.NotEqual(400, CountPixels(stage, Bounds, Colors.Black));
        Assert.Equal(0, CountPixels(stage, new Rect(0, 0, 40, 5), Colors.Black));
        Assert.Equal(Colors.White, Row(stage, 20)[20]);
    }

    [AvaloniaFact]
    public void APixelationSamplesOnePixelPerBlock() =>
        // Blocks start at 0, 15 and 30, and only the middle one's center is inside the square.
        Assert.Equal(new Rect(15, 15, 15, 15), Extent(Draw(new FilterElement.Pixelate(15)), Colors.White));

    [AvaloniaFact]
    public void ADissolveHidesPixelsByItsAmount()
    {
        Assert.InRange(CountPixels(Draw(new FilterElement.Dissolve(0.5, 6, 0.1, 0)), Plain, Colors.Black), 1, 399);
        Assert.Equal(0, CountPixels(Draw(new FilterElement.Dissolve(1, 6, 0.1, 0)), Plain, Colors.Black));
    }

    [AvaloniaFact]
    public void AWipeHidesWhatIsAheadOfItsEdge() =>
        Assert.Equal(new Rect(10, 10, 10, 20), Extent(Draw(new FilterElement.Wipe(0.5, 0, 0)), Colors.White));

    [AvaloniaFact]
    public void ABlurSpreadsTheEdges()
    {
        var row = Row(Draw(new FilterElement.Blur(6)), 20);

        Assert.InRange(row[8].R, 1, 127);
        Assert.InRange(row[11].R, 128, 254);
    }

    [AvaloniaFact]
    public void ABandShiftMovesEachBandByItsOwnOffset()
    {
        var stage = Draw(new FilterElement.BandShift([(0, 0.5f, 5), (0.5f, 1, 0)]));

        Assert.Equal((Colors.Black, Colors.White), (Row(stage, 15)[12], Row(stage, 15)[32]));
        Assert.Equal((Colors.White, Colors.Black), (Row(stage, 25)[12], Row(stage, 25)[32]));
    }

    [AvaloniaFact]
    public void AChannelOffsetSplitsRedLeftAndBlueRight()
    {
        var row = Row(Draw(new FilterElement.ChannelOffset(5)), 20);

        Assert.Equal([Colors.Red, Colors.Yellow, Colors.White, Colors.Cyan, Colors.Blue], [row[7], row[12], row[20], row[27], row[32]]);
    }

    private static readonly Color Backdrop = Color.FromRgb(200, 100, 50);
    private static readonly Color Drawn = Color.FromRgb(100, 100, 200);

    public static TheoryData<Blend, Color> Blends => new()
    {
        { Blend.Normal, Drawn },
        { Blend.Add, Color.FromRgb(255, 200, 250) },
        { Blend.Screen, Color.FromRgb(222, 161, 211) },
        { Blend.Multiply, Color.FromRgb(78, 39, 39) },
    };

    [AvaloniaTheory]
    [MemberData(nameof(Blends))]
    public void ABlendCombinesAnyDrawingWithTheBackdropUntilItsPop(Blend blend, Color expected)
    {
        var brush = new ImmutableSolidColorBrush(Drawn);
        var row = DrawBlended(RenderBackends.For, blend, (context, rect) => context.FillRectangle(brush, rect));

        AssertClose(expected, row[10]);
        AssertClose(Drawn, row[30]);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Blends))]
    public void TheNeutralBackendsBlendCombinesABitmapWithTheBackdropUntilItsPop(Blend blend, Color expected)
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(20, 40));
        using (var target = bitmap.CreateDrawingContext()) target.FillRectangle(new ImmutableSolidColorBrush(Drawn), new Rect(0, 0, 20, 40));
        var row = DrawBlended(context => new NeutralRenderBackend(context), blend, (context, rect) => context.DrawBitmap(bitmap, rect));

        AssertClose(expected, row[10]);
        AssertClose(Drawn, row[30]);
    }

    /// <summary>A row of pixels over <see cref="Backdrop"/>: the left half drawn with the blend, the right half after its pop.</summary>
    private static Color[] DrawBlended(Func<ImmediateDrawingContext, IRenderBackend> select, Blend blend, Action<ImmediateDrawingContext, Rect> draw) =>
        Row(Show(context =>
        {
            context.FillRectangle(new ImmutableSolidColorBrush(Backdrop), Bounds);
            var backend = select(context);
            backend.PushBlend(blend);
            draw(context, new Rect(0, 0, 20, 40));
            backend.Pop();
            draw(context, new Rect(20, 0, 20, 40));
        }), 20);

    private static void AssertClose(Color expected, Color actual)
    {
        Assert.Equal(expected.R, actual.R, 1.0);
        Assert.Equal(expected.G, actual.G, 1.0);
        Assert.Equal(expected.B, actual.B, 1.0);
    }

    /// <summary>Draws the white 20x20 <see cref="Plain"/> square through one element, over black.</summary>
    private static Control Draw(FilterElement element)
    {
        // Not disposed: the window stays open and may draw them again.
        var bitmap = Square();
        var layer = new FilterLayer(new FilterChain([element]), Bounds);
        return Show(context => layer.Draw(RenderBackends.For(context), context, bitmap, Bounds, Bounds));
    }

    private static RenderTargetBitmap Square()
    {
        var bitmap = new RenderTargetBitmap(new PixelSize(40, 40));
        using var context = bitmap.CreateDrawingContext();
        context.FillRectangle(Brushes.White, Plain);
        return bitmap;
    }

    private static Stage Show(Action<ImmediateDrawingContext> render)
    {
        var stage = new Stage(render);
        new Window { Content = stage, Background = Brushes.Black, Width = 60, Height = 60 }.Show();
        Tick();
        return stage;
    }

    private sealed class Stage(Action<ImmediateDrawingContext> render) : Control, ICustomDrawOperation
    {
        Rect ICustomDrawOperation.Bounds => RenderBackendTests.Bounds;

        public override void Render(DrawingContext context) => context.Custom(this);

        public void Render(ImmediateDrawingContext context) => render(context);

        public bool HitTest(Point p) => false;

        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);

        public void Dispose()
        {
        }
    }

    [AvaloniaFact]
    public void AGeometrysFiguresComeBackAsTheSameSegments()
    {
        var geometry = Geometry.Parse("M0,0 L10,0 Q20,5 10,10 C8,12 4,14 0,10 Z M30,0 L40,0 L40,10");

        var outline = RenderBackends.For(geometry).ReadOutline(geometry)!;

        Assert.Equal(
        [
            "Move 0,0", "Line 0,0 10,0", "Quad 10,0 20,5 10,10", "Cubic 10,10 8,12 4,14 0,10", "Close ",
            "Move 30,0", "Line 30,0 40,0", "Line 40,0 40,10",
        ], outline.Select(segment => $"{segment.Verb} {string.Join(' ', segment.Points.Select(p => $"{p.X},{p.Y}"))}"));
    }

    [AvaloniaTheory]
    [InlineData("M0,0 L10,0 Q20,5 10,10 C8,12 4,14 0,10 Z M30,0 L40,0 L40,10 L30,0 Z")]
    [InlineData("M10,0 A10,6 20 1 1 40,30 L0,20 Z")]
    [InlineData("M10,0 A200,150 0 0 1 400,300 M5,5 L9,9")]
    public void AGeometryBuiltFromAnOutlineIsTheOneItsPathDataParsesTo(string data)
    {
        var source = Geometry.Parse(data);
        using var path = SKPath.ParseSvgPathData(data);
        var expected = Read(Geometry.Parse("F1 " + path.ToSvgPathData()));

        var actual = Read(GlyphOutlines.Geometry(Read(source)));

        Assert.Equal(expected.Select(s => s.Verb), actual.Select(s => s.Verb));
        foreach (var (e, a) in expected.Zip(actual))
        {
            foreach (var (p, q) in e.Points.Zip(a.Points)) Assert.Equal(0, Vector2.Distance(p, q), 0.002);
        }

        static OutlineSegment[] Read(Geometry geometry) => RenderBackends.For(geometry).ReadOutline(geometry)!;
    }

    [AvaloniaFact]
    public void AGeometryBuiltFromAnOutlineFillsNonzero()
    {
        var nested = Geometry.Parse("F0 M0,0 L30,0 L30,30 L0,30 Z M10,10 L20,10 L20,20 L10,20 Z");

        Assert.False(nested.FillContains(new Point(15, 15)));
        Assert.True(GlyphOutlines.Geometry(RenderBackends.For(nested).ReadOutline(nested)!).FillContains(new Point(15, 15)));
    }

    [AvaloniaFact]
    public void AGeometrySkiaDidNotBuildSelectsTheNeutralBackendWhichReadsNoOutline()
    {
        Assert.IsType<SkiaRenderBackend>(RenderBackends.For(new StreamGeometry()));
        using var foreign = ForeignRenderer.Enter();

        var backend = RenderBackends.For(new StreamGeometry());

        Assert.IsType<NeutralRenderBackend>(backend);
        Assert.False(backend.Supports(RenderFeature.Outlines));
    }

    [AvaloniaFact]
    public void WithoutOutlinesShardsAndPointsThrow()
    {
        using var foreign = ForeignRenderer.Enter();
        var square = Geometry.Parse("M0,0 L30,0 L30,30 L0,30 Z");

        Assert.Throws<ArgumentException>("outline", () => GlyphShards.Of(square, 4, 0));
        Assert.Throws<ArgumentException>("outline", () => GlyphPoints.Sample(square, 5, GlyphSampling.Fill));
    }

    [AvaloniaFact]
    public void WithoutOutlinesATextOutlineIsEmptyAndItsPieceIsText()
    {
        var block = new TextBlock { Text = "O", FontSize = 40 };
        Show(block);
        using var foreign = ForeignRenderer.Enter();

        Assert.Equal(default, PrestoAvalonia.TextOutline("O", new Typeface(FontFamily.Default), 40).Bounds);
        Assert.Equal(default, PrestoAvalonia.GlyphOutline(block, 0).Bounds);
        var split = PrestoAvalonia.SplitText(block, new SplitTextParams { Words = null, Chars = new(), Outlines = true });
        Assert.IsType<TextPiece>(Assert.Single(split.Chars));
    }

    [AvaloniaFact]
    public void WithoutOutlinesAMorphOfSeveralFiguresRunsAsOne()
    {
        const string two = "M0,0 L30,0 L30,30 L0,30 Z M40,0 L50,0 L50,10 L40,10 Z";
        var figures = PrestoAvalonia.MorphPointCount(Geometry.Parse(two), Geometry.Parse(two));
        using var foreign = ForeignRenderer.Enter();
        var from = Geometry.Parse(two);
        var path = new Avalonia.Controls.Shapes.Path { Data = from };

        Assert.Equal(GeometryCodec.PointCount(from.ContourLength, GeometryCodec.DefaultPrecision), PrestoAvalonia.MorphPointCount(from, Geometry.Parse(two)));
        Assert.NotEqual(figures, PrestoAvalonia.MorphPointCount(from, Geometry.Parse(two)));
        var morph = Presto.Animate(path, new() { ["Data"] = PrestoAvalonia.MorphTo(Geometry.Parse(two)), Duration = 100, Autoplay = false });
        morph.Seek(50);
        Assert.NotSame(from, path.Data);
        Assert.Equal(new Size(30, 30), path.Data!.Bounds.Size);
    }

    /// <summary>Avalonia's Skia platform behind proxies, so its geometries work but are not known as Skia's.</summary>
    public class ForeignRenderer : DispatchProxy
    {
        private object _inner = null!;

        /// <summary>Makes every geometry foreign until the scope returned is disposed.</summary>
        public static IDisposable Enter()
        {
            // Avalonia's reference assembly leaves the locator's members out.
            var type = typeof(AvaloniaLocator);
            var scope = (IDisposable)type.GetMethod("EnterScope")!.Invoke(null, null)!;
            var locator = CompositorClock.Property(type, "CurrentMutable").GetValue(null);
            var renderer = Wrap((IPlatformRenderInterface)type.GetMethod("GetService")!.Invoke(locator, [typeof(IPlatformRenderInterface)])!);
            ((Dictionary<Type, Func<object?>>)CompositorClock.Field(type, "_registry").GetValue(locator)!)[typeof(IPlatformRenderInterface)] = () => renderer;
            return scope;
        }

        private static T Wrap<T>(T inner) where T : class
        {
            var proxy = Create<T, ForeignRenderer>();
            ((ForeignRenderer)(object)proxy)._inner = inner;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? method, object?[]? args) =>
            method!.Invoke(_inner, args) switch
            {
                IStreamGeometryBuilder builder => Wrap(builder),
                IGeometryImpl geometry => Wrap(geometry),
                var result => result,
            };
    }
}
