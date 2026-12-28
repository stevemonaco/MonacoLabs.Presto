using Avalonia.Media.TextFormatting;

namespace MonacoLabs.Presto.Text;

/// <summary>Where the shaped runs of a line sit, on screen and in the text.</summary>
internal static class ShapedRuns
{
    /// <summary>
    /// The runs of <paramref name="line"/> that hold glyphs, from left to right: a glyph's cluster plus <c>Offset</c> is its
    /// index in the text, and <c>Left</c> is where the run starts in the layout.
    /// </summary>
    public static IEnumerable<(ShapedTextRun Run, int Offset, double Left)> Of(TextLine line)
    {
        // Runs are in visual order, so where each starts in the text comes from the line's bounds.
        var bounds = line.GetTextBounds(line.FirstTextSourceIndex, line.Length).SelectMany(bounds => bounds.TextRunBounds).ToList();
        var left = line.Start;
        foreach (var run in line.TextRuns)
        {
            if (run is ShapedTextRun { GlyphRun: { GlyphInfos.Count: > 0 } glyphs } shaped)
                yield return (shaped, bounds.Find(each => each.TextRun == run)!.TextSourceCharacterIndex - glyphs.Metrics.FirstCluster, left);
            if (run is DrawableTextRun drawable)
                left += drawable.Size.Width;
        }
    }
}
