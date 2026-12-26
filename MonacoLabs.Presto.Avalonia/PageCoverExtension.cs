using Avalonia.Markup.Xaml;

namespace MonacoLabs.Presto;

/// <summary><c>{presto:PageCover Edge=Bottom}</c>: <see cref="Recipes.PageCover"/>.</summary>
public sealed class PageCoverExtension : MarkupExtension
{
    /// <summary>The side the incoming page slides over from; <see cref="Edge.Bottom"/> when unset.</summary>
    public Edge Edge { get; set; } = Edge.Bottom;

    /// <summary>The duration in ms, or <see cref="MotionTokens.PageDuration"/> when unset.</summary>
    public double? Duration { get; set; }

    /// <summary>The ease the pages travel on, in the <see cref="EaseParser"/> grammar, or <see cref="MotionTokens.PageEase"/> when unset.</summary>
    public string? Ease { get; set; }

    /// <inheritdoc/>
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        Recipes.PageCover(Edge, Duration, Ease is { } ease ? (EaseValue?)EaseParser.Parse(ease) : null);
}
