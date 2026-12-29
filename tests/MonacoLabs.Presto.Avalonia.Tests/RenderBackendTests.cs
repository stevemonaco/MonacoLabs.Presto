using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Rendering;
using MonacoLabs.Presto.Rendering.Skia;
using MonacoLabs.Presto.Shaders;
using MonacoLabs.Presto.Text;
using MonacoLabs.Presto.Values;
using SkiaSharp;
using Vector2 = System.Numerics.Vector2;

namespace MonacoLabs.Presto.Tests;

/// <summary>The render backend seam: which backend a context gets, what the effects ask of it, and what the Skia one draws.</summary>
public sealed partial class RenderBackendTests : CompositorTestBase
{
    // The bridge names the assembly of its own Skia project, to find it.
    [GeneratedRegex(@"SkiaSharp|(?<!MonacoLabs\.Presto\.)Avalonia\.Skia|\bSK[A-Z]")]
    private static partial Regex SkiaReference();

    [Fact]
    public void OnlyTheSkiaBackendReferencesSkia()
    {
        string[] projects = ["MonacoLabs.Presto.Avalonia", "MonacoLabs.Presto.Avalonia.Controls"];
        var files = projects
            .SelectMany(project => Directory.EnumerateFiles(Path.Combine(SpecCatalog.Root, project), "*.cs", SearchOption.AllDirectories))
            .Select(path => Path.GetRelativePath(SpecCatalog.Root, path).Replace('\\', '/'))
            .Where(file => !file.Contains("/bin/", StringComparison.Ordinal) && !file.Contains("/obj/", StringComparison.Ordinal))
            .Where(file => SkiaReference().IsMatch(File.ReadAllText(Path.Combine(SpecCatalog.Root, file))));

        Assembly[] assemblies = [typeof(PrestoAvalonia).Assembly, typeof(ShaderCanvas).Assembly];
        var references = assemblies.SelectMany(assembly => assembly.GetReferencedAssemblies(), (assembly, reference) => (assembly, reference))
            .Where(pair => pair.reference.Name is "SkiaSharp" or "Avalonia.Skia");

        SpecCatalog.AssertNone([
            .. files.Select(file => $"{file}: names a Skia type"),
            .. references.Select(pair => $"{pair.assembly.GetName().Name}: references {pair.reference.Name}"),
        ]);
    }

    [AvaloniaFact]
    public void AContextWithASkiaLeaseSelectsTheSkiaBackend()
    {
        IRenderBackend? backend = null;
        RenderFeature[] unsupported = [];
        Show(context =>
        {
            backend = RenderBackends.For(context);
            unsupported = [.. Enum.GetValues<RenderFeature>().Where(feature => !backend.Supports(feature))];
        });

        Assert.IsType<SkiaRenderBackend>(backend);
        // Headless Skia draws into a CPU raster.
        Assert.Equal([RenderFeature.Gpu], unsupported);
    }

    [AvaloniaFact]
    public void AContextWithoutASkiaLeaseSelectsTheNeutralBackendWhichSupportsNoFeature()
    {
        var backend = RenderBackends.For(DistortTests.NoLease.Create([]));

        Assert.IsType<NeutralRenderBackend>(backend);
        Assert.All(Enum.GetValues<RenderFeature>(), feature => Assert.False(backend.Supports(feature)));
        Assert.Throws<NotSupportedException>(() => FillBackdrop(backend, new ShaderEffect(ShaderProgram.Shader(Sampled)), new RoundedRect(Bounds)));
    }

    [Fact]
    public void TheReferencedAvaloniaDrawsWithSkiaSharpAsAnyThreadCanTell()
    {
        var answer = false;
        var thread = new Thread(() => answer = AvaloniaSkia.DrawsWithSkiaSharp);
        thread.Start();
        thread.Join();

        Assert.True(answer);
    }

    [AvaloniaFact]
    public void AContextWithASkiaLeaseSelectsTheNeutralBackendWhereAvaloniaDrawsWithOtherBindings()
    {
        using var other = OtherSkiaBindings.Enter();
        IRenderBackend? backend = null;
        Show(context => backend = RenderBackends.For(context));

        Assert.IsType<NeutralRenderBackend>(backend);
    }

    [AvaloniaFact]
    public void ASkiaLeaseThatIsNotAvaloniaSkiasSelectsTheNeutralBackend() =>
        Assert.IsType<NeutralRenderBackend>(RenderBackends.For(BorrowedLease.CreateContext()));

    /// <summary>A drawing context that is not Avalonia.Skia's but offers a SkiaSharp lease, as that of Avalonia's Impeller draft does.</summary>
    public class BorrowedLease : DispatchProxy
    {
        public static ImmediateDrawingContext CreateContext() => DistortTests.NewContext(Create<IDrawingContextImpl, BorrowedLease>(), ownsImpl: false);

