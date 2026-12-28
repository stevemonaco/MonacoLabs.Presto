using Avalonia.Platform;
using MonacoLabs.Presto.Rendering;

namespace MonacoLabs.Presto.Shaders;

/// <summary>
/// An immutable shader program, whose SkSL text Skia compiles when it is built, on any thread and before Avalonia is set up. A
/// <see cref="ShaderEffect"/> gives it the uniform values it draws with, and <see cref="ShaderSupport.CanDraw"/> says whether
/// the platform draws it.
/// </summary>
public sealed class ShaderProgram
{
    private ShaderProgram(ShaderProgramKind kind, string sksl, Uri? asset = null)
    {
        Kind = kind;
        Sksl = sksl;
        Asset = asset;
        Uniforms = SkslDeclarations.UniformsOf(sksl);
        Children = SkslDeclarations.ChildrenOf(sksl);
        RenderBackends.Compile(this, sksl);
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
        return new(SkslDeclarations.KindOf(sksl), sksl, uri);
    }

    /// <summary>What the program's <c>main</c> computes.</summary>
    public ShaderProgramKind Kind { get; }

    /// <summary>The SkSL text the program was built from, or null for a program that has none, which nothing can build yet.</summary>
    public string? Sksl { get; }

    /// <summary>The asset <see cref="Load"/> read, or null for a program built from text.</summary>
    public Uri? Asset { get; }

    /// <summary>The uniforms the program declares, in declaration order, whether or not the platform draws it.</summary>
    public IReadOnlyList<ShaderUniform> Uniforms { get; }

    /// <summary>The names of the child images (<c>uniform shader</c>) the program declares, in declaration order; only a host that knows a name binds it.</summary>
    public IReadOnlyList<string> Children { get; }

    /// <summary>The providers that were given the program to compile, whether or not they could.</summary>
    internal List<IRenderBackendProvider> Compilers { get; } = [];

    /// <summary>Whether this is a shader whose only child is <c>content</c>, the source of the host it runs on.</summary>
    internal bool IsSource => Kind == ShaderProgramKind.Shader && Children is ["content"];

    /// <summary>Whether this is a shader whose children are <c>from</c> and <c>to</c>, the two images a transition mixes.</summary>
    internal bool IsTransition => Kind == ShaderProgramKind.Shader && Children is ["from", "to"] or ["to", "from"];
}
