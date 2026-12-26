using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using Tempo.Model;
using Tempo.Motion;
using Tempo.ViewModels;
using Tempo.Views;

namespace Tempo.Tests;

public sealed class MainWindowTests : TempoTestBase
{
    public static TheoryData<int, int, bool> Sizes => new() { { 1100, 720, false }, { 1100, 720, true }, { 360, 780, false }, { 360, 780, true } };

    [AvaloniaTheory]
    [MemberData(nameof(Sizes))]
    public async Task ADayRunsFromTheIntroThroughTheTasksIntoABreak(int width, int height, bool reduced)
    {
        var (window, vm) = await ShowIntroAsync(Task.CompletedTask, reduced, size: new Size(width, height));
        TickUntilShell(window, 4000);
        TestFrames.Tick(60);
        Assert.Equal(width < 720, vm.IsCompact);
        Assert.Equal(vm.IsCompact, window.GetVisualDescendants().OfType<ShellView>().Single().Classes.Contains("compact"));
        Assert.Equal(vm.IsCompact, Find<ListBox>(window, "BottomNav").IsEffectivelyVisible);
        Assert.Equal(!vm.IsCompact, Find<ListBox>(window, "Switch").IsEffectivelyVisible);
        Assert.Equal(!vm.IsCompact, Find<TasksView>(window, "TasksPane").IsEffectivelyVisible);
        AssertHandoffLanded(window);
        Navigate(window, vm, AppView.Tasks);

        foreach (var title in new[] { "Write", "Review", "Ship" })
        {
            vm.NewTaskTitle = title;
            vm.AddTaskCommand.Execute(null);
            TestFrames.Tick(10);
        }
        var (write, review, ship) = (vm.Tasks[0], vm.Tasks[1], vm.Tasks[2]);
        TestFrames.Tick(30);

        vm.OpenDetailCommand.Execute(write);
        TestFrames.Tick(30);
        vm.IsDetailOpen = false;
        TestFrames.Tick(30);

        review.IsDone = true;
        TestFrames.Tick(10);
        Time.Advance(MainViewModel.DoneMoveDelay);
        TestFrames.Tick(30);

        vm.SelectedTask = ship;
        vm.DeleteSelectedCommand.Execute(null);
        TestFrames.Tick(30);
        vm.SelectedTask = write;
        Navigate(window, vm, AppView.Focus);

        vm.Focus.StartPauseCommand.Execute(null);
        Time.Advance(TimeSpan.FromMinutes(vm.WorkMinutes));
        Ticks.Raise();
        TestFrames.Tick(120);

        Assert.Equal([write], vm.Tasks);
        Assert.Equal([review], vm.DoneTasks);
        Assert.Equal(1, write.CompletedSessions);
        Assert.DoesNotContain(window.GetVisualDescendants().OfType<Border>(), b => b.Classes.Contains("task-row") && b.DataContext == ship);
        Assert.Empty(PagesOverlay(window).Children);
        Assert.Equal(FocusMode.ShortBreak, vm.Focus.Mode);
        Assert.Equal(.45, Find<Border>(window, "TasksColumn").Opacity, 2);
        var accent = window.GetVisualDescendants().OfType<Border>().First(b => b.Classes.Contains("accent-bg"));
        Assert.Equal(TempoMotion.ShortBreakAccent, Assert.IsAssignableFrom<ISolidColorBrush>(accent.Background).Color);
        var detail = Find<Sheet>(window, "DetailSheet");
        Assert.False(detail.IsOpen);
        Assert.Equal(0, detail.Position.Value);

        window.Close();
        await vm.FlushAsync();
    }

