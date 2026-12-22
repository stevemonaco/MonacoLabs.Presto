using Avalonia.Controls;
using MonacoLabs.Presto;

namespace PrestoGallery.Showcase.Pages;

/// <summary>The motions of the Load-in page that no markup extension spells; none overshoots.</summary>
public static class LoadInMotion
{
    #region snippet LoadInMotion
    /// <summary>Content settles in from a little below; reduced, it only fades.</summary>
    public static readonly AnimationBuilder Rise = Recipes.FadeUp(6, 320, stagger: true).With(rise => rise.Scale(from: .98));

    /// <summary><see cref="Rise"/> for a tile whose figure enters too, taking every other place in the batch.</summary>
    public static readonly AnimationBuilder RiseTile = Rise.With(rise => rise.Delay(Presto.Stagger(Recipes.Tokens.StaggerStep / 2)));

    /// <summary>A chart bar grows from its baseline, on the render thread.</summary>
    public static readonly AnimationBuilder Grow = Presto.Build().ScaleY(from: 0)
        .Duration(Recipes.Tokens.Long).Ease(Eases.OutCubic).Delay(Presto.Stagger(25))
        .WhenReduced(reduced => reduced.Opacity(from: 0).Duration(Recipes.Tokens.Short));

    /// <summary>A figure counts up from zero; reduced, it is there at once.</summary>
    public static readonly AnimationBuilder Count = Presto.Build()
        .Text(from: 0, to: (FunctionValue)((target, _, _) => ((FakeApi.Kpi)((TextBlock)target).DataContext!).Value), textModifier: v => $"{v:N0}")
        .Duration(Recipes.Tokens.Long).Ease(Eases.OutQuint)
        .WhenReduced(_ => { });
    #endregion
}
