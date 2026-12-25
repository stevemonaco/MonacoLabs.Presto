using Avalonia.Markup.Xaml;

namespace MonacoLabs.Presto;

/// <summary><c>{presto:PageFadeThrough}</c>: <see cref="Recipes.PageFadeThrough"/>.</summary>
public sealed class PageFadeThroughExtension : MarkupExtension
{
    /// <summary>The whole transition's duration in ms, or <see cref="MotionTokens.PageDuration"/> when unset.</summary>
    public double? Duration { get; set; }

    /// <summary>The ease the incoming page grows on, in the <see cref="EaseParser"/> grammar, or <see cref="MotionTokens.PageEase"/> when unset.</summary>
    public string? Ease { get; set; }

    /// <inheritdoc/>
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        Recipes.PageFadeThrough(Duration, Ease is { } ease ? (EaseValue?)EaseParser.Parse(ease) : null);
}
