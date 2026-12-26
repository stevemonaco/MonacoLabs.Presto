using System.Text.RegularExpressions;

namespace MonacoLabs.Presto.Shaders;

/// <summary>What an SkSL program declares, read from its text with the comments taken out: the kind of its <c>main</c>, its uniforms and its child shaders.</summary>
internal static partial class SkslDeclarations
{
    [GeneratedRegex(@"//[^\n]*|/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"\bmain\s*\(([^)]*)\)")]
    private static partial Regex Main();

    [GeneratedRegex(@"(\blayout\s*\(\s*color\s*\)\s*)?\buniform\s+(\w+)\s+([^;]+);")]
    private static partial Regex Uniform();

    /// <exception cref="FormatException"><c>main</c> takes neither a <c>float2</c>, one color nor two colors.</exception>
    public static ShaderProgramKind KindOf(string sksl)
    {
        var main = Main().Match(Code(sksl));
        string[] types = main.Success ? [.. main.Groups[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(TypeOf)] : [];
        return types switch
        {
            ["float2"] => ShaderProgramKind.Shader,
            [var color] when IsColor(color) => ShaderProgramKind.ColorFilter,
            [var src, var dst] when IsColor(src) && IsColor(dst) => ShaderProgramKind.Blender,
            _ => throw new FormatException("The SkSL program has no main(float2), main(half4) or main(half4, half4)."),
        };

        static string TypeOf(string parameter) =>
            parameter.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) is [.., var type, _] ? type : "";

        static bool IsColor(string type) => type is "half4" or "float4";
    }

    /// <summary>The uniforms in declaration order, the child shaders, color filters and blenders left out.</summary>
    /// <exception cref="FormatException">A uniform has a type <see cref="ShaderUniformType"/> does not list.</exception>
    public static ShaderUniform[] UniformsOf(string sksl)
    {
        List<ShaderUniform> uniforms = [];
        foreach (Match match in Uniform().Matches(Code(sksl)))
        {
            var type = match.Groups[2].Value;
            if (type is "shader" or "colorFilter" or "blender")
                continue;
            foreach (var name in match.Groups[3].Value.Split(',', StringSplitOptions.TrimEntries))
                uniforms.Add(new(name, TypeOf(type, match.Groups[1].Success, name)));
        }
        return [.. uniforms];
    }

    /// <summary>The names of the <c>uniform shader</c> children in declaration order; color filter and blender children are not read.</summary>
    public static string[] ChildrenOf(string sksl)
    {
        List<string> children = [];
        foreach (Match match in Uniform().Matches(Code(sksl)))
        {
            if (match.Groups[2].Value == "shader")
                children.AddRange(match.Groups[3].Value.Split(',', StringSplitOptions.TrimEntries));
        }
        return [.. children];
    }

    private static ShaderUniformType TypeOf(string type, bool color, string name) => type switch
    {
        "float" or "half" => ShaderUniformType.Float,
        "float2" or "half2" => ShaderUniformType.Float2,
        "float3" or "half3" => ShaderUniformType.Float3,
        "float4" or "half4" => color ? ShaderUniformType.Color : ShaderUniformType.Float4,
        "int" => ShaderUniformType.Int,
        _ => throw new FormatException($"Uniform '{name}' is a {type}, which a ShaderProgram does not support."),
    };

    private static string Code(string sksl) => Comment().Replace(sksl, " ");
}
