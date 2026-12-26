using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto.Prebuilt;

/// <summary>
/// Particle recipes: emitters drawn on the render thread, each returning a <see cref="ParticleEffect"/>. They launch from
/// <c>anchor</c> into one overlay canvas per window, or into the <see cref="CompositorCanvas"/> given as <c>into</c>; the
/// overloads taking a <see cref="Rect"/> launch from that area of a canvas, in its own coordinates.
/// </summary>
/// <remarks>
/// The anchor's place is read once, and the effect ends, its particles cleared, when the anchor leaves the visual tree or is
/// hidden, itself or by an ancestor. For one that should outlive a control, use a parent that stays, or a <see cref="Rect"/>.
/// <para>
/// While <see cref="PrestoDefaults.ReducedMotion"/> is set they emit nothing and play <c>reduced</c> on the anchor instead,
/// by default <see cref="Recipes.Pulse"/>, which reduced motion turns into an opacity blink; the effect is then already
/// complete, even for an anchor outside a window; the <see cref="Rect"/> overloads, with no anchor, play nothing. Otherwise an
/// anchor outside a window, or in another one than <c>into</c>, emits and plays nothing. A canvas is used as
/// <see cref="CompositorCanvasExtensions.Emit(CompositorCanvas, EmitterParams, Point, ParticleEffect?)"/> uses it.
/// </para>
/// </remarks>
public static class Particles
{
    private const double BurstDrag = 6;

    private static readonly PrestoColor[] s_accents =
        [new(0xF4, 0x3F, 0x5E), new(0xF5, 0x9E, 0x0B), new(0x10, 0xB9, 0x81), new(0x3B, 0x82, 0xF6), new(0x8B, 0x5C, 0xF6), new(0xEC, 0x48, 0x99)];

    /// <summary>
    /// Launches <paramref name="count"/> fluttering, spinning rectangles and streaks in <paramref name="colors"/> (default an
    /// accent palette) upward from <paramref name="anchor"/>'s center, or from along the <paramref name="from"/> edge of the window
    /// or of <paramref name="into"/>, and lets gravity bring them down.
    /// </summary>
    public static ParticleEffect Confetti(Control anchor, int count = 120, IReadOnlyList<Color>? colors = null, Edge? from = null, AnimationBuilder? reduced = null, CompositorCanvas? into = null) =>
        At(anchor, reduced, into, out var none) is { } stage ? Confetti(stage, count, colors, from) : none;

    /// <summary>
    /// Launches confetti as from an anchor, from the center of <paramref name="area"/> or from along
    /// <paramref name="canvas"/>'s <paramref name="from"/> edge.
    /// </summary>
    public static ParticleEffect Confetti(CompositorCanvas canvas, Rect area, int count = 120, IReadOnlyList<Color>? colors = null, Edge? from = null) =>
        At(canvas, area) is { } stage ? Confetti(stage, count, colors, from) : new ParticleEffect();

    private static ParticleEffect Confetti(Stage stage, int count, IReadOnlyList<Color>? colors, Edge? from)
    {
        var (width, height) = stage.Size;
        var (origin, area, angle) = from switch
        {
            Edge.Left => (new Point(0, height / 2), (0d, height), -45d),
            Edge.Top => (new Point(width / 2, 0), (width, 0d), 90d),
            Edge.Right => (new Point(width, height / 2), (0d, height), -135d),
            Edge.Bottom => (new Point(width / 2, height), (width, 0d), -90d),
            _ => (stage.Bounds.Center.Transform(stage.Transform), default, -90d),
        };
        var pieces = new EmitterParams
        {
            Burst = count - (count / 4),
            Lifetime = (1800, 2600),
            Speed = (0.5, 1.1),
            Angle = angle,
            Spread = from is null ? 35 : 20,
            Gravity = 0.0012,
            Drag = 1.5,
            Spin = (-0.4, 0.4),
            Size = new(8, 8),
            Opacity = new(1, 0, Eases.In(4)),
            Colors = colors?.Select(ColorExtensions.ToPresto).ToArray() ?? s_accents,
            Flutter = 2,
            Area = area,
            Shape = ParticleShape.Rect,
        };
        var streaks = pieces with { Burst = count / 4, Size = new(3, 3), Spin = default, Flutter = 0, Shape = ParticleShape.Streak };
        return stage.Emit([(pieces, origin), (streaks, origin)]);
    }

    /// <summary>
    /// Twinkles <paramref name="rate"/> small circles a second in <paramref name="color"/> (default gold) over
    /// <paramref name="anchor"/>'s bounds until <see cref="ParticleEffect.Stop"/>, each drifting a little and fading quickly. They also
    /// stop once <see cref="PrestoDefaults.ReducedMotion"/> is set, and do not start again when it clears.
    /// </summary>
    public static ParticleEffect Sparkles(Control anchor, double rate = 30, Color? color = null, AnimationBuilder? reduced = null, CompositorCanvas? into = null) =>
        At(anchor, reduced, into, out var none) is { } stage ? Sparkles(stage, rate, color) : none;

    /// <summary>
    /// Twinkles as over an anchor, over <paramref name="area"/> of <paramref name="canvas"/>, until <see cref="ParticleEffect.Stop"/>
    /// or until <see cref="PrestoDefaults.ReducedMotion"/> is set.
    /// </summary>
    public static ParticleEffect Sparkles(CompositorCanvas canvas, Rect area, double rate = 30, Color? color = null) =>
        At(canvas, area) is { } stage ? Sparkles(stage, rate, color) : new ParticleEffect();

