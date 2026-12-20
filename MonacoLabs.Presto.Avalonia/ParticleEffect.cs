using System.Runtime.CompilerServices;
using Avalonia;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto;

/// <summary>
/// The particles one <see cref="Recipes.Confetti"/>, <see cref="Recipes.Sparkles"/>, <see cref="Recipes.Burst"/>,
/// <see cref="Recipes.Disintegrate"/> or <see cref="Recipes.Assemble"/> call put into its window's overlay, resolved on the
/// UI thread once the last of them dies.
/// </summary>
/// <remarks>
/// Emitted particles cannot be sought or reversed; pausing freezes only this effect's emitters. <see cref="TimelineExtensions.AddEffect"/>
/// plays an effect as part of a timeline.
/// </remarks>
public sealed class ParticleEffect : IRevertible
{
    private readonly TaskCompletionSource _done = new();
    private readonly CompositorCanvas? _canvas;
    private int _pending;

    /// <summary>An effect that emits nothing and is already complete.</summary>
    internal ParticleEffect() => _done.SetResult();

    internal ParticleEffect(CompositorCanvas canvas, IReadOnlyList<(EmitterParams Params, Point Origin)> emitters, Action systemFinished)
    {
        _canvas = canvas;
        _pending = emitters.Count;
        foreach (var (parameters, origin) in emitters)
        {
            canvas.Invoke<ParticleScene>(scene => Systems.Add(scene.Add(parameters, origin, () =>
            {
                systemFinished();
                if (--_pending == 0) _done.TrySetResult();
            })));
        }
    }

    internal ParticleEffect(CompositorCanvas canvas, Func<ParticleScene, Action, ParticleFormation> add, Action finished)
    {
        _canvas = canvas;
        canvas.Invoke<ParticleScene>(scene => Formation = add(scene, () =>
        {
            finished();
            _done.TrySetResult();
        }));
    }

    /// <summary>The fade that closes <see cref="Recipes.Assemble"/>, or the animation that plays instead of the particles under reduced motion.</summary>
    internal Animation? Fade { get; set; }

    /// <summary>Shows the state the effect ends in.</summary>
    internal Action? End { get; set; }

    /// <summary>Gives the target back what it had before the effect.</summary>
    internal Action? Restore { get; set; }

    private Animation? PlayingFade => Fade is { Completed: false, Canceled: false } fade ? fade : null;

    /// <summary>This effect's systems, touched only on the render thread.</summary>
    internal List<ParticleSystem> Systems { get; } = [];

    /// <summary>This effect's formation, touched only on the render thread.</summary>
    internal ParticleFormation? Formation { get; private set; }

    /// <summary>Stops emitting and lets the live particles finish.</summary>
    public void Stop() => Invoke(static system => system.Stop(), static _ => { });

    /// <summary>Removes every particle now and completes <see cref="Then"/>.</summary>
    public void Cancel()
    {
        if (_done.Task.IsCompleted) return;
        PlayingFade?.Cancel();
        Invoke(static system =>
        {
            system.Paused = false;
            system.Stop();
            system.Clear();
        }, static formation =>
        {
            formation.Paused = false;
            formation.Clear();
        });
        _done.TrySetResult();
    }

    /// <summary>
    /// Ends the effect now at its end state: as <see cref="Cancel"/>, with the block of <see cref="Recipes.Assemble"/> shown and
    /// that of <see cref="Recipes.Disintegrate"/> hidden. Under reduced motion it ends what plays instead of the particles.
    /// </summary>
    public void Complete()
    {
        var running = !_done.Task.IsCompleted;
        Cancel();
        if (running) End?.Invoke();
        else PlayingFade?.Complete();
    }

    /// <summary>Freezes this effect's particles and emission where they are.</summary>
    public void Pause()
    {
        PlayingFade?.Pause();
        Invoke(static system => system.Paused = true, static formation => formation.Paused = true);
    }

    /// <summary>Continues after <see cref="Pause"/>.</summary>
    public void Resume()
    {
        PlayingFade?.Resume();
        Invoke(static system => system.Paused = false, static formation => formation.Paused = false);
    }

    /// <summary>Same as <see cref="Cancel"/>.</summary>
    public void Revert() => Cancel();

    /// <summary>Completes on the UI thread once the last particle dies, or at once after <see cref="Cancel"/> or when nothing was emitted.</summary>
    public Task Then() => _done.Task;

    /// <summary>Lets the effect be awaited, as <see cref="Then"/>.</summary>
    public TaskAwaiter GetAwaiter() => _done.Task.GetAwaiter();

    /// <summary>Cancels the effect and takes back what it did to its target, for a timeline whose playhead returned before it.</summary>
    internal void Undo()
    {
        Cancel();
        Fade?.Revert();
        Restore?.Invoke();
    }

    private void Invoke(Action<ParticleSystem> action, Action<ParticleFormation> formation)
    {
        if (_done.Task.IsCompleted) return;
        _canvas!.Invoke<ParticleScene>(_ =>
        {
            foreach (var system in Systems) action(system);
            if (Formation is { } held) formation(held);
        });
    }
}
