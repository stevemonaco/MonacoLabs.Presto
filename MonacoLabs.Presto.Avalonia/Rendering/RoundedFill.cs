using Avalonia;
using Avalonia.Media;

namespace MonacoLabs.Presto.Rendering;

/// <summary>
/// A filled rectangle with corners of <paramref name="Radius"/>, placed by <paramref name="Transform"/> before the context's own transform.
/// A <paramref name="Falloff"/> above 0 draws the circle in the box instead, its alpha falling to 0 at the edge over that part of its radius.
/// </summary>
internal readonly record struct RoundedFill(Matrix Transform, Rect Box, double Radius, Color Color, double Opacity, double Falloff);
