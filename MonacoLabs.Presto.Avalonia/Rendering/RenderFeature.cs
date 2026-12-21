namespace MonacoLabs.Presto.Rendering;

/// <summary>What a render backend may or may not be able to do, asked through <see cref="IRenderBackend.Supports"/>.</summary>
internal enum RenderFeature
{
    /// <summary>A layer drawn through a <see cref="FilterChain"/>.</summary>
    FilterLayers,

    /// <summary>Drawing bitmaps with a <see cref="Blend"/>.</summary>
    BitmapBlending,

    /// <summary>Drawing anything with a <see cref="Blend"/>.</summary>
    Blending,

    /// <summary>Reading the figures of shaped text and of a geometry as <see cref="OutlineSegment"/>s.</summary>
    Outlines,
}
