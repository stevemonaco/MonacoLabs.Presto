using Avalonia;
using MonacoLabs.Presto.Platform;

namespace MonacoLabs.Presto;

/// <summary>Hooks the bridge into Avalonia's startup chain.</summary>
public static class AppBuilderExtensions
{
    /// <summary>Installs the bridge once Avalonia has been set up, instead of leaving it to the first use of Presto.</summary>
    public static AppBuilder UsePresto(this AppBuilder builder) => builder.AfterSetup(static _ => PrestoAvalonia.EnsureInitialized());

    /// <summary>
    /// <see cref="UsePresto(AppBuilder)"/>, then <paramref name="configure"/> in the same callback, so assets can be loaded and
    /// programs built inside it; the warm-ups it names run when the first window or view attaches.
    /// </summary>
    public static AppBuilder UsePresto(this AppBuilder builder, Action<PrestoOptions> configure) => builder.AfterSetup(_ =>
    {
        PrestoAvalonia.EnsureInitialized();
        var options = new PrestoOptions();
        configure(options);
        if (options.ShaderCacheDirectory is { } directory)
            AngleShaderCache.Use(directory);
        RenderWarmUp.Arm(options);
    });
}
