using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using Tempo.ViewModels;
using Tempo.Views;

namespace Tempo.Tests;

public sealed class SurfaceTests : TempoTestBase
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompactOpensDetailsAndSettingsInBottomSheets(bool reduced)
    {
        var (window, vm) = await ShowAsync(reduced, new Size(360, 780), "Write");
        var detail = Find<Sheet>(window, "DetailSheet");

        vm.OpenDetailCommand.Execute(vm.Tasks[0]);
        TestFrames.Tick(80);
        Assert.True(detail.IsOpen);
        Assert.Equal(Edge.Bottom, detail.Edge);
        Assert.Equal(0.5 * detail.Bounds.Height, detail.Position.Value, 1);
        Assert.Same(detail, Find<TaskDetail>(window, "Detail").FindAncestorOfType<Sheet>());
        vm.IsDetailOpen = false;
        TestFrames.Tick(30);
        Assert.False(detail.IsOpen);

        vm.OpenSettingsCommand.Execute(null);
        TestFrames.Tick();
        var settings = Find<Sheet>(window, "SettingsSheet");
        var rows = SettingsRows(window);
        Assert.True(settings.IsOpen);
        Assert.Equal((SheetPresentation.Edge, Edge.Bottom), (settings.Presentation, settings.Edge));
        Assert.Contains("open", Find<Button>(window, "NavSettings").Classes);
        Assert.Empty(window.GetVisualDescendants().OfType<FlyoutPresenter>());
        Assert.All(rows, row => Assert.True(row.Opacity < 1));
        TestFrames.Tick(50);
        Assert.All(rows, row => Assert.Equal(1, row.Opacity));

        vm.RequestClearCommand.Execute(null);
        TestFrames.Tick(40);
        Assert.True(Find<Modal>(window, "ConfirmModal").IsOpen);
        Assert.True(settings.IsOpen);
        vm.CancelConfirmCommand.Execute(null);
        TestFrames.Tick(40);
        Assert.True(vm.IsSettingsOpen);
        Assert.All(rows, row => Assert.True(row.IsEffectivelyVisible));

        window.Close();
        await vm.FlushAsync();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheSettingsRowsLeaveBeforeTheBottomSheetGlidesAway(bool reduced)
    {
        var (window, vm) = await ShowAsync(reduced, new Size(360, 780));
        vm.OpenSettingsCommand.Execute(null);
        TestFrames.Tick(100);
        var sheet = Find<Sheet>(window, "SettingsSheet");
        var rows = SettingsRows(window);
        var open = sheet.Position.Value;

        vm.IsSettingsOpen = false;
        if (!reduced)
        {
            TestFrames.Tick(6);
            Assert.True(rows[^1].Opacity < rows[0].Opacity);
            Assert.Equal(open, sheet.Position.Value);
            TestFrames.Tick(12);
            Assert.All(rows, row => Assert.Equal(0, row.Opacity));
            Assert.InRange(sheet.Position.Value, 1, open - 1);
            TestFrames.Tick(60);
        }

        AssertClosed(sheet, rows);
        window.Close();
        await vm.FlushAsync();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CrossingTheBreakpointMovesOpenDetailsAndSettings(bool reduced)
    {
        var (window, vm) = await ShowAsync(reduced, new Size(360, 780), "Write");
        var detail = Find<Sheet>(window, "DetailSheet");
        vm.OpenDetailCommand.Execute(vm.Tasks[0]);
        TestFrames.Tick(30);
        Assert.Equal(Edge.Bottom, detail.Edge);

        window.Width = 1100;
        TestFrames.Tick(30);
        Assert.True(vm.IsDetailOpen);
        Assert.True(detail.IsOpen);
        Assert.Equal(Edge.Right, detail.Edge);
        Assert.Same(detail, Find<TaskDetail>(window, "Detail").FindAncestorOfType<Sheet>());

        window.Width = 360;
        TestFrames.Tick(30);
        Assert.True(detail.IsOpen);
        Assert.Equal(Edge.Bottom, detail.Edge);
        vm.IsDetailOpen = false;
        vm.OpenSettingsCommand.Execute(null);
        TestFrames.Tick(30);

        var settings = Find<Sheet>(window, "SettingsSheet");
        Assert.Single(settings.GetVisualDescendants().OfType<SettingsFlyout>());

        window.Width = 1100;
        TestFrames.Tick(30);
        AssertSettingsOpen(window, vm, settings);
        var presenter = Assert.Single(window.GetVisualDescendants().OfType<FlyoutPresenter>());
        Assert.Single(presenter.GetVisualDescendants().OfType<SettingsFlyout>());
        Assert.Empty(settings.GetVisualDescendants().OfType<SettingsFlyout>());

        window.Width = 360;
        TestFrames.Tick(30);
        AssertSettingsOpen(window, vm, settings);
        Assert.Empty(window.GetVisualDescendants().OfType<FlyoutPresenter>());
        Assert.Single(settings.GetVisualDescendants().OfType<SettingsFlyout>());
        Assert.Equal((SheetPresentation.Edge, Edge.Bottom), (settings.Presentation, settings.Edge));

        window.Close();
        await vm.FlushAsync();
    }

    private static void AssertSettingsOpen(Window window, MainViewModel vm, Sheet settings)
    {
        Assert.True(vm.IsSettingsOpen);
        Assert.True(settings.IsOpen);
        Assert.Contains("open", Find<Button>(window, "SettingsButton").Classes);
        Assert.Contains("open", Find<Button>(window, "NavSettings").Classes);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheBottomBarsSettingsOpensTheSheetOverThePageWithoutMovingThePill(bool reduced)
    {
        var (window, vm) = await ShowAsync(reduced, new Size(360, 780), "Write");
        var nav = Find<ListBox>(window, "BottomNav");
        var button = Find<Button>(window, "NavSettings");
        Assert.True(button.IsEffectivelyVisible);
        Assert.False(Find<Button>(window, "SettingsButton").IsEffectivelyVisible);

        button.Command!.Execute(null);
        TestFrames.Tick(30);
        Assert.True(Find<Sheet>(window, "SettingsSheet").IsOpen);
        Assert.Equal(AppView.Focus, vm.CurrentView);
        Assert.Equal(AppView.Focus, nav.SelectedItem);

        window.Width = 1100;
        TestFrames.Tick(30);
        Assert.False(button.IsEffectivelyVisible);
        Assert.True(Find<Button>(window, "SettingsButton").IsEffectivelyVisible);

        window.Close();
        await vm.FlushAsync();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheCountdownMorphsInThePagesLayerUnderTheOpenSettingsSheet(bool reduced)
    {
        var (window, vm) = await ShowAsync(reduced, new Size(360, 780));
        vm.Focus.StartPauseCommand.Execute(null);
        vm.OpenSettingsCommand.Execute(null);
        TestFrames.Tick(60);
        var pages = Find<VisualLayerManager>(window, "Pages");
        var sheet = Find<Sheet>(window, "SettingsSheet");
        var shell = Assert.IsType<Grid>(pages.Parent);

        Time.Advance(TimeSpan.FromSeconds(1));
        Ticks.Raise();
        TestFrames.Tick(5);

        Assert.Equal(!reduced, Morph(ClockBlock(window)) is { } morph && pages.IsVisualAncestorOf(morph));
        Assert.Empty(AdornerLayer.GetAdornerLayer(window)!.Children);
        Assert.Equal(0, pages.ZIndex);
        Assert.True(shell.Children.IndexOf(pages) < shell.Children.IndexOf(sheet));
        window.Close();
        await vm.FlushAsync();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ARowLeavingAsTheConfirmDialogOpensIsGhostedInsideTheBlur(bool reduced)
    {
        var (window, vm) = await ShowSeededAsync(reduced);
        Find<ListBox>(window, "TagChips").SelectedIndex = 1;
        vm.RequestClearCommand.Execute(null);
        TestFrames.Tick(3);

        var backdrop = Find<Modal>(window, "ConfirmModal").Backdrop!;
        var ghosts = PagesOverlay(window).GetVisualDescendants().OfType<Image>().ToList();
        Assert.NotEmpty(ghosts);
        Assert.All(ghosts, ghost => Assert.True(backdrop.IsVisualAncestorOf(ghost)));
        Assert.IsType<BlurEffect>(backdrop.Effect);
        window.Close();
        await vm.FlushAsync();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AStepInTheSettingsSheetMorphsInTheSheetsOwnLayer(bool reduced)
    {
        var (window, vm) = await ShowAsync(reduced, new Size(360, 780));
        vm.OpenSettingsCommand.Execute(null);
        TestFrames.Tick(60);
        var number = Find<Stepper>(window, "WorkStepper").GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "Number");

        vm.WorkMinutes++;
        TestFrames.Tick(5);

        Assert.Equal(!reduced, Morph(number) is { } morph && Find<Sheet>(window, "SettingsSheet").IsVisualAncestorOf(morph));
        Assert.Empty(AdornerLayer.GetAdornerLayer(window)!.Children);
        window.Close();
        await vm.FlushAsync();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AtTheNarrowestTheToastFitsTheWindowAboveTheBottomBar(bool reduced)
    {
        var (window, vm) = await ShowAsync(reduced, new Size(320, 640), "Write");
        vm.SelectedTask = vm.Tasks[0];
        vm.DeleteSelectedCommand.Execute(null);
        TestFrames.Tick(30);

        var toast = window.GetVisualDescendants().OfType<Border>().Single(b => b.Classes.Contains("toast"));
        var top = toast.TranslatePoint(default, window)!.Value;
        Assert.InRange(top.X, 16, 16.5);
        Assert.Equal(320 - 32, toast.Bounds.Width, 0.5);
        Assert.True(top.Y + toast.Bounds.Height < Find<ListBox>(window, "BottomNav").TranslatePoint(default, window)!.Value.Y);

        window.Close();
        await vm.FlushAsync();
    }
}
