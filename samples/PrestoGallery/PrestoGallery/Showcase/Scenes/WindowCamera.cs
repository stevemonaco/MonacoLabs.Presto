using Avalonia;

namespace PrestoGallery.Showcase.Scenes;

/// <summary>The one viewer <see cref="ThroughTheLetters"/> is drawn for, in the picture's units: every size, speed and depth behind the sheet follows from how far back a thing stands.</summary>
internal static class WindowCamera
{
    /// <summary>The viewer's distance from the front of the sheet.</summary>
    public const double Distance = 900;

    /// <summary>How far the viewer moves to either side.</summary>
    public const double Reach = 220;

    /// <summary>How far the viewer moves up and down: people lean along a window, hardly up and down it.</summary>
    public const double Rise = Reach / 4;

    /// <summary>The margin of a layer that covers the window wherever the viewer stands, since none goes further than the viewer.</summary>
    public static Thickness Overhang { get; } = new(-Reach, -Rise);

    /// <summary>The share of its size at which a thing <paramref name="behind"/> the front of the sheet is seen.</summary>
    public static double Scale(double behind) => Distance / (Distance + behind);
}
