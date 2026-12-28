using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Events;

namespace MonacoLabs.Presto;

public static partial class PrestoAvalonia
{
    /// <summary>
    /// Watches a control crossing a <see cref="ScrollViewer"/>'s thresholds, and drives
    /// whatever is handed to <see cref="ScrollObserver.Link"/> from the scroll position.
    /// </summary>
    /// <remarks>
    /// With <see cref="ScrollObserverParams.Pin"/> set, the target is held in place while its thresholds pass, moved in the
    /// same notification as the scroll so it never trails it by a frame.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The loaded <see cref="ScrollObserverParams.Target"/> has no <see cref="ScrollViewer"/> and no <see cref="ScrollObserverParams.Container"/> is set.</exception>
    public static ScrollObserver OnScroll(ScrollObserverParams? parameters = null)
    {
        EnsureInitialized();
        return new ScrollObserver(parameters ?? new ScrollObserverParams());
    }

    /// <summary>Measures every resolved observer of <paramref name="scroller"/> again now, instead of 250ms after its size changes.</summary>
    public static void RefreshScroll(ScrollViewer scroller)
    {
        if (ScrollContainer.Containers.TryGetValue(scroller, out var container))
            container.Refresh();
    }

    /// <summary>
    /// Eases <paramref name="scroller"/> to <paramref name="offset"/> through the <c>"ScrollX"</c>/<c>"ScrollY"</c>
    /// shorthands, for the axes that move, with the settings, callbacks and other properties of <paramref name="builder"/>.
    /// </summary>
    /// <remarks>
    /// Without a duration or ease from the builder it takes <see cref="MotionTokens.Short"/> plus 150 ms per viewport
    /// traveled, capped at <see cref="MotionTokens.Long"/>, on <see cref="MotionTokens.Ease"/>. The offset is held to the
    /// extent every frame, and reaches <paramref name="offset"/> if the extent grows to fit it. Any scroll it did not write
    /// stops it, a later scroll to replaces it, and a <see cref="ScrollObserverParams.Snap"/> waits until it has ended.
    /// Under <see cref="PrestoDefaults.ReducedMotion"/> it jumps, unless the builder has a <c>WhenReduced</c> form.
    /// </remarks>
    public static Animation ScrollTo(ScrollViewer scroller, Vector offset, AnimationBuilder? builder = null)
    {
        EnsureInitialized();
        var p = builder?.Resolve() ?? new AnimationParams();
        var from = scroller.Offset;
        var max = scroller.ScrollBarMaximum;
        var to = new Vector(Math.Clamp(offset.X, 0, max.X), Math.Clamp(offset.Y, 0, max.Y));
        var properties = new OrderedDictionary<string, TweenValue>(p.Properties);
        if (to.X != from.X)
            properties["ScrollX"] = ScrollMotion.Tween(scroller, horizontal: true, from.X, offset.X);
        if (to.Y != from.Y)
            properties["ScrollY"] = ScrollMotion.Tween(scroller, horizontal: false, from.Y, offset.Y);
        return Presto.Animate(scroller, ScrollMotion.Apply(p with { Properties = properties }, ScrollMotion.Viewports(to - from, scroller.Viewport)));
    }

    /// <inheritdoc cref="ScrollTo(ScrollViewer, Vector, AnimationBuilder?)"/>
    public static Animation ScrollTo(ScrollViewer scroller, Vector offset, Action<AnimationBuilder> build) =>
        ScrollTo(scroller, offset, Presto.Build(build));

    /// <summary>
    /// <see cref="ScrollTo(ScrollViewer, Vector, AnimationBuilder?)"/> along one <paramref name="axis"/>, leaving the other
    /// where it is: <c>ScrollTo(scroller, 0)</c> is back to top.
    /// </summary>
    public static Animation ScrollTo(ScrollViewer scroller, double offset, Orientation axis = Orientation.Vertical, AnimationBuilder? builder = null) =>
        ScrollTo(scroller, axis == Orientation.Horizontal ? scroller.Offset.WithX(offset) : scroller.Offset.WithY(offset), builder);

    /// <inheritdoc cref="ScrollTo(ScrollViewer, double, Orientation, AnimationBuilder?)"/>
    public static Animation ScrollTo(ScrollViewer scroller, double offset, Action<AnimationBuilder> build, Orientation axis = Orientation.Vertical) =>
        ScrollTo(scroller, offset, axis, Presto.Build(build));

