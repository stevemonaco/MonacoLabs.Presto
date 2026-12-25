using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using PrestoGallery.ViewModels;

namespace PrestoGallery.Views;

public partial class MainWindow : Window
{
    private MainViewModel? _gallery;

    public MainWindow()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_gallery != null)
            _gallery.PropertyChanged -= GalleryChanged;
        _gallery = DataContext as MainViewModel;
        if (_gallery != null)
            _gallery.PropertyChanged += GalleryChanged;
    }

    // Posted, so the click that asked for it is over before its window closes.
    private void GalleryChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SeparateDirtyRects))
            Dispatcher.UIThread.Post(Reopen);
    }

    // Avalonia reads the option only as a window is created, so the view moves to a new one with its page and state.
    private void Reopen()
    {
        if (_gallery is not { } gallery || Content is not MainView view || App.Composition.UseRegionDirtyRectClipping == gallery.SeparateDirtyRects)
            return;
        App.Composition.UseRegionDirtyRectClipping = gallery.SeparateDirtyRects;
        // Its own value, or leaving the window would clear the view's bindings.
        view.DataContext = gallery;
        Content = null;
        DataContext = null;
        var next = new MainWindow
        {
            DataContext = gallery,
            Content = view,
            Width = ClientSize.Width,
            Height = ClientSize.Height,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Position = Position,
            WindowState = WindowState,
        };
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = next;
        next.Show();
        Close();
    }
}
