using System.Runtime.CompilerServices;
using SkiaSharp;

namespace MonacoLabs.Presto.Rendering.Skia;

/// <summary>Which Skia bindings Avalonia.Skia draws with: SkiaSharp, or Avalonia's own in the versions that move to NSkia.</summary>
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

    /// <summary>Whether a SkiaSharp lease draws on Avalonia's own surface and its geometries hold SkiaSharp paths.</summary>
    public static bool DrawsWithSkiaSharp => !SimulateOtherBindings && s_drawsWithSkiaSharp.Value;

    // Read for its type only: the accessor throws when the field is not an SKShader.
    [UnsafeAccessor(UnsafeAccessorKind.StaticField, Name = "s_acrylicNoiseShader")]
    private static extern ref SKShader? AcrylicNoise([UnsafeAccessorType("Avalonia.Skia.DrawingContextImpl, Avalonia.Skia")] object? type);
}
