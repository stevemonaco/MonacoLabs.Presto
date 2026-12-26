namespace MonacoLabs.Presto.Shaders;

/// <summary>What a <see cref="ShaderProgram"/>'s <c>main</c> computes, read from its signature.</summary>
public enum ShaderProgramKind
{
    /// <summary><c>half4 main(float2 p)</c>: generates the color at each point.</summary>
    Shader,

    /// <summary><c>half4 main(half4 color)</c>: maps each pixel's color.</summary>
    ColorFilter,

    /// <summary><c>half4 main(half4 src, half4 dst)</c>: combines two colors.</summary>
    Blender,
}
