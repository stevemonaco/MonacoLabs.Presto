using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Shaders;
using PrestoGallery.Showcase.Cards;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class FoilCardsPageTests
{
    [AvaloniaTheory]
    [InlineData("Ace")]
    [InlineData("Moth")]
    [InlineData("Moonbell")]
    [InlineData("Aries")]
    [InlineData("Eclipse")]
    public void LeaningACardSlidesItsFoilsAndShowsItsGlint(string name)
    {
        var page = new FoilCardsPage();
        var window = SceneHarness.Show(page, 1000, 1200);
        var card = page.GetControl<Panel>(name);
        var shines = card.GetLogicalDescendants().OfType<Shine>().ToArray();
        Assert.All(shines, shine => Assert.Equal(.5, shine.Position));

        Point(window, card, .9, .5);

        Assert.All(shines, shine => Assert.NotEqual(.5, shine.Position, 2));
        Assert.Equal(0, shines.Single(shine => shine.Classes.Contains("glint")).RestOpacity);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData("Moth", "Figure", 9)]
    [InlineData("Moonbell", "Morpho", 10)]
    [InlineData("Aries", "Ram", 6)]
    public void AFigureFloatsTowardsThePointerAndSettlesBack(string name, string layer, double depth)
    {
        var page = new FoilCardsPage();
        var window = SceneHarness.Show(page, 1000, 1200);
        var (card, figure) = (page.GetControl<Panel>(name), page.GetControl<Panel>(layer));

        Point(window, card, .9, .5);
        Assert.InRange(Convert.ToDouble(PrestoAvalonia.Get(figure, "X")), depth * .6, depth);

        window.MouseMove(new Point(5, 5));
        TestFrames.Tick(60);
        Assert.Equal(0, Convert.ToDouble(PrestoAvalonia.Get(figure, "X")), 2);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void PickingAFoilChangesTheColoredFoilsAndLeavesTheMetal()
    {
        var page = new FoilCardsPage();
        var window = SceneHarness.Show(page, 1000, 1200);

        SceneHarness.Click(window, page.GetControl<RadioButton>("FrostFoil"));

        var shines = page.GetLogicalDescendants().OfType<Shine>().ToArray();
        Assert.Equal(5, shines.Count(shine => shine.Stops == Foils.Frost));
        Assert.Equal(2, shines.Count(shine => shine.Stops == Foils.Gold));
        Assert.Single(shines, shine => shine.Stops == Foils.Morpho);
        Assert.Equal(2, shines.Count(shine => shine.Stops == Foils.Ember));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheBlendSwitchScreensTheUnmaskedColoredFoilsAndLeavesTheRest()
    {
        var page = new FoilCardsPage();
        var window = SceneHarness.Show(page, 1000, 1200);
        var shines = page.GetLogicalDescendants().OfType<Shine>().ToArray();
        Assert.All(shines, shine => Assert.Equal(Blend.Normal, shine.Blend));

        SceneHarness.Click(window, page.GetControl<RadioButton>("ScreenBlend"));

        Assert.All(shines, shine => Assert.Equal(shine.Classes.Contains("foil") && shine.OpacityMask is null ? Blend.Screen : Blend.Normal, shine.Blend));
        Assert.Equal(4, shines.Count(shine => shine.Blend == Blend.Screen));

        SceneHarness.Click(window, page.GetControl<RadioButton>("NormalBlend"));

        Assert.All(shines, shine => Assert.Equal(Blend.Normal, shine.Blend));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void DiffractionPutsOneTiltReadingProgramOnTheColoredFoilsAndAGradientTakesItOff()
    {
        var page = new FoilCardsPage();
        var window = SceneHarness.Show(page, 1000, 1200);
        var shines = page.GetLogicalDescendants().OfType<Shine>().ToArray();

        SceneHarness.Click(window, page.GetControl<RadioButton>("DiffractionFoil"));

        var effect = Assert.Single(shines.Select(shine => shine.ShaderEffect).OfType<ShaderEffect>().Distinct());
        Assert.Contains(new ShaderUniform("tilt", ShaderUniformType.Float2), effect.Program.Uniforms);
        Assert.All(shines, shine => Assert.Equal(shine.Classes.Contains("foil"), shine.ShaderEffect is not null));
        Assert.Equal(5, shines.Count(shine => shine.Stops == Foils.Rainbow));
        Assert.All(shines, shine => Assert.Equal(shine.Classes.Contains("foil") && shine.OpacityMask is null ? Blend.Screen : Blend.Normal, shine.Blend));
        Assert.Equal(4, shines.Count(shine => shine.Blend == Blend.Screen));

        SceneHarness.Click(window, page.GetControl<RadioButton>("SunlitFoil"));
        Assert.All(shines, shine => Assert.Null(shine.ShaderEffect));
        Assert.Equal(5, shines.Count(shine => shine.Stops == Foils.Sunlit));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TiltingACardChangesTheDiffractionFoilItDraws()
    {
        var effect = new ShaderEffect(ShaderProgram.Load(new("avares://PrestoGallery/Assets/Shaders/diffraction-foil.sksl")));

        // The foil lies beside the tilted card rather than on it, so the turn itself does not move its pixels.
        var card = new Border { Width = 200, Height = 140, Background = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        Tilt.SetEnabled(card, true);
        var foil = new Shine { ShaderEffect = effect, TiltOf = card, RestOpacity = 1, Width = 200, Height = 140, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var window = SceneHarness.Show(new Border { Background = Brushes.Black, Child = new Panel { Children = { card, foil } } }, 300, 200);
        var flat = SceneHarness.Capture(window).Pixels;

        window.MouseMove(new Point(190, 20));
        TestFrames.Tick(60);

        Assert.False(SceneHarness.Capture(window).Pixels.SequenceEqual(flat), "the foil did not change with the tilt");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void AppraiseRollsTheDrawnNumberToRest()
    {
        var page = new FoilCardsPage();
        var window = SceneHarness.Show(page, 1000, 1200);
        var roll = page.GetControl<DigitReadout>("Price").Roll;

        SceneHarness.Click(window, page.GetControl<Button>("AppraiseButton"));
        TestFrames.Tick(4);
        Assert.Contains(roll.Columns, column => !column.IsAtRest);
        TestFrames.Tick(90);

        Assert.NotEqual(1280, roll.Value);
        Assert.All(roll.Columns, column => Assert.True(column.IsAtRest));
        SceneHarness.Close(window);
    }

    private static void Point(Window window, Control card, double x, double y)
    {
        window.MouseMove(card.TranslatePoint(new Point(card.Width * x, card.Height * y), window)!.Value);
        TestFrames.Tick(60);
    }
}
