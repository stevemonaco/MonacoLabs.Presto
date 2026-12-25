namespace MonacoLabs.Presto.Diagnostics;

/// <summary>Process-wide diagnostics state shared by every engine.</summary>
public static class PrestoDiagnostics
{
    private static readonly Lock s_lock = new();
    private static readonly List<WeakReference<EngineDiagnostics>> s_enabled = [];
    private static bool s_anyEnabled;

    [ThreadStatic]
    private static string? s_origin;

    /// <summary>True while any engine has <see cref="EngineDiagnostics.Enabled"/> set.</summary>
    public static bool Active => Volatile.Read(ref s_anyEnabled) && HasLiveEnabled();

    /// <summary>Whether root timers record a <see cref="Timer.CreationTrace"/>; honored only while their engine's diagnostics are enabled.</summary>
    public static bool CaptureCreationTrace { get; set; }

    internal static string? CurrentOrigin => s_origin;

    /// <summary>Tags the root timers created on this thread with <paramref name="origin"/> until the returned handle is disposed; a no-op while not <see cref="Active"/>.</summary>
    public static OriginScope Origin(string origin)
    {
        if (!Active)
            return default;
        var previous = s_origin;
        s_origin = origin;
        return new OriginScope(previous);
    }

    internal static void RestoreOrigin(string? previous) => s_origin = previous;

    internal static void EngineToggled(EngineDiagnostics diagnostics, bool enabled)
    {
        var becameActive = false;
        lock (s_lock)
        {
            s_enabled.RemoveAll(r => !r.TryGetTarget(out var target) || ReferenceEquals(target, diagnostics));
            if (enabled)
            {
                becameActive = s_enabled.Count == 0;
                s_enabled.Add(new(diagnostics));
            }
            Volatile.Write(ref s_anyEnabled, s_enabled.Count > 0);
        }
        if (becameActive)
            EaseParser.NameCached();
    }

    private static bool HasLiveEnabled()
    {
        lock (s_lock)
        {
            s_enabled.RemoveAll(static r => !r.TryGetTarget(out _));
            if (s_enabled.Count > 0)
                return true;
            Volatile.Write(ref s_anyEnabled, false);
            return false;
        }
    }
}
