using Avalonia.Controls;
using Avalonia.Input.GestureRecognizers;
using Avalonia.Interactivity;

namespace PrestoGallery.Pages;

/// <summary>The detail page the Page transitions app pushes: a place's photos in a <c>Carousel</c> that follows a drag, above its blurb.</summary>
public partial class PageTransitionsDetail : ContentPage
{
    public PageTransitionsDetail() => InitializeComponent();

    // Carousel's swipe takes touch and pen only, and the desktop gallery is driven with a mouse.
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        foreach (var swipe in Strip.ItemsPanelRoot!.GestureRecognizers.OfType<SwipeGestureRecognizer>())
            swipe.IsMouseEnabled = true;
    }
}
