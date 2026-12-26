using Avalonia;

namespace MonacoLabs.Presto.Gestures;

/// <summary>What a camera shows: the content point at its center and how much of the content spans the viewport's longer side.</summary>
internal readonly record struct ZoomView(Point Center, double Width);
