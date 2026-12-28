using System.Runtime.CompilerServices;
using Avalonia.Media;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Rendering;

/// <summary>
/// The one place that selects a render backend. Each question goes to the registered providers, the last registered first, then to
/// Skia's, and the first that answers is used.
/// </summary>
internal static class RenderBackends
{
    private static readonly Lock s_registering = new();

    // The last registered first. Replaced as a whole, since the render thread reads it without a lock.
    private static volatile IRenderBackendProvider[] s_providers = FindSkia() is { } skia ? [skia] : [];

    /// <summary>Makes every question skip the providers and fall through to the neutral backend, as where Skia's assembly is missing.</summary>
    internal static bool SimulateMissingSkia { get; set; }

    private static IRenderBackendProvider[] Providers => SimulateMissingSkia ? [] : s_providers;

    /// <summary>Asks <paramref name="provider"/> before every provider there is, until the registration returned is disposed.</summary>
    public static IDisposable Register(IRenderBackendProvider provider)
    {
        lock (s_registering)
            s_providers = [provider, .. s_providers];
        return new Registration(provider);
    }

    /// <summary>The backend that draws into <paramref name="context"/>: that of the renderer that made it, otherwise the neutral one.</summary>
    public static IRenderBackend For(ImmediateDrawingContext context)
    {
        foreach (var provider in Providers)
        {
            if (provider.TryCreate(context) is { } backend)
                return backend;
        }
        return new NeutralRenderBackend(context);
    }

    /// <summary>
    /// The backend whose blend applies to each bitmap drawn into <paramref name="context"/> on its own, where the one from
    /// <see cref="For(ImmediateDrawingContext)"/> may blend them as one layer.
    /// </summary>
    public static IRenderBackend ForBitmaps(ImmediateDrawingContext context) => new NeutralRenderBackend(context);

    /// <summary>The backend that reads the outline of <paramref name="geometry"/> without a drawing context, otherwise the neutral one.</summary>
    public static IRenderBackend For(Geometry geometry)
    {
        foreach (var provider in Providers)
        {
            if (provider.TryCreate(geometry) is { } backend)
                return backend;
        }
        return NeutralRenderBackend.WithoutContext;
    }

    /// <summary>Whether the platform's backend draws shader programs into the contexts it makes; false before the platform is set up.</summary>
    public static bool PlatformDrawsShaders() => PlatformShaderProvider() != null;

    /// <summary>Whether the platform's backend draws <paramref name="program"/> into the contexts it makes; false before the platform is set up.</summary>
    public static bool PlatformDraws(ShaderProgram program) => PlatformShaderProvider() is { } provider && HasCompiled(provider, program);

    private static IRenderBackendProvider? PlatformShaderProvider()
    {
        foreach (var provider in Providers)
        {
            if (provider.PlatformDrawsShaders())
                return provider;
        }
        return null;
    }

    /// <summary>Compiles <paramref name="sksl"/>, the text of the new <paramref name="program"/>, with every provider there is.</summary>
    /// <exception cref="FormatException">A provider rejects the program.</exception>
    public static void Compile(ShaderProgram program, string sksl)
    {
        foreach (var provider in Providers)
        {
            provider.Compile(program, sksl);
            program.Compilers.Add(provider);
        }
    }

    /// <summary>
    /// Whether <paramref name="provider"/> compiled <paramref name="program"/>, which it does now when the program was built before the
    /// provider was registered. A program it then rejects reads as not compiled, since nothing can catch on the render thread.
    /// </summary>
    public static bool HasCompiled(IRenderBackendProvider provider, ShaderProgram program)
    {
        var compilers = program.Compilers;
        lock (compilers)
        {
            if (program.Sksl is { } sksl && !compilers.Contains(provider))
            {
                compilers.Add(provider);
                try
                {
                    provider.Compile(program, sksl);
                }
                catch (FormatException)
                {
                }
            }
        }
        return provider.HasCompiled(program);
    }

    private static IRenderBackendProvider? FindSkia()
    {
        try
        {
            return CreateSkia(null);
        }
        catch (Exception e) when (e is FileNotFoundException or TypeLoadException)
        {
            // The assembly is not there; NativeAOT reports that as a type it did not compile.
            return null;
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "Create")]
    private static extern IRenderBackendProvider CreateSkia(
        [UnsafeAccessorType("MonacoLabs.Presto.Rendering.Skia.SkiaBackendProvider, MonacoLabs.Presto.Avalonia.Skia")] object? type);

    private sealed class Registration(IRenderBackendProvider provider) : IDisposable
    {
        public void Dispose()
        {
            lock (s_registering)
                s_providers = [.. s_providers.Where(other => other != provider)];
        }
    }
}
