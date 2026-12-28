using Avalonia.Controls;

namespace MonacoLabs.Presto.Compositor;

/// <summary>
/// What runs on render-thread engines, in the order its hosts reported it, for inspectors. UI thread only: an entry says what
/// is attached, not whether its engine is awake.
/// </summary>
internal static class RenderThreadWork
{
    /// <summary>In the order the hosts reported; a host may have been collected since <see cref="Version"/> was last read.</summary>
    internal static readonly List<Entry> Entries = [];

    private static int s_version;

    /// <summary>Moves on with every change, a collected host included, so a poller can tell that nothing changed.</summary>
    internal static int Version
    {
        get
        {
            Prune();
            return s_version;
        }
    }

    /// <summary>Lists <paramref name="host"/> last, dropping the entry it had when it is listed already.</summary>
    internal static void Report(Control host, Kind kind, string name)
    {
        Remove(host);
        Entries.Add(new Entry(kind, name, new WeakReference<Control>(host)));
        s_version++;
    }

    internal static void Remove(Control host)
    {
        if (Entries.RemoveAll(entry => !entry.Host.TryGetTarget(out var listed) || listed == host) > 0)
            s_version++;
    }

    private static void Prune()
    {
        if (Entries.RemoveAll(static entry => !entry.Host.TryGetTarget(out _)) > 0)
            s_version++;
    }

    internal enum Kind
    {
        Scene,
        Lottie,
    }

    internal readonly record struct Entry(Kind Kind, string Name, WeakReference<Control> Host);
}
