using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Rendering;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using PrestoGallery.Showcase;
using PrestoGallery.ViewModels;

namespace PrestoGallery.Views;

public partial class MainView : UserControl
{
    private const double CompactBreakpoint = 720;
    private const double ShortBreakpoint = 500;

    private readonly IPageTransition _fadeThrough = Recipes.PageFadeThrough();
    private readonly IPageTransition _push = Recipes.PagePush(Edge.Right);
    private TopLevel? _top;
    private MainViewModel? _gallery;
    private bool? _compact;
    private CancellationTokenSource? _pushing;
    private Thickness _wideMargin;

    public MainView()
    {
        InitializeComponent();
        PageScroller.PropertyChanged += (_, e) =>
        {
            if (e.Property == ScrollViewer.ViewportProperty)
                FitPage();
        };
        Header.SizeChanged += (_, _) => FitPage();
        PageHost.PropertyChanged += (_, e) =>
        {
            if (e.Property != ContentControl.ContentProperty)
                return;
            PageScroller.Offset = default;
            About.IsChecked = false;
            FitPage();
        };
    }

    // On the top level, so Ctrl+F and Ctrl+B work with nothing focused and before a page can handle them.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _top = TopLevel.GetTopLevel(this);
        _top?.AddHandler(KeyDownEvent, HandleKeyDown, RoutingStrategies.Tunnel);
        _top?.AddHandler(PointerPressedEvent, HandleBackButton);
        _top?.AddHandler(TopLevel.BackRequestedEvent, HandleBackRequest);
        _top?.RendererDiagnostics.PropertyChanged += DiagnosticsChanged;
        ShowOverlays();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _top?.RemoveHandler(KeyDownEvent, HandleKeyDown);
        _top?.RemoveHandler(PointerPressedEvent, HandleBackButton);
        _top?.RemoveHandler(TopLevel.BackRequestedEvent, HandleBackRequest);
        _top?.RendererDiagnostics.PropertyChanged -= DiagnosticsChanged;
        _top = null;
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_gallery != null)
            _gallery.PropertyChanged -= GalleryChanged;
        _gallery = DataContext as MainViewModel;
        if (_gallery != null)
            _gallery.PropertyChanged += GalleryChanged;
        ShowOverlays();
        _compact = null;
        InvalidateMeasure();
    }

    // Measured before the page host is templated, so the first page arrives as its initial content.
    protected override Size MeasureOverride(Size availableSize)
    {
        ApplyLayout(availableSize);
        return base.MeasureOverride(availableSize);
    }

    private void ApplyLayout(Size available)
    {
        if (_gallery == null || double.IsInfinity(available.Width))
            return;
        var compact = available.Width < CompactBreakpoint || available.Height < ShortBreakpoint;
        if (compact == _compact)
            return;
        // A collapsed pane clips the nav through a negative margin, which Home must not keep.
        if (compact)
        {
            _wideMargin = Navigation.Margin;
            Navigation.Margin = default;
        }
        else if (_compact == true)
        {
            Navigation.Margin = _wideMargin;
        }
        // Reported before _compact changes, so a first AtHome plays no push.
        _gallery.IsCompact = compact;
        _compact = compact;
        Move(Navigation, compact ? Home : SidebarSlot);
        Move(PageLayers, compact ? PageLevel : PageSlot);
        Navigation.Classes.Set("compact", compact);
        PageColumn.Classes.Set("compact", compact);
        Settings.Classes.Set("touch", compact);
        Shell.IsVisible = !compact;
        Levels.IsVisible = compact;
        Home.IsVisible = _gallery.AtHome;
        PageLevel.IsVisible = !_gallery.AtHome;
        ShowPaneControls();
        UpdatePageTransition();
        FitPage();
    }

    // A page that fills the viewport fits under the header when wide; in compact the header scrolls away above it.
    private void FitPage()
    {
        var margin = PageColumn.Margin;
        var below = PageScroller.Viewport.Height - margin.Top - margin.Bottom;
        if (below <= 0)
            return;
        var rest = Math.Max(0, below - Header.Bounds.Height - Header.Margin.Bottom);
        var fills = PageHost.Content is ShowcasePage { FillsViewport: true };
        PageHost.Height = !fills ? double.NaN : _compact == true ? below : rest;
        PageHost.MinHeight = fills ? 0 : rest;
    }

    // Only the keyboard scrolls to the focus: reactivating the window restores it to the last clicked control, wherever that is.
    private void PageGotFocus(object? sender, FocusChangedEventArgs e)
    {
        if (e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional && e.Source is Control source)
            source.BringIntoView();
    }

    private static void Move(Control child, Decorator to)
    {
        if (child.Parent == to)
            return;
        ((Decorator)child.Parent!).Child = null;
        to.Child = child;
    }

    // At Home the page host swaps without a transition, so a page opened from Home only rides in on its level.
    private void UpdatePageTransition() =>
        PageHost.PageTransition = _compact != true ? _fadeThrough : _gallery!.AtHome ? null : _push;

    private void ShowOverlays()
    {
        if (_gallery != null)
            _top?.RendererDiagnostics.DebugOverlays = _gallery.Overlays;
    }

    // Presto DevTools and Avalonia's own switch the same overlays.
    private void DiagnosticsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RendererDiagnostics.DebugOverlays) && _top != null)
            _gallery?.Overlays = _top.RendererDiagnostics.DebugOverlays;
    }

    private void GalleryChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.Overlays))
            ShowOverlays();
        // Going wide from Home opens a page while _compact is still true; the switch itself plays no push.
        if (e.PropertyName != nameof(MainViewModel.AtHome) || _compact != true || !_gallery!.IsCompact)
            return;
        UpdatePageTransition();
        _pushing?.Cancel();
        _pushing = new CancellationTokenSource();
        var home = _gallery.AtHome;
        _ = _push.Start(home ? PageLevel : Home, home ? Home : PageLevel, !home, _pushing.Token);
    }

    // Left unhandled at Home, so the platform can close or background the app.
    private void HandleBackRequest(object? sender, RoutedEventArgs e)
    {
        if (_compact == true)
            e.Handled = GoBack();
    }

    // Inside the page, Alt+Left goes back only when the page left it unhandled, so the Board's reorder keeps it.
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && IsBackKey(e))
            e.Handled = GoBack();
    }

    private void HandleKeyDown(object? sender, KeyEventArgs e)
    {
        // Outside the page the nav's and directional focus's arrow handling would take Alt+Left first.
        if (IsBackKey(e) && !(e.Source is Visual source && PageHost.IsVisualAncestorOf(source)))
        {
            e.Handled = GoBack();
            return;
        }
        var command = (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;
        // AltGr reads as Ctrl+Alt, and on many layouts it is how a bracket is typed.
        if (command && !e.KeyModifiers.HasFlag(KeyModifiers.Alt) && HandleSettingsKey(e))
        {
            e.Handled = true;
            return;
        }
        var compact = _compact == true;
        if (command && e.Key == Key.F && (!compact || _gallery is { AtHome: true }))
        {
            if (!compact && Pane.IsCollapsed(SidebarColumn))
                TogglePane(null, e);
            Navigation.FocusSearch();
        }
        else if (command && e.Key == Key.B && !compact)
        {
            TogglePane(null, e);
        }
        else if (!Navigation.IsSearchFocused || _gallery is not { } viewModel)
        {
            return;
        }
        else if (e.Key == Key.Escape)
        {
            viewModel.SearchText = "";
        }
        else if (e.Key == Key.Enter)
        {
            viewModel.OpenFirstMatch();
        }
        else
        {
            return;
        }

        e.Handled = true;
    }

    private void HandleBackButton(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(null).Properties.PointerUpdateKind == PointerUpdateKind.XButton1Pressed)
            e.Handled = GoBack();
    }

    private static bool IsBackKey(KeyEventArgs e) => e.Key == Key.Left && e.KeyModifiers == KeyModifiers.Alt;

    private bool GoBack()
    {
        if (_gallery is not { CanGoBack: true } viewModel)
            return false;
        viewModel.GoBack();
        return true;
    }

    private void TogglePane(object? sender, RoutedEventArgs e)
    {
        Pane.Toggle(SidebarColumn, Navigation);
        Splitter.IsVisible = !Pane.IsCollapsed(SidebarColumn);
        ShowPaneControls();
    }

    // The settings gear lives in the sidebar, so the header carries one whenever the sidebar is out of sight.
    private void ShowPaneControls()
    {
        var collapsed = Pane.IsCollapsed(SidebarColumn);
        ExpandPane.IsVisible = _compact != true && collapsed;
        HeaderGear.IsVisible = _compact == true || collapsed;
    }

    // By position as well as by character, so the brackets stay next to each other on layouts that print something else there.
    private bool HandleSettingsKey(KeyEventArgs e)
    {
        if (_gallery is not { } gallery)
            return false;
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        if (!shift && (e.Key == Key.OemComma || e.PhysicalKey == PhysicalKey.Comma))
        {
            ToggleSettings(HeaderGear.IsVisible ? HeaderGear : Navigation.Gear);
        }
        else if (!shift && (e.Key == Key.OemOpenBrackets || e.PhysicalKey == PhysicalKey.BracketLeft))
        {
            StepSpeed(gallery, -1);
        }
        else if (!shift && (e.Key == Key.OemCloseBrackets || e.PhysicalKey == PhysicalKey.BracketRight))
        {
            StepSpeed(gallery, 1);
        }
        else if (!shift && e.Key == Key.M)
        {
            gallery.ToggleReducedMotion();
            Flash(gallery.Motion == MotionPreference.Reduced ? "Reduced motion" : "Full motion");
        }
        else if (!shift && e.Key == Key.G)
        {
            gallery.ToggleOverlays();
            Flash(gallery.Overlays == RendererDebugOverlays.None ? "Overlays off" : "Overlays on");
        }
        else if (!shift && e.Key == Key.E)
        {
            gallery.ShowsAllCode = !gallery.ShowsAllCode;
            Flash(gallery.ShowsAllCode ? "All code shown" : "Code as each page starts");
        }
        else if (!shift && e.Key == Key.U)
        {
            Freeze();
        }
        else
        {
            return false;
        }

        return true;
    }

    private void StepSpeed(MainViewModel gallery, int by)
    {
        gallery.StepSpeed(by);
        Flash(string.Create(CultureInfo.InvariantCulture, $"Speed {gallery.Speed:0.##}×"));
    }

    private void OpenSettings(object? sender, RoutedEventArgs e) => ToggleSettings(e.Source as Visual);

    private void CloseSettings(object? sender, EventArgs e) => SettingsModal.Close();

    // Slowed down, the modal's circular reveal would keep the card out of reach, so it opens without an origin and shows at once.
    private void ToggleSettings(Visual? from)
    {
        if (SettingsModal.IsOpen)
            SettingsModal.Close();
        else
            SettingsModal.Open(_gallery is { Speed: < 1 } ? null : from);
    }

    private void FreezeFromSettings(object? sender, EventArgs e) => Freeze();

    private void Freeze()
    {
        SettingsModal.Close();
        Flash("UI thread frozen for 2 s");
        FreezeOnceSettingsLeft();
    }

    // A dispatcher stopped sooner would hold the card's exit half played over the page it is meant to show.
    private void FreezeOnceSettingsLeft()
    {
        if (SettingsModal.IsOpen)
            return;
        if (Settings.IsEffectivelyVisible)
            _top?.RequestAnimationFrame(_ => FreezeOnceSettingsLeft());
        else
            UiThread.FreezeAfterCommit(this, TimeSpan.FromSeconds(2));
    }

    private void Flash(string text)
    {
        HudText.Text = text;
        Hud.Opacity = 1;
        // Timed against the wall clock, whatever speed a hotkey has just set.
        Hud.Animate(b => b.Opacity(0).Delay(1200).Duration(300).PlaybackRate(1 / Presto.Engine.Speed));
    }

    private ColumnDefinition SidebarColumn => Shell.ColumnDefinitions[0];
}
