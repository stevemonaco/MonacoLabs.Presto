using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Diagnostics;
using MonacoLabs.Presto.Prebuilt;
using MonacoLabs.Presto.Text;
using MonacoLabs.Presto.Values;
using Path = Avalonia.Controls.Shapes.Path;

namespace MonacoLabs.Presto;

/// <summary>
/// The recipe catalog in one place: each builder recipe forwards to its family in <see cref="Prebuilt"/> and returns a new
/// <see cref="AnimationBuilder"/>, so chaining onto one never touches another caller's copy. The text reveals are builders
/// played on the pieces <see cref="TextReveal"/> splits a block into; <see cref="Typewriter"/>, <see cref="CountUp"/>, <see cref="RollDigits(TextBlock, double, string?, double?, double?, EaseValue?)"/>,
/// <see cref="MorphText"/>, <see cref="WriteIn"/>, <see cref="MorphGlyphs"/> and <see cref="Shatter"/> need the <see cref="TextBlock"/> itself, so they play at once
/// and return the <see cref="Animation"/> or <see cref="Timeline"/>.
/// </summary>
public static partial class Recipes
{
    internal const double FlipPerspective = 800;

    private static readonly ConditionalWeakTable<TextBlock, Action> Morphs = new();

    /// <summary>The durations, eases and travel every recipe defaults to, read on each call: replacing it restyles later calls, not builders already made.</summary>
    public static MotionTokens Tokens { get; set; } = MotionTokens.Standard;

