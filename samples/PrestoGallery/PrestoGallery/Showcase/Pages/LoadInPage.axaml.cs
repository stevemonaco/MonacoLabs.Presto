using Avalonia.Interactivity;

namespace PrestoGallery.Showcase.Pages;

/// <summary>
/// An account overview that loads in: one <see cref="MonacoLabs.Presto.Skeleton"/> span sweeps the bones of five sections, and
/// each section swaps to its content as its own response arrives. The swap is XAML; the view model holds no animation.
/// </summary>
public partial class LoadInPage : ShowcasePage
{
    public LoadInPage()
    {
        InitializeComponent();
        HowCode.Xaml = $"{Snippets.LoadInSwap}\n\n{Snippets.LoadInSpan}";
        HowCode.CSharp = Snippets.LoadInMotion;
    }

    protected override void OnAttached()
    {
        var overview = (LoadInViewModel)DataContext!;
        Scope.Add(_ =>
        {
            overview.Reload();
            return overview.Cancel;
        });
    }

    private void Freeze(object? sender, RoutedEventArgs e) => UiThread.Freeze(TimeSpan.FromSeconds(2));
}
