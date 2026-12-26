using Avalonia;
using Avalonia.Media;

namespace MonacoLabs.Presto.Compositor;

/// <summary>
/// A filled circle <see cref="CompositorScene.FillDots"/> draws, its <paramref name="Radius"/> in DIPs; <paramref name="Opacity"/>,
/// from 0 to 1, multiplies the color's alpha.
/// </summary>
public readonly record struct SceneDot(Point Center, double Radius, Color Color, double Opacity = 1);
