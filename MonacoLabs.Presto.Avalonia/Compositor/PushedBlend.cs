using MonacoLabs.Presto.Rendering;

namespace MonacoLabs.Presto.Compositor;

/// <summary>A blend in effect until it is disposed, from <see cref="CompositorScene.PushBlend"/>.</summary>
public readonly struct PushedBlend : IDisposable
{
    private readonly IRenderBackend? _backend;

    internal PushedBlend(IRenderBackend backend, Blend blend)
    {
        backend.PushBlend(blend);
        _backend = backend;
    }

    /// <summary>Ends the blend; dispose it once, before anything pushed ahead of it.</summary>
    public void Dispose() => _backend?.Pop();
}
