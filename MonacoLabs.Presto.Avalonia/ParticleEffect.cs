using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto;

/// <summary>
/// The particles one <see cref="Recipes.Confetti(Control, int, IReadOnlyList{Color}?, Edge?, AnimationBuilder?, CompositorCanvas?)"/>,
/// <see cref="Recipes.Sparkles(Control, double, Color?, AnimationBuilder?, CompositorCanvas?)"/>,
/// <see cref="Recipes.Burst(Control, int, Color?, double?, AnimationBuilder?, CompositorCanvas?)"/>, <see cref="Recipes.Disintegrate"/>
/// or <see cref="Recipes.Assemble"/> call put into its window's overlay or a <see cref="CompositorCanvas"/>, or one <c>Emit</c>
/// or <c>Launch</c> call into such a canvas, resolved on the UI thread once the last of them dies.
/// </summary>
/// <remarks>
/// Emitted particles cannot be sought or reversed; pausing freezes only this effect's emitters. <see cref="TimelineExtensions.AddEffect"/>
/// plays an effect as part of a timeline. An effect is reverted with the <see cref="Scope"/> it was created in, and ends as by
/// <see cref="Cancel"/> when its canvas leaves the visual tree or is given another scene. One launched from a control ends as by
/// <see cref="Complete"/> when that control has left the visual tree or is hidden, itself or by an ancestor, at the end of the
/// dispatcher job in which that happened, and does not start again when it is back. A running <c>Sparkles</c> effect stops as by
/// <see cref="Stop"/> once <see cref="PrestoDefaults.ReducedMotion"/> is set on the engine it was created on.
/// </remarks>
public sealed class ParticleEffect : IRevertible, IReleasable
{
    private readonly Completion<ParticleEffect> _completion;
    private readonly ProjectileFlight[] _flights = [];
    private int _pending;
    private Visual? _anchor;
    private Engine? _followed;
    private bool _canceled;
    private TaskCompletionSource<ParticleEffect>? _orCancel;

    /// <summary>An effect that emits nothing and is already complete.</summary>
    internal ParticleEffect() => _completion = new(this) { IsCompleted = true };

    private ParticleEffect(CompositorCanvas canvas)
    {
        _completion = new(this);
        Canvas = canvas;
        canvas.SceneReleasing += HandleSceneReleasing;
        Engine.Current.CurrentScope?.Register(this);
    }

    internal ParticleEffect(
        CompositorCanvas canvas, IReadOnlyList<(EmitterParams Params, Point Origin)> emitters, Action? systemFinished = null, ParticleEffect? inStepWith = null) : this(canvas)
    {
        _pending = emitters.Count;
        foreach (var (parameters, origin) in emitters)
        {
            canvas.Invoke<ParticleScene>(scene => Systems.Add(scene.Add(parameters, origin, () =>
            {
                systemFinished?.Invoke();
                if (--_pending == 0)
                    Finish();
            }, inStepWith?.PathTime ?? 0)));
        }
    }

    internal ParticleEffect(CompositorCanvas canvas, ProjectileFlight[] flights, Action<ProjectileParams>? arrived) : this(canvas)
    {
        _flights = flights;
        _pending = flights.Length;
        foreach (var flight in flights)
        {
            // A cancel can overtake an arrival already posted to the UI thread.
            if (arrived is not null)
                flight.Arrived = () => { if (!_completion.IsCompleted) arrived(flight.Projectile); };
            canvas.Invoke<ParticleScene>(scene =>
            {
                Systems.AddRange(flight.Systems);
                scene.Launch(flight, () => { if (--_pending == 0) Finish(); });
            });
        }
    }

    internal ParticleEffect(CompositorCanvas canvas, Func<ParticleScene, Action, ParticleFormation> add, Action finished) : this(canvas)
    {
        canvas.Invoke<ParticleScene>(scene => Formation = add(scene, () =>
        {
            finished();
            Finish();
        }));
    }

    /// <summary>The fade that closes <see cref="Recipes.Assemble"/>, or the animation that plays instead of the particles under reduced motion.</summary>
    internal Animation? Fade { get; set; }