    [AvaloniaTheory]
    [MemberData(nameof(Sizes))]
    public async Task TheSampleDataSurvivesAFilterASessionAStatsVisitAClearAndARestore(int width, int height, bool reduced)
    {
        var (window, vm) = await ShowIntroAsync(Task.CompletedTask, reduced, firstRun: true, new Size(width, height));
        TickUntilShell(window, 4000);
        TestFrames.Tick(60);
        AssertHandoffLanded(window);
        var overlay = OverlayLayer.GetOverlayLayer(window)!;
        var overlays = overlay.Children.Count;
        Assert.Equal((12, 4), (vm.Tasks.Count, vm.DoneTasks.Count));
        Navigate(window, vm, AppView.Tasks);
        AssertRowsWhole(window);

        var chips = Find<ListBox>(window, "TagChips");
        chips.SelectedIndex = 1 + (int)TaskTag.Code;
        TestFrames.Tick(40);
        Assert.Equal(vm.Tasks.Where(t => t.Tag == TaskTag.Code), vm.VisibleTasks);
        Assert.InRange(vm.VisibleTasks.Count, 1, 11);
        chips.SelectedIndex = 0;
        TestFrames.Tick(90);
        Assert.Equal(vm.Tasks, vm.VisibleTasks);
        AssertRowsWhole(window);

        Navigate(window, vm, AppView.Focus);
        var label = Find<TextBlock>(window, "StartLabel");
        vm.Focus.StartPauseCommand.Execute(null);
        Time.Advance(TimeSpan.FromSeconds(3));
        Ticks.Raise();
        TestFrames.Tick(60);
        Assert.Equal("24:57", ClockText(window));
        Assert.False(label.IsVisible);
        vm.Focus.StartPauseCommand.Execute(null);
        TestFrames.Tick(60);
        Assert.Equal("Resume", label.Text);

        Navigate(window, vm, AppView.Stats);
        TestFrames.Tick(40);
        var cells = window.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("heat")).ToList();
        Assert.Equal(vm.Stats.Heatmap.Count, cells.Count);
        Assert.All(cells, c => Assert.Equal(1, c.Opacity));
        var segments = window.GetVisualDescendants().OfType<Ellipse>().Where(e => e.Classes.Contains("donut-segment"));
        Assert.Equal(vm.Stats.Segments.Select(s => s.End), segments.Select(s => ((double[])PrestoAvalonia.Get(s, "Draw")!)[1]));
        Navigate(window, vm, AppView.Focus);
        Assert.Equal("24:57", ClockText(window));

        OpenConfirm(vm, vm.RequestClearCommand);
        Hold(window);
        TestFrames.Tick(120);
        Assert.Equal((0, 0, 0), (vm.Tasks.Count, vm.DoneTasks.Count, vm.Sessions.Count));
        Assert.Equal("25:00", ClockText(window));

        OpenConfirm(vm, vm.RequestRestoreCommand);
        Hold(window);
        TestFrames.Tick(60);
        Assert.Equal((12, 4), (vm.Tasks.Count, vm.DoneTasks.Count));
        Assert.NotEmpty(vm.Sessions);
        Navigate(window, vm, AppView.Tasks);
        AssertRowsWhole(window);
        Assert.False(Find<Modal>(window, "ConfirmModal").IsOpen);
        Assert.Empty(window.GetVisualDescendants().OfType<FlyoutPresenter>());
        Assert.Equal(overlays, overlay.Children.Count);
        Assert.Empty(PagesOverlay(window).Children);

