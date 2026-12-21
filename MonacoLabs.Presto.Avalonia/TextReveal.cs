using Avalonia;
using Avalonia.Controls;
using MonacoLabs.Presto.Controls;

namespace MonacoLabs.Presto;

/// <summary>
/// Turns the builder a trigger plays on a <see cref="TextBlock"/> into a text reveal: <see cref="Presence"/>'s arrivals,
/// <see cref="Animate.OnAttachedProperty"/> and <see cref="Animate.OnTappedProperty"/> play it on the block's split pieces
/// instead of the block. <see cref="Motion"/> states always animate the block. On an <see cref="AnimatedText"/> they play on its
/// lines, words or glyphs, which need no split; other controls ignore these properties.
/// </summary>
/// <remarks>
/// The block is hidden from the trigger until it has been laid out and split, and a reveal that completes puts its text
/// back together; a looping one stays split. A builder's <see cref="AnimationBuilder.WhenReduced"/> form plays on the
/// block unsplit.
/// </remarks>
public static class TextReveal
{
    /// <summary>Which pieces the triggers animate; <see cref="TextPieces.None"/>, the default, animates the block.</summary>
    public static readonly AttachedProperty<TextPieces> PiecesProperty =
        AvaloniaProperty.RegisterAttached<Control, TextPieces>("Pieces", typeof(TextReveal));

    /// <summary>
    /// Whether each animated piece is wrapped in a clipping border, so it is masked outside its own box. The triggers throw for
    /// an <see cref="AnimatedText"/> masked with any <see cref="PiecesProperty"/> but <see cref="TextPieces.Lines"/>, as it can clip only whole lines.
    /// </summary>
    public static readonly AttachedProperty<bool> MaskProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("Mask", typeof(TextReveal));

    /// <summary>Gets which pieces of <paramref name="control"/> the triggers animate.</summary>
    public static TextPieces GetPieces(Control control) => control.GetValue(PiecesProperty);

    /// <summary>Sets which pieces of <paramref name="control"/> the triggers animate.</summary>
    public static void SetPieces(Control control, TextPieces value) => control.SetValue(PiecesProperty, value);

    /// <summary>Gets whether the animated pieces of <paramref name="control"/> are masked.</summary>
    public static bool GetMask(Control control) => control.GetValue(MaskProperty);

    /// <summary>Sets whether the animated pieces of <paramref name="control"/> are masked.</summary>
    public static void SetMask(Control control, bool value) => control.SetValue(MaskProperty, value);

    /// <summary>The pieces the triggers animate instead of <paramref name="target"/>, none when it is not a text control.</summary>
    internal static TextPieces PiecesOf(Visual target) => target is TextBlock or AnimatedText ? target.GetValue(PiecesProperty) : TextPieces.None;
}
