using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Rendering.Composition;
using MonacoLabs.Presto;
using MonacoLabs.Presto.DevTools;
using PrestoGallery.ViewModels;
using PrestoGallery.Views;

namespace PrestoGallery;

public partial class App : Application
{
    /// <summary>Set by a head before the app starts; applied to the first view model and the main window.</summary>
    public static LaunchOptions Launch { get; set; } = new();

    /// <summary>The options a desktop head starts Avalonia with. A window reads them once, as it is created.</summary>
    public static CompositionOptions Composition { get; } = new() { UseRegionDirtyRectClipping = true };

    /// <summary>The options every head starts Skia with: Avalonia's 29 MB GPU cache holds only three 1920 px photos, and uploads what overflows it again every frame.</summary>
    public static SkiaOptions Skia { get; } = new() { MaxGpuResourceSizeBytes = 256 * 1024 * 1024 };

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
#if DEBUG
        this.AttachDeveloperTools();
        #region snippet DevToolsAttach
        Presto.Engine.Diagnostics.Enabled = true;
        Control.LoadedEvent.AddClassHandler<TopLevel>((top, _) => PrestoDevTools.Attach(top));
        #endregion
#endif
#if PRESTO_HOTRELOAD
        AvaloniaUI.DiagnosticsSupport.HotReload.HotReloadDiagnostics.EntryLogged +=
            entry => Console.WriteLine($"[HotReload:{entry.Level}] {entry.Message}");
#endif
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (Launch.FramePacing is { } paced && Presto.Engine.FrameSource is AvaloniaFrameSource source)
            source.Paced = paced;
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow { DataContext = CreateViewModel() };
            if (Launch is { Width: { } width, Height: { } height })
            {
                window.Width = width;
                window.Height = height;
            }
            desktop.MainWindow = window;
        }
        else if (ApplicationLifetime is IActivityApplicationLifetime singleViewFactoryApplicationLifetime)
        {
            singleViewFactoryApplicationLifetime.MainViewFactory = () => new MainView { DataContext = CreateViewModel() };
        }
        else if (ApplicationLifetime is ISingleViewApplicationLifetime singleViewPlatform)
        {
            singleViewPlatform.MainView = new MainView
            {
                DataContext = CreateViewModel()
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static MainViewModel CreateViewModel()
    {
        var viewModel = new MainViewModel(Launch.Page);
        if (Launch.Motion is { } motion)
            viewModel.Motion = motion;
        return viewModel;
    }
}
