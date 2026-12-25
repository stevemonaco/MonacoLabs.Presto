using Avalonia;
using AvaloniaCompositor = Avalonia.Rendering.Composition.Compositor;

namespace MonacoLabs.Presto.Compositor;

/// <summary>
/// Re-anchors a mirror to the commit carrying the composition animations compiled from it, since Avalonia times a key frame
/// animation from the batch's commit rather than from <c>StartAnimation</c>.
/// </summary>
internal static class CommitAnchor
{
    /// <summary>
    /// Just before <paramref name="compositor"/>'s next commit, puts <paramref name="mirror"/> back where it stands now (the
    /// position the tracks about to start are compiled from) and rebases its clock there, unless it has stopped by then.
    /// </summary>
    public static void AtNextCommit(AvaloniaCompositor compositor, Timer mirror)
    {
        var compiledAt = mirror.CurrentTime;
        var wait = CompositorCompiler.Hold(mirror);
        compositor.RequestCompositionUpdate(() =>
        {
            // One moved to the UI thread meanwhile has no track to be in step with.
            if (mirror.Paused || mirror.Completed || mirror._headTween?.Target is Visual)
                return;
            // An engine tick between the start and its commit moved the mirror on from where the tracks begin.
            if (mirror.CurrentTime != compiledAt)
            {
                mirror.Seek(compiledAt, muteCallbacks: true);
                wait?.Invoke();
            }
            mirror.ResetTime();
        });
    }
}
