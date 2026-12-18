using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace MonacoLabs.Presto.Text;

/// <summary>The shaped layouts the text pieces of one split share, each kept while a piece draws it.</summary>
internal sealed class TextPieceLayouts
{
    private readonly Dictionary<Key, (TextLayout Layout, int Users)> _layouts = [];

    /// <summary>Everything a <see cref="TextBlock"/> shapes and draws one line of text with.</summary>
    internal readonly record struct Key(
        string Text,
        Typeface Typeface,
        double FontSize,
        IBrush? Foreground,
        TextDecorationCollection? Decorations,
        FontFeatureCollection? Features,
        double LetterSpacing,
        double LineHeight,
        double LineSpacing,
        FlowDirection FlowDirection);

    internal int Count => _layouts.Count;

    public TextLayout Acquire(in Key key)
    {
        ref var entry = ref CollectionsMarshal.GetValueRefOrAddDefault(_layouts, key, out var exists);
        if (!exists) entry.Layout = Create(key);
        entry.Users++;
        return entry.Layout;
    }

    // Not disposed: a piece the split has let go of may still be drawn, by a ghost snapshot or a morph.
    public void Release(in Key key)
    {
        ref var entry = ref CollectionsMarshal.GetValueRefOrNullRef(_layouts, key);
        if (!Unsafe.IsNullRef(ref entry) && --entry.Users == 0) _layouts.Remove(key);
    }

    /// <summary>The layout <see cref="TextBlock"/> builds for <paramref name="key"/>'s text, unwrapped and left-aligned.</summary>
    public static TextLayout Create(in Key key)
    {
        var properties = new GenericTextRunProperties(key.Typeface, key.FontSize, key.Decorations, key.Foreground, fontFeatures: key.Features);
        var paragraph = new GenericTextParagraphProperties(key.FlowDirection, TextAlignment.Left, true, false, properties, TextWrapping.NoWrap,
            key.LineHeight, 0, key.LetterSpacing);
        SetLineSpacing(paragraph, key.LineSpacing);
        return new TextLayout(new Source(key.Text, properties), paragraph);
    }

    // TextBlock sets it from inside Avalonia; it is internal to everyone else.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_LineSpacing")]
    private static extern void SetLineSpacing(TextParagraphProperties properties, double lineSpacing);

    private readonly record struct Source(string Text, TextRunProperties Properties) : ITextSource
    {
        public TextRun? GetTextRun(int textSourceIndex) =>
            textSourceIndex >= Text.Length ? new TextEndOfParagraph() : new TextCharacters(Text.AsMemory(textSourceIndex), Properties);
    }
}
