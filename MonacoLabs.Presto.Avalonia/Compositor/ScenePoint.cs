using Avalonia;

namespace MonacoLabs.Presto.Compositor;

/// <summary>
/// A point of a <see cref="SceneLine"/>, where the line is <paramref name="Width"/> DIPs wide; <paramref name="Opacity"/>, from 0 to 1,
/// multiplies the color's alpha there. Both run evenly to the next point.
/// </summary>
public readonly record struct ScenePoint(Point Position, double Width, double Opacity = 1);
