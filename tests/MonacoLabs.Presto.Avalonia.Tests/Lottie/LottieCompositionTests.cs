using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Avalonia;
using Avalonia.Headless.XUnit;
using MonacoLabs.Presto.Lottie;
using SkiaSharp;

namespace MonacoLabs.Presto.Tests.Lottie;

/// <summary>A <see cref="LottieComposition"/> reading size, timing and markers from Lottie JSON.</summary>
public sealed class LottieCompositionTests
{
    private const string ToggleUri = "avares://MonacoLabs.Presto.Avalonia.Tests/Lottie/toggle.json";

    private static string Json(string markers = "") =>
        $$"""{"v":"5.7.0","fr":30,"ip":5,"op":65,"w":120,"h":80,"layers":[]{{markers}}}""";

    [Fact]
    public void MetadataComesFromTheTopLevelFields()
    {
        var composition = LottieComposition.FromJson(Json());

        Assert.Equal(120, composition.Width);
        Assert.Equal(80, composition.Height);
        Assert.Equal(new Size(120, 80), composition.Size);
        Assert.Equal(30, composition.FrameRate);
        Assert.Equal(5, composition.InPoint);
        Assert.Equal(65, composition.OutPoint);
        Assert.Equal(2000, composition.Duration);
    }

    [AvaloniaFact]
    public void LoadsAnAvaloniaAsset()
    {
        var composition = LottieComposition.Load(new Uri(ToggleUri));

        Assert.Equal(new Size(100, 100), composition.Size);
        Assert.Equal(["hover", "on", "off"], composition.Segments.Select(s => s.Name));
    }

