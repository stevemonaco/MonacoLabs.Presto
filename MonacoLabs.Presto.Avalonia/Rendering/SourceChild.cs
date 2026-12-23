using Avalonia;

namespace MonacoLabs.Presto.Rendering;

/// <summary>
/// An image a source program samples as its child <paramref name="Name"/>: the <paramref name="Source"/> pixels of <paramref name="Image"/>
/// through <paramref name="Chain"/>, placed at <paramref name="Destination"/> in DIPs.
/// </summary>
internal sealed record SourceChild(string Name, SourceImage Image, Rect Source, Rect Destination, FilterChain Chain);
