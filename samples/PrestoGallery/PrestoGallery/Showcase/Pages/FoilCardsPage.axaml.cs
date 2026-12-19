using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using PrestoGallery.Showcase.Cards;
using Path = Avalonia.Controls.Shapes.Path;

namespace PrestoGallery.Showcase.Pages;

/// <summary>
/// Five invented cards finished with <see cref="Shine"/> and <see cref="Tilt"/>, and a number drawn from a <see cref="DigitRoll"/>.
/// </summary>
public partial class FoilCardsPage : ShowcasePage
{
    private readonly Random _random = new(7);

    public FoilCardsPage()
    {
        InitializeComponent();
        ShowFoil(Foils.Rainbow);
        FoilCode.CSharp = string.Join("\n\n", Snippets.FoilCardsDepth, Snippets.FoilCardsDigits);
        FoilCode.Xaml = Snippets.FoilCardsAce;
    }

    protected override void OnAttached()
    {
        Float(Figure, Moth, depth: 9);
        Float(Morpho, Moonbell, depth: 10);
        Float(Ram, Aries, depth: 6);
        Aura(AceAura, Ace, "#703C9CC8");
        Aura(MothAura, Moth, "#8078F0C8");
        Aura(EclipseAura, Eclipse, "#80F08A50");
        Aura(MoonbellAura, Moonbell, "#80A8E6D0");
        Aura(AriesAura, Aries, "#90F0542C");
        Twinkle(AceStars, 11, 9, "#FFF6DC");
        Twinkle(MothStars, 5, 14, "#E8FFF6");
        Twinkle(EclipseStars, 29, 11, "#FFE6B8");
        Twinkle(MoonbellStars, 13, 11, "#F6FFF0");
        Twinkle(AriesStars, 37, 13, "#FFD9A0");
    }

    #region snippet FoilCardsDepth
    // The moth slides further than the card turns, so it seems to hover over the meadow.
    private static void Float(Control layer, Control card, double depth)
    {
        Follow.SetX(layer, PrestoAvalonia.TiltValue(card, Orientation.Horizontal, relative: true).Map(lean => lean * depth));
        Follow.SetY(layer, PrestoAvalonia.TiltValue(card, Orientation.Vertical, relative: true).Map(lean => lean * depth));
    }

    // The glow behind a card falls away from the side that leans towards the pointer.
    private static void Aura(Border behind, Control card, string color)
    {
        var lean = PrestoAvalonia.TiltValue(card, Orientation.Horizontal, relative: true);
        Follow.Bind(behind, Border.BoxShadowProperty, lean.Map([-1, 0, 1],
            [Shadow(18, 46), Shadow(0, 26), Shadow(-18, 46)], clamp: true));

        object Shadow(double x, double blur) => new BoxShadows(new BoxShadow { OffsetX = x, OffsetY = 10, Blur = blur, Color = Color.Parse(color) });
    }
    #endregion

    private static void Twinkle(Canvas sky, int seed, int count, string color)
    {
        sky.Children.Clear();
        var (random, brush) = (new Random(seed), new SolidColorBrush(Color.Parse(color)));
        var stars = new List<Path>();
        for (var i = 0; i < count; i++)
        {
            var size = 4 + (random.NextDouble() * 6);
            var star = new Path { Data = Ornament.Star(0, 0, size, size * .16), Fill = brush, RenderTransformOrigin = new(0, 0, Avalonia.RelativeUnit.Absolute), Opacity = 0 };
            Canvas.SetLeft(star, 24 + (random.NextDouble() * 212));
            Canvas.SetTop(star, 26 + (random.NextDouble() * 214));
            sky.Children.Add(star);
            stars.Add(star);
        }
        var waits = stars.ConvertAll(_ => random.NextDouble() * 4200);
        Presto.Build()
            .Opacity(k => k.To(0, duration: 0).To(.95, duration: 420, ease: Eases.OutQuad).To(0, duration: 620, ease: Eases.InQuad))
            .Scale(k => k.To(.2, duration: 0).To(1, duration: 420, ease: Eases.OutBack(2)).To(.3, duration: 620, ease: Eases.InQuad))
            .Rotate(from: -20, to: 45)
            .Duration(1040)
            .Delay((FunctionValue)((_, i, _) => waits[i]))
            .Loop(true)
            .LoopDelay(3600)
            .WhenReduced(still => still.Opacity(.55).Duration(0).Delay(0).Loop(false))
            .Animate(stars);
    }

    private void PickFoil(object? sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton { IsChecked: true } picked || FrostFoil is null) return;
        ShowFoil(picked == SunlitFoil ? Foils.Sunlit : picked == FrostFoil ? Foils.Frost : Foils.Rainbow);
    }

    private void ShowFoil(GradientStops stops)
    {
        foreach (var foil in this.GetLogicalDescendants().OfType<Shine>().Where(shine => shine.Classes.Contains("foil"))) foil.Stops = stops;
    }

    private void Appraise(object? sender, RoutedEventArgs e) => Recipes.RollDigits(Price.Roll, _random.Next(900, 99_999));
}
