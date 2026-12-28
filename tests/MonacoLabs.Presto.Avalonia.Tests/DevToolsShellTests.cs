using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Rendering;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.DevTools;
using MonacoLabs.Presto.Diagnostics;

namespace MonacoLabs.Presto.Tests;

public sealed class DevToolsShellTests : BridgeTestBase, IDisposable
{
    private readonly Window _window = new() { Width = 900, Height = 500 };

    public DevToolsShellTests()
    {
        _window.Show();
        Dispatcher.UIThread.RunJobs();
    }

    public void Dispose()
    {
        PrestoDevTools.Close(_window);
        PrestoDevTools.Mode = DevToolsMode.Floating;
        _window.Close();
    }

    [AvaloniaFact]
    public void ToggleAddsAndRemovesTheOverlayAndDiagnostics()
    {
        var layer = OverlayLayer.GetOverlayLayer(_window)!;

        PrestoDevTools.Toggle(_window);
        Assert.Single(layer.Children.OfType<DevToolsOverlay>());
        Assert.True(Presto.Engine.Diagnostics.Enabled);

        PrestoDevTools.Toggle(_window);
        Assert.Empty(layer.Children.OfType<DevToolsOverlay>());
        Assert.False(Presto.Engine.Diagnostics.Enabled);
    }

    [AvaloniaFact]
    public void DiagnosticsEnabledBeforeOpeningStayOnAndListWhatWasMadeEarlier()
    {
        Presto.Engine.Diagnostics.Enabled = true;
        var unplayed = Presto.CreateTimer(new TimerParams { Duration = 1000, Autoplay = false });

        Open();
        Panel.List.Refresh();
        Assert.Contains(Panel.List.Items, row => row.Timer == unplayed);

        PrestoDevTools.Close(_window);
        Assert.True(Presto.Engine.Diagnostics.Enabled);
        Presto.Engine.Diagnostics.Enabled = false;
    }

    [AvaloniaFact]
    public void TheAttachedGestureTogglesTheOverlay()
    {
        PrestoDevTools.Attach(_window);
        try
        {
            _window.KeyPress(Key.F12, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.F12, null);
            Assert.True(PrestoDevTools.IsOpen(_window));

            _window.KeyPress(Key.F12, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.F12, null);
            Assert.False(PrestoDevTools.IsOpen(_window));
        }
        finally
        {
            PrestoDevTools.Detach(_window);
        }
    }

    [AvaloniaTheory]
    [InlineData("Flyout")]
    [InlineData("ContextMenu")]
    [InlineData("ComboBox")]
    [InlineData("NestedFlyout")]
    public void TheGestureInsideAPopupTogglesTheOwningWindow(string kind)
    {
        var attached = new List<TopLevel> { _window };
        TestAppBuilder.Options.OverlayPopups = false;
        try
        {
            var inside = OpenPopup(kind);
            Dispatcher.UIThread.RunJobs();
            var popup = Assert.IsType<PopupRoot>(TopLevel.GetTopLevel(inside));
            Assert.Equal(kind == "NestedFlyout", popup.ParentTopLevel is PopupRoot);
            for (TopLevel top = popup; top is PopupRoot { ParentTopLevel: var parent }; top = parent)
                attached.Add(top);
            foreach (var top in attached)
                PrestoDevTools.Attach(top);
            Assert.True(inside.Focus());

            popup.KeyPress(Key.F12, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.F12, null);
            Assert.Single(OverlayLayer.GetOverlayLayer(_window)!.Children.OfType<DevToolsOverlay>());

            Assert.True(inside.Focus());
            popup.KeyPress(Key.F12, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.F12, null);
            Assert.Empty(OverlayLayer.GetOverlayLayer(_window)!.Children.OfType<DevToolsOverlay>());
        }
        finally
        {
            foreach (var top in attached)
                PrestoDevTools.Detach(top);
            TestAppBuilder.Options.OverlayPopups = true;
        }
    }

    [AvaloniaFact]
    public void FreezeHoldsTimeAndStepMovesARunningTimerByOneFrame()
    {
        var bar = Open();
        var timer = Presto.CreateTimer(new TimerParams { Duration = 1000 });
        Frames.Advance(100);

        Click(bar.Freeze);
        Assert.True(Presto.Engine.Frozen);
        var before = timer.CurrentTime;
        Frames.Advance(100);
        Assert.Equal(before, timer.CurrentTime);

        Click(bar.Step);
        Assert.Equal(before + (1000.0 / 60), timer.CurrentTime, 3);
    }

