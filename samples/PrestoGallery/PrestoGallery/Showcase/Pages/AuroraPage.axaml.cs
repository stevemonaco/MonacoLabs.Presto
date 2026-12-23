using Avalonia.Interactivity;
using Avalonia.Layout;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Shaders;

namespace PrestoGallery.Showcase.Pages;

/// <summary>
/// A landing-page hero: a mesh gradient that a <see cref="ShaderCanvas"/> draws on the render thread, a glow that follows
/// the pointer through <see cref="ShaderCanvas.Follow(string, MotionValue, MotionValue)"/>, and a title on a text reveal.
/// </summary>
public partial class AuroraPage : ShowcasePage
{
    #region snippet AuroraProgram
    private static readonly ShaderProgram Aurora = ShaderProgram.Load(new("avares://PrestoGallery/Assets/Shaders/aurora.sksl"));
    #endregion

    public AuroraPage()
    {
        InitializeComponent();
        #region snippet AuroraEffect
        // A compositor scene cannot read StaticResource, so the palette reaches the program as uniforms.
        var aurora = new ShaderEffect(Aurora);
        aurora.Set("night", Palette.Background.Color);
        aurora.Set("deep", Palette.AccentDeep.Color);
        aurora.Set("teal", Palette.Aqua.Color);
        aurora.Set("violet", Palette.Violet.Color);
        aurora.Set("rose", Palette.Rose.Color);
        Sky.ShaderEffect = aurora;
        #endregion
        AuroraCode.CSharp = $"{Snippets.AuroraProgram}\n\n{Snippets.AuroraEffect}\n\n{Snippets.AuroraGlow}";
        AuroraCode.Xaml = Snippets.AuroraHero;
        AuroraSource.Code = Aurora.Source;
    }

    protected override void OnAttached()
    {
        #region snippet AuroraGlow
        // Sprung, so the glow trails the pointer rather than sitting under it.
        var x = PrestoAvalonia.PointerValue(Hero, Orientation.Horizontal).Spring(Springs.Gentle);
        var y = PrestoAvalonia.PointerValue(Hero, Orientation.Vertical).Spring(Springs.Gentle);
        var glow = Sky.Follow("light", x, y);
        Scope.Add(_ => () => glow.Dispose());
        #endregion
    }

    private void Freeze(object? sender, RoutedEventArgs e) => UiThread.FreezeAfterCommit(this, TimeSpan.FromSeconds(2));
}
