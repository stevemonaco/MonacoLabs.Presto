using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Tests;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class AuroraPageTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheSkyMovesWithTheMainEngineIdleAndStandsStillWhenReducedAsTheTitlePlaysItsReducedReveal(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var page = new AuroraPage();
        var window = SceneHarness.Show(page, 900, 800);
        var title = page.GetControl<TextBlock>("Title");

        if (reduced)
        {
            SceneHarness.AssertPlain(title, "Light that keeps moving");
            Assert.NotEmpty(Presto.GetAnimations(title, "Opacity"));
        }
        else
        {
            Assert.False(title.Inlines is null or [], "the title was not split for its reveal");
        }

        TestFrames.Tick(90);
        var sky = page.GetControl<ShaderCanvas>("Sky");
        var before = SceneHarness.Pixels(sky, window);

        SceneHarness.AdvanceCompositorOnly(30);

        Assert.True(reduced == SceneHarness.Pixels(sky, window).SequenceEqual(before), reduced ? "the sky moved under reduced motion" : "the sky stood still");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheGlowFollowsTheSprungPointerIntoTheLightUniform()
    {
        var page = new AuroraPage();
        var window = SceneHarness.Show(page, 900, 800);
        var hero = page.GetControl<Panel>("Hero");
        var effect = page.GetControl<ShaderCanvas>("Sky").ShaderEffect!;

        window.MouseMove(SceneHarness.Slot(hero, window).TopLeft + new Vector(300, 200));
        TestFrames.Tick(120);

        var light = Assert.IsType<Point>(Presto.Get(effect, "light"));
        Assert.Equal(300, light.X, 1.0);
        Assert.Equal(200, light.Y, 1.0);
        SceneHarness.Close(window);
    }
}
