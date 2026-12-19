using Avalonia.Controls;
using Avalonia.Media;
using MonacoLabs.Presto;
using static PrestoGallery.Showcase.Cards.Ornament;

namespace PrestoGallery.Showcase.Scenes;

/// <summary>A word cut out of a sheet of paper, a <see cref="Valley"/> sliding behind it and its outline floating in front.</summary>
public partial class ThroughTheLetters : UserControl
{
    private static readonly FontFamily Archivo = new("avares://PrestoGallery/Assets/Fonts/Archivo#Archivo");

    public ThroughTheLetters() => InitializeComponent();

    /// <summary>The cut-out, centered in the 1040 by 520 sheet.</summary>
    public static Geometry Word { get; } = Centered(PrestoAvalonia.TextOutline("DAWN", new Typeface(Archivo, weight: FontWeight.Bold, stretch: FontStretch.ExtraCondensed), 455));

    /// <summary>The shadow the sheet's edge throws into the cut-out.</summary>
    public static Geometry Shade { get; } = new CombinedGeometry(GeometryCombineMode.Exclude, Word, At(Word, 7, 10));

    private static Geometry Centered(Geometry word) => At(word, 520 - word.Bounds.Center.X, 260 - word.Bounds.Center.Y);
}