    [Fact]
    public void LoadsAFileUriOrPathWithAByteOrderMark()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
        File.WriteAllText(path, Json(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        try
        {
            Assert.Equal(120, LottieComposition.Load(new Uri(path)).Width);
            var relative = Path.GetRelativePath(Environment.CurrentDirectory, path);
            Assert.Equal(120, LottieComposition.Load(new Uri(relative, UriKind.Relative)).Width);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [AvaloniaFact]
    public void TheTypeConverterLoadsAUriString()
    {
        var converter = TypeDescriptor.GetConverter(typeof(LottieComposition));

        Assert.True(converter.CanConvertFrom(typeof(string)));
        var composition = Assert.IsType<LottieComposition>(converter.ConvertFrom(ToggleUri));
        Assert.Equal(3, composition.Segments.Count);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("""{"w":"wide","h":10,"fr":30,"ip":0,"op":10,"layers":[]}""")]
    [InlineData("""{"w":10,"h":10,"ip":0,"op":10,"layers":[]}""")]
    [InlineData("""{"w":10,"h":10,"fr":0,"ip":0,"op":10,"layers":[]}""")]
    [InlineData("""{"w":10,"h":10,"fr":-30,"ip":0,"op":10,"layers":[]}""")]
    [InlineData("""{"w":0,"h":10,"fr":30,"ip":0,"op":10,"layers":[]}""")]
    [InlineData("""{"w":-10,"h":10,"fr":30,"ip":0,"op":10,"layers":[]}""")]
    [InlineData("""{"w":10,"h":0,"fr":30,"ip":0,"op":10,"layers":[]}""")]
    [InlineData("""{"w":10,"h":-10,"fr":30,"ip":0,"op":10,"layers":[]}""")]
    [InlineData("""{"w":10,"h":10,"fr":30,"ip":10,"op":5,"layers":[]}""")]
    [InlineData("""{"w":1e999,"h":10,"fr":30,"ip":0,"op":10,"layers":[]}""")]
    [InlineData("""{"w":10,"h":1e999,"fr":30,"ip":0,"op":10,"layers":[]}""")]
    [InlineData("""{"w":10,"h":10,"fr":1e999,"ip":0,"op":10,"layers":[]}""")]
    [InlineData("""{"w":10,"h":10,"fr":30,"ip":-1e999,"op":10,"layers":[]}""")]
    public void InvalidInputThrowsFormatException(string json) =>
        Assert.Throws<FormatException>(() => LottieComposition.FromJson(json));

    [Fact]
    public void TheFirstPlayerTakesTheAnimationLoadingBuiltAndALaterOneBuildsItsOwn()
    {
        var composition = LottieComposition.FromJson(Json());
        using var bitmap = new SKBitmap(12, 8);
        using var canvas = new SKCanvas(bitmap);
        using var first = new LottiePlayerHandle(composition);
        using var second = new LottiePlayerHandle(composition);

        first.Render(canvas, 5, new SKRect(0, 0, 12, 8));
        Assert.Equal(1, composition.Builds);

        second.Render(canvas, 5, new SKRect(0, 0, 12, 8));
        Assert.Equal(2, composition.Builds);
    }

    [Fact]
    public void AValidatingAnimationNoPlayerTookIsReleasedAndTheFirstPlayerBuildsItsOwn()
    {
        var composition = LottieComposition.FromJson(Json());
        Assert.True(composition.HoldsAnimation);

        composition.ReleaseUnclaimed();
        composition.ReleaseUnclaimed();
        Assert.False(composition.HoldsAnimation);

        using var bitmap = new SKBitmap(12, 8);
        using var canvas = new SKCanvas(bitmap);
        using var player = new LottiePlayerHandle(composition);
        player.Render(canvas, 5, new SKRect(0, 0, 12, 8));
        Assert.Equal(2, composition.Builds);
    }

    [Fact]
    public async Task AnUnclaimedValidatingAnimationIsReleasedOnItsOwn()
    {
        var composition = LottieComposition.FromJson(Json());

        var deadline = LottieComposition.UnclaimedLifetime + TimeSpan.FromSeconds(10);
        for (var waited = TimeSpan.Zero; composition.HoldsAnimation && waited < deadline; waited += TimeSpan.FromMilliseconds(100))
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        Assert.False(composition.HoldsAnimation);
    }

    public static TheoryData<byte[]> JsonAndDotLottie => [Encoding.UTF8.GetBytes(Json(""","markers":[{"cm":"on","tm":5,"dr":10}]""")), DotLottieTests.Archive().ToArray()];

    [Theory]
    [MemberData(nameof(JsonAndDotLottie))]
    public async Task LoadAsyncGivesWhatLoadGives(byte[] content)
    {
        var path = Path.GetTempFileName();
        File.WriteAllBytes(path, content);
        try
        {
            var expected = LottieComposition.Load(new Uri(path));
            var composition = await LottieComposition.LoadAsync(new Uri(path), TestContext.Current.CancellationToken);

            Assert.NotSame(expected, composition);
            Assert.Equal(expected.Size, composition.Size);
            Assert.Equal(expected.Duration, composition.Duration);
            Assert.Equal(expected.Segments, composition.Segments);
            Assert.Equal(expected.AnimationIds, composition.AnimationIds);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task LoadAsyncThrowsWhatLoadThrows()
    {
        var path = Path.GetTempFileName();
        File.WriteAllText(path, "not json");
        try
        {
            await Assert.ThrowsAsync<FormatException>(() => LottieComposition.LoadAsync(new Uri(path), TestContext.Current.CancellationToken));
        }
        finally
        {
            File.Delete(path);
        }
        await Assert.ThrowsAsync<FileNotFoundException>(() => LottieComposition.LoadAsync(new Uri(path), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ATokenCanceledBeforehandEndsLoadAsync()
    {
        var load = LottieComposition.LoadAsync(new Uri("missing.json", UriKind.Relative), new CancellationToken(canceled: true));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => load);
        Assert.True(load.IsCanceled);
    }

    [AvaloniaTheory]
    [InlineData("toggle.json")]
    [InlineData("missing.json")]
    public async Task ATokenCanceledWhileLoadingEndsLoadAsyncWhateverTheLoadComesTo(string file)
    {
        using var source = new CancellationTokenSource();
        using var alias = new AssemblyAlias(source.Cancel);

        var load = LottieComposition.LoadAsync(new Uri($"avares://{alias.Name}/Lottie/{file}"), source.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => load);
        Assert.True(load.IsCanceled);
    }

    [AvaloniaFact]
    public async Task LoadAsyncOpensAnAvaloniaAssetOffTheCallingThread()
    {
        var caller = Environment.CurrentManagedThreadId;
        var opener = caller;
        using var alias = new AssemblyAlias(() => opener = Environment.CurrentManagedThreadId);

        var composition = await LottieComposition.LoadAsync(new Uri(alias.ToggleUri), TestContext.Current.CancellationToken);

        Assert.Equal(["hover", "on", "off"], composition.Segments.Select(s => s.Name));
        Assert.NotEqual(caller, opener);
    }

    [AvaloniaFact]
    public void ConvertingAnAvaloniaAssetAgainSharesTheComposition()
    {
        using var alias = new AssemblyAlias();
        var composition = Convert(alias.ToggleUri);

        Assert.Same(composition, Convert(alias.ToggleUri));
        Assert.Equal(1, composition.Builds);
        Assert.NotSame(composition, LottieComposition.Load(new Uri(alias.ToggleUri)));
    }

    [AvaloniaFact]
    public void ConvertingAnAvaloniaAssetOnManyThreadsAtOnceLoadsItOnce()
    {
        using var alias = new AssemblyAlias();
        var compositions = new LottieComposition[4];
        using var barrier = new Barrier(compositions.Length);
        var threads = Enumerable.Range(0, compositions.Length).Select(i => new Thread(() =>
        {
            barrier.SignalAndWait();
            compositions[i] = Convert(alias.ToggleUri);
        })).ToArray();

        foreach (var thread in threads)
            thread.Start();
        foreach (var thread in threads)
            thread.Join();

        Assert.All(compositions, c => Assert.Same(compositions[0], c));
    }

    [Fact]
    public void ConvertingAFileAgainLoadsItAgain()
    {
        var path = Path.GetTempFileName();
        File.WriteAllText(path, Json());
        try
        {
            Assert.NotSame(Convert(path), Convert(path));
            var uri = new Uri(path).AbsoluteUri;
            Assert.NotSame(Convert(uri), Convert(uri));
            var relative = Path.GetRelativePath(Environment.CurrentDirectory, path);
            Assert.NotSame(Convert(relative), Convert(relative));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [AvaloniaFact]
    public async Task ACollectedCompositionIsLoadedAgain()
    {
        using var alias = new AssemblyAlias();
        var first = ConvertWeakly(alias.ToggleUri);

        var deadline = LottieComposition.UnclaimedLifetime + TimeSpan.FromSeconds(10);
        for (var waited = TimeSpan.Zero; first.TryGetTarget(out _) && waited < deadline; waited += TimeSpan.FromMilliseconds(100))
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
            GC.Collect();
        }

        Assert.False(first.TryGetTarget(out _));
        var second = Convert(alias.ToggleUri);
        Assert.Equal(3, second.Segments.Count);
        Assert.Same(second, Convert(alias.ToggleUri));
    }

    [AvaloniaFact]
    public void AFailedConversionIsRetriedByTheNext()
    {
        var name = $"alias-{Guid.NewGuid():N}";
        Assert.Throws<FileNotFoundException>(() => Convert($"avares://{name}/Lottie/toggle.json"));

        using var alias = new AssemblyAlias(name: name);

        Assert.Equal(3, Convert(alias.ToggleUri).Segments.Count);
    }

    private static LottieComposition Convert(string uri) =>
        Assert.IsType<LottieComposition>(new LottieCompositionConverter().ConvertFrom(uri));

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<LottieComposition> ConvertWeakly(string uri) => new(Convert(uri));

    /// <summary>Another name for this assembly, so its assets have URIs no other test has loaded, which reports when it is looked up.</summary>
    private sealed class AssemblyAlias : IDisposable
    {
        private readonly Action? _onResolve;

        public AssemblyAlias(Action? onResolve = null, string? name = null)
        {
            _onResolve = onResolve;
            Name = name ?? $"alias-{Guid.NewGuid():N}";
            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
        }

        public string Name { get; }

        public string ToggleUri => $"avares://{Name}/Lottie/toggle.json";

        public void Dispose() => AppDomain.CurrentDomain.AssemblyResolve -= Resolve;

        private Assembly? Resolve(object? sender, ResolveEventArgs args)
        {
            if (new AssemblyName(args.Name).Name != Name)
                return null;
            _onResolve?.Invoke();
            return typeof(AssemblyAlias).Assembly;
        }
    }
}
