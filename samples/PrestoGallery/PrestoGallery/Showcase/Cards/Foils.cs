using Avalonia;
using Avalonia.Media;

namespace PrestoGallery.Showcase.Cards;

/// <summary>Gradient stops for a <c>Shine</c>: each set ends on the color it starts with, so a repeated band has no seam.</summary>
public static class Foils
{
    /// <summary>A spectrum, translucent so the art shows through.</summary>
    public static GradientStops Rainbow { get; } = Stops("#90FF4FAE", "#88FFB43C", "#80A8FF5C", "#902FE6D8", "#904C8DFF", "#90B85CFF", "#90FF4FAE");

    /// <summary>Warm leaf over the art, with a hot streak in each band.</summary>
    public static GradientStops Sunlit { get; } = Stops("#10FFB84A", "#48FFD98A", "#A0FFF6DC", "#48FFC766", "#10E08A2E", "#30FFD98A", "#10FFB84A");

    /// <summary>Cold silver with a blue edge.</summary>
    public static GradientStops Frost { get; } = Stops("#1089B7FF", "#48BFE4FF", "#A8FFFFFF", "#4098C4FF", "#10B6A8FF", "#38DDF3FF", "#1089B7FF");

    /// <summary>Opaque gold: metal ink for line art rather than a layer over it.</summary>
    public static GradientStops Gold { get; } = Stops("#FFB9852F", "#FFE9C467", "#FFFFF7D6", "#FFE2AE45", "#FF8C5A17", "#FFD9A441", "#FFB9852F");

    /// <summary>Opaque silver-violet, the moth's wing dust.</summary>
    public static GradientStops Moonsilver { get; } = Stops("#FF8F9BDB", "#FFC8E6FF", "#FFFFFFFF", "#FFB5F0E4", "#FF7F86D9", "#FFE0C4FF", "#FF8F9BDB");

    /// <summary>Opaque pearl with a breath of green, for lily of the valley.</summary>
    public static GradientStops Pearl { get; } = Stops("#FFA9C6B6", "#FFE4F3DF", "#FFFFFFFF", "#FFDCEFE8", "#FF8FB3A8", "#FFF6F3D6", "#FFA9C6B6");

    /// <summary>The blue of a morpho's wing, from ultramarine through to ice.</summary>
    public static GradientStops Morpho { get; } = Stops("#FF1238B0", "#FF1C74FF", "#FF45C4FF", "#FFB4F1FF", "#FF2F9DFF", "#FF3B4BE6", "#FF1238B0");

    /// <summary>Opaque copper, still hot in the middle of each band.</summary>
    public static GradientStops Ember { get; } = Stops("#FF9A4420", "#FFE79A56", "#FFFFEBCB", "#FFF2A552", "#FFA8461E", "#FFDD8444", "#FF9A4420");

    /// <summary>An opacity mask that stamps a foil with a tiled star and dots, letting a little of it through between them.</summary>
    public static DrawingBrush StarMask { get; } = new()
    {
        TileMode = TileMode.Tile,
        DestinationRect = new RelativeRect(0, 0, 26, 26, RelativeUnit.Absolute),
        Drawing = new DrawingGroup
        {
            Children =
            [
                new GeometryDrawing { Brush = new SolidColorBrush(Colors.White, .34), Geometry = new RectangleGeometry(new Rect(0, 0, 26, 26)) },
                new GeometryDrawing { Brush = Brushes.White, Geometry = Ornament.Merge(Ornament.Star(13, 13, 9, 1.7), Ornament.Circle(2.5, 2.5, 1.5), Ornament.Circle(23.5, 2.5, .8)) },
            ],
        },
    };

    private static GradientStops Stops(params string[] colors) =>
        [.. colors.Select((color, i) => new GradientStop(Color.Parse(color), (double)i / (colors.Length - 1)))];
}
