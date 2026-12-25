using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.Tests;

/// <summary>Covers <see cref="TextPiece"/>, the text control a split lays its lines, words and characters out in.</summary>
public sealed class TextPieceTests : BridgeTestBase
{
    private static readonly FontFeatureCollection Tabular = [FontFeature.Parse("+tnum")];

    private static void ApplyTypography(Control control)
    {
        control.SetValue(TextBlock.FontFamilyProperty, Inter);
        control.SetValue(TextBlock.FontSizeProperty, 30d);
        control.SetValue(TextBlock.FontWeightProperty, FontWeight.Bold);
        control.SetValue(TextBlock.LetterSpacingProperty, 1.5);
        control.SetValue(TextBlock.FontFeaturesProperty, Tabular);
        control.SetValue(TextBlock.TextDecorationsProperty, TextDecorations.Underline);
        control.SetValue(TextBlock.LineHeightProperty, 44d);
        control.SetValue(TextBlock.ForegroundProperty, new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops = { new GradientStop(Colors.Crimson, 0), new GradientStop(Colors.SteelBlue, 1) },
        });
    }

    private static byte[] Rendered(Control control, PixelSize size)
    {
        control.Measure(Size.Infinity);
        control.Arrange(new Rect(control.DesiredSize));
        using var bitmap = new RenderTargetBitmap(size);
        bitmap.Render(control);
        var pixels = new byte[size.Width * size.Height * 4];
        var buffer = Marshal.AllocHGlobal(pixels.Length);
        try
        {
            bitmap.CopyPixels(new PixelRect(size), buffer, pixels.Length, size.Width * 4);
            Marshal.Copy(buffer, pixels, 0, pixels.Length);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
        return pixels;
    }

    [AvaloniaTheory]
    [InlineData("Wavy fig 1180")]
    [InlineData("A")]
    [InlineData(" ")]
    public void APieceMeasuresAndDrawsLikeATextBlockWithTheSameTextAndProperties(string text)
    {
        var block = new TextBlock { Text = text };
        var piece = new TextPiece(text, null);
        ApplyTypography(block);
        ApplyTypography(piece);
        block.Measure(Size.Infinity);
        piece.Measure(Size.Infinity);

        Assert.Equal(block.DesiredSize, piece.DesiredSize);
        var size = new PixelSize((int)Math.Ceiling(block.DesiredSize.Width) + 4, (int)Math.Ceiling(block.DesiredSize.Height) + 4);
        var drawn = Rendered(piece, size);
        Assert.Equal(Rendered(block, size), drawn);
        if (!string.IsNullOrWhiteSpace(text))
            Assert.Contains(drawn, channel => channel != 0);
    }

    [AvaloniaFact]
    public void IdenticalPiecesOfASplitShareOneShapedLayout()
    {
        var block = new TextBlock { Text = "abab ab", FontSize = 30 };
        Show(block);
        var split = PrestoAvalonia.SplitText(block, new() { Words = null, Chars = new() });
        Dispatcher.UIThread.RunJobs();
        var layouts = split.Chars.Select(piece => ((TextPiece)piece).TextLayout).ToArray();

        Assert.Same(layouts[0], layouts[2]);
        Assert.Same(layouts[0], layouts[4]);
        Assert.Same(layouts[1], layouts[3]);
        Assert.NotSame(layouts[0], layouts[1]);
    }

    [AvaloniaFact]
    public void APieceWhoseFontKeepsChangingHoldsOnlyItsCurrentLayout()
    {
        var layouts = new TextPieceLayouts();
        TextPiece[] pieces = [new("a", layouts) { FontSize = 20 }, new("a", layouts) { FontSize = 20 }, new("b", layouts) { FontSize = 20 }];
        foreach (var piece in pieces)
            piece.Measure(Size.Infinity);
        Assert.Equal(2, layouts.Count);

        for (var size = 21; size < 60; size++)
        {
            pieces[0].FontSize = size;
            pieces[0].Measure(Size.Infinity);
        }
        Assert.Equal(3, layouts.Count);

        pieces[0].FontSize = 20;
        pieces[0].Measure(Size.Infinity);
        Assert.Equal(2, layouts.Count);
        Assert.Same(pieces[1].TextLayout, pieces[0].TextLayout);
    }

    [AvaloniaFact]
    public void APieceTakesTheSplitBlocksTypographyButNotAnAppWideTextBlockStyle()
    {
        var block = new TextBlock { Text = "Hi there", FontSize = 26, FontWeight = FontWeight.Bold, Foreground = Brushes.Crimson };
        var window = Show(block);
        window.Styles.Add(new Style(x => x.OfType<TextBlock>())
        {
            Setters = { new Setter(TextBlock.FontSizeProperty, 12d), new Setter(TextBlock.ForegroundProperty, Brushes.Gray) },
        });
        Dispatcher.UIThread.RunJobs();

        var split = PrestoAvalonia.SplitText(block, new() { Chars = new() });

        Assert.All(split.Chars.Cast<TextPiece>(), piece =>
        {
            Assert.Equal(26, piece.FontSize);
            Assert.Equal(FontWeight.Bold, piece.FontWeight);
            Assert.Same(Brushes.Crimson, piece.Foreground);
        });
    }
}
