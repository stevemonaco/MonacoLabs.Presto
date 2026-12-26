using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace PrestoGallery.Showcase.Pages;

/// <summary>Draws a card in one visual: its title alone in large type, or its full content.</summary>
/// <remarks>It keeps its laid out text, which a TextBlock would lay out again each time culling brings it back.</remarks>
public sealed class CanvasCardView(CanvasCard card, bool isFull) : Control
{
    private const double Inset = 16;

    private (TextLayout Text, Point At)[]? _texts;

    public override void Render(DrawingContext context)
    {
        // Avalonia draws a control once as it is attached, although it is invisible and has no size yet.
        if (Bounds.Width == 0)
            return;
        context.DrawRectangle(Palette.SurfaceHigh, null, new RoundedRect(new Rect(Bounds.Size), 14));
        context.DrawRectangle(card.Cluster.Fill, null, new RoundedRect(new Rect(Inset, 14, 40, 6), 3));
        foreach (var (text, at) in _texts ??= isFull ? Full() : [(Lay(card.Title, 40, Palette.Ink, FontWeight.SemiBold), new Point(Inset, 28))])
            text.Draw(context, at);
    }

    private (TextLayout, Point)[] Full()
    {
        var votes = Lay(string.Create(CultureInfo.InvariantCulture, $"{card.Votes} votes"), 12, card.Cluster.Fill);
        return
        [
            (Lay(card.Title, 20, Palette.Ink, FontWeight.SemiBold), new Point(Inset, 28)),
            (Lay(card.Text, 14, Palette.InkDim), new Point(Inset, 58)),
            (Lay(card.Owner, 12, Palette.InkDim), new Point(Inset, 130)),
            (votes, new Point(Bounds.Width - Inset - votes.Width, 130)),
        ];
    }

    private TextLayout Lay(string text, double size, IBrush ink, FontWeight weight = FontWeight.Normal) =>
        new(text, new Typeface(TextElement.GetFontFamily(this), weight: weight), size, ink, textWrapping: TextWrapping.Wrap, maxWidth: Bounds.Width - (2 * Inset));
}
