using Avalonia.Media;

namespace MonacoLabs.Presto.Compositor;

/// <summary>
/// A line <see cref="CompositorScene.StrokeLines"/> draws through <paramref name="Count"/> of the points it is given, from index
/// <paramref name="Start"/>.
/// </summary>
public readonly record struct SceneLine(int Start, int Count, Color Color);
