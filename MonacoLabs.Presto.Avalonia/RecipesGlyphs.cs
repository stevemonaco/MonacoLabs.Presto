using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Rendering.Composition;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Diagnostics;
using MonacoLabs.Presto.Shapes;
using MonacoLabs.Presto.Text;
using MonacoLabs.Presto.Values;
using Path = Avalonia.Controls.Shapes.Path;

namespace MonacoLabs.Presto;

public static partial class Recipes
{
    private const int ShardsPerGlyph = 8;

    private static readonly ConditionalWeakTable<TextBlock, ParticleEffect> ParticleTexts = new();

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_AdornerIsClipped")]
    private static extern void SetAdornerIsClipped(CompositionVisual visual, bool clipped);

    // DIPs per ms: rightwards and a little up, as if blown.
    private static readonly Vector ParticleDrift = new(0.12, -0.06);

    /// <summary>
    /// Writes <paramref name="textBlock"/>'s text in: it is split into outline pieces with no fill whose contours are traced with
    /// <c>"Draw"</c> in reading order, each letter <paramref name="step"/> (default <see cref="MotionTokens.StaggerStep"/>, 0 for all
    /// together) after the one before starting at <paramref name="delay"/>, over <paramref name="duration"/> (default
    /// <see cref="MotionTokens.Long"/>); then the fill fades in and the stroke thins away over <see cref="MotionTokens.Medium"/>, and
    /// the block ends as plain text. Reduced, the block fades in.
    /// </summary>
    /// <remarks>
    /// The block has to be laid out, and is plain text again however the timeline ends. A character with no outline, such as an emoji, fades in with the fill. With <paramref name="hold"/>
    /// the pieces stay when it completes, so the timeline can be sought, reversed and joined to another with <see cref="Timeline.Sync(Timer, TimelinePosition)"/>,
    /// until it is reverted, by itself or its scope, or the block leaves the visual tree.
    /// </remarks>
    public static Timeline WriteIn(TextBlock textBlock, double? duration = null, double? delay = null, EaseValue? ease = null, double? step = null, bool hold = false)
    {
        CompleteTextMorph(textBlock);
        var tokens = Tokens;
        using var origin = PrestoDiagnostics.Origin("Recipe");
        if (Engine.Current.Defaults.ReducedMotion || IsDetached(textBlock))
        {
            var fade = FadeTimeline(hold).Add(textBlock, b => b.Opacity(from: 0).Duration(tokens.Short), delay ?? 0);
            return CompleteIfDetached(textBlock, TrackMorph(textBlock, fade, hold: hold));
        }

        var width = textBlock.SetValue(Layoutable.WidthProperty, textBlock.Bounds.Width, BindingPriority.Animation);
        var split = PrestoAvalonia.SplitText(textBlock, new() { Words = null, Chars = new(), Outlines = true });
        var outlines = split.Chars.OfType<Path>().ToList();
        var others = split.Chars.Where(c => c is not Path).ToList();
        var foreground = textBlock.Foreground;
        foreach (var piece in outlines)
        {
            piece.Fill = Brushes.Transparent;
            piece.Stroke = foreground;
            piece.StrokeThickness = textBlock.FontSize / 32;
            // A letter's trace starts after its stagger delay, and until then it must not show its whole stroke.
            DrawAccessor.Apply(piece, 0, 0);
        }
        foreach (var piece in others)
            piece.Opacity = 0;

        var write = Presto.CreateTimeline();
        if (outlines.Count > 0)
        {
            write.Add(outlines, b => b
                    .Property("Draw", TweenValue.FromTo("0 0", "0 1"))
                    .Duration(duration ?? tokens.Long).Ease(ease ?? tokens.Ease)
                    .Delay(Presto.Stagger(step ?? tokens.StaggerStep, new() { Start = delay })), 0)
                .Add(outlines, b => b.Property("Fill", TweenValue.Of(foreground)).Property("StrokeThickness", 0).Duration(tokens.Medium).Ease(tokens.Ease));
        }
        TimelinePosition withFill = outlines.Count > 0 ? "<<" : delay ?? 0;
        if (others.Count > 0)
            write.Add(others, b => b.Opacity(1).Duration(tokens.Medium).Ease(tokens.Ease), withFill);
        return TrackMorph(textBlock, write, _ =>
        {
            split.Revert();
            width?.Dispose();
        }, hold);
    }

