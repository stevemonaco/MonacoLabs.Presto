namespace Tempo.ViewModels;

/// <summary>One day of the heatmap.</summary>
/// <param name="Level">The shade, 0 for no focus up to 4 for two hours or more.</param>
public sealed record HeatmapCell(DateTime Date, int Minutes, int Level);
