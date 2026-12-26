using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using PrestoGallery.Showcase;

namespace PrestoGallery.Tests;

public sealed class ClippingBorderTests
{
    [AvaloniaFact]
    public void TheChildIsClippedToTheInsideOfTheLineWhateverThePadding()
    {
        var child = new Panel { Margin = new Thickness(-5) };
        var border = Show(new ClippingBorder { BorderThickness = new Thickness(2), Padding = new Thickness(10), CornerRadius = new CornerRadius(12), Child = child });

        var clip = Assert.IsType<RectangleGeometry>(child.Clip);
        Assert.Equal(new Rect(2, 2, 196, 96), clip.Rect.Translate(child.Bounds.Position));
        Assert.Equal(10, clip.RadiusX);

        border.CornerRadius = new CornerRadius(1);
        TestFrames.Tick();
        Assert.Equal(0, Assert.IsType<RectangleGeometry>(child.Clip).RadiusX);
    }

    [AvaloniaFact]
    public void AStyledClipToBoundsDoesNotClipTheLine()
    {
        var border = Show(new ClippingBorder { Classes = { "stage" }, Child = new Panel() });

        Assert.Equal(new CornerRadius(10), border.CornerRadius);
        Assert.False(border.ClipToBounds);
    }

    [AvaloniaFact]
    public void AReplacedChildLosesItsClip()
    {
        var (first, second) = (new Panel(), new Panel());
        var border = Show(new ClippingBorder { CornerRadius = new CornerRadius(8), Child = first });

        border.Child = second;
        TestFrames.Tick();

        Assert.Null(first.Clip);
        Assert.NotNull(second.Clip);
    }

    private static ClippingBorder Show(ClippingBorder border)
    {
        TestFrames.Install();
        (border.Width, border.Height) = (200, 100);
        new Window { Width = 400, Height = 300, Content = border }.Show();
        TestFrames.Tick();
        return border;
    }
}
