using Avalonia.Controls;
using Avalonia.Controls.Shapes;

namespace PrestoGallery.Showcase.Pages;

/// <summary>One of the Arena's turrets: a base, and a barrel that points up until it is turned about the center.</summary>
public sealed class Turret : Panel
{
    public Turret()
    {
        Width = Height = 56;
        Gun = new Rectangle { Width = 12, Height = 38, RadiusX = 4, RadiusY = 4, Fill = Palette.AccentBright };
        Canvas.SetLeft(Gun, 22);
        Canvas.SetTop(Gun, -10);
        Barrel = new Canvas { Children = { Gun } };
        Children.AddRange([
            new Ellipse { Margin = new(-46), Stroke = Palette.AccentDim, StrokeThickness = 1, StrokeDashArray = [6, 6] },
            new Ellipse { Fill = Palette.AccentDeep, Stroke = Palette.Accent, StrokeThickness = 2 },
            Barrel,
            new Ellipse { Margin = new(16), Fill = Palette.Accent },
        ]);
    }

    /// <summary>Turns to aim.</summary>
    public Canvas Barrel { get; }

    /// <summary>Slides back along the barrel to recoil.</summary>
    public Rectangle Gun { get; }
}
