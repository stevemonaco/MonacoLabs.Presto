using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Rendering;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using PrestoGallery.Showcase;
using PrestoGallery.ViewModels;
using PrestoGallery.Views;
using static PrestoGallery.Tests.NavScene;

namespace PrestoGallery.Tests;

/// <summary>The gallery's settings: the gear, the card in <see cref="MainView"/>'s modal, and the hotkeys that reach them from any page.</summary>
public sealed class GallerySettingsTests
{
    [AvaloniaFact]
    public void TheSidebarGearOpensTheCardAndItsCloseButtonClosesIt() => Wide((window, _) =>
    {
        var modal = SettingsModal(window);
        Assert.False(modal.IsOpen);
        Assert.False(Card(window).IsEffectivelyVisible);

        SceneHarness.Click(window, Named<Button>(window, "SettingsGear"));
        Assert.NotNull(Clipper(Card(window)));
        TestFrames.Tick(40);

        Assert.True(modal.IsOpen);
        Assert.True(Card(window).IsEffectivelyVisible);

        SceneHarness.Click(window, Card(window).GetControl<Button>("CloseButton"));
        Assert.False(modal.IsOpen);
    });

    [AvaloniaFact]
    public void TheSearchBoxHasItsOwnLineAboveDevToolsSettingsAndCollapse() => Wide((window, _) =>
    {
        var search = SceneHarness.Slot(Named<TextBox>(window, "SearchBox"), window);
        var icons = new[] { "DevToolsButton", "SettingsGear", "CollapsePane" }
            .Select(name => SceneHarness.Slot(Named<Button>(window, name), window)).ToList();

        Assert.All(icons, icon => Assert.True(icon.Top >= search.Bottom && icon.Center.Y == icons[0].Center.Y));
        Assert.True(icons[0].Right <= icons[1].Left && icons[1].Right <= icons[2].Left);
        Assert.Equal(search.Left, icons[0].Left, 1d);
        Assert.Equal(search.Right, icons[2].Right, 1d);
    });

    [AvaloniaFact]
    public void TheFreezeButtonClosesTheCardBeforeItFreezes() => Wide((window, _) =>
    {
        SceneHarness.Click(window, Named<Button>(window, "SettingsGear"));
        TestFrames.Tick(40);

        SceneHarness.Click(window, Card(window).GetControl<Button>("FreezeButton"));

        Assert.False(SettingsModal(window).IsOpen);
        Assert.Equal("UI thread frozen for 2 s", Named<TextBlock>(window, "HudText").Text);
    });

    [AvaloniaFact]
    public void CtrlUFreezesAndShiftDoesNot() => Wide((window, _) =>
    {
        window.KeyPress(Key.U, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.U, null);

        Assert.NotEqual("UI thread frozen for 2 s", Named<TextBlock>(window, "HudText").Text);

        window.KeyPress(Key.U, RawInputModifiers.Control, PhysicalKey.U, null);

        Assert.Equal("UI thread frozen for 2 s", Named<TextBlock>(window, "HudText").Text);
    });

    [AvaloniaFact]
    public void TheMotionPickerSetsReducedMotionAndItSurvivesNavigation() => Wide((window, gallery) =>
    {
        var picker = Card(window).GetControl<ListBox>("MotionPicker");
        Assert.Equal(1, picker.SelectedIndex);

        picker.SelectedIndex = 2;
        Assert.Equal(MotionPreference.Reduced, gallery.Motion);
        Assert.True(Presto.Defaults.ReducedMotion);
        Assert.True(gallery.HasCustomSettings);

        gallery.SelectedPage = Page("Storefront");
        gallery.SelectedPage = Page("Motion tokens");
        Assert.True(Presto.Defaults.ReducedMotion);

        picker.SelectedIndex = 1;
        Assert.False(Presto.Defaults.ReducedMotion);
        Assert.False(gallery.HasCustomSettings);
    });

    [AvaloniaFact]
    public void TheOsPreferenceIsShownWhicheverChoiceIsPicked() => Wide((window, gallery) =>
    {
        Assert.StartsWith("OS preference: ", gallery.SystemMotion);
        Assert.Contains(Card(window).GetVisualDescendants().OfType<TextBlock>(), block => block.Text == gallery.SystemMotion);

        gallery.Motion = MotionPreference.System;
        gallery.Motion = MotionPreference.Full;

        Assert.False(Presto.Defaults.ReducedMotion);
        Assert.StartsWith("OS preference: ", gallery.SystemMotion);
    });

