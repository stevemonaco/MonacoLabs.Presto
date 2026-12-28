using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.DevTools;

namespace MonacoLabs.Presto.Tests;

public sealed class DevToolsHighlightTests : BridgeTestBase, IDisposable
{
    private readonly Border _box = Box();
    private readonly Border _other = Box();
    private readonly Window _window = new() { Width = 900, Height = 500 };
    private readonly DevToolsPanel _panel;

    public DevToolsHighlightTests()
    {
        _box.Name = "Hero";
        _other.Margin = new Thickness(100, 0, 0, 0);
        _window.Content = new Panel { Children = { _box, _other } };
        _window.Show();
        PrestoDevTools.Open(_window);
        Dispatcher.UIThread.RunJobs();
        _panel = PrestoDevTools.PanelOf(_window)!;
    }

    private TickableList List => _panel.List;

    public void Dispose()
    {
        PrestoDevTools.Close(_window);
        _window.Close();
    }

    [AvaloniaFact]
    public void TheOutlineMatchesTheTargetsTransformedBoundsInTopLevelCoordinates()
    {
        var animation = Seeked(_box, new AvaloniaAnimationParams { ["X"] = 30, ["Y"] = 20, ["Scale"] = 2 }, 0.5);
        _window.UpdateLayout();
        List.Refresh();
        List.Rows.SelectedItem = RowOf(animation);

        _panel.Highlighter.Update(_window, null, List.SelectedRow);

        Assert.Equal(new Rect(2.5, -2.5, 75, 75), Assert.Single(_panel.Highlighter.Outlines));
    }

    [AvaloniaFact]
    public void HoveringARowAddsTheAdornerAndLeavingRemovesIt()
    {
        var animation = Presto.Animate(_box, new AvaloniaAnimationParams { ["Opacity"] = 0, Duration = 1000 });
        List.Refresh();
        _window.UpdateLayout();
        var layer = AdornerLayer.GetAdornerLayer(_box)!;

        _window.MouseMove(Center((Control)List.Rows.ContainerFromIndex(0)!, _window));
        Assert.Same(animation, List.HoveredRow?.Timer);
        _panel.Highlighter.Update(_window, List.HoveredRow, List.SelectedRow);
        Assert.Contains(_panel.Highlighter, layer.Children);

        _window.MouseMove(new Point(450, 10));
        Assert.Null(List.HoveredRow);
        _panel.Highlighter.Update(_window, List.HoveredRow, List.SelectedRow);
        Assert.DoesNotContain(_panel.Highlighter, layer.Children);
    }

