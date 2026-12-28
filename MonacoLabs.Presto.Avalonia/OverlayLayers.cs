using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace MonacoLabs.Presto;

/// <summary>Finds the overlay layer Presto draws in for an element, and maps between the two under either <see cref="Visual.FlowDirection"/>.</summary>
internal static class OverlayLayers
{
    /// <summary>The overlay layer nearest <paramref name="visual"/>, which this creates, safe to measure with infinite space.</summary>
    public static OverlayLayer? Of(Visual visual)
    {
        if (OverlayLayer.GetOverlayLayer(visual) is not { } layer)
            return null;
        // Avalonia's overlay layer desires all the space it is offered, which throws in a host that measures with infinity.
        if (!layer.IsSet(Layoutable.MaxWidthProperty))
            layer.MaxWidth = short.MaxValue;
        if (!layer.IsSet(Layoutable.MaxHeightProperty))
            layer.MaxHeight = short.MaxValue;
        return layer;
    }

    /// <summary>Whether <paramref name="visual"/> is drawn mirrored in its window, as a right-to-left one is unless its type ignores the direction.</summary>
    public static bool IsMirrored(Visual visual)
    {
        var mirrored = false;
        for (Visual? at = visual; at is not null; at = at.GetVisualParent())
            mirrored ^= at.HasMirrorTransform;
        return mirrored;
    }

    /// <summary>The transform that mirrors a box of <paramref name="width"/> about its center when <paramref name="mirrored"/>.</summary>
    public static Matrix Mirror(bool mirrored, double width) => mirrored ? new Matrix(-1, 0, 0, 1, width, 0) : Matrix.Identity;

    /// <summary>
    /// The transform between two visuals of one window, null in two windows. It goes through the visual root, as Avalonia's own is wrong
    /// between two visuals of which neither is above the other once one is mirrored or scaled.
    /// </summary>
    public static Matrix? Between(Visual from, Visual to) =>
        from.GetPresentationSource()?.RootVisual is { } root && from.TransformToVisual(root) is { } up && root.TransformToVisual(to) is { } down ? up * down : null;

    /// <summary>The transform from <paramref name="from"/> to <paramref name="layer"/>, which is never drawn mirrored, whether or not the layer has been laid out.</summary>
    public static Matrix? ToLayer(Visual from, OverlayLayer layer)
    {
        // The layer fills its manager, which has its size already when the layer was made just now.
        var manager = layer.FindAncestorOfType<VisualLayerManager>()!;
        return Between(from, manager) is { } toManager ? toManager * Mirror(IsMirrored(manager), manager.Bounds.Width) : null;
    }
}
