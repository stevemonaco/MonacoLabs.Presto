using Avalonia.Markup.Xaml;

namespace MonacoLabs.Presto;

/// <summary><c>{presto:PageFade}</c>: <see cref="Recipes.PageFade"/>.</summary>
public sealed class PageFadeExtension : MarkupExtension
{
    /// <summary>The duration in ms, or <see cref="MotionTokens.Short"/> when unset.</summary>
    public double? Duration { get; set; }

    /// <summary>An ease in the <see cref="EaseParser"/> grammar, or linear when unset.</summary>
    public string? Ease { get; set; }

    /// <inheritdoc/>
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        Recipes.PageFade(Duration, Ease is { } ease ? (EaseValue?)EaseParser.Parse(ease) : null);
}
