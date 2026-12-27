using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using MonacoLabs.Presto.DevTools;
using MonacoLabs.Presto.Diagnostics;

namespace MonacoLabs.Presto.Tests;

public sealed class DevToolsInspectorTests : BridgeTestBase, IDisposable
{
    private readonly Border _box = new() { Name = "Hero", Width = 50, Height = 50 };
    private readonly Window _window = new() { Width = 900, Height = 500 };
    private readonly RootInspector _inspector;
    private readonly TickableList _list;

    public DevToolsInspectorTests()
    {
        _window.Content = new Panel { Children = { _box } };
        _window.Show();
        PrestoDevTools.Open(_window);
        Dispatcher.UIThread.RunJobs();
        var overlay = PrestoDevTools.PanelOf(_window)!;
        _inspector = overlay.Inspector;
        _list = overlay.List;
    }

    public void Dispose()
    {
        PrestoDevTools.Close(_window);
        _window.Close();
    }

    [AvaloniaFact]
    public void ScrubbingAPlayingRootSeeksItAndResumesOnRelease()
    {
        var animation = Animate(new() { ["Opacity"] = 0, Duration = 1000, Ease = Eases.None });
        Frames.Advance(100);
        _inspector.Refresh(animation, null);

        Assert.True(_inspector.BeginScrub());
        _inspector.ScrubTo(500);
        Assert.True(animation.Paused);
        Assert.Equal(500, animation.CurrentTime);
        Assert.Equal(0.5, _box.Opacity, 3);

        _inspector.EndScrub();
        Assert.False(animation.Paused);
    }

    [AvaloniaFact]
    public void ScrubbingAPausedRootLeavesItPaused()
    {
        var animation = Animate(new() { ["Opacity"] = 0, Duration = 1000 }).Pause();
        _inspector.Refresh(animation, null);

        Assert.True(_inspector.BeginScrub());
        _inspector.ScrubTo(300);
        _inspector.EndScrub();

        Assert.True(animation.Paused);
        Assert.Equal(300, animation.CurrentTime);
    }

    [AvaloniaFact]
    public void ScrubbingAcrossSelectionChangeResumesOriginalRoot()
    {
        var a = Animate(new() { ["Opacity"] = 0, Duration = 1000, Ease = Eases.None });
        var b = Animate(new() { ["Width"] = 100, Duration = 1000, Ease = Eases.None }).Pause();
        Frames.Advance(100);
        _inspector.Refresh(a, null);

        Assert.True(_inspector.BeginScrub());
        Assert.True(a.Paused);

        _inspector.Refresh(b, null);
        _inspector.ScrubTo(400);
        Assert.Equal(400, a.CurrentTime);
        Assert.Equal(0, b.CurrentTime);

        _inspector.Refresh(null, null);
        _inspector.ScrubTo(500);
        Assert.Equal(500, a.CurrentTime);

        _inspector.EndScrub();
        Assert.False(a.Paused);
        Assert.True(b.Paused);
    }