        window.Close();
        await vm.FlushAsync();
        var saved = await new TempoStore(Root).LoadAsync();
        Assert.Equal((12, vm.Sessions.Count), (saved.Tasks.Count(t => !t.IsDone), saved.Sessions.Count));
    }

    [AvaloniaTheory]
    [MemberData(nameof(Sizes))]
    public async Task ReturningToFocusAfterTheIntroShowsTheRingAtRest(int width, int height, bool reduced)
    {
        var connected = 0;
        Presto.Engine.Diagnostics.Enabled = true;
        Presto.Engine.Diagnostics.TimerCreated += Count;
        var (window, vm) = await ShowIntroAsync(Task.CompletedTask, reduced, size: new Size(width, height));
        TickUntilShell(window, 4000);
        TestFrames.Tick(60);
        Assert.True(connected > 2, "Nothing entered around the ring and wordmark flights.");
        connected = 0;
        var ring = Find<ProgressRing>(window, "Ring");

        Navigate(window, vm, AppView.Stats);
        // Moves the ring's slot, since a flight back onto the same one would not move and so go unseen.
        window.Height -= 60;
        Navigate(window, vm, AppView.Focus);
        Presto.Engine.Diagnostics.TimerCreated -= Count;

        Assert.Equal(0, connected);
        Assert.NotSame(ring, Find<ProgressRing>(window, "Ring"));
        AssertHandoffLanded(window);
        window.Close();
        await vm.FlushAsync();

        void Count(MonacoLabs.Presto.Timer timer)
        {
            if (timer.Origin == "Connected")
                connected++;
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task APageSwapDuringTheHandoffEndsAtFullOpacity(bool reduced)
    {
        var (window, vm) = await ShowIntroAsync(Task.CompletedTask, reduced);
        TickUntilShell(window, 4000);
        TestFrames.Tick(5);
        Assert.InRange(DrawnOpacity(Find<Border>(window, "TasksColumn")), 0, .99);

        vm.CurrentView = AppView.Stats;
        TestFrames.Tick();
        var stats = window.GetVisualDescendants().OfType<StatsView>().Single().GetVisualParent()!;
        var focus = window.GetVisualDescendants().OfType<FocusView>().Single().GetVisualParent()!;
        var drawn = 0d;
        for (var i = 0; i < 60 && focus.IsVisible; i++)
        {
            drawn = DrawnOpacity(stats);
            TestFrames.Tick();
        }

        // Read before the swap ends, which would put the page at full opacity from anywhere.
        Assert.False(focus.IsVisible);
        Assert.Equal(1, drawn, .02);
        Assert.Equal(1, DrawnOpacity(stats));
        window.Close();
        await vm.FlushAsync();
    }

    [AvaloniaFact]
    public async Task TheMotionSettingReachesTheFlagThroughTheWindowBinding()
    {
        var (window, vm) = await ShowAsync(reduced: false);

        vm.Motion = MotionPreference.Reduced;
        Assert.True(Presto.Defaults.ReducedMotion);
        TestApp.SystemReducedMotion = true;
        vm.Motion = MotionPreference.System;
        Assert.True(Presto.Defaults.ReducedMotion);
        vm.Motion = MotionPreference.Full;
        Assert.False(Presto.Defaults.ReducedMotion);
        window.Close();
        await vm.FlushAsync();

        Assert.Equal(MotionPreference.Full, (await new TempoStore(Root).LoadAsync()).Settings.Motion);
    }

    [AvaloniaFact]
    public async Task AnOsChangeUnderSystemRedriftsTheBackdrop()
    {
        var drifts = new List<MonacoLabs.Presto.Timer>();
        Presto.Engine.Diagnostics.Enabled = true;
        Presto.Engine.Diagnostics.TimerCreated += Record;
        var (window, vm) = await ShowAsync(reduced: false);
        Presto.Engine.Diagnostics.TimerCreated -= Record;
        vm.Motion = MotionPreference.System;
        TestFrames.Tick(2);
        Assert.Equal([26000, 33000, 39000, 21000], drifts.Select(drift => drift.IterationDuration));
        Assert.All(drifts, drift => Assert.False(drift.Canceled));

        TestApp.SystemReducedMotion = true;
        PrestoAvalonia.RefreshSystemReducedMotion();

        Assert.True(Presto.Defaults.ReducedMotion);
        Assert.All(drifts, drift => Assert.True(drift.Canceled));
        window.Close();
        await vm.FlushAsync();

        void Record(MonacoLabs.Presto.Timer timer)
        {
            if (timer is MonacoLabs.Presto.Animation { Origin: "Animate" } drift && drift.IterationDuration > 20000)
                drifts.Add(drift);
        }
    }

    // Wide has no Tasks page: the list sits beside every page.
    private static void Navigate(Window window, MainViewModel vm, AppView view)
    {
        if (view == AppView.Tasks && !vm.IsCompact)
            return;
        Find<ListBox>(window, vm.IsCompact ? "BottomNav" : "Switch").SelectedItem = view;
        TestFrames.Tick(60);
        Assert.Equal(view, vm.CurrentView);
    }

    private static void AssertHandoffLanded(Window window)
    {
        Assert.Empty(window.GetVisualDescendants().OfType<IntroView>());
        Assert.Empty(OverlayLayer.GetOverlayLayer(window)!.GetVisualDescendants().OfType<Image>());
        Assert.Empty(PagesOverlay(window).Children);
        var wordmark = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Classes.Contains("wordmark"));
        var ring = Find<ProgressRing>(window, "Ring");
        foreach (var landed in new Control[] { wordmark, ring })
        {
            var slot = new Rect(landed.TranslatePoint(default, window)!.Value, landed.Bounds.Size);
            Assert.True(new Rect(window.Bounds.Size).Contains(slot), $"{landed} at {slot}");
            Assert.True(landed.IsEffectivelyVisible);
            Assert.Equal(1, landed.Opacity);
        }
    }

    private static void AssertRowsWhole(Window window)
    {
        var rows = Rows(window).ToList();
        Assert.NotEmpty(rows);
        Assert.All(rows, row => Assert.Equal((1, true), (row.Opacity, row.RenderTransform?.Value.IsIdentity ?? true)));
    }
}
