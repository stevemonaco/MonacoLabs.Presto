using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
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
