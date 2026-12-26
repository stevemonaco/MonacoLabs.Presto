namespace MonacoLabs.Presto;

/// <summary><c>{presto:ArcFlight}</c>: <see cref="Recipes.ArcFlight"/>, which has no exit form. <c>{presto:ArcFlight 620}</c> sets the duration.</summary>
public sealed class ArcFlightExtension : RecipeExtension
{
    /// <summary>An arc flight with the token duration.</summary>
    public ArcFlightExtension() { }

    /// <summary>An arc flight lasting <paramref name="duration"/> ms.</summary>
    public ArcFlightExtension(double duration) => Duration = duration;

    /// <summary>Y's ease in the <see cref="EaseParser"/> grammar, such as <c>"inOutCubic"</c>, or the recipe's default when unset.</summary>
    public string? Arc { get; set; }

    /// <inheritdoc/>
    protected override bool HasExitForm => false;

    /// <inheritdoc/>
    protected override AnimationBuilder Build(bool exit, EaseValue? ease) =>
        Recipes.ArcFlight(Duration, Delay, ease, Arc is { } arc ? (EaseValue?)EaseParser.Parse(arc) : null);
}
