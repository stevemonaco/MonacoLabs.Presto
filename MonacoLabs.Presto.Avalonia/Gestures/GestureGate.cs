using Avalonia;
using Avalonia.Layout;

namespace MonacoLabs.Presto.Gestures;

/// <summary>
/// What a <see cref="GestureArena"/> member needs to claim a press: travel past a slop along its <see cref="Axis"/> (both
/// when null) by a dominance ratio (a mouse takes its <see cref="MouseSlop"/> at 1:1, touch or a pen its <see cref="Touch"/> numbers), or an optional touch or pen hold.
/// </summary>
internal sealed record GestureGate(Orientation? Axis, (double Slop, double Dominance) Touch)
{
    internal const double DefaultDragThreshold = 3;

    /// <summary>A finger's slop: touch drifts further than a mouse before it means to move.</summary>
    internal const double TouchSlop = 10;

    public double MouseSlop { get; init; } = DefaultDragThreshold;

    /// <summary>Checked once the travel passes the slop along the axis; false drops the member out.</summary>
    public Func<Vector, bool>? Accepts { get; init; }

    /// <summary>The touch or pen hold in ms that wins the press, or 0 for none.</summary>
    public double Hold { get; init; }

    /// <summary>A gesture across a scroller's axis, which touch must mean clearly before the scroller loses it.</summary>
    public static GestureGate Crosswise(Orientation axis) => new(axis, (TouchSlop, 2));

    /// <summary>
    /// A gesture along a scroller's axis, or in any direction when <paramref name="axis"/> is null. Every pointer takes the same
    /// <paramref name="slop"/>, whose default claims a touch before the scroller's 5 DIPs.
    /// </summary>
    public static GestureGate SameAxis(Orientation? axis, double slop = DefaultDragThreshold) => new(axis, (slop, 1)) { MouseSlop = slop };

    /// <summary>Claims only by its hold, and drops out once the touch moves past the slop.</summary>
    public static GestureGate HoldOnly(double hold) => new(null, (TouchSlop, 1)) { Accepts = static _ => false, Hold = hold };

    /// <summary>Whether <paramref name="travel"/> since the press claims (true) or rejects (false); null while within the slop.</summary>
    public bool? Judge(Vector travel, bool touch)
    {
        var (slop, dominance) = touch ? Touch : (MouseSlop, 1);
        var (x, y) = (Math.Abs(travel.X), Math.Abs(travel.Y));
        if (x <= slop && y <= slop)
            return null;
        var (along, across) = Axis == Orientation.Vertical ? (y, x) : (x, y);
        return (Axis is null || along > across * dominance) && Accepts?.Invoke(travel) != false;
    }
}
