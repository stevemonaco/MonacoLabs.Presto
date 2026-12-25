using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using PrestoGallery.Showcase;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class PhotoViewerPageTests
{
    [AvaloniaFact]
    public void ThePageShowsItsPhotos()
    {
        var page = new PhotoViewerPage();
        var window = SceneHarness.Show(page, 712, 440);

        var photo = Photo(page);
        Assert.True(photo.Bounds.Width > 0 && photo.Bounds.Height > 0);
        Assert.Equal(3, page.GetControl<ListBox>("Filmstrip").ItemCount);
        Assert.All(page.GetControl<Carousel>("Photos").Items.Cast<Panel>(),
            panel => Assert.NotNull(((Image)panel.Children[0]).Source));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void ControlWheelZoomsThePhotoAndResetEasesItBack()
    {
        var page = new PhotoViewerPage();
        var window = SceneHarness.Show(page, 712, 440);
        var scale = page.GetControl<TextBlock>("ScaleText");

        window.MouseWheel(SceneHarness.Center(Photo(page), window), new Vector(0, 2), RawInputModifiers.Control);
        TestFrames.Tick();
        Assert.True(SceneHarness.Number(scale) > 1, $"the readout shows {scale.Text}");

        SceneHarness.Click(window, page.GetControl<Button>("ResetButton"));
        TestFrames.Tick(60);
        Assert.Equal(1, SceneHarness.Number(scale));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task PickingAPhotoDissolvesTheBackdropToIt()
    {
        var page = new PhotoViewerPage();
        var window = SceneHarness.Show(page, 712, 440);
        var backdrop = page.GetControl<FilteredImage>("Backdrop");
        var filmstrip = page.GetControl<ListBox>("Filmstrip");
        Assert.Same(((Image)filmstrip.Items[0]!).Source, backdrop.Source);

        filmstrip.SelectedIndex = 2;
        TestFrames.Tick();

        Assert.Same(((Image)filmstrip.Items[2]!).Source, backdrop.Source);
        Assert.NotEmpty(Presto.GetAnimations(backdrop));
        await SceneHarness.Settle();
        Assert.Empty(Presto.GetAnimations(backdrop));
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(4)]
    public async Task EachShaderTransitionSwapsThePhotoItselfAndEndsOnTheNewOne(int pick)
    {
        var page = new PhotoViewerPage();
        var window = SceneHarness.Show(page, 712, 440);
        var swap = page.GetControl<FilteredImage>("Swap");
        var filmstrip = page.GetControl<ListBox>("Filmstrip");
        page.GetControl<ComboBox>("TransitionPicker").SelectedIndex = pick;
        Assert.Null(page.GetControl<Carousel>("Photos").PageTransition);
        Assert.True(page.GetControl<CodePanel>("TransitionSource").IsVisible);

        filmstrip.SelectedIndex = 2;
        TestFrames.Tick();
        var incoming = ((Image)filmstrip.Items[2]!).Source;
        Assert.Same(incoming, swap.Source);
        Assert.NotEmpty(Presto.GetAnimations(swap));

        await SceneHarness.Settle();
        Assert.Null(swap.Source);
        Assert.Same(incoming, Photo(page).Source);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void HalfwayThroughABurnTheTopOfTheOldPhotoIsUntouchedUnlessReducedMotionCrossfadesIt(bool reduced)
    {
        using var _ = reduced ? ReducedMotion.On() : null;
        var page = new PhotoViewerPage();
        var window = SceneHarness.Show(page, 712, 440);
        var swap = page.GetControl<FilteredImage>("Swap");
        page.GetControl<ComboBox>("TransitionPicker").SelectedIndex = 1;

        page.GetControl<ListBox>("Filmstrip").SelectedIndex = 1;
        TestFrames.Tick();
        var animation = Assert.Single(Presto.GetAnimations(swap));
        animation.Pause();
        var start = TopBand(swap);
        animation.Seek(animation.Duration / 2);
        TestFrames.Tick();
        var change = Difference(start, TopBand(swap));

        if (reduced)
            Assert.True(change > 8, $"the top changed by {change:0.0} levels");
        else
            Assert.True(change < 2, $"the top changed by {change:0.0} levels");
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task DeleteBurnsThePhotoAwayWithSparksRidingTheFrontThenRemovesIt()
    {
        var page = new PhotoViewerPage();
        var window = SceneHarness.Show(page, 712, 440);
        var embers = page.GetControl<CompositorCanvas>("Embers");
        var filmstrip = page.GetControl<ListBox>("Filmstrip");
        var doomed = Photo(page).Source;

        SceneHarness.Click(window, page.GetControl<Button>("DeleteButton"));
        TestFrames.Tick(20);
        var sparks = Assert.Single(SceneHarness.ParticleSystems(embers));
        var low = sparks.Y;
        TestFrames.Tick(40);
        Assert.True(sparks.Y < low - 40, $"the sparks went from {low:0} to {sparks.Y:0}");

        Assert.True(await SceneHarness.Pump(() => filmstrip.ItemCount == 2 && SceneHarness.ParticleSystems(embers).Count == 0, rounds: 300));
        Assert.DoesNotContain(filmstrip.Items.Cast<Image>(), thumb => thumb.Source == doomed);
        Assert.Equal(2, page.GetControl<Carousel>("Photos").ItemCount);
        Assert.Equal(page.GetControl<Carousel>("Photos").SelectedIndex, filmstrip.SelectedIndex);
        Assert.NotSame(doomed, Photo(page).Source);
        Assert.Null(page.GetControl<FilteredImage>("Swap").Source);
        Assert.True(page.GetControl<Button>("DeleteButton").IsEnabled);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task WithReducedMotionDeleteFadesWithoutSparksAndStopsAtTheLastPhoto()
    {
        using var reduced = ReducedMotion.On();
        var page = new PhotoViewerPage();
        var window = SceneHarness.Show(page, 712, 440);
        var embers = page.GetControl<CompositorCanvas>("Embers");
        var filmstrip = page.GetControl<ListBox>("Filmstrip");
        var delete = page.GetControl<Button>("DeleteButton");

        foreach (var left in new[] { 2, 1 })
        {
            SceneHarness.Click(window, delete);
            TestFrames.Tick(20);
            Assert.Empty(SceneHarness.ParticleSystems(embers));
            Assert.True(await SceneHarness.Pump(() => filmstrip.ItemCount == left, rounds: 300));
        }

        Assert.False(delete.IsEnabled);
        Assert.Single(page.GetControl<Carousel>("Photos").Items);
        SceneHarness.Close(window);
    }

    private static Image Photo(PhotoViewerPage page) =>
        page.GetControl<Carousel>("Photos").GetVisualDescendants().OfType<Image>().First(image => image.IsEffectivelyVisible);

    // The top fifth of the swap, above where a burn front reaches by halfway.
    private static byte[] TopBand(FilteredImage swap)
    {
        var box = SceneHarness.Slot(swap, TopLevel.GetTopLevel(swap)!);
        return SceneHarness.Crop(SceneHarness.Capture(swap), new Rect(box.X + 1, box.Y + 1, box.Width - 2, box.Height / 5));
    }

    private static double Difference(byte[] a, byte[] b)
    {
        var sum = 0L;
        for (var i = 0; i < a.Length; i++)
            sum += Math.Abs(a[i] - b[i]);
        return (double)sum / a.Length;
    }
}