    [AvaloniaFact]
    public void DraggingTheTrackAcrossASelectionChangeKeepsTheScrubbedRootsTimeWindow()
    {
        var a = Animate(new() { ["Opacity"] = 0, Duration = 1000, Ease = Eases.None }).Pause();
        var b = Animate(new() { ["Width"] = 100, Duration = 4000, Ease = Eases.None }).Pause();
        _inspector.Refresh(a, null);
        _window.UpdateLayout();
        var track = _inspector.Track;
        var start = track.TranslatePoint(new Point(0, 1), _window)!.Value;
        var middle = track.TranslatePoint(new Point(track.Bounds.Width / 2, 1), _window)!.Value;
        var pointer = new Pointer(1, PointerType.Mouse, true);
        track.RaiseEvent(new PointerPressedEventArgs(
            track, pointer, _window, start, 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
            KeyModifiers.None));

        _inspector.Refresh(b, null);
        track.RaiseEvent(new PointerEventArgs(
            InputElement.PointerMovedEvent, track, pointer, _window, middle, 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other),
            KeyModifiers.None));
        track.RaiseEvent(new PointerReleasedEventArgs(
            track, pointer, _window, middle, 0,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased),
            KeyModifiers.None, MouseButton.Left));

        Assert.Equal(500, a.CurrentTime, 1d);
        Assert.Equal(0, b.CurrentTime);
    }

    [AvaloniaFact]
    public void ScrubbingPastTheEndOfAnEndlessLoopRestsOnItsIterationsLastFrame()
    {
        var timer = Presto.CreateTimer(new TimerParams { Duration = 1000, Loop = true, Autoplay = false });
        _inspector.Refresh(timer, null);
        _window.UpdateLayout();
        var track = _inspector.Track;
        var pointer = new Pointer(1, PointerType.Mouse, true);

        for (var scrub = 0; scrub < 3; scrub++)
        {
            var middle = track.TranslatePoint(new Point(track.Bounds.Width / 2, 1), _window)!.Value;
            var past = track.TranslatePoint(new Point(track.Bounds.Width + 40, 1), _window)!.Value;
            track.RaiseEvent(new PointerPressedEventArgs(
                track, pointer, _window, middle, 0,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
                KeyModifiers.None));
            track.RaiseEvent(new PointerEventArgs(
                InputElement.PointerMovedEvent, track, pointer, _window, past, 0,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other),
                KeyModifiers.None));
            track.RaiseEvent(new PointerEventArgs(
                InputElement.PointerMovedEvent, track, pointer, _window, past, 0,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other),
                KeyModifiers.None));
            track.RaiseEvent(new PointerReleasedEventArgs(
                track, pointer, _window, past, 0,
                new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased),
                KeyModifiers.None, MouseButton.Left));
            _inspector.Refresh(timer, null);

            Assert.Equal(0, timer.CurrentIteration);
            Assert.Equal(1, timer.IterationProgress);
        }
    }

    [AvaloniaFact]
    public void ZeroWidthScrubTrackDoesNotSeekNaN()
    {
        var animation = Animate(new() { ["Opacity"] = 0, Duration = 1000, Delay = 50 }).Pause();
        animation.Seek(200);
        _inspector.Refresh(animation, null);
        var track = _inspector.Track;
        track.Width = 0;
        _window.UpdateLayout();
        Assert.Equal(0, track.Bounds.Width);

        var pointer = new Pointer(1, PointerType.Mouse, true);
        track.RaiseEvent(new PointerPressedEventArgs(
            track, pointer, _window, new Point(0, 0), 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
            KeyModifiers.None));
        track.RaiseEvent(new PointerEventArgs(
            InputElement.PointerMovedEvent, track, pointer, _window, new Point(10, 0), 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other),
            KeyModifiers.None));
        track.RaiseEvent(new PointerReleasedEventArgs(
            track, pointer, _window, new Point(10, 0), 0,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased),
            KeyModifiers.None, MouseButton.Left));

        Assert.True(double.IsFinite(animation.CurrentTime));
        Assert.Equal(-50, animation.CurrentTime);

        track.Width = double.NaN;
        var zero = Presto.CreateTimer(new TimerParams { Duration = 0, Autoplay = false });
        _inspector.Refresh(zero, null);
        Render();

        _inspector.Refresh(null, null);
        Assert.Null(_inspector.Root);
        Click(_inspector.Play);
        Click(_inspector.Pause);
        Click(_inspector.Reverse);
        Click(_inspector.Restart);
        Click(_inspector.Revive);
        Click(_inspector.ConfirmRevert);
        Enter(_inspector.Seek, "100");
        Enter(_inspector.Speed, "2");
    }

    [AvaloniaFact]
    public void SelectingATimelineChildSeeksOnlyTheRoot()
    {
        var timeline = Presto.CreateTimeline(new TimelineParams())
            .Add(_box, new AvaloniaAnimationParams { ["Opacity"] = 0, Duration = 100 })
            .Add(_box, new AvaloniaAnimationParams { ["Width"] = 98, Duration = 100, Ease = Eases.None });
        Timer second = null!;
        foreach (var child in timeline.Children)
            second = child;
        _inspector.Refresh(second, null);

        Assert.Same(timeline, _inspector.Root);
        Assert.Equal((100d, 200d), _inspector.Track.Highlight);

        _inspector.BeginScrub();
        _inspector.ScrubTo(150);
        _inspector.EndScrub();

        Assert.Equal(150, timeline.CurrentTime);
        Assert.Equal(50, second.CurrentTime);
        Assert.Equal(74, _box.Width);
    }

    [AvaloniaFact]
    public void ScrubbingACompletedRootIsBlockedUntilReviveIsConfirmed()
    {
        var ended = Animate(new() { ["Opacity"] = 0, Duration = 50 });
        Frames.Advance(100, 16);
        var newer = Animate(new() { ["Opacity"] = 1, Duration = 1000 });
        _inspector.Refresh(ended, null);

        Assert.True(ended.Completed);
        Assert.True(_inspector.Revive.IsVisible);
        Assert.False(_inspector.BeginScrub());

        Click(_inspector.Revive);
        Assert.True(_inspector.Warning.IsVisible);
        Assert.Contains($"#{newer.Id}", _inspector.Warning.Text);
        Assert.False(_inspector.BeginScrub());

        Click(_inspector.Revive);
        _inspector.Refresh(ended, null);
        Assert.False(_inspector.Revive.IsVisible);
        Assert.True(_inspector.BeginScrub());
        _inspector.ScrubTo(25);
        Assert.Equal(25, ended.CurrentTime);
    }

    [AvaloniaTheory]
    [InlineData("98.9795918367347", "98.98")]
    [InlineData("-12.34567px", "-12.346px")]
    [InlineData("rgba(255, 0, 0, 1)", "rgba(255, 0, 0, 1)")]
    [InlineData("0.5 12.3456789 3", "0.5 12.346 3")]
    public void DisplayedValuesKeepAtMostThreeDecimals(string text, string expected) =>
        Assert.Equal(expected, TickableRow.Display(new TweenSnapshot(0, [], text)));

    [AvaloniaFact]
    public void TheTweenTableShowsLiveValuesAndTheEaseName()
    {
        var animation = Animate(new() { ["Opacity"] = 0, Duration = 1000, Ease = Eases.OutQuad });
        Frames.Advance(300);
        _inspector.Refresh(animation, null);

        var row = Assert.Single(_inspector.Tweens.Rows);
        var current = Convert.ToDouble(Presto.Get(_box, "Opacity"), CultureInfo.InvariantCulture);
        Assert.Equal(("1", current.ToString("0.###", CultureInfo.InvariantCulture), "0"), (row.From.Text, row.Now.Text, row.To.Text));
        Assert.Equal("outQuad", row.EaseName.Text);
        Assert.False(row.Marker.IsVisible);
    }

    [AvaloniaFact]
    public void OnlyTweenRowsInViewTakeValueSnapshots()
    {
        var boxes = Enumerable.Range(0, 40).Select(_ => new Border { Width = 10, Height = 10 }).ToArray();
        ((Panel)_window.Content!).Children.AddRange(boxes);
        var animation = Presto.Animate(boxes, new AvaloniaAnimationParams { ["Opacity"] = 0, Duration = 1000, Ease = Eases.None });
        _inspector.Refresh(animation, null);
        _window.UpdateLayout();
        var first = _inspector.Tweens.Rows.First();
        var last = _inspector.Tweens.Rows.Last();
        var (firstBefore, lastBefore) = (first.Now.Text, last.Now.Text);

        Frames.Advance(500);
        _inspector.Refresh(animation, null);

        Assert.NotEqual(firstBefore, first.Now.Text);
        Assert.Equal(lastBefore, last.Now.Text);
    }

    [AvaloniaFact]
    public void TheOverriddenMarkerNamesTheNewerRoot()
    {
        var older = Animate(new() { ["Opacity"] = 0, ["Width"] = 100, Duration = 1000 });
        _inspector.Refresh(older, null);
        Assert.DoesNotContain(_inspector.Tweens.Rows, r => r.Marker.IsVisible);

        var newer = Animate(new() { ["Opacity"] = 1, Duration = 1000 });
        _inspector.Refresh(older, null);

        var row = Assert.Single(_inspector.Tweens.Rows, r => r.Marker.IsVisible);
        Assert.Equal("Visual.Opacity", row.Tween.Property);
        Assert.Equal($"overridden by #{newer.Id}", row.Marker.Text);
    }

    [AvaloniaFact]
    public void TheHeaderShowsTheRootsNameAndTimeAndAnEndlessLoopsTimeInItsIteration()
    {
        var once = Animate(new() { ["Opacity"] = 0, Duration = 1000, Autoplay = false }).Seek(250);
        var endless = Animate(new() { ["Width"] = 100, Duration = 200, Loop = true, Autoplay = false }).Seek(250);

        _inspector.Refresh(once, null);
        Assert.Equal($"Animation {once.Id}  250 / 1000 ms", TimeText);

        _inspector.Refresh(endless, null);
        Assert.Equal($"Animation {endless.Id}  50 / 200 ms · loop 2", TimeText);
    }

    [AvaloniaFact]
    public void ThePlaybackButtonsCallTheRootsMethods()
    {
        var animation = Animate(new() { ["Opacity"] = 0, Duration = 1000 });
        Frames.Advance(300);
        _inspector.Refresh(animation, null);

        Click(_inspector.Pause);
        Assert.True(animation.Paused);

        Click(_inspector.Play);
        Assert.False(animation.Paused);

        Click(_inspector.Reverse);
        Assert.True(animation.Reversed);

        Click(_inspector.Restart);
        Assert.Equal(0, animation.CurrentTime);
    }

    [AvaloniaFact]
    public void EnterInTheSeekAndSpeedBoxesSeeksAndSetsAPositiveSpeedInInvariantCulture()
    {
        var animation = Animate(new() { ["Opacity"] = 0, Duration = 1000 }).Pause();
        animation.Speed = 1.5;
        _inspector.Refresh(animation, null);
        Assert.Equal("1.5", _inspector.Speed.Text);
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            Enter(_inspector.Seek, "250.5");
            Assert.Equal(250.5, animation.CurrentTime, 6);

            Enter(_inspector.Speed, "0");
            Enter(_inspector.Speed, "-2");
            Assert.Equal(1.5, animation.Speed);

            Enter(_inspector.Speed, "2.5");
            Assert.Equal(2.5, animation.Speed);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [AvaloniaFact]
    public void RevertAsksForConfirmationInAFlyout()
    {
        var animation = Animate(new() { ["Opacity"] = 0, Duration = 1000 });
        Frames.Advance(500);
        Select(animation);

        var revert = Center(_inspector.Revert, _window);
        _window.MouseDown(revert, MouseButton.Left);
        _window.MouseUp(revert, MouseButton.Left);
        Assert.True(_inspector.Revert.Flyout!.IsOpen);
        Assert.False(animation.Canceled);

        Click(_inspector.ConfirmRevert);
        Assert.True(animation.Canceled);
        Assert.Equal(1, _box.Opacity);
        Assert.False(_inspector.Revert.Flyout.IsOpen);
    }

    [AvaloniaFact]
    public void TheCreationTraceShowsItsFirstAppFrameWithTheWholeTraceAsTooltip()
    {
        var untraced = Animate(new() { ["Width"] = 100, Duration = 1000 });
        _inspector.Refresh(untraced, null);
        Assert.False(_inspector.CreatedAt.IsVisible);

        PrestoDiagnostics.CaptureCreationTrace = true;
        var traced = PrestoTestApp.AppCode.CreateTimer();
        _inspector.Refresh(traced, null);

        Assert.True(_inspector.CreatedAt.IsVisible);
        Assert.Matches(@"^created at AppCode\.CreateTimer \(AppCode\.cs:\d+\)$", _inspector.CreatedAt.Text);
        Assert.Equal(traced.CreationTrace!.ToString(), ToolTip.GetTip(_inspector.CreatedAt));
    }

    [AvaloniaFact]
    public void TheTrackSpansTheDelayThroughTheDuration()
    {
        var animation = Animate(new() { ["Opacity"] = 0, Duration = 1000, Delay = 200 }).Pause();
        Select(animation);

        PressTrackAt(0.5);

        Assert.Equal(400, animation.CurrentTime, 6);
    }

    [AvaloniaFact]
    public void EachBarOfATimelinesTrackIsLabeledWithItsTargetAndPropertiesOrItsId()
    {
        var timeline = Presto.CreateTimeline(new TimelineParams { Autoplay = false })
            .Add(_box, new AvaloniaAnimationParams { ["Opacity"] = 0, ["Width"] = 80, Duration = 500 })
            .Add(_box, new AvaloniaAnimationParams { Id = "grow", ["Height"] = 100, Duration = 250 });
        Select(timeline);
        Render();

        var children = new List<Timer>();
        foreach (var child in timeline.Children)
            children.Add(child);
        Assert.Equal($"{TickableRow.Summarize(_box)} Opacity, Width", TickableRow.Summary(children[0]));
        Assert.Equal("grow", TickableRow.Summary(children[1]));
        Assert.Equal(children.ToHashSet(), _inspector.Track.BarTexts.Keys.ToHashSet());
    }

    [AvaloniaFact]
    public void TheTrackOfAnEndlessLoopSpansOnlyTheCurrentIteration()
    {
        var animation = Animate(new() { ["Opacity"] = 0, Duration = 100, Loop = true });
        Frames.Advance(320, 16);
        animation.Pause();
        Select(animation);

        PressTrackAt(0.25);

        Assert.Equal(325, animation.CurrentTime, 6);
    }

    [AvaloniaFact]
    public void TheTrackDrawsTheDelayIterationsGanttSelectionAndPlayhead()
    {
        var timeline = Presto.CreateTimeline(new TimelineParams { Delay = 250, Autoplay = false })
            .Add(_box, new AvaloniaAnimationParams { ["Opacity"] = 0, Duration = 500 })
            .Add(_box, new AvaloniaAnimationParams { ["Width"] = 100, Duration = 250 })
            .Label("mid", 125);
        timeline.Seek(400);
        Timer first = null!;
        foreach (var child in timeline.Children)
        {
            first ??= child;
        }
        Select(first);

        var track = _inspector.Track;
        Assert.Equal(10 + (2 * 14) + 12 + 4, track.Bounds.Height);
        var x = (double fraction) => (int)(track.Bounds.Width * fraction);
        var bar = TrackRow(track, 5);
        Assert.True(IsGray(bar[x(0.1)]), $"{bar[x(0.1)]}");
        Assert.True(IsBlue(bar[x(0.5)]), $"{bar[x(0.5)]}");
        Assert.True(IsOrangeRed(bar[x(0.65)]), $"{bar[x(0.65)]}");
        var firstChild = TrackRow(track, 12);
        Assert.True(IsBlue(firstChild[x(0.5)]));
        Assert.False(IsBlue(firstChild[x(0.9)]));
        var secondChild = TrackRow(track, 26);
        Assert.False(IsBlue(secondChild[x(0.5)]));
        Assert.True(IsBlue(secondChild[x(0.9)]));
        var gap = TrackRow(track, 25);
        Assert.True(IsGray(gap[x(0.375)]), $"{gap[x(0.375)]}");
        Assert.False(IsGray(gap[x(0.45)]));
        Assert.True(IsGold(TrackRow(track, 0)[x(0.5)]), $"{TrackRow(track, 0)[x(0.5)]}");
    }

    [AvaloniaFact]
    public void FrozenDevToolsSkipsRedundantVisualInvalidations()
    {
        var overlay = PrestoDevTools.PanelOf(_window)!;
        var formats = 0;
        var width = new TweenParams
        {
            To = 100,
            TextModifier = value =>
            {
                formats++;
                return value.ToString(CultureInfo.InvariantCulture);
            },
        };
        var timeline = Presto.CreateTimeline(new TimelineParams())
            .Add(_box, new AvaloniaAnimationParams { ["Width"] = width, Duration = 1000, Ease = Eases.None })
            .Label("mid", 500);
        var other = new Border { Width = 20, Height = 20 };
        ((Panel)_window.Content!).Children.Add(other);
        var second = Presto.Animate(other, new AvaloniaAnimationParams { ["Opacity"] = 0, Duration = 1000 });
        Frames.Advance(100);
        Timer child = null!;
        foreach (var each in timeline.Children)
            child = each;
        Select(child);
        Assert.Single(_list.Items, row => row.Timer == child).IsExpanded = true;
        Select(timeline);
        var (track, highlighter) = (_inspector.Track, overlay.Highlighter);
        var values = Assert.Single(_inspector.Tweens.Rows).Now;
        var listed = Assert.Single(_list.Items, row => row.Tween != null);

        Presto.Engine.Freeze();
        Render();
        var (shown, time, detail) = (values.Text, TimeText, listed.Detail);
        formats = 0;
        for (var i = 0; i < 5; i++)
            Render();

        Assert.Equal(0, formats);
        Assert.False(track.Update(timeline, null));
        Assert.False(highlighter.Update(_window, null, _list.SelectedRow));

        overlay.Transport.Step.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.True(track.Update(timeline, null));
        _window.UpdateLayout();
        Assert.True(highlighter.Update(_window, null, _list.SelectedRow));
        Render();
        Assert.NotEqual(shown, values.Text);
        Assert.NotEqual(detail, listed.Detail);
        Assert.NotEqual(time, TimeText);

        Assert.True(_inspector.BeginScrub());
        _inspector.ScrubTo(600);
        _inspector.EndScrub();
        Assert.True(track.Update(timeline, null));
        Render();
        Assert.Equal("80", values.Text);
        Assert.Equal($"Timeline {timeline.Id}  600 / 1000 ms", TimeText);

        _box.Margin = new Thickness(40, 0, 0, 0);
        _window.UpdateLayout();
        Assert.True(highlighter.Update(_window, null, _list.SelectedRow));
        Assert.False(highlighter.Update(_window, null, _list.SelectedRow));

        Assert.True(highlighter.Update(_window, null, Assert.Single(_list.Items, row => row.Timer == second)));
        Assert.True(track.Update(timeline, (0, 500)));
        Assert.False(track.Update(timeline, (0, 500)));
    }

    [AvaloniaFact]
    public void TheTrackReusesItsLabelTextUntilTheForegroundChanges()
    {
        var timeline = Presto.CreateTimeline(new TimelineParams { Autoplay = false })
            .Add(_box, new AvaloniaAnimationParams { ["Opacity"] = 0, Duration = 500 })
            .Label("mid", 125);
        Select(timeline);
        var track = _inspector.Track;
        var text = track.LabelTexts["mid"];

        timeline.Seek(100);
        Assert.True(track.Update(timeline, null));
        Render();
        Assert.Same(text, track.LabelTexts["mid"]);

        TextElement.SetForeground(track, Brushes.Red);
        Render();
        Assert.NotSame(text, track.LabelTexts["mid"]);
    }

    [AvaloniaFact]
    public void ReviveWithoutAConflictRevivesAtOnce()
    {
        var ended = Animate(new() { ["Opacity"] = 0, Duration = 50 });
        Frames.Advance(100, 16);
        _inspector.Refresh(ended, null);
        Assert.False(_inspector.BeginScrub());

        Click(_inspector.Revive);
        _inspector.Refresh(ended, null);

        Assert.False(_inspector.Warning.IsVisible);
        Assert.False(_inspector.Revive.IsVisible);
        Assert.True(_inspector.BeginScrub());
    }

    [AvaloniaFact]
    public void ClearingTheSelectionLetsGoOfTheRoot()
    {
        var root = SelectAndClearARevivedRoot();
        FlushAndCollect(_window);

        Assert.True(PrestoDevTools.IsOpen(_window));
        Assert.False(root.IsAlive);
    }

    [AvaloniaFact]
    public void SelectingARevivedRootAgainAfterClearingShowsItWholeAndStillRevived()
    {
        var timeline = EndedTimeline(_box);
        Select(timeline);
        Click(_inspector.Revive);

        _list.Rows.SelectedItem = null;
        Render();
        Assert.False(_inspector.IsVisible);
        Assert.Empty(_inspector.Track.LabelTexts);
        Assert.Empty(_inspector.Track.BarTexts);
        Assert.Empty(_inspector.Tweens.Rows);

        Select(timeline);
        Assert.True(_inspector.IsVisible);
        Assert.Equal(["mid"], _inspector.Track.LabelTexts.Keys);
        Assert.Single(_inspector.Track.BarTexts);
        Assert.Single(_inspector.Tweens.Rows);
        Assert.False(_inspector.Revive.IsVisible);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference SelectAndClearARevivedRoot()
    {
        // A control in the window would keep its animation alive by itself.
        var root = EndedTimeline(new Border());
        Select(root);
        Click(_inspector.Revive);
        Render();
        Assert.True(_inspector.BeginScrub());
        _inspector.EndScrub();

        _list.Rows.SelectedItem = null;
        // The registry holds the last 32 ended roots.
        for (var i = 0; i < 32; i++)
            Presto.CreateTimer(new TimerParams { Duration = 1 }).Complete();
        Assert.DoesNotContain(root, Presto.Engine.Diagnostics.RecentlyEnded);
        Render();
        return new WeakReference(root);
    }

    private Timeline EndedTimeline(Border target)
    {
        var timeline = Presto.CreateTimeline(new TimelineParams())
            .Add(target, new AvaloniaAnimationParams { ["Opacity"] = 0, Duration = 50 })
            .Label("mid", 25);
        Frames.Advance(100, 16);
        return timeline;
    }

    private string? TimeText => ((TextBlock)((WrapPanel)_inspector.Children[0]).Children[0]).Text;

    private void Render()
    {
        _window.UpdateLayout();
        for (var i = 0; i < 2; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    private void Select(Timer timer)
    {
        _list.Refresh();
        if (timer.Parent is { } parent)
        {
            Assert.Single(_list.Items, row => row.Timer == parent).IsExpanded = true;
            _list.Refresh();
        }
        _list.Rows.SelectedItem = Assert.Single(_list.Items, row => row.Timer == timer);
        Render();
    }

    private void PressTrackAt(double fraction)
    {
        var track = _inspector.Track;
        var at = track.TranslatePoint(new Point(track.Bounds.Width * fraction, 5), _window)!.Value;
        _window.MouseDown(at, MouseButton.Left);
        _window.MouseUp(at, MouseButton.Left);
    }

    private Color[] TrackRow(Control track, int y)
    {
        var origin = track.TranslatePoint(new Point(0, y), _window)!.Value;
        using var frame = _window.GetLastRenderedFrame()!;
        using var locked = frame.Lock();
        var row = new Color[(int)track.Bounds.Width];
        for (var x = 0; x < row.Length; x++)
        {
            var at = locked.Address + ((int)origin.Y * locked.RowBytes) + (((int)origin.X + x) * 4);
            row[x] = Color.FromRgb(Marshal.ReadByte(at), Marshal.ReadByte(at, 1), Marshal.ReadByte(at, 2));
        }
        return row;
    }

    private static bool IsGray(Color c) => Math.Abs(c.R - c.G) < 8 && Math.Abs(c.G - c.B) < 8 && c.R < 230;

    private static bool IsBlue(Color c) => c.B > c.R + 40;

    private static bool IsOrangeRed(Color c) => c.R > c.B + 80 && c.G < 150;

    private static bool IsGold(Color c) => c.R > c.B + 80 && c.G > 150;

    private static void Enter(TextBox box, string text)
    {
        box.Text = text;
        box.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
    }

    private Animation Animate(AvaloniaAnimationParams parameters) => Presto.Animate(_box, parameters);

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
}
