using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using MonacoLabs.Presto.Targets;

namespace MonacoLabs.Presto.Shaders;

/// <summary>
/// A <see cref="ShaderProgram"/> and the values of its uniforms, set by name and animated by name: <c>float</c> and <c>int</c>
/// uniforms as numbers, <c>float2</c> as a <see cref="Point"/> and <c>layout(color)</c> as a <see cref="Color"/>.
/// </summary>
public sealed class ShaderEffect : IMemberTarget
{
    private static readonly ConditionalWeakTable<ShaderProgram, Dictionary<string, IPropertyAccessor>> s_members = new();

    private readonly Dictionary<string, float[]> _values = [];
    private readonly Dictionary<string, IPropertyAccessor> _members;
    private ImmutableArray<float> _snapshot;

    /// <summary>An effect over <paramref name="program"/> with every uniform at 0.</summary>
    public ShaderEffect(ShaderProgram program)
    {
        Program = program;
        foreach (var uniform in program.Uniforms)
            _values[uniform.Name] = new float[uniform.Components];
        _members = s_members.GetValue(program, MembersOf);
    }

    /// <summary>The program the values are for.</summary>
    public ShaderProgram Program { get; }

    /// <summary>Raised once per value set, so a host can redraw.</summary>
    public event Action<ShaderEffect>? Changed;

    /// <summary>What a source program's <c>content</c> gives past the source's edges; <see cref="ShaderTileMode.Clamp"/> by default.</summary>
    public ShaderTileMode TileMode
    {
        get;
        set
        {
            if (field == value)
                return;
            field = value;
            _snapshot = default;
            Changed?.Invoke(this);
        }
    }

    /// <summary>The value of the <c>float</c> or <c>int</c> uniform <paramref name="name"/>.</summary>
    /// <exception cref="ArgumentException">The program declares no such uniform of one component.</exception>
    public double this[string name]
    {
        get => Read(name, 1)[0];
        set => Set(name, value);
    }

    /// <summary>Sets a <c>float</c> or <c>int</c> uniform; an <c>int</c> draws rounded.</summary>
    /// <exception cref="ArgumentException">The program is compiled and declares no such uniform of that type.</exception>
    public void Set(string name, double value) => Set(name, [(float)value]);

    /// <summary>Sets a <c>float2</c> uniform.</summary>
    /// <exception cref="ArgumentException">The program is compiled and declares no such uniform of that type.</exception>
    public void Set(string name, Point value) => Set(name, [(float)value.X, (float)value.Y]);

    /// <inheritdoc cref="Set(string, Point)"/>
    public void Set(string name, Vector value) => Set(name, [(float)value.X, (float)value.Y]);

    /// <summary>Sets a <c>layout(color)</c> or <c>float4</c> uniform to the color's unpremultiplied channels, each 0 to 1.</summary>
    /// <exception cref="ArgumentException">The program is compiled and declares no such uniform of that type.</exception>
    public void Set(string name, Color value) => Set(name, [value.R / 255f, value.G / 255f, value.B / 255f, value.A / 255f]);

    /// <summary>Sets a uniform of as many components as <paramref name="value"/> has, such as a <c>float3</c>.</summary>
    /// <exception cref="ArgumentException">The program is compiled and declares no such uniform of that many components.</exception>
    public void Set(string name, params ReadOnlySpan<float> value)
    {
        if (!_values.TryGetValue(name, out var slot) || slot.Length != value.Length)
        {
            if (Program.IsCompiled)
                throw Undeclared(name, value.Length);
            _values[name] = slot = new float[value.Length];
        }
        value.CopyTo(slot);
        _snapshot = default;
        Changed?.Invoke(this);
    }

    IReadOnlyDictionary<string, IPropertyAccessor> IMemberTarget.Members => _members;

    /// <summary>Sets a uniform as <see cref="Set(string, ReadOnlySpan{float})"/> does, unless it already holds <paramref name="value"/>, so its snapshot survives.</summary>
    internal void Update(string name, params ReadOnlySpan<float> value)
    {
        if (_values.TryGetValue(name, out var slot) && value.SequenceEqual(slot))
            return;
        Set(name, value);
    }

