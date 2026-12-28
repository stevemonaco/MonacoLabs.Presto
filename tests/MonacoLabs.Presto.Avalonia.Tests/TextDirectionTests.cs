using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.Tests;

/// <summary>Covers splits of right-to-left blocks and lines of mixed scripts against the unsplit <see cref="TextBlock"/>.</summary>
public sealed class TextDirectionTests : CompositorTestBase
{
    // Clipping at the bounds would cut ink that the split, which does not clip, still shows.
    private static TextBlock Shown(string text, FlowDirection direction = FlowDirection.RightToLeft, TextAlignment alignment = TextAlignment.Start, FontFamily? font = null)
    {
        var block = new TextBlock
        {
            Text = text, FontFamily = font ?? Hebrew, FontSize = 28, Foreground = Brushes.Black, FlowDirection = direction,
            TextAlignment = alignment, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(12, 4, 5, 4), ClipToBounds = false,
        };
        var host = new Panel { Width = 300, HorizontalAlignment = HorizontalAlignment.Left, Children = { block } };
        new Window { Content = host, Background = Brushes.White, Width = 320, Height = 240 }.Show();
        Tick();
        return block;
    }

    /// <summary>Splits <paramref name="block"/> and returns the mean difference per channel between the two drawings.</summary>
    private static double SplitDifference(TextBlock block, SplitTextParams parameters)
    {
        var whole = Capture(block);
        Assert.Contains(whole, channel => channel == 0);
        PrestoAvalonia.SplitText(block, parameters);
        Tick();
        return Difference(whole, Capture(block));
    }

    private static SplitTextParams Pieces(string kind) => kind switch
    {
        "lines" => new() { Words = null, Lines = new() },
        "words" => new(),
        "masked words" => new() { Words = new() { Wrap = true } },
        _ => new() { Chars = new() },
    };

    [AvaloniaTheory]
    [InlineData("lines")]
    [InlineData("words")]
    [InlineData("masked words")]
    [InlineData("chars")]
    public void LatinWordsInARightToLeftBlockAreNotMirrored(string kind)
    {
        var block = Shown("Feb Avatar, to (you)! Pe one two", font: Inter);
        Assert.Equal(2, block.TextLayout.TextLines.Count);

        Assert.Equal(0, SplitDifference(block, Pieces(kind)));
    }

    // Unhinted, so not the pixels of the text.
    [AvaloniaTheory]
    [InlineData("Feb Avatar, to (you)!")]
    [InlineData("שלום (עולם) יופי, תודה")]
    public void OutlinePiecesInARightToLeftBlockAreNotMirrored(string text) =>
        Assert.InRange(SplitDifference(Shown(text), new() { Chars = new(), Outlines = true }), 0, 1);

    [AvaloniaTheory]
    [InlineData(TextAlignment.Start)]
    [InlineData(TextAlignment.Center)]
    [InlineData(TextAlignment.End)]
    public void HebrewSplitByWordsDrawsAsTheUnsplitText(TextAlignment alignment)
    {
        var block = Shown("שלום (עולם) יופי, תודה רבה לכולם היום", alignment: alignment);
        Assert.Equal(2, block.TextLayout.TextLines.Count);

        Assert.Equal(0, SplitDifference(block, new()));
    }

    [AvaloniaTheory]
    [InlineData(TextAlignment.Center)]
    [InlineData(TextAlignment.End)]
    public void ALeftToRightBlocksRowsAreAlignedAsItsLines(TextAlignment alignment)
    {
        foreach (var kind in (string[])["lines", "words", "chars"])
        {
            var block = Shown("Feb Avatar, to (you)! Pe one two", FlowDirection.LeftToRight, alignment, Inter);
            Assert.Equal(2, block.TextLayout.TextLines.Count);

            Assert.Equal(0, SplitDifference(block, Pieces(kind)));
        }
    }

