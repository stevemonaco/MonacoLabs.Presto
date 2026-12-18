using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace MonacoLabs.Presto.Text;

/// <summary>
/// One line, word, space or character of a <see cref="TextSplitter"/> split: a single line of text drawn as a
/// <see cref="TextBlock"/> would draw it, without wrapping, and sharing its shaped layout with the identical pieces of its split.
/// </summary>
/// <remarks>
/// It takes the same text properties as a <see cref="TextBlock"/> (the same property objects, so styles, bindings and
/// animations by name reach it as they reach a block) and inherits them from the split block unless the split sets them.
/// </remarks>
public sealed class TextPiece : Control
{
    /// <inheritdoc cref="TextBlock.BackgroundProperty"/>
    public static readonly StyledProperty<IBrush?> BackgroundProperty = Border.BackgroundProperty.AddOwner<TextPiece>();

    /// <inheritdoc cref="TextElement.ForegroundProperty"/>
    public static readonly StyledProperty<IBrush?> ForegroundProperty = TextElement.ForegroundProperty.AddOwner<TextPiece>();

    /// <inheritdoc cref="TextElement.FontFamilyProperty"/>
    public static readonly StyledProperty<FontFamily> FontFamilyProperty = TextElement.FontFamilyProperty.AddOwner<TextPiece>();

    /// <inheritdoc cref="TextElement.FontSizeProperty"/>
    public static readonly StyledProperty<double> FontSizeProperty = TextElement.FontSizeProperty.AddOwner<TextPiece>();

    /// <inheritdoc cref="TextElement.FontStyleProperty"/>
    public static readonly StyledProperty<FontStyle> FontStyleProperty = TextElement.FontStyleProperty.AddOwner<TextPiece>();

    /// <inheritdoc cref="TextElement.FontWeightProperty"/>
    public static readonly StyledProperty<FontWeight> FontWeightProperty = TextElement.FontWeightProperty.AddOwner<TextPiece>();

    /// <inheritdoc cref="TextElement.FontStretchProperty"/>
    public static readonly StyledProperty<FontStretch> FontStretchProperty = TextElement.FontStretchProperty.AddOwner<TextPiece>();

    /// <inheritdoc cref="TextElement.FontVariationsProperty"/>
    public static readonly StyledProperty<FontVariationSettings?> FontVariationsProperty = TextElement.FontVariationsProperty.AddOwner<TextPiece>();

    /// <inheritdoc cref="TextElement.FontFeaturesProperty"/>
    public static readonly StyledProperty<FontFeatureCollection?> FontFeaturesProperty = TextElement.FontFeaturesProperty.AddOwner<TextPiece>();

    /// <inheritdoc cref="TextElement.LetterSpacingProperty"/>
    public static readonly StyledProperty<double> LetterSpacingProperty = TextElement.LetterSpacingProperty.AddOwner<TextPiece>();

    /// <inheritdoc cref="Inline.TextDecorationsProperty"/>
    public static readonly StyledProperty<TextDecorationCollection?> TextDecorationsProperty = Inline.TextDecorationsProperty.AddOwner<TextPiece>();

    private readonly TextPieceLayouts? _layouts;
    private TextPieceLayouts.Key _key;
    private TextLayout? _layout;

    static TextPiece()
    {
        AffectsRender<TextPiece>(BackgroundProperty, ForegroundProperty);
    }

    internal TextPiece(string text, TextPieceLayouts? layouts)
    {
        Text = text;
        _layouts = layouts;
    }

    /// <summary>The text the piece shows, fixed when the split creates it.</summary>
    public string Text { get; }

    /// <inheritdoc cref="TextBlock.Background"/>
    public IBrush? Background
    {
        get => GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    /// <inheritdoc cref="TextBlock.Foreground"/>
    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <inheritdoc cref="TextBlock.FontFamily"/>
    public FontFamily FontFamily
    {
        get => GetValue(FontFamilyProperty);
        set => SetValue(FontFamilyProperty, value);
    }

    /// <inheritdoc cref="TextBlock.FontSize"/>
    public double FontSize
    {
        get => GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    /// <inheritdoc cref="TextBlock.FontStyle"/>
    public FontStyle FontStyle
    {
        get => GetValue(FontStyleProperty);
        set => SetValue(FontStyleProperty, value);
    }

    /// <inheritdoc cref="TextBlock.FontWeight"/>
    public FontWeight FontWeight
    {
        get => GetValue(FontWeightProperty);
        set => SetValue(FontWeightProperty, value);
    }

    /// <inheritdoc cref="TextBlock.FontStretch"/>
    public FontStretch FontStretch
    {
        get => GetValue(FontStretchProperty);
        set => SetValue(FontStretchProperty, value);
    }

    /// <inheritdoc cref="TextBlock.FontVariations"/>
    public FontVariationSettings? FontVariations
    {
        get => GetValue(FontVariationsProperty);
        set => SetValue(FontVariationsProperty, value);
    }

    /// <inheritdoc cref="TextBlock.FontFeatures"/>
    public FontFeatureCollection? FontFeatures
    {
        get => GetValue(FontFeaturesProperty);
        set => SetValue(FontFeaturesProperty, value);
    }

    /// <inheritdoc cref="TextBlock.LetterSpacing"/>
    public double LetterSpacing
    {
        get => GetValue(LetterSpacingProperty);
        set => SetValue(LetterSpacingProperty, value);
    }

    /// <inheritdoc cref="TextBlock.TextDecorations"/>
    public TextDecorationCollection? TextDecorations
    {
        get => GetValue(TextDecorationsProperty);
        set => SetValue(TextDecorationsProperty, value);
    }

    /// <summary>The shaped line the piece draws.</summary>
    internal TextLayout TextLayout => _layout ??= Shape();

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        var layout = TextLayout;
        return new Size(layout.WidthIncludingTrailingWhitespace, layout.Height);
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        if (Background is { } background) context.FillRectangle(background, new Rect(Bounds.Size));

        var layout = TextLayout;
        var top = 0d;
        if (Bounds.Height < layout.Height)
        {
            top = VerticalAlignment switch
            {
                VerticalAlignment.Center => (Bounds.Height - layout.Height) / 2,
                VerticalAlignment.Bottom => Bounds.Height - layout.Height,
                _ => 0,
            };
        }
        layout.Draw(context, new Point(0, top));
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (_layout != null && Shapes(change.Property))
        {
            _layouts?.Release(_key);
            _layout = null;
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

    private static bool Shapes(AvaloniaProperty property) =>
        property == ForegroundProperty || property == FontFamilyProperty || property == FontSizeProperty || property == FontStyleProperty
        || property == FontWeightProperty || property == FontStretchProperty || property == FontVariationsProperty
        || property == FontFeaturesProperty || property == LetterSpacingProperty || property == TextDecorationsProperty
        || property == TextBlock.LineHeightProperty || property == TextBlock.LineSpacingProperty || property == FlowDirectionProperty;

    private TextLayout Shape()
    {
        _key = new TextPieceLayouts.Key(Text, new Typeface(FontFamily, FontStyle, FontWeight, FontStretch, FontVariations), FontSize, Foreground,
            TextDecorations, FontFeatures, LetterSpacing, GetValue(TextBlock.LineHeightProperty), GetValue(TextBlock.LineSpacingProperty), FlowDirection);
        return _layouts?.Acquire(_key) ?? TextPieceLayouts.Create(_key);
    }
}
