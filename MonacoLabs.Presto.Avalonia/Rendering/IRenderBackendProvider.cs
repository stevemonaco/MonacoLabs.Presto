using Avalonia.Media;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Rendering;

/// <summary>
/// Answers for one renderer, with null or false for whatever is not its own, so that <see cref="RenderBackends"/> asks the next
/// provider. The members taking a drawing context or a program are called on the render thread too.
/// </summary>
internal interface IRenderBackendProvider
{
    /// <summary>A backend that draws into <paramref name="context"/>, or null when another renderer made it.</summary>
    IRenderBackend? TryCreate(ImmediateDrawingContext context);

    /// <summary>A backend without a context that reads <paramref name="geometry"/>, or null when it cannot.</summary>
    IRenderBackend? TryCreate(Geometry geometry);

    /// <summary>Whether the platform renders with this renderer and it draws shader programs; false before the platform is set up.</summary>
    bool PlatformDrawsShaders();

    /// <summary>
    /// Whether <see cref="Compile"/> compiled <paramref name="program"/>. A registered provider's backends ask
    /// <see cref="RenderBackends.HasCompiled"/> instead, which first compiles a program built before the registration.
    /// </summary>
    bool HasCompiled(ShaderProgram program);

    /// <summary>Compiles <paramref name="sksl"/>, the text of <paramref name="program"/>, on any thread, or does nothing where the renderer cannot compile.</summary>
    /// <exception cref="FormatException">The renderer rejects the program.</exception>
    void Compile(ShaderProgram program, string sksl);
}
