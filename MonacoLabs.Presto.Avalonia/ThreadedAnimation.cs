using System.Runtime.CompilerServices;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;

namespace MonacoLabs.Presto;

/// <summary>An animation started for an <see cref="AnimationThread"/>: either a UI-thread <see cref="Animation"/> or a <see cref="CompositorAnimation"/>, with the playback they share.</summary>
public sealed class ThreadedAnimation : IRevertible
{
    internal ThreadedAnimation(Animation? uiThread, CompositorAnimation? compositor)
    {
        UIThread = uiThread;
        Compositor = compositor;
    }

    /// <summary>Whether the animation runs on the render thread, so <see cref="Compositor"/> is set rather than <see cref="UIThread"/>.</summary>
    public bool OnCompositor => Compositor != null;

    /// <summary>The animation when it runs on the UI thread, otherwise null.</summary>
    public Animation? UIThread { get; }

    /// <summary>The animation when it runs on the render thread, otherwise null.</summary>
    public CompositorAnimation? Compositor { get; }

    /// <inheritdoc cref="Timer.CurrentTime"/>
    public double CurrentTime => Compositor?.CurrentTime ?? UIThread!.CurrentTime;

    /// <inheritdoc cref="Timer.Progress"/>
    public double Progress
    {
        get => Compositor?.Progress ?? UIThread!.Progress;
        set
        {
            if (Compositor != null)
                Compositor.Progress = value;
            else
                UIThread!.Progress = value;
        }
    }

    /// <inheritdoc cref="Timer.Speed"/>
    public double Speed
    {
        get => Compositor?.Speed ?? UIThread!.Speed;
        set
        {
            if (Compositor != null)
                Compositor.Speed = value;
            else
                UIThread!.Speed = value;
        }
    }

    /// <inheritdoc cref="Timer.Began"/>
    public bool Began => Compositor?.Began ?? UIThread!.Began;

    /// <inheritdoc cref="Timer.Completed"/>
    public bool Completed => Compositor?.Completed ?? UIThread!.Completed;

    /// <inheritdoc cref="Timer.Play"/>
    public ThreadedAnimation Play() => Control(static animation => animation.Play(), static compositor => compositor.Play());

    /// <inheritdoc cref="Timer.Pause"/>
    public ThreadedAnimation Pause() => Control(static animation => animation.Pause(), static compositor => compositor.Pause());

    /// <inheritdoc cref="Timer.Resume"/>
    public ThreadedAnimation Resume() => Control(static animation => animation.Resume(), static compositor => compositor.Resume());

    /// <inheritdoc cref="Timer.Restart"/>
    public ThreadedAnimation Restart() => Control(static animation => animation.Restart(), static compositor => compositor.Restart());

    /// <inheritdoc cref="Timer.Reverse"/>
    public ThreadedAnimation Reverse() => Control(static animation => animation.Reverse(), static compositor => compositor.Reverse());

    /// <inheritdoc cref="Timer.Alternate"/>
    public ThreadedAnimation Alternate() => Control(static animation => animation.Alternate(), static compositor => compositor.Alternate());

    /// <inheritdoc cref="Timer.Seek"/>
    public ThreadedAnimation Seek(double time, bool muteCallbacks = false) =>
        Control(animation => animation.Seek(time, muteCallbacks), compositor => compositor.Seek(time, muteCallbacks));

    /// <summary>Seeks the live animation to its end, firing its <c>OnComplete</c> and resolving <see cref="Then"/>.</summary>
    public ThreadedAnimation Complete() => Control(static animation => animation.Complete(), static compositor => compositor.Complete());

    /// <inheritdoc cref="Timer.Cancel"/>
    public ThreadedAnimation Cancel() => Control(static animation => animation.Cancel(), static compositor => compositor.Cancel());

    /// <inheritdoc cref="Animation.Revert"/>
    public ThreadedAnimation Revert() => Control(static animation => animation.Revert(), static compositor => compositor.Revert());

    void IRevertible.Revert() => Revert();

    /// <summary>Completes when the live animation does.</summary>
    /// <inheritdoc cref="Timer.Then" path="/param"/>
    public async Task<ThreadedAnimation> Then(Action<ThreadedAnimation>? callback = null)
    {
        if (Compositor != null)
            await Compositor.Then(_ => callback?.Invoke(this));
        else
            await UIThread!.Then(_ => callback?.Invoke(this));
        return this;
    }

    /// <summary>Completes when the live animation's <c>ThenOrCancel</c> does, and is canceled when that one is.</summary>
    /// <param name="cancellationToken">Cancels the wait only; the animation keeps playing.</param>
    public async Task<ThreadedAnimation> ThenOrCancel(CancellationToken cancellationToken = default)
    {
        if (Compositor != null)
            await Compositor.ThenOrCancel(cancellationToken);
        else
            await UIThread!.ThenOrCancel(cancellationToken);
        return this;
    }

    /// <inheritdoc cref="Timer.GetAwaiter"/>
    public TaskAwaiter<ThreadedAnimation> GetAwaiter() => Then().GetAwaiter();

    /// <summary>
    /// <see cref="Utils.KeepTime"/> for an animation on either thread: each call reverts the animation the one before returned, and has the new one go on
    /// as long after its creation, every target after its own delay, and back to its start if the old one was on its way there.
    /// </summary>
    internal static Func<AnimatedText, ThreadedAnimation> KeepTime(Func<AnimatedText, ThreadedAnimation> constructor)
    {
        ThreadedAnimation? tracked = null;
        return text =>
        {
            var previous = tracked;
            var (elapsed, back) = previous?.Reached() ?? default;
            previous?.Revert();
            tracked = constructor(text);
            if (previous != null)
                tracked.GoOn(elapsed, back);
            return tracked;
        };
    }

    /// <inheritdoc cref="Timer.WhenEnded"/>
    internal void WhenEnded(Action ended)
    {
        if (Compositor != null)
            Compositor.WhenEnded(ended);
        else
            UIThread!.WhenEnded(ended);
    }

    private ThreadedAnimation Control(Action<Animation> uiThread, Action<CompositorAnimation> compositor)
    {
        if (Compositor != null)
            compositor(Compositor);
        else
            uiThread(UIThread!);
        return this;
    }

    private (double Elapsed, bool Back) Reached()
    {
        if ((UIThread ?? Compositor!.Clock) is not { } clock)
            return default;
        var back = clock._reversed != clock._reverse;
        // A finished clock has stopped counting, and on the render thread may follow the first piece, so only the end it reached counts.
        if (clock.Completed)
            return (back ? 0 : double.PositiveInfinity, back);
        var at = !back ? clock.CurrentTime : double.IsPositiveInfinity(clock.IterationCount) ? clock.IterationTime : clock.Duration - clock.CurrentTime;
        return (at + clock._delay, back);
    }

    private void GoOn(double elapsed, bool back)
    {
        var end = UIThread is { } timer ? timer._delay + timer.Duration : Compositor!.End;
        // Short of the end, which would complete a run that still has to play back.
        elapsed = Math.Min(elapsed, back ? end - 1 : end);
        if (Compositor != null)
        {
            Compositor.Move(model => model.Seek(model.CurrentTime + elapsed));
            if (back)
                Compositor.Reverse();
            return;
        }
        UIThread!.Seek(UIThread.CurrentTime + elapsed);
        if (back)
            UIThread.Reverse();
        // Starting a timer puts it a frame ahead, which every new width of a resize would add to.
        UIThread.ResetTime();
    }
}
