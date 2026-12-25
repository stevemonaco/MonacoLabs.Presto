using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Values;
using PrestoGallery.Showcase;

namespace PrestoGallery.Builder;

/// <summary>
/// Library recipes read <see cref="Recipes.Tokens"/>: the same three calls play under each <see cref="MotionTokens"/> preset side by side, and
/// one recolor blends through each <see cref="ColorSpace"/> the tokens can name, a row each.
/// </summary>
public partial class MotionTokensPage : ShowcasePage
{
    private const double Hold = 700;

    private static readonly Color[] Swatches = [Color.Parse("#2563eb"), Color.Parse("#f59e0b"), Color.Parse("#7c3aed"), Color.Parse("#16a34a")];

    private int _swatch;
    private Animation[] _sweeps = [];

    public MotionTokensPage()
    {
        InitializeComponent();
        FollowsReducedMotion = true;
        Scenes.Children.AddRange(
        [
            new MotionTokensScene(nameof(MotionTokens.Standard), MotionTokens.Standard),
            new MotionTokensScene(nameof(MotionTokens.Expressive), MotionTokens.Expressive),
            new MotionTokensScene(nameof(MotionTokens.Reduced), MotionTokens.Reduced),
        ]);
        Blends.Children.AddRange(
        [
            new MotionTokensBlend("Srgb", ColorSpace.Srgb),
            new MotionTokensBlend("LinearSrgb", ColorSpace.LinearSrgb),
            new MotionTokensBlend("Oklab (default)", ColorSpace.Oklab),
            new MotionTokensBlend("Oklch", ColorSpace.Oklch),
            new MotionTokensBlend("Oklch, Longer", ColorSpace.Oklch, HueInterpolation.Longer),
        ]);
        PlayCode.Code = Snippets.MotionTokensPlay;
        RecolorCode.Code = Snippets.MotionTokensRecolor;
    }

    /// <summary>Each column's animations, in the order its recipes are called: rows, panel, button.</summary>
    public IReadOnlyList<IReadOnlyList<Animation>> Played { get; private set; } = [];

    /// <summary>Each row's recolor, in row order.</summary>
    public IReadOnlyList<Animation> Blended { get; private set; } = [];

    protected override void OnAttached()
    {
        RecipeSettings.Preserve(Scope);
        _swatch = 0;
        PlayAll();
        Blend();
        if (Presto.Defaults.ReducedMotion)
            return;
        Presto.CreateTimer(new() { Duration = Sweep + Hold, Loop = true, OnLoop = _ => Scope.Execute(_ => Blend()) });
    }

    #region snippet MotionTokensPlay
    private static Animation[] Play(MotionTokensScene scene)
    {
        Recipes.Tokens = scene.Tokens;
        return
        [
            Recipes.FadeUp(stagger: true).Animate(scene.Rows.Children),
            scene.Panel.Animate(Recipes.SlideIn(Edge.Right)),
            scene.Fab.Animate(Recipes.PopIn(delay: Recipes.Tokens.Long)),
        ];
    }
    #endregion

    #region snippet MotionTokensRecolor
    private const double Sweep = 2000;

    private static Animation Recolor(MotionTokensBlend row, Color to)
    {
        Recipes.Tokens = MotionTokens.Standard with { ColorSpace = row.Space, Hue = row.Hue };
        return row.Swatch.Animate(Recipes.Recolor(to, duration: Sweep, ease: Eases.None));
    }
    #endregion

    private void PlayAll()
    {
        foreach (var animation in Played.SelectMany(scene => scene))
            animation.Revert();
        Played = [.. Scenes.Children.OfType<MotionTokensScene>().Select(Play)];
        Recipes.Tokens = MotionTokens.Standard;
    }

    private void Blend()
    {
        foreach (var animation in Blended.Concat(_sweeps))
            animation.Revert();
        var from = Swatches[_swatch];
        var to = Swatches[_swatch = (_swatch + 1) % Swatches.Length];
        var rows = Blends.Children.OfType<MotionTokensBlend>().ToArray();
        foreach (var row in rows)
            row.Show(from, to);
        Blended = [.. rows.Select(row => Recolor(row, to))];
        var reduced = Presto.Defaults.ReducedMotion;
        foreach (var row in rows)
            row.Ahead.IsVisible = !reduced;
        _sweeps = reduced ? [] : [.. rows.Select(row => row.Ahead.Animate(Presto.Build().ScaleX(from: 1, to: 0).Duration(Sweep).Ease(Eases.None)))];
        Recipes.Tokens = MotionTokens.Standard;
    }

    // The colors cycle on their own; reduced, nothing cycles, so Replay steps them.
    private void Replay(object? sender, RoutedEventArgs e)
    {
        PlayAll();
        if (Presto.Defaults.ReducedMotion)
            Blend();
    }
}
