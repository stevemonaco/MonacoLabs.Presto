using System.Numerics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Platform;
using SkiaSharp;

namespace MonacoLabs.Presto.Rendering.Skia;

/// <summary>Reads glyph and geometry outlines through SkiaSharp, since an Avalonia <see cref="Geometry"/> cannot enumerate its figures.</summary>
internal static class SkiaOutlineReader
{
    private static readonly ConditionalWeakTable<GlyphTypeface, SKTypeface?> s_faces = new();
    private static readonly uint[] s_colorTables = [Tag("COLR"), Tag("CBDT"), Tag("sbix"), Tag("SVG ")];

    /// <summary>Whether Skia built <paramref name="geometry"/>.</summary>
    public static bool CanRead(Geometry geometry) => PlatformImpl(geometry) is { } impl && IsSkia(impl);

    /// <inheritdoc cref="IRenderBackend.ReadOutline(Geometry)"/>
    public static OutlineSegment[]? Read(Geometry geometry) => PathOf(geometry) is { } path ? Segments(path) : null;

    /// <inheritdoc cref="IRenderBackend.ReadOutline(TextLayout, int, int)"/>
    public static OutlineSegment[] Read(TextLayout layout, int start, int length)
    {
        using var path = new SKPath();
        var top = 0d;
        foreach (var line in layout.TextLines)
        {
            var x = line.Start;
            var index = line.FirstTextSourceIndex;
            foreach (var run in line.TextRuns)
            {
                if (run is ShapedTextRun { GlyphRun: var glyphs } && Face(DefaultInstance(glyphs.GlyphTypeface)) is { } face)
                {
                    // Clusters count from the run's shaping, not the layout's text, and RTL runs list them in reverse.
                    var firstCluster = int.MaxValue;
                    foreach (var glyph in glyphs.GlyphInfos)
                        firstCluster = Math.Min(firstCluster, glyph.GlyphCluster);
                    var from = start - index + firstCluster;
                    var simulations = SkiaSimulations(glyphs.GlyphTypeface);
                    // As Avalonia.Skia simulates bold and oblique.
                    using var font = new SKFont(face, (float)glyphs.FontRenderingEmSize)
                    {
                        Embolden = simulations.HasFlag(FontSimulations.Bold),
                        SkewX = simulations.HasFlag(FontSimulations.Oblique) ? -0.3f : 0,
                    };
                    var instance = !ReferenceEquals(DefaultInstance(glyphs.GlyphTypeface), glyphs.GlyphTypeface);
                    var scale = (float)(glyphs.FontRenderingEmSize / glyphs.GlyphTypeface.Metrics.DesignEmHeight);
                    var advance = x;
                    foreach (var glyph in glyphs.GlyphInfos)
                    {
                        if (glyph.GlyphCluster >= from && glyph.GlyphCluster < from + length && glyph.GlyphIndex != 0)
                        {
                            var originX = (float)(advance + glyph.GlyphOffset.X);
                            var originY = (float)(top + line.Baseline + glyph.GlyphOffset.Y);
                            if (instance && InstanceOutline(glyphs.GlyphTypeface, glyph.GlyphIndex) is { } designed)
                            {
                                // In design units with y up, as Avalonia reads the glyf outline at the instance's coordinates.
                                var place = SKMatrix.CreateScale(scale, -scale).PostConcat(SKMatrix.CreateSkew(font.SkewX, 0)).PostConcat(SKMatrix.CreateTranslation(originX, originY));
                                path.AddPath(designed, in place);
                            }
                            else if (font.GetGlyphPath(glyph.GlyphIndex) is { } outline)
                            {
                                using (outline)
                                    path.AddPath(outline, originX, originY);
                            }
                        }
                        advance += glyph.GlyphAdvance;
                    }
                }
                if (run is DrawableTextRun drawable)
                    x += drawable.Size.Width;
                index += run.Length;
            }
            top += line.Height;
        }
        return Segments(path);
    }

