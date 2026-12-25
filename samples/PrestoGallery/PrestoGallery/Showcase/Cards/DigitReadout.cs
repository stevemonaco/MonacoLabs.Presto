using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using MonacoLabs.Presto;

namespace PrestoGallery.Showcase.Cards;

/// <summary>Draws a <see cref="DigitRoll"/>'s columns itself, in metal, rather than through a <see cref="TextBlock"/>.</summary>
public sealed class DigitReadout : Control
{
    private const double Gap = 1.5;

    private static readonly IBrush Metal = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops =
        [
            new(Color.Parse("#FFFFF7D6"), 0),
            new(Color.Parse("#FFE2AE45"), .5),
            new(Color.Parse("#FFB9852F"), .55),
            new(Color.Parse("#FFF3D58A"), 1),
        ],
    };

    private readonly Dictionary<char, FormattedText> _glyphs = [];

    public DigitReadout() => Roll.Changed += _ =>
    {
        InvalidateMeasure();
        InvalidateVisual();
    };

    public DigitRoll Roll { get; } = new(1280);

    protected override Size MeasureOverride(Size availableSize) => new(Roll.Columns.Sum(Slot), Glyph('0').Height);

    #region snippet FoilCardsDigits
    public override void Render(DrawingContext context)
    {
        var x = 0d;
        foreach (var column in Roll.Columns)
        {
            var slot = new Rect(x, 0, Slot(column), Bounds.Height);
            using (context.PushClip(slot))
            {
                if (!column.IsAtRest)
                    Draw(context, column.Leaving, slot, column.LeavingOffset, 1 - column.Progress);
                Draw(context, column.Entering, slot, column.IsAtRest ? 0 : column.EnteringOffset, column.Progress);
            }
            x = slot.Right;
        }
    }

    private void Draw(DrawingContext context, char? digit, Rect slot, double offset, double opacity)
    {
        if (digit is not { } shown)
            return;
        var glyph = Glyph(shown);
        using var faded = context.PushOpacity(opacity);
        context.DrawText(glyph, new Point(slot.Center.X - (glyph.Width / 2), offset * slot.Height));
    }
    #endregion

    private double Slot(DigitColumn column)
    {
        var (from, to) = (Slot(column.Leaving), Slot(column.Entering));
        return from + ((to - from) * column.Progress);
    }

    // Every digit is as wide as a zero, so a rolling number does not jitter.
    private double Slot(char? digit) => digit is { } shown ? Glyph(char.IsDigit(shown) ? '0' : shown).WidthIncludingTrailingWhitespace + Gap : 0;

    private FormattedText Glyph(char digit)
    {
        if (_glyphs.TryGetValue(digit, out var glyph))
            return glyph;
        glyph = new FormattedText(digit.ToString(), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Ornament.Serif, weight: FontWeight.Black), 40, Metal);
        // The face's own figures hang below the line; these stand on it.
        glyph.SetFontFeatures(FontFeatureCollection.Parse("lnum"));
        return _glyphs[digit] = glyph;
    }
}
