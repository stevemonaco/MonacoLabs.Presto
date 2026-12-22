using Avalonia.Media;

namespace MonacoLabs.Presto;

/// <summary><c>{presto:Sheen}</c>: <see cref="Recipes.Sheen"/>, which has no exit form.</summary>
public sealed class SheenExtension : RecipeExtension
{
    /// <summary>The band's color, or the element's own raised in lightness when unset.</summary>
    public Color? Highlight { get; set; }

    /// <summary>The band's width in DIPs, or twice <see cref="MotionTokens.Distance"/> when unset.</summary>
    public double? Band { get; set; }

    /// <summary>How far the band leans, in degrees.</summary>
    public double Angle { get; set; } = 20;

    /// <inheritdoc/>
    protected override bool HasExitForm => false;

    /// <inheritdoc/>
    protected override AnimationBuilder Build(bool exit, EaseValue? ease) => Recipes.Sheen(Highlight, Band, Angle, Duration, Delay, ease);
}