    private static OutlineSegment[] Segments(SKPath path)
    {
        var segments = new List<OutlineSegment>();
        var p = new SKPoint[4];
        using var iterator = path.CreateRawIterator();
        SKPathVerb verb;
        while ((verb = iterator.Next(p)) != SKPathVerb.Done)
        {
            segments.Add(verb switch
            {
                SKPathVerb.Move => new(OutlineVerb.Move, Points(1)),
                SKPathVerb.Line => new(OutlineVerb.Line, Points(2)),
                SKPathVerb.Quad => new(OutlineVerb.Quad, Points(3)),
                SKPathVerb.Conic => new(OutlineVerb.Conic, Points(3), iterator.ConicWeight()),
                SKPathVerb.Cubic => new(OutlineVerb.Cubic, Points(4)),
                _ => new(OutlineVerb.Close, []),
            });
        }
        return [.. segments];

        Vector2[] Points(int count) => Array.ConvertAll(p[..count], point => new Vector2(point.X, point.Y));
    }

    /// <summary>The path Avalonia.Skia keeps for <paramref name="geometry"/>, owned by the geometry, or null when Skia did not build it.</summary>
    internal static SKPath? PathOf(Geometry geometry) => PlatformImpl(geometry) is { } impl ? PathOf(impl) : null;

    internal static SKPath? PathOf(IGeometryImpl impl) => IsSkia(impl) ? FillPath(impl) : null;

    // A Geometry hides its figures; Avalonia.Skia keeps them on its internal implementation as an SKPath.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_PlatformImpl")]
    private static extern IGeometryImpl? PlatformImpl(Geometry geometry);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_FillPath")]
    private static extern SKPath? FillPath([UnsafeAccessorType("Avalonia.Skia.GeometryImpl, Avalonia.Skia")] object geometry);

    private static SKTypeface? Face(GlyphTypeface glyphTypeface) => s_faces.GetValue(glyphTypeface, Load);

    // The font data, and Skia's typeface over it, hold only the default instance, which every variation clone hands back.
    private static GlyphTypeface DefaultInstance(GlyphTypeface glyphTypeface) => glyphTypeface.WithVariations(null);

    private static SKPath? InstanceOutline(GlyphTypeface glyphTypeface, ushort glyph) =>
        glyphTypeface.GetGlyphOutline(glyph) is { } geometry ? PathOf(geometry) : null;

    // DirectWrite and fontconfig can embolden or slant inside the typeface they match; Skia adds only what they did not.
    private static FontSimulations SkiaSimulations(GlyphTypeface glyphTypeface) =>
        glyphTypeface.FontSimulations & ~PlatformSimulations(glyphTypeface.PlatformTypeface);

    private static FontSimulations PlatformSimulations(IPlatformTypeface platform) =>
        IsSkia(platform) ? PlatformSimulationsOf(platform) : FontSimulations.None;

    private static bool IsSkia(object platform) => platform.GetType().Assembly == typeof(SkiaOptions).Assembly;

    private static SKTypeface? Load(GlyphTypeface glyphTypeface)
    {
        var platform = glyphTypeface.PlatformTypeface;
        // The font data holds the face as designed, without the simulations the platform applied inside its typeface.
        if (PlatformSimulations(platform) != FontSimulations.None)
        {
            var simulated = SkiaTypefaceOf(platform);
            return simulated.GetTableTags().Any(s_colorTables.Contains) ? null : simulated;
        }
        if (!platform.TryGetStream(out var stream))
            return null;
        using var data = SKData.Create(stream);
        stream.Dispose();
        // A collection's stream holds every face; take the one named like the typeface.
        SKTypeface? first = null;
        for (var i = 0; SKTypeface.FromData(data, i) is { } face; i++)
        {
            if (face.FamilyName == glyphTypeface.FamilyName)
            {
                first?.Dispose();
                first = face;
                break;
            }
            if (first == null)
                first = face;
            else
                face.Dispose();
        }
        if (first == null || !first.GetTableTags().Any(s_colorTables.Contains))
            return first;
        first.Dispose();
        return null;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_SKTypeface")]
    private static extern SKTypeface SkiaTypefaceOf([UnsafeAccessorType("Avalonia.Skia.SkiaTypeface, Avalonia.Skia")] object typeface);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_PlatformSimulations")]
    private static extern FontSimulations PlatformSimulationsOf([UnsafeAccessorType("Avalonia.Skia.SkiaTypeface, Avalonia.Skia")] object typeface);

    private static uint Tag(string tag) => (uint)(tag[0] << 24 | tag[1] << 16 | tag[2] << 8 | tag[3]);
}
