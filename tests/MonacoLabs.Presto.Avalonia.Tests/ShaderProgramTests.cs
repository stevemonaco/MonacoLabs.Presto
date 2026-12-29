using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using MonacoLabs.Presto.Platform;
using MonacoLabs.Presto.Rendering;
using MonacoLabs.Presto.Rendering.Skia;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Tests;

/// <summary>Building, loading and compiling SkSL programs, and the uniforms they declare.</summary>
public sealed class ShaderProgramTests
{
    internal const string Gradient = "half4 main(float2 p) { return half4(p.x / 40, 0, 0, 1); }";
    internal const string Invert = "half4 main(half4 color) { return half4(color.a - color.rgb, color.a); }";
    internal const string Mix = "half4 main(half4 src, half4 dst) { return mix(src, dst, 0.5); }";

    /// <summary>Builds a program while the native Skia library acts as if it could not load.</summary>
    internal static ShaderProgram WithoutTheNativeLibrary(Func<ShaderProgram> build)
    {
        SkiaShaderCompiler.SimulateMissingLibrary = true;
        try
        {
            return build();
        }
        finally
        {
            SkiaShaderCompiler.SimulateMissingLibrary = false;
        }
    }

    [Fact]
    public void EachKindCompilesAndIsReadFromTheSignatureOfItsMain()
    {
        Assert.NotNull(SkiaShaderCompiler.EffectOf(ShaderProgram.Shader(Gradient)));
        Assert.NotNull(SkiaShaderCompiler.EffectOf(ShaderProgram.ColorFilter(Invert)));
        Assert.NotNull(SkiaShaderCompiler.EffectOf(ShaderProgram.Blender(Mix)));

        Assert.Equal(ShaderProgramKind.Shader, SkslDeclarations.KindOf(Gradient));
        Assert.Equal(ShaderProgramKind.ColorFilter, SkslDeclarations.KindOf("// half4 main(float2 p)\nhalf4 main ( in half4 c /* input */ ) { return c; }"));
        Assert.Equal(ShaderProgramKind.Blender, SkslDeclarations.KindOf("half4 main(\n    half4 src,\n    float4 dst) { return src; }"));
    }

    [Theory]
    [InlineData("half4 main(float p) { return half4(p); }")]
    [InlineData("half4 main(float2 p, half4 c) { return c; }")]
    [InlineData("half4 shade(float2 p) { return half4(1); }")]
    public void AnUnknownSignatureOfMainThrowsFormatException(string sksl) =>
        Assert.Throws<FormatException>(() => SkslDeclarations.KindOf(sksl));

    [AvaloniaFact]
    public void LoadReadsAnAssetAndItsKind()
    {
        var asset = new Uri("avares://MonacoLabs.Presto.Avalonia.Tests/Assets/invert.sksl");

        var program = ShaderProgram.Load(asset);

        Assert.Equal(ShaderProgramKind.ColorFilter, program.Kind);
        Assert.True(ShaderSupport.CanDraw(program));
        Assert.Equal(asset, program.Asset);
        Assert.Contains("color.a - color.rgb", program.Sksl);
        Assert.Null(ShaderProgram.ColorFilter(Invert).Asset);
    }

    [Fact]
    public void AProgramThatDoesNotCompileThrowsFormatExceptionWithSkiasErrors()
    {
        var error = Assert.Throws<FormatException>(() => ShaderProgram.Shader("half4 main(float2 p) { return half4(1) }"));

        Assert.Contains("expected ';'", error.Message);
    }

    [Theory]
    [InlineData("uniform float2x2 turn; half4 main(float2 p) { return half4(turn[0], 0, 1); }")]
    [InlineData("uniform float weights[2]; half4 main(float2 p) { return half4(weights[0]); }")]
    public void AUniformOfAnUnsupportedTypeThrowsFormatException(string sksl) =>
        Assert.Throws<FormatException>(() => ShaderProgram.Shader(sksl));

    [Fact]
    public async Task AProgramCompilesOffTheUiThreadWithoutAPlatform()
    {
        var program = await Task.Run(() => ShaderProgram.Shader(Gradient), TestContext.Current.CancellationToken);

        Assert.NotNull(SkiaShaderCompiler.EffectOf(program));
    }

    [Fact]
    public void WithoutTheNativeLibraryAProgramKeepsItsDeclarationsAndDrawsNothing()
    {
        var program = WithoutTheNativeLibrary(() => ShaderProgram.Shader("uniform shader content; uniform float progress; half4 main(float2 p) { return content.eval(p) * progress; }"));
        var effect = new ShaderEffect(program);

        effect["progress"] = 0.5;

        Assert.Equal([new ShaderUniform("progress", ShaderUniformType.Float)], program.Uniforms);
        Assert.Equal<string>(["content"], program.Children);
        Assert.Equal(0.5, effect["progress"]);
        Assert.Throws<ArgumentException>(() => effect["undeclared"] = 2);
        Assert.Null(SkiaShaderCompiler.EffectOf(program));
    }

