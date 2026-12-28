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
            // Without the library, an SKObject that fails to build throws again in its finalizer, which ends the process.
            return SkiaSharpVersion.CheckNativeLibraryCompatible(throwIfIncompatible: false);
        }
        catch (Exception e) when (e is DllNotFoundException or TypeInitializationException or EntryPointNotFoundException)
        {
            return false;
        }
    });

    /// <summary>Whether the native library loads, so programs compile.</summary>
    public static bool LibraryLoads => !SimulateMissingLibrary && s_libraryLoads.Value;

    /// <summary>Compiles <paramref name="sksl"/>, the text of <paramref name="program"/>, into the cache, or does nothing when the native library cannot load.</summary>
    /// <exception cref="FormatException">Skia rejects the program, or compiles other uniforms or children than its text declares.</exception>
    public static void Compile(ShaderProgram program, string sksl)
    {
        if (!LibraryLoads)
            return;
        string errors;
        var effect = program.Kind switch
        {
            ShaderProgramKind.Shader => SKRuntimeEffect.CreateShader(sksl, out errors),
            ShaderProgramKind.ColorFilter => SKRuntimeEffect.CreateColorFilter(sksl, out errors),
            _ => SKRuntimeEffect.CreateBlender(sksl, out errors),
        };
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
    }

    /// <summary>The effect <paramref name="program"/> compiled to, or null when it did not compile.</summary>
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
