using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using MonacoLabs.Presto;
using PrestoGallery.Showcase.Cards;
using Path = Avalonia.Controls.Shapes.Path;

namespace PrestoGallery.Showcase.Scenes;

/// <summary>Cut-paper sheets in a deep frame that tilts under a light that does not.</summary>
public partial class ShadowBox : UserControl
{
    public ShadowBox()
    {
        InitializeComponent();
        foreach (var sheet in Sheets.Children.Cast<Panel>())
        {
            var (cut, height) = (((Path)sheet.Children[0]).Data!, HeightOf(sheet));
            sheet.Children.InsertRange(0, [Shade(cut, "#70501410", 18 * height), Shade(cut, "#80501410", 7 * height)]);
        }
    }

    #region snippet ShadowBoxLight
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Cast(WallShadow, 1.6);
        foreach (var sheet in Sheets.Children.Cast<Panel>())
        {
            // The haze runs ahead of the core, so the longer a shadow the softer its edge.
            Cast(sheet.Children[0], 1.5 * HeightOf(sheet));
            Cast(sheet.Children[1], HeightOf(sheet));
        }
    }

    // The light stays above the left shoulder, so a tilt only changes how far each shadow falls.
    private void Cast(Control shadow, double height)
    {
        Follow.SetX(shadow, PrestoAvalonia.ParallaxValue(Wall, Orientation.Horizontal).Map(lean => height * (13 + (11 * lean))));
        Follow.SetY(shadow, PrestoAvalonia.ParallaxValue(Wall, Orientation.Vertical).Map(lean => height * (17 + (11 * lean))));
    }

    private static double HeightOf(Control sheet) => 1 + Parallax.GetDepth(sheet);

    // Cached outside the blur, so a frame that moves the shadow draws a bitmap and filters nothing.
    private static Border Shade(Geometry cut, string color, double blur) => new()
    {
        CacheMode = new BitmapCache(),
        Child = new Path { Data = cut, Fill = Pigment.Solid(color), Effect = new BlurEffect { Radius = blur } },
    };
    #endregion
}