    /// <summary>Shows the state the effect ends in.</summary>
    internal Action? End { get; set; }

    /// <summary>Gives the target back what it had before the effect.</summary>
    internal Action? Restore { get; set; }

    /// <summary>Runs on the UI thread as the effect finishes, however it ends.</summary>
    internal Action? Finished { get; set; }

    private Animation? PlayingFade => Fade is { Completed: false, Canceled: false } fade ? fade : null;

    /// <summary>Has the effect, while it runs, end as by <see cref="Complete"/> once <paramref name="anchor"/> is detached or not effectively visible.</summary>
    internal ParticleEffect EndWith(Visual anchor)
    {
        if (_completion.IsCompleted)
            return this;
        _anchor = anchor;
        anchor.DetachedFromVisualTree += HandleAnchorChanged;
        Animate.AddVisibilityHandler(anchor, HandleAnchorChanged);
        if (!anchor.IsEffectivelyVisible)
            HandleAnchorChanged(null, EventArgs.Empty);
        return this;
    }

    /// <summary>Has the effect, while it runs, stop as by <see cref="Stop"/> once the current engine's <see cref="PrestoDefaults.ReducedMotion"/> is set.</summary>
    internal ParticleEffect StopWhenReduced()
    {
        if (!_completion.IsCompleted)
            _followed = ReducedMotionFollowers.Add(StopIfReduced);
        return this;
    }

    private void StopIfReduced()
    {
        if (_followed!.Defaults.ReducedMotion)
            Stop();
    }

    internal CompositorCanvas? Canvas { get; }

    private double PathTime => Systems.Find(static system => system.Params.Along is not null) is { IsFinished: false } system ? system.PathTime : 0;

    /// <summary>This effect's systems, touched only on the render thread.</summary>
    internal List<ParticleSystem> Systems { get; } = [];

    /// <summary>This effect's formation, touched only on the render thread.</summary>
    internal ParticleFormation? Formation { get; private set; }

    /// <summary>Stops emitting and lets the live particles finish; projectiles still in their delay are dropped, and those in flight go on to land.</summary>
    public ParticleEffect Stop() => Invoke(static system => system.Stop(), static flight => flight.Stop());

    /// <summary>
    /// Moves the origin of every emitter of the effect to <paramref name="origin"/>, in canvas coordinates, on the next frame,
    /// spreading what it emits meanwhile over the way there.
    /// </summary>
    /// <remarks>An emitter that rides <see cref="EmitterParams.Along"/>, a formation, a launched projectile and a completed effect are not moved.</remarks>
    public ParticleEffect MoveTo(Point origin)
    {
        if (_flights.Length == 0)
            Invoke(system => (system.X, system.Y) = (origin.X, origin.Y));
        return this;
    }

    /// <summary>Removes every particle now and completes <see cref="Then"/>.</summary>
    public ParticleEffect Cancel() => Clear(canceled: true);

    private ParticleEffect Clear(bool canceled)
    {
        if (_completion.IsCompleted)
            return this;
        PlayingFade?.Cancel();
        Invoke(static system =>
        {
            system.Paused = false;
            system.Stop();
            system.Clear();
        }, static flight => flight.Cancel(), static formation =>
        {
            formation.Paused = false;
            formation.Clear();
        });
        if (!canceled)
            End?.Invoke();
        Finish(canceled);
        return this;
    }

    /// <summary>
    /// Ends the effect now at its end state: as <see cref="Cancel"/>, with the block of <see cref="Recipes.Assemble"/> shown and
    /// that of <see cref="Recipes.Disintegrate"/> hidden. Under reduced motion it ends what plays instead of the particles.
    /// </summary>
    public ParticleEffect Complete()
    {
        if (_completion.IsCompleted)
            PlayingFade?.Complete();
        return Clear(canceled: false);
    }

    /// <summary>Freezes this effect's particles and emission where they are.</summary>
    public ParticleEffect Pause()
    {
        PlayingFade?.Pause();
        return Invoke(static system => system.Paused = true, formation: static formation => formation.Paused = true);
    }

