using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class AdaptiveSheetPageTests
{
    private const int Phone = 0;
    private const int Tablet = 1;
    private const int Frames = 60;

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheDetailsSheetIsARightDrawerFromTabletWidthUpAndABottomSheetOnAPhone(bool reduced)
    {
        using var _ = reduced ? ReducedMotion.On() : null;
        var (window, page) = Loaded();
        var details = page.GetControl<Sheet>("DetailsSheet");

        AssertForm(details, Edge.Right, 20);
        Resize(page, Tablet);
        AssertForm(details, Edge.Right, 20);
        Resize(page, Phone);
        AssertForm(details, Edge.Bottom, 0);
        Assert.Equal(3, details.Detents.Count);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OpenDetailsStayOpenOnTheBottomEdgeWhenTheStageNarrowsToAPhone(bool reduced)
    {
        using var _ = reduced ? ReducedMotion.On() : null;
        var (window, page) = Loaded();
        var details = page.GetControl<Sheet>("DetailsSheet");

        SceneHarness.Click(window, page.GetControl<ItemsControl>("Notes").ContainerFromIndex(1)!);
        TestFrames.Tick(Frames);
        Assert.True(details.IsOpen);
        Assert.Equal(Showcase.Datasets.Places[1], page.GetControl<DockPanel>("Details").DataContext);

        Resize(page, Phone);

        Assert.True(details.IsOpen);
        Assert.Equal(Edge.Bottom, details.Edge);
        Assert.True(details.DetentIndex > 0);
        Assert.True(details.Position.Value > 0);
        Assert.Contains("IsOpen True", page.GetControl<TextBlock>("DetailsReadout").Text);
        Assert.Contains("Edge Bottom", page.GetControl<TextBlock>("DetailsReadout").Text);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SettingsOpenInAFlyoutAtTheGearWhenWideAndAsABottomSheetOnAPhone(bool reduced)
    {
        using var _ = reduced ? ReducedMotion.On() : null;
        var (window, page) = Loaded();
        var settings = page.GetControl<Sheet>("SettingsSheet");
        var gear = page.GetControl<Button>("Gear");

        SceneHarness.Click(window, gear);
        TestFrames.Tick(Frames);
        Assert.True(settings.IsOpen);
        Assert.NotNull(settings.Content!.FindAncestorOfType<FlyoutPresenter>());
        Assert.Same(gear, settings.Flyout!.Target);

        settings.IsOpen = false;
        TestFrames.Tick(Frames);
        Resize(page, Phone);
        SceneHarness.Click(window, gear);
        TestFrames.Tick(Frames);

        Assert.True(settings.IsOpen);
        Assert.Equal(SheetPresentation.Edge, settings.Presentation);
        Assert.Null(settings.Content.FindAncestorOfType<FlyoutPresenter>());
        Assert.Equal(Edge.Bottom, settings.Edge);
        Assert.True(settings.Position.Value > 0);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData("click", false)]
    [InlineData("escape", false)]
    [InlineData("escape", true)]
    public void ALightDismissClosesTheSettings(string path, bool reduced)
    {
        using var _ = reduced ? ReducedMotion.On() : null;
        var (window, page) = Loaded();
        var settings = page.GetControl<Sheet>("SettingsSheet");
        settings.IsOpen = true;
        TestFrames.Tick(Frames);

        Dismiss(window, page, path);
        TestFrames.Tick(Frames);

        Assert.False(settings.IsOpen);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(Phone, "click", false)]
    [InlineData(Phone, "escape", false)]
    [InlineData(Phone, "drag", false)]
    [InlineData(Tablet, "click", false)]
    [InlineData(Tablet, "escape", false)]
    [InlineData(Phone, "click", true)]
    [InlineData(Phone, "escape", true)]
    [InlineData(Phone, "drag", true)]
    public void TheDetailsRefuseToCloseWhileUnsavedChangesIsOn(int width, string path, bool reduced)
    {
        using var _ = reduced ? ReducedMotion.On() : null;
        var (window, page) = Loaded();
        Resize(page, width);
        var details = page.GetControl<Sheet>("DetailsSheet");
        details.IsOpen = true;
        TestFrames.Tick(4 * Frames);
        var open = details.Position.Value;
        page.GetControl<ToggleSwitch>("UnsavedChanges").IsChecked = true;

        Dismiss(window, page, path);
        TestFrames.Tick(4 * Frames);

        Assert.True(details.IsOpen);
        Assert.Equal(1, details.DetentIndex);
        Assert.Equal(open, details.Position.Value, 1);
        Assert.Equal(0, SceneHarness.At(details.Content!));
        Assert.Equal(1, details.Content!.Opacity);

        page.GetControl<ToggleSwitch>("UnsavedChanges").IsChecked = false;
        // A second click in the same place would be a double tap.
        Dismiss(window, page, path, 160);
        TestFrames.Tick(4 * Frames);

        Assert.False(details.IsOpen);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TheGrabHandleShowsOnlyOnTheBottomEdge()
    {
        var (window, page) = Loaded();
        var details = page.GetControl<Sheet>("DetailsSheet");
        var grab = details.Content!.GetVisualDescendants().OfType<Border>().Single(border => border.Classes.Contains("grab"));

        Assert.False(grab.IsVisible);
        Resize(page, Phone);
        Assert.True(grab.IsVisible);
        SceneHarness.Close(window);
    }

    private static void Dismiss(Window window, AdaptiveSheetPage page, string path, double outsideY = 80)
    {
        if (path == "escape")
        {
            window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            return;
        }
        var from = path == "click"
            ? page.GetControl<Border>("Stage").TranslatePoint(new Point(40, outsideY), window)!.Value
            : page.GetControl<DockPanel>("Details").TranslatePoint(new Point(40, 10), window)!.Value;
        window.MouseDown(from, MouseButton.Left);
        for (var i = 1; path == "drag" && i <= 10; i++)
        {
            window.MouseMove(from + new Vector(0, 30 * i));
            TestFrames.Tick();
        }
        window.MouseUp(path == "drag" ? from + new Vector(0, 300) : from, MouseButton.Left);
    }

    private static void AssertForm(Sheet sheet, Edge edge, double edgeSwipe)
    {
        Assert.Equal(edge, sheet.Edge);
        Assert.Equal(edgeSwipe, sheet.EdgeSwipe);
    }

    private static void Resize(AdaptiveSheetPage page, int width)
    {
        page.GetControl<TabStrip>("Widths").SelectedIndex = width;
        TestFrames.Tick(2);
    }

    private static (Window Window, AdaptiveSheetPage Page) Loaded()
    {
        var page = new AdaptiveSheetPage();
        return (SceneHarness.Show(page, 1280, 900, frames: 2), page);
    }
}
