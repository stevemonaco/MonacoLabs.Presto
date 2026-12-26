using Avalonia.Markup.Xaml;

namespace MonacoLabs.Presto;

/// <summary><c>{presto:PageSharedAxis Axis=X}</c>: <see cref="Recipes.PageSharedAxis"/>.</summary>
public sealed class PageSharedAxisExtension : MarkupExtension
{
    /// <summary>The axis the pages move along.</summary>
    public PageAxis Axis { get; set; }

    /// <summary>How far the pages travel in DIPs, or <see cref="MotionTokens.Distance"/> when unset.</summary>
    public double? Distance { get; set; }

    /// <summary>The duration in ms, or <see cref="MotionTokens.PageDuration"/> when unset.</summary>
    public double? Duration { get; set; }

    /// <summary>The ease the pages move on, in the <see cref="EaseParser"/> grammar, or <see cref="MotionTokens.PageEase"/> when unset.</summary>
    public string? Ease { get; set; }

    /// <inheritdoc/>
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        Recipes.PageSharedAxis(Axis, Distance, Duration, Ease is { } ease ? (EaseValue?)EaseParser.Parse(ease) : null);
}
