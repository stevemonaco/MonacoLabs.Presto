using Avalonia.Controls;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.Prebuilt;

/// <summary>
/// Text reveal recipes, meant for the split pieces a trigger plays on when <see cref="TextReveal.PiecesProperty"/> is set
/// on a <see cref="TextBlock"/>. Each states only where a piece starts, and each becomes a <see cref="MotionTokens.Short"/>
/// fade of the whole, unsplit block while <see cref="PrestoDefaults.ReducedMotion"/> is set. The <c>Out</c> forms are their
/// exits, which state only where a piece ends and play on the block's per-piece ghosts, or fade one whole ghost when reduced.
/// </summary>
/// <remarks>
/// On a <see cref="Controls.AnimatedText"/> they play on its lines, words and glyphs, which have no clip or blur: <see cref="LineWipe"/>
/// and <see cref="WordBlur"/> throw there, and so do their <c>Out</c> forms in a held hide. Ghosts have both.
/// Arguments left null come from <see cref="Recipes.Tokens"/>, read when the recipe is called. Pieces start after
/// <c>delay</c> as <see cref="TextSplitter.StaggerByLine"/> orders them: <c>lineStep</c> ms per line (default three times
/// <see cref="MotionTokens.StaggerStep"/>) plus <c>pieceStep</c> ms per piece before it on its line, which line pieces never have.
/// </remarks>
public static class TextReveals
{
    private static readonly FunctionValue OneLineDown = (target, _, _) => LineHeightOf(target);
    private static readonly FunctionValue OneLineUp = (target, _, _) => -LineHeightOf(target);

    /// <summary>Lines fade in while rising one line height, over <see cref="MotionTokens.Long"/>. Needs <see cref="TextPieces.Lines"/>.</summary>
    public static AnimationBuilder LineRise(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null)
    {
        var tokens = Recipes.Tokens;
        return Reveal(tokens, duration ?? tokens.Long, delay, ease ?? tokens.Ease, lineStep, pieceStep ?? 0).Opacity(from: 0).Y(from: OneLineDown);
    }

    /// <summary>
    /// Lines rise one line height from behind their own clips, without fading, over <see cref="MotionTokens.Long"/>. Needs
    /// <see cref="TextPieces.Lines"/> and <see cref="TextReveal.MaskProperty"/> set.
    /// </summary>
    public static AnimationBuilder LineMask(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null)
    {
        var tokens = Recipes.Tokens;
        return Reveal(tokens, duration ?? tokens.Long, delay, ease ?? tokens.Ease, lineStep, pieceStep ?? 0).Y(from: OneLineDown);
    }

    /// <summary>
    /// Each line is wiped into view left to right as its <c>ClipInset</c> right inset closes from 100%, over
    /// <see cref="MotionTokens.Long"/>, ending unclipped. Needs <see cref="TextPieces.Lines"/> without a mask.
    /// </summary>
    public static AnimationBuilder LineWipe(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null)
    {
        var tokens = Recipes.Tokens;
        return Reveal(tokens, duration ?? tokens.Long, delay, ease ?? tokens.Ease, lineStep, pieceStep ?? 0).ClipInset(from: "0 0 100% 0", to: "0 0 0% 0");
    }

    /// <summary>
    /// Words fade in while rising <see cref="MotionTokens.Distance"/>, <paramref name="pieceStep"/> ms (default half
    /// <see cref="MotionTokens.StaggerStep"/>) apart on a line. Needs <see cref="TextPieces.Words"/>.
    /// </summary>
    public static AnimationBuilder WordFade(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null)
    {
        var tokens = Recipes.Tokens;
        return Reveal(tokens, duration ?? tokens.Medium, delay, ease ?? tokens.Ease, lineStep, pieceStep ?? tokens.StaggerStep / 2)
            .Opacity(from: 0).Y(from: tokens.Distance);
    }

    /// <summary>
    /// Words fade in while sharpening from <see cref="MotionTokens.BlurRadius"/>, as <see cref="Entrances.BlurIn"/> does, spaced
    /// as <see cref="WordFade"/> is. Needs <see cref="TextPieces.Words"/>. UI thread only: the compositor cannot blur.
    /// </summary>
    public static AnimationBuilder WordBlur(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null)
    {
        var tokens = Recipes.Tokens;
        return Reveal(tokens, duration ?? tokens.Medium, delay, ease ?? tokens.Ease, lineStep, pieceStep ?? tokens.StaggerStep / 2)
            .Opacity(from: 0).Blur(from: tokens.BlurRadius);
    }

    /// <summary>
    /// Characters fade in while dropping <see cref="MotionTokens.Distance"/> with <see cref="MotionTokens.EmphasizedEase"/>,
    /// <paramref name="pieceStep"/> ms (default a fifth of <see cref="MotionTokens.StaggerStep"/>) apart on a line. Needs
    /// <see cref="TextPieces.Chars"/>.
    /// </summary>
    public static AnimationBuilder CharCascade(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null)
    {
        var tokens = Recipes.Tokens;
        return Reveal(tokens, duration ?? tokens.Medium, delay, ease ?? tokens.EmphasizedEase, lineStep, pieceStep ?? tokens.StaggerStep / 5)
            .Opacity(from: 0).Y(from: -tokens.Distance);
    }

