using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;

namespace MonacoLabs.Presto.DevTools;

/// <summary>
/// Everything DevTools shows, whichever <see cref="IDevToolsHost"/> holds it. It uses no Presto animations and refreshes from
/// <see cref="TopLevel.RequestAnimationFrame"/>, so freezing the engine leaves it responsive and it never lists itself.
/// </summary>
internal sealed class DevToolsPanel : Border
{
    private const double NarrowWidth = 600;
    private const double InspectorWidth = 560;

    private readonly TextBlock _noSprings = DevToolsUi.Hint("No springs. This page lists motion values while they move, and the properties of every Animatable the engine's diagnostics have recorded.");
    private readonly Button _switch;
    private readonly Button _close;
    private int _frames;
    private int _springs;
    private IDevToolsHost? _host;

    internal DevToolsPanel(TopLevel inspected, Action close, Action<DevToolsMode> show)
    {
        Inspected = inspected;
        List = new TickableList(inspected);
        Transport = new TransportBar(inspected);
        Resources.ThemeDictionaries[ThemeVariant.Light] = DevToolsUi.Palette("#F3F3F3", "#D0D0D0", "#1B1B1B", "#18000000", "#40307FE8", "#307FE8");
        Resources.ThemeDictionaries[ThemeVariant.Dark] = DevToolsUi.Palette("#202020", "#3C3C3C", "#E8E8E8", "#1CFFFFFF", "#664C8DFF", "#4C8DFF");
        Bind(BackgroundProperty, this.GetResourceObservable(DevToolsUi.BackgroundKey));
        Bind(BorderBrushProperty, this.GetResourceObservable(DevToolsUi.BorderKey));
        Bind(TextElement.ForegroundProperty, this.GetResourceObservable(DevToolsUi.TextKey));
        // Digits of one width, so a value that changes every frame does not shake.
        TextElement.SetFontFeatures(this, FontFeatureCollection.Parse("+tnum"));

        _switch = new Button { IsVisible = inspected is Window };
        // Posted, so the click is over before the window it came from closes.
        _switch.Click += (_, _) => Dispatcher.UIThread.Post(() => show(Host?.Mode == DevToolsMode.Window ? DevToolsMode.Floating : DevToolsMode.Window));
        Collapse = DevToolsUi.Icon(new ToggleButton(), DevToolsUi.CollapseIcon, "Collapse", "Collapse to the toolbar, or open again");
        Collapse.IsCheckedChanged += (_, _) => SetCollapsed(Collapse.IsChecked == true);
        _close = DevToolsUi.Icon(new Button(), DevToolsUi.CloseIcon, "Close");
        _close.Click += (_, _) => close();
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Top, Children = { _switch, Collapse, _close } };
        DockPanel.SetDock(actions, Dock.Right);
        var header = new DockPanel { Margin = new Thickness(6, 5, 6, 4), Children = { actions, Transport } };
        DockPanel.SetDock(header, Dock.Top);