    [AvaloniaFact]
    public void TheSpeedPickerSetsTheEngineSpeed() => Wide((window, gallery) =>
    {
        var picker = Card(window).GetControl<ListBox>("SpeedPicker");
        Assert.Equal(1d, picker.SelectedItem);

        picker.SelectedItem = 0.25;

        Assert.Equal(0.25, gallery.Speed);
        Assert.Equal(0.25, Presto.Engine.Speed);
        Assert.True(gallery.HasCustomSettings);
    });

    [AvaloniaFact]
    public void TheBracketHotkeysStepTheSpeedBetweenItsEndsAndSayWhatTheyDid() => Wide((window, gallery) =>
    {
        var hud = Named<Border>(window, "Hud");
        Assert.Equal(0, hud.Opacity);

        Press(window, Key.OemOpenBrackets, PhysicalKey.BracketLeft);

        Assert.Equal(0.5, Presto.Engine.Speed);
        Assert.Equal("Speed 0.5×", Named<TextBlock>(window, "HudText").Text);
        Assert.Equal(1, hud.Opacity);
        Assert.Equal(0.5, Card(window).GetControl<ListBox>("SpeedPicker").SelectedItem);

        for (var i = 0; i < 5; i++)
            Press(window, Key.OemCloseBrackets, PhysicalKey.BracketRight);
        Assert.Equal(MainViewModel.Speeds[^1], gallery.Speed);

        for (var i = 0; i < 9; i++)
            Press(window, Key.OemOpenBrackets, PhysicalKey.BracketLeft);
        Assert.Equal(MainViewModel.Speeds[0], gallery.Speed);
    });

    [AvaloniaFact]
    public void TheReadoutFadesAwayOnTheWallClockHoweverSlowTheEngineRuns() => Wide((window, _) =>
    {
        var hud = Named<Border>(window, "Hud");
        for (var i = 0; i < 3; i++)
            Press(window, Key.OemOpenBrackets, PhysicalKey.BracketLeft);
        Assert.Equal(0.1, Presto.Engine.Speed);
        Assert.Equal(1, hud.Opacity);

        TestFrames.Tick(120);

        Assert.Equal(0, hud.Opacity);
    });

    [AvaloniaFact]
    public void CtrlMSwitchesBetweenReducedAndFullMotion() => Wide((window, gallery) =>
    {
        Press(window, Key.M, PhysicalKey.M);
        Assert.Equal(MotionPreference.Reduced, gallery.Motion);
        Assert.True(Presto.Defaults.ReducedMotion);
        Assert.Equal("Reduced motion", Named<TextBlock>(window, "HudText").Text);

        Press(window, Key.M, PhysicalKey.M);
        Assert.Equal(MotionPreference.Full, gallery.Motion);
        Assert.False(Presto.Defaults.ReducedMotion);
        Assert.Equal("Full motion", Named<TextBlock>(window, "HudText").Text);
    });

    [AvaloniaFact]
    public void TheOverlayTogglesCombineAndFollowOverlaysSwitchedElsewhere() => Wide((window, gallery) =>
    {
        (string Name, RendererDebugOverlays Overlay)[] toggles =
        [
            ("FpsToggle", RendererDebugOverlays.Fps), ("DirtyRectsToggle", RendererDebugOverlays.DirtyRects),
            ("LayoutGraphToggle", RendererDebugOverlays.LayoutTimeGraph), ("RenderGraphToggle", RendererDebugOverlays.RenderTimeGraph),
        ];
        var shown = RendererDebugOverlays.None;
        foreach (var (name, overlay) in toggles)
        {
            Card(window).GetControl<ToggleButton>(name).IsChecked = true;
            Assert.Equal(shown |= overlay, window.RendererDiagnostics.DebugOverlays);
        }

        gallery.SelectedPage = Page("Effect shorthands");
        gallery.SelectedPage = Page("Storefront");
        Assert.Equal(shown, window.RendererDiagnostics.DebugOverlays);

        window.RendererDiagnostics.DebugOverlays = RendererDebugOverlays.DirtyRects;
        Assert.Equal([false, true, false, false], toggles.Select(toggle => Card(window).GetControl<ToggleButton>(toggle.Name).IsChecked == true));
    });

