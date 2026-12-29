using System.Diagnostics.CodeAnalysis;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto;

/// <summary>
/// The first-use work <see cref="AppBuilderExtensions.UsePresto(Avalonia.AppBuilder, Action{PrestoOptions})"/> pays when the
/// first window or view attaches, so an app can pay it behind its splash instead of on its first interaction, and where it keeps
/// compiled shaders for the next launch.
/// </summary>
public sealed class PrestoOptions
{
    internal PrestoOptions()
    {
    }

    internal List<ShaderProgram> Shaders { get; } = [];

    internal bool Filters { get; private set; }

    internal bool Compositor { get; private set; }

    internal string? ShaderCacheDirectory { get; private set; }

    internal bool NamesNothing => Shaders.Count == 0 && !Filters && !Compositor;

    /// <summary>Draws each color filter and shader program once, unseen, in the first window's render pass, which builds its GPU pipeline there.</summary>
    public PrestoOptions WarmUpShaders(params ShaderProgram[] programs)
    {
        Shaders.AddRange(programs);
        return this;
    }

    /// <summary>Draws one layer through each built-in filter the image controls and <c>Distort</c> draw with, unseen, in the first window's render pass.</summary>
    public PrestoOptions WarmUpFilters()
    {
        Filters = true;
        return this;
    }

    /// <summary>Runs <see cref="PrestoAvalonia.WarmUpCompositor"/> on the first window.</summary>
    public PrestoOptions WarmUpCompositor()
    {
        Compositor = true;
        return this;
    }

    /// <summary>
    /// Keeps the shaders the GPU compiles in <paramref name="directory"/>, so later launches load them instead of stalling to compile
    /// them again. It covers everything Avalonia draws, on Windows through ANGLE (its default there), and does nothing elsewhere.
    /// </summary>
    /// <param name="directory">A folder of the app's own that is the user's to write, such as one in the local application data. It is created when needed and trimmed to 8 MB at launch.</param>
    [Experimental("PRESTO001")]
    public PrestoOptions CacheShaders(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ShaderCacheDirectory = directory;
        return this;
    }
}
