using System.Numerics;

namespace MonacoLabs.Presto.Rendering;

/// <summary>
/// One segment of an outline, which is an array of them in path order, curves kept. <paramref name="Points"/> runs from the
/// segment's start through its control points to its end, single precision as the renderer holds them;
/// <paramref name="Weight"/> is that of a <see cref="OutlineVerb.Conic"/>'s control point.
/// </summary>
internal readonly record struct OutlineSegment(OutlineVerb Verb, Vector2[] Points, float Weight = 1);
