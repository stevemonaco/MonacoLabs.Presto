namespace MonacoLabs.Presto.Shaders;

/// <summary>A uniform a <see cref="ShaderProgram"/> declares.</summary>
public sealed record ShaderUniform
{
    internal ShaderUniform(string name, ShaderUniformType type)
    {
        Name = name;
        Type = type;
    }

    /// <summary>The name the program declares it by.</summary>
    public string Name { get; init; }

    /// <summary>Its type.</summary>
    public ShaderUniformType Type { get; init; }

    internal int Components => Type switch
    {
        ShaderUniformType.Float2 => 2,
        ShaderUniformType.Float3 => 3,
        ShaderUniformType.Float4 or ShaderUniformType.Color => 4,
        _ => 1,
    };
}