    [AvaloniaFact]
    public void ADilationPresetSetsTimeDilation()
    {
        var bar = Open();

        Click(bar.Presets[1]);

        Assert.Equal(0.25, Presto.Engine.TimeDilation);
        Assert.True(bar.Presets[1].IsChecked);
        Assert.False(bar.Presets[3].IsChecked);
    }

    [AvaloniaFact]
    public void ClosingWhileFrozenAndDilatedRestoresTime()
    {
        var bar = Open();
        Click(bar.Presets[1]);
        Click(bar.Freeze);

        PrestoDevTools.Close(_window);

        Assert.False(Presto.Engine.Frozen);
        Assert.Equal(1, Presto.Engine.TimeDilation);
    }

    [AvaloniaFact]
    public void ClosingRestoresCaptureTracesAndTheRootSpeedsSetFromTheInspector()
    {
        Open();
        var overlay = Panel;
        var timer = Presto.CreateTimer(new TimerParams { Duration = 1000 });
        overlay.List.CaptureTraces.IsChecked = true;
        overlay.Inspector.Refresh(timer, null);
        overlay.Inspector.Speed.Text = "2";
        overlay.Inspector.Speed.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
        overlay.Inspector.Speed.Text = "3";
        overlay.Inspector.Speed.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
        Assert.True(PrestoDiagnostics.CaptureCreationTrace);
        Assert.Equal(3, timer.Speed);

        PrestoDevTools.Close(_window);

        Assert.False(PrestoDiagnostics.CaptureCreationTrace);
        Assert.Equal(1, timer.Speed);
    }

    [AvaloniaFact]
    public void ClosingWindowWhileDevToolsIsOpenRestoresDiagnosticsAndEngineState()
    {
        Open();
        var overlay = Panel;
        var timer = Presto.CreateTimer(new TimerParams { Duration = 1000 });
        overlay.List.CaptureTraces.IsChecked = true;
        overlay.Inspector.Refresh(timer, null);
        overlay.Inspector.Speed.Text = "2";
        overlay.Inspector.Speed.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
        Presto.Engine.Freeze();
        Presto.Engine.TimeDilation = 0.25;
        Click(overlay.Transport.Overlays.Toggle);
        Assert.True(PrestoDevTools.IsOpen(_window));

        _window.Close();
        Dispatcher.UIThread.RunJobs();

        Assert.False(PrestoDevTools.IsOpen(_window));
        Assert.False(Presto.Engine.Diagnostics.Enabled);
        Assert.False(Presto.Engine.Frozen);
        Assert.Equal(1, Presto.Engine.TimeDilation);
        Assert.False(PrestoDiagnostics.CaptureCreationTrace);
        Assert.Equal(1, timer.Speed);
    }

