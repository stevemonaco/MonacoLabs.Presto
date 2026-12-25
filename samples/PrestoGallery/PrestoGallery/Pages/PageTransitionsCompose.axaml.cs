using Avalonia.Controls;
using Avalonia.Interactivity;

namespace PrestoGallery.Pages;

/// <summary>The compose page the Page transitions app presents as a modal; either button dismisses it.</summary>
public partial class PageTransitionsCompose : ContentPage
{
    public PageTransitionsCompose() => InitializeComponent();

    private void Dismiss(object? sender, RoutedEventArgs e) => _ = Navigation?.PopModalAsync();
}