    /// <summary>Continues after <see cref="Pause"/>.</summary>
    public ParticleEffect Resume()
    {
        PlayingFade?.Resume();
        return Invoke(static system => system.Paused = false, formation: static formation => formation.Paused = false);
    }

    /// <summary>Same as <see cref="Cancel"/>.</summary>
    public ParticleEffect Revert() => Cancel();

    void IRevertible.Revert() => Revert();

    /// <summary>Completes on the UI thread once the last particle dies, or at once after <see cref="Cancel"/> or when nothing was emitted.</summary>
    /// <param name="callback">Invoked synchronously on completion, also when that is by <see cref="Cancel"/>, before the task completes.</param>
    public Task<ParticleEffect> Then(Action<ParticleEffect>? callback = null) => _completion.Then(callback);

    /// <summary>
    /// Completes as <see cref="Then"/> does when the last particle dies, on <see cref="Complete"/> or when the anchor ends the
    /// effect, but is canceled when the effect ends by <see cref="Cancel"/>, <see cref="Revert"/>, a timeline undoing it, a later
    /// <see cref="Recipes.Disintegrate"/> or <see cref="Recipes.Assemble"/> on its block, or its canvas leaving.
    /// </summary>
    /// <param name="cancellationToken">Cancels the wait only; the effect keeps running.</param>
    public Task<ParticleEffect> ThenOrCancel(CancellationToken cancellationToken = default)
    {
        if (_completion.IsCompleted)
            return _canceled ? Task.FromCanceled<ParticleEffect>(new CancellationToken(canceled: true)) : Task.FromResult(this);
        _orCancel ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
        return cancellationToken.CanBeCanceled ? _orCancel.Task.WaitAsync(cancellationToken) : _orCancel.Task;
    }

    /// <summary>Lets the effect be awaited, as <see cref="Then"/>.</summary>
    public TaskAwaiter<ParticleEffect> GetAwaiter() => Then().GetAwaiter();

    /// <summary>Cancels the effect and takes back what it did to its target, for a timeline whose playhead returned before it.</summary>
    internal void Undo()
    {
        Cancel();
        Fade?.Revert();
        Restore?.Invoke();
    }

    bool IReleasable.IsReleased => _completion.IsCompleted;

    private void Finish(bool canceled = false)
    {
        if (_completion.IsCompleted)
            return;
        Canvas!.SceneReleasing -= HandleSceneReleasing;
        if (_followed is { } engine)
            ReducedMotionFollowers.Remove(engine, StopIfReduced);
        if (_anchor is { } anchor)
        {
            anchor.DetachedFromVisualTree -= HandleAnchorChanged;
            Animate.RemoveVisibilityHandler(anchor, HandleAnchorChanged);
            _anchor = null;
        }
        _canceled = canceled;
        Finished?.Invoke();
        _completion.IsCompleted = true;
        if (canceled)
            _orCancel?.SetCanceled();
        else
            _orCancel?.SetResult(this);
        _completion.Resolve();
    }

    private void HandleSceneReleasing() => Cancel();

    // Send priority: after a move to another parent or a hide and show in one turn has settled, before layout and render.
    private void HandleAnchorChanged(object? sender, EventArgs e) => Dispatcher.UIThread.Post(() =>
    {
        if (_anchor is { } anchor && !(anchor.IsAttachedToVisualTree() && anchor.IsEffectivelyVisible))
            Complete();
    }, DispatcherPriority.Send);

    private ParticleEffect Invoke(Action<ParticleSystem> action, Action<ProjectileFlight>? flight = null, Action<ParticleFormation>? formation = null)
    {
        if (_completion.IsCompleted)
            return this;
        Canvas!.Invoke<ParticleScene>(_ =>
        {
            foreach (var system in Systems)
                action(system);
            if (flight is not null)
                Array.ForEach(_flights, flight);
            if (Formation is { } held)
                formation?.Invoke(held);
        });
        return this;
    }
}
