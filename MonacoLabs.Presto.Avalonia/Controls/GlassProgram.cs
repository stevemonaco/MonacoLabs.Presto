using System.Collections.Immutable;
using Avalonia;
using Avalonia.Media;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Controls;

/// <summary>The built-in look of a <see cref="Glass"/>, a rounded slab whose beveled edge refracts the backdrop, and of the panels of a <see cref="GlassGroup"/> joined into one.</summary>
internal static class GlassProgram
{
    /// <summary>The panels a group joins at most, each of which costs six uniforms and a distance per pixel.</summary>
    public const int MaxPanels = 8;

    // Points are taken from a panel's center, and extent is half its size. The slab is thickness, bevel, dispersion and rim. Bending is
    // a ray from above refracted at the slab's surface (index 1.5), followed down through its thickness.
    private const string Slab = """
        uniform shader content;
        uniform float2 size;

        float distanceAt(float2 c, float2 extent, float4 radii) {
            float2 ends = c.x < 0 ? radii.xw : radii.yz;
            float radius = c.y < 0 ? ends.x : ends.y;
            float2 q = abs(c) - extent + radius;
            return min(max(q.x, q.y), 0) + length(max(q, 0)) - radius;
        }

        float2 outwardAt(float2 c, float2 extent, float4 radii) {
            return float2(
                distanceAt(c + float2(0.5, 0), extent, radii) - distanceAt(c - float2(0.5, 0), extent, radii),
                distanceAt(c + float2(0, 0.5), extent, radii) - distanceAt(c - float2(0, 0.5), extent, radii));
        }

        half4 backdropAt(float2 p) {
            return content.eval(clamp(p, float2(0.5), max(size - 0.5, float2(0.5))));
        }

        half4 slabAt(float2 p, float d, float2 outward, float4 slab, float2 light, half4 tint) {
            float thickness = slab.x;
            float bevel = slab.y;
            float dispersion = slab.z;
            float slope = 0;
            if (bevel > 0) {
                float along = clamp(1 + d / bevel, 0, 1);
                slope = thickness / bevel * along / sqrt(max(1 - along * along, 0.001));
            }
            float3 ray = refract(float3(0, 0, -1), normalize(float3(outward * slope, 1)), 1 / 1.5);
            float2 bend = ray.xy / -ray.z * thickness;

            half4 red = backdropAt(p + bend * (1 - dispersion));
            half4 green = backdropAt(p + bend);
            half4 blue = backdropAt(p + bend * (1 + dispersion));
            half4 color = half4(red.r, green.g, blue.b, max(red.a, max(green.a, blue.a)));
            color = tint + color * (1 - tint.a);

            float facing = 0.5 + 0.5 * dot(outward, light);
            half lit = half(slab.w * facing * facing * smoothstep(-1.5, 0, d));
            return half4(lit) + color * (1 - lit);
        }
        """;

    public static readonly ShaderProgram Program = ShaderProgram.Shader($$"""
        {{Slab}}
        uniform float4 radii;
        uniform float4 slab;
        uniform float2 light;
        layout(color) uniform half4 tint;

        half4 main(float2 p) {
            float2 c = p - size / 2;
            return slabAt(p, distanceAt(c, size / 2, radii), outwardAt(c, size / 2, radii), slab, light, half4(tint.rgb * tint.a, tint.a));
        }
        """);

    // One for each number of panels, with and without layers, each compiled as it is first drawn: a GPU takes seconds over all eight layered.
    private static readonly Lazy<ShaderProgram>[] s_groups = [.. Enumerable.Range(0, MaxPanels * 2).Select(i => new Lazy<ShaderProgram>(() => Group((i / 2) + 1, i % 2 == 1)))];

    /// <summary>The program that joins <paramref name="panels"/> into one shape, whose uniforms <see cref="UniformsOf(IReadOnlyList{GlassPanel}, Size, double, double)"/> gives.</summary>
    public static ShaderProgram GroupOf(IReadOnlyList<GlassPanel> panels) =>
        s_groups[((panels.Count - 1) * 2) + (panels.Any(panel => panel.Opacity != panels[0].Opacity) ? 1 : 0)].Value;

    // Each panel in turn is joined to those before it by a quadratic smooth minimum, whose share t of the new panel is also its share of
    // the look. A faded panel must join by degrees, so a layered shape is drawn once for each opacity, of the panels at least that opaque.
    private static ShaderProgram Group(int panels, bool layered)
    {
        return ShaderProgram.Shader($$"""
            {{Slab}}
            uniform float merge;
            uniform float scaling;
            {{PerPanel(i => $"""
                uniform float4 axes{i};
                uniform float4 box{i};
                uniform float4 radii{i};
                uniform float4 slab{i};
                uniform float4 light{i};
                layout(color) uniform half4 tint{i};
                """)}}

            // The outward direction in x and y, the distance in z.
            float3 ownAt(float2 p, float4 axes, float4 box, float4 radii) {
                float2 c = float2(dot(p - box.xy, axes.xy), dot(p - box.xy, axes.zw));
                float2 outward = outwardAt(c, box.zw, radii);
                return float3(axes.xy * outward.x + axes.zw * outward.y, distanceAt(c, box.zw, radii));
            }

            void join(float3 own, float4 ownSlab, float4 ownLight, half4 ownTint,
                      inout float d, inout float2 outward, inout float4 slab, inout float2 light, inout half4 tint) {
                float t = clamp(0.5 + 0.5 * (d - own.z) / merge, 0, 1);
                d = mix(d, own.z, t) - merge * t * (1 - t);
                outward = mix(outward, own.xy, t);
                slab = mix(slab, ownSlab, t);
                light = mix(light, ownLight.xy, t);
                tint = mix(tint, half4(ownTint.rgb * ownTint.a, ownTint.a), half(t));
            }

            half4 main(float2 p) {
                half4 color = half4(0);
                {{PerPanel(i => $"float3 own{i} = ownAt(p, axes{i}, box{i}, radii{i});")}}
                {{(layered ? PerPanel(Layer) : Layer(0))}}
                return color;
            }
            """);

        string Layer(int layer) => $$"""
            if (light{{layer}}.w > 0) {
                float d = 10000;
                float2 outward = float2(0);
                float4 slab = float4(0);
                float2 light = float2(0);
                half4 tint = half4(0);
                {{PerPanel(i => $"{(layered ? $"if (light{i}.z >= light{layer}.z) " : "")}join(own{i}, slab{i}, light{i}, tint{i}, d, outward, slab, light, tint);")}}
                float cover = clamp(0.5 - d * scaling, 0, 1);
                if (cover > 0) color += slabAt(p, d, outward, slab, light, tint) * half(cover * light{{layer}}.w);
            }
            """;

        string PerPanel(Func<int, string> line) => string.Join('\n', Enumerable.Range(0, panels).Select(line));
    }

