using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;

namespace MonacoLabs.Presto;

/// <summary>Finds the overlay layer Presto draws in for an element.</summary>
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
}
