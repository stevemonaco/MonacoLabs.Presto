using PrestoGallery;

namespace PrestoGallery.Tests;

public sealed class LaunchOptionsTests
{
    [Theory]
    [InlineData(new[] { "--swapchain", "composition" }, true)]
    [InlineData(new[] { "--swapchain=default" }, false)]
    [InlineData(new string[0], false)]
    public void SwapChainSelectsTheCompositionSwapChainOrLeavesTheDefault(string[] args, bool composition)
    {
        Assert.True(LaunchOptions.TryParse(args, out var options, out _, out var error), error);

        Assert.Equal(composition, options.CompositionSwapChain);
    }

    [Theory]
    [InlineData(new[] { "--warm-up", "on" }, true)]
    [InlineData(new[] { "--warm-up=off" }, false)]
    [InlineData(new string[0], false)]
    public void WarmUpIsOffUnlessTurnedOn(string[] args, bool warmUp)
    {
        Assert.True(LaunchOptions.TryParse(args, out var options, out _, out var error), error);

        Assert.Equal(warmUp, options.WarmUp);
    }

    [Fact]
    public void AnUnknownWarmUpIsAnError()
    {
        Assert.False(LaunchOptions.TryParse(["--warm-up", "yes"], out _, out _, out var error));

        Assert.Contains("on or off", error);
    }

    [Theory]
    [InlineData(new[] { "--shader-cache", "on" }, true)]
    [InlineData(new[] { "--shader-cache=off" }, false)]
    [InlineData(new string[0], true)]
    public void TheShaderCacheIsOnUnlessTurnedOff(string[] args, bool cached)
    {
        Assert.True(LaunchOptions.TryParse(args, out var options, out _, out var error), error);

        Assert.Equal(cached, options.ShaderCache);
    }

    [Fact]
    public void AnUnknownShaderCacheIsAnError()
    {
        Assert.False(LaunchOptions.TryParse(["--shader-cache", "yes"], out _, out _, out var error));

        Assert.Contains("on or off", error);
    }

    [Fact]
    public void AnUnknownSwapChainIsAnError()
    {
        Assert.False(LaunchOptions.TryParse(["--swapchain", "flip"], out _, out _, out var error));

        Assert.Contains("composition or default", error);
    }
}
