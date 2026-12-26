using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Values;

namespace PrestoGallery.Builder;

/// <summary>
/// One row of the Motion tokens page's color stage: a swatch a recolor plays on under one <see cref="ColorSpace"/> and
/// <see cref="HueInterpolation"/>, beside the whole path that blend takes, dimmed ahead of the swatch.
/// </summary>
public partial class MotionTokensBlend : UserControl
{
    private const int Stops = 48;

    public MotionTokensBlend() => InitializeComponent();

    public MotionTokensBlend(string name, ColorSpace space, HueInterpolation hue = HueInterpolation.Shorter) : this()
    {
        (Space, Hue) = (space, hue);
        Heading.Text = name;
    }

    public ColorSpace Space { get; }

    public HueInterpolation Hue { get; }

    /// <summary>Rests the swatch at <paramref name="from"/> and draws the path from it to <paramref name="to"/>.</summary>
    public void Show(Color from, Color to)
    {
        Swatch.Background = new SolidColorBrush(from);
        var path = new LinearGradientBrush { StartPoint = new(0, 0.5, RelativeUnit.Relative), EndPoint = new(1, 0.5, RelativeUnit.Relative) };
        for (var i = 0; i <= Stops; i++)
        {
            var t = (double)i / Stops;
            path.GradientStops.Add(new(PrestoColor.Mix(from.ToPresto(), to.ToPresto(), t, Space, Hue).ToAvalonia(), t));
        }
        Strip.Background = path;
    }
}
