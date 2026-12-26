using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Values;
using PrestoGallery.Showcase.Cards;

namespace PrestoGallery.Showcase.Scenes;

/// <summary>A mountain panorama in nine layers whose title stands in the land, with a slider from dusk to night.</summary>
public partial class NightCrossing : UserControl
{
    public NightCrossing()
    {
        InitializeComponent();
        Release(FarFireflies, seed: 4, count: 9, size: 18, top: 330, bottom: 440);
        Release(NearFireflies, seed: 15, count: 6, size: 40, top: 360, bottom: 480);
        Night.ValueChanged += (_, _) => Paint();
        Paint();
    }

    private void Paint()
    {
        Sky.Background = Down(("#1C2150", "#050A1C", .1), ("#5F3D86", "#12224A", .32), ("#B8505A", "#2A4B78", .5));
        Stars.Fill = Down(("#70FFF6E6", "#FFF6F8FF", .25), ("#18FFF6E6", "#58F6F8FF", .5), ("#00FFF6E6", "#00F6F8FF", 1));
        Halo.Fill = Pigment.Radial((Mix("#90FFD9B8", "#80C4DCFF"), .2), (Mix("#3CF6B0AC", "#3496BCF0"), .42), (Mix("#10E08C98", "#0E7098D8"), .7), (Mix("#00E08C98", "#007098D8"), 1));
        Disc.Fill = Pigment.Solid(Mix("#FFE8C8", "#F2F6FF"));
        Range.Fill = Down(("#84497F", "#263F6B", 0), ("#A05272", "#31547F", .6));
        Hills.Fill = Down(("#56336E", "#182A4E", 0), ("#854670", "#28466E", .55));
        Moor.Fill = Down(("#3F2A5E", "#11203F", 0), ("#6A3F70", "#1F3A5E", .7));
        var fog = Pigment.Radial((Mix("#90D88A94", "#707FA3C8"), 0), (Mix("#50D88A94", "#3C7FA3C8"), .5), (Mix("#00D88A94", "#007FA3C8"), 1));
        foreach (var bank in Fog.Children.Cast<Ellipse>())
            bank.Fill = fog;
        Knoll.Fill = Down(("#211A42", "#0A152B", 0), ("#1D173B", "#0A1428", 1));
        Grass.Fill = Pigment.Solid(Mix("#0B0819", "#02050C"));
    }

    private LinearGradientBrush Down(params (string Dusk, string Night, double At)[] stops) =>
        Pigment.Vertical(0, 1, [.. stops.Select(stop => (Mix(stop.Dusk, stop.Night), stop.At))]);

    private string Mix(string dusk, string night) =>
        PrestoColor.Mix(Color.Parse(dusk).ToPresto(), Color.Parse(night).ToPresto(), Night.Value, ColorSpace.Oklch).ToAvalonia().ToString();

    private static void Release(Canvas layer, int seed, int count, double size, double top, double bottom)
    {
        var random = Utils.CreateSeededRandom(seed);
        var glow = Pigment.Radial(("#FFFFE796", 0), ("#FFFFC94A", .14), ("#50FFB84A", .3), ("#00FFB84A", 1));
        for (var i = 0; i < count; i++)
        {
            var firefly = new Ellipse { Width = size, Height = size, Fill = glow };
            Canvas.SetLeft(firefly, (i + random(.1, .9, 2)) * 1040 / count);
            Canvas.SetTop(firefly, random(top, bottom));
            Animate.SetOnAttached(firefly, Presto.Build()
                .Opacity(.1).Duration(random(900, 1900)).Delay(random(0, 2500)).Ease(Eases.InOutSine).Loop().Alternate()
                .WhenReduced(still => still.Opacity(1).Duration(0).Delay(0).Loop(false)));
            layer.Children.Add(firefly);
        }
    }
}
