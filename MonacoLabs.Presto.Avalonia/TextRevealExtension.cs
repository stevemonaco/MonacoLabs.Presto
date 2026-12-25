using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using MonacoLabs.Presto.Controls;

namespace MonacoLabs.Presto;

/// <summary>
/// The base of the text reveal markup extensions, such as <c>{presto:LineMask}</c>, whose exit forms play on the block's
/// per-piece ghosts. Set on a <see cref="TextBlock"/> or <see cref="AnimatedText"/>, <see cref="Presence.ExitProperty"/> included, each also sets the
/// <see cref="TextReveal.PiecesProperty"/> and <see cref="TextReveal.MaskProperty"/> its recipe needs unless they are already
/// set, so the block's arrivals play on pieces too; in a style <c>Setter</c> the block has to set <see cref="TextReveal.PiecesProperty"/> itself.
/// </summary>
public abstract class TextRevealExtension(TextPieces pieces, bool mask = false) : RecipeExtension
{
    /// <summary>The ms each line starts after the one before, or the recipe's default when unset.</summary>
    public double? LineStep { get; set; }

    /// <summary>The ms each piece starts after the one before it on its line, or the recipe's default when unset.</summary>
    public double? PieceStep { get; set; }

    /// <inheritdoc/>
    protected override void Configure(IProvideValueTarget? target)
    {
        if (target?.TargetObject is not Control text || text is not (TextBlock or AnimatedText))
            return;
        if (!text.IsSet(TextReveal.PiecesProperty))
            TextReveal.SetPieces(text, pieces);
        if (mask && !text.IsSet(TextReveal.MaskProperty))
            TextReveal.SetMask(text, true);
    }
}
