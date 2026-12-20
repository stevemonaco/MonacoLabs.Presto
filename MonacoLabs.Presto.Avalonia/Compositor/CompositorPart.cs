namespace MonacoLabs.Presto.Compositor;

/// <summary>The targets of a <see cref="CompositorAnimation"/> that keep time together: one visual, or all of its glyphs, words and lines.</summary>
internal abstract class CompositorPart
{
    /// <summary>The playback model, which ticks on the UI thread and fires the callbacks.</summary>
    public abstract Timer Clock { get; }

    /// <summary>Whether a track is still on one of its targets, which a finished one is until it is released.</summary>
    public abstract bool Running { get; }

    /// <summary>Whether any of its targets is past its delay.</summary>
    public virtual bool Underway => Clock.Began;

    public abstract void Start();

    public abstract void Pause();

    public abstract void Resume();

    public abstract void Cancel();

    public abstract void Revert();

    /// <summary>Moves the clock where <paramref name="move"/> puts it, and what is drawn with it.</summary>
    public abstract void Move(Action<Timer> move);

    public abstract void OnComplete(Timer finished);
}
