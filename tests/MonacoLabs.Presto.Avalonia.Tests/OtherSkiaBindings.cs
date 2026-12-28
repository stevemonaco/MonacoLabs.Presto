using MonacoLabs.Presto.Rendering.Skia;

namespace MonacoLabs.Presto.Tests;

/// <summary>Makes Presto act as on an Avalonia that no longer draws with SkiaSharp, until it is disposed.</summary>
internal sealed class OtherSkiaBindings : IDisposable
{
    private OtherSkiaBindings() => AvaloniaSkia.SimulateOtherBindings = true;

    public static OtherSkiaBindings Enter() => new();

    public void Dispose() => AvaloniaSkia.SimulateOtherBindings = false;
}
