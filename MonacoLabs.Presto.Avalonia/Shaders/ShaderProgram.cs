using Avalonia.Platform;
using MonacoLabs.Presto.Rendering.Skia;

namespace MonacoLabs.Presto.Shaders;

/// <summary>
/// An immutable SkSL program, compiled when it is built, on any thread and before Avalonia is set up. A
/// <see cref="ShaderEffect"/> gives it the uniform values it draws with.
/// </summary>
public sealed class ShaderProgram
{
    private ShaderProgram(ShaderProgramKind kind, string source)
    {
        Kind = kind;
        Source = source;
        Uniforms = SkslDeclarations.UniformsOf(source);
        Children = SkslDeclarations.ChildrenOf(source);
        IsCompiled = SkiaShaderCompiler.Compile(this);
    }

    /// <summary>A program whose <c>half4 main(float2 p)</c> generates the color at each point.</summary>
    /// <exception cref="FormatException">The program does not compile; the message carries Skia's errors.</exception>
    public static ShaderProgram Shader(string sksl) => new(ShaderProgramKind.Shader, sksl);

    /// <summary>A program whose <c>half4 main(half4 color)</c> maps each pixel's color.</summary>
    /// <exception cref="FormatException">The program does not compile; the message carries Skia's errors.</exception>
    public static ShaderProgram ColorFilter(string sksl) => new(ShaderProgramKind.ColorFilter, sksl);

    /// <summary>A program whose <c>half4 main(half4 src, half4 dst)</c> combines two colors.</summary>
    /// <exception cref="FormatException">The program does not compile; the message carries Skia's errors.</exception>
    public static ShaderProgram Blender(string sksl) => new(ShaderProgramKind.Blender, sksl);

    /// <summary>Reads an SkSL asset, such as an <c>avares://</c> <c>.sksl</c> file, with its kind read from the signature of its <c>main</c>.</summary>
    /// <exception cref="FormatException">The signature of <c>main</c> is none of the three kinds, or the program does not compile.</exception>
    public static ShaderProgram Load(Uri uri)
    {
        using var reader = new StreamReader(AssetLoader.Open(uri));
        var sksl = reader.ReadToEnd();
        return new(SkslDeclarations.KindOf(sksl), sksl);
    }

    /// <summary>What the program's <c>main</c> computes.</summary>
    public ShaderProgramKind Kind { get; }

    /// <summary>The SkSL text.</summary>
    public string Source { get; }

    /// <summary>The uniforms the program declares, in declaration order, read from its text whether or not it compiled.</summary>
    public IReadOnlyList<ShaderUniform> Uniforms { get; }

    /// <summary>Whether the program compiled; false where the native Skia library cannot load, and then it draws nothing.</summary>
    public bool IsCompiled { get; }

    /// <summary>The <c>uniform shader</c> children the program declares, in declaration order; only a host that knows a name binds it.</summary>
    internal IReadOnlyList<string> Children { get; }

    /// <summary>Whether this is a shader whose only child is <c>content</c>, the source of the host it runs on.</summary>
    internal bool IsSource => Kind == ShaderProgramKind.Shader && Children is ["content"];

    /// <summary>Whether this is a shader whose children are <c>from</c> and <c>to</c>, the two images a transition mixes.</summary>
    internal bool IsTransition => Kind == ShaderProgramKind.Shader && Children is ["from", "to"] or ["to", "from"];
}
