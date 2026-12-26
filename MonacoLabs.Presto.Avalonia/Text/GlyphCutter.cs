using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using MonacoLabs.Presto.Controls;

namespace MonacoLabs.Presto.Text;

/// <summary>Cuts a laid-out text into the glyphs, words and lines of an <see cref="AnimatedText"/>.</summary>
internal static class GlyphCutter
{
    /// <param name="owner">The control the pieces belong to.</param>
    /// <param name="text">The text <paramref name="layout"/> lays out.</param>
    /// <param name="layout">The layout, whose shaped runs are copied from, so it may be disposed.</param>
    /// <param name="origin">Where the control draws the layout.</param>
    public static (List<GlyphPiece> Glyphs, List<GlyphPiece> Words, List<GlyphPiece> Lines) Cut(
        AnimatedText owner, string text, TextLayout layout, Point origin)
    {
        List<GlyphPiece> glyphs = [], words = [], lines = [];
        var clusters = new List<Cluster>();
        var top = origin.Y;
        foreach (var line in layout.TextLines)
        {
            var (firstGlyph, firstWord) = (glyphs.Count, words.Count);
            var first = Math.Min(line.FirstTextSourceIndex, text.Length);
            var last = Math.Min(first + line.Length, text.Length);
            clusters.Clear();
            AddClusters(line, new Point(origin.X, top), clusters);
            clusters.Sort((a, b) => a.Start.CompareTo(b.Start));

            for (var i = 0; i < clusters.Count; i++)
            {
                if (IsSpace(i))
                    continue;
                var start = clusters[i].Start;
                var slot = clusters[i].Slot;
                var wordStart = glyphs.Count;
                for (; i < clusters.Count && !IsSpace(i); i++)
                {
                    var cluster = clusters[i];
                    slot = slot.Union(cluster.Slot);
                    glyphs.Add(new GlyphPiece(owner, glyphs.Count, words.Count, lines.Count, glyphs.Count - firstGlyph, text[cluster.Start..End(i)], cluster.Slot, [])
                    {
                        Drawing = cluster.Draw(),
                    });
                }
                words.Add(new GlyphPiece(owner, words.Count, words.Count, lines.Count, words.Count - firstWord, text[start..End(i - 1)], slot, [.. glyphs[wordStart..]]));
            }

            lines.Add(new GlyphPiece(owner, lines.Count, firstWord, lines.Count, 0, text[first..last].TrimEnd(),
                new Rect(origin.X + line.Start, top, line.Width, line.Height), [.. words[firstWord..]]));
            top += line.Height;

            int End(int i) => i + 1 < clusters.Count ? clusters[i + 1].Start : last;
            bool IsSpace(int i) => text.AsSpan(clusters[i].Start..End(i)).IsWhiteSpace();
        }
        return (glyphs, words, lines);
    }

    private static void AddClusters(TextLine line, Point origin, List<Cluster> clusters)
    {
        // Runs are in visual order, so where each starts in the text comes from the line's bounds.
        var bounds = line.GetTextBounds(line.FirstTextSourceIndex, line.Length).SelectMany(bounds => bounds.TextRunBounds).ToList();
        var left = origin.X + line.Start;
        foreach (var run in line.TextRuns)
        {
            if (run is ShapedTextRun { GlyphRun: { GlyphInfos.Count: > 0 } glyphs } shaped)
            {
                var start = bounds.Find(each => each.TextRun == run)!.TextSourceCharacterIndex - glyphs.Metrics.FirstCluster;
                var runOrigin = new Point(left, origin.Y + line.Baseline - shaped.Baseline);
                var x = 0d;
                for (var i = 0; i < glyphs.GlyphInfos.Count;)
                {
                    var cluster = glyphs.GlyphInfos[i].GlyphCluster;
                    var (from, width) = (i, 0d);
                    for (; i < glyphs.GlyphInfos.Count && glyphs.GlyphInfos[i].GlyphCluster == cluster; i++)
                        width += glyphs.GlyphInfos[i].GlyphAdvance;
                    clusters.Add(new Cluster(start + cluster, new Rect(left + x, origin.Y, width, line.Height), glyphs, from, i, x, runOrigin));
                    x += width;
                }
            }
            if (run is DrawableTextRun drawable)
                left += drawable.Size.Width;
        }
    }

    private readonly record struct Cluster(int Start, Rect Slot, GlyphRun Glyphs, int From, int To, double X, Point Origin)
    {
        public GlyphDrawing Draw()
        {
            var infos = new GlyphInfo[To - From];
            for (var i = 0; i < infos.Length; i++)
                infos[i] = Glyphs.GlyphInfos[From + i];
            var run = new GlyphRun(Glyphs.GlyphTypeface, Glyphs.FontRenderingEmSize, default, infos,
                Glyphs.BaselineOrigin + new Point(X, 0), Glyphs.BiDiLevel);
            return new GlyphDrawing(run, run.TryCreateImmutableGlyphRunReference()!, Origin, run.InkBounds, Glyphs.InkBounds);
        }
    }
}
