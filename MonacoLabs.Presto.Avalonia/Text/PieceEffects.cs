namespace MonacoLabs.Presto.Text;

/// <summary>The effects registered over the pieces of <paramref name="owner"/>, run again each time it replaces them.</summary>
internal sealed class PieceEffects<T>(T owner)
{
    // An effect returns either an Action to undo it or a Timer that keeps running, as upstream's effectsCleanups holds both.
    private readonly List<Entry> _effects = [];

    /// <summary>Registers <paramref name="effect"/>, running it now when the pieces are <paramref name="ready"/>.</summary>
    public void Add(Func<T, object?> effect, bool ready)
    {
        var added = new Entry(effect);
        _effects.Add(added);
        if (ready) added.Cleanup = effect(owner);
    }

    /// <summary>Forgets <paramref name="effect"/> without undoing it; it may be the one running.</summary>
    public void Remove(Func<T, object?> effect) => _effects.RemoveAll(added => added.Effect == effect);

    public void Run()
    {
        foreach (var added in _effects.ToArray()) added.Cleanup = added.Effect(owner);
    }

    public void Clean(bool reverting = false)
    {
        foreach (var added in _effects.ToArray())
        {
            // A timer is reverted and re-timed by KeepTime on the next run, so only a full revert ends it here.
            if (added.Cleanup is Action cleanup) cleanup();
            else if (reverting && added.Cleanup is Timer timer) timer.Revert();
            added.Cleanup = null;
        }
    }

    private sealed class Entry(Func<T, object?> effect)
    {
        public Func<T, object?> Effect => effect;

        public object? Cleanup { get; set; }
    }
}
