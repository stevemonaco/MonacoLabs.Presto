namespace MonacoLabs.Presto.Shaders;

/// <summary>A uniform a <see cref="ShaderProgram"/> declares.</summary>
public sealed record ShaderUniform(string Name, ShaderUniformType Type)
{
    internal int Components => Type switch
    {
        ShaderUniformType.Float2 => 2,
        ShaderUniformType.Float3 => 3,
        ShaderUniformType.Float4 or ShaderUniformType.Color => 4,
        _ => 1,
    };
}
