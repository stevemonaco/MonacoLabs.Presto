using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto.Prebuilt;

/// <summary>
/// Particle recipes: emitters drawn on the render thread into one overlay canvas per window, laid over
/// <c>anchor</c>, each returning a <see cref="ParticleEffect"/>.
/// </summary>
/// <remarks>
/// While <see cref="PrestoDefaults.ReducedMotion"/> is set they emit nothing and play <c>reduced</c> on the anchor instead,
/// by default <see cref="Recipes.Pulse"/>, which reduced motion turns into an opacity blink; the effect is then already
/// complete, even for an anchor outside a window. Otherwise an anchor outside a window emits and plays nothing.
/// </remarks>
public static class Particles
{
    private const double BurstDrag = 6;

    private static readonly PrestoColor[] s_accents =
        [new(0xF4, 0x3F, 0x5E), new(0xF5, 0x9E, 0x0B), new(0x10, 0xB9, 0x81), new(0x3B, 0x82, 0xF6), new(0x8B, 0x5C, 0xF6), new(0xEC, 0x48, 0x99)];

    /// <summary>
    /// Launches <paramref name="count"/> fluttering, spinning rectangles and streaks in <paramref name="colors"/> (default an
    /// accent palette) upward from <paramref name="anchor"/>'s center, or from along the window's <paramref name="from"/> edge,
    /// and lets gravity bring them down.
    /// </summary>
    public static ParticleEffect Confetti(Control anchor, int count = 120, IReadOnlyList<Color>? colors = null, Edge? from = null, AnimationBuilder? reduced = null)
    {
        if (Overlay(anchor, reduced, out var none) is not { } overlay) return none;
        var window = overlay.Top.Bounds.Size;
        var (origin, area, angle) = from switch
        {
            Edge.Left => (new Point(0, window.Height / 2), (0d, window.Height), -45d),
            Edge.Top => (new Point(window.Width / 2, 0), (window.Width, 0d), 90d),
            Edge.Right => (new Point(window.Width, window.Height / 2), (0d, window.Height), -135d),
            Edge.Bottom => (new Point(window.Width / 2, window.Height), (window.Width, 0d), -90d),
            _ => (Center(anchor, overlay.Top), default, -90d),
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
        return overlay.Play([(pieces, origin), (streaks, origin)]);
    }

    /// <summary>
    /// Twinkles <paramref name="rate"/> small circles a second in <paramref name="color"/> (default gold) over
    /// <paramref name="anchor"/>'s bounds until <see cref="ParticleEffect.Stop"/>, each drifting a little and fading quickly.
    /// </summary>
    public static ParticleEffect Sparkles(Control anchor, double rate = 30, Color? color = null, AnimationBuilder? reduced = null)
    {
        if (Overlay(anchor, reduced, out var none) is not { } overlay) return none;
        var tokens = Recipes.Tokens;
        var sparkles = new EmitterParams
        {
            Rate = rate,
            Lifetime = (tokens.Medium, tokens.Long),
            Speed = (0.005, 0.03),
            Spread = 180,
            Size = new(5, 1, tokens.Ease),
            Opacity = new(1, 0, tokens.Ease),
            Colors = [(color ?? Colors.Gold).ToPresto()],
            Area = (anchor.Bounds.Width, anchor.Bounds.Height),
        };
        return overlay.Play([(sparkles, Center(anchor, overlay.Top))]);
    }

    /// <summary>
    /// Bursts <paramref name="count"/> circles in <paramref name="color"/> (default the first accent) out of
    /// <paramref name="anchor"/>'s edge in a ring that slows and fades, as for a press or a like, each travelling about
    /// <paramref name="distance"/> DIPs (default 58) beyond the edge.
    /// </summary>
    public static ParticleEffect Burst(Control anchor, int count = 24, Color? color = null, AnimationBuilder? reduced = null, double? distance = null)
    {
        // Before the overlay is made: one made for no spark would never be removed.
        if (count <= 0 && !Engine.Current.Defaults.ReducedMotion) return new ParticleEffect();
        if (Overlay(anchor, reduced, out var none) is not { } overlay) return none;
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
        var toTop = anchor.TransformToVisual(overlay.Top) ?? Matrix.Identity;
        var (halfWidth, halfHeight) = (anchor.Bounds.Width / 2, anchor.Bounds.Height / 2);
        var center = new Point(halfWidth, halfHeight).Transform(toTop);
        var sparks = new (EmitterParams, Point)[count];
        for (var i = 0; i < count; i++)
        {
            var angle = 2 * Math.PI * i / count;
            var (cos, sin) = (Math.Cos(angle), Math.Sin(angle));
            var reach = Math.Min(halfWidth / Math.Max(Math.Abs(cos), 1e-9), halfHeight / Math.Max(Math.Abs(sin), 1e-9));
            var edge = new Point(halfWidth + cos * reach, halfHeight + sin * reach).Transform(toTop);
            Vector outward = edge - center;
            var aim = outward.Length > 1e-6 ? Math.Atan2(outward.Y, outward.X) : angle;
            sparks[i] = (spark with { Angle = Utils.RadToDeg(aim) }, edge);
        }
        return overlay.Play(sparks);
    }

    // Null when nothing is emitted, with the effect to return instead.
    private static ParticleOverlay? Overlay(Control anchor, AnimationBuilder? reduced, out ParticleEffect none)
    {
        none = new ParticleEffect();
        if (!Engine.Current.Defaults.ReducedMotion) return ParticleOverlay.For(anchor);
        none = new ParticleEffect { Fade = (reduced ?? Recipes.Pulse()).Animate(anchor) };
        return null;
    }

    private static Point Center(Control anchor, TopLevel top) =>
        anchor.TranslatePoint(new Point(anchor.Bounds.Width / 2, anchor.Bounds.Height / 2), top) ?? default;
}
