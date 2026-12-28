using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Platform;
using Avalonia.Skia;
using SkiaSharp;

namespace MonacoLabs.Presto.Rendering.Skia;

/// <summary>What Avalonia.Skia made, and which bindings it draws with: SkiaSharp, or Avalonia's own in the versions that move to NSkia.</summary>
internal static class AvaloniaSkia
{
    private static readonly Lazy<bool> s_drawsWithSkiaSharp = new(static () =>
    {
        try
        {
            _ = AcrylicNoise(null);
            return true;
        }
        catch (MissingFieldException)
        {
            return false;
        }
    });

    /// <summary>Makes <see cref="DrawsWithSkiaSharp"/> answer as on an Avalonia that draws with other bindings.</summary>
    internal static bool SimulateOtherBindings { get; set; }

    /// <summary>Whether Avalonia.Skia's own leases draw on its surface and its geometries hold SkiaSharp paths.</summary>
    public static bool DrawsWithSkiaSharp => !SimulateOtherBindings && s_drawsWithSkiaSharp.Value;

    /// <summary>
    /// Whether the platform draws through Avalonia.Skia, false before it is set up. A renderer that only borrows Avalonia.Skia's geometries,
    /// as Avalonia's Impeller draft does, is not it.
    /// </summary>
    public static bool IsPlatform => GetService(CurrentLocator(null), typeof(IPlatformRenderInterface)) is { } renderer && Made(renderer);

    /// <summary>Whether <paramref name="platform"/>, an implementation of one of Avalonia's platform interfaces, is Avalonia.Skia's.</summary>
    public static bool Made(object platform) => platform.GetType().Assembly == typeof(SkiaOptions).Assembly;

    // Read for its type only: the accessor throws when the field is not an SKShader.
    [UnsafeAccessor(UnsafeAccessorKind.StaticField, Name = "s_acrylicNoiseShader")]
    private static extern ref SKShader? AcrylicNoise([UnsafeAccessorType("Avalonia.Skia.DrawingContextImpl, Avalonia.Skia")] object? type);

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "get_CurrentMutable")]
    private static extern AvaloniaLocator CurrentLocator(AvaloniaLocator? type);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GetService")]
    private static extern object? GetService(AvaloniaLocator locator, Type service);
}
