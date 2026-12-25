using MonacoLabs.Presto.Bindings;

namespace MonacoLabs.Presto;

/// <summary>What moves the camera of a <see cref="Parallax"/> scene: how far a layer at depth 1 travels, in DIPs, for each input.</summary>
public sealed record ParallaxScene
{
    /// <summary>The travel with the pointer at the scene's edge. A near layer moves against the pointer.</summary>
    public double Pointer { get; init; }

    /// <summary>
    /// The travel, on the scroller's axis, with the scene just out of its viewport; 0 with the scene centered in it.
    /// A near layer passes faster than the page.
    /// </summary>
    public double Scroll { get; init; }

    /// <summary>The furthest an idle wander, slow and eased in from rest, takes the layers on both axes.</summary>
    public double Drift { get; init; }

    /// <summary>The travel with <see cref="Parallax.ShiftXProperty"/> or <see cref="Parallax.ShiftYProperty"/> at 1.</summary>
    public double Shift { get; init; }

    /// <summary>
    /// The spring that smooths the pointer: a <see cref="Springs"/> preset name, or <c>"bounce,duration"</c>, such as
    /// <c>"0,900"</c>; unset, <see cref="Springs.Gentle"/>.
    /// </summary>
    /// <exception cref="FormatException">The value names no spring.</exception>
    public string? Spring
    {
        get;
        init
        {
            if (value != null)
                FollowTiming.ParseSpring(value);
            field = value;
        }
    }

    /// <summary>Picks the path of <see cref="Drift"/>; unset, every scene takes its own.</summary>
    internal int? Seed { get; init; }
}