        protected override object? Invoke(MethodInfo? method, object?[]? args) => method!.Name switch
        {
            "GetFeature" when args is [Type type] && type == typeof(ISkiaSharpApiLeaseFeature) => Create<ISkiaSharpApiLeaseFeature, BorrowedLease>(),
            "get_Transform" => Matrix.Identity,
            _ => null,
        };
    }

    [AvaloniaFact]
    public void ARegisteredProviderDrawsItsOwnContextsAndLeavesTheOthersToSkia()
    {
        var own = DistortTests.NoLease.Create([]);
        var provider = new PartialProvider { DrawsInto = context => context == own };
        using var registration = RenderBackends.Register(provider);
        IRenderBackend? shown = null;
        Show(context => shown = RenderBackends.For(context));

        Assert.Same(provider.Backend, RenderBackends.For(own));
        Assert.IsType<SkiaRenderBackend>(shown);
        Assert.IsType<NeutralRenderBackend>(RenderBackends.For(DistortTests.NoLease.Create([])));
    }

    [AvaloniaFact]
    public void AProviderThatOnlyDrawsLeavesOutlinesToSkia()
    {
        var provider = new PartialProvider { DrawsInto = _ => true };
        using var registration = RenderBackends.Register(provider);
        using var foreign = ForeignRenderer.Enter(borrowsGeometries: true);

        Assert.Same(provider.Backend, RenderBackends.For(DistortTests.NoLease.Create([])));
        Assert.IsType<SkiaRenderBackend>(RenderBackends.For(new StreamGeometry()));
    }

    [AvaloniaFact]
    public void TheLastRegisteredProviderIsAskedFirst()
    {
        var shared = DistortTests.NoLease.Create([]);
        var first = new PartialProvider { DrawsInto = _ => true };
        var last = new PartialProvider { DrawsInto = context => context == shared };
        using var firstRegistration = RenderBackends.Register(first);
        using var lastRegistration = RenderBackends.Register(last);

        Assert.Same(last.Backend, RenderBackends.For(shared));
        Assert.Same(first.Backend, RenderBackends.For(DistortTests.NoLease.Create([])));
    }

    [AvaloniaFact]
    public void ADisposedRegistrationIsNoLongerAsked()
    {
        var context = DistortTests.NoLease.Create([]);
        var first = new PartialProvider { DrawsInto = _ => true };
        var last = new PartialProvider { DrawsInto = _ => true };
        using var firstRegistration = RenderBackends.Register(first);
        using var lastRegistration = RenderBackends.Register(last);

        lastRegistration.Dispose();
        Assert.Same(first.Backend, RenderBackends.For(context));

        firstRegistration.Dispose();
        Assert.IsType<NeutralRenderBackend>(RenderBackends.For(context));
    }

    [AvaloniaFact]
    public void WithoutTheSkiaAssemblyTheNeutralBackendDrawsAndProgramsBuild()
    {
        var program = ShaderProgram.Shader(LeftOfEdge);
        IRenderBackend? shown = null;
        RenderBackends.SimulateMissingSkia = true;
        try
        {
            Show(context => shown = RenderBackends.For(context));

            Assert.IsType<NeutralRenderBackend>(shown);
            Assert.IsType<NeutralRenderBackend>(RenderBackends.For(new StreamGeometry()));
            Assert.False(ShaderSupport.CanDraw(program));
            Assert.Equal("edge", Assert.Single(ShaderProgram.Shader("uniform float edge; half4 main(float2 p) { return nothing; }").Uniforms).Name);
        }
        finally
        {
            RenderBackends.SimulateMissingSkia = false;
        }
    }

    /// <summary>The provider of a renderer that reads no outlines, draws into the contexts it is told to, and rejects a program without a <c>main</c>.</summary>
    internal sealed class PartialProvider : IRenderBackendProvider
    {
        public IRenderBackend Backend { get; } = new RecordingBackend([]);

        public Func<ImmediateDrawingContext, bool> DrawsInto { get; init; } = _ => false;

        public bool DrawsShaders { get; init; }

        /// <summary>Every program the provider was given to compile, in order.</summary>
        public List<ShaderProgram> Given { get; } = [];

        public IRenderBackend? TryCreate(ImmediateDrawingContext context) => DrawsInto(context) ? Backend : null;

        public IRenderBackend? TryCreate(Geometry geometry) => null;

        public bool PlatformDrawsShaders() => DrawsShaders;

        public bool HasCompiled(ShaderProgram program) => Given.Contains(program) && program.Sksl!.Contains("main");

        public void Compile(ShaderProgram program, string sksl)
        {
            Given.Add(program);
            if (!sksl.Contains("main"))
                throw new FormatException();
        }
    }