        DockPanel.SetDock(Inspector, Dock.Right);
        List.ClipToBounds = true;
        var animations = new DockPanel { Children = { Inspector, List } };
        var titles = SpringsPanel.Header();
        titles.Margin = new Thickness(6, 0, 6, 2);
        titles.Bind(IsVisibleProperty, Springs.GetObservable(IsVisibleProperty));
        DockPanel.SetDock(titles, Dock.Top);
        var springs = new DockPanel { IsVisible = false, Children = { titles, new Panel { Children = { _noSprings, new ScrollViewer { Content = Springs } } } } };
        AnimationsPage.IsCheckedChanged += (_, _) =>
        {
            var shown = AnimationsPage.IsChecked == true;
            animations.IsVisible = List.Filters.IsVisible = shown;
            springs.IsVisible = !shown;
            if (!shown)
                Highlighter.Hide();
        };
        var pages = new StackPanel { Orientation = Orientation.Horizontal, Children = { AnimationsPage, SpringsPage } };
        var strip = new WrapPanel { ItemSpacing = 12, LineSpacing = 4, Margin = new Thickness(6, 5), Children = { pages, List.Filters } };
        DockPanel.SetDock(strip, Dock.Top);
        Body = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = new DockPanel { Children = { strip, new Panel { Children = { animations, springs } } } } };
        Body.Bind(BorderBrushProperty, this.GetResourceObservable(DevToolsUi.BorderKey));
        Child = new DockPanel { Children = { header, Body } };
        SizeChanged += (_, e) => Fit(e.NewSize.Width);
    }

    /// <summary>The top level whose targets are outlined and picked, which is not the one the panel is in when it has a window.</summary>
    internal TopLevel Inspected { get; }

    internal IDevToolsHost? Host
    {
        get => _host;
        set
        {
            _host = value;
            var windowed = value?.Mode == DevToolsMode.Window;
            DevToolsUi.Icon(_switch, windowed ? DevToolsUi.DockIcon : DevToolsUi.WindowIcon, windowed ? "Dock in the app's window" : "Open in its own window");
            Collapse.IsVisible = _close.IsVisible = !windowed;
            BorderThickness = new Thickness(0, windowed ? 0 : 1, 0, 0);
            if (windowed)
                Collapse.IsChecked = false;
        }
    }

    internal TransportBar Transport { get; }

    internal Button Switch => _switch;

    internal ToggleButton Collapse { get; }

    internal Button Close => _close;

    internal RadioButton AnimationsPage { get; } = DevToolsUi.Flat(new RadioButton { Content = "Animations", IsChecked = true }, "Everything running, with its tweens");

    /// <summary>Shows the springs page; its text counts what is on it.</summary>
    internal RadioButton SpringsPage { get; } = DevToolsUi.Flat(new RadioButton { Content = "Springs", MinWidth = 78 }, "Motion values and Animatables, with their targets and speeds");

    /// <summary>The area below the transport bar, hidden while collapsed.</summary>
    internal Border Body { get; }

    internal TickableList List { get; }

    internal RootInspector Inspector { get; } = new();

    internal SpringsPanel Springs { get; } = new();

    internal TargetHighlighter Highlighter { get; } = new();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (TopLevel.GetTopLevel(this) is not { } top)
            return;
        // A frame still queued on the host the panel left finds its number passed, so moving never leaves two loops.
        var frames = ++_frames;
        void Frame(TimeSpan _)
        {
            if (frames != _frames)
                return;
            Refresh();
            top.RequestAnimationFrame(Frame);
        }
        top.RequestAnimationFrame(Frame);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _frames++;
        Highlighter.Hide();
    }

    /// <summary>Polls everything shown; called once per frame.</summary>
    internal void Refresh()
    {
        Transport.Refresh();
        if (!Body.IsVisible)
            return;
        Springs.Refresh();
        _noSprings.IsVisible = !Springs.IsVisible;
        if (Springs.Children.Count != _springs)
        {
            _springs = Springs.Children.Count;
            SpringsPage.Content = _springs == 0 ? "Springs" : $"Springs {_springs}";
        }
        if (AnimationsPage.IsChecked != true)
            return;
        List.Refresh();
        Inspector.Refresh(List.SelectedTimer, List.SelectedTween);
        Highlighter.Update(Inspected, List.HoveredRow, List.SelectedRow, List.RenderThread.HoveredHost);
    }

    private void SetCollapsed(bool collapsed)
    {
        Body.IsVisible = !collapsed;
        ((Control)Collapse.Content!).RenderTransform = collapsed ? new RotateTransform(180) : null;
        if (collapsed)
            Highlighter.Hide();
        Host?.Collapse(collapsed);
    }

    private void Fit(double width)
    {
        Transport.Narrow = width < NarrowWidth;
        Inspector.Width = Math.Min(InspectorWidth, Math.Floor(width / 2));
    }
}
