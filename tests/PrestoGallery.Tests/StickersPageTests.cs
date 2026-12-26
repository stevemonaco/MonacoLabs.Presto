using System.Collections.Specialized;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Tests;
using PrestoGallery.Showcase;
using PrestoGallery.Showcase.Pages;

namespace PrestoGallery.Tests;

public sealed class StickersPageTests
{
    [AvaloniaTheory]
    [InlineData("Leaf", 1000)]
    [InlineData("Peak", 1000)]
    [InlineData("Leaf", 480)]
    [InlineData("Moon", 360)]
    public async Task AStickerFliesSmoothlyIntoTheExactRectangleOfTheOneThatReplacesIt(string name, double widthInFlight)
    {
        var (page, window) = Show();
        var place = Place(page, name);
        Rect? last = null;
        ((Panel)place.Content!).Children.CollectionChanged += (_, e) =>
        {
            if (e.Action == NotifyCollectionChangedAction.Add)
                last = Drawn(Assert.Single(Flyers(page)), page.GetControl<Panel>("Sheet"));
        };

        SceneHarness.Click(window, place);
        var large = Assert.Single(Flyers(page));
        Assert.Equal(280, large.Bounds.Width);
        await SceneHarness.Pump(() => large.Bounds.Width < 280, 400);
        Assert.Equal(280, Drawn(large, page).Width, 2d);
        Assert.True(Point.Distance(SceneHarness.Center(page.GetControl<Panel>("Sheet"), page), Drawn(large, page).Center) < 2, "The flight starts with a jump");
        TestFrames.Tick(10);
        window.Width = widthInFlight;
        Assert.Empty(Earned(place));
        await SceneHarness.Settle(200);

        Assert.Empty(Flyers(page));
        // Measured inside the button, whose own press animation runs on the wall clock.
        Assert.Equal(new Rect(place.Bounds.Size), Drawn(Assert.Single(Earned(place)), place));
        Assert.Equal(widthInFlight == 1000, place.Bounds.Width == 160);
        Assert.True(Point.Distance(place.Bounds.TopLeft, last!.Value.TopLeft) < .01 && Point.Distance(place.Bounds.BottomRight, last.Value.BottomRight) < .01, $"{last} is not at {place.Bounds}");
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(20)]
    [InlineData(170)]
    public async Task EarningASecondUnderTheFirstLeavesBothOnTheSheet(int frames)
    {
        var (page, window) = Show();
        var (sun, moon) = (Place(page, "Sun"), Place(page, "Moon"));
        SceneHarness.Click(window, sun);
        TestFrames.Tick(frames);
        Assert.Single(Flyers(page));
        if (frames == 20)
            Assert.True(Drawn(Flyers(page).Single(), window).Contains(SceneHarness.Center(moon, window)));

        SceneHarness.Click(window, moon);

        AssertStill(Assert.Single(Earned(sun)), "Moon");
        Assert.Single(Flyers(page));
        await SceneHarness.Settle(400);
        Assert.Empty(Flyers(page));
        Assert.Single(Earned(sun));
        AssertStill(Assert.Single(Earned(moon)), "Sun");
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData("Leaf", "Leaf")]
    [InlineData("Sun", "Moon")]
    public async Task AnEarnedStickerReplaysInPlaceWithoutAFlight(string name, string icon)
    {
        var (page, window) = Show();
        var place = Place(page, name);
        SceneHarness.Click(window, place);
        await SceneHarness.Settle(400);
        var sticker = Assert.Single(Earned(place));
        AssertStill(sticker, icon);

        SceneHarness.Click(window, place);

        Assert.Equal(0, sticker.Icon.Opacity);
        for (var i = 0; i < 400 && Presto.Engine.IsRunning; i++)
        {
            Assert.Empty(Flyers(page));
            Assert.Same(sticker, Assert.Single(Earned(place)));
            TestFrames.Tick();
        }
        AssertStill(sticker, icon);
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(20)]
    [InlineData(200)]
    [InlineData(400)]
    public async Task StartOverEmptiesTheSheetAlsoMidPlay(int frames)
    {
        var (page, window) = Show();
        SceneHarness.Click(window, Place(page, "Wave"));
        TestFrames.Tick(10);
        SceneHarness.Click(window, Place(page, "Moon"));
        TestFrames.Tick(frames);

        SceneHarness.Click(window, page.GetLogicalDescendants().OfType<Button>().Single(button => button.Content as string == "Start over"));

        Assert.All(Places(page), place => Assert.Empty(Earned(place)));
        Assert.Empty(Flyers(page));
        await SceneHarness.Settle();
        Assert.False(Presto.Engine.IsRunning);
        Assert.All(Places(page), place => Assert.EndsWith("not earned", AutomationProperties.GetName(place)));
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData("Leaf", 10)]
    [InlineData("Sun", 40)]
    [InlineData("Sun", -10)]
    [InlineData("Sun", -50)]
    public async Task LeavingThePageAtAnyMomentLeavesNothingBehind(string name, int frames)
    {
        var (page, window) = Show();
        var flights = page.GetControl<Panel>("Flights");
        SceneHarness.Click(window, Place(page, name));
        // A negative count is from takeoff, so past the flight's 44 frames the sticker has landed and morphs.
        if (frames < 0)
            await SceneHarness.Pump(() => flights.Children[0].Bounds.Width < 280, 400);
        TestFrames.Tick(Math.Abs(frames));
        if (frames == 40)
            Assert.NotEmpty(SceneHarness.ParticleOverlays(window));
        Assert.Equal(frames == -50 ? 0 : 1, flights.Children.Count);

        window.Content = null;

        Assert.Empty(flights.Children);
        await SceneHarness.Settle(100);
        Assert.False(Presto.Engine.IsRunning);
        Assert.False(CompositorClock.IsAnimating());
        Assert.Empty(SceneHarness.ParticleOverlays(window));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public async Task ReducedAStickerFadesInOnItsPlaceCompleteAndSoDoesItsReplay()
    {
        using var reduced = ReducedMotion.On();
        var (page, window) = Show();

        foreach (var name in new[] { "Sun", "Flame" })
        {
            var place = Place(page, name);
            for (var tap = 0; tap < 2; tap++)
            {
                SceneHarness.Click(window, place);
                var sticker = Assert.Single(Earned(place));
                Assert.InRange(sticker.Opacity, 0, .5);
                for (var i = 0; i < 60 && Presto.Engine.IsRunning; i++)
                {
                    Assert.Empty(Flyers(page));
                    Assert.Equal(1, SceneHarness.At((Control)place.Content!, "Scale"));
                    TestFrames.Tick();
                }
                AssertStill(sticker, name);
            }
        }
        await SceneHarness.Settle();
        SceneHarness.Close(window);
    }

    [AvaloniaTheory]
    [InlineData(PhysicalKey.Enter)]
    [InlineData(PhysicalKey.Space)]
    public async Task TabReachesEveryPlaceAndAKeyEarnsItsStickerAndRenamesIt(PhysicalKey key)
    {
        var (page, window) = Show();
        var reached = new List<string?>();
        for (var i = 0; i < 12 && reached.Count < 6; i++)
        {
            window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.None);
            if (window.FocusManager!.GetFocusedElement() is Button { Tag: StickerKind } focused)
                reached.Add(AutomationProperties.GetName(focused));
        }
        Assert.Equal(["Sun sticker, not earned", "Leaf sticker, not earned", "Wave sticker, not earned", "Peak sticker, not earned", "Moon sticker, not earned", "Flame sticker, not earned"], reached);

        window.KeyPressQwerty(key, RawInputModifiers.None);
        window.KeyReleaseQwerty(key, RawInputModifiers.None);
        await SceneHarness.Settle(400);

        Assert.Single(Earned(Place(page, "Flame")));
        Assert.Equal("Flame sticker, earned", AutomationProperties.GetName(Place(page, "Flame")));
        Assert.Equal("Moon sticker, not earned", AutomationProperties.GetName(Place(page, "Moon")));
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void OnAPhoneThePlacesAndTheLargeStickerFitTheSheet()
    {
        var (page, window) = Show(360);
        var sheet = page.GetControl<Panel>("Sheet");
        var slot = new Rect(sheet.Bounds.Size);
        Assert.InRange(SceneHarness.Slot(sheet, window).Right, 0, 360);
        Assert.All(Places(page), place => Assert.True(slot.Contains(Drawn(place, sheet))));
        Assert.Equal(2, Places(page).Select(place => place.Bounds.X).Distinct().Count());

        SceneHarness.Click(window, Place(page, "Sun"));
        TestFrames.Tick(60);

        Assert.True(slot.Contains(Assert.Single(Flyers(page)).Bounds));
        Assert.True(Flyers(page).Single().Bounds.Width > Place(page, "Sun").Bounds.Width);
        SceneHarness.Close(window);
    }

    private static (StickersPage Page, Window Window) Show(double width = 1000)
    {
        var page = new StickersPage();
        return (page, SceneHarness.Show(page, width, 900, frames: 2));
    }

    private static Button[] Places(StickersPage page) => [.. page.GetControl<UniformGrid>("Places").Children.Cast<Button>()];

    private static Button Place(StickersPage page, string name) => Places(page).Single(place => ((StickerKind)place.Tag!).Name == name);

    private static IEnumerable<Sticker> Earned(Button place) => ((Panel)place.Content!).Children.OfType<Sticker>();

    private static IEnumerable<Sticker> Flyers(StickersPage page) => page.GetControl<Panel>("Flights").Children.OfType<Sticker>();

    private static Rect Drawn(Control control, Visual over) => new Rect(control.Bounds.Size).TransformToAABB(control.TransformToVisual(over)!.Value);

    private static void AssertStill(Sticker sticker, string icon)
    {
        Assert.Equal(1, sticker.Opacity);
        Assert.Equal(1, SceneHarness.At(sticker, "Scale"));
        Assert.Equal(1, sticker.Icon.Opacity);
        Assert.Same(StickerKind.All.Single(kind => kind.Name == icon).Outline, sticker.Icon.Data);
    }
}