    [AvaloniaFact]
    public void HoveringARenderThreadEntryOutlinesItsHostUntilThePointerOrTheEntryLeaves()
    {
        var host = new ShaderCanvas
        {
            Width = 40, Height = 30, Margin = new Thickness(200, 10, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        };
        var content = (Panel)_window.Content!;
        content.Children.Add(host);
        List.RenderThread.Toggle.IsChecked = true;
        _panel.Refresh();
        _window.UpdateLayout();
        var layer = AdornerLayer.GetAdornerLayer(_box)!;
        var entry = Center(Assert.Single(List.RenderThread.Entries.Children), _window);

        _window.MouseMove(entry);
        _panel.Refresh();
        Assert.Equal(new Rect(200, 10, 40, 30), Assert.Single(_panel.Highlighter.Outlines));
        Assert.Contains(_panel.Highlighter, layer.Children);

        _window.MouseMove(new Point(450, 10));
        _panel.Refresh();
        Assert.Empty(_panel.Highlighter.Outlines);
        Assert.DoesNotContain(_panel.Highlighter, layer.Children);

        _window.MouseMove(entry);
        _panel.Refresh();
        Assert.Contains(_panel.Highlighter, layer.Children);
        content.Children.Remove(host);
        _panel.Refresh();
        Assert.DoesNotContain(_panel.Highlighter, layer.Children);
    }

    [AvaloniaFact]
    public void PickModeFiltersTheListToTheClickedControlsAnimationsIncludingPausedOnes()
    {
        var running = Presto.Animate(_box, new AvaloniaAnimationParams { ["Opacity"] = 0, Duration = 1000 });
        var paused = Presto.Animate(_box, new AvaloniaAnimationParams { ["X"] = 100, Duration = 1000 }).Pause();
        Presto.Animate(_other, new AvaloniaAnimationParams { ["Opacity"] = 0, Duration = 1000 });
        var reached = false;
        _box.PointerPressed += (_, _) => reached = true;

        List.Pick.Toggle.IsChecked = true;
        _window.MouseDown(Center(_box, _window), MouseButton.Left);
        _window.MouseUp(Center(_box, _window), MouseButton.Left);
        List.Refresh();

        Assert.False(reached);
        Assert.False(List.Pick.Toggle.IsChecked);
        Assert.Same(_box, List.Pick.Picked);
        Assert.Equal(new HashSet<Timer?> { running, paused }, List.Items.Select(row => row.Timer).ToHashSet());
    }

    [AvaloniaFact]
    public void TheSpringsPanelListsAnActiveSpring()
    {
        var source = Presto.CreateMotionValue();
        var follower = source.Spring(new Spring(stiffness: 100, damping: 10));
        source.Set(100);
        Frames.Advance(16);

        _panel.Springs.Refresh();

        var row = Assert.IsType<Grid>(Assert.Single(_panel.Springs.Children));
        var texts = row.Children.OfType<TextBlock>().Select(text => text.Text).ToList();
        Assert.Equal("Motion value (spring)", texts[0]);
        Assert.Equal("100", texts[2]);
        Assert.True(follower.IsAnimating);
    }

    [AvaloniaFact]
    public void TheSpringsPageReplacesTheListAndItsButtonCountsTheSprings()
    {
        Assert.False(_panel.Springs.IsEffectivelyVisible);
        Assert.Equal("Springs", _panel.SpringsPage.Content);
        _box.CreateAnimatable(new AvaloniaAnimatableParams { ["Width"] = 500 });

        _panel.SpringsPage.IsChecked = true;
        for (var i = 0; i < 2; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        Assert.Equal("Springs 1", _panel.SpringsPage.Content);
        Assert.False(_panel.AnimationsPage.IsChecked);
        Assert.True(_panel.Springs.IsEffectivelyVisible);
        Assert.False(List.IsEffectivelyVisible);
        Assert.False(List.Filters.IsEffectivelyVisible);

        _panel.AnimationsPage.IsChecked = true;
        Assert.True(List.IsEffectivelyVisible);
        Assert.False(_panel.Springs.IsEffectivelyVisible);
    }

    [AvaloniaFact]
    public void AnAnimatableRetargetedWhileFrozenShowsItsNewTarget()
    {
        var animatable = _box.CreateAnimatable(new AvaloniaAnimatableParams { ["Width"] = 500 });
        Tween tween = null!;
        foreach (var each in animatable.Animations.Values.Single().Tweens)
            tween = each;
        Presto.Engine.Freeze();
        animatable.Set("Width", 80);
        int? shown = null;
        Assert.True(TickableRow.ValuesMoved(tween, ref shown));
        Assert.False(TickableRow.ValuesMoved(tween, ref shown));
        _panel.Springs.Refresh();

        animatable.Set("Width", 120);
        _panel.Springs.Refresh();

        Assert.True(TickableRow.ValuesMoved(tween, ref shown));
        Assert.Contains("→ 120, now ", TickableRow.Values(tween));
        var row = Assert.IsType<Grid>(Assert.Single(_panel.Springs.Children));
        Assert.Equal("120", row.Children.OfType<TextBlock>().ElementAt(2).Text);
    }

    [AvaloniaFact]
    public void TargetsThatDoNotResolveToAVisualGetNoOutline()
    {
        var brush = new SolidColorBrush(Colors.Red);
        var timeline = Presto.CreateTimeline(new TimelineParams())
            .Add(brush, new AvaloniaAnimationParams { ["Opacity"] = 0, Duration = 100 })
            .Add(_box, new AvaloniaAnimationParams { ["Opacity"] = 0, Duration = 100 });
        _window.UpdateLayout();
        List.Refresh();
        List.Rows.SelectedItem = RowOf(timeline);

        _panel.Highlighter.Update(_window, null, List.SelectedRow);

        Assert.Equal(new Rect(0, 0, 50, 50), Assert.Single(_panel.Highlighter.Outlines));
    }

    [AvaloniaFact]
    public void TheSpringsPanelDropsSettledRowsAndHidesWhenEmpty()
    {
        var source = Presto.CreateMotionValue();
        var follower = source.Spring(new Spring(stiffness: 100, damping: 10));
        source.Set(100);
        Frames.Advance(16);
        _panel.Springs.Refresh();
        Assert.Single(_panel.Springs.Children);
        Assert.True(_panel.Springs.IsVisible);

        RunUntil(() => !follower.IsAnimating, max: 20000);
        _panel.Springs.Refresh();

        Assert.False(follower.IsAnimating);
        Assert.Empty(_panel.Springs.Children);
        Assert.False(_panel.Springs.IsVisible);
    }

    private TickableRow RowOf(Timer timer) => Assert.Single(List.Items, r => r.Timer == timer);
}