    private static ParticleEffect Sparkles(Stage stage, double rate, Color? color)
    {
        var tokens = Recipes.Tokens;
        var area = stage.Bounds.TransformToAABB(stage.Transform);
        var sparkles = new EmitterParams
        {
            Rate = rate,
            Lifetime = (tokens.Medium, tokens.Long),
            Speed = (0.005, 0.03),
            Spread = 180,
            Size = new(5, 1, tokens.Ease),
            Opacity = new(1, 0, tokens.Ease),
            Colors = [(color ?? Colors.Gold).ToPresto()],
            Area = (area.Width, area.Height),
        };
        return stage.Emit([(sparkles, area.Center)]).StopWhenReduced();
    }

    /// <summary>
    /// Bursts <paramref name="count"/> circles in <paramref name="color"/> (default the first accent) out of
    /// <paramref name="anchor"/>'s edge in a ring that slows and fades, as for a press or a like, each travelling about
    /// <paramref name="distance"/> DIPs (default 58) beyond the edge.
    /// </summary>
    public static ParticleEffect Burst(Control anchor, int count = 24, Color? color = null, AnimationBuilder? reduced = null, double? distance = null, CompositorCanvas? into = null)
    {
        // Before the overlay is made: one made for no spark would never be removed.
        if (count <= 0 && !Engine.Current.Defaults.ReducedMotion)
            return new ParticleEffect();
        return At(anchor, reduced, into, out var none) is { } stage ? Burst(stage, count, color, distance) : none;
    }

    /// <summary>
    /// Bursts circles as from an anchor, out of the edge of <paramref name="area"/> of <paramref name="canvas"/>; an area
    /// with no size is a point, which they leave in a ring.
    /// </summary>
    public static ParticleEffect Burst(CompositorCanvas canvas, Rect area, int count = 24, Color? color = null, double? distance = null) =>
        count > 0 && At(canvas, area) is { } stage ? Burst(stage, count, color, distance) : new ParticleEffect();

    private static ParticleEffect Burst(Stage stage, int count, Color? color, double? distance)
    {
        var tokens = Recipes.Tokens;
        // Slowed by drag k (per second), a speed v covers v · 1000 / k · (1 − e^(−k·t / 1000)) in t ms.
        var lifetime = (tokens.Medium + tokens.Long) / 2;
        var speed = (distance ?? 58) * BurstDrag / 1000 / (1 - Math.Exp(-BurstDrag * lifetime / 1000));
        var spark = new EmitterParams
        {
            Burst = 1,
            Lifetime = (tokens.Medium, tokens.Long),
            Speed = (0.93 * speed, 1.07 * speed),
            Spread = 180d / count,
            Drag = BurstDrag,
            Size = new(6, 2, tokens.Ease),
            Opacity = new(1, 0, tokens.Ease),
            Colors = [color?.ToPresto() ?? s_accents[0]],
        };
        var (halfWidth, halfHeight) = (stage.Bounds.Width / 2, stage.Bounds.Height / 2);
        var center = stage.Bounds.Center.Transform(stage.Transform);
        var sparks = new (EmitterParams, Point)[count];
        for (var i = 0; i < count; i++)
        {
            var angle = 2 * Math.PI * i / count;
            var (cos, sin) = (Math.Cos(angle), Math.Sin(angle));
            var reach = Math.Min(halfWidth / Math.Max(Math.Abs(cos), 1e-9), halfHeight / Math.Max(Math.Abs(sin), 1e-9));
            var edge = (stage.Bounds.Center + new Point(cos * reach, sin * reach)).Transform(stage.Transform);
            Vector outward = edge - center;
            var aim = outward.Length > 1e-6 ? Math.Atan2(outward.Y, outward.X) : angle;
            sparks[i] = (spark with { Angle = Utils.RadToDeg(aim) }, edge);
        }
        return stage.Emit(sparks);
    }

    // Null when nothing is emitted, with the effect to return instead.
    private static Stage? At(Control anchor, AnimationBuilder? reduced, CompositorCanvas? into, out ParticleEffect none)
    {
        none = new ParticleEffect();
        if (Engine.Current.Defaults.ReducedMotion)
        {
            none = new ParticleEffect { Fade = (reduced ?? Recipes.Pulse()).Animate(anchor) };
            return null;
        }
        var bounds = new Rect(anchor.Bounds.Size);
        if (into is not null)
        {
            return TopLevel.GetTopLevel(anchor) is not null && anchor.TransformToVisual(into) is { } toCanvas
                ? new Stage(bounds, toCanvas, into.Bounds.Size, emitters => into.Emit(emitters).EndWith(anchor))
                : null;
        }
        return ParticleOverlay.For(anchor) is { } overlay
            ? new Stage(bounds, anchor.TransformToVisual(overlay.Top) ?? Matrix.Identity, overlay.Top.Bounds.Size, emitters => overlay.Play(emitters).EndWith(anchor))
            : null;
    }

    private static Stage? At(CompositorCanvas canvas, Rect area) =>
        Engine.Current.Defaults.ReducedMotion ? null : new Stage(area, Matrix.Identity, canvas.Bounds.Size, emitters => canvas.Emit(emitters));

    private readonly record struct Stage(Rect Bounds, Matrix Transform, Size Size, Func<IReadOnlyList<(EmitterParams Params, Point Origin)>, ParticleEffect> Emit);
}
