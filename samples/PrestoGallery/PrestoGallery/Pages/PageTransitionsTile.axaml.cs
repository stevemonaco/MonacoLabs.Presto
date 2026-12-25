using Avalonia.Controls;
using MonacoLabs.Presto;
using PrestoGallery.Showcase;

namespace PrestoGallery.Pages;

/// <summary>One tile of the Page transitions grid: a recipe played between a list page and a detail page, under its name and above what it is for.</summary>
public partial class PageTransitionsTile : UserControl
{
    private readonly PrestoPageTransition _transition = new();

    public PageTransitionsTile()
    {
        InitializeComponent();
        Rows.ItemsSource = Datasets.Places.Take(4);
        Second.DataContext = Datasets.Places[0];
    }

    public PageTransitionsTile(string recipe, string use, PrestoPageTransition transition) : this()
    {
        _transition = transition;
        Heading.Text = recipe;
        Use.Text = use;
    }

    /// <summary>Plays the recipe from the list page to the detail page, or back; the task ends when both pages have stopped.</summary>
    public Task Play(bool forward) =>
        _transition.Start(forward ? First : Second, forward ? Second : First, forward, CancellationToken.None);
}
