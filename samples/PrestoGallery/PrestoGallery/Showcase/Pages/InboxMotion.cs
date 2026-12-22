using MonacoLabs.Presto;

namespace PrestoGallery.Showcase.Pages;

/// <summary>The motions of the Inbox page that no markup extension spells.</summary>
public static class InboxMotion
{
    /// <summary>Tints the row the pointer is over, on the part of it that a swipe leaves in place.</summary>
    public static readonly AnimationBuilder Hover = Presto.Build().Background(Palette.SurfaceHigh)
        .Duration(Recipes.Tokens.Short).Ease(Recipes.Tokens.Ease);

    /// <inheritdoc cref="Hover"/>
    public static readonly AnimationBuilder Press = Hover.With(press => press.Background(Palette.Border));

    /// <summary>Flies an avatar or a subject between its row and the reader; reduced, it stays long enough for the reader to fade in around it.</summary>
    public static readonly AnimationBuilder Flight = Presto.Build()
        .Duration(Recipes.Tokens.Medium).Ease(Recipes.Tokens.Ease)
        .WhenReduced(reduced => reduced.Duration(Recipes.Tokens.Short));
}
