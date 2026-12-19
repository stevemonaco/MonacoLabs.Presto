using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Events;
using PrestoGallery.Showcase.Cards;
using static MonacoLabs.Presto.PrestoKeys;

namespace PrestoGallery.Showcase.Scenes;

/// <summary>A diver sinking from the surface to the sea floor, pinned while the scroll that moves the water passes.</summary>
public partial class TheDive : UserControl
{
    private const double PinDistance = 1200;

    public TheDive()
    {
        InitializeComponent();
        Water.Background = Sea("#2E9DAE", "#0B5874");
        Release(seed: 6, count: 22);
    }

    #region snippet TheDiveDescent
    /// <summary>Pins <paramref name="block"/>, which holds this picture, and sinks the diver with the scroll until the current scope reverts.</summary>
    public void Descend(Control block)
    {
        var descent = PrestoAvalonia.OnScroll(new ScrollObserverParams
        {
            Target = block,
            // About where the picture has its center, the caption being below it.
            Enter = "center center-=40",
            Leave = $"center center+={PinDistance - 40}",
            Pin = true,
            Sync = true,
            OnUpdate = observer => Bubbles.IsVisible = observer.Progress > .8,
        }).Link(Light());
        // From 1 to -1, so the water starts low and rises past the diver.
        Parallax.SetShiftY(Scene, descent.ProgressValue.Map(progress => 1 - (2 * progress)));

        // The shoals cross on the camera's value, which reduced motion holds at 0.
        var camera = PrestoAvalonia.ParallaxValue(Scene, Orientation.Vertical);
        Follow.SetX(FarShoal.Children[0], camera.Map(height => -170 * height));
        Follow.SetX(MiddleShoal.Children[0], camera.Map(height => 330 * height));
        Follow.SetX(NearShoal.Children[0], camera.Map(height => -420 * height));
    }

    private Timeline Light() => Presto.CreateTimeline(new() { Autoplay = false, Defaults = new() { Duration = 1000, Ease = Eases.None } })
        .Add(Water, new() { ["Background"] = new TweenParams[] { new() { To = TweenValue.Of(Sea("#0E5F7E", "#083A58")) }, new() { To = TweenValue.Of(Sea("#071F38", "#0D334C")) } } }, 0)
        .Add(Gauge, new() { [Text] = new TweenParams { From = 0, To = 40, TextModifier = depth => $"{depth:0} m" } }, 0)
        .Add(Shafts, shafts => shafts.Opacity(0).Duration(750), 0)
        .Add(Beam, beam => beam.Opacity(1).Duration(400), 400)
        .Add(Bubbles, bubbles => bubbles.Opacity(1).Duration(150), 800);
    #endregion

    private static LinearGradientBrush Sea(string top, string bottom) => Pigment.Vertical(0, 1, (top, 0), (bottom, 1));

    private void Release(int seed, int count)
    {
        var random = Utils.CreateSeededRandom(seed);
        for (var i = 0; i < count; i++)
        {
            var size = random(5, 20);
            var bubble = new Ellipse { Width = size, Height = size, Fill = Pigment.Solid("#20E6FFF2"), Stroke = Pigment.Solid("#B0E6FFF2"), StrokeThickness = 1.5 };
            Canvas.SetLeft(bubble, (i % 3) switch { 0 => random(250, 330), 1 => random(770, 830), _ => random(120, 940) });
            Canvas.SetTop(bubble, 660);
            var still = random(120, 620);
            Animate.SetOnAttached(bubble, Presto.Build()
                .Y(-700).Duration(random(5000, 9000)).Delay(random(0, 4000)).Ease(Eases.None).Loop()
                .WhenReduced(rest => rest.Y(-still).Duration(0).Delay(0).Loop(false)));
            Bubbles.Children.Add(bubble);
        }
    }
}
