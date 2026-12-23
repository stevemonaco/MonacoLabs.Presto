namespace MonacoLabs.Presto.Shaders;

/// <summary>The SkSL type of a <see cref="ShaderUniform"/>; a <c>half</c> type is its <c>float</c> counterpart.</summary>
public enum ShaderUniformType
{
    /// <summary><c>float</c>.</summary>
    Float,

    /// <summary><c>float2</c>.</summary>
    Float2,

    /// <summary><c>float3</c>.</summary>
    Float3,

    /// <summary><c>float4</c>.</summary>
    Float4,

    /// <summary><c>int</c>.</summary>
    Int,

    /// <summary>A <c>layout(color)</c> <c>half4</c> or <c>float4</c>, an unpremultiplied sRGB color.</summary>
    Color,
}
