using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace MonacoLabs.Presto.Prebuilt;

/// <summary>
/// Page transition recipes, each a new <see cref="PrestoPageTransition"/> for a host's <c>PageTransition</c>. All but
/// <see cref="PageBloom"/> animate transforms, opacity and the scrim only, so they play on the render thread, and each side becomes a
/// <see cref="MotionTokens.Short"/> crossfade while <see cref="PrestoDefaults.ReducedMotion"/> is set.
/// </summary>
/// <remarks>
/// A duration left null is <see cref="MotionTokens.PageDuration"/> and an ease left null <see cref="MotionTokens.PageEase"/>, read from
/// <see cref="Recipes.Tokens"/> when the recipe is called; <see cref="PageFade"/> and <see cref="PageBloom"/> state their own. Travel,
/// scale and the scrim take the ease over the whole duration. <see cref="PageFadeThrough"/> and <see cref="PageSharedAxis"/> fade
/// linearly, the outgoing page over the first 30% and the incoming one over the rest, so two pages are never readable at once.
/// Going back, a recipe with a direction plays the same pair mirrored, and the others the same pair. Full-size travel is measured
/// from the host's visual parent when the transition starts; a sliding host needs <c>ClipToBounds</c>.
/// </remarks>
public static class Pages
{
    private const double BloomSwap = 0.65;
    private const double FadeSplit = 0.3;

    private static readonly ConditionalWeakTable<TopLevel, StrongBox<Point>> s_presses = new();
    private static readonly ConditionalWeakTable<Panel, Animation> s_rises = new();
    private static bool s_tracking;

    /// <summary>
    /// Crossfades the two pages over <paramref name="duration"/> (default <see cref="MotionTokens.Short"/>), linearly unless
    /// <paramref name="ease"/> is given: for pictures, or pages that share a layout.
    /// </summary>
    public static PrestoPageTransition PageFade(double? duration = null, EaseValue? ease = null)
    {
        var tokens = Recipes.Tokens;
        var ms = duration ?? tokens.Short;
        var enter = Side(tokens, ms, ease ?? Eases.None, enter: true).Opacity(from: 0);
        var exit = Side(tokens, ms, ease ?? Eases.None, enter: false).Opacity(0);
        return new() { Enter = enter, Exit = exit, BackEnter = enter, BackExit = exit };
    }

    /// <summary>
    /// Material fade-through, for peers with no order: the outgoing page fades out in the first 30% of <paramref name="duration"/>,
    /// then the incoming one fades in while it grows from 0.92 on <paramref name="ease"/>.
    /// </summary>
    public static PrestoPageTransition PageFadeThrough(double? duration = null, EaseValue? ease = null)
    {
        var tokens = Recipes.Tokens;
        var ms = duration ?? tokens.PageDuration;
        var exit = Side(tokens, ms * FadeSplit, Eases.None, enter: false).Opacity(0);
        var enter = Side(tokens, ms * (1 - FadeSplit), ease ?? tokens.PageEase, enter: true)
            .Delay(ms * FadeSplit).Opacity(from: 0, ease: Eases.None).Scale(from: 0.92);
        return new() { Enter = enter, Exit = exit, BackEnter = enter, BackExit = exit };
    }

