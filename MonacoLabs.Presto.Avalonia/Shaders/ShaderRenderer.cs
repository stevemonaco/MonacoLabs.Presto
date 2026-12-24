namespace MonacoLabs.Presto.Shaders;

/// <summary>How a top level draws shader programs, as <see cref="ShaderSupport.ProbeAsync"/> finds it.</summary>
public enum ShaderRenderer
{
    /// <summary>It cannot draw them: a <see cref="Controls.ShaderCanvas"/> fills with its <c>Background</c>.</summary>
    None,

    /// <summary>On the CPU, into a raster: every program draws, at a cost that grows with the pixels it covers.</summary>
    Software,

    /// <summary>On the GPU.</summary>
    Gpu,
}
