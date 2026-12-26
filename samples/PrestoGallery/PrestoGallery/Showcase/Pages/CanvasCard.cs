using Avalonia;

namespace PrestoGallery.Showcase.Pages;

/// <summary>One invented idea on the Canvas page's board.</summary>
/// <param name="Column">Its column, counted across every cluster.</param>
/// <param name="Row">Its row, counted across every cluster.</param>
/// <param name="Bounds">In board coordinates.</param>
public sealed record CanvasCard(int Column, int Row, CanvasCluster Cluster, Rect Bounds, string Title, string Text, string Owner, int Votes);
