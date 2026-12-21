namespace MonacoLabs.Presto;

/// <summary><c>{presto:Depth}</c>: <see cref="Recipes.DepthIn"/>, or <see cref="Recipes.DepthOut"/> as an exit.</summary>
public sealed class DepthExtension : RecipeExtension
{
    /// <summary>How far a layer at depth 1 travels, in DIPs; <see cref="MotionTokens.Distance"/> when unset.</summary>
    public double? Distance { get; set; }

    /// <summary>The scale a layer at depth 1 or −1 starts from, or grows to as an exit; as far above 1 as <see cref="MotionTokens.Scale"/> is below when unset.</summary>
    public double? Scale { get; set; }

    /// <inheritdoc/>
    protected override AnimationBuilder Build(bool exit, EaseValue? ease) =>
        exit ? Recipes.DepthOut(Distance, Scale, Duration, Delay, ease) : Recipes.DepthIn(Distance, Scale, Duration, Delay, ease);
}
