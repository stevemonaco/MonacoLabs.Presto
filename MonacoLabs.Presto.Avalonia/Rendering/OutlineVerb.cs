namespace MonacoLabs.Presto.Rendering;

/// <summary>The kinds of <see cref="OutlineSegment"/>.</summary>
internal enum OutlineVerb
{
    /// <summary>Starts a figure at its one point.</summary>
    Move,

    /// <summary>A straight line.</summary>
    Line,

    /// <summary>A quadratic Bézier.</summary>
    Quad,

    /// <summary>A quadratic Bézier whose control point has a weight, as circular and elliptical arcs are.</summary>
    Conic,

    /// <summary>A cubic Bézier.</summary>
    Cubic,

    /// <summary>Closes the figure; it has no points.</summary>
    Close,
}
