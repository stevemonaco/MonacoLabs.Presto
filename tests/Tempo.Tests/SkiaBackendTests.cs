using MonacoLabs.Presto.Shaders;

namespace Tempo.Tests;

public sealed class SkiaBackendTests
{
    [Fact]
    public void TheSkiaBackendIsFoundSoABadProgramThrows() =>
        Assert.Throws<FormatException>(() => ShaderProgram.Shader("half4 main(float2 p) { return nothing; }"));
}