    /// <summary>
    /// Turns <paramref name="textBlock"/>'s text into <paramref name="text"/> by morphing each character that changes into the
    /// character at the same position of <paramref name="text"/>, counted from the end when both texts are numbers or numerals
    /// such as <c>12:30</c> so a counter's units column stays put, over <see cref="MotionTokens.Long"/> with <see cref="MotionTokens.Ease"/>. A character
    /// that is the same in the same place stays the block's own text, one that is the same elsewhere slides, characters with
    /// no partner grow from or collapse into the center of their slot, and a pair where either character has no outline
    /// crossfades. Reduced, the block crossfades as <see cref="MorphText"/> does, or with <see cref="ReducedMorph.Instant"/>
    /// takes <paramref name="text"/> at once.
    /// </summary>
    /// <remarks>
    /// The block has to be laid out. It shows <paramref name="text"/> from the start with its moving characters hidden in place,
    /// which play in its adorner layer and so follow its transforms. A morph in which nothing moves completes at once. Canceled, the block
    /// shows <paramref name="text"/>, and reverted the text it had before. With <paramref name="hold"/> the pieces stay as those of <see cref="WriteIn"/> do.
    /// </remarks>
    public static Timeline MorphGlyphs(TextBlock textBlock, string text, ReducedMorph reduced = ReducedMorph.Crossfade, bool hold = false)
    {
        CompleteTextMorph(textBlock);
        var tokens = Tokens;
        using var origin = PrestoDiagnostics.Origin("Recipe");
        if (Engine.Current.Defaults.ReducedMotion && reduced == ReducedMorph.Instant)
        {
            // 1 ms in, not at 0: Sync cannot tell the two ends of a timeline with no length apart.
            if (hold)
                return SwapText(textBlock, Presto.CreateTimeline(), text, 1, hold);
            textBlock.SetCurrentValue(TextBlock.TextProperty, text);
            return Done();
        }
        var layer = IsDetached(textBlock) ? null : AdornerLayer.GetAdornerLayer(textBlock);
        if (Engine.Current.Defaults.ReducedMotion || layer is null)
        {
            var fade = Crossfade(textBlock, text, tokens, hold);
            if (layer is null)
                fade.Complete();
            return fade;
        }

        var top = TopLevel.GetTopLevel(textBlock)!;
        var old = textBlock.Text ?? "";
        var numeric = (IsNumber(old) && IsNumber(text)) || (IsNumeral(old) && IsNumeral(text));
        var before = LaidOut(textBlock, old, top);
        textBlock.SetCurrentValue(TextBlock.TextProperty, text);
        textBlock.UpdateLayout();
        var after = LaidOut(textBlock, text, top);
        // The old character at index j + skip is the new one at j's partner.
        var skip = numeric ? before.Length - after.Length : 0;
        bool Paired(int i) => i >= 0 && i < before.Length;
        bool Stays(int j) => Paired(j + skip) && before[j + skip].Grapheme == after[j].Grapheme
            && Math.Abs(before[j + skip].InWindow.X - after[j].InWindow.X) <= 0.1 && Math.Abs(before[j + skip].InWindow.Y - after[j].InWindow.Y) <= 0.1;
        var moving = Enumerable.Range(0, after.Length).Where(j => !Stays(j)).ToHashSet();
        if (moving.Count == 0 && before.Length == after.Length)
            return Done();

        var width = textBlock.SetValue(Layoutable.WidthProperty, textBlock.Bounds.Width, BindingPriority.Animation);
        // The adorner layer clips the pieces by the block's clip too, and a wide glyph's outline reaches past a narrow one's slot.
        var unclip = textBlock.SetValue(Visual.ClipToBoundsProperty, false, BindingPriority.Animation);
        BlockGlyphs.Hide(textBlock, text, moving);
        var host = new Canvas { IsHitTestVisible = false, FlowDirection = FlowDirection.LeftToRight, Opacity = textBlock.Opacity };
        AdornerLayer.SetAdornedElement(host, textBlock);
        layer.Children.Add(host);
        // The compositor repeats the clip the layer sets on the host, off by the layer's offset in its parent (Avalonia 12.2).
        SetAdornerIsClipped(ElementComposition.GetElementVisual(host)!, false);
        void HandleChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            // The adorner layer follows the block's transforms but not its opacity.
            if (e.Property == Visual.OpacityProperty)
                host.Opacity = textBlock.Opacity;
            if (e.Property != TextBlock.TextProperty)
                return;
            old = text = (string?)e.NewValue ?? "";
            CompleteTextMorph(textBlock);
        }
        textBlock.PropertyChanged += HandleChanged;
        var morph = Presto.CreateTimeline();