    /// <summary>Lines fade out while rising one line height, timed as <see cref="LineRise"/> is. Needs <see cref="TextPieces.Lines"/>.</summary>
    public static AnimationBuilder LineRiseOut(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null)
    {
        var tokens = Recipes.Tokens;
        return Conceal(tokens, duration ?? tokens.Long, delay, ease ?? tokens.Ease, lineStep, pieceStep ?? 0).Opacity(0).Y(OneLineUp);
    }

    /// <summary>
    /// Lines rise one line height behind their own clips, without fading, timed as <see cref="LineMask"/> is. Needs
    /// <see cref="TextPieces.Lines"/> and <see cref="TextReveal.MaskProperty"/> set.
    /// </summary>
    public static AnimationBuilder LineMaskOut(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null)
    {
        var tokens = Recipes.Tokens;
        return Conceal(tokens, duration ?? tokens.Long, delay, ease ?? tokens.Ease, lineStep, pieceStep ?? 0).Y(OneLineUp);
    }

    /// <summary>
    /// Each line is wiped away left to right as its <c>ClipInset</c> left inset opens to 100%, timed as <see cref="LineWipe"/>
    /// is. Needs <see cref="TextPieces.Lines"/> without a mask.
    /// </summary>
    public static AnimationBuilder LineWipeOut(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null)
    {
        var tokens = Recipes.Tokens;
        return Conceal(tokens, duration ?? tokens.Long, delay, ease ?? tokens.Ease, lineStep, pieceStep ?? 0).ClipInset(from: "0% 0 0 0", to: "100% 0 0 0");
    }

    /// <summary>Words fade out while rising <see cref="MotionTokens.Distance"/>, spaced as <see cref="WordFade"/> is. Needs <see cref="TextPieces.Words"/>.</summary>
    public static AnimationBuilder WordFadeOut(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null)
    {
        var tokens = Recipes.Tokens;
        return Conceal(tokens, duration ?? tokens.Medium, delay, ease ?? tokens.Ease, lineStep, pieceStep ?? tokens.StaggerStep / 2)
            .Opacity(0).Y(-tokens.Distance);
    }

    /// <summary>
    /// Words fade out while blurring to <see cref="MotionTokens.BlurRadius"/>, spaced as <see cref="WordFade"/> is. Needs
    /// <see cref="TextPieces.Words"/>. UI thread only: the compositor cannot blur.
    /// </summary>
    public static AnimationBuilder WordBlurOut(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null)
    {
        var tokens = Recipes.Tokens;
        return Conceal(tokens, duration ?? tokens.Medium, delay, ease ?? tokens.Ease, lineStep, pieceStep ?? tokens.StaggerStep / 2)
            .Opacity(0).Blur(tokens.BlurRadius);
    }

    /// <summary>
    /// Characters fade out while dropping <see cref="MotionTokens.Distance"/> with <see cref="MotionTokens.EmphasizedEase"/>,
    /// spaced as <see cref="CharCascade"/> is. Needs <see cref="TextPieces.Chars"/>.
    /// </summary>
    public static AnimationBuilder CharCascadeOut(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null)
    {
        var tokens = Recipes.Tokens;
        return Conceal(tokens, duration ?? tokens.Medium, delay, ease ?? tokens.EmphasizedEase, lineStep, pieceStep ?? tokens.StaggerStep / 5)
            .Opacity(0).Y(tokens.Distance);
    }

    private static AnimationBuilder Reveal(MotionTokens tokens, double duration, double? delay, EaseValue ease, double? lineStep, double pieceStep) =>
        ByLine(tokens, duration, delay, ease, lineStep, pieceStep).WhenReduced(reduced => reduced.Opacity(from: 0).Duration(tokens.Short));

    private static AnimationBuilder Conceal(MotionTokens tokens, double duration, double? delay, EaseValue ease, double? lineStep, double pieceStep) =>
        ByLine(tokens, duration, delay, ease, lineStep, pieceStep).WhenReduced(reduced => reduced.Opacity(0).Duration(tokens.Short));

    private static AnimationBuilder ByLine(MotionTokens tokens, double duration, double? delay, EaseValue ease, double? lineStep, double pieceStep) =>
        Recipes.Start(tokens, duration, delay: null, ease, stagger: false)
            .Delay(TextSplitter.StaggerByLine(lineStep ?? tokens.StaggerStep * 3, pieceStep, delay));

    private static double LineHeightOf(object target) => target switch
    {
        Control piece => TextSplitter.LineHeightOf(piece),
        GlyphPiece piece => TextSplitter.LineHeightOf(piece),
        _ => 0,
    };
}
