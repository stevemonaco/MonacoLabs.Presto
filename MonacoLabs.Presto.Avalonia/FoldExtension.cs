namespace MonacoLabs.Presto;

/// <summary><c>{presto:Fold}</c>: <see cref="Recipes.Fold"/>, or <see cref="Recipes.FoldOut"/> as an exit.</summary>
public sealed class FoldExtension : RecipeExtension
{
    /// <summary>The side it unfolds from, or folds into as an exit; the top when unset.</summary>
    public Edge Edge { get; set; } = Edge.Top;

    /// <inheritdoc/>
    protected override AnimationBuilder Build(bool exit, EaseValue? ease) =>
        exit ? Recipes.FoldOut(Edge, Duration, Delay, ease) : Recipes.Fold(Edge, Duration, Delay, ease);
}
