using Avalonia;
using Avalonia.Media.Immutable;

namespace PrestoGallery.Showcase.Pages;

/// <summary>A named group of twenty cards on the Canvas page's board.</summary>
/// <param name="Bounds">In board coordinates, around its header and its cards.</param>
public sealed record CanvasCluster(string Name, ImmutableSolidColorBrush Fill, Rect Bounds);
