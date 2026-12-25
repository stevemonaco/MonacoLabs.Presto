using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Threading;
using MonacoLabs.Presto;
using PrestoGallery.Showcase;

namespace PrestoGallery.Pages;

/// <summary>
/// The page recipes in a small app made of Avalonia's page hosts, then side by side: a <c>TabbedPage</c> in a <c>NavigationPage</c> that
/// pushes a page with a swipeable <c>Carousel</c> and presents a modal, each kind of navigation under a picked recipe with its host's
/// markup printed, and a grid that loops every recipe between the same two pages. The notes hold a hand-built pair and the stress checks.
/// </summary>
public partial class PageTransitionsPage : ShowcasePage
{
    private const double Period = 1800;

    private static readonly (PrestoPageTransition Value, string Code) Custom = Snippet.Of(new PrestoPageTransition
    {
        Enter = Presto.Build().Opacity(from: 0).Scale(from: 1.08).Rotate(from: -3)
            .Duration(450).Ease(Eases.OutQuint),
        Exit = Presto.Build().Opacity(0).Scale(0.94)
            .Duration(200).Ease(Eases.InQuad),
    });

    private Control _printed;
    private bool _forward;
    private Task _step = Task.CompletedTask;
    private int _own;

    public PageTransitionsPage()
    {
        InitializeComponent();
        FollowsReducedMotion = true;
        Tiles.Children.AddRange(
        [
            new PageTransitionsTile("PageFadeThrough", "Peers with no order: top-level destinations", Recipes.PageFadeThrough()),
            new PageTransitionsTile("PageSharedAxis X", "Peers in an order, such as tabs", Recipes.PageSharedAxis(PageAxis.X)),
            new PageTransitionsTile("PageSharedAxis Y", "Peers in an order, such as steps", Recipes.PageSharedAxis(PageAxis.Y)),
            new PageTransitionsTile("PageSharedAxis Z", "Parent to child on desktop", Recipes.PageSharedAxis(PageAxis.Z)),
            new PageTransitionsTile("PagePush", "Parent to child: list to detail", Recipes.PagePush(Edge.Right)),
            new PageTransitionsTile("PageCover", "A modal task: compose, settings", Recipes.PageCover()),
            new PageTransitionsTile("PageSlide", "A continuous strip: carousel, pager", Recipes.PageSlide(Edge.Right)),
            new PageTransitionsTile("PageFade", "Pictures, or pages that share a layout", Recipes.PageFade()),
            new PageTransitionsTile("PageBloom", "A brand moment", Recipes.PageBloom()),
        ]);

        Tabs.SelectionChanged += (_, _) => Print(Tabs);
        Stack.PropertyChanged += (_, e) =>
        {
            if (e.Property == NavigationPage.IsNavigatingProperty && Stack.IsNavigating)
                Print(Stack);
        };
        Stack.AddHandler(SelectingItemsControl.SelectionChangedEvent, (_, e) =>
        {
            if (e.Source is Carousel strip && e.RemovedItems.Count > 0)
                Print(strip);
        });
        foreach (var picker in (ComboBox[])[TabsPicker, PushPicker, ModalPicker])
            picker.SelectionChanged += RecipePicked;
        Print(_printed = Tabs);

        Own.PageTransition = Custom.Value;
        Own.Content = Picture();
        OwnCode.Code = $"host.PageTransition = {Custom.Code};";
    }

    protected override void OnAttached()
    {
        _forward = false;
        _step = Task.CompletedTask;
        PrestoAvalonia.AfterArrange(Tiles, PlayTiles);
        if (Presto.Defaults.ReducedMotion)
            return;
        Presto.CreateTimer(new() { Duration = Period, Loop = true, OnLoop = _ => Scope.Execute(_ => PlayTiles()) });
    }

    // A recipe started the other way mid-flight does not come to rest (BACKLOG, BRIDGE-PAGES), so a step inside another is dropped.
    private void PlayTiles()
    {
        if (!_step.IsCompleted)
            return;
        _forward = !_forward;
        _step = Task.WhenAll(Tiles.Children.OfType<PageTransitionsTile>().Select(tile => tile.Play(_forward)));
    }

    // Reduced, nothing loops, so Replay steps the tiles.
    private void Replay(object? sender, RoutedEventArgs e) => Scope.Execute(_ => PlayTiles());

    private void RecipePicked(object? sender, SelectionChangedEventArgs e)
    {
        var picked = (IPageTransition)((ComboBoxItem)((ComboBox)sender!).SelectedItem!).Tag!;
        if (sender == TabsPicker)
            Tabs.PageTransition = picked;
        else if (sender == PushPicker)
            Stack.PageTransition = picked;
        else
            Stack.ModalTransition = picked;
        Print(_printed);
    }

    private void Print(Control host)
    {
        _printed = host;
        HostCode.Code = host switch
        {
            TabbedPage => Picked(Snippets.PageTransitionsTabs, TabsPicker),
            NavigationPage => Picked(Picked(Snippets.PageTransitionsStack, PushPicker), ModalPicker),
            _ => Snippets.PageTransitionsStrip,
        };
    }

    // A picker's first item is the markup its host declares, and every item's label is the markup of its own transition.
    private static string Picked(string markup, ComboBox picker) =>
        markup.Replace(Label(picker.Items[0]), Label(picker.SelectedItem));

    private static string Label(object? item) => (string)((ComboBoxItem)item!).Content!;

    private void PlaceClicked(object? sender, RoutedEventArgs e) =>
        _ = Stack.PushAsync(new PageTransitionsDetail { DataContext = ((Control)sender!).DataContext });

    private void ComposeClicked(object? sender, RoutedEventArgs e) => _ = Stack.PushModalAsync(new PageTransitionsCompose());

    private void NextClicked(object? sender, RoutedEventArgs e) => Go(1);

    private void BackClicked(object? sender, RoutedEventArgs e) => Go(-1);

    private void Go(int step)
    {
        _own = (_own + step + Datasets.Places.Count) % Datasets.Places.Count;
        Own.IsTransitionReversed = step < 0;
        Own.Content = Picture();
    }

    private Border Picture() => new()
    {
        CornerRadius = new(10),
        ClipToBounds = true,
        Child = new Scenery { Hue = Datasets.Places[_own].Hue, Index = _own },
    };

    private void FreezeClicked(object? sender, RoutedEventArgs e)
    {
        Go(1);
        UiThread.FreezeAfterCommit(this, TimeSpan.FromSeconds(2));
    }

    // Restored at Background priority, after the layout pass that starts the second transition.
    private void CrossThreadClicked(object? sender, RoutedEventArgs e)
    {
        Go(1);
        DispatcherTimer.RunOnce(() =>
        {
            Own.PageTransition = new PrestoPageTransition { Enter = Custom.Value.Enter, Exit = Custom.Value.Exit, Thread = AnimationThread.UIThread };
            Go(1);
            Dispatcher.UIThread.Post(() => Own.PageTransition = Custom.Value, DispatcherPriority.Background);
        }, TimeSpan.FromMilliseconds(200));
    }
}
