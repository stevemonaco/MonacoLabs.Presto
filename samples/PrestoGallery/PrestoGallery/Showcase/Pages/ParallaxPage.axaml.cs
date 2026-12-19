using System.Globalization;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using MonacoLabs.Presto;

namespace PrestoGallery.Showcase.Pages;

public partial class ParallaxPage : ShowcasePage
{
    public ParallaxPage()
    {
        InitializeComponent();
        HowCode.Xaml = $"<!-- Night crossing -->\n{Snippets.NightCrossing}\n\n<!-- Shadow box -->\n{Snippets.ShadowBox}\n\n<!-- The dive -->\n{Snippets.TheDive}\n\n<!-- Through the letters -->\n{Snippets.ThroughTheLetters}";
        HowCode.CSharp = $"// Shadow box\n{Snippets.ShadowBoxLight}\n\n// The dive\n{Snippets.TheDiveDescent}";
        foreach (var slider in Knobs.GetLogicalDescendants().OfType<Slider>()) slider.ValueChanged += (_, _) => Retune();
        CoverFar.IsCheckedChanged += (_, _) => Retune();
        Retune();
    }

    protected override void OnAttached() => Dive.Descend(DiveBlock);

    private void Remeasure(object? sender, SizeChangedEventArgs e) => PrestoAvalonia.RefreshScroll(Scroller);

    private void Retune()
    {
        var scene = new ParallaxScene { Pointer = PointerAmount.Value, Scroll = ScrollAmount.Value, Drift = DriftAmount.Value, Shift = ShiftAmount.Value };
        Parallax.SetScene(Demo, scene);
        Parallax.SetShiftX(Demo, ShiftX.Value);
        Parallax.SetDepth(Far, FarDepth.Value);
        Parallax.SetCover(Far, CoverFar.IsChecked == true);
        Parallax.SetDepth(Middle, MiddleDepth.Value);
        Parallax.SetDepth(Near, NearDepth.Value);

        LiveCode.Code = string.Create(CultureInfo.InvariantCulture, $$"""
            <Panel ClipToBounds="True" presto:Parallax.ShiftX="{{ShiftX.Value:0.#}}"
                   presto:Parallax.Scene="{presto:ParallaxScene Pointer={{scene.Pointer:0}}, Scroll={{scene.Scroll:0}}, Drift={{scene.Drift:0}}, Shift={{scene.Shift:0}}}">
                <Border x:Name="Far" presto:Parallax.Depth="{{FarDepth.Value:0.#}}" presto:Parallax.Cover="{{CoverFar.IsChecked == true}}" />
                <Border x:Name="Middle" presto:Parallax.Depth="{{MiddleDepth.Value:0.#}}" />
                <Border x:Name="Near" presto:Parallax.Depth="{{NearDepth.Value:0.#}}" />
            </Panel>
            """);
    }
}