    /// <summary>Throws as <see cref="Set(string, ReadOnlySpan{float})"/> would for a value of <paramref name="components"/> components.</summary>
    internal void Validate(string name, int components)
    {
        if (Program.IsCompiled && (!_values.TryGetValue(name, out var slot) || slot.Length != components))
            throw Undeclared(name, components);
    }

    /// <summary>The values of the program's uniforms, in declaration order and as many floats as each has components, as they stand now.</summary>
    internal ImmutableArray<float> Snapshot
    {
        get
        {
            if (!_snapshot.IsDefault)
                return _snapshot;
            var uniforms = Program.Uniforms;
            var length = 0;
            for (var i = 0; i < uniforms.Count; i++)
                length += _values[uniforms[i].Name].Length;
            var values = new float[length];
            var at = 0;
            for (var i = 0; i < uniforms.Count; i++)
            {
                var slot = _values[uniforms[i].Name];
                slot.CopyTo(values, at);
                at += slot.Length;
            }
            return _snapshot = ImmutableCollectionsMarshal.AsImmutableArray(values);
        }
    }

    /// <summary>A copy of <see cref="Snapshot"/> with each declared uniform that <paramref name="overrides"/> names, by name and type, set to its value, so a host's values never change the effect.</summary>
    internal ImmutableArray<float> SnapshotWith(params ReadOnlySpan<(string Name, ShaderUniformType Type, float X, float Y)> overrides)
    {
        var values = Snapshot.ToArray();
        var at = 0;
        foreach (var uniform in Program.Uniforms)
        {
            foreach (var (name, type, x, y) in overrides)
            {
                if (uniform.Name != name || uniform.Type != type)
                    continue;
                values[at] = x;
                if (uniform.Components > 1)
                    values[at + 1] = y;
            }
            at += uniform.Components;
        }
        return ImmutableCollectionsMarshal.AsImmutableArray(values);
    }

    /// <summary>Takes every value from <paramref name="snapshot"/>, the <see cref="Snapshot"/> of an effect over the same compiled program, without raising <see cref="Changed"/>.</summary>
    internal void Apply(ImmutableArray<float> snapshot)
    {
        var offset = 0;
        foreach (var uniform in Program.Uniforms)
        {
            var slot = _values[uniform.Name];
            snapshot.AsSpan(offset, slot.Length).CopyTo(slot);
            offset += slot.Length;
        }
        _snapshot = snapshot;
    }

    private float[] Read(string name, int components) =>
        _values.TryGetValue(name, out var slot) && slot.Length == components ? slot : throw Undeclared(name, components);

    private Point PointOf(string name)
    {
        var p = Read(name, 2);
        return new(p[0], p[1]);
    }

    private Color ColorOf(string name)
    {
        var c = Read(name, 4);
        return Color.FromArgb(Channel(c[3]), Channel(c[0]), Channel(c[1]), Channel(c[2]));
    }

    private static byte Channel(float value) => (byte)Math.Clamp(MathF.Round(value * 255), 0, 255);

    private ArgumentException Undeclared(string name, int components) => new(
        $"The program has no uniform '{name}' of {components} component(s); it declares {string.Join(", ", Program.Uniforms.Select(u => $"{u.Type} {u.Name}"))}.",
        nameof(name));

    private static Dictionary<string, IPropertyAccessor> MembersOf(ShaderProgram program)
    {
        var members = new Dictionary<string, IPropertyAccessor>();
        foreach (var uniform in program.Uniforms)
        {
            var name = uniform.Name;
            IPropertyAccessor? member = uniform.Type switch
            {
                ShaderUniformType.Float => ObjectTargetAdapter.MemberAccessor.Of<ShaderEffect, double>(effect => effect[name], (effect, value) => effect[name] = value),
                ShaderUniformType.Int => ObjectTargetAdapter.MemberAccessor.Of<ShaderEffect, int>(effect => (int)Math.Round(effect[name]), (effect, value) => effect[name] = value),
                ShaderUniformType.Float2 => ObjectTargetAdapter.MemberAccessor.Of<ShaderEffect, Point>(effect => effect.PointOf(name), (effect, value) => effect.Set(name, value)),
                ShaderUniformType.Color => ObjectTargetAdapter.MemberAccessor.Of<ShaderEffect, Color>(effect => effect.ColorOf(name), (effect, value) => effect.Set(name, value)),
                _ => null,
            };
            if (member != null)
                members[name] = member;
        }
        return members;
    }
}
