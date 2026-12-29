using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Rendering.Composition;
using MonacoLabs.Presto.Platform;

#pragma warning disable PRESTO001

namespace MonacoLabs.Presto.Tests;

public sealed class ShaderCacheTests : IAsyncDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "presto-shader-cache-" + Guid.NewGuid().ToString("N"));

    private readonly List<ShaderCacheFiles> _opened = [];

    public async ValueTask DisposeAsync()
    {
        foreach (var files in _opened)
            await files.Settled;
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public async Task AShaderIsReadBackByTheNextLaunch()
    {
        var first = Open();
        first.Write([1, 2, 3], [10, 20, 30, 40]);
        first.Write([4], [50]);
        await first.Settled;

        var next = Open();

        Assert.Equal([10, 20, 30, 40], next.Read([1, 2, 3]));
        Assert.Equal([50], next.Read([4]));
        Assert.Null(next.Read([1, 2]));
    }

    [Fact]
    public async Task AShaderWrittenAgainReplacesTheOldOne()
    {
        var files = Open();
        files.Write([1], [10]);
        files.Write([1], [20, 30]);
        await files.Settled;

        Assert.Equal([20, 30], Open().Read([1]));
        Assert.Single(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task OnceLoadedAShaderIsReadFromMemory()
    {
        var file = await WriteOne();
        var next = Open();
        await next.Settled;
        File.Delete(file);

        Assert.Equal([10, 20, 30, 40], next.Read([1]));
    }

    [Fact]
    public void AShaderIsReadBackBeforeItIsWritten()
    {
        var files = Open();

        files.Write([1], [10]);

        Assert.Equal([10], files.Read([1]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    [InlineData(35)]
    public async Task ACutShortFileIsAMiss(int length)
    {
        var file = await WriteOne();
        await File.WriteAllBytesAsync(file, (await File.ReadAllBytesAsync(file, Token))[..length], Token);

        Assert.Null(Open().Read([1]));
    }

    [Fact]
    public async Task AChangedFileIsAMiss()
    {
        var file = await WriteOne();
        var bytes = await File.ReadAllBytesAsync(file, Token);
        bytes[^1] ^= 1;
        await File.WriteAllBytesAsync(file, bytes, Token);

        Assert.Null(Open().Read([1]));
    }

    [Fact]
    public async Task AFolderThatCannotBeMadeCachesNothingAndDoesNotThrow()
    {
        await File.WriteAllTextAsync(_directory, "a file, not a folder", Token);
        try
        {
            var files = Open();
            files.Write([1], [10]);
            await files.Settled;

            Assert.Null(Open().Read([1]));
        }
        finally
        {
            foreach (var opened in _opened)
                await opened.Settled;
            File.Delete(_directory);
        }
    }

    [Fact]
    public async Task ALaunchDeletesTheOldestShadersOverTheLimitAndNoOtherFile()
    {
        var files = Open();
        for (byte key = 0; key < 4; key++)
            files.Write([key], new byte[68]);
        await files.Settled;
        var foreign = Path.Combine(_directory, "settings.json");
        await File.WriteAllBytesAsync(foreign, new byte[1000], Token);
        for (byte key = 0; key < 4; key++)
            File.SetLastWriteTimeUtc(PathOf(key), new DateTime(2026, 1, 1 + key, 0, 0, 0, DateTimeKind.Utc));

        var next = Open(maxBytes: 250);
        await next.Settled;

        Assert.Equal([false, false, true, true], new byte[] { 0, 1, 2, 3 }.Select(key => next.Read([key]) is not null));
        Assert.True(File.Exists(foreign));

        string PathOf(byte key) => Path.Combine(_directory, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData([key])) + ShaderCacheFiles.Extension);
    }

    [AvaloniaFact]
    public void AttachingToACompositorThatDoesNotDrawThroughAngleDoesNothing()
    {
        var window = new Window { Content = new Border() };
        window.Show();

        AngleShaderCache.Attach(ElementComposition.GetElementVisual(window)!.Compositor);

        window.Close();
    }

    [Fact]
    public void CacheShadersNeedsAFolderAndAddsNoWarmUp()
    {
        var options = new PrestoOptions();
        Assert.Throws<ArgumentException>(() => options.CacheShaders(" "));

        Assert.Same(options, options.CacheShaders(_directory));

        Assert.Equal(_directory, options.ShaderCacheDirectory);
        Assert.True(options.NamesNothing);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private ShaderCacheFiles Open(long maxBytes = 1024)
    {
        var files = new ShaderCacheFiles(_directory, maxBytes);
        _opened.Add(files);
        return files;
    }

    private async Task<string> WriteOne()
    {
        var files = Open();
        files.Write([1], [10, 20, 30, 40]);
        await files.Settled;
        return Assert.Single(Directory.GetFiles(_directory));
    }
}