    [AvaloniaTheory]
    [InlineData("lines")]
    [InlineData("words")]
    [InlineData("chars")]
    public void MixedScriptsKeepTheirVisualOrderInEitherDirection(string kind)
    {
        foreach (var direction in Enum.GetValues<FlowDirection>())
        {
            var block = Shown("abc שלום, def 12 (יופי) To!", direction);
            Assert.Equal(2, block.TextLayout.TextLines.Count);

            Assert.Equal(0, SplitDifference(block, Pieces(kind)));
        }
    }

    [AvaloniaTheory]
    [InlineData(FlowDirection.LeftToRight, false)]
    [InlineData(FlowDirection.LeftToRight, true)]
    [InlineData(FlowDirection.RightToLeft, false)]
    [InlineData(FlowDirection.RightToLeft, true)]
    public void SpacesInsideThePiecesKeepAMixedLinesOrder(FlowDirection direction, bool chars) =>
        Assert.Equal(0, SplitDifference(Shown("abc שלום רב def", direction), new() { Chars = chars ? new() : null, IncludeSpaces = true }));

    [AvaloniaTheory]
    [InlineData(FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft)]
    public void PiecesAreInReadingOrder(FlowDirection direction)
    {
        var split = PrestoAvalonia.SplitText(Shown("ab שלום\nגד", direction), new() { Lines = new(), Chars = new() });

        Assert.Equal(["a", "b", "ש", "ל", "ו", "ם", "ג", "ד"], split.Chars.Select(TextSplitter.GraphemeOf));
        Assert.Equal([0, 0, 0, 0, 0, 0, 1, 1], split.Chars.Select(TextSplitter.GetLineIndex));
        Assert.Equal([0, 1, 2, 3, 4, 5, 0, 1], split.Chars.Select(piece => piece.GetValue(TextSplitter.IndexInLineProperty)));
        Assert.Equal([0, 0, 1], split.Words.Select(TextSplitter.GetLineIndex));
        Assert.Equal([0, 1], split.Lines.Select(TextSplitter.GetLineIndex));
        Assert.True(split.SlotOf(split.Chars[2]).X > split.SlotOf(split.Chars[3]).X);
        Assert.Equal(direction == FlowDirection.LeftToRight, split.SlotOf(split.Words[0]).X < split.SlotOf(split.Words[1]).X);
    }

    [AvaloniaTheory]
    [InlineData(TextAlignment.Start)]
    [InlineData(TextAlignment.Center)]
    [InlineData(TextAlignment.End)]
    public void SlotOfIsWhereAPieceIsDrawnInARightToLeftBlock(TextAlignment alignment)
    {
        const string text = "Hi שלום, def";
        var block = Shown(text, alignment: alignment);
        var padding = new Vector(block.Padding.Left, block.Padding.Top);
        var whole = TextSplitter.CharRangesOf(text).Select(c => Assert.Single(block.TextLayout.HitTestTextRange(c.Start, c.Length)).Translate(padding)).ToArray();
        var slots = Array.Empty<Rect>();
        var split = PrestoAvalonia.SplitText(block, new() { Chars = new() });
        split.AddEffect(split =>
        {
            slots = [.. split.Chars.Select(split.SlotOf)];
            return (Action?)null;
        });

        Tick();

        for (var i = 0; i < whole.Length; i++)
        {
            var piece = split.Chars[i];
            // Kerning moves a Hebrew glyph, and its piece with it, by up to a third of a DIP inside its hit-test box.
            Assert.Equal(whole[i].X, slots[i].X, .4);
            Assert.Equal(slots[i], split.SlotOf(piece));
            piece.RenderTransform = new TranslateTransform(10, 0);
            Assert.Equal(slots[i].X + 10, piece.TranslatePoint(default, block)!.Value.X, .01);
        }
    }

    [AvaloniaFact]
    public void AFlowDirectionChangeWhileSplitSplitsAgain()
    {
        var expected = Shown("abc שלום, def");
        var block = Shown("abc שלום, def", FlowDirection.LeftToRight);
        PrestoAvalonia.SplitText(block);

        block.FlowDirection = FlowDirection.RightToLeft;
        Tick();
        // The replaced pieces leave the scene a frame after the new ones arrive.
        Tick();

        Assert.Equal(0, Difference(Capture(expected), Capture(block)));
    }
}