    /// <summary>
    /// Material shared axis, for peers in an order: both pages move as one for the whole <paramref name="duration"/> on
    /// <paramref name="ease"/> while the outgoing one fades out and then the incoming one in. Along <see cref="PageAxis.X"/> or
    /// <see cref="PageAxis.Y"/> the incoming page arrives from <paramref name="distance"/> DIPs (default <see cref="MotionTokens.Distance"/>)
    /// ahead and the outgoing one leaves as far behind; along <see cref="PageAxis.Z"/> the incoming page grows from
    /// <see cref="MotionTokens.Scale"/> and the outgoing one as much past full size, and <paramref name="distance"/> is unused.
    /// Going back, both move the other way.
    /// </summary>
    public static PrestoPageTransition PageSharedAxis(PageAxis axis, double? distance = null, double? duration = null, EaseValue? ease = null)
    {
        var tokens = Recipes.Tokens;
        var ms = duration ?? tokens.PageDuration;
        var curve = ease ?? tokens.PageEase;
        return Mirrored(sign =>
        {
            var enter = Side(tokens, ms, curve, enter: true).Opacity(from: 0, delay: ms * FadeSplit, duration: ms * (1 - FadeSplit), ease: Eases.None);
            var exit = Side(tokens, ms, curve, enter: false).Opacity(0, duration: ms * FadeSplit, ease: Eases.None);
            var d = sign * (distance ?? tokens.Distance);
            var grown = sign * (1 - tokens.Scale);
            switch (axis)
            {
                case PageAxis.X:
                    enter.X(from: d);
                    exit.X(-d);
                    break;
                case PageAxis.Y:
                    enter.Y(from: d);
                    exit.Y(-d);
                    break;
                default:
                    enter.Scale(from: 1 - grown);
                    exit.Scale(1 + grown);
                    break;
            }
            return (enter, exit);
        });
    }

    /// <summary>
    /// A continuous strip: both pages slide the full width or height of the host, the incoming one in from <paramref name="edge"/> and
    /// the outgoing one out the opposite side. Going back, the incoming page arrives from the opposite edge.
    /// </summary>
    public static PrestoPageTransition PageSlide(Edge edge, double? duration = null, EaseValue? ease = null)
    {
        var tokens = Recipes.Tokens;
        var ms = duration ?? tokens.PageDuration;
        var curve = ease ?? tokens.PageEase;
        var property = Recipes.Offset(edge, 0).Property;
        return Mirrored(sign => (
            Side(tokens, ms, curve, enter: true).Property(property, from: Across(edge, sign)),
            Side(tokens, ms, curve, enter: false).Property(property, Across(edge, -sign))));
    }

    /// <summary>
    /// iOS push, for parent to child: the incoming page slides over from <paramref name="edge"/> while the outgoing one moves a third
    /// of the way out the opposite side under a scrim of 0.2. Going back, the outgoing page slides away towards
    /// <paramref name="edge"/> and uncovers the incoming one.
    /// </summary>
    public static PrestoPageTransition PagePush(Edge edge, double? duration = null, EaseValue? ease = null) =>
        Cover(edge, -1 / 3d, 0.2, duration, ease);

    /// <summary>
    /// For a modal task: the incoming page slides over from <paramref name="edge"/> while the outgoing one stays in place under a
    /// scrim of 0.32. Going back, or dismissing a modal, the outgoing page slides away towards <paramref name="edge"/>.
    /// </summary>
    public static PrestoPageTransition PageCover(Edge edge = Edge.Bottom, double? duration = null, EaseValue? ease = null) =>
        Cover(edge, 0, 0.32, duration, ease);

    /// <summary>
    /// Blooms the incoming page over the outgoing one in a <see cref="Reveals.CircularReveal(RelativePoint?, double?, double?, EaseValue?)"/>
    /// from the pointer press that led to the navigation, or from the page's center when a key was pressed since, over
    /// <see cref="MotionTokens.Long"/>. At 65% the children of the incoming page's first <see cref="Panel"/> rise in from
    /// the center out. Both directions bloom.
    /// </summary>
    /// <remarks>
    /// An outgoing page still partly revealed, because its bloom was interrupted, finishes its circle over
    /// <see cref="MotionTokens.Short"/> under the new one, so blooms never stack. Reduced, the incoming page fades in
    /// over <see cref="MotionTokens.Short"/>, its children do not move and the outgoing circle finishes at once.
    /// </remarks>
    public static PrestoPageTransition PageBloom()
    {
        TrackPresses();
        var tokens = Recipes.Tokens;
        var bloom = Reveals.Circle((FunctionValue)((target, _, _) => TweenValue.Of(BloomOrigin((Visual)target))), null, null, Eases.InOutQuart)
            .OnBegin(timer => Bloomed((Visual)((Animation)timer).Targets[0], tokens));
        var finish = Presto.Build().ClipCircle(1).Duration(tokens.Short).Ease(tokens.Ease).WhenReduced(reduced => reduced.ClipCircle(1).Duration(0));
        return new() { Enter = bloom, Exit = finish, BackEnter = bloom, BackExit = finish, Stacking = PageStacking.IncomingAbove };
    }