    [AvaloniaFact]
    public void ABackendDrawsOnlyAProgramItCompiled()
    {
        var compiled = ShaderProgram.Shader(LeftOfEdge);
        var uncompiled = ShaderProgramTests.WithoutTheNativeLibrary(() => ShaderProgram.Shader(LeftOfEdge));
        (bool, bool)? skia = null;
        Show(context =>
        {
            var backend = RenderBackends.For(context);
            skia = (backend.Draws(compiled), backend.Draws(uncompiled));
        });
        var neutral = RenderBackends.For(DistortTests.NoLease.Create([]));

        Assert.Equal((true, false), skia);
        Assert.False(neutral.Draws(compiled));
        Assert.False(neutral.Draws(uncompiled));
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
            for (var i = 0; i < 2; i++)
                layer.Draw(backend, context, bitmap, Bounds, Bounds);
        }

        Assert.Equal(["Compile", "Push", "DrawBitmap", "Pop", "Push", "DrawBitmap", "Pop", "Dispose"], calls);
    }

    private sealed class RecordingBackend(List<string> calls) : IRenderBackend, IDisposable
    {
        public bool Supports(RenderFeature feature) => true;

        public bool Draws(ShaderProgram program) => throw new NotSupportedException();

        public IDisposable Compile(FilterChain chain, Rect bounds)
        {
            calls.Add("Compile");
            return this;
        }

        public void PushFilterLayer(Rect bounds, IDisposable filter) => calls.Add("Push");

        public IDisposable Compile(FilterElement.Program program, IReadOnlyList<SourceChild> children, Rect bounds) => throw new NotSupportedException();

        public void FillSource(Rect bounds, IDisposable source) => throw new NotSupportedException();

        public void Pop() => calls.Add("Pop");

        public void Fill(ReadOnlySpan<RoundedFill> fills, Blend blend) => throw new NotSupportedException();

        public void Stroke(ReadOnlySpan<ScenePoint> points, ReadOnlySpan<SceneLine> lines, Blend blend) => throw new NotSupportedException();

        public void FillProgram(ShaderProgram program, ImmutableArray<float> uniforms, RoundedRect shape, Blend blend) => throw new NotSupportedException();

        public void FillProgram(ShaderProgram program, ImmutableArray<float> uniforms, IGeometryImpl shape, Blend blend) => throw new NotSupportedException();

        public void FillBackdrop(ShaderProgram program, ImmutableArray<float> uniforms, RoundedRect shape, double blur, ShaderTileMode tileMode) => throw new NotSupportedException();

        public void WarmUp(IReadOnlyList<FilterChain> chains) => throw new NotSupportedException();

        public void PushBlend(Blend blend) => throw new NotSupportedException();

        public OutlineSegment[] ReadOutline(TextLayout layout, int start, int length) => throw new NotSupportedException();

        public OutlineSegment[]? ReadOutline(Geometry geometry) => throw new NotSupportedException();

        public void Dispose() => calls.Add("Dispose");
    }

    [Fact]
    public void AnImageEffectIsAMatrixRipplePixelateDissolveAndWipeChain()
    {
        var matrix = ColorMatrix.Invert(1);
        var shader = FilterElement.Program.Of(new ShaderEffect(ShaderProgram.Shader(ShaderProgramTests.Gradient)));
        var effect = new ImageEffect(matrix, 4, 32, 8, 0.5, 24, 0.1, 7) { Wipe = 0.25, WipeAngle = 90, WipeFeather = 0.2, Shader = shader };

        Assert.Equal(
        [
            new FilterElement.Matrix(matrix),
            new FilterElement.Displace(4, 32, 7, 0),
            new FilterElement.Pixelate(8),
            new FilterElement.Dissolve(0.5, 24, 0.1, 7),
            new FilterElement.Wipe(0.25, 90, 0.2),
            shader,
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
        var shader = FilterElement.Program.Of(new ShaderEffect(ShaderProgram.ColorFilter(ShaderProgramTests.Invert)));
        var elements = DistortDrawOperation.CreateChain((8, 32, 0.5, 16, 6), shader).Elements;

        Assert.Equal(6, elements.Count);
        Assert.Equal(new FilterElement.Displace(8, 32, 0, 16), elements[0]);
        Assert.Equal(new FilterElement.Blur(16), elements[1]);
        Assert.Equal([1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 19, -9],
            Assert.IsType<FilterElement.Matrix>(elements[2]).Value.AsSpan().ToArray());
        AssertGlitchBands(Assert.IsType<FilterElement.BandShift>(elements[3]).Bands, 6);
        Assert.Equal(new FilterElement.ChannelOffset(6), elements[4]);
        Assert.Equal(shader, elements[5]);
    }

    private static void AssertGlitchBands(IReadOnlyList<(float Top, float Bottom, float Offset)> bands, float strength)
    {
        Assert.Equal(8, bands.Count);
        Assert.Equal((0f, 1f), (bands[0].Top, bands[^1].Bottom));
        for (var i = 1; i < bands.Count; i++)
            Assert.Equal(bands[i - 1].Bottom, bands[i].Top);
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

    [AvaloniaFact]
    public void AColorFilterProgramThatInvertsDrawsAsTheInvertMatrixDoes()
    {
        var invert = ShaderProgram.ColorFilter(ShaderProgramTests.Invert);
        var red = new FilterElement.Matrix(ColorMatrix.Tint(1, Colors.Red));

        var drawn = Draw(red, new FilterElement.Program(invert, []));

        Assert.Equal(Plain, Extent(drawn, Colors.Cyan));
        Assert.Equal(Capture(Draw(red, new FilterElement.Matrix(ColorMatrix.Invert(1)))), Capture(drawn));
    }

    [AvaloniaFact]
    public void AMaskProgramKeepsThePixelsWhereItsAlphaIsOneMeasuredFromTheLayersTopLeft()
    {
        var edge = new ShaderEffect(ShaderProgram.Shader("uniform float edge; half4 main(float2 p) { return half4(step(edge, p.x)); }")) { ["edge"] = 10 };
        var bitmap = Square();
        var layer = new FilterLayer(new FilterChain([FilterElement.Program.Of(edge)]), Plain);

        var drawn = Show(context => layer.Draw(RenderBackends.For(context), context, bitmap, Bounds, Bounds));

        Assert.Equal(new Rect(20, 10, 10, 20), Extent(drawn, Colors.White));
    }

    [AvaloniaFact]
    public void AChainDrawsItsOtherElementsWithoutAnUncompiledProgram()
    {
        var uncompiled = ShaderProgramTests.WithoutTheNativeLibrary(() => ShaderProgram.ColorFilter(ShaderProgramTests.Invert));

        var drawn = Draw(new FilterElement.Program(uncompiled, []), new FilterElement.Matrix(ColorMatrix.Tint(1, Colors.Red)));

        Assert.Equal(Plain, Extent(drawn, Colors.Red));
    }

    [AvaloniaFact]
    public void AChainDrawsItsOtherElementsWithoutABlenderProgram()
    {
        var drawn = Draw(new FilterElement.Program(ShaderProgram.Blender(ShaderProgramTests.Mix), []), new FilterElement.Matrix(ColorMatrix.Tint(1, Colors.Red)));

        Assert.Equal(Plain, Extent(drawn, Colors.Red));
    }

    private const string Sampled = "uniform shader content; half4 main(float2 p) { return content.eval(p); }";

    [AvaloniaFact]
    public void ASourceProgramThatMirrorsContentDrawsAsTheFlippedBitmap()
    {
        var mirror = new ShaderEffect(ShaderProgram.Shader("uniform shader content; uniform float2 size; half4 main(float2 p) { return content.eval(float2(size.x - p.x, p.y)); }"));
        var flipped = Painted(96, (new Rect(25, 10, 10, 20), Brushes.White));

        var drawn = DrawSource(mirror, new SourceImage(Painted(96, (new Rect(5, 10, 10, 20), Brushes.White))));

        Assert.Equal(new Rect(25, 10, 10, 20), Extent(drawn, Colors.White));
        Assert.Equal(Capture(Show(context => context.DrawBitmap(flipped, Bounds))), Capture(drawn));
    }

    [AvaloniaTheory]
    [InlineData(ShaderTileMode.Clamp, "#FF0000")]
    [InlineData(ShaderTileMode.Decal, "#000000")]
    public void SamplingPastTheLeftEdgeFollowsTheTileMode(ShaderTileMode mode, string past)
    {
        var shifted = new ShaderEffect(ShaderProgram.Shader("uniform shader content; half4 main(float2 p) { return content.eval(p - float2(20, 0)); }")) { TileMode = mode };

        var row = Row(DrawSource(shifted, new SourceImage(Painted(96, (Bounds, Brushes.White), (new Rect(0, 0, 10, 40), Brushes.Red)))), 20);

        Assert.Equal((Color.Parse(past), Colors.Red, Colors.White), (row[5], row[25], row[35]));
    }

    [AvaloniaFact]
    public void AMatrixBeforeASourceProgramReachesContent()
    {
        var drawn = DrawSource(new ShaderEffect(ShaderProgram.Shader(Sampled)), new SourceImage(Square()), new FilterElement.Matrix(ColorMatrix.Tint(1, Colors.Red)));

        Assert.Equal(Plain, Extent(drawn, Colors.Red));
    }

    [AvaloniaFact]
    public void AContentOfTwiceTheDpiSamplesAtTheSameDips()
    {
        var sampled = new ShaderEffect(ShaderProgram.Shader(Sampled));

        var drawn = DrawSource(sampled, new SourceImage(Painted(192, (Plain, Brushes.White))));

        Assert.Equal(Plain, Extent(drawn, Colors.White));
        Assert.Equal(Capture(DrawSource(sampled, new SourceImage(Square()))), Capture(drawn));
    }

    [AvaloniaTheory]
    [InlineData(ShaderTileMode.Clamp)]
    [InlineData(ShaderTileMode.Decal)]
    public void AWholeUnfilteredChildDrawsAsItDidThroughItsOwnSurface(ShaderTileMode mode)
    {
        var layer = FilterElement.Program.Of(new ShaderEffect(ShaderProgram.Shader(Sampled)) { TileMode = mode });
        var picture = Painted(96, (Bounds, Brushes.Red), (Plain, Brushes.Blue), (new Rect(0, 30, 25, 5), Brushes.Lime));

        foreach (var destination in (Rect[])[Bounds, new(3.5, 4, 27.3, 19)])
        {
            var whole = DrawAt(destination);
            Assert.Equal(Capture(DrawAt(destination, new FilterElement.Matrix(ColorMatrix.Identity))), Capture(whole));
            Assert.Equal(Colors.Blue, Row(whole, (int)destination.Center.Y)[(int)destination.Center.X]);
        }

        Stage DrawAt(Rect destination, params FilterElement[] chain)
        {
            var content = new SourceChild("content", new SourceImage(picture), new Rect(picture.Size), destination, new FilterChain(chain));
            var source = new FilterLayer(new FilterChain([layer]), Bounds);
            return Show(context => source.Draw(RenderBackends.For(context), context, [content]));
        }
    }

    [AvaloniaFact]
    public void TwoLayersOverOneSourceImageMakeOneCopyReleasedWithItsLastHolder()
    {
        var sampled = new ShaderEffect(ShaderProgram.Shader(Sampled));
        var first = new SourceImage(Square());
        var second = first.Retain();
        DrawSource(sampled, first);
        DrawSource(sampled, second);
        var copy = first.Copy;

        first.Dispose();
        Assert.Same(copy, second.Copy);
        second.Dispose();

        Assert.Equal(1, first.Copies);
        Assert.Null(first.Copy);
        Assert.Equal(IntPtr.Zero, Assert.IsType<SKImage>(copy).Handle);
    }

    [AvaloniaFact]
    public void WithoutFilterLayersASourceLayerDrawsEachChildsBitmapPlainly()
    {
        List<string> calls = [];
        var context = DistortTests.NoLease.Create(calls);
        var backend = RenderBackends.For(context);
        calls.Clear();
        var image = new SourceImage(Square());
        var outgoing = new SourceChild("from", image, Bounds, Bounds, new FilterChain([]));
        using var layer = new FilterLayer(new FilterChain([FilterElement.Program.Of(new ShaderEffect(ShaderProgram.Shader(Sampled)))]), Bounds);

        layer.Draw(backend, context, [outgoing, outgoing with { Name = "to" }]);

        Assert.Equal(["DrawBitmap", "DrawBitmap"], calls);
        Assert.Equal(0, image.Copies);
    }

    /// <summary>Fills <see cref="Bounds"/> through <paramref name="effect"/>, its <c>content</c> the whole of <paramref name="image"/> through <paramref name="before"/>.</summary>
    private static Stage DrawSource(ShaderEffect effect, SourceImage image, params FilterElement[] before)
    {
        var content = new SourceChild("content", image, new Rect(image.Bitmap.PixelSize.ToSize(1)), Bounds, new FilterChain(before));
        var layer = new FilterLayer(new FilterChain([FilterElement.Program.Of(effect)]), Bounds);
        return Show(context => layer.Draw(RenderBackends.For(context), context, [content]));
    }

    /// <summary>A transparent 40x40 DIP bitmap at <paramref name="dpi"/> with <paramref name="fills"/> painted in order.</summary>
    private static RenderTargetBitmap Painted(double dpi, params (Rect Rect, IBrush Brush)[] fills)
    {
        var side = (int)(40 * dpi / 96);
        var bitmap = new RenderTargetBitmap(new PixelSize(side, side), new Vector(dpi, dpi));
        using var context = bitmap.CreateDrawingContext();
        foreach (var (rect, brush) in fills)
            context.FillRectangle(brush, rect);
        return bitmap;
    }

    private const string LeftOfEdge = "uniform float edge; half4 main(float2 p) { return half4(1 - step(edge, p.x)); }";

    private static ShaderEffect EdgeAt(double edge) => new(ShaderProgram.Shader(LeftOfEdge)) { ["edge"] = edge };

    private static void FillProgram(ImmediateDrawingContext context, ShaderEffect effect, RoundedRect shape, Blend blend = Blend.Normal) =>
        RenderBackends.For(context).FillProgram(effect.Program, effect.Snapshot, shape, blend);

    [AvaloniaFact]
    public void AProgramFillDrawsWhereItsProgramSaysMeasuredFromTheRectsTopLeft()
    {
        var edge = EdgeAt(10);

        var drawn = Show(context => FillProgram(context, edge, new RoundedRect(Plain)));

        Assert.Equal(new Rect(10, 10, 10, 20), Extent(drawn, Colors.White));
    }

    [AvaloniaFact]
    public void AProgramFillTakesTheContextsOpacity()
    {
        var drawn = Show(context =>
        {
            using (context.PushOpacity(0.5, Bounds))
                FillProgram(context, EdgeAt(40), new RoundedRect(Plain));
        });

        AssertClose(Color.FromRgb(128, 128, 128), Row(drawn, 20)[20]);
    }

    [AvaloniaFact]
    public void AStrokeTakesTheContextsOpacity()
    {
        var drawn = Show(context =>
        {
            using (context.PushOpacity(0.5, Bounds))
                RenderBackends.For(context).Stroke([new(new(0, 20), 10), new(new(40, 20), 10)], [new(0, 2, Colors.White)], Blend.Normal);
        });

        AssertClose(Color.FromRgb(128, 128, 128), Row(drawn, 20)[20]);
    }

    [AvaloniaTheory]
    [MemberData(nameof(Blends))]
    public void AProgramFillCombinesWithTheBackdropByItsBlend(Blend blend, Color expected)
    {
        var drawn = new ShaderEffect(ShaderProgram.Shader("half4 main(float2 p) { return half4(100.0 / 255, 100.0 / 255, 200.0 / 255, 1); }"));

        var row = Row(Show(context =>
        {
            context.FillRectangle(new ImmutableSolidColorBrush(Backdrop), Bounds);
            FillProgram(context, drawn, new RoundedRect(new Rect(0, 0, 20, 40)), blend);
        }), 20);

        AssertClose(expected, row[10]);
        AssertClose(Backdrop, row[30]);
    }

    [AvaloniaFact]
    public void AShapeFillPaintsOnlyInsideTheShapeMeasuredFromItsBoundsTopLeft()
    {
        var edge = EdgeAt(10);
        var circle = PlatformImpl(new EllipseGeometry(Plain))!;

        var ellipse = Show(context => RenderBackends.For(context).FillProgram(edge.Program, edge.Snapshot, circle, Blend.Normal));
        var rounded = Show(context => FillProgram(context, EdgeAt(40), new RoundedRect(Plain, 8)));

        Assert.Equal((Colors.White, Colors.Black, Colors.Black), (Row(ellipse, 20)[15], Row(ellipse, 20)[25], Row(ellipse, 11)[11]));
        Assert.Equal((Colors.White, Colors.Black), (Row(rounded, 20)[20], Row(rounded, 10)[10]));
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_PlatformImpl")]
    private static extern IGeometryImpl? PlatformImpl(Geometry geometry);

    [AvaloniaFact]
    public void AnUncompiledProgramFillsNothing()
    {
        var uncompiled = new ShaderEffect(ShaderProgramTests.WithoutTheNativeLibrary(() => ShaderProgram.Shader(LeftOfEdge)));

        var drawn = Show(context => FillProgram(context, uncompiled, new RoundedRect(Bounds)));

        Assert.Equal(0, CountPixels(drawn, Bounds, Colors.Black));
    }

    [AvaloniaFact]
    public void AProgramThatDeclaresAChildFillsNothing()
    {
        var drawn = Show(context => FillProgram(context, new ShaderEffect(ShaderProgram.Shader(Sampled)), new RoundedRect(Bounds)));

        Assert.Equal(0, CountPixels(drawn, Bounds, Colors.Black));
    }

    [AvaloniaFact]
    public void AnUnchangedSnapshotReusesTheBuiltShaderAndANewOneRebuildsIt()
    {
        var edge = EdgeAt(10);

        var first = SkiaRenderBackend.ProgramShader(edge.Program, edge.Snapshot);
        var again = SkiaRenderBackend.ProgramShader(edge.Program, edge.Snapshot);
        edge["edge"] = 20;
        var rebuilt = SkiaRenderBackend.ProgramShader(edge.Program, edge.Snapshot);

        Assert.Same(first, again);
        Assert.NotSame(first, rebuilt);
        Assert.Equal(IntPtr.Zero, first!.Handle);
    }

    private const string Inverted = "uniform shader content; half4 main(float2 p) { return half4(1 - content.eval(p).rgb, 1); }";

    private static ShaderEffect ShiftedBy(double dx) =>
        new(ShaderProgram.Shader("uniform shader content; uniform float dx; half4 main(float2 p) { return content.eval(p - float2(dx, 0)); }")) { ["dx"] = dx };

    private static void FillBackdrop(IRenderBackend backend, ShaderEffect effect, RoundedRect shape, double blur = 0) =>
        backend.FillBackdrop(effect.Program, effect.Snapshot, shape, blur, effect.TileMode);

    /// <summary>Draws <paramref name="rects"/>, then fills <paramref name="shape"/> through <paramref name="effect"/> from them.</summary>
    private static Stage ShowBackdrop(ShaderEffect effect, RoundedRect shape, double blur, params (Rect Rect, IImmutableSolidColorBrush Brush)[] rects) => Show(context =>
    {
        foreach (var (rect, brush) in rects)
            context.FillRectangle(brush, rect);
        FillBackdrop(RenderBackends.For(context), effect, shape, blur);
    });

    /// <summary>Moves what <paramref name="stage"/> draws by <paramref name="margin"/> DIPs and renders it at <paramref name="scaling"/>.</summary>
    private static void Place(Stage stage, double scaling, double margin)
    {
        stage.Margin = new Thickness(margin);
        WindowOf(stage).SetRenderScaling(scaling);
        Tick();
    }

    [AvaloniaFact]
    public void AnIdentityProgramReproducesTheBackdrop()
    {
        var plain = Show(context => context.FillRectangle(Brushes.White, new Rect(5, 5, 17, 20)));

        var drawn = ShowBackdrop(new ShaderEffect(ShaderProgram.Shader(Sampled)), new RoundedRect(Plain), 0, (new Rect(5, 5, 17, 20), Brushes.White));

        Assert.Equal(Capture(plain), Capture(drawn));
    }

    [AvaloniaTheory]
    [InlineData(1, 0)]
    [InlineData(1, 6)]
    [InlineData(1.5, 0)]
    [InlineData(2, 6)]
    public void ABackdropProgramSamplesInDipsFromTheShapesTopLeft(double scaling, double margin)
    {
        var drawn = ShowBackdrop(ShiftedBy(10), new RoundedRect(Plain), 0, (new Rect(12, 10, 4, 20), Brushes.White));

        Place(drawn, scaling, margin);

        Assert.Equal(new Rect((margin + 22) * scaling, (margin + 10) * scaling, 4 * scaling, 20 * scaling), Extent(drawn, Colors.White));
    }

    [AvaloniaFact]
    public void ABackdropPartlyOffTheSurfaceKeepsItsPlace()
    {
        var drawn = ShowBackdrop(ShiftedBy(10), new RoundedRect(new Rect(-10, -10, 40, 40)), 0, (new Rect(2, 10, 4, 20), Brushes.White));

        Assert.Equal(new Rect(12, 10, 4, 20), Extent(drawn, Colors.White));
    }

    [AvaloniaTheory]
    [InlineData(ShaderTileMode.Clamp, "#FF0000")]
    [InlineData(ShaderTileMode.Decal, "#FFFFFF")]
    public void SamplingABackdropPastItsBoundsFollowsTheTileMode(ShaderTileMode mode, string past)
    {
        var shifted = ShiftedBy(20);
        shifted.TileMode = mode;

        var row = Row(ShowBackdrop(shifted, new RoundedRect(Bounds), 0, (Bounds, Brushes.White), (new Rect(0, 0, 10, 40), Brushes.Red)), 20);

        Assert.Equal((Color.Parse(past), Colors.Red, Colors.White), (row[15], row[25], row[35]));
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(2)]
    public void ABackdropIsBlurredBeforeItsProgramByTheSameDipsAtAnyScaling(double scaling)
    {
        var threshold = new ShaderEffect(ShaderProgram.Shader("uniform shader content; half4 main(float2 p) { return half4(half3(step(0.25, content.eval(p).r)), 1); }"));

        var drawn = ShowBackdrop(threshold, new RoundedRect(Bounds), 12, (new Rect(20, 0, 20, 40), Brushes.White));
        Place(drawn, scaling, 0);

        // A quarter of a blurred edge's brightness is two thirds of a sigma (3.96) before it.
        Assert.InRange(Extent(drawn, Colors.White)!.Value.Left / scaling, 16.5, 18);
        Assert.Null(Extent(drawn, color => color != Colors.White && color != Colors.Black));
    }

    [AvaloniaFact]
    public void ABackdropFillTakesTheContextsOpacityAndStaysInsideItsShape()
    {
        var drawn = Show(context =>
        {
            using (context.PushOpacity(0.5, Bounds))
                FillBackdrop(RenderBackends.For(context), new ShaderEffect(ShaderProgram.Shader(Inverted)), new RoundedRect(Plain, 8));
        });

        AssertClose(Color.FromRgb(128, 128, 128), Row(drawn, 20)[20]);
        Assert.Equal((Colors.Black, Colors.Black), (Row(drawn, 10)[10], Row(drawn, 20)[5]));
    }

    [AvaloniaFact]
    public void ABackdropFillOfAProgramThatIsUncompiledOrLacksContentDrawsNothing()
    {
        var uncompiled = new ShaderEffect(ShaderProgramTests.WithoutTheNativeLibrary(() => ShaderProgram.Shader(Inverted)));

        Assert.Equal(0, CountPixels(ShowBackdrop(uncompiled, new RoundedRect(Bounds), 0), Bounds, Colors.Black));
        Assert.Equal(0, CountPixels(ShowBackdrop(EdgeAt(40), new RoundedRect(Bounds), 0), Bounds, Colors.Black));
    }

    [AvaloniaFact]
    public void ABackdropIsReadUnderOpacityButNotInsideALayer()
    {
        bool? supported = null;
        Exception? thrown = null;
        var stage = Show(context =>
        {
            var backend = RenderBackends.For(context);
            supported = backend.Supports(RenderFeature.Backdrop);
            thrown = Record.Exception(() => FillBackdrop(backend, new ShaderEffect(ShaderProgram.Shader(Inverted)), new RoundedRect(Bounds)));
        });
        stage.Opacity = 0.5;
        Tick();
        Assert.True(supported);
        Assert.Null(thrown);

        stage.Effect = new BlurEffect { Radius = 2 };
        Tick();
        Assert.False(supported);
        Assert.IsType<NotSupportedException>(thrown);

        (stage.Effect, stage.OpacityMask) = (null, new LinearGradientBrush { GradientStops = { new(Colors.Black, 0), new(Colors.Transparent, 1) } });
        Tick();
        Assert.False(supported);
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(8)]
    public void ABackdropFillReleasesItsNativeObjects(double blur)
    {
        var inverted = new ShaderEffect(ShaderProgram.Shader(Inverted));
        List<SKObject> left = [];
        var draws = 0;
        Show(context =>
        {
            var before = LiveSkiaObjects();
            FillBackdrop(RenderBackends.For(context), inverted, new RoundedRect(Bounds), blur);
            left = [.. LiveSkiaObjects().Except(before).Where(o => o is SKImage or SKShader or SKSurface or SKImageFilter)];
            draws++;
        });

        Assert.NotEqual(0, draws);
        Assert.Empty(left);
    }

    /// <summary>Every wrapper of a native Skia object that has not been disposed, from SkiaSharp's own table of them.</summary>
    private static HashSet<SKObject> LiveSkiaObjects()
    {
        var instances = (Dictionary<IntPtr, WeakReference>)typeof(SKObject).Assembly.GetType("SkiaSharp.HandleDictionary", throwOnError: true)!
            .GetField("instances", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        return [.. instances.Values.Select(reference => reference.Target).OfType<SKObject>()];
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
        using (var target = bitmap.CreateDrawingContext())
            target.FillRectangle(new ImmutableSolidColorBrush(Drawn), new Rect(0, 0, 20, 40));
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

    /// <summary>Draws the white 20x20 <see cref="Plain"/> square through a chain of <paramref name="elements"/>, over black.</summary>
    private static Control Draw(params FilterElement[] elements)
    {
        // Not disposed: the window stays open and may draw them again.
        var bitmap = Square();
        var layer = new FilterLayer(new FilterChain(elements), Bounds);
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
            foreach (var (p, q) in e.Points.Zip(a.Points))
                Assert.Equal(0, Vector2.Distance(p, q), 0.002);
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
    public void AGeometryBuiltWithOtherBindingsSelectsTheNeutralBackendWhichReadsNoOutline()
    {
        using var other = OtherSkiaBindings.Enter();

        Assert.IsType<NeutralRenderBackend>(RenderBackends.For(new StreamGeometry()));
        Assert.Equal(default, PrestoAvalonia.TextOutline("O", new Typeface(FontFamily.Default), 40).Bounds);
    }

    [AvaloniaFact]
    public void ARendererThatBorrowsSkiasGeometriesStillHasItsOutlinesRead()
    {
        using var foreign = ForeignRenderer.Enter(borrowsGeometries: true);

        Assert.IsType<SkiaRenderBackend>(RenderBackends.For(new StreamGeometry()));
        Assert.NotEqual(default, PrestoAvalonia.TextOutline("O", new Typeface(FontFamily.Default), 40).Bounds);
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
        private bool _borrowsGeometries;

        /// <summary>Makes the renderer foreign until the scope returned is disposed, and every geometry too unless it borrows Skia's.</summary>
        public static IDisposable Enter(bool borrowsGeometries = false)
        {
            // Avalonia's reference assembly leaves the locator's members out.
            var type = typeof(AvaloniaLocator);
            var scope = (IDisposable)type.GetMethod("EnterScope")!.Invoke(null, null)!;
            var locator = CompositorClock.Property(type, "CurrentMutable").GetValue(null);
            var renderer = Wrap((IPlatformRenderInterface)type.GetMethod("GetService")!.Invoke(locator, [typeof(IPlatformRenderInterface)])!);
            ((ForeignRenderer)(object)renderer)._borrowsGeometries = borrowsGeometries;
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
                IStreamGeometryBuilder builder when !_borrowsGeometries => Wrap(builder),
                IGeometryImpl geometry when !_borrowsGeometries => Wrap(geometry),
                var result => result,
            };
    }
}