    [AvaloniaFact]
    public void ClosingTheWindowDetachesTheOverlayOnceAndThenRemovesItFromItsLayer()
    {
        Open();
        var overlay = Overlay;
        var layer = OverlayLayer.GetOverlayLayer(_window)!;
        var detached = 0;
        overlay.DetachedFromVisualTree += (_, _) => detached++;

        _window.Close();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, detached);
        Assert.DoesNotContain(overlay, layer.Children);
        Assert.False(PrestoDevTools.IsOpen(_window));
    }

    [AvaloniaFact]
    public void TheOverlayRespondsToInputWhileFrozen()
    {
        var bar = Open();
        Presto.Engine.Freeze();

        Click(bar.Freeze);

        Assert.False(Presto.Engine.Frozen);
    }

    [AvaloniaFact]
    public void ARepeatAttachKeepsTheFirstGesture()
    {
        PrestoDevTools.Attach(_window, new KeyGesture(Key.F11));
        PrestoDevTools.Attach(_window);
        try
        {
            _window.KeyPress(Key.F12, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.F12, null);
            Assert.False(PrestoDevTools.IsOpen(_window));

            _window.KeyPress(Key.F11, RawInputModifiers.None, PhysicalKey.F11, null);
            Assert.True(PrestoDevTools.IsOpen(_window));
        }
        finally
        {
            PrestoDevTools.Detach(_window);
        }
    }

    [AvaloniaFact]
    public void ThePanelDocksAtTheBottomAndResizesFromItsTopEdgeWithinTheLayer()
    {
        Open();
        var dock = Overlay.Dock;
        Assert.Equal(new Size(900, 500), Overlay.Bounds.Size);
        Assert.Equal(260, dock.Bounds.Height);
        Assert.Equal(500, dock.Bounds.Bottom);

        var gripControl = Overlay.Grip;
        var grip = Center(gripControl, _window);
        var pointer = new Pointer(1, PointerType.Mouse, true);
        gripControl.RaiseEvent(new PointerPressedEventArgs(
            gripControl, pointer, _window, grip, 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
            KeyModifiers.None));
        Assert.Same(gripControl, pointer.Captured);
        gripControl.RaiseEvent(new PointerReleasedEventArgs(
            gripControl, pointer, _window, grip, 0,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased),
            KeyModifiers.None, MouseButton.Left));
        Assert.Null(pointer.Captured);

        _window.MouseDown(grip, MouseButton.Left);
        Drag(grip.X, 100);
        Assert.Equal(400, dock.Bounds.Height);
        Drag(grip.X, 480);
        Assert.Equal(80, dock.Bounds.Height);
        Drag(grip.X, -200);
        Assert.Equal(500, dock.Bounds.Height);
        _window.MouseUp(new Point(grip.X, 0), MouseButton.Left);

        _window.Height = 600;
        Dispatcher.UIThread.RunJobs();
        _window.UpdateLayout();
        Assert.Equal(new Size(900, 600), Overlay.Bounds.Size);
        Assert.Equal(600, dock.Bounds.Bottom);
    }

    [AvaloniaFact]
    public void CollapsingHidesAndStopsRefreshingTheBodyAndUncollapsingRestoresTheLastHeight()
    {
        var box = new Border { Width = 50, Height = 50 };
        _window.Content = new Panel { Children = { box } };
        Open();
        var overlay = Panel;
        var dock = Overlay.Dock;
        var grip = Center(Overlay.Grip, _window);
        _window.MouseDown(grip, MouseButton.Left);
        Drag(grip.X, 200);
        _window.MouseUp(new Point(grip.X, 200), MouseButton.Left);
        Presto.Animate(box, new AvaloniaAnimationParams { ["Opacity"] = 0, Duration = 1000 });
        overlay.List.Refresh();
        overlay.List.Rows.SelectedItem = overlay.List.Items[0];
        overlay.Highlighter.Update(_window, null, overlay.List.SelectedRow);
        var adorners = AdornerLayer.GetAdornerLayer(box)!;
        Assert.Contains(overlay.Highlighter, adorners.Children);

        overlay.Collapse.IsChecked = true;
        _window.UpdateLayout();
        var later = Presto.Animate(box, new AvaloniaAnimationParams { ["Width"] = 100, Duration = 1000 });
        NextFrame();

        Assert.False(overlay.Body.IsVisible);
        Assert.False(Overlay.Grip.IsVisible);
        Assert.InRange(dock.Bounds.Height, 1, 79);
        Assert.DoesNotContain(overlay.Highlighter, adorners.Children);
        Assert.DoesNotContain(overlay.List.Items, row => row.Timer == later);

        overlay.Collapse.IsChecked = false;
        _window.UpdateLayout();
        NextFrame();

        Assert.Equal(300, dock.Bounds.Height);
        Assert.Contains(overlay.List.Items, row => row.Timer == later);
    }

    [AvaloniaFact]
    public void TheCloseButtonClosesTheOverlay()
    {
        Open();

        Panel.Close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Assert.False(PrestoDevTools.IsOpen(_window));
        Assert.False(Presto.Engine.Diagnostics.Enabled);
    }

    [AvaloniaTheory]
    [InlineData("Light", "#F3F3F3", "#D0D0D0")]
    [InlineData("Dark", "#202020", "#3C3C3C")]
    public void ThePaletteFollowsTheThemeVariant(string variant, string background, string border)
    {
        _window.RequestedThemeVariant = variant == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
        Open();

        Assert.Equal(Color.Parse(background), Assert.IsType<SolidColorBrush>(Panel.Background).Color);
        Assert.Equal(Color.Parse(border), Assert.IsType<SolidColorBrush>(Panel.BorderBrush).Color);
    }

    [AvaloniaFact]
    public void TheBarShowsTheEngineSpeedApartFromTheDilation()
    {
        var bar = Open();
        Presto.Engine.Speed = 0.5;

        bar.Refresh();

        Assert.Equal("speed 0.5×", bar.Speed.Text);
        Assert.Equal(1, Presto.Engine.TimeDilation);
        Assert.False(bar.Presets[2].IsChecked);
        Assert.True(bar.Presets[3].IsChecked);
    }

    [AvaloniaFact]
    public void EachNewEngineFrameUpdatesTheCounters()
    {
        var box = new Border { Width = 50, Height = 50 };
        _window.Content = new Panel { Children = { box } };
        var bar = Open();
        Presto.Animate(box, new AvaloniaAnimationParams { ["Opacity"] = 0, ["Width"] = 100, Duration = 1000 });

        Frames.Advance(16);
        bar.Refresh();

        Assert.Equal(("1", "2", "0"), (bar.Roots.Text, bar.Tweens.Text, bar.Springs.Text));
    }

    [AvaloniaFact]
    public void ACounterThatChangesWidthMovesNothingInTheBar()
    {
        var bar = Open();
        bar.Tweens.Text = "1";
        _window.UpdateLayout();
        var (springs, speed) = (bar.Springs.TranslatePoint(default, bar), bar.Speed.TranslatePoint(default, bar));

        bar.Tweens.Text = "888";
        _window.UpdateLayout();

        Assert.Equal((springs, speed), (bar.Springs.TranslatePoint(default, bar), bar.Speed.TranslatePoint(default, bar)));
        Assert.Contains(TextElement.GetFontFeatures(bar.Tweens)!, feature => feature is { Tag: "tnum", Value: 1 });
    }

    [AvaloniaFact]
    public void EachFrameStatisticExplainsItselfInATooltip()
    {
        var bar = Open();

        foreach (var number in new[] { bar.Roots, bar.Tweens, bar.Springs })
            Assert.False(string.IsNullOrEmpty(ToolTip.GetTip((Control)number.Parent!) as string));
    }

    [AvaloniaFact]
    public void TheOverlaysButtonHidesAndBringsBackTheChosenOverlays()
    {
        var overlays = Open().Overlays;

        Click(overlays.Toggle);
        Assert.Equal(RendererDebugOverlays.Fps, _window.RendererDiagnostics.DebugOverlays);
        Assert.True(overlays.Toggle.IsChecked);

        Click(overlays.More);
        Assert.True(overlays.More.Flyout!.IsOpen);
        foreach (var choice in overlays.Choices)
            choice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        const RendererDebugOverlays chosen = RendererDebugOverlays.DirtyRects | RendererDebugOverlays.LayoutTimeGraph | RendererDebugOverlays.RenderTimeGraph;
        Assert.Equal(chosen, _window.RendererDiagnostics.DebugOverlays);
        Assert.Equal([false, true, true, true], overlays.Choices.Select(choice => choice.IsChecked == true));
        overlays.More.Flyout.Hide();

        overlays.Toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(RendererDebugOverlays.None, _window.RendererDiagnostics.DebugOverlays);
        Assert.False(overlays.Toggle.IsChecked);

        overlays.Toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(chosen, _window.RendererDiagnostics.DebugOverlays);
    }

    [AvaloniaFact]
    public void TheOverlaysButtonFollowsOverlaysSwitchedElsewhere()
    {
        var bar = Open();

        _window.RendererDiagnostics.DebugOverlays = RendererDebugOverlays.DirtyRects;
        bar.Refresh();
        Assert.True(bar.Overlays.Toggle.IsChecked);
        Assert.True(bar.Overlays.Choices[1].IsChecked);

        _window.RendererDiagnostics.DebugOverlays = RendererDebugOverlays.None;
        bar.Refresh();
        Assert.False(bar.Overlays.Toggle.IsChecked);

        Click(bar.Overlays.Toggle);
        Assert.Equal(RendererDebugOverlays.DirtyRects, _window.RendererDiagnostics.DebugOverlays);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClosingRestoresTheOverlaysUnlessTheyWereSwitchedElsewhere(bool elsewhere)
    {
        _window.RendererDiagnostics.DebugOverlays = RendererDebugOverlays.DirtyRects;
        Click(Open().Overlays.Toggle);
        Assert.Equal(RendererDebugOverlays.None, _window.RendererDiagnostics.DebugOverlays);
        if (elsewhere)
            _window.RendererDiagnostics.DebugOverlays = RendererDebugOverlays.Fps;

        PrestoDevTools.Close(_window);

        Assert.Equal(elsewhere ? RendererDebugOverlays.Fps : RendererDebugOverlays.DirtyRects, _window.RendererDiagnostics.DebugOverlays);
    }

    [AvaloniaFact]
    public void TheFilterBoxesShareOneHeight()
    {
        Open();
        _window.UpdateLayout();
        var list = Panel.List;

        Assert.All(new Control[] { list.Search, list.StateFilter, list.HideInternal, list.CaptureTraces, list.Pick.Toggle }, box => Assert.Equal(24, box.Bounds.Height));
    }

    [AvaloniaFact]
    public void InWindowModeThePanelHasItsOwnWindowAndStillActsOnTheInspectedOne()
    {
        var box = new Border { Width = 50, Height = 50, Background = Brushes.Red };
        _window.Content = new Panel { Children = { box } };
        PrestoDevTools.Mode = DevToolsMode.Window;
        Open();
        var tools = Assert.IsType<DevToolsWindow>(TopLevel.GetTopLevel(Panel));
        Assert.Empty(OverlayLayer.GetOverlayLayer(_window)!.Children.OfType<DevToolsOverlay>());
        Presto.Animate(box, new AvaloniaAnimationParams { ["Opacity"] = 0, Duration = 1000 });

        Panel.List.Refresh();
        Panel.List.Rows.SelectedItem = Panel.List.Items[0];
        NextFrame();
        Assert.Contains(Panel.Highlighter, AdornerLayer.GetAdornerLayer(box)!.Children);

        Panel.List.Pick.Toggle.IsChecked = true;
        Click(box);
        Assert.Same(box, Panel.List.Pick.Picked);

        PrestoDevTools.Toggle(tools);
        Assert.False(tools.IsVisible);
        Assert.False(PrestoDevTools.IsOpen(_window));
        Assert.False(Presto.Engine.Diagnostics.Enabled);
    }

    [AvaloniaFact]
    public void TheSwitchButtonMovesThePanelBetweenTheWindowsAndKeepsTheEngineState()
    {
        var bar = Open();
        var panel = Panel;
        Click(bar.Presets[1]);

        Click(panel.Switch);
        Dispatcher.UIThread.RunJobs();
        var tools = Assert.IsType<DevToolsWindow>(TopLevel.GetTopLevel(panel));
        Assert.Equal(DevToolsMode.Window, PrestoDevTools.Mode);
        Assert.False(panel.Collapse.IsVisible);

        panel.Switch.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Same(_window, TopLevel.GetTopLevel(panel));
        Assert.False(tools.IsVisible);
        Assert.Equal(DevToolsMode.Floating, PrestoDevTools.Mode);
        Assert.Same(panel, Panel);
        Assert.True(Presto.Engine.Diagnostics.Enabled);
        Assert.Equal(0.25, Presto.Engine.TimeDilation);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClosingEitherWindowClosesDevTools(bool inspected)
    {
        PrestoDevTools.Mode = DevToolsMode.Window;
        Open();
        var tools = (DevToolsWindow)TopLevel.GetTopLevel(Panel)!;
        Presto.Engine.Freeze();

        (inspected ? _window : tools).Close();
        Dispatcher.UIThread.RunJobs();

        Assert.False(tools.IsVisible);
        Assert.False(PrestoDevTools.IsOpen(_window));
        Assert.False(Presto.Engine.Frozen);
        Assert.False(Presto.Engine.Diagnostics.Enabled);
    }

    [AvaloniaFact]
    public void ANarrowOverlayKeepsTheWholeBarInsideTheLayer()
    {
        var window = new Window { Width = 360, Height = 700 };
        window.Show();
        try
        {
            PrestoDevTools.Open(window);
            Dispatcher.UIThread.RunJobs();
            var layer = OverlayLayer.GetOverlayLayer(window)!;
            var panel = PrestoDevTools.PanelOf(window)!;
            window.UpdateLayout();

            var bar = panel.Transport;
            Assert.Contains(bar.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "tw");
            AssertInside(bar, layer);
            Assert.True(bar.Roots.TranslatePoint(default, bar)!.Value.Y > bar.Freeze.TranslatePoint(default, bar)!.Value.Y);
            Assert.True(panel.Inspector.Width <= layer.Bounds.Width / 2);
        }
        finally
        {
            PrestoDevTools.Close(window);
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ANarrowOverlayKeepsTheRenderThreadLineInsideTheLayer()
    {
        var content = new StackPanel();
        for (var i = 0; i < 12; i++)
            content.Children.Add(new ShaderCanvas { Height = 10 });
        var window = new Window { Width = 360, Height = 700, Content = content };
        window.Show();
        try
        {
            PrestoDevTools.Open(window);
            NextFrame();
            var layer = OverlayLayer.GetOverlayLayer(window)!;
            var line = PrestoDevTools.PanelOf(window)!.List.RenderThread;
            Assert.True(line.IsVisible);
            Assert.True(line.Line.TextLayout.TextLines.Count > 1);
            AssertInside(line.Toggle, layer);
            var closed = line.Bounds.Height;

            line.Toggle.IsChecked = true;
            window.UpdateLayout();
            AssertInside(line.Toggle, layer);
            Assert.True(((ScrollViewer)line.Entries.Parent!).Viewport.Height < line.Entries.Bounds.Height);
            Assert.True(line.TranslatePoint(new Point(line.Bounds.Width, line.Bounds.Height), layer)!.Value.Y <= layer.Bounds.Height);
            Assert.InRange(line.Bounds.Height, closed + 1, closed + 80);
        }
        finally
        {
            PrestoDevTools.Close(window);
            window.Close();
        }
    }

    [AvaloniaFact]
    public void TheBarShowsHiddenPausedOnlyWhileHiddenWithPauseOnHidden()
    {
        var bar = Open();
        var hidden = bar.HiddenNote;
        Assert.False(hidden.IsVisible);

        Presto.Engine.Hidden = true;
        bar.Refresh();
        Assert.True(hidden.IsVisible);
        Assert.Equal("hidden · paused", hidden.Text);

        Presto.Engine.PauseOnHidden = false;
        bar.Refresh();
        Assert.False(hidden.IsVisible);
    }

    private Control OpenPopup(string kind)
    {
        var owner = new Button();
        _window.Content = owner;
        _window.UpdateLayout();
        switch (kind)
        {
            case "ContextMenu":
                var item = new MenuItem { Header = "Item" };
                owner.ContextMenu = new ContextMenu { Items = { item } };
                owner.ContextMenu.Open();
                return item;
            case "ComboBox":
                var choice = new ComboBoxItem { Content = "Choice" };
                var combo = new ComboBox { Items = { choice } };
                _window.Content = combo;
                _window.UpdateLayout();
                combo.IsDropDownOpen = true;
                return choice;
            case "NestedFlyout":
                var outer = new Button();
                new Flyout { Content = outer }.ShowAt(owner);
                owner = outer;
                break;
        }
        var inside = new Button();
        new Flyout { Content = inside }.ShowAt(owner);
        return inside;
    }

    private TransportBar Open()
    {
        PrestoDevTools.Open(_window);
        Dispatcher.UIThread.RunJobs();
        return Panel.Transport;
    }

    private DevToolsOverlay Overlay => OverlayLayer.GetOverlayLayer(_window)!.Children.OfType<DevToolsOverlay>().Single();

    private DevToolsPanel Panel => PrestoDevTools.PanelOf(_window)!;

    private static void AssertInside(Control control, Control layer)
    {
        foreach (var child in control.GetVisualDescendants().OfType<Control>().Where(child => child.IsEffectivelyVisible))
        {
            var bounds = new Rect(child.TranslatePoint(default, layer)!.Value, child.Bounds.Size);
            Assert.True(new Rect(layer.Bounds.Size).Contains(bounds), $"{child} at {bounds} is outside {layer.Bounds}");
        }
    }

    private static void NextFrame()
    {
        for (var i = 0; i < 2; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    private void Drag(double x, double y)
    {
        _window.MouseMove(new Point(x, y), RawInputModifiers.LeftMouseButton);
        _window.UpdateLayout();
    }

    private void Click(Control button)
    {
        var center = Center(button, _window);
        _window.MouseDown(center, MouseButton.Left);
        _window.MouseUp(center, MouseButton.Left);
    }
}
