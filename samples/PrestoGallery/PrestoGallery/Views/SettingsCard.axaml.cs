using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace PrestoGallery.Views;

/// <summary>The gallery-wide settings, shown in <see cref="MainView"/>'s modal: the motion preference, the engine speed, a UI-thread freeze, whether all code shows, and Avalonia's diagnostic overlays.</summary>
public partial class SettingsCard : UserControl
{
    public SettingsCard() => InitializeComponent();

    /// <summary>Raised by the freeze button; the shell closes the card first, so the frozen page can be seen.</summary>
    public event EventHandler? FreezeRequested;

    public event EventHandler? CloseRequested;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UnionRectsToggle.IsVisible = TopLevel.GetTopLevel(this) is MainWindow;
    }

    private void RequestFreeze(object? sender, RoutedEventArgs e) => FreezeRequested?.Invoke(this, EventArgs.Empty);

    private void RequestClose(object? sender, RoutedEventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);
}
