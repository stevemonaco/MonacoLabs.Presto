using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using Tempo.Model;
using Tempo.Motion;
using Tempo.ViewModels;
using Tempo.Views;

namespace Tempo.Tests;

public sealed class StatsViewTests : TempoTestBase
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SwitchingToStatsAndBackAttachesEachView(bool reduced)
    {
        var (window, vm) = await ShowAsync(reduced);
        Assert.Single(window.GetVisualDescendants().OfType<FocusView>());
        Assert.Empty(window.GetVisualDescendants().OfType<StatsView>());

        vm.CurrentView = AppView.Stats;
        TestFrames.Tick(60);
        Assert.Single(window.GetVisualDescendants().OfType<StatsView>());
        Assert.Empty(window.GetVisualDescendants().OfType<FocusView>());
        Assert.Equal(AppView.Stats, window.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "Switch").SelectedItem);

        vm.CurrentView = AppView.Focus;
        TestFrames.Tick(60);
        Assert.Single(window.GetVisualDescendants().OfType<FocusView>());
        Assert.Empty(window.GetVisualDescendants().OfType<StatsView>());
        window.Close();
        await vm.FlushAsync();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EachPageFadesOneWayAcrossTheSwapInBothDirections(bool reduced)
    {
        var (window, vm) = await ShowAsync(reduced);
        var host = window.GetVisualDescendants().OfType<TransitioningContentControl>().Single(t => t.Content is FocusViewModel);
        var presenters = host.GetVisualDescendants().OfType<ContentPresenter>().Where(p => p.TemplatedParent == host).ToList();

        foreach (var view in new[] { AppView.Stats, AppView.Focus, AppView.Stats, AppView.Focus })
        {
            var outgoing = presenters.Single(p => p.IsVisible && p.Child is not null);
            vm.CurrentView = view;
            TestFrames.Tick();
            var incoming = presenters.Single(p => p != outgoing);
            var (wasIn, wasOut) = (0d, 1d);
            for (var frame = 0; frame < 40; frame++)
            {
                var (nowIn, nowOut) = (DrawnOpacity(incoming), outgoing.IsVisible ? DrawnOpacity(outgoing) : 0);
                Assert.True(nowIn >= wasIn - 1e-3, $"{view} frame {frame}: the incoming page dropped from {wasIn} to {nowIn}");
                Assert.True(nowOut <= wasOut + 1e-3, $"{view} frame {frame}: the outgoing page rose from {wasOut} to {nowOut}");
                (wasIn, wasOut) = (nowIn, nowOut);
                TestFrames.Tick();
            }
            Assert.Equal((1d, false), (wasIn, outgoing.IsVisible));
        }
        window.Close();
        await vm.FlushAsync();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheSevenBarsEndAtTheirNormalizedHeightsOnEveryEntry(bool reduced)
    {
        var (window, vm) = await ShowAsync(reduced);
        var today = Time.GetUtcNow();
        vm.Sessions.Add(new SessionRecord(null, FocusMode.Focus, today.AddDays(-1), TimeSpan.FromMinutes(50), true));
        vm.Sessions.Add(new SessionRecord(null, FocusMode.Focus, today, TimeSpan.FromMinutes(25), true));

        for (var entry = 0; entry < 2; entry++)
        {
            vm.CurrentView = AppView.Stats;
            TestFrames.Tick(10);
            var busiest = Bars(window)[5];
            Assert.True(reduced ? busiest.Opacity < 1 : busiest.RenderTransform!.Value.M22 < .5);
            TestFrames.Tick(80);

            var bars = Bars(window);
            Assert.Equal(7, bars.Count);
            for (var i = 0; i < 7; i++)
            {
                Assert.Equal(vm.Stats.Days[i].Height * StatsView.ChartHeight, bars[i].Bounds.Height, 3);
                Assert.Equal(1, bars[i].Opacity);
                Assert.Equal(1, bars[i].RenderTransform?.Value.M22 ?? 1, 3);
            }
            Assert.Equal([0, 0, 0, 0, 0, 1, .5], vm.Stats.Days.Select(d => d.Height));

            vm.CurrentView = AppView.Focus;
            TestFrames.Tick(60);
        }
        window.Close();
        await vm.FlushAsync();
    }

    [AvaloniaFact]
    public async Task ReplacedBarsCollapseInDayOrder()
    {
        var (window, vm) = await ShowAsync(reduced: false);
        var today = Time.GetUtcNow();
        foreach (var (daysAgo, minutes) in new[] { (6, 10), (5, 60), (4, 25), (3, 5), (2, 45), (1, 15), (0, 30) })
            vm.Sessions.Add(new SessionRecord(null, FocusMode.Focus, today.AddDays(-daysAgo), TimeSpan.FromMinutes(minutes), true));
        vm.CurrentView = AppView.Stats;
        TestFrames.Tick(80);
        var days = vm.Stats.Days;

        vm.Sessions.Add(new SessionRecord(null, FocusMode.Focus, today, TimeSpan.FromMinutes(5), true));
        TestFrames.Tick();

        var ghosts = PagesOverlay(window).GetVisualDescendants().OfType<Image>().ToDictionary(g => g.DataContext!);
        var delays = days.Select(day => Assert.Single(MonacoLabs.Presto.Presto.GetAnimations(ghosts[day])).Delay).ToList();
        Assert.Equal(delays.Order(), delays);
        Assert.Equal(7, delays.Distinct().Count());
        window.Close();
        await vm.FlushAsync();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SwitchingMidSessionKeepsTheClockRunning(bool reduced)
    {
        var (window, vm) = await ShowAsync(reduced);
        vm.Focus.StartPauseCommand.Execute(null);

        vm.CurrentView = AppView.Stats;
        TestFrames.Tick(30);
        Time.Advance(TimeSpan.FromMinutes(5));
        Ticks.Raise();
        vm.CurrentView = AppView.Focus;
        TestFrames.Tick(60);

        Assert.True(vm.Focus.IsRunning);
        Assert.Equal("20:00", ClockText(window));
        var icon = window.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single(p => p.Name == "PlayPause");
        Assert.Equal(TempoMotion.PauseIcon.Bounds.Left, icon.Data!.Bounds.Left, 1);
        window.Close();
        await vm.FlushAsync();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheHeatmapDonutAndBestDaySettleRevealed(bool reduced)
    {
        var (window, vm) = await ShowStatsAsync(reduced);
        TestFrames.Tick(10);
        var cells = Cells(window);
        Assert.Equal(vm.Stats.Heatmap.Count, cells.Count);
        Assert.True(cells[0].Opacity < 1);
        var today = (Week: (cells.Count - 1) / 7, Day: (cells.Count - 1) % 7);
        Assert.All(cells, (cell, i) => Assert.Equal(
            reduced ? 0 : 150 + 28 * double.Hypot(today.Week - i / 7, today.Day - i % 7), Assert.Single(Presto.GetAnimations(cell)).Delay, .15));
        if (!reduced)
            Assert.True(cells[0].Opacity < cells[^1].Opacity && Drawn(Segments(window)[0])[1] < 1);
        TestFrames.Tick(90);

        Assert.All(Cells(window), c => Assert.Equal((1, 1), (c.Opacity, c.RenderTransform?.Value.M11 ?? 1)));
        Assert.Equal(vm.Stats.Segments.Select(s => s.End), Segments(window).Select(s => Drawn(s)[1]));
        Assert.All(Segments(window), s => Assert.Equal(1, s.Opacity));
        var bestDay = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "BestDay");
        Assert.Equal((true, 1, vm.Stats.BestDayText), (bestDay.IsEffectivelyVisible, bestDay.Opacity, bestDay.Text));
        window.Close();
        await vm.FlushAsync();
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SwitchingTheRangeEasesTheDonutToTheNewShares(bool reduced)
    {
        var (window, vm) = await ShowStatsAsync(reduced);
        TestFrames.Tick(90);
        var untagged = Segments(window)[^1];
        Assert.Equal(0, Drawn(untagged)[1]);

        window.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "RangeSwitch").SelectedItem = StatsRange.Week;
        TestFrames.Tick(5);
        Assert.Equal(StatsRange.Week, vm.Stats.Range);
        if (reduced)
            Assert.Equal(2 / 3d, Drawn(untagged)[1], 6);
        else
            Assert.InRange(Drawn(untagged)[1], .001, 2 / 3d - .01);
        TestFrames.Tick(60);

        Assert.Equal(vm.Stats.Segments.Select(s => s.End), Segments(window).Select(s => Drawn(s)[1]));
        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "50m");
        window.Close();
        await vm.FlushAsync();
    }

    /// <summary>On Stats with 25 minutes on a Code task today and 50 untagged three days ago.</summary>
    private async Task<(MainWindow Window, MainViewModel ViewModel)> ShowStatsAsync(bool reduced)
    {
        var (window, vm) = await ShowAsync(reduced, "Fix the build");
        vm.Tasks[0].Tag = TaskTag.Code;
        vm.Sessions.Add(new SessionRecord(null, FocusMode.Focus, Time.GetUtcNow().AddDays(-3), TimeSpan.FromMinutes(50), true));
        vm.Sessions.Add(new SessionRecord(vm.Tasks[0].Id, FocusMode.Focus, Time.GetUtcNow(), TimeSpan.FromMinutes(25), true));
        vm.CurrentView = AppView.Stats;
        return (window, vm);
    }

    private static List<Border> Cells(Window window) =>
        [.. window.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("heat"))];

    private static List<Ellipse> Segments(Window window) =>
        [.. window.GetVisualDescendants().OfType<Ellipse>().Where(e => e.Classes.Contains("donut-segment"))];

    private static double[] Drawn(Ellipse segment) => (double[])PrestoAvalonia.Get(segment, "Draw")!;

    private static List<Border> Bars(Window window) =>
        [.. window.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("bar"))];
}
