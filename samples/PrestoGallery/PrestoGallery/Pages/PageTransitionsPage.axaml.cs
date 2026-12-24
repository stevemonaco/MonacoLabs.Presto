using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MonacoLabs.Presto;
using PrestoGallery.Showcase;

namespace PrestoGallery.Pages;

/// <summary>
/// <see cref="PrestoPageTransition"/> on the three Avalonia page hosts: a <c>TransitioningContentControl</c> under each page
/// recipe or a custom builder pair with its code printed, a swipeable <c>Carousel</c> that scrubs a slide, and a
/// <c>NavigationPage</c> that pushes and pops.
/// </summary>
public partial class PageTransitionsPage : UserControl
{
    private const int PageCount = 4;

    private static readonly (PrestoPageTransition Value, string Code) Custom = Snippet.Of(new PrestoPageTransition
    {
        Enter = Presto.Build().Opacity(from: 0).Scale(from: 1.08).Rotate(from: -3)
            .Duration(450).Ease(Eases.OutQuint),
        Exit = Presto.Build().Opacity(0).Scale(0.94)
            .Duration(200).Ease(Eases.InQuad),
    });

    // Blur has no composition counterpart, so this pair runs on the UI thread.
    private static readonly (PrestoPageTransition Value, string Code) BlurSlide = Snippet.Of(new PrestoPageTransition
    {
        Enter = Presto.Build().X(from: 120).Opacity(from: 0).Blur(from: 12)
            .Duration(900).Ease(Eases.OutQuint),
        Exit = Presto.Build().X(-120).Opacity(0).Blur(12)
            .Duration(900).Ease(Eases.OutQuint),
    });

    private int _page;

    public PageTransitionsPage()
    {
        InitializeComponent();
        Host.Content = Card(_page);
        RecipePicker.SelectedIndex = 3;
        Swiper.ItemsSource = Enumerable.Range(0, PageCount).Select(Card).ToList();
        _ = Stack.PushAsync(StackPage(0));
    }

    private void RecipeChanged(object? sender, SelectionChangedEventArgs e)
    {
        OptionPicker.ItemsSource = RecipePicker.SelectedIndex switch
        {
            2 => Enum.GetValues<PageAxis>(),
            3 or 4 => new[] { Edge.Right, Edge.Left, Edge.Bottom, Edge.Top },
            _ => null,
        };
        OptionPicker.IsVisible = OptionPicker.ItemsSource != null;
        OptionPicker.SelectedIndex = OptionPicker.IsVisible ? 0 : -1;
        Apply();
    }

    private void OptionChanged(object? sender, SelectionChangedEventArgs e) => Apply();

    private void Apply()
    {
        ((PrestoPageTransition? Value, string Code) Call, string? Markup) choice = (RecipePicker.SelectedIndex, OptionPicker.SelectedItem) switch
        {
            (0, _) => (Snippet.Of(Recipes.PageFade()), "{presto:PageFade}"),
            (1, _) => (Snippet.Of(Recipes.PageFadeThrough()), "{presto:PageFadeThrough}"),
            (2, PageAxis axis) => (Snippet.Of(Recipes.PageSharedAxis(axis)), $"{{presto:PageSharedAxis Axis={axis}}}"),
            (3, Edge edge) => (Snippet.Of(Recipes.PageSlide(edge)), $"{{presto:PageSlide Edge={edge}}}"),
            (4, Edge edge) => (Snippet.Of(Recipes.PagePush(edge)), $"{{presto:PagePush Edge={edge}}}"),
            (5, _) => (Custom, null),
            (6, _) => (BlurSlide, null),
            // The option picker is between item sources.
            _ => default,
        };
        if (choice.Call.Value == null) return;
        Host.PageTransition = choice.Call.Value;
        var option = OptionPicker.SelectedItem switch
        {
            PageAxis axis => $"var axis = PageAxis.{axis};\n",
            Edge edge => $"var edge = Edge.{edge};\n",
            _ => "",
        };
        HostCode.CSharp = $"{option}host.PageTransition = {choice.Call.Code};";
        HostCode.Xaml = choice.Markup == null ? null : $"<TransitioningContentControl\n    ClipToBounds=\"True\"\n    PageTransition=\"{choice.Markup}\" />";
    }

    private void NextClicked(object? sender, RoutedEventArgs e) => Go(1);

    private void BackClicked(object? sender, RoutedEventArgs e) => Go(-1);

    private void Go(int step)
    {
        _page = (_page + step + PageCount) % PageCount;
        Host.IsTransitionReversed = step < 0;
        Host.Content = Card(_page);
    }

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
            Host.PageTransition = RecipePicker.SelectedIndex == 6 ? Recipes.PageSlide(Edge.Right) : BlurSlide.Value;
            Go(1);
            Dispatcher.UIThread.Post(Apply, DispatcherPriority.Background);
        }, TimeSpan.FromMilliseconds(200));
    }

    private void PreviousSlideClicked(object? sender, RoutedEventArgs e) => Swiper.Previous();

    private void NextSlideClicked(object? sender, RoutedEventArgs e) => Swiper.Next();

    private void PushClicked(object? sender, RoutedEventArgs e) => _ = Stack.PushAsync(StackPage(Stack.StackDepth));

    private void PopClicked(object? sender, RoutedEventArgs e)
    {
        if (Stack.CanGoBack) _ = Stack.PopAsync();
    }

    private static ContentPage StackPage(int depth) => new() { Header = $"Level {depth + 1}", Content = Card(depth % PageCount) };

    private static Border Card(int index)
    {
        var place = Datasets.Places[index];
        return new()
        {
            Background = Palette.SurfaceHigh,
            BorderBrush = Palette.Border,
            BorderThickness = new(1),
            CornerRadius = new(10),
            ClipToBounds = true,
            Child = new Grid
            {
                ColumnDefinitions = new("2*,3*"),
                Children =
                {
                    new Image { Source = Scenery.Picture(place.Hue, index), Stretch = Stretch.UniformToFill },
                    new StackPanel
                    {
                        [Grid.ColumnProperty] = 1,
                        Margin = new(20, 12),
                        Spacing = 4,
                        VerticalAlignment = VerticalAlignment.Center,
                        Children =
                        {
                            new TextBlock { Text = $"PAGE {index + 1} OF {PageCount}", FontSize = 11, FontWeight = FontWeight.SemiBold, Foreground = Palette.Accent },
                            new TextBlock { Text = place.City, FontSize = 26, FontWeight = FontWeight.Bold, Foreground = Palette.Ink, TextTrimming = TextTrimming.CharacterEllipsis },
                            new TextBlock { Text = place.Country, Foreground = Palette.InkDim },
                            new TextBlock { Text = place.Blurb, FontSize = 12, Foreground = Palette.InkDim, TextWrapping = TextWrapping.Wrap, MaxLines = 2, Margin = new(0, 6, 0, 0) },
                        },
                    },
                },
            },
        };
    }
}
