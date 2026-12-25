using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Logging;
using Avalonia.Media;
using MonacoLabs.Presto.Effects;
using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Transforms;

namespace MonacoLabs.Presto;

/// <summary>Reads <see cref="PrestoAvalonia.ThreadProperty"/> for a trigger, arrival or exit about to play, notes a fallback to the UI thread, and tells which animations of an element have to share one.</summary>
internal static class ThreadChoice
{
    /// <summary>The <c>HostLifetime</c> an element's own arrivals, exits, triggers and states play with, the instance telling them from animations started through code.</summary>
    public static readonly object Own = WhenDetached.Continue;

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
        if (thread != AnimationThread.PreferCompositor)
            return thread == AnimationThread.Compositor;
        if (PrestoAvalonia.FallbackReason(ghost, parameters) is not { } reason)
            return true;
        NoteFallback(element, builder, origin, reason);
        return false;
    }

    /// <summary>
    /// Whether an animation of <paramref name="properties"/>, about to play on <paramref name="control"/>, has to join what it combines with on the UI
    /// thread: a <see cref="Motion"/> state there, or an animation that moves the element or left it away from rest. It is no fallback, so it is not noted.
    /// </summary>
    public static bool JoinsUIThread(Control control, AnimationThread thread, IEnumerable<string> properties) =>
        thread == AnimationThread.PreferCompositor && (Motion.TrackerOf(control)?.Moves(properties) == true || StateLoan.On(control).Any(loan => loan.Combines(properties)));

    /// <summary>
    /// Moves the arrival, held exit and <see cref="Animate"/> triggers of <paramref name="control"/> on the compositor that combine with an
    /// animation of <paramref name="starting"/>, about to play on the UI thread, there too, from where they are drawn.
    /// </summary>
    public static void JoinUIThread(Control control, IEnumerable<string> starting)
    {
        Presence.TrackerOf(control)?.JoinUIThread(starting);
        Animate.JoinUIThread(control, starting);
    }

    public static bool IsOwn(Timer animation) => ReferenceEquals(animation._hostLifetime, Own);

    /// <summary>
    /// Whether two animations of <paramref name="target"/>, given by the properties they move, combine and so have to share a thread: both
    /// move a transform, or both animate its opacity, its scrim or the same brush property.
    /// </summary>
    public static bool Combine(Visual target, IEnumerable<string> first, IEnumerable<string> second)
    {
        foreach (var name in first)
        {
            if (Combined(target, name) is not { } property)
                continue;
            foreach (var other in second)
            {
                if (Equals(Combined(target, other), property))
                    return true;
            }
        }
        return false;
    }

    /// <summary>What an animation of <paramref name="name"/> writes that another can combine with, the render transform for every transform shorthand and the name for the scrim, or null.</summary>
    public static object? Combined(Visual target, string name)
    {
        if (TransformShorthands.Parse(name) != null)
            return Visual.RenderTransformProperty;
        if (name == EffectShorthands.Scrim)
            return name;
        var property = AvaloniaObjectTargetAdapter.ResolveProperty(target.GetType(), name);
        return property == Visual.OpacityProperty || property?.PropertyType == typeof(IBrush) ? property : null;
    }

    // XAML has no handle to ask for the thread it got. Once per builder and reason, so a list of arrivals sharing one logs once.
    [Conditional("DEBUG")]
    public static void NoteFallback(Visual target, AnimationBuilder builder, string origin, string? reason)
    {
        if (reason is null || !s_noted.GetValue(builder, static _ => []).Add(reason))
            return;
        Logger.TryGet(LogEventLevel.Warning, LogArea.Animations)?.Log(
            target,
            "Presto plays an animation of this {Type} ({Origin}) on the UI thread although its Thread prefers the compositor, which has no counterpart for {Reason}.",
            target.GetType().Name,
            origin,
            reason);
    }
}