    /// <inheritdoc cref="Entrances.Fade"/>
    public static AnimationBuilder Fade(double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Entrances.Fade(duration, delay, ease, stagger);

    /// <inheritdoc cref="Entrances.FadeUp"/>
    public static AnimationBuilder FadeUp(double? distance = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Entrances.FadeUp(distance, duration, delay, ease, stagger);

    /// <inheritdoc cref="Entrances.FadeDown"/>
    public static AnimationBuilder FadeDown(double? distance = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Entrances.FadeDown(distance, duration, delay, ease, stagger);

    /// <inheritdoc cref="Entrances.FadeLeft"/>
    public static AnimationBuilder FadeLeft(double? distance = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Entrances.FadeLeft(distance, duration, delay, ease, stagger);

    /// <inheritdoc cref="Entrances.FadeRight"/>
    public static AnimationBuilder FadeRight(double? distance = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Entrances.FadeRight(distance, duration, delay, ease, stagger);

    /// <inheritdoc cref="Entrances.ScaleIn"/>
    public static AnimationBuilder ScaleIn(double? scale = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Entrances.ScaleIn(scale, duration, delay, ease, stagger);

    /// <inheritdoc cref="Entrances.PopIn"/>
    public static AnimationBuilder PopIn(double? scale = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Entrances.PopIn(scale, duration, delay, ease, stagger);

    /// <inheritdoc cref="Entrances.BlurIn"/>
    public static AnimationBuilder BlurIn(double? radius = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Entrances.BlurIn(radius, duration, delay, ease, stagger);

    /// <inheritdoc cref="Entrances.SlideIn"/>
    public static AnimationBuilder SlideIn(Edge edge, double? distance = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Entrances.SlideIn(edge, distance, duration, delay, ease, stagger);

    /// <inheritdoc cref="Entrances.Fold"/>
    public static AnimationBuilder Fold(Edge edge = Edge.Top, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Entrances.Fold(edge, duration, delay, ease, stagger);

    /// <inheritdoc cref="Entrances.FlipIn"/>
    public static AnimationBuilder FlipIn(double angle = 90, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Entrances.FlipIn(angle, duration, delay, ease, stagger);

    /// <inheritdoc cref="Entrances.Gather"/>
    public static AnimationBuilder Gather(double? distance = null, double? spin = null, int? seed = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Entrances.Gather(distance, spin, seed, duration, delay, ease, stagger);

    /// <inheritdoc cref="Entrances.DepthIn"/>
    public static AnimationBuilder DepthIn(double? distance = null, double? scale = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Entrances.DepthIn(distance, scale, duration, delay, ease, stagger);

    /// <inheritdoc cref="Entrances.Develop"/>
    public static AnimationBuilder Develop(double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Entrances.Develop(duration, delay, ease, stagger);

    /// <inheritdoc cref="Exits.FadeOut"/>
    public static AnimationBuilder FadeOut(double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Exits.FadeOut(duration, delay, ease, stagger);

    /// <inheritdoc cref="Exits.FadeOutUp"/>
    public static AnimationBuilder FadeOutUp(double? distance = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Exits.FadeOutUp(distance, duration, delay, ease, stagger);

    /// <inheritdoc cref="Exits.FadeOutDown"/>
    public static AnimationBuilder FadeOutDown(double? distance = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Exits.FadeOutDown(distance, duration, delay, ease, stagger);

    /// <inheritdoc cref="Exits.FadeOutLeft"/>
    public static AnimationBuilder FadeOutLeft(double? distance = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Exits.FadeOutLeft(distance, duration, delay, ease, stagger);

    /// <inheritdoc cref="Exits.FadeOutRight"/>
    public static AnimationBuilder FadeOutRight(double? distance = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Exits.FadeOutRight(distance, duration, delay, ease, stagger);

    /// <inheritdoc cref="Exits.ScaleOut"/>
    public static AnimationBuilder ScaleOut(double? scale = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Exits.ScaleOut(scale, duration, delay, ease, stagger);

    /// <inheritdoc cref="Exits.PopOut"/>
    public static AnimationBuilder PopOut(double? scale = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Exits.PopOut(scale, duration, delay, ease, stagger);

    /// <inheritdoc cref="Exits.BlurOut"/>
    public static AnimationBuilder BlurOut(double? radius = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Exits.BlurOut(radius, duration, delay, ease, stagger);

    /// <inheritdoc cref="Exits.SlideOut"/>
    public static AnimationBuilder SlideOut(Edge edge, double? distance = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Exits.SlideOut(edge, distance, duration, delay, ease, stagger);

    /// <inheritdoc cref="Exits.FoldOut"/>
    public static AnimationBuilder FoldOut(Edge edge = Edge.Top, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Exits.FoldOut(edge, duration, delay, ease, stagger);

    /// <inheritdoc cref="Exits.FlipOut"/>
    public static AnimationBuilder FlipOut(double angle = -90, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Exits.FlipOut(angle, duration, delay, ease, stagger);

    /// <inheritdoc cref="Exits.Scatter"/>
    public static AnimationBuilder Scatter(double? distance = null, double? spin = null, int? seed = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Exits.Scatter(distance, spin, seed, duration, delay, ease, stagger);

    /// <inheritdoc cref="Exits.Fall"/>
    public static AnimationBuilder Fall(double? distance = null, double? spin = null, int? seed = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Exits.Fall(distance, spin, seed, duration, delay, ease, stagger);

    /// <inheritdoc cref="Exits.DepthOut"/>
    public static AnimationBuilder DepthOut(double? distance = null, double? scale = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Exits.DepthOut(distance, scale, duration, delay, ease, stagger);

    /// <inheritdoc cref="Popovers.PopoverIn"/>
    public static AnimationBuilder PopoverIn(double? distance = null, double? scale = null, double? duration = null, double? delay = null, EaseValue? ease = null) =>
        Popovers.PopoverIn(distance, scale, duration, delay, ease);

    /// <inheritdoc cref="Popovers.PopoverOut"/>
    public static AnimationBuilder PopoverOut(double? distance = null, double? scale = null, double? duration = null, double? delay = null, EaseValue? ease = null) =>
        Popovers.PopoverOut(distance, scale, duration, delay, ease);

    /// <inheritdoc cref="Attention.Shake"/>
    public static AnimationBuilder Shake(double intensity = 1, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Attention.Shake(intensity, duration, delay, ease, stagger);

    /// <inheritdoc cref="Attention.Pulse"/>
    public static AnimationBuilder Pulse(double intensity = 1, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Attention.Pulse(intensity, duration, delay, ease, stagger);

    /// <inheritdoc cref="Attention.Wobble"/>
    public static AnimationBuilder Wobble(double intensity = 1, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Attention.Wobble(intensity, duration, delay, ease, stagger);

    /// <inheritdoc cref="Attention.Jelly"/>
    public static AnimationBuilder Jelly(double intensity = 1, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Attention.Jelly(intensity, duration, delay, ease, stagger);

    /// <inheritdoc cref="Attention.Heartbeat"/>
    public static AnimationBuilder Heartbeat(double intensity = 1, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Attention.Heartbeat(intensity, duration, delay, ease, stagger);

    /// <inheritdoc cref="Attention.Tada"/>
    public static AnimationBuilder Tada(double intensity = 1, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Attention.Tada(intensity, duration, delay, ease, stagger);

    /// <inheritdoc cref="Attention.Bounce"/>
    public static AnimationBuilder Bounce(double intensity = 1, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Attention.Bounce(intensity, duration, delay, ease, stagger);

    /// <inheritdoc cref="Attention.FlashTint"/>
    public static AnimationBuilder FlashTint(Color? color = null, double intensity = 1, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Attention.FlashTint(color, intensity, duration, delay, ease, stagger);

    /// <inheritdoc cref="Loops.Float"/>
    public static AnimationBuilder Float(double? distance = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Loops.Float(distance, duration, delay, ease, stagger);

    /// <inheritdoc cref="Loops.Spin"/>
    public static AnimationBuilder Spin(double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Loops.Spin(duration, delay, ease, stagger);

    /// <inheritdoc cref="Loops.Breathe"/>
    public static AnimationBuilder Breathe(double intensity = 1, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Loops.Breathe(intensity, duration, delay, ease, stagger);

    /// <inheritdoc cref="Loops.Blink"/>
    public static AnimationBuilder Blink(double intensity = 1, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Loops.Blink(intensity, duration, delay, ease, stagger);

    /// <inheritdoc cref="Loops.Wave"/>
    public static AnimationBuilder Wave(double? distance = null, double? step = null, double? duration = null, double? delay = null, EaseValue? ease = null) =>
        Loops.Wave(distance, step, duration, delay, ease);

    /// <inheritdoc cref="Loops.KenBurns"/>
    public static AnimationBuilder KenBurns(double intensity = 1, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Loops.KenBurns(intensity, duration, delay, ease, stagger);

    /// <inheritdoc cref="Interactions.Lift"/>
    public static AnimationBuilder Lift(double? distance = null, double intensity = 1, double? duration = null, double? delay = null, EaseValue? ease = null) =>
        Interactions.Lift(distance, intensity, duration, delay, ease);

    /// <inheritdoc cref="Interactions.Grow"/>
    public static AnimationBuilder Grow(double intensity = 1, double? duration = null, double? delay = null, EaseValue? ease = null) =>
        Interactions.Grow(intensity, duration, delay, ease);

    /// <inheritdoc cref="Interactions.PressIn"/>
    public static AnimationBuilder PressIn(double intensity = 1, double? duration = null, double? delay = null, EaseValue? ease = null) =>
        Interactions.PressIn(intensity, duration, delay, ease);

    /// <inheritdoc cref="Interactions.ReorderLift"/>
    public static AnimationBuilder ReorderLift(double? scale = null, double intensity = 1, double? duration = null, double? delay = null, EaseValue? ease = null) =>
        Interactions.ReorderLift(scale, intensity, duration, delay, ease);

    /// <inheritdoc cref="Interactions.Glow"/>
    public static AnimationBuilder Glow(Color? color = null, double intensity = 1, double? duration = null, double? delay = null, EaseValue? ease = null) =>
        Interactions.Glow(color, intensity, duration, delay, ease);

    /// <inheritdoc cref="Interactions.Dim"/>
    public static AnimationBuilder Dim(double intensity = 1, double? duration = null, double? delay = null, EaseValue? ease = null) =>
        Interactions.Dim(intensity, duration, delay, ease);

    /// <inheritdoc cref="Interactions.Colorize"/>
    public static AnimationBuilder Colorize(double? duration = null, double? delay = null, EaseValue? ease = null) =>
        Interactions.Colorize(duration, delay, ease);

    /// <inheritdoc cref="Tints.Recolor"/>
    public static AnimationBuilder Recolor(Color to, PropertyKey? property = null, ColorSpace? space = null, HueInterpolation? hue = null,
                                           double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Tints.Recolor(to, property, space, hue, duration, delay, ease, stagger);

    /// <inheritdoc cref="Layouts.Reflow"/>
    public static AnimationBuilder Reflow(double? duration = null, double? delay = null, EaseValue? ease = null) =>
        Layouts.Reflow(duration, delay, ease);

    /// <inheritdoc cref="Layouts.ArcFlight"/>
    public static AnimationBuilder ArcFlight(double? duration = null, double? delay = null, EaseValue? ease = null, EaseValue? arc = null) =>
        Layouts.ArcFlight(duration, delay, ease, arc);

    /// <inheritdoc cref="Loading.Shimmer"/>
    public static AnimationBuilder Shimmer(double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Loading.Shimmer(duration, delay, ease, stagger);

    /// <inheritdoc cref="Loading.Sheen"/>
    public static AnimationBuilder Sheen(Color? highlight = null, double? band = null, double angle = 20,
                                         double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Loading.Sheen(highlight, band, angle, duration, delay, ease, stagger);

    /// <inheritdoc cref="Loading.Spinner"/>
    public static AnimationBuilder Spinner(double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Loading.Spinner(duration, delay, ease, stagger);

    /// <inheritdoc cref="Loading.Dots"/>
    public static AnimationBuilder Dots(double? distance = null, double? duration = null, double? delay = null, EaseValue? ease = null) =>
        Loading.Dots(distance, duration, delay, ease);

    /// <inheritdoc cref="Loading.Indeterminate"/>
    public static AnimationBuilder Indeterminate(double distance, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Loading.Indeterminate(distance, duration, delay, ease, stagger);

    /// <inheritdoc cref="Draws.DrawIn"/>
    public static AnimationBuilder DrawIn(double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Draws.DrawIn(duration, delay, ease, stagger);

    /// <inheritdoc cref="Draws.DrawOut"/>
    public static AnimationBuilder DrawOut(double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Draws.DrawOut(duration, delay, ease, stagger);

    /// <inheritdoc cref="Reveals.CircularReveal(RelativePoint?, double?, double?, EaseValue?)"/>
    public static AnimationBuilder CircularReveal(RelativePoint? origin = null, double? duration = null, double? delay = null, EaseValue? ease = null) =>
        Reveals.CircularReveal(origin, duration, delay, ease);

    /// <inheritdoc cref="Reveals.CircularReveal(Visual, double?, double?, EaseValue?)"/>
    public static AnimationBuilder CircularReveal(Visual from, double? duration = null, double? delay = null, EaseValue? ease = null) =>
        Reveals.CircularReveal(from, duration, delay, ease);

    /// <inheritdoc cref="Reveals.ThemeReveal"/>
    public static Animation ThemeReveal(Visual surface, Action change, Visual? from = null, double? duration = null, EaseValue? ease = null) =>
        Reveals.ThemeReveal(surface, change, from, duration, ease);

    /// <inheritdoc cref="Sprites.PlayFrames"/>
    public static AnimationBuilder PlayFrames(double fps = 24, bool loop = true, bool reverse = false, double? delay = null) =>
        Sprites.PlayFrames(fps, loop, reverse, delay);

    /// <inheritdoc cref="Pages.PageFade"/>
    public static PrestoPageTransition PageFade(double? duration = null, EaseValue? ease = null) => Pages.PageFade(duration, ease);

    /// <inheritdoc cref="Pages.PageFadeThrough"/>
    public static PrestoPageTransition PageFadeThrough(double? duration = null, EaseValue? ease = null) => Pages.PageFadeThrough(duration, ease);

    /// <inheritdoc cref="Pages.PageSharedAxis"/>
    public static PrestoPageTransition PageSharedAxis(PageAxis axis, double? distance = null, double? duration = null, EaseValue? ease = null) =>
        Pages.PageSharedAxis(axis, distance, duration, ease);

    /// <inheritdoc cref="Pages.PageSlide"/>
    public static PrestoPageTransition PageSlide(Edge edge, double? duration = null, EaseValue? ease = null) => Pages.PageSlide(edge, duration, ease);

    /// <inheritdoc cref="Pages.PagePush"/>
    public static PrestoPageTransition PagePush(Edge edge, double? duration = null, EaseValue? ease = null) => Pages.PagePush(edge, duration, ease);

    /// <inheritdoc cref="Pages.PageCover"/>
    public static PrestoPageTransition PageCover(Edge edge = Edge.Bottom, double? duration = null, EaseValue? ease = null) => Pages.PageCover(edge, duration, ease);

    /// <inheritdoc cref="Pages.PageBloom"/>
    public static PrestoPageTransition PageBloom() => Pages.PageBloom();

    /// <inheritdoc cref="TextReveals.LineRise"/>
    public static AnimationBuilder LineRise(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null) =>
        TextReveals.LineRise(duration, delay, ease, lineStep, pieceStep);

    /// <inheritdoc cref="TextReveals.LineMask"/>
    public static AnimationBuilder LineMask(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null) =>
        TextReveals.LineMask(duration, delay, ease, lineStep, pieceStep);

    /// <inheritdoc cref="TextReveals.LineWipe"/>
    public static AnimationBuilder LineWipe(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null) =>
        TextReveals.LineWipe(duration, delay, ease, lineStep, pieceStep);

    /// <inheritdoc cref="TextReveals.WordFade"/>
    public static AnimationBuilder WordFade(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null) =>
        TextReveals.WordFade(duration, delay, ease, lineStep, pieceStep);

    /// <inheritdoc cref="TextReveals.WordBlur"/>
    public static AnimationBuilder WordBlur(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null) =>
        TextReveals.WordBlur(duration, delay, ease, lineStep, pieceStep);

    /// <inheritdoc cref="TextReveals.CharCascade"/>
    public static AnimationBuilder CharCascade(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null) =>
        TextReveals.CharCascade(duration, delay, ease, lineStep, pieceStep);

    /// <inheritdoc cref="TextReveals.LineRiseOut"/>
    public static AnimationBuilder LineRiseOut(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null) =>
        TextReveals.LineRiseOut(duration, delay, ease, lineStep, pieceStep);

    /// <inheritdoc cref="TextReveals.LineMaskOut"/>
    public static AnimationBuilder LineMaskOut(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null) =>
        TextReveals.LineMaskOut(duration, delay, ease, lineStep, pieceStep);

    /// <inheritdoc cref="TextReveals.LineWipeOut"/>
    public static AnimationBuilder LineWipeOut(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null) =>
        TextReveals.LineWipeOut(duration, delay, ease, lineStep, pieceStep);

    /// <inheritdoc cref="TextReveals.WordFadeOut"/>
    public static AnimationBuilder WordFadeOut(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null) =>
        TextReveals.WordFadeOut(duration, delay, ease, lineStep, pieceStep);

    /// <inheritdoc cref="TextReveals.WordBlurOut"/>
    public static AnimationBuilder WordBlurOut(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null) =>
        TextReveals.WordBlurOut(duration, delay, ease, lineStep, pieceStep);

    /// <inheritdoc cref="TextReveals.CharCascadeOut"/>
    public static AnimationBuilder CharCascadeOut(double? duration = null, double? delay = null, EaseValue? ease = null, double? lineStep = null, double? pieceStep = null) =>
        TextReveals.CharCascadeOut(duration, delay, ease, lineStep, pieceStep);

    /// <inheritdoc cref="Particles.Confetti(Control, int, IReadOnlyList{Color}?, Edge?, AnimationBuilder?, CompositorCanvas?)"/>
    public static ParticleEffect Confetti(Control anchor, int count = 120, IReadOnlyList<Color>? colors = null, Edge? from = null, AnimationBuilder? reduced = null, CompositorCanvas? into = null) =>
        Particles.Confetti(anchor, count, colors, from, reduced, into);

    /// <inheritdoc cref="Particles.Confetti(CompositorCanvas, Rect, int, IReadOnlyList{Color}?, Edge?)"/>
    public static ParticleEffect Confetti(CompositorCanvas canvas, Rect area, int count = 120, IReadOnlyList<Color>? colors = null, Edge? from = null) =>
        Particles.Confetti(canvas, area, count, colors, from);

    /// <inheritdoc cref="Particles.Sparkles(Control, double, Color?, AnimationBuilder?, CompositorCanvas?)"/>
    public static ParticleEffect Sparkles(Control anchor, double rate = 30, Color? color = null, AnimationBuilder? reduced = null, CompositorCanvas? into = null) =>
        Particles.Sparkles(anchor, rate, color, reduced, into);

    /// <inheritdoc cref="Particles.Sparkles(CompositorCanvas, Rect, double, Color?)"/>
    public static ParticleEffect Sparkles(CompositorCanvas canvas, Rect area, double rate = 30, Color? color = null) =>
        Particles.Sparkles(canvas, area, rate, color);

    /// <inheritdoc cref="Particles.Burst(Control, int, Color?, AnimationBuilder?, double?, CompositorCanvas?)"/>
    public static ParticleEffect Burst(Control anchor, int count = 24, Color? color = null, AnimationBuilder? reduced = null, double? distance = null, CompositorCanvas? into = null) =>
        Particles.Burst(anchor, count, color, reduced, distance, into);

    /// <inheritdoc cref="Particles.Burst(CompositorCanvas, Rect, int, Color?, double?)"/>
    public static ParticleEffect Burst(CompositorCanvas canvas, Rect area, int count = 24, Color? color = null, double? distance = null) =>
        Particles.Burst(canvas, area, count, color, distance);

    /// <summary>
    /// Types out <paramref name="textBlock"/>'s text: it is split into characters, each starting <paramref name="charDelay"/> ms
    /// (default <see cref="MotionTokens.StaggerStep"/>) after the one before and fading in over <paramref name="duration"/>
    /// (default <paramref name="charDelay"/>), and put back together once the last has appeared. Reduced, the whole block
    /// fades in as <see cref="Fade"/> does.
    /// </summary>
    /// <remarks>
    /// The block has to be laid out, since the split follows its wrapped lines. <see cref="CharCascade"/> is the trigger form,
    /// splitting when the block is first laid out. However it ends, the block is whole again.
    /// </remarks>
    public static Animation Typewriter(TextBlock textBlock, double? charDelay = null, double? duration = null, double? delay = null, EaseValue? ease = null)
    {
        CompleteTextMorph(textBlock);
        using var origin = PrestoDiagnostics.Origin("Recipe");
        if (Engine.Current.Defaults.ReducedMotion)
            return TrackMorph(textBlock, Fade(delay: delay).Animate(textBlock));
        var step = charDelay ?? Tokens.StaggerStep;
        var split = PrestoAvalonia.SplitText(textBlock, new() { Words = null, Chars = new() });
        var type = Presto.Build()
            .Opacity(from: 0)
            .Duration(duration ?? step)
            .Delay(Presto.Stagger(step, new() { Start = delay }))
            .Ease(ease ?? Tokens.Ease)
            .Animate(split.Chars);
        return TrackMorph(textBlock, type, _ => split.Revert());
    }

    /// <summary>
    /// Counts <paramref name="textBlock"/>'s text up (or down) from the number it shows, or 0, to <paramref name="to"/>, each value
    /// formatted with <paramref name="format"/> (default <c>"N0"</c>) in the current culture, over <see cref="MotionTokens.Long"/>
    /// by default. Reduced, the text is set to the end value on the first frame.
    /// </summary>
    public static Animation CountUp(TextBlock textBlock, double to, string? format = null, double? duration = null, double? delay = null, EaseValue? ease = null)
    {
        format ??= "N0";
        Func<double, string> text = value => value.ToString(format, CultureInfo.CurrentCulture);
        var from = double.TryParse(textBlock.Text, NumberStyles.Any, CultureInfo.CurrentCulture, out var shown) ? shown : 0;
        var tokens = Tokens;
        using var origin = PrestoDiagnostics.Origin("Recipe");
        return Start(tokens, duration ?? tokens.Long, delay, ease ?? tokens.Ease, stagger: false)
            .Property("Text", to: to, from: from, textModifier: text)
            .WhenReduced(r => r.Property("Text", to: to, textModifier: text).Duration(0))
            .Animate(textBlock);
    }

    /// <summary>
    /// Rolls <paramref name="textBlock"/>'s number to <paramref name="to"/> like an odometer, rolling only the changed characters
    /// and staggering them right to left. Reduced, the end text is set at once.
    /// </summary>
    /// <remarks>However it ends, the block is plain text again: the end text, also when canceled, or the text from before when reverted.</remarks>
    public static Animation RollDigits(TextBlock textBlock, double to, string? format = null, double? duration = null, double? delay = null, EaseValue? ease = null)
    {
        CompleteTextMorph(textBlock);
        var old = textBlock.Text;
        var newText = DigitRoll.Format(to, format);
        if (Engine.Current.Defaults.ReducedMotion)
        {
            return TrackMorph(textBlock, CountUp(textBlock, to, format, delay: delay), reverted =>
            {
                // Canceled before its one frame; any other text was set by something else meanwhile.
                if (!reverted && textBlock.Text == old)
                    textBlock.SetCurrentValue(TextBlock.TextProperty, newText);
            });
        }

        var from = double.TryParse(old, NumberStyles.Any, CultureInfo.CurrentCulture, out var shown) ? shown : 0;
        var oldText = DigitRoll.Format(from, format);
        var pairs = DigitRoll.Pair(oldText, newText);
        var line = textBlock.TextLayout.TextLines[0];
        var travel = to >= from ? line.Height : -line.Height;
        var tokens = Tokens;

        var columns = new Control[pairs.Length];
        var glyphs = new List<Control>();
        var incoming = new List<bool>();
        var delays = new List<double>();
        var start = delay ?? 0;
        for (var c = pairs.Length - 1; c >= 0; c--)
        {
            var (leaving, entering) = pairs[c];
            if (leaving == entering)
            {
                columns[c] = new TextBlock { Text = entering.ToString(), FlowDirection = textBlock.FlowDirection };
                continue;
            }
            var column = new Panel { ClipToBounds = true };
            foreach (var (glyph, enters) in new[] { (leaving, false), (entering, true) })
            {
                if (glyph == null)
                    continue;
                var piece = new TextBlock { Text = glyph.ToString(), FlowDirection = textBlock.FlowDirection, HorizontalAlignment = HorizontalAlignment.Center };
                column.Children.Add(piece);
                glyphs.Add(piece);
                incoming.Add(enters);
                delays.Add(start);
            }
            start += tokens.StaggerStep;
            columns[c] = column;
        }

        // An inline control sits on the baseline, below half the line gap and above the descent; the margins give back the plain text's line box.
        var gap = line.TextRuns.Count > 0 && line.TextRuns[0] is ShapedTextRun run ? line.Baseline + run.TextMetrics.Ascent : 0;
        var row = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight, UseLayoutRounding = false, Margin = new(0, -gap, 0, line.Baseline - line.Height) };
        // The longer text has a character in every column, which a right-to-left block may draw in another order.
        using var layout = new TextLayout(oldText.Length > newText.Length ? oldText : newText, new Typeface(textBlock.FontFamily), textBlock.FontSize, null, flowDirection: textBlock.FlowDirection);
        row.Children.AddRange(Enumerable.Range(0, columns.Length).OrderBy(c => layout.HitTestTextRange(c, 1).FirstOrDefault().X).Select(c => columns[c]));
        textBlock.SetCurrentValue(TextBlock.TextProperty, null);
        textBlock.Inlines = [new InlineUIContainer(row)];

        using var origin = PrestoDiagnostics.Origin("Recipe");
        var roll = Presto.Build()
            .Duration(duration ?? tokens.Medium)
            .Ease(ease ?? tokens.Ease)
            .Delay((FunctionValue)((_, i, _) => delays[i]))
            .Property("Y", from: (FunctionValue)((_, i, _) => incoming[i] ? travel : 0), to: (FunctionValue)((_, i, _) => incoming[i] ? 0 : -travel))
            .Property("Opacity", from: (FunctionValue)((_, i, _) => incoming[i] ? 0 : 1), to: (FunctionValue)((_, i, _) => incoming[i] ? 1 : 0))
            .Animate(glyphs);
        // The columns leave Text null unless something else sets it meanwhile.
        return TrackMorph(textBlock, roll, reverted => BlockGlyphs.Restore(textBlock, textBlock.Text ?? (reverted ? old : newText)));
    }

    /// <summary>
    /// Rolls <paramref name="roll"/> to <paramref name="to"/> as <see cref="RollDigits(TextBlock, double, string?, double?, double?, EaseValue?)"/>
    /// rolls a block, for content that draws the digits itself. Reduced, it lands on the first frame.
    /// </summary>
    public static Animation RollDigits(DigitRoll roll, double to, double? duration = null, double? delay = null, EaseValue? ease = null)
    {
        roll.Running?.Complete();
        var tokens = Tokens;
        var start = delay ?? 0;
        var reduced = Engine.Current.Defaults.ReducedMotion;
        var before = roll.Value;
        var cells = roll.RollTo(to);
        var columns = roll.Columns;
        using var origin = PrestoDiagnostics.Origin("Recipe");
        // With no column to move, one that stands still carries the completion.
        var animation = Presto.Animate(cells.Count > 0 ? cells : new DigitRoll.Cell(roll, 0), new AnimationParams
        {
            [nameof(DigitRoll.Cell.Progress)] = 1,
            Duration = reduced || cells.Count == 0 ? 0 : duration ?? tokens.Medium,
            Ease = ease ?? tokens.Ease,
            Delay = (FunctionValue)((_, i, _) => start + (reduced ? 0 : i * tokens.StaggerStep)),
            OnRender = _ => roll.Raise(),
            OnComplete = _ => roll.Settle(columns, to),
            Autoplay = true,
        });
        if (!animation.Completed)
            roll.Track(animation);
        animation.WhenEnded(() => roll.Settle(columns, animation._reverting ? before : to));
        roll.Raise();
        return animation;
    }

    /// <summary>
    /// Morphs <paramref name="path"/>'s icon into <paramref name="to"/> over <paramref name="duration"/> (default
    /// <see cref="MotionTokens.Medium"/>). With <paramref name="hold"/> it shows <paramref name="to"/> for that many milliseconds
    /// and morphs back, as a button's "Copied!" does; calling it again meanwhile holds it longer. Reduced, the icon is swapped at once.
    /// </summary>
    /// <remarks>
    /// The path must not stretch its data. <paramref name="to"/> is drawn with the path's own paint, so a filled path needs a
    /// filled mark such as <see cref="Draws.FilledCheck"/>, and a stroked one a stroked mark such as <see cref="Draws.Check"/>.
    /// With <paramref name="fit"/>, the default, it is scaled and centered into the first icon's bounds; turn it off for icons
    /// drawn in one box. A path outside a window, or with no <c>Data</c>, takes the icon at once.
    /// </remarks>
    public static Animation MorphIcon(Path path, Geometry to, double? hold = null, bool fit = true, double? duration = null, EaseValue? ease = null)
    {
        using var origin = PrestoDiagnostics.Origin("Recipe");
        return Shapes.IconMorph.Play(path, to, hold, fit, duration ?? Tokens.Medium, ease ?? Tokens.Ease);
    }

    /// <summary>
    /// Turns <paramref name="textBlock"/>'s text into <paramref name="text"/> by moving its letters: the k-th occurrence of a
    /// character in the old text flies from its place to that of the k-th occurrence in the new one over <see cref="MotionTokens.Long"/>
    /// with <see cref="MotionTokens.EmphasizedEase"/>, old letters with no partner leave as ghosts with <see cref="Scatter"/>, and new
    /// ones with no partner <see cref="PopIn"/>. <paramref name="explode"/> first bursts the moving letters apart and holds them for
    /// <see cref="MotionTokens.Short"/>; <paramref name="ignoreCase"/> pairs letters regardless of case. With <paramref name="shape"/>,
    /// each new letter with no partner instead morphs out of the nearest old letter with no partner, as <see cref="MorphGlyphs"/>
    /// morphs, and only the old letters left over scatter, with <paramref name="explode"/> as vector <see cref="GlyphShards"/> of their
    /// outlines instead of snapshots. Reduced, the block crossfades.
    /// </summary>
    /// <remarks>The block has to be laid out. It is split into characters while it morphs and ends as the plain new text, also when canceled; reverted, it shows the text from before.</remarks>
    public static Timeline MorphText(TextBlock textBlock, string text, bool explode = false, bool ignoreCase = false, bool shape = false)
    {
        CompleteTextMorph(textBlock);
        var tokens = Tokens;
        using var origin = PrestoDiagnostics.Origin("Recipe");
        if (Engine.Current.Defaults.ReducedMotion || IsDetached(textBlock))
            return CompleteIfDetached(textBlock, Crossfade(textBlock, text, tokens));

        var layer = OverlayOf(textBlock);
        var oldOrigin = OriginInWindow(textBlock);
        var before = PieceGhosts.Split(textBlock, TextPieces.Chars);
        var slots = new Rect[before.Chars.Count];
        var graphemes = new string[slots.Length];
        var unpaired = new Dictionary<string, Queue<int>>(ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        for (var i = 0; i < slots.Length; i++)
        {
            slots[i] = before.SlotOf(before.Chars[i]);
            graphemes[i] = TextSplitter.GraphemeOf(before.Chars[i]);
            if (!unpaired.TryGetValue(graphemes[i], out var occurrences))
                unpaired[graphemes[i]] = occurrences = new();
            occurrences.Enqueue(i);
        }
        var partners = TextSplitter.CharsOf(text).Select(g => unpaired.TryGetValue(g, out var queue) && queue.TryDequeue(out var i) ? i : -1).ToArray();
        var leftovers = unpaired.Values.SelectMany(queue => queue).ToList();
        var (host, ghosts) = Ghosts(textBlock, before, leftovers, layer);
        before.Revert();

        var outlines = new Dictionary<int, Geometry>();
        if (shape)
        {
            foreach (var i in leftovers)
            {
                if (OutlineOf(textBlock, graphemes[i]) is { } outline)
                    outlines[i] = outline;
            }
        }
        var (morph, after, shift) = Retext(textBlock, text, oldOrigin, shape, host, ghosts);
        var flying = new List<Control>();
        var offsets = new List<Vector>();
        var entering = new List<Control>();
        var morphing = new List<(Path, Geometry, Vector)>();
        for (var j = 0; j < after.Chars.Count; j++)
        {
            var piece = after.Chars[j];
            var slot = after.SlotOf(piece);
            if (j < partners.Length && partners[j] >= 0)
            {
                flying.Add(piece);
                offsets.Add(slots[partners[j]].Position + shift - slot.Position);
            }
            else if (piece is Path path && outlines.Count > 0)
            {
                var nearest = outlines.Keys.MinBy(i => ((Vector)(slots[i].Center + shift - slot.Center)).SquaredLength);
                morphing.Add((path, outlines[nearest], slots[nearest].Position + shift - slot.Position));
                outlines.Remove(nearest);
                DropGhost(host, ghosts, nearest);
            }
            else
            {
                entering.Add(piece);
            }
        }
        var leaving = new List<Control>();
        if (explode)
        {
            foreach (var (i, outline) in outlines)
            {
                if (DropGhost(host, ghosts, i))
                    leaving.AddRange(Shards(host, outline, slots[i].Position, textBlock.Foreground, ShardsPerGlyph, i));
            }
        }
        leaving.AddRange(ghosts.Values);

        FunctionValue fromX = (_, i, _) => offsets[i].X, fromY = (_, i, _) => offsets[i].Y;
        if (explode)
        {
            var (x, y, rotate) = ScatterOffsets(null, null, seed: 0);
            morph.Add(flying, b => b
                    .X(from: fromX, to: (FunctionValue)((t, i, n) => offsets[i].X + x(t, i, n).AsDouble!.Value))
                    .Y(from: fromY, to: (FunctionValue)((t, i, n) => offsets[i].Y + y(t, i, n).AsDouble!.Value))
                    .Rotate(rotate).Duration(tokens.Medium).Ease(tokens.EmphasizedEase), 0)
                .Add(flying, b => b.X(0).Y(0).Rotate(0).Duration(tokens.Long).Ease(tokens.EmphasizedEase), tokens.Medium + tokens.Short);
        }
        else
        {
            morph.Add(flying, b => b.X(from: fromX, to: 0).Y(from: fromY, to: 0).Duration(tokens.Long).Ease(tokens.EmphasizedEase), 0);
        }
        MorphOutlines(morph, morphing, tokens);
        if (leaving.Count > 0)
            morph.Add(leaving, Scatter(), 0);
        if (entering.Count > 0)
            morph.Add(entering, PopIn(), 0);
        return morph;
    }

    /// <summary>A builder with a recipe's timing:<paramref name="stagger"/> steps each element of a batch by <see cref="MotionTokens.StaggerStep"/> after <paramref name="delay"/>.</summary>
    internal static AnimationBuilder Start(MotionTokens tokens, double duration, double? delay, EaseValue ease, bool stagger)
    {
        var builder = Presto.Build().Duration(duration).Ease(ease);
        if (stagger)
            return builder.Delay(Presto.Stagger(tokens.StaggerStep, new() { Start = delay }));
        return delay is { } ms ? builder.Delay(ms) : builder;
    }

    /// <summary>The per-target <c>X</c>, <c>Y</c> and <c>Rotate</c> that <see cref="Exits.Scatter"/> ends at and <see cref="Entrances.Gather"/> starts from.</summary>
    internal static (FunctionValue X, FunctionValue Y, FunctionValue Rotate) ScatterOffsets(double? distance, double? spin, int? seed)
    {
        var reach = distance ?? Tokens.Distance * 4;
        return (SeededRandom(seed, 0, reach), SeededRandom(seed, 1, reach), SeededRandom(seed, 2, spin ?? 180));
    }

    /// <summary>A value per target in ±<paramref name="range"/>: draw <paramref name="slot"/> (0–2) of the target's three from <paramref name="seed"/>'s stream, or from <see cref="Utils.Random"/> without one.</summary>
    internal static FunctionValue SeededRandom(int? seed, int slot, double range) => (_, index, _) =>
    {
        // The seeded generator advances its state by 0x6D2B79F5 per draw, so this seed starts at draw 3 × index + slot.
        RandomGenerator random = seed is { } start ? Utils.CreateSeededRandom(unchecked(start + (((3 * index) + slot) * 0x6D2B79F5))) : Utils.Random;
        return random(-range, range, 2);
    };

    /// <summary>The transform shorthand and signed offset that put an element <paramref name="distance"/> DIPs towards <paramref name="edge"/>.</summary>
    internal static (string Property, double Offset) Offset(Edge edge, double distance) => edge switch
    {
        Edge.Left => ("X", -distance),
        Edge.Right => ("X", distance),
        Edge.Top => ("Y", -distance),
        _ => ("Y", distance),
    };
}
