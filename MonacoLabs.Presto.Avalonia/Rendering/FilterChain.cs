namespace MonacoLabs.Presto.Rendering;

/// <summary>The filters a layer is drawn through, in order: each element takes the previous one's output, the first the layer itself.</summary>
internal sealed record FilterChain(IReadOnlyList<FilterElement> Elements);
