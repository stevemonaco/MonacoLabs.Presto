using Avalonia.Media;
using PrestoGallery.Showcase.Cards;

namespace PrestoGallery.Showcase;

/// <summary>What one sticker shows: an icon drawn in a 48×48 box, as a line for a pen and as the filled outline that covers it.</summary>
public sealed class StickerKind
{
    /// <summary>The side of the box every icon is drawn in.</summary>
    public const double Box = 48;

    /// <summary>The thickness of the pen every icon is drawn with.</summary>
    public const double Pen = 4;

    private StickerKind(string name, Color color, StickerStrength strength, string stroke, string? cut = null)
    {
        (Name, Color, Strength, Stroke) = (name, color, strength, Geometry.Parse(stroke));
        Outline = new CombinedGeometry(GeometryCombineMode.Union, Stroke, Ornament.Line(Stroke, Pen));
        if (cut != null)
            Outline = new CombinedGeometry(GeometryCombineMode.Exclude, Outline, Ornament.Line(Geometry.Parse(cut), 2.6));
    }

    /// <summary>The six stickers, in the order the sheet shows them.</summary>
    public static IReadOnlyList<StickerKind> All { get; } =
    [
        new("Sun", Palette.Amber.Color, StickerStrength.Grand,
            "M24,13.5 A10.5,10.5 0 0 1 24,34.5 A10.5,10.5 0 0 1 24,13.5 Z M24,7 V4 M36,12 L38.1,9.9 M41,24 H44 M36,36 L38.1,38.1 M24,41 V44 M12,36 L9.9,38.1 M7,24 H4 M12,12 L9.9,9.9"),
        new("Leaf", Palette.Lime.Color, StickerStrength.Light,
            "M5,43 L12,36 C2,20 18,6 42,6 C42,30 28,46 12,36",
            cut: "M16,32 L30,18"),
        new("Wave", Palette.Accent.Color, StickerStrength.Light,
            "M4,41 C4,20 16,8 30,8 C38,8 44,13 45,20 C41,16 34,16 32,21 C29,29 35,37 45,41 Z",
            cut: "M13,36 C14,27 18,20 25,16"),
        new("Peak", Palette.Aqua.Color, StickerStrength.Heavy,
            "M4,41 L20,7 L29,25 L33,19 L44,41 Z",
            cut: "M14.5,23 L18,19.5 L21.5,23.5 L25,20"),
        new("Moon", Palette.Violet.Color, StickerStrength.Grand,
            "M43,26 A19.5,19.5 0 1 1 22,5 A15.2,15.2 0 0 0 43,26 Z"),
        new("Flame", Palette.Coral.Color, StickerStrength.Heavy,
            "M24,4 C26,13 39,18 39,30 C39,39 32,45 24,45 C16,45 9,39 9,30 C9,23 13,20 14,14 C17,16 18,18 19,20 C23,16 25,10 24,4 Z",
            cut: "M24,38 C18,38 16,33 18,29"),
    ];

    public string Name { get; }

    public Color Color { get; }

    public StickerStrength Strength { get; }

    /// <summary>The line to draw on with <c>Recipes.DrawIn</c>.</summary>
    public Geometry Stroke { get; }

    /// <summary>The shape to fill; it covers <see cref="Stroke"/>, so the line can leave once it is filled.</summary>
    public Geometry Outline { get; }
}
