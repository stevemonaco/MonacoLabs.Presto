using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using MonacoLabs.Presto.Rendering;

namespace MonacoLabs.Presto.Shaders;

/// <summary>Whether shader programs draw where the app runs, and how, so it can pick another look before it builds one.</summary>
public static class ShaderSupport
{
    private static readonly ConditionalWeakTable<TopLevel, Task<ShaderRenderer>> s_probes = new();

    /// <summary>
    /// Whether this process draws shader programs: their native library loads and Avalonia renders through Skia. False before
    /// Avalonia's platform is set up. Whether a window draws them on the GPU is <see cref="ProbeAsync"/>'s answer.
    /// </summary>
    public static bool IsAvailable => RenderBackends.PlatformDrawsShaders();

    /// <summary>
    /// Whether the renderer the platform uses draws <paramref name="program"/>; false before Avalonia's platform is set up. It can be
    /// asked on any thread.
    /// </summary>
    /// <remarks>
    /// It does not promise that every host draws the program everywhere: a GPU driver can still reject it, and a host draws only a
    /// program whose child images it binds.
    /// </remarks>
    public static bool CanDraw(ShaderProgram program) => RenderBackends.PlatformDraws(program);

    /// <summary>Finds how <paramref name="topLevel"/> draws shader programs in its next rendered frame, drawing nothing into it.</summary>
    /// <remarks>
    /// The task completes when that frame renders, so it waits while the top level renders nothing, such as before it is shown.
    /// Probes of one top level share a task until it completes; canceling one ends only its own wait.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Not called on the UI thread, or the top level has no compositor yet.</exception>
    public static Task<ShaderRenderer> ProbeAsync(TopLevel topLevel, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(topLevel);
        Dispatcher.UIThread.VerifyAccess();
        if (!s_probes.TryGetValue(topLevel, out var probe))
        {
            var compositor = ElementComposition.GetElementVisual(topLevel)?.Compositor
                ?? throw new InvalidOperationException("The top level has no compositor yet; probe it once it is loaded.");
            probe = Probe(topLevel, compositor);
            if (!probe.IsCompleted)
                s_probes.AddOrUpdate(topLevel, probe);
        }
        return probe.WaitAsync(cancellationToken);
    }

    private static async Task<ShaderRenderer> Probe(TopLevel topLevel, Avalonia.Rendering.Composition.Compositor compositor)
    {
        var drawer = new Drawer();
        var visual = compositor.CreateCustomVisual(drawer);
        visual.Size = new(1, 1);
        var detach = Attach(topLevel, visual);
        try
        {
            return await drawer.Result.Task;
        }
        finally
        {
            detach();
            s_probes.Remove(topLevel);
        }
    }

    // The top level's own child visual slot when it is free (the warm-up may hold it for a frame), else a host in its adorner layer.
    private static Action Attach(TopLevel topLevel, CompositionCustomVisual visual)
    {
        if (ElementComposition.GetElementChildVisual(topLevel) is null)
        {
            ElementComposition.SetElementChildVisual(topLevel, visual);
            return () =>
            {
                if (ElementComposition.GetElementChildVisual(topLevel) == visual)
                    ElementComposition.SetElementChildVisual(topLevel, null);
            };
        }
        var layer = AdornerLayer.GetAdornerLayer(topLevel)
            ?? throw new InvalidOperationException("The top level's child visual is taken and it has no adorner layer to probe through.");
        var host = new Border { Width = 1, Height = 1, IsHitTestVisible = false };
        layer.Children.Add(host);
        ElementComposition.SetElementChildVisual(host, visual);
        return () => layer.Children.Remove(host);
    }

    // Avalonia skips a visual at opacity 0 before calling its handler, so this one stays opaque and draws nothing.
    private sealed class Drawer : CompositionCustomVisualHandler
    {
        public TaskCompletionSource<ShaderRenderer> Result { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override void OnRender(ImmediateDrawingContext context)
        {
            if (Result.Task.IsCompleted)
                return;
            var backend = RenderBackends.For(context);
            Result.TrySetResult(!backend.Supports(RenderFeature.Shaders) ? ShaderRenderer.None
                : backend.Supports(RenderFeature.Gpu) ? ShaderRenderer.Gpu
                : ShaderRenderer.Software);
        }
    }
}