    /// <summary>The program's uniforms for <paramref name="glass"/> filling <paramref name="shape"/>, in declaration order.</summary>
    public static ImmutableArray<float> UniformsOf(Glass glass, RoundedRect shape)
    {
        var light = LightOf(glass);
        return [(float)shape.Rect.Width, (float)shape.Rect.Height, .. RadiiAndSlab(glass, shape, 1), (float)light.X, (float)light.Y, .. TintOf(glass)];
    }

    /// <summary>The uniforms of <see cref="GroupOf"/>'s program for the same panels, in declaration order, over a group of <paramref name="size"/>.</summary>
    public static ImmutableArray<float> UniformsOf(IReadOnlyList<GlassPanel> panels, Size size, double mergeDistance, double scaling)
    {
        const int Shared = 4, Each = 24;
        var uniforms = new List<float>(Shared + (panels.Count * Each))
        {
            (float)size.Width, (float)size.Height, (float)Math.Max(mergeDistance, .001), (float)scaling,
        };
        for (var i = 0; i < panels.Count; i++)
        {
            var (glass, shape, place, opacity) = panels[i];
            var (across, down) = (new Vector(place.M11, place.M12), new Vector(place.M21, place.M22));
            var (scaleX, scaleY) = (across.Length, down.Length);
            (across, down) = (across / scaleX, down / scaleY);
            var center = place.Transform(shape.Rect.Center);
            var drawn = new RoundedRect(new Rect(0, 0, shape.Rect.Width * scaleX, shape.Rect.Height * scaleY),
                shape.RadiiTopLeft, shape.RadiiTopRight, shape.RadiiBottomRight, shape.RadiiBottomLeft);
            var light = LightOf(glass);
            light = (across * light.X) + (down * light.Y);
            var below = 0d;
            var first = true;
            for (var other = 0; other < panels.Count; other++)
            {
                if (panels[other].Opacity < opacity)
                    below = Math.Max(below, panels[other].Opacity);
                first &= other >= i || panels[other].Opacity != opacity;
            }
            uniforms.AddRange([(float)across.X, (float)across.Y, (float)down.X, (float)down.Y]);
            uniforms.AddRange([(float)center.X, (float)center.Y, (float)drawn.Rect.Width / 2, (float)drawn.Rect.Height / 2]);
            uniforms.AddRange(RadiiAndSlab(glass, drawn, Math.Sqrt(scaleX * scaleY)));
            uniforms.AddRange([(float)light.X, (float)light.Y, (float)opacity, first ? (float)(opacity - below) : 0]);
            uniforms.AddRange(TintOf(glass));
        }
        return [.. uniforms];
    }

    // Lengths of the glass are scaled as the shape already is.
    private static ReadOnlySpan<float> RadiiAndSlab(Glass glass, RoundedRect shape, double scale)
    {
        var (width, height) = (shape.Rect.Width, shape.Rect.Height);
        var (topLeft, topRight) = (Math.Max(0, shape.RadiiTopLeft.X) * scale, Math.Max(0, shape.RadiiTopRight.X) * scale);
        var (bottomRight, bottomLeft) = (Math.Max(0, shape.RadiiBottomRight.X) * scale, Math.Max(0, shape.RadiiBottomLeft.X) * scale);
        // Radii too large for a side shrink together, as the drawn outline's do.
        var fit = Math.Min(1, Math.Min(width / Math.Max(topLeft + topRight, bottomLeft + bottomRight), height / Math.Max(topLeft + bottomLeft, topRight + bottomRight)));
        return new[]
        {
            (float)(topLeft * fit), (float)(topRight * fit), (float)(bottomRight * fit), (float)(bottomLeft * fit),
            (float)(glass.Thickness * scale),
            (float)Math.Min(glass.Bevel * scale, Math.Min(width, height) / 2),
            (float)glass.Dispersion,
            (float)glass.Rim,
        };
    }

    private static Vector LightOf(Glass glass)
    {
        var (sin, cos) = Math.SinCos(glass.LightAngle * Math.PI / 180);
        return new(cos, sin);
    }

    private static ReadOnlySpan<float> TintOf(Glass glass) =>
        new[] { glass.Tint.R / 255f, glass.Tint.G / 255f, glass.Tint.B / 255f, glass.Tint.A / 255f };
}