    [AvaloniaFact]
    public void DirtyRectsAreSeparateUntilUnitedWhichMovesTheGalleryToANewWindow()
    {
        TestFrames.Install();
        var gallery = new MainViewModel();
        var window = new MainWindow { DataContext = gallery, Width = 1000, Height = 700 };
        window.Show();
        TestFrames.Tick();
        var view = window.Content;
        Assert.True(App.Composition.UseRegionDirtyRectClipping);
        gallery.SelectedPage = Page("Stagger");
        gallery.ShowsDirtyRects = true;
        TestFrames.Tick();

        var union = Card(window).GetControl<ToggleButton>("UnionRectsToggle");
        Assert.False(union.IsChecked);
        Assert.False(gallery.HasCustomSettings);
        union.IsChecked = true;
        TestFrames.Tick();
        var next = Assert.IsType<MainWindow>(TopLevel.GetTopLevel((MainView)view!));

        try
        {
            Assert.False(App.Composition.UseRegionDirtyRectClipping);
            Assert.True(gallery.HasCustomSettings);
            Assert.NotSame(window, next);
            Assert.False(window.IsVisible);
            Assert.True(next.IsVisible);
            Assert.Equal(new Size(1000, 700), next.ClientSize);
            Assert.Equal("Stagger", gallery.SelectedPage?.Title);
            TestFrames.Tick(80);
            var chevron = next.GetVisualDescendants().OfType<Control>().First(control => control.Name == "Chevron" && control.IsEffectivelyVisible);
            Assert.Equal("90deg", PrestoAvalonia.Get(chevron, "Rotate")?.ToString());
            Assert.Equal(RendererDebugOverlays.DirtyRects, next.RendererDiagnostics.DebugOverlays);
        }
        finally
        {
            Card(next).GetControl<ToggleButton>("UnionRectsToggle").IsChecked = false;
            TestFrames.Tick();
            (TopLevel.GetTopLevel((MainView)view!) as Window)?.Close();
            PrestoAvalonia.MotionPreference = null;
        }

        Assert.True(App.Composition.UseRegionDirtyRectClipping);
    }

    [AvaloniaFact]
    public void CtrlGHidesTheOverlaysAndBringsBackTheOnesShownLast() => Wide((window, gallery) =>
    {
        Press(window, Key.G, PhysicalKey.G);
        Assert.Equal(RendererDebugOverlays.Fps, window.RendererDiagnostics.DebugOverlays);
        Assert.Equal("Overlays on", Named<TextBlock>(window, "HudText").Text);

        gallery.ShowsRenderGraph = true;
        Press(window, Key.G, PhysicalKey.G);
        Assert.Equal(RendererDebugOverlays.None, window.RendererDiagnostics.DebugOverlays);
        Assert.Equal("Overlays off", Named<TextBlock>(window, "HudText").Text);

        Press(window, Key.G, PhysicalKey.G);
        Assert.Equal(RendererDebugOverlays.Fps | RendererDebugOverlays.RenderTimeGraph, window.RendererDiagnostics.DebugOverlays);
    });

    [AvaloniaFact]
    public void TheShowAllCodeToggleReachesThePageHostAndLeavesTheGearUntinted() => Wide((window, gallery) =>
    {
        var host = Named<TransitioningContentControl>(window, "PageHost");
        var toggle = Card(window).GetControl<ToggleButton>("ShowAllCodeToggle");
        Assert.False(toggle.IsChecked);

        toggle.IsChecked = true;

        Assert.True(gallery.ShowsAllCode);
        Assert.True(SampleSection.GetShowAllCode(host));
        Assert.DoesNotContain("changed", Named<Button>(window, "SettingsGear").Classes);

        toggle.IsChecked = false;

        Assert.False(gallery.ShowsAllCode);
        Assert.False(SampleSection.GetShowAllCode(host));
    });

    [AvaloniaFact]
    public void CtrlEShowsAllCodeAndHidesItAgainAndShiftDoesNot() => Wide((window, gallery) =>
    {
        var hud = Named<TextBlock>(window, "HudText");
        window.KeyPress(Key.E, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.E, null);
        Assert.False(gallery.ShowsAllCode);
        Assert.True(string.IsNullOrEmpty(hud.Text));

        Press(window, Key.E, PhysicalKey.E);
        Assert.True(gallery.ShowsAllCode);
        Assert.Equal("All code shown", hud.Text);

        Press(window, Key.E, PhysicalKey.E);
        Assert.False(gallery.ShowsAllCode);
        Assert.Equal("Code as each page starts", hud.Text);
    });

    [AvaloniaFact]
    public void APageOpenedWhileAllCodeShowsHasItsCodeOpenUntilSwitchedOff() => Wide((window, gallery) =>
    {
        Press(window, Key.E, PhysicalKey.E);
        var section = new SampleSection { Header = "Sample", Code = new CodePanel { Code = "var x = 1;" } };

        gallery.SelectedPage = new GalleryPage("Test", "", () => section);
        TestFrames.Tick();
        Assert.True(section.IsCodeOpen);

        Press(window, Key.E, PhysicalKey.E);
        Assert.False(section.IsCodeOpen);
    });

