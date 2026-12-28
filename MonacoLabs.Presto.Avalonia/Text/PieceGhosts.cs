using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using MonacoLabs.Presto.Controls;

namespace MonacoLabs.Presto.Text;

/// <summary>
/// The ghosts a leaving <see cref="TextBlock"/> or <see cref="AnimatedText"/> with <see cref="TextReveal.PiecesProperty"/> exits as: one snapshot per
/// piece, tagged with its line so <see cref="TextSplitter.StaggerByLine"/> and <see cref="TextSplitter.LineHeightOf(Control)"/> work on it.
/// </summary>
internal static class PieceGhosts
{
    /// <summary>The most ghosts one text leaves as; more pieces coarsen chars to words to lines, then to one whole ghost.</summary>
    internal static int Max = 256;

    /// <summary>
    /// Snapshots the pieces of <paramref name="text"/>, a block split for the call unless it is still split, into a canvas at
    /// its origin; null when every level has more pieces than <see cref="Max"/>.
    /// </summary>
    /// <returns>The canvas and the ghosts in reading order, which the exit animates.</returns>
    public static (Canvas Frame, Image[] Ghosts)? Snapshot(Control text, TextPieces pieces, double scaling)
    {
        var mask = TextReveal.GetMask(text);
        if (text is AnimatedText glyphs)
        {
            return Place(text, [glyphs.Glyphs, glyphs.Words, glyphs.Lines], pieces, mask,
                piece => (Snapshot(piece, scaling), piece.Slot.Position, piece.LineIndex, piece.IndexInLine, TextSplitter.LineHeightOf(piece)));
        }

        var block = (TextBlock)text;
        var split = TextSplitter.Of(block);
        var fresh = split is null;
        split ??= Split(block, pieces);
        try
        {
            return Place(text, [split.Chars, split.Words, split.Lines], pieces, mask, piece =>
                (Snapshots.Snapshot(piece, scaling), split.SlotOf(piece).Position, TextSplitter.GetLineIndex(piece), piece.GetValue(TextSplitter.IndexInLineProperty), split.LineHeight));
        }
        finally
        {
            if (fresh)
                split.Revert();
        }
    }

    private static (Canvas Frame, Image[] Ghosts)? Place<T>(
        Control text, IReadOnlyList<T>[] levels, TextPieces pieces, bool mask, Func<T, (Image Ghost, Point At, int Line, int IndexInLine, double LineHeight)> snapshot)
    {
        var level = Array.FindIndex(levels, (int)TextPieces.Chars - (int)pieces, list => list.Count > 0 && list.Count <= Max);
        if (level < 0)
            return null;

        // The slots are left to right, and a right-to-left host mirrors the frame about its own width.
        var frame = new Canvas { Width = text.Bounds.Width, FlowDirection = FlowDirection.LeftToRight };
        var ghosts = new Image[levels[level].Count];
        for (var i = 0; i < ghosts.Length; i++)
        {
            (var ghost, var at, var line, var indexInLine, var lineHeight) = snapshot(levels[level][i]);
            ghosts[i] = ghost;
            ghost.SetValue(TextSplitter.LineIndexProperty, line);
            ghost.SetValue(TextSplitter.IndexInLineProperty, indexInLine);
            ghost.SetValue(TextSplitter.LineHeightProperty, lineHeight);
            Control placed = mask ? new Canvas { Width = ghost.Width, Height = ghost.Height, ClipToBounds = true, Children = { ghost } } : ghost;
            Canvas.SetLeft(placed, at.X);
            Canvas.SetTop(placed, at.Y);
            frame.Children.Add(placed);
        }
        return (frame, ghosts);
    }

    private static Image Snapshot(GlyphPiece piece, double scaling)
    {
        piece.Sync();
        var snapshot = VisualSnapshot.Render(piece.Slot.Size, scaling, bitmap =>
        {
            using var context = bitmap.CreateDrawingContext();
            using (context.PushTransform(Matrix.CreateTranslation(-piece.Slot.Position)))
                piece.DrawStill(context);
        });
        return Snapshots.ImageOf(snapshot, scaling, piece.Transform);
    }

    /// <summary>Splits <paramref name="block"/> into lines and <paramref name="pieces"/> outside the current scope, for a caller that reverts it at once.</summary>
    internal static TextSplitter Split(TextBlock block, TextPieces pieces)
    {
        // Reverted by the caller, so neither it nor its resize timer belongs to the scope the caller runs in.
        var scope = Engine.Current.CurrentScope;
        Engine.Current.CurrentScope = null;
        TextSplitter split;
        try
        {
            split = new TextSplitter(block, new SplitTextParams
            {
                Lines = new(),
                Words = pieces == TextPieces.Lines ? null : new(),
                Chars = pieces == TextPieces.Chars ? new() : null,
            });
        }
        finally
        {
            Engine.Current.CurrentScope = scope;
        }
        return split;
    }
}
