using MonacoLabs.Presto.Shaders;

namespace PrestoGallery.Showcase;

/// <summary>One of the gallery's SkSL assets and the uniform values it starts from.</summary>
/// <param name="OnCanvas">A generator filling a <c>ShaderCanvas</c>, which supplies <c>size</c>, <c>time</c> and <c>pointer</c>, rather than an effect over a photo.</param>
public sealed record ShaderPreset(string Name, string Asset, ShaderProgram Program, Action<ShaderEffect>? Defaults = null, bool OnCanvas = false)
{
    /// <summary>A new effect over <see cref="Program"/> with the preset's starting values set.</summary>
    public ShaderEffect CreateEffect()
    {
        var effect = new ShaderEffect(Program);
        Defaults?.Invoke(effect);
        return effect;
    }
}
