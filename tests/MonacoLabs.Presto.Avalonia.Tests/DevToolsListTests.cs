using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.DevTools;
using MonacoLabs.Presto.Diagnostics;
using MonacoLabs.Presto.Lottie;
using MonacoLabs.Presto.Tests.Lottie;

namespace MonacoLabs.Presto.Tests;

public sealed class DevToolsListTests : CompositorTestBase
{
    private readonly Border _box = new() { Name = "Hero", Width = 50, Height = 50 };
    private readonly Window _window = new() { Width = 900, Height = 500 };
    private readonly TickableList _list;

    public DevToolsListTests()
    {
        _window.Content = new Panel { Children = { _box } };
        _window.Show();
        PrestoDevTools.Open(_window);
        Dispatcher.UIThread.RunJobs();
        _list = PrestoDevTools.PanelOf(_window)!.List;
    }

    public override void Dispose()
    {
        PrestoDevTools.Close(_window);
        _window.Close();
        base.Dispose();
    }

    [AvaloniaFact]
    public void ListsRunningPausedAndUnplayedAnimations()
    {
        var running = Animate(new() { ["Opacity"] = 0, Duration = 1000 });
        var paused = Animate(new() { ["Width"] = 100, Duration = 1000 }).Pause();
        var unplayed = Animate(new() { ["Height"] = 100, Duration = 1000, Autoplay = false });
        Frames.Advance(100);

        _list.Refresh();

        Assert.Equal(TickableState.Running, RowOf(running).State);
        Assert.Equal(TickableState.Paused, RowOf(paused).State);
        Assert.Equal(TickableState.Paused, RowOf(unplayed).State);
        Assert.Equal("Hero", RowOf(running).Target);
        Assert.Equal("Visual.Opacity", RowOf(running).Detail);
        Assert.True(RowOf(running).Progress > 0);
    }

    [AvaloniaFact]
    public void ATimelineExpandsToItsChildrenAndTheirTweens()
    {
        var timeline = Presto.CreateTimeline(new TimelineParams())
            .Add(_box, new AvaloniaAnimationParams { ["Opacity"] = 0, Duration = 100 })
            .Add(_box, new AvaloniaAnimationParams { ["Width"] = 100, Duration = 100 });
        _list.Refresh();
        Assert.Single(_list.Items);

        RowOf(timeline).IsExpanded = true;
        _list.Refresh();
        var children = _list.Items.Skip(1).Where(r => r.Timer != null).ToList();
        Assert.Equal(2, children.Count);

        children[1].IsExpanded = true;
        _list.Refresh();
        var tween = Assert.Single(_list.Items, r => r.Tween != null);
        Assert.Equal("Layoutable.Width", tween.Label);
        Assert.Same(children[1], _list.Items[^2]);
    }

    [AvaloniaFact]
    public void BridgeOriginsAreHiddenUntilTheFilterIsOff()
    {
        Animation tagged;
        using (PrestoDiagnostics.Origin("Draggable"))
            tagged = Animate(new() { ["Opacity"] = 0, Duration = 1000 });
        _list.Refresh();
        Assert.DoesNotContain(_list.Items, r => r.Timer == tagged);

        _list.HideInternal.IsChecked = false;
        _list.Refresh();
        Assert.Equal("Draggable", RowOf(tagged).Origin);
    }

    [AvaloniaFact]
    public void TheSearchFiltersByPropertyName()
    {
        var opacity = Animate(new() { ["Opacity"] = 0, Duration = 1000 });
        Animate(new() { ["Width"] = 100, Duration = 1000 });

        _list.Search.Text = "opac";
        _list.Refresh();

        Assert.Same(opacity, Assert.Single(_list.Items).Timer);
    }

