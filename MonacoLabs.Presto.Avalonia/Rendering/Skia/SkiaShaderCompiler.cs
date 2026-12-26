using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using MonacoLabs.Presto.Shaders;
using SkiaSharp;

namespace MonacoLabs.Presto.Rendering.Skia;

/// <summary>Compiles each <see cref="ShaderProgram"/> into one Skia runtime effect, held for as long as the program lives and shared by every thread.</summary>
internal static class SkiaShaderCompiler
{
    private static readonly ConditionalWeakTable<ShaderProgram, SKRuntimeEffect> s_effects = new();

    /// <summary>Makes <see cref="Compile"/> act as if the native library could not load.</summary>
    internal static bool SimulateMissingLibrary { get; set; }

    private static readonly Lazy<bool> s_libraryLoads = new(static () =>
    {
        try
        {
            using var effect = SKRuntimeEffect.CreateShader("half4 main(float2 p) { return half4(0); }", out _);
            return effect is not null;
        }
        catch (Exception e) when (e is DllNotFoundException or TypeInitializationException or EntryPointNotFoundException)
        {
            return false;
        }
    });

    /// <summary>Whether the native library loads, so programs compile.</summary>
    public static bool LibraryLoads => !SimulateMissingLibrary && s_libraryLoads.Value;

    /// <summary>Compiles <paramref name="program"/> into the cache, or returns false when the native library cannot load.</summary>
    /// <exception cref="FormatException">Skia rejects the program, or compiles other uniforms or children than its text declares.</exception>
    public static bool Compile(ShaderProgram program)
    {
        SKRuntimeEffect? effect;
        string errors;
        try
        {
            if (SimulateMissingLibrary)
                throw new DllNotFoundException();
            effect = program.Kind switch
            {
                ShaderProgramKind.Shader => SKRuntimeEffect.CreateShader(program.Source, out errors),
                ShaderProgramKind.ColorFilter => SKRuntimeEffect.CreateColorFilter(program.Source, out errors),
                _ => SKRuntimeEffect.CreateBlender(program.Source, out errors),
            };
        }
        catch (Exception e) when (e is DllNotFoundException or TypeInitializationException or EntryPointNotFoundException)
        {
            return false;
        }
        if (effect is null)
            throw new FormatException($"The SkSL program does not compile: {errors}");
        var declared = program.Uniforms.Select(uniform => uniform.Name);
        if (!effect.Uniforms.SequenceEqual(declared))
        {
            effect.Dispose();
            throw new FormatException($"The SkSL program's uniforms read as {string.Join(", ", declared)}, but Skia compiled {string.Join(", ", effect.Uniforms)}.");
        }
        if (!effect.Children.SequenceEqual(program.Children))
        {
            effect.Dispose();
            throw new FormatException($"The SkSL program's child shaders read as {string.Join(", ", program.Children)}, but Skia compiled {string.Join(", ", effect.Children)}.");
        }
        s_effects.Add(program, effect);
        return true;
    }

    /// <summary>The effect <paramref name="program"/> compiled to, or null when it is uncompiled.</summary>
    public static SKRuntimeEffect? EffectOf(ShaderProgram program) => s_effects.TryGetValue(program, out var effect) ? effect : null;

    /// <summary>Sets every uniform of <paramref name="uniforms"/> from <paramref name="values"/>, laid out as <see cref="ShaderEffect.Snapshot"/> is.</summary>
    public static SKRuntimeEffectUniforms Write(SKRuntimeEffectUniforms uniforms, ShaderProgram program, ImmutableArray<float> values)
    {
        var at = 0;
        for (var i = 0; i < program.Uniforms.Count; i++)
        {
            var uniform = program.Uniforms[i];
            var value = values.AsSpan(at, uniform.Components);
            if (uniform.Type == ShaderUniformType.Float)
                uniforms.Add(uniform.Name, value[0]);
            else if (uniform.Type == ShaderUniformType.Int)
                uniforms.Add(uniform.Name, (int)MathF.Round(value[0]));
            else
                uniforms.Add(uniform.Name, value);
            at += uniform.Components;
        }
        return uniforms;
    }
}
