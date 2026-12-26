using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.DevTools;
using PrestoGallery.ViewModels;

namespace PrestoGallery.Views;

/// <summary>The gallery's nav tree and search box, with the DevTools, settings and collapse buttons, hosted by <see cref="MainView"/>.</summary>
public partial class GalleryNav : UserControl
{
    private const double RiseCascade = 300;
    private const double PageCascade = 150;

    public static readonly AnimationBuilder RiseIn = Presto.Build()
        .Opacity(1, from: 0).Y(0, from: 8).Duration(280).Delay((FunctionValue)RowOrder).Ease(Eases.OutQuart)
        .WhenReduced(reduced => reduced.Opacity(1).Duration(0).Delay(0));

    public static readonly AnimationBuilder PageUnfolded = Presto.Build()
        .Opacity(1, from: 0).Duration(200).Delay((FunctionValue)PageOrder).Ease(Eases.OutQuad)
        .WhenReduced(reduced => reduced.Opacity(1).Duration(0).Delay(0));

    public static readonly AnimationBuilder HoverFade = Presto.Build()
        .Opacity(1).Duration(120).Ease(Eases.OutQuad)
        .WhenReduced(reduced => reduced.Opacity(1).Duration(0));

    public static readonly AnimationBuilder Glide = Presto.Build().Duration(450).Ease(Eases.Spring(bounce: .2, duration: 450).Ease);

    public static readonly AnimationBuilder HoverNudge = Presto.Build().X(3).Duration(120).Ease(Eases.OutQuad).WhenReduced(_ => { });

    static GalleryNav() => DataContextProperty.Changed.AddClassHandler<TreeViewItem>(static (item, _) =>
    {
        item.Classes.Set("group", item.DataContext is GalleryGroup);
        item.Classes.Set("pinned", item.DataContext is NavSection { IsPinned: true });
    });

    public GalleryNav()
    {
        InitializeComponent();
        Nav.AddHandler(PointerPressedEvent, NavPressed, RoutingStrategies.Tunnel);
        Nav.AddHandler(KeyDownEvent, NavArrowed, RoutingStrategies.Tunnel);
    }

    /// <summary>Raised by the hide-sidebar button.</summary>
    public event EventHandler<RoutedEventArgs>? CollapseRequested;

    /// <summary>Raised by the settings gear, which is the event's source.</summary>
    public event EventHandler<RoutedEventArgs>? SettingsRequested;

    public bool IsSearchFocused => SearchBox.IsFocused;

    /// <summary>The settings gear, which the settings card opens from.</summary>
    public Button Gear => SettingsGear;

    public void FocusSearch()
    {
        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    private void RequestCollapse(object? sender, RoutedEventArgs e) => CollapseRequested?.Invoke(this, e);

    private void RequestSettings(object? sender, RoutedEventArgs e) => SettingsRequested?.Invoke(this, e);

    private void ToggleDevTools(object? sender, RoutedEventArgs e) => PrestoDevTools.Toggle(TopLevel.GetTopLevel(this)!);

    private void NavSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel)
            return;
        // A section root only groups pages: putting it back leaves the current page selected and on screen.
        if (Nav.SelectedItem is GalleryPage page)
            viewModel.SelectedPage = page;
        else
            Nav.SelectedItem = viewModel.NavSelectedPage;
    }

    private void NavTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is MainViewModel viewModel
            && (e.Source as Visual)?.FindAncestorOfType<TreeViewItem>(includeSelf: true) is { DataContext: GalleryPage page })
        {
            viewModel.OpenFromNav(page);
        }
    }

    private void NavKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is MainViewModel viewModel && Nav.SelectedItem is GalleryPage page)
            viewModel.OpenFromNav(page);
    }

    // Tunneling and handled, so the TreeView never selects the section and scrolls the open page back into view. A press on a
    // subheading, which is disabled, or between rows also lands on the section, but only its own header folds it.
    private void NavPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(Nav).Properties.IsLeftButtonPressed
            || (e.Source as Visual)?.FindAncestorOfType<TreeViewItem>(includeSelf: true) is not { DataContext: NavSection section } item)
        {
            return;
        }

        e.Handled = true;
        if (((Visual)e.Source).GetSelfAndVisualAncestors().TakeWhile(visual => visual != item).Any(visual => visual.Name == "PART_LayoutRoot"))
            section.IsExpanded = !section.IsExpanded;
    }

    // A subheading is disabled, which stops the tree's own arrow keys at it, so Up and Down walk the shown headers and pages here.
    private void NavArrowed(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Up or Key.Down) || e.KeyModifiers != KeyModifiers.None || DataContext is not MainViewModel gallery
            || (e.Source as Visual)?.FindAncestorOfType<TreeViewItem>(includeSelf: true) is not { DataContext: { } current })
        {
            return;
        }

        var rows = gallery.VisibleSections.SelectMany(section =>
            (section.IsExpanded ? section.Pages.Cast<object>() : []).Prepend(section).Where(row => row is GalleryPage || row is NavSection { IsPinned: false })).ToList();
        var index = rows.IndexOf(current) + (e.Key == Key.Down ? 1 : -1);
        e.Handled = true;
        if (index < 0 || index >= rows.Count)
            return;
        if (rows[index] is GalleryPage page)
            Nav.SelectedItem = page;
        Nav.TreeContainerFromItem(rows[index])?.Focus(NavigationMethod.Directional);
    }
    // The whole nav cascades in over RiseCascade ms however many rows it shows.
    private static TweenValue RowOrder(object target, int index, int total)
    {
        if (target is not Control { DataContext: { } item } header || header.FindAncestorOfType<TreeView>()?.DataContext is not MainViewModel gallery)
            return 0;
        var rows = gallery.VisibleSections.SelectMany(section => section.Rows.Prepend(section)).ToList();
        return RiseCascade * rows.IndexOf(item) / rows.Count;
    }

    private static TweenValue PageOrder(object target, int index, int total) =>
        target is TreeViewItem { Parent: TreeViewItem section } page ? PageCascade * section.IndexFromContainer(page) / section.ItemCount : 0;
}