    /// <summary>
    /// Eases every ancestor <see cref="ScrollViewer"/> of <paramref name="element"/> at once, innermost first, so the element
    /// sits in each viewport as <paramref name="alignment"/> says, <paramref name="margin"/> clear of its edges.
    /// </summary>
    /// <remarks>
    /// Each outer scroller aims at the part of the element its inner one will show. One animation drives them all with the
    /// motion of <see cref="ScrollTo(ScrollViewer, Vector, AnimationBuilder?)"/> over the largest distance, and a scroll on
    /// one scroller stops only that scroller. When nothing needs to scroll, the returned animation has already completed.
    /// </remarks>
    public static Animation ScrollIntoView(Control element, ScrollAlignment alignment = ScrollAlignment.Nearest, Thickness margin = default, AnimationBuilder? builder = null)
    {
        EnsureInitialized();
        var p = builder?.Resolve() ?? new AnimationParams();
        var moves = ScrollGeometry.Targets(element, alignment, margin);
        var properties = new OrderedDictionary<string, TweenValue>(p.Properties);
        var viewports = 0d;
        foreach (var (scroller, to) in moves)
        {
            viewports = Math.Max(viewports, ScrollMotion.Viewports(to - scroller.Offset, scroller.Viewport));
            if (to.X != scroller.Offset.X)
                properties["ScrollX"] = (FunctionValue)((_, i, _) => Tween(i, horizontal: true));
            if (to.Y != scroller.Offset.Y)
                properties["ScrollY"] = (FunctionValue)((_, i, _) => Tween(i, horizontal: false));
        }
        var animation = Presto.Animate(moves.ConvertAll(move => move.Scroller), ScrollMotion.Apply(p with { Properties = properties }, viewports));
        if (moves.Count == 0)
            animation.Complete();
        return animation;

        TweenValue Tween(int index, bool horizontal)
        {
            var (scroller, to) = moves[index];
            return ScrollMotion.Tween(scroller, horizontal, ScrollWriter.Along(scroller.Offset, horizontal), ScrollWriter.Along(to, horizontal));
        }
    }

    /// <inheritdoc cref="ScrollIntoView(Control, ScrollAlignment, Thickness, AnimationBuilder?)"/>
    public static Animation ScrollIntoView(Control element, Action<AnimationBuilder> build, ScrollAlignment alignment = ScrollAlignment.Nearest, Thickness margin = default) =>
        ScrollIntoView(element, alignment, margin, Presto.Build(build));

    /// <summary>
    /// Eases <paramref name="list"/> until the item at <paramref name="index"/> sits in its viewport as <paramref name="alignment"/>
    /// says, realized or not, with the motion of <see cref="ScrollTo(ScrollViewer, Vector, AnimationBuilder?)"/>.
    /// </summary>
    /// <remarks>
    /// On a <see cref="VirtualizingStackPanel"/> an item more than two viewports away is first jumped to from a viewport short of
    /// it, then the last stretch is animated, aimed each frame at the item's measured position once it is realized and at the
    /// item itself when inserts or removals move its index; it ends exactly aligned. Any other panel scrolls its container into
    /// view. User input stops it, and under <see cref="PrestoDefaults.ReducedMotion"/> it jumps.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not an index of <paramref name="list"/>'s items.</exception>
    public static Animation ScrollToIndex(ItemsControl list, int index, ScrollAlignment alignment = ScrollAlignment.Start, AnimationBuilder? builder = null)
    {
        EnsureInitialized();
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, list.ItemCount);
        if (list.ItemsPanelRoot is not VirtualizingStackPanel panel)
            return ScrollIntoView(list.ContainerFromIndex(index) ?? throw new InvalidOperationException("The list has no container for that index yet."), alignment, default, builder);
        var scroller = panel.FindAncestorOfType<ScrollViewer>() ?? throw new InvalidOperationException("The list has no ScrollViewer.");
        return new IndexScroller(list, panel, scroller, index, alignment).Start(builder?.Resolve() ?? new AnimationParams());
    }

    /// <inheritdoc cref="ScrollToIndex(ItemsControl, int, ScrollAlignment, AnimationBuilder?)"/>
    public static Animation ScrollToIndex(ItemsControl list, int index, Action<AnimationBuilder> build, ScrollAlignment alignment = ScrollAlignment.Start) =>
        ScrollToIndex(list, index, alignment, Presto.Build(build));
}
