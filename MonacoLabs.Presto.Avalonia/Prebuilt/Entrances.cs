namespace MonacoLabs.Presto.Prebuilt;

/// <summary>
/// Entrance recipes. Each states only where the element starts, so it lands on the element's own resting values, and
/// each becomes a <see cref="MotionTokens.Short"/> fade while <see cref="PrestoDefaults.ReducedMotion"/> is set.
/// </summary>
/// <remarks>
/// Arguments left null come from <see cref="Recipes.Tokens"/>, read when the recipe is called: the duration is
/// <see cref="MotionTokens.Medium"/> and the ease <see cref="MotionTokens.Ease"/>. <c>stagger</c> delays each element of a
/// batch by <see cref="MotionTokens.StaggerStep"/> more than the one before, starting at <c>delay</c>. All but
/// <see cref="BlurIn"/>, <see cref="FlipIn"/>, <see cref="DepthIn"/> and <see cref="Develop"/> can run through <see cref="PrestoAvalonia.AnimateOnCompositor(object?, AnimationBuilder)"/>.
/// </remarks>
public static class Entrances
{
    /// <summary>Fades in from transparent.</summary>
    public static AnimationBuilder Fade(double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Enter(duration, delay, ease, stagger);

    /// <summary>Fades in while rising <paramref name="distance"/> DIPs (default <see cref="MotionTokens.Distance"/>).</summary>
    public static AnimationBuilder FadeUp(double? distance = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Enter(duration, delay, ease, stagger).Y(from: distance ?? Recipes.Tokens.Distance);

    /// <summary>Fades in while dropping <paramref name="distance"/> DIPs (default <see cref="MotionTokens.Distance"/>).</summary>
    public static AnimationBuilder FadeDown(double? distance = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Enter(duration, delay, ease, stagger).Y(from: -(distance ?? Recipes.Tokens.Distance));

    /// <summary>Fades in while moving <paramref name="distance"/> DIPs to the left (default <see cref="MotionTokens.Distance"/>).</summary>
    public static AnimationBuilder FadeLeft(double? distance = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Enter(duration, delay, ease, stagger).X(from: distance ?? Recipes.Tokens.Distance);

    /// <summary>Fades in while moving <paramref name="distance"/> DIPs to the right (default <see cref="MotionTokens.Distance"/>).</summary>
    public static AnimationBuilder FadeRight(double? distance = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Enter(duration, delay, ease, stagger).X(from: -(distance ?? Recipes.Tokens.Distance));

    /// <summary>Fades in while growing from <paramref name="scale"/> (default <see cref="MotionTokens.Scale"/>).</summary>
    public static AnimationBuilder ScaleIn(double? scale = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Enter(duration, delay, ease, stagger).Scale(from: scale ?? Recipes.Tokens.Scale);

    /// <summary>Grows from <paramref name="scale"/> (default <see cref="MotionTokens.Scale"/>) with <see cref="MotionTokens.EmphasizedEase"/>, which overshoots in the standard tokens.</summary>
    public static AnimationBuilder PopIn(double? scale = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Enter(duration, delay, ease ?? Recipes.Tokens.EmphasizedEase, stagger).Scale(from: scale ?? Recipes.Tokens.Scale);

    /// <summary>Fades in while sharpening from a blur of <paramref name="radius"/> (default <see cref="MotionTokens.BlurRadius"/>). UI thread only: the compositor cannot blur.</summary>
    public static AnimationBuilder BlurIn(double? radius = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Enter(duration, delay, ease, stagger).Blur(from: radius ?? Recipes.Tokens.BlurRadius);

    /// <summary>Fades in while sliding in from <paramref name="edge"/>, from four times <see cref="MotionTokens.Distance"/> away unless <paramref name="distance"/> is given.</summary>
    public static AnimationBuilder SlideIn(Edge edge, double? distance = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false)
    {
        var (property, offset) = Recipes.Offset(edge, distance ?? Recipes.Tokens.Distance * 4);
        return Enter(duration, delay, ease, stagger).Property(property, from: offset);
    }

    /// <summary>
    /// Fades in while unfolding from <paramref name="edge"/>, which stays still whatever the element's <see cref="Avalonia.Visual.RenderTransformOrigin"/>,
    /// in step with <see cref="Layouts.Reflow"/>. It measures the element as its animation is created, which <see cref="Presence"/> waits for layout to do.
    /// </summary>
    public static AnimationBuilder Fold(Edge edge = Edge.Top, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false)
    {
        var (scale, offset, distance) = FoldOffset.For(edge);
        return Enter(duration, delay, ease, stagger).Property(scale, from: 0).Property(offset, from: distance);
    }

    /// <summary>
    /// Fades in while swinging about its horizontal axis from <paramref name="angle"/> degrees, in perspective, with
    /// <see cref="MotionTokens.EmphasizedEase"/>. UI thread only: the compositor has no 3D rotation.
    /// </summary>
    public static AnimationBuilder FlipIn(double angle = 90, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Enter(duration, delay, ease ?? Recipes.Tokens.EmphasizedEase, stagger).RotateX(from: angle)
            .Perspective(Recipes.FlipPerspective, from: Recipes.FlipPerspective);

    /// <summary>
    /// Gathers each element in from where <see cref="Exits.Scatter"/> with the same arguments sends it: a random <c>X</c>/<c>Y</c>
    /// offset within <paramref name="distance"/> (default four times <see cref="MotionTokens.Distance"/>), spun within
    /// ±<paramref name="spin"/> degrees (default 180), at <c>Scale</c> 0.6, with <see cref="MotionTokens.EmphasizedEase"/>, fading in
    /// over the whole flight with <see cref="MotionTokens.Ease"/>.
    /// </summary>
    public static AnimationBuilder Gather(double? distance = null, double? spin = null, int? seed = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false)
    {
        var (x, y, rotate) = Recipes.ScatterOffsets(distance, spin, seed);
        return Enter(duration, delay, ease ?? Recipes.Tokens.EmphasizedEase, stagger).X(from: x).Y(from: y).Rotate(from: rotate).Scale(from: 0.6)
            .Opacity(from: 0, ease: Recipes.Tokens.Ease);
    }

    /// <summary>
    /// Develops a <see cref="Controls.PrestoImageBase"/> like a photograph over <see cref="MotionTokens.Long"/>: fades in while settling
    /// from <see cref="Controls.PrestoImageBase.Sepia"/> 0.8, <see cref="Controls.PrestoImageBase.Brightness"/> 1.6 and a blur of
    /// <see cref="MotionTokens.BlurRadius"/>. UI thread only: the compositor cannot filter or blur.
    /// </summary>
    public static AnimationBuilder Develop(double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Enter(duration ?? Recipes.Tokens.Long, delay, ease, stagger)
            .Sepia(from: 0.8).Brightness(from: 1.6).Blur(from: Recipes.Tokens.BlurRadius);

    /// <summary>
    /// Fades a <see cref="Parallax"/> scene's layer in while it settles as if the camera were coming to rest: from its
    /// <see cref="Parallax.DepthProperty"/> times <paramref name="distance"/> DIPs lower (default <see cref="MotionTokens.Distance"/>), so a
    /// far one drops in from above, and enlarged to <paramref name="scale"/> for each unit of depth either way (default as far above 1 as
    /// <see cref="MotionTokens.Scale"/> is below). An element at depth 0 only fades. It adds to the scene's own movement, which goes on
    /// during and after it. UI thread only: the compositor cannot move a layer's camera.
    /// </summary>
    public static AnimationBuilder DepthIn(double? distance = null, double? scale = null, double? duration = null, double? delay = null, EaseValue? ease = null, bool stagger = false) =>
        Enter(duration, delay, ease, stagger)
            .Property(Parallax.SettleYProperty, from: distance ?? Recipes.Tokens.Distance)
            .Property(Parallax.SettleScaleProperty, from: (scale ?? 2 - Recipes.Tokens.Scale) - 1);

    private static AnimationBuilder Enter(double? duration, double? delay, EaseValue? ease, bool stagger)
    {
        var tokens = Recipes.Tokens;
        return Recipes.Start(tokens, duration ?? tokens.Medium, delay, ease ?? tokens.Ease, stagger)
            .Opacity(from: 0)
            .WhenReduced(reduced => reduced.Opacity(from: 0).Duration(tokens.Short));
    }
}
