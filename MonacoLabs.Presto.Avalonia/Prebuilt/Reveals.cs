using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace MonacoLabs.Presto.Prebuilt;

/// <summary>
/// Circular reveals over the <c>ClipCircle</c> and <c>ClipCircleCenter</c> shorthands: the element shows inside a circle
/// that grows from an origin until it reaches the farthest corner, where the clip is removed. Each becomes a
/// <see cref="MotionTokens.Short"/> fade while <see cref="PrestoDefaults.ReducedMotion"/> is set.
/// </summary>
/// <remarks>
/// Durations left null are <see cref="MotionTokens.Long"/> and the ease is <see cref="MotionTokens.Ease"/>, read from
/// <see cref="Recipes.Tokens"/> when the recipe is called. UI thread only: the compositor cannot clip.
/// </remarks>
public static class Reveals
{
    private static readonly ConditionalWeakTable<Visual, Action> s_running = new();

    /// <summary>Reveals the element from <paramref name="origin"/>, its center when null.</summary>
    public static AnimationBuilder CircularReveal(RelativePoint? origin = null, double? duration = null, double? delay = null, EaseValue? ease = null) =>
        Circle(TweenValue.Of(origin ?? RelativePoint.Center), duration, delay, ease);

    /// <summary>Reveals the element from the center of <paramref name="from"/>, such as the button that opened it.</summary>
    public static AnimationBuilder CircularReveal(Visual from, double? duration = null, double? delay = null, EaseValue? ease = null) =>
        Circle((FunctionValue)((target, _, _) => TweenValue.Of(
            OverlayLayers.Between(from, (Visual)target) is { } toTarget
                ? new RelativePoint(CenterOf(from).Transform(toTarget), RelativeUnit.Absolute)
                : RelativePoint.Center)), duration, delay, ease);

    /// <summary>
    /// Reveals a change to <paramref name="surface"/>, such as a theme switch, in a circle grown from the center of
    /// <paramref name="from"/> (the surface's center when null): the surface is drawn before and after
    /// <paramref name="change"/> runs, and the new picture is revealed over the old one in the surface's overlay layer,
    /// both removed when the reveal ends, is canceled or is reverted, or the surface leaves the visual tree.
    /// </summary>
    /// <remarks>
    /// A reveal started on a surface while another runs there removes the earlier one; a <see cref="TopLevel"/> surface
    /// draws its overlay layer too, so the new reveal starts from what was on screen. Reduced, the new picture fades in.
    /// </remarks>
    /// <exception cref="InvalidOperationException"><paramref name="surface"/> is not in a window with an overlay layer.</exception>
    public static Animation ThemeReveal(Visual surface, Action change, Visual? from = null, double? duration = null, EaseValue? ease = null)
    {
        var layer = OverlayLayers.Of(surface) ?? throw new InvalidOperationException("The surface is not in a window with an overlay layer.");
        var before = Snapshot(surface);
        if (s_running.TryGetValue(surface, out var running))
            running();
        try
        {
            change();
        }
        catch
        {
            before.Dispose();
            throw;
        }
        (surface as Layoutable)?.UpdateLayout();
        var after = Snapshot(surface);

        var size = VisualSnapshot.SizeOf(after, TopLevel.GetTopLevel(surface)?.RenderScaling ?? 1);
        var revealed = new Image { Source = after, Width = size.Width, Height = size.Height };
        var pictures = new Panel
        {
            IsHitTestVisible = false,
            FlowDirection = FlowDirection.LeftToRight,
            Children = { new Image { Source = before, Width = size.Width, Height = size.Height }, revealed },
        };
        var at = new Rect(surface.Bounds.Size).TransformToAABB(OverlayLayers.ToLayer(surface, layer) ?? Matrix.Identity).Position;
        Canvas.SetLeft(pictures, at.X);
        Canvas.SetTop(pictures, at.Y);
        layer.Children.Add(pictures);

        var origin = from is not null && OverlayLayers.ToLayer(from, layer) is { } toLayer
            ? new RelativePoint(CenterOf(from).Transform(toLayer) - at, RelativeUnit.Absolute)
            : RelativePoint.Center;
        var reveal = CircularReveal(origin, duration, ease: ease).Animate(revealed);
        Action remove = null!;
        remove = () =>
        {
            if (!layer.Children.Remove(pictures))
                return;
            surface.DetachedFromVisualTree -= HandleDetached;
            // One that has completed has yet to resolve ThenOrCancel, which a revert would cancel.
            if (!reveal.Completed)
                reveal.Revert();
            before.Dispose();
            after.Dispose();
            if (s_running.TryGetValue(surface, out var current) && current == remove)
                s_running.Remove(surface);
        };
        s_running.AddOrUpdate(surface, remove);
        surface.DetachedFromVisualTree += HandleDetached;
        reveal.ReleaseWhenEnded(_ => remove());
        return reveal;

        void HandleDetached(object? sender, VisualTreeAttachmentEventArgs e) => remove();
    }

    internal static AnimationBuilder Circle(TweenValue center, double? duration, double? delay, EaseValue? ease)
    {
        var tokens = Recipes.Tokens;
        return Recipes.Start(tokens, duration ?? tokens.Long, delay, ease ?? tokens.Ease, stagger: false)
            .ClipCircle(to: 1, from: 0)
            .ClipCircleCenter(to: center, from: center)
            .WhenReduced(reduced => reduced.Opacity(from: 0).Duration(tokens.Short));
    }

    private static WriteableBitmap Snapshot(Visual surface) => Snapshots.Render(surface, TopLevel.GetTopLevel(surface)?.RenderScaling ?? 1);

    private static Point CenterOf(Visual visual) => new(visual.Bounds.Width / 2, visual.Bounds.Height / 2);
}
