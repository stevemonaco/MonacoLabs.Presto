using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Rendering;

/// <summary>What a render backend may or may not be able to do, asked through <see cref="IRenderBackend.Supports"/>.</summary>
internal enum RenderFeature
{
    /// <summary>A layer drawn through a <see cref="FilterChain"/>.</summary>
    FilterLayers,

    /// <summary>Drawing anything with a <see cref="Blend"/>.</summary>
    Blending,

    /// <summary>Reading the figures of shaped text and of a geometry as <see cref="OutlineSegment"/>s.</summary>
    Outlines,

    /// <summary>Filling a shape through a <see cref="Shaders.ShaderProgramKind.Shader"/> program.</summary>
    Shaders,

    /// <summary>Drawing on a GPU, rather than into a CPU raster.</summary>
    Gpu,
}