    [AvaloniaFact]
    public void InAShortWindowTheCardScrollsToItsLastSetting() => With((window, _, _) =>
    {
        Press(window, Key.OemComma, PhysicalKey.Comma);
        TestFrames.Tick(40);
        var card = Card(window);
        Assert.True(card.Bounds.Height <= 360, $"The card is {card.Bounds.Height} tall in a 360 window.");

        var toggle = card.GetControl<ToggleButton>("RenderGraphToggle");
        toggle.BringIntoView();
        TestFrames.Tick(40);
        SceneHarness.Click(window, toggle);

        Assert.Equal(RendererDebugOverlays.RenderTimeGraph, window.RendererDiagnostics.DebugOverlays);
    }, width: 800, height: 360);

    [AvaloniaFact]
    public void CtrlCommaOpensAndClosesTheCard() => Wide((window, _) =>
    {
        Press(window, Key.OemComma, PhysicalKey.Comma);
        Assert.True(SettingsModal(window).IsOpen);

        Press(window, Key.OemComma, PhysicalKey.Comma);
        Assert.False(SettingsModal(window).IsOpen);
    });

    [AvaloniaFact]
    public void EscapeClosesTheCardBeforeItClearsTheSearch() => Wide((window, gallery) =>
    {
        gallery.SearchText = "drag";
        window.KeyPress(Key.F, RawInputModifiers.Control, PhysicalKey.F, null);
        Press(window, Key.OemComma, PhysicalKey.Comma);
        TestFrames.Tick(40);

        window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        TestFrames.Tick();

        Assert.False(SettingsModal(window).IsOpen);
        Assert.Equal("drag", gallery.SearchText);
    });

    [AvaloniaFact]
    public void ASlowedGalleryShowsTheCardAtOnce() => Wide((window, gallery) =>
    {
        gallery.Speed = 0.1;

        SceneHarness.Click(window, Named<Button>(window, "SettingsGear"));

        Assert.True(Card(window).IsEffectivelyVisible);
        Assert.Null(Clipper(Card(window)));
    });

    [AvaloniaFact]
    public void TheHeaderCarriesTheGearOnlyWhileTheSidebarIsHidden() => Wide((window, _) =>
    {
        var header = Named<Button>(window, "HeaderGear");
        Assert.False(header.IsVisible);
        Assert.True(Named<Button>(window, "SettingsGear").IsEffectivelyVisible);

        window.KeyPress(Key.B, RawInputModifiers.Control, PhysicalKey.B, null);
        TestFrames.Tick(30);
        Assert.True(header.IsEffectivelyVisible);

        SceneHarness.Click(window, header);
        Assert.True(SettingsModal(window).IsOpen);
        SettingsModal(window).Close();

        window.KeyPress(Key.B, RawInputModifiers.Control, PhysicalKey.B, null);
        TestFrames.Tick(30);
        Assert.False(header.IsVisible);
    });

    [AvaloniaFact]
    public void TheCompactPageHeaderCarriesTheGearAndTheCardHidesItsKeyHints() => With((window, gallery, _) =>
    {
        gallery.OpenFromNav(Page("Eases"));
        TestFrames.Tick(40);
        var header = Named<Button>(window, "HeaderGear");
        Assert.True(header.IsEffectivelyVisible);

        SceneHarness.Click(window, header);
        TestFrames.Tick(40);

        var card = Card(window);
        Assert.True(SettingsModal(window).IsOpen);
        Assert.InRange(card.Bounds.Width, 320, 400);
        Assert.DoesNotContain(card.GetVisualDescendants().OfType<Border>(), border => border.Classes.Contains("key") && border.IsEffectivelyVisible);
    }, width: 400, height: 850);

    private static void Wide(Action<Window, MainViewModel> test) => With((window, gallery, _) =>
    {
        try
        {
            test(window, gallery);
        }
        finally
        {
            gallery.Speed = 1;
        }
    });

    private static void Press(Window window, Key key, PhysicalKey physical)
    {
        window.KeyPress(key, RawInputModifiers.Control, physical, null);
        TestFrames.Tick();
    }

    private static Modal SettingsModal(Window window) => window.GetVisualDescendants().OfType<Modal>().Single(modal => modal.Name == "SettingsModal");

    // The modal's circular reveal clips the panel the card sits in.
    private static Control? Clipper(Control card) => card.GetVisualAncestors().OfType<Control>().FirstOrDefault(ancestor => ancestor.Clip is not null);

    private static SettingsCard Card(Window window) => window.GetVisualDescendants().OfType<SettingsCard>().Single();

    private static T Named<T>(Window window, string name) where T : Control =>
        window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);
}
