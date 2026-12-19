using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Logging;

namespace MonacoLabs.Presto;

/// <summary>Reads <see cref="PrestoAvalonia.ThreadProperty"/> for a trigger, arrival or exit about to play, and notes a fallback to the UI thread.</summary>
internal static class ThreadChoice
{
    private static readonly ConditionalWeakTable<AnimationBuilder, HashSet<string>> s_noted = new();

    /// <summary>
    /// Whether <paramref name="target"/> asks for the render thread and, under <see cref="AnimationThread.PreferCompositor"/>,
    /// the compositor carries <paramref name="parameters"/>, which <paramref name="builder"/> resolved to.
    /// </summary>
    public static bool IsCompositor(Visual target, AnimationBuilder builder, AnimationParams parameters, string origin) =>
        IsCompositor(PrestoAvalonia.GetThread(target), target, target, builder, parameters, origin);

    /// <summary>The same for an exit on <paramref name="ghost"/>, with the <paramref name="thread"/> read from <paramref name="element"/> as it left, which the fallback note names.</summary>
    public static bool IsCompositor(AnimationThread thread, Visual element, Visual ghost, AnimationBuilder builder, AnimationParams parameters, string origin)
    {
        if (thread != AnimationThread.PreferCompositor) return thread == AnimationThread.Compositor;
        if (PrestoAvalonia.FallbackReason(ghost, parameters) is not { } reason) return true;
        NoteFallback(element, builder, origin, reason);
        return false;
    }

    // XAML has no handle to ask for the thread it got. Once per builder and reason, so a list of arrivals sharing one logs once.
    [Conditional("DEBUG")]
    public static void NoteFallback(Visual target, AnimationBuilder builder, string origin, string reason)
    {
        if (!s_noted.GetValue(builder, static _ => []).Add(reason)) return;
        Logger.TryGet(LogEventLevel.Warning, LogArea.Animations)?.Log(
            target,
            "Presto plays an animation of this {Type} ({Origin}) on the UI thread although its Thread prefers the compositor, which has no counterpart for {Reason}.",
            target.GetType().Name,
            origin,
            reason);
    }
}