        Control Piece(LaidOutChar c, Point at)
        {
            Control piece = c.Outline is null
                ? new TextBlock
                {
                    Text = c.Grapheme, FontFamily = textBlock.FontFamily, FontSize = textBlock.FontSize, FontWeight = textBlock.FontWeight,
                    FontStyle = textBlock.FontStyle, FontStretch = textBlock.FontStretch, FontFeatures = textBlock.FontFeatures, FontVariations = textBlock.FontVariations, Foreground = textBlock.Foreground,
                }
                : new Path { Data = c.Outline, Fill = textBlock.Foreground };
            piece.RenderTransformOrigin = new RelativePoint(c.Slot.Width / 2, c.Slot.Height / 2, RelativeUnit.Absolute);
            // A rounded slot is off by up to half a pixel, which a scaled block magnifies.
            piece.UseLayoutRounding = false;
            Canvas.SetLeft(piece, at.X);
            Canvas.SetTop(piece, at.Y);
            host.Children.Add(piece);
            return piece;
        }
        Point OldAt(int i) => top.TranslatePoint(before[i].InWindow, textBlock)!.Value;

        var morphing = new List<(Path, Geometry, Vector)>();
        var sliding = new List<(Control Piece, Vector Offset)>();
        var growing = new List<Control>();
        var fadingIn = new List<Control>();
        var fadingOut = new List<Control>();
        foreach (var j in moving)
        {
            var (i, to) = (j + skip, after[j]);
            var piece = Piece(to, to.Slot.Position);
            if (!Paired(i))
            {
                growing.Add(piece);
            }
            else if (before[i].Outline is not { } from || to.Outline is null)
            {
                fadingIn.Add(piece);
                fadingOut.Add(Piece(before[i], OldAt(i)));
            }
            else if (before[i].Grapheme == to.Grapheme)
            {
                sliding.Add((piece, OldAt(i) - to.Slot.Position));
            }
            else
            {
                morphing.Add(((Path)piece, from, OldAt(i) - to.Slot.Position));
            }
        }
        var collapsing = Enumerable.Range(0, before.Length).Where(i => i - skip < 0 || i - skip >= after.Length).Select(i => Piece(before[i], OldAt(i))).ToList();

