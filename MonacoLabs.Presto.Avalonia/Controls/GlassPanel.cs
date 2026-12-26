using Avalonia;

namespace MonacoLabs.Presto.Controls;

/// <summary>A panel as a <see cref="GlassGroup"/> draws it: its own shape, what takes that to the group's coordinates, and its opacity there.</summary>
internal readonly record struct GlassPanel(Glass Glass, RoundedRect Shape, Matrix Place, double Opacity);
