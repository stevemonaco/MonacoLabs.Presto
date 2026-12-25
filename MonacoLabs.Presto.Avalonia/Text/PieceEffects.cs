namespace MonacoLabs.Presto.Text;

/// <summary>The effects registered over the pieces of <paramref name="owner"/>, run again each time it replaces them.</summary>
internal sealed class PieceEffects<T>(T owner)
{
    // An effect returns an Action to undo it, or a Timer or ThreadedAnimation that keeps running, as upstream's effectsCleanups holds both.
    private readonly List<Entry> _effects = [];

    /// <summary>Registers <paramref name="effect"/>, running it now when the pieces are <paramref name="ready"/>.</summary>
    public void Add(Func<T, object?> effect, bool ready) => Add(effect, effect, ready);

    /// <summary>Registers <paramref name="effect"/> under <paramref name="key"/>, the caller's delegate it wraps.</summary>
    public void Add(Delegate key, Func<T, object?> effect, bool ready)
    {
        var added = new Entry(key, effect);
        _effects.Add(added);
        if (ready)
            added.Cleanup = effect(owner);
    }

    /// <summary>Forgets the effect registered under <paramref name="key"/> without undoing it; it may be the one running.</summary>
    public void Remove(Delegate key) => _effects.RemoveAll(added => added.Key.Equals(key));

    /// <summary>Forgets the effect registered under <paramref name="key"/> and undoes its current run.</summary>
    public void Undo(Delegate key)
    {
        foreach (var added in _effects.ToArray())
        {
            if (!added.Key.Equals(key))
                continue;
            _effects.Remove(added);
            Clean(added, reverting: true);
        }
    }

    public void Run()
    {
        foreach (var added in _effects.ToArray())
        {
            // An effect may remove a later one as it runs.
            if (_effects.Contains(added))
                added.Cleanup = added.Effect(owner);
        }
    }

    public void Clean(bool reverting = false)
    {
        foreach (var added in _effects.ToArray())
            Clean(added, reverting);
    }

    private static void Clean(Entry added, bool reverting)
    {
        // A timer or animation is reverted and re-timed by KeepTime on the next run, so only a full revert ends it here.
        switch (added.Cleanup)
        {
            case Action cleanup:
                cleanup();
                break;
            case Timer timer when reverting:
                timer.Revert();
                break;
            case ThreadedAnimation animation when reverting:
                animation.Revert();
                break;
        }
        added.Cleanup = null;
    }

    private sealed class Entry(Delegate key, Func<T, object?> effect)
    {
        public Delegate Key => key;

        public Func<T, object?> Effect => effect;

        public object? Cleanup { get; set; }
    }
}
