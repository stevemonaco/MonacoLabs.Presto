using Avalonia.Markup.Xaml;

namespace MonacoLabs.Presto;

/// <summary><c>{presto:PageSlide Edge=Right}</c>: <see cref="Recipes.PageSlide"/>.</summary>
public sealed class PageSlideExtension : MarkupExtension
{
    /// <summary>The side the incoming page slides in from; <see cref="Edge.Right"/> when unset.</summary>
    public Edge Edge { get; set; } = Edge.Right;

    /// <summary>The duration in ms, or <see cref="MotionTokens.PageDuration"/> when unset.</summary>
    public double? Duration { get; set; }

    /// <summary>The ease the pages travel on, in the <see cref="EaseParser"/> grammar, or <see cref="MotionTokens.PageEase"/> when unset.</summary>
    public string? Ease { get; set; }

    /// <inheritdoc/>
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        Recipes.PageSlide(Edge, Duration, Ease is { } ease ? (EaseValue?)EaseParser.Parse(ease) : null);
}