    private static void TrackPresses()
    {
        if (s_tracking)
            return;
        s_tracking = true;
        InputElement.PointerPressedEvent.AddClassHandler<TopLevel>(
            (top, e) => s_presses.AddOrUpdate(top, new StrongBox<Point>(e.GetPosition(top))), RoutingStrategies.Tunnel, handledEventsToo: true);
        InputElement.KeyDownEvent.AddClassHandler<TopLevel>((top, _) => s_presses.Remove(top), RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private static RelativePoint BloomOrigin(Visual host) =>
        TopLevel.GetTopLevel(host) is { } top && s_presses.TryGetValue(top, out var press) && top.TranslatePoint(press.Value, host) is { } at
            ? new RelativePoint(at, RelativeUnit.Absolute)
            : RelativePoint.Center;

    private static void Bloomed(Visual host, MotionTokens tokens)
    {
        // The press is spent here rather than in BloomOrigin, which the bloom reads twice, as its center's start and end.
        if (TopLevel.GetTopLevel(host) is { } top)
            s_presses.Remove(top);
        if (Engine.Current.Defaults.ReducedMotion || host.GetVisualDescendants().OfType<Panel>().FirstOrDefault() is not { } tiles)
            return;
        // The rise ends at the children's values, so one cut short has to put them back first.
        if (s_rises.TryGetValue(tiles, out var rising) && !rising.Completed)
            rising.Revert();
        s_rises.AddOrUpdate(tiles, Presto.Build()
            .Y(from: tokens.Distance)
            .Opacity(from: 0)
            .Duration(tokens.Medium)
            .Ease(tokens.Ease)
            .Delay(Presto.Stagger(tokens.StaggerStep, new() { From = StaggerFrom.Center, Start = tokens.Long * BloomSwap }))
            .Animate(tiles.Children));
    }

    // The page on top travels a full size from or towards the edge; the one beneath shifts by a fraction of it under the scrim.
    private static PrestoPageTransition Cover(Edge edge, double shift, double scrim, double? duration, EaseValue? ease)
    {
        var tokens = Recipes.Tokens;
        var ms = duration ?? tokens.PageDuration;
        var curve = ease ?? tokens.PageEase;
        var property = Recipes.Offset(edge, 0).Property;
        return Mirrored(sign =>
        {
            var enter = Side(tokens, ms, curve, enter: true);
            var exit = Side(tokens, ms, curve, enter: false);
            if (sign > 0)
            {
                enter.Property(property, from: Across(edge, 1));
                if (shift != 0)
                    exit.Property(property, Across(edge, shift));
                exit.Scrim(scrim);
            }
            else
            {
                exit.Property(property, Across(edge, 1));
                if (shift != 0)
                    enter.Property(property, from: Across(edge, shift));
                enter.Scrim(0, from: scrim);
            }
            return (enter, exit);
        });
    }

    // The back pair is the forward one built with the opposite sign: its direction flips, its eases, durations and staging do not.
    private static PrestoPageTransition Mirrored(Func<int, (AnimationBuilder Enter, AnimationBuilder Exit)> pair)
    {
        var (enter, exit) = pair(1);
        var (backEnter, backExit) = pair(-1);
        return new() { Enter = enter, Exit = exit, BackEnter = backEnter, BackExit = backExit };
    }

    private static AnimationBuilder Side(MotionTokens tokens, double duration, EaseValue ease, bool enter) =>
        Recipes.Start(tokens, duration, null, ease, stagger: false)
            .WhenReduced(reduced => (enter ? reduced.Opacity(from: 0) : reduced.Opacity(0)).Delay(0).Duration(tokens.Short).Ease(tokens.Ease));

    private static FunctionValue Across(Edge edge, double fraction) => (target, _, _) =>
    {
        var host = (Visual)target;
        var size = (host.GetVisualParent() ?? host).Bounds.Size;
        return Recipes.Offset(edge, (edge is Edge.Left or Edge.Right ? size.Width : size.Height) * fraction).Offset;
    };
}
