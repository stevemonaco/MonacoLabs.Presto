using Avalonia.Controls;
using MonacoLabs.Presto;

namespace PrestoGallery.Showcase.Pages;

public partial class ParallaxPage : ShowcasePage
{
    public ParallaxPage()
    {
        InitializeComponent();
        HowCode.Xaml = $"<!-- Night crossing -->\n{Snippets.NightCrossing}\n\n<!-- Shadow box -->\n{Snippets.ShadowBox}\n\n<!-- The dive -->\n{Snippets.TheDive}\n\n<!-- Through the letters -->\n{Snippets.ThroughTheLetters}";
        HowCode.CSharp = $"// Shadow box\n{Snippets.ShadowBoxLight}\n\n// The dive\n{Snippets.TheDiveDescent}\n\n// Through the letters\n{Snippets.ThroughTheLettersTrain}";
    }

    protected override void OnAttached() => Dive.Descend(DiveBlock);

    private void Remeasure(object? sender, SizeChangedEventArgs e) => PrestoAvalonia.RefreshScroll(Scroller);
}
