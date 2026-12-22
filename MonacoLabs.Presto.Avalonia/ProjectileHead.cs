using Avalonia.Media;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto;

/// <summary>What flies along a <see cref="ProjectileParams"/>'s path, turned with its heading.</summary>
/// <param name="Shape">The shape drawn; a <see cref="ParticleShape.Streak"/> shows as a dot, since a head has no velocity of its own.</param>
/// <param name="Size">The shape's width in DIPs, as a particle's size.</param>
/// <param name="Color">The shape's color.</param>
public sealed record ProjectileHead(ParticleShape Shape, double Size, Color Color);