        MorphOutlines(morph, morphing, tokens);
        if (sliding.Count > 0)
        {
            morph.Add(sliding.ConvertAll(s => s.Piece), b => b
                .X(from: (FunctionValue)((_, k, _) => sliding[k].Offset.X), to: 0)
                .Y(from: (FunctionValue)((_, k, _) => sliding[k].Offset.Y), to: 0)
                .Duration(tokens.Long).Ease(tokens.Ease), 0);
        }
        if (growing.Count > 0)
            morph.Add(growing, b => b.Scale(from: 0).Duration(tokens.Long).Ease(tokens.EmphasizedEase), 0);
        if (collapsing.Count > 0)
            morph.Add(collapsing, b => b.Scale(0).Duration(tokens.Long).Ease(tokens.EmphasizedEase), 0);
        if (fadingIn.Count > 0)
            morph.Add(fadingIn, b => b.Opacity(from: 0).Duration(tokens.Long).Ease(tokens.Ease), 0);
        if (fadingOut.Count > 0)
            morph.Add(fadingOut, b => b.Opacity(0).Duration(tokens.Long).Ease(tokens.Ease), 0);
        return TrackMorph(textBlock, morph, reverted =>
        {
            textBlock.PropertyChanged -= HandleChanged;
            BlockGlyphs.Restore(textBlock, reverted ? old : text);
            width?.Dispose();
            unclip?.Dispose();
            layer.Children.Remove(host);
        }, hold);
    }

    /// <summary>
    /// Shatters <paramref name="textBlock"/>: it is hidden and each character's outline, cut into about <paramref name="count"/>
    /// (default 8) <see cref="GlyphShards"/> cut with <paramref name="seed"/> (default 0) plus its index, flies apart from its slot
    /// in the nearest overlay layer as <see cref="Scatter"/> flies elements, over <paramref name="duration"/> (default
    /// <see cref="MotionTokens.Medium"/>), filled with the block's <c>Foreground</c>. Reversed mid-play, the shards re-form on
    /// their slots and the block comes back. Reduced, the block fades out.
    /// </summary>
    /// <remarks>
    /// The block has to be laid out. The shards leave the overlay however the timeline ends. Completed, the block is left at <c>Opacity</c> 0
    /// as exits leave an element, or at its own opacity when reversed; canceled, where it stands. A character with no
    /// outline, such as an emoji, scatters as a snapshot. With <paramref name="hold"/> the shards stay as the pieces of <see cref="WriteIn"/>
    /// do, in the block's adorner layer so they follow its transforms, and reverted, the block shows again.
    /// </remarks>
    public static Timeline Shatter(TextBlock textBlock, int? count = null, int? seed = null, double? distance = null, double? spin = null, double? duration = null, bool hold = false)
    {
        CompleteTextMorph(textBlock);
        var tokens = Tokens;
        using var origin = PrestoDiagnostics.Origin("Recipe");
        Canvas? layer = hold ? AdornerLayer.GetAdornerLayer(textBlock) : OverlayOf(textBlock);
        if (Engine.Current.Defaults.ReducedMotion || IsDetached(textBlock) || layer is null)
        {
            return CompleteIfDetached(textBlock, TrackMorph(textBlock, HideTimeline(textBlock, tokens.Short, tokens.Ease, hold), hold: hold));
        }

        var width = hold ? textBlock.SetValue(Layoutable.WidthProperty, textBlock.Bounds.Width, BindingPriority.Animation) : null;
        var split = PieceGhosts.Split(textBlock, TextPieces.Chars);
        var outlines = split.Chars.Select(c => OutlineOf(textBlock, TextSplitter.GraphemeOf(c))).ToArray();
        var (host, ghosts) = Ghosts(textBlock, split, Enumerable.Range(0, outlines.Length).Where(i => outlines[i] == null), layer);
        var pieces = new List<Control>(ghosts.Values);
        for (var i = 0; i < outlines.Length; i++)
        {
            if (outlines[i] is { } outline)
                pieces.AddRange(Shards(host, outline, split.SlotOf(split.Chars[i]).Position, textBlock.Foreground, count ?? ShardsPerGlyph, (seed ?? 0) + i));
        }
        split.Revert();

        // A 1 ms tween, not Set: a reversed timeline that ends at 0 leaves a Set at 0 applied.
        var shatter = HideTimeline(textBlock, 1, tokens.Ease, hold).Add(pieces, Scatter(distance, spin, seed, duration), 0);
        // At its start a held shatter is only a block somewhere in a sequence, with nothing over it yet.
        if (hold)
            shatter.Add(host, b => b.Opacity(from: 0).Duration(1), 0);
        return TrackMorph(textBlock, shatter, _ =>
        {
            Dismiss(host, ghosts);
            width?.Dispose();
        }, hold);
    }

    /// <summary>
    /// Disintegrates <paramref name="textBlock"/>: it is hidden and its letters become particles of its <c>Foreground</c> in
    /// the window's particle overlay, one per <see cref="GlyphSampling.Fill"/> point of each character's outline, which blow
    /// away left to right on a drift with turbulence and fade out over <paramref name="duration"/> (default twice
    /// <see cref="MotionTokens.Long"/>), travelling as far at any duration. Reduced, the block fades out and nothing spawns.
    /// </summary>
    /// <remarks>The block has to be laid out, and is left at <c>Opacity</c> 0. A character with no outline, such as an emoji, spawns nothing.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is not positive.</exception>
    public static ParticleEffect Disintegrate(TextBlock textBlock, double? duration = null)
    {
        if (duration <= 0)
            throw new ArgumentOutOfRangeException(nameof(duration), duration, "Disintegrate has to last some time.");
        var tokens = Tokens;
        return TextParticles(textBlock, 0, (points, color, size) => (scene, finished) =>
        {
            var formation = scene.AddFormation(points, null, color, size, null, finished);
            formation.Disperse(ParticleDrift, 2 * tokens.Long, duration ?? 2 * tokens.Long);
            return formation;
        });
    }

    /// <summary>
    /// The reverse of <see cref="Disintegrate"/>: <paramref name="textBlock"/> is hidden, particles of its <c>Foreground</c> fade
    /// in scattered along the drift and spring onto the fill points of its letters, and once they rest the block fades in to
    /// <c>Opacity</c> 1 as they fade out. Given a <paramref name="duration"/>, their spring is scaled to arrive 300 ms before
    /// its end, when any still moving snap onto their points and the 300 ms fade starts, so the effect lasts exactly that long.
    /// Reduced, the block fades in and nothing spawns.
    /// </summary>
    /// <remarks>The block has to be laid out. The effect completes once the particles have faded out.</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="duration"/> is 300 ms or less.</exception>
    public static ParticleEffect Assemble(TextBlock textBlock, double? duration = null)
    {
        if (duration <= ParticleFormation.FadeTime)
            throw new ArgumentOutOfRangeException(nameof(duration), duration, "Assemble has to last longer than its 300 ms closing fade.");
        var tokens = Tokens;
        // AddEffect sets it only while it creates the effect, and the closing fade starts later.
        var composition = Engine.Current.Defaults.Composition;
        ParticleEffect effect = null!;
        return effect = TextParticles(textBlock, 1, (points, color, size) =>
        {
            var random = Utils.CreateSeededRandom(0);
            var starts = points.ConvertAll(p => p + ParticleDrift * tokens.Long * (1 + random(0, 1, 9)) + new Vector(random(-1, 1, 9), random(-1, 1, 9)) * tokens.Distance);
            return (scene, finished) =>
            {
                var formation = scene.AddFormation(points, starts, color, size, Show, finished);
                if (duration is { } length)
                    formation.SettleBy(length - ParticleFormation.FadeTime);
                return formation;
            };
        });

        void Show()
        {
            if (effect.Then().IsCompleted)
                return;
            effect.Fade = Presto.Build().Opacity(1).Duration(ParticleFormation.FadeTime).Ease(tokens.Ease).Composition(composition).Animate(textBlock);
        }
    }

    private static ParticleEffect TextParticles(TextBlock block, double end, Func<List<Point>, Color, double, Func<ParticleScene, Action, ParticleFormation>> add)
    {
        if (ParticleTexts.TryGetValue(block, out var running))
            running.Cancel();
        // Reverting a write uncovers the block's own opacity, so one another animation had left has to be written again.
        double? animated = block.IsAnimating(Visual.OpacityProperty) ? block.Opacity : null;
        var tokens = Tokens;
        using var origin = PrestoDiagnostics.Origin("Recipe");
        if (Engine.Current.Defaults.ReducedMotion || ParticleOverlay.For(block) is not { } overlay)
        {
            var fade = Presto.Build().Property("Opacity", end == 0 ? 0 : TweenValue.FromTo(0, end)).Duration(tokens.Short).Ease(tokens.Ease).Animate(block);
            return new ParticleEffect { Fade = fade, Restore = RestoreAnimated };
        }

        var (points, color, size) = FillPoints(block, overlay.Top);
        var formation = add(points, color, size);
        var hide = Presto.Set(block, new() { ["Opacity"] = 0 });
        var effect = overlay.Play(formation);
        effect.End = () => Presto.Set(block, new() { ["Opacity"] = end });
        effect.Restore = () =>
        {
            hide.Revert();
            RestoreAnimated();
        };
        effect.EndWith(block);
        ParticleTexts.AddOrUpdate(block, effect);
        effect.Then().ContinueWith(_ =>
        {
            if (ParticleTexts.TryGetValue(block, out var held) && held == effect)
                ParticleTexts.Remove(block);
        }, TaskContinuationOptions.ExecuteSynchronously);
        return effect;

        void RestoreAnimated()
        {
            if (animated is { } opacity)
                Presto.Set(block, new() { ["Opacity"] = opacity });
        }
    }

    private static bool IsNumber(string? text) => double.TryParse(text, NumberStyles.Any, CultureInfo.CurrentCulture, out _);

    private static bool IsNumeral(string? text) =>
        text is not null && text.Any(char.IsDigit) && text.All(c => char.IsDigit(c) || char.IsWhiteSpace(c) || char.IsPunctuation(c));

    private static Timeline Done()
    {
        // A timeline with no child cannot complete.
        var done = Presto.CreateTimeline().Call(_ => { });
        done.Complete();
        return done;
    }

    private static Point OriginInWindow(TextBlock block) =>
        TopLevel.GetTopLevel(block) is { } top ? block.TranslatePoint(default, top) ?? default : default;

    private readonly record struct LaidOutChar(string Grapheme, Rect Slot, Point InWindow, Geometry? Outline);

    private static LaidOutChar[] LaidOut(TextBlock block, string text, TopLevel top) =>
        TextSplitter.CharRangesOf(text).Select(c =>
        {
            var slot = BlockGlyphs.SlotOf(block, c);
            return new LaidOutChar(text.Substring(c.Start, c.Length), slot, block.TranslatePoint(slot.Position, top)!.Value, BlockGlyphs.OutlineOf(block, c, slot));
        }).ToArray();

    private static Geometry? OutlineOf(TextBlock block, string grapheme)
    {
        var outline = GlyphOutlines.Path(grapheme, block);
        return outline.Length == 0 ? null : GlyphOutlines.Geometry(outline);
    }

    // One particle per fill point, as wide as the spacing on screen so the particles tile the letters.
    private static (List<Point> Points, Color Color, double Size) FillPoints(TextBlock block, TopLevel top)
    {
        var toTop = block.TransformToVisual(top) ?? Matrix.Identity;
        var scale = Math.Sqrt(Math.Abs(toTop.GetDeterminant()));
        var size = Math.Max(2, block.FontSize * scale / 24);
        var split = PieceGhosts.Split(block, TextPieces.Chars);
        var points = new List<Point>();
        for (var i = 0; i < split.Chars.Count; i++)
        {
            if (OutlineOf(block, TextSplitter.GraphemeOf(split.Chars[i])) is not { } outline)
                continue;
            var slot = split.SlotOf(split.Chars[i]).Position;
            foreach (var point in GlyphPoints.Sample(outline, size / scale, GlyphSampling.Fill, i))
                points.Add((slot + point).Transform(toTop));
        }
        split.Revert();
        return (points, (block.Foreground as ISolidColorBrush)?.Color ?? Colors.Black, size);
    }

    // release gives the block back, told whether the morph was reverted: once however it ends or, held, only when it is reverted.
    private static T TrackMorph<T>(TextBlock textBlock, T morph, Action<bool>? release = null, bool hold = false) where T : Timer
    {
        var ended = false;
        Morphs.AddOrUpdate(textBlock, hold ? () => morph.Revert() : Complete);
        textBlock.DetachedFromVisualTree -= CompleteMorph;
        textBlock.DetachedFromVisualTree += CompleteMorph;
        if (!hold)
        {
            // A morph synced into another timeline completes without ending.
            morph.OnComplete = _ => End();
            morph.WhenEnded(End);
            return morph;
        }

        morph._onRevert += Release;
        // Draws the start at once: the sequence a held morph is synced into may reach it much later.
        morph.Init();
        return morph;

        void Complete()
        {
            if (!morph.Completed)
                morph.Complete();
            // From the caller's own OnComplete, the morph has yet to end.
            End();
        }

        void End()
        {
            if (ended)
                return;
            ended = true;
            Morphs.Remove(textBlock);
            release?.Invoke(morph._reverting);
        }

        void Release(Timer timer)
        {
            morph._onRevert -= Release;
            Morphs.Remove(textBlock);
            // Unlinked, so a timeline that still seeks the reverted morph finds nothing to draw.
            Helpers.ForEachChildren(morph, child =>
            {
                child.Revert();
                Helpers.RemoveChild(morph, child);
            }, true);
            release?.Invoke(true);
        }
    }

    // Timed from its creation, not from where it is synced to, a held fade that composed would cut short the other fades of its sequence.
    private static Timeline FadeTimeline(bool hold) =>
        Presto.CreateTimeline(new() { Defaults = hold ? new() { Composition = Composition.Overlap } : null });

    // Held, it hides the block from the opacity it has as the playhead enters, which the sequence it joined has changed since it was made.
    private static Timeline HideTimeline(TextBlock textBlock, double duration, EaseValue ease, bool hold)
    {
        var hide = FadeTimeline(hold).Add(textBlock, b => b.Opacity(from: (FunctionValue)((_, _, _) => textBlock.Opacity), to: 0).Duration(duration).Ease(ease), 0);
        if (hold)
        {
            hide.OnBegin = timer =>
            {
                if (!timer.Backwards)
                    (hide._head as Animation)?.Refresh();
            };
        }
        return hide;
    }

    private static bool IsDetached(TextBlock textBlock) => TopLevel.GetTopLevel(textBlock) is null;

    // A morph on a block already out of the tree would pause before its first frame and never reach the cleanup that unsplits it.
    private static Timeline CompleteIfDetached(TextBlock textBlock, Timeline morph)
    {
        if (IsDetached(textBlock))
            morph.Complete();
        return morph;
    }

    /// <summary>Completes the text effect running on <paramref name="textBlock"/>, or reverts a held one.</summary>
    internal static void CompleteTextMorph(TextBlock textBlock)
    {
        if (Morphs.TryGetValue(textBlock, out var end))
            end();
    }

    private static void CompleteMorph(object? sender, VisualTreeAttachmentEventArgs e) => CompleteTextMorph((TextBlock)sender!);

    private static Timeline Crossfade(TextBlock textBlock, string text, MotionTokens tokens, bool hold = false)
    {
        var opacity = textBlock.Opacity;
        var fade = FadeTimeline(hold)
            .Add(textBlock, b => b.Opacity(to: 0).Duration(tokens.Short))
            .Add(textBlock, b => b.Opacity(from: 0, to: opacity).Duration(tokens.Short));
        return SwapText(textBlock, fade, text, tokens.Short, hold);
    }

    // Held, the swap goes both ways. A text anything else sets is the one it ends on.
    private static Timeline SwapText(TextBlock textBlock, Timeline morph, string? text, double position, bool hold)
    {
        var old = textBlock.Text;
        var fadeIn = morph._tail?._headTween;
        var swapping = false;
        textBlock.PropertyChanged += HandleChanged;
        morph.Call(timeline =>
        {
            swapping = true;
            textBlock.SetCurrentValue(TextBlock.TextProperty, hold && timeline.Backwards ? old : text);
            swapping = false;
        }, position);
        return TrackMorph(textBlock, morph, reverted =>
        {
            textBlock.PropertyChanged -= HandleChanged;
            textBlock.SetCurrentValue(TextBlock.TextProperty, reverted ? old : text);
            // Canceled mid-fade, unless by another animation that took over the opacity.
            if (!reverted && fadeIn is { _isOverlapped: false } && textBlock.Opacity != fadeIn._toNumber)
                fadeIn.Accessor.SetValue(textBlock, fadeIn._toNumber, fadeIn);
        }, hold);

        void HandleChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (swapping || e.Property != TextBlock.TextProperty)
                return;
            old = text = (string?)e.NewValue;
            CompleteTextMorph(textBlock);
        }
    }

    private static OverlayLayer? OverlayOf(TextBlock block)
    {
        var layer = OverlayLayers.Of(block);
        // A layer made just now has no width yet, which a right-to-left window mirrors its points about.
        if (layer is { IsArrangeValid: false })
            layer.UpdateLayout();
        return layer;
    }

    private static (Canvas Host, Dictionary<int, Image> Ghosts) Ghosts(TextBlock block, TextSplitter split, IEnumerable<int> indices, Canvas? layer)
    {
        var host = new Canvas { IsHitTestVisible = false, FlowDirection = FlowDirection.LeftToRight };
        var ghosts = new Dictionary<int, Image>();
        // Straight from the block, TranslatePoint is wrong where either side is mirrored or scaled.
        if (TopLevel.GetTopLevel(block) is not { } top || layer is null || top.TranslatePoint(OriginInWindow(block), layer) is not { } at)
            return (host, ghosts);
        foreach (var i in indices)
        {
            var ghost = ghosts[i] = Presence.Snapshot(split.Chars[i], top.RenderScaling);
            var slot = split.SlotOf(split.Chars[i]);
            Canvas.SetLeft(ghost, slot.X);
            Canvas.SetTop(ghost, slot.Y);
            host.Children.Add(ghost);
        }
        if (layer is AdornerLayer)
        {
            // A rounded slot is off by up to half a pixel, which a scaled block magnifies.
            host.UseLayoutRounding = false;
            // The block clips to its bounds, which the pieces fly out of.
            AdornerLayer.SetIsClipEnabled(host, false);
            AdornerLayer.SetAdornedElement(host, block);
        }
        else
        {
            Canvas.SetLeft(host, at.X);
            Canvas.SetTop(host, at.Y);
        }
        layer.Children.Add(host);
        return (host, ghosts);
    }

    private static bool DropGhost(Canvas host, Dictionary<int, Image> ghosts, int index)
    {
        if (!ghosts.Remove(index, out var ghost))
            return false;
        host.Children.Remove(ghost);
        ((Bitmap)ghost.Source!).Dispose();
        return true;
    }

    private static void Dismiss(Canvas host, Dictionary<int, Image> ghosts)
    {
        (host.Parent as Panel)?.Children.Remove(host);
        foreach (var ghost in ghosts.Values)
            ((Bitmap)ghost.Source!).Dispose();
    }

    // Each shard turns about its own center.
    private static List<Path> Shards(Canvas host, Geometry outline, Point at, IBrush? fill, int count, int seed)
    {
        var shards = new List<Path>();
        foreach (var shard in GlyphShards.Of(outline, count, seed))
        {
            var path = new Path { Data = shard, Fill = fill, RenderTransformOrigin = new RelativePoint(shard.Bounds.Center, RelativeUnit.Absolute) };
            Canvas.SetLeft(path, at.X);
            Canvas.SetTop(path, at.Y);
            host.Children.Add(path);
            shards.Add(path);
        }
        return shards;
    }

    // However the timeline ends, it unsplits the block and dismisses the ghosts.
    private static (Timeline Morph, TextSplitter After, Vector Shift) Retext(TextBlock textBlock, string text, Point oldOrigin, bool outlines, Canvas host, Dictionary<int, Image> ghosts)
    {
        var old = textBlock.Text;
        textBlock.SetCurrentValue(TextBlock.TextProperty, text);
        textBlock.UpdateLayout();
        var shift = (Vector)(TopLevel.GetTopLevel(textBlock)?.TranslatePoint(oldOrigin, textBlock) ?? default);
        // A re-split detaches the pieces the morph plays on, which pauses it, so the width cannot change until it ends.
        var hold = textBlock.SetValue(Layoutable.WidthProperty, textBlock.Bounds.Width, BindingPriority.Animation);
        var after = PrestoAvalonia.SplitText(textBlock, new() { Words = null, Chars = new(), Outlines = outlines });
        var morph = TrackMorph(textBlock, Presto.CreateTimeline(), reverted =>
        {
            after.Revert();
            hold?.Dispose();
            Dismiss(host, ghosts);
            // Any other text was set by something else meanwhile.
            if (reverted && textBlock.Text == text)
                textBlock.SetCurrentValue(TextBlock.TextProperty, old);
        });
        return (morph, after, shift);
    }

    private static void MorphOutlines(Timeline morph, List<(Path Piece, Geometry From, Vector Offset)> pairs, MotionTokens tokens)
    {
        if (pairs.Count == 0)
            return;
        var shapes = new ChainedFunctionValue[pairs.Count];
        for (var i = 0; i < pairs.Count; i++)
        {
            shapes[i] = PrestoAvalonia.MorphTo(pairs[i].Piece.Data!);
            pairs[i].Piece.Data = pairs[i].From;
        }
        morph.Add(pairs.ConvertAll(p => p.Piece), b => b
            .X(from: (FunctionValue)((_, i, _) => pairs[i].Offset.X), to: 0)
            .Y(from: (FunctionValue)((_, i, _) => pairs[i].Offset.Y), to: 0)
            .Property("Data", (ChainedFunctionValue)((target, i, total, previous) => shapes[i](target, i, total, previous)))
            .Duration(tokens.Long).Ease(tokens.Ease), 0);
    }
}