    [AvaloniaFact]
    public void ACompletedRootMovesToTheDimmedRecentlyEndedSection()
    {
        var shortOne = Animate(new() { ["Opacity"] = 0, Duration = 50 });
        var longOne = Animate(new() { ["Width"] = 100, Duration = 1000 });
        _list.Refresh();
        Assert.Same(shortOne, _list.Items[0].Timer);

        Frames.Advance(100, 16);
        _list.Refresh();

        Assert.Same(longOne, _list.Items[0].Timer);
        Assert.Same(shortOne, _list.Items[1].Timer);
        Assert.True(_list.Items[1].IsEnded);
        Assert.Equal(TickableState.Completed, _list.Items[1].State);
        Assert.False(_list.Items[0].IsEnded);
    }

    [AvaloniaFact]
    public void TheSelectedRootStaysInspectedAfterItLeavesTheList()
    {
        var ended = Animate(new() { ["Opacity"] = 0, Duration = 50 });
        Frames.Advance(100, 16);
        _list.Refresh();
        _list.Rows.SelectedItem = RowOf(ended);

        for (var i = 0; i < 33; i++)
            Presto.CreateTimer(new TimerParams { Duration = 1 }).Complete();
        for (var i = 0; i < 2; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        Assert.DoesNotContain(_list.Items, r => r.Timer == ended);
        Assert.Same(ended, _list.SelectedTimer);
        var inspector = PrestoDevTools.PanelOf(_window)!.Inspector;
        Assert.True(inspector.IsVisible);
        Assert.Same(ended, inspector.Root);
    }

    [AvaloniaFact]
    public void ARowIsNamedByItsGivenIdOrElseByItsKindAndNumber()
    {
        var named = Animate(new() { Id = "intro", ["Opacity"] = 0, Duration = 1000 });
        var unnamed = Animate(new() { ["Width"] = 100, Duration = 1000 });
        var timeline = Presto.CreateTimeline(new TimelineParams()).Add(_box, new AvaloniaAnimationParams { ["Height"] = 100, Duration = 100 });

        _list.Refresh();

        Assert.Equal("intro", RowOf(named).Label);
        Assert.Equal($"Animation {unnamed.Id}", RowOf(unnamed).Label);
        Assert.Equal($"Timeline {timeline.Id}", RowOf(timeline).Label);
    }

    [AvaloniaFact]
    public void AnAnimationMadeBeforeDevToolsOpenedIsListedWhileItRunsAndReplays()
    {
        PrestoDevTools.Close(_window);
        var early = Animate(new() { ["Opacity"] = 0, Duration = 100, Autoplay = false });
        PrestoDevTools.Open(_window);
        var list = PrestoDevTools.PanelOf(_window)!.List;

        for (var play = 0; play < 2; play++)
        {
            early.Restart();
            Frames.Advance(50);
            list.Refresh();
            Assert.Equal(TickableState.Running, Assert.Single(list.Items).State);

            RunUntil(() => early.Completed);
            Frames.Advance(16);
            list.Refresh();
            Assert.Equal(TickableState.Completed, Assert.Single(list.Items).State);
        }
    }

    [AvaloniaFact]
    public void AnEmptyListSaysWhetherNothingRunsOrTheFiltersHideIt()
    {
        _list.Refresh();
        Assert.Equal((true, "Nothing is animating."), (_list.Empty.IsVisible, _list.Empty.Text));

        Animate(new() { ["Opacity"] = 0, Duration = 1000 });
        _list.Search.Text = "no such thing";
        _list.Refresh();
        Assert.Equal((true, "Nothing matches the filters."), (_list.Empty.IsVisible, _list.Empty.Text));

        _list.Search.Text = "";
        _list.Refresh();
        Assert.False(_list.Empty.IsVisible);
    }

    [AvaloniaFact]
    public void AnEndlessLoopsRowShowsTheProgressOfItsIteration()
    {
        var timer = Presto.CreateTimer(new TimerParams { Duration = 100, Loop = true });
        Frames.Advance(150, 10);

        _list.Refresh();

        var row = Assert.Single(_list.Items);
        Assert.Equal(timer.IterationProgress, row.Progress);
        Assert.InRange(row.Progress, 0.1, 0.9);
    }

    [AvaloniaFact]
    public void RefreshReusesRowObjects()
    {
        var animation = Animate(new() { ["Opacity"] = 0, Duration = 1000 });
        _list.Refresh();
        var row = RowOf(animation);
        row.IsExpanded = true;
        _list.Refresh();
        var tween = _list.Items[1];
        _list.Rows.SelectedItem = tween;

        Frames.Advance(100);
        _list.Refresh();

        Assert.Same(row, _list.Items[0]);
        Assert.Same(tween, _list.Items[1]);
        Assert.Same(animation, _list.SelectedTimer);
        Assert.Same(tween.Tween, _list.SelectedTween);
    }

    [AvaloniaFact]
    public void ALoopOnARemovedControlShowsDetachedUntilItIsReattached()
    {
        var loop = Animate(new() { ["Opacity"] = 0, Duration = 200, Loop = true });
        Frames.Advance(100, 16);
        var panel = (Panel)_box.Parent!;

        panel.Children.Remove(_box);
        _list.Refresh();
        Assert.Equal(TickableState.Detached, RowOf(loop).State);
        Assert.Equal("detached", RowOf(loop).StateText);

        panel.Children.Add(_box);
        Frames.Advance(100, 16);
        _list.Refresh();
        Assert.Equal(TickableState.Running, RowOf(loop).State);
    }

    [AvaloniaFact]
    public void AUserPausedRowStaysPausedWhenItsControlIsRemoved()
    {
        var paused = Animate(new() { ["Opacity"] = 0, Duration = 200, Loop = true }).Pause();

        ((Panel)_box.Parent!).Children.Remove(_box);
        _list.Refresh();

        Assert.Equal(TickableState.Paused, RowOf(paused).State);
    }

    [AvaloniaFact]
    public void ATimelineChildRowShowsItsParentsStateWhileTheParentIsNotRunning()
    {
        var timeline = Presto.CreateTimeline(new TimelineParams())
            .Add(_box, new AvaloniaAnimationParams { ["Opacity"] = 0, Duration = 100 })
            .Add(_box, new AvaloniaAnimationParams { ["Width"] = 100, Duration = 100 });
        Frames.Advance(50, 16);
        _list.Refresh();
        RowOf(timeline).IsExpanded = true;
        _list.Refresh();
        var second = _list.Items[2];
        Assert.NotEqual(TickableState.Paused, second.State);

        timeline.Pause();
        _list.Refresh();

        Assert.Equal(TickableState.Paused, _list.Items[1].State);
        Assert.Equal(TickableState.Paused, second.State);
    }

    [AvaloniaFact]
    public void TheStateFilterShowsOnlyRootsInTheChosenState()
    {
        var running = Animate(new() { ["Opacity"] = 0, Duration = 1000 });
        var paused = Animate(new() { ["Width"] = 100, Duration = 1000 }).Pause();
        Frames.Advance(100);

        _list.StateFilter.SelectedIndex = 1 + (int)TickableState.Paused;
        _list.Refresh();
        Assert.Same(paused, Assert.Single(_list.Items).Timer);

        _list.StateFilter.SelectedIndex = 1 + (int)TickableState.Running;
        _list.Refresh();
        Assert.Same(running, Assert.Single(_list.Items).Timer);

        _list.StateFilter.SelectedIndex = 0;
        _list.Refresh();
        Assert.Equal(2, _list.Items.Count);
    }

    [AvaloniaFact]
    public void TheRenderThreadLineCountsTheScenesAndLottieViewsAndHidesWithoutAny()
    {
        var line = _list.RenderThread;
        _list.Refresh();
        Assert.False(line.IsVisible);

        Add(new ShaderCanvas());
        Assert.True(line.IsVisible);
        Assert.Equal("On the render thread, not affected by freeze or speed: 1 scene", line.Line.Text);

        Add(new CompositorCanvas { Scene = new ProbeScene() });
        Add(PlayingLottie());
        Assert.Equal("On the render thread, not affected by freeze or speed: 2 scenes, 1 Lottie", line.Line.Text);

        Content.Children.RemoveRange(1, 2);
        Add(PlayingLottie());
        Assert.Equal("On the render thread, not affected by freeze or speed: 2 Lotties", line.Line.Text);

        Content.Children.Clear();
        _list.Refresh();
        Assert.False(line.IsVisible);
    }

    [AvaloniaFact]
    public void TheRenderThreadLineOpensAListNamingEachEntryAndItsHost()
    {
        Add(new CompositorCanvas { Name = "Sparks", Scene = new ProbeScene() });
        Add(new ShaderCanvas());
        Add(PlayingLottie());
        _window.UpdateLayout();
        var line = _list.RenderThread;
        var opened = (Control)line.Entries.Parent!;
        Assert.False(opened.IsVisible);

        line.Toggle.IsChecked = true;

        Assert.True(opened.IsVisible);
        Assert.Equal(["ProbeScene, Sparks", "ShaderCanvasScene, ShaderCanvas[2]", "LottieView, LottieView[3]"], EntryTexts());

        line.Toggle.IsChecked = false;
        Assert.False(opened.IsVisible);
    }

    [AvaloniaFact]
    public void OnlyRenderThreadWorkOfTheInspectedWindowAndItsPopupsIsListed()
    {
        var elsewhere = new Window { Content = new ShaderCanvas() };
        elsewhere.Show();
        TestAppBuilder.Options.OverlayPopups = false;
        try
        {
            _list.Refresh();
            Assert.False(_list.RenderThread.IsVisible);

            var inside = new ShaderCanvas { Name = "Inside", Width = 20, Height = 20 };
            new Flyout { Content = inside }.ShowAt(_box);
            Dispatcher.UIThread.RunJobs();
            Assert.IsType<PopupRoot>(TopLevel.GetTopLevel(inside));
            _list.Refresh();
            Assert.Equal(["ShaderCanvasScene, Inside"], EntryTexts());

            var highlighter = PrestoDevTools.PanelOf(_window)!.Highlighter;
            highlighter.Update(_window, null, null, inside);
            Assert.Empty(highlighter.Outlines);
        }
        finally
        {
            TestAppBuilder.Options.OverlayPopups = true;
            elsewhere.Close();
        }
    }

    [AvaloniaFact]
    public void AnUnchangedRenderThreadLineIsNotRebuilt()
    {
        Add(new ShaderCanvas());
        var line = _list.RenderThread;
        var (text, row) = (line.Line.Text, Assert.Single(line.Entries.Children));

        // Hosts other tests dropped would move the version if they were collected midway.
        GC.Collect();
        line.Refresh();
        var before = GC.GetAllocatedBytesForCurrentThread();
        line.Refresh();
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        var elsewhere = new Window { Content = new ShaderCanvas() };
        elsewhere.Show();
        _list.Refresh();
        elsewhere.Close();

        Assert.Same(text, line.Line.Text);
        Assert.Same(row, Assert.Single(line.Entries.Children));
    }

    [AvaloniaFact]
    public void AnEmptyListSaysThatOnlyTheUIThreadIsIdleWhileThereIsRenderThreadWork()
    {
        Add(new ShaderCanvas());
        Assert.Equal((true, "Nothing is animating on the UI thread."), (_list.Empty.IsVisible, _list.Empty.Text));

        Animate(new() { ["Opacity"] = 0, Duration = 1000 });
        _list.Search.Text = "no such thing";
        _list.Refresh();
        Assert.Equal("Nothing matches the filters.", _list.Empty.Text);
        Assert.True(_list.RenderThread.IsVisible);
    }

    private Panel Content => (Panel)_window.Content!;

    private static LottieView PlayingLottie() => new() { Composition = LottieViewTests.Bar(), Playback = new(), Width = 20, Height = 20 };

    private void Add(Control control)
    {
        Content.Children.Add(control);
        Tick();
        _list.Refresh();
    }

    private IEnumerable<string> EntryTexts() =>
        _list.RenderThread.Entries.Children.Select(row => string.Join(", ", ((Panel)row).Children.OfType<TextBlock>().Select(text => text.Text)));

    private Animation Animate(AvaloniaAnimationParams parameters) => Presto.Animate(_box, parameters);

    private TickableRow RowOf(Timer timer) => Assert.Single(_list.Items, r => r.Timer == timer);
}
