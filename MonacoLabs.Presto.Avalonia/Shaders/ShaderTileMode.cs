namespace MonacoLabs.Presto.Shaders;

/// <summary>What a source program's <c>content</c> gives past the source's edges.</summary>
public enum ShaderTileMode
{
    /// <summary>The nearest edge pixel, so the edges extend outward.</summary>
    Clamp,

    /// <summary>Transparency.</summary>
    Decal,
}
