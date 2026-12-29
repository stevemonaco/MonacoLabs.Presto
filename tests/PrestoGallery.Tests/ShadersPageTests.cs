using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Shaders;
using MonacoLabs.Presto.Tests;
using PrestoGallery.Pages;
using PrestoGallery.Showcase;

namespace PrestoGallery.Tests;

public sealed class ShadersPageTests
{
    [AvaloniaFact]
    public void EachCardPrintsItsCodeAndTheAssetItsHostDraws()
    {
        var page = new ShadersPage();
        var graded = page.GetControl<FilteredImage>("Graded");

        Assert.False(page.GetControl<Border>("FallbackNotice").IsVisible);
        Assert.Contains("grade.sksl", Code(page, "GradeCode"));
        Assert.Contains("Graded.ShaderEffect = MaskToggle.IsChecked == true ? _mask : _grade;", Code(page, "GradeCode"));
        Assert.Contains("Presto.Animate(_swirl, new AnimationParams", Code(page, "TwistCode"));
        Assert.Contains("[\"progress\"] = TweenValue.FromTo(0, 1)", Code(page, "TwistCode"));
        Assert.Contains("NoiseField.Animate(", page.GetControl<CodeTabs>("NoiseCode").CSharp);
        Assert.Equal(Snippets.NoiseFieldCanvas, page.GetControl<CodeTabs>("NoiseCode").Xaml);
        Assert.Contains("_lens.Set(\"center\", e.GetPosition(Lensed));", page.GetControl<CodeTabs>("LensCode").CSharp);
        Assert.Equal(Snippets.ShadersLensDistort, page.GetControl<CodeTabs>("LensCode").Xaml);
        Assert.Contains("Kind = ImageTransitionKind.Shader,", Code(page, "SwapCode"));
        Assert.Contains("Swap.Source = _photos[_photo];", Code(page, "SwapCode"));

        AssertShowsAsset("GradeSource", graded.ShaderEffect!);
        page.GetControl<ToggleSwitch>("MaskToggle").IsChecked = true;
        AssertShowsAsset("MaskSource", graded.ShaderEffect!);
        AssertShowsAsset("TwistSource", page.GetControl<FilteredImage>("Twisted").ShaderEffect!);
        AssertShowsAsset("NoiseSource", page.GetControl<ShaderCanvas>("NoiseField").ShaderEffect!);
        AssertShowsAsset("LensSource", page.GetControl<Distort>("Lensed").ShaderEffect!);
        AssertShowsAsset("SwapSource", page.GetControl<FilteredImage>("Swap").SourceTransition!.Effect!);

        void AssertShowsAsset(string name, ShaderEffect hosted)
        {
            var panel = page.GetControl<CodePanel>(name);
            using var reader = new StreamReader(AssetLoader.Open(new Uri($"avares://PrestoGallery/{panel.Header}")));
            Assert.Equal(reader.ReadToEnd(), panel.Code);
            Assert.Equal(hosted.Program.Sksl, panel.Code);
        }
    }

    [AvaloniaFact]
    public void TheSliderSetsTheAmountOfTheGradeAndTheMask()
    {
        var page = new ShadersPage();
        var graded = page.GetControl<FilteredImage>("Graded");
        var grade = graded.ShaderEffect!;
        page.GetControl<ToggleSwitch>("MaskToggle").IsChecked = true;
        var mask = graded.ShaderEffect!;
        Assert.Equal(0.6, grade["amount"], 6);
        Assert.Equal(0.6, mask["amount"], 6);

        page.GetControl<Slider>("AmountSlider").Value = 0.3;

        Assert.Equal(0.3, grade["amount"], 6);
        Assert.Equal(0.3, mask["amount"], 6);
    }

    [AvaloniaFact]
    public void TwistAnimatesTheProgressUniformByName()
    {
        var page = new ShadersPage();
        var window = SceneHarness.Show(page, 1100, 1400);
        var swirl = page.GetControl<FilteredImage>("Twisted").ShaderEffect!;
        Assert.Equal(0, swirl["progress"]);

        SceneHarness.Click(window, Button(page, "Twist"));
        TestFrames.Tick(10);
        var early = swirl["progress"];
        TestFrames.Tick(30);

        Assert.InRange(early, 0.001, 0.5);
        Assert.True(swirl["progress"] > early, "progress stopped short of the turn");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void EachPhotoCardShowsItsPhotoOnceTheyHaveLoaded()
    {
        var page = new ShadersPage();
        var window = SceneHarness.Show(page, 1100, 3000);
        var images = new[] { "Graded", "Twisted", "Swap" }.Select(name => page.GetControl<FilteredImage>(name)).ToArray();

        Assert.True(SceneHarness.WaitFor(() => images.All(image => image.Source is not null)), "the photos did not load");

        Assert.Equal(3, images.Select(image => image.Source).Distinct().Count());
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheSwapEndsOnTheNextPhoto(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var page = new ShadersPage();
        var window = SceneHarness.Show(page, 1100, 3000);
        var swap = page.GetControl<FilteredImage>("Swap");
        Assert.True(SceneHarness.WaitFor(() => swap.Source is not null), "the photos did not load");
        var first = swap.Source;

        SceneHarness.Click(window, Button(page, "Next"));
        TestFrames.Tick(70);

        Assert.IsType<Bitmap>(swap.Source);
        Assert.NotSame(first, swap.Source);
        Assert.Empty(Presto.GetAnimations(swap));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheLensCenterFollowsThePointer()
    {
        var page = new ShadersPage();
        var window = SceneHarness.Show(page, 1100, 3000);
        var lensed = page.GetControl<Distort>("Lensed");
        var lens = lensed.ShaderEffect!;
        Assert.Equal(new Point(160, 80), Presto.Get(lens, "center"));

        window.MouseMove(SceneHarness.Slot(lensed, window).TopLeft + new Vector(40, 30));

        Assert.Equal(new Point(40, 30), Presto.Get(lens, "center"));
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheNoiseFieldDriftsWithTheMainEngineIdleStandsStillWhenReducedAndDoesSoAgainAfterAReattach(bool reduced)
    {
        using var motion = reduced ? ReducedMotion.On() : null;
        var page = new ShadersPage();
        var canvas = page.GetControl<ShaderCanvas>("NoiseField");
        var window = SceneHarness.Show(page, 900, 3000);
        var scroller = (ScrollViewer)window.Content!;

        for (var attach = 0; attach < 2; attach++)
        {
            if (attach > 0)
            {
                scroller.Content = null;
                TestFrames.Tick();
                scroller.Content = page;
            }
            TestFrames.Tick(10);
            var before = SceneHarness.Pixels(canvas, window);

            SceneHarness.AdvanceCompositorOnly(30);

            Assert.True(reduced == SceneHarness.Pixels(canvas, window).SequenceEqual(before), reduced ? "the field moved under reduced motion" : "the field stood still");
        }
        SceneHarness.Close(window);
    }

    private static string? Code(Control page, string name) => page.GetControl<CodePanel>(name).Code;

    private static Button Button(Control page, string content) =>
        page.GetLogicalDescendants().OfType<Button>().First(button => Equals(button.Content, content));
}