    [Fact]
    public void UniformsListTheDeclaredNamesTypesAndOrder()
    {
        var program = ShaderProgram.Shader("""
            uniform float progress;
            // uniform float ghost;
            uniform float2 center, size;
            layout(color) uniform half4 tint;
            uniform float4 rect;
            uniform half3 axis;
            uniform int count;
            uniform shader image;
            half4 main(float2 p) { return tint; }
            """);

        Assert.Equal(
        [
            new ShaderUniform("progress", ShaderUniformType.Float),
            new ShaderUniform("center", ShaderUniformType.Float2),
            new ShaderUniform("size", ShaderUniformType.Float2),
            new ShaderUniform("tint", ShaderUniformType.Color),
            new ShaderUniform("rect", ShaderUniformType.Float4),
            new ShaderUniform("axis", ShaderUniformType.Float3),
            new ShaderUniform("count", ShaderUniformType.Int),
        ], program.Uniforms);
    }

    [Fact]
    public void ChildShadersAreReadButNotListedAsUniforms()
    {
        var source = ShaderProgram.Shader("""
            uniform shader content;
            // uniform shader ghost;
            uniform float amount;
            half4 main(float2 p) { return content.eval(p) * amount; }
            """);
        var transition = ShaderProgram.Shader("uniform shader to, from; uniform float progress; half4 main(float2 p) { return mix(from.eval(p), to.eval(p), progress); }");

        Assert.Equal<string>(["content"], source.Children);
        Assert.Equal([new ShaderUniform("amount", ShaderUniformType.Float)], source.Uniforms);
        Assert.Equal<string>(["to", "from"], transition.Children);
        Assert.Equal((true, false, false, true), (source.IsSource, source.IsTransition, transition.IsSource, transition.IsTransition));
    }

    [Fact]
    public void AChildSkiaCompilesButTheTextDoesNotReadThrowsFormatException()
    {
        var error = Assert.Throws<FormatException>(() => ShaderProgram.Shader("uniform colorFilter grade; half4 main(float2 p) { return grade.eval(half4(1)); }"));

        Assert.Contains("grade", error.Message);
    }

    [Fact]
    public async Task EachProgramHasOneCompiledEffectSharedByEveryThread()
    {
        var program = ShaderProgram.Shader(Gradient);

        var effects = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => SkiaShaderCompiler.EffectOf(program))));

        Assert.NotNull(effects[0]);
        Assert.All(effects, effect => Assert.Same(SkiaShaderCompiler.EffectOf(program), effect));
        Assert.NotSame(effects[0], SkiaShaderCompiler.EffectOf(ShaderProgram.Shader(Gradient)));
    }

    [AvaloniaFact]
    public void AProviderRegisteredLaterAnswersForAProgramBuiltBefore()
    {
        var before = ShaderProgram.Shader(Gradient);
        var rejected = WithoutTheNativeLibrary(() => ShaderProgram.Shader("half4 shade(float2 p) { return half4(1); }"));
        var provider = new RenderBackendTests.PartialProvider { DrawsShaders = true };
        using var registration = RenderBackends.Register(provider);
        var after = ShaderProgram.Shader(Gradient);
        Assert.Equal([after], provider.Given);

        for (var asked = 0; asked < 2; asked++)
        {
            Assert.True(ShaderSupport.CanDraw(before));
            Assert.True(ShaderSupport.CanDraw(after));
            Assert.False(ShaderSupport.CanDraw(rejected));
        }

        Assert.Equal([after, before, rejected], provider.Given);
    }

    [AvaloniaFact]
    public void AWarmedProgramIsDrawnUnseenInTheFirstWindowsRenderPass()
    {
        var uncompiled = WithoutTheNativeLibrary(() => ShaderProgram.Shader(Gradient));
        RenderWarmUp.LayersDrawn = 0;
        RenderWarmUp.Arm(new PrestoOptions().WarmUpShaders(ShaderProgram.Shader(Gradient), ShaderProgram.ColorFilter(Invert), ShaderProgram.Blender(Mix), uncompiled));
        var window = new Window { Background = Brushes.Gray, Width = 40, Height = 40 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        using var frame = window.CaptureRenderedFrame()!;

        Assert.Equal(2, RenderWarmUp.LayersDrawn);
        using var locked = frame.Lock();
        var pixels = new byte[locked.RowBytes * locked.Size.Height];
        Marshal.Copy(locked.Address, pixels, 0, pixels.Length);
        Assert.All(pixels.Where((_, i) => i % 4 != 3), channel => Assert.Equal(Colors.Gray.R, channel));
    }
}
