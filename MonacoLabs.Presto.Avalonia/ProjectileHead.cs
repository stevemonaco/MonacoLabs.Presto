using Avalonia.Media;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto;

/// <summary>What flies along a <see cref="ProjectileParams"/>'s path, turned with its heading.</summary>
public sealed record ProjectileHead
{
    /// <summary>The shape drawn; a <see cref="ParticleShape.Streak"/> shows as a dot, since a head has no velocity of its own.</summary>
    public required ParticleShape Shape { get; init; }

    /// <summary>The shape's width in DIPs, as a particle's size.</summary>
    public required double Size { get; init; }

    /// <summary>The shape's color.</summary>
    public required Color Color { get; init; }
}
