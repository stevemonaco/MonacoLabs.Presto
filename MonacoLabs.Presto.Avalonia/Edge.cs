namespace MonacoLabs.Presto;

/// <summary>
/// A side: of an element's slot, which <see cref="Recipes.SlideIn"/> arrives from and <see cref="Recipes.SlideOut"/> leaves
/// towards, of a host, which a <c>Sheet</c> slides out from, or of a scroller's viewport, which <see cref="Scroll.CueEdgeProperty"/> cues.
/// </summary>
public enum Edge
{
    /// <summary>The left side.</summary>
    Left,

    /// <summary>The top side.</summary>
    Top,

    /// <summary>The right side.</summary>
    Right,

    /// <summary>The bottom side.</summary>
    Bottom,
}
