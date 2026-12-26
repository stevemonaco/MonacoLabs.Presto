using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Logging;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Transforms;

namespace MonacoLabs.Presto.Compositor;

/// <summary>
/// Upstream's <c>WAAPIAnimationsLookups</c>: which <see cref="ICompositorTrackOwner"/> drives each composition property of
/// each visual, a brush property counting as one property of its own. Starting a track takes the property over from whoever
/// held it, exactly as <c>addWAAPIAnimation</c> removes the animation it replaces, and an animation left with no tracks cancels.
/// </summary>
/// <remarks>
/// Compositor-only, as upstream's lookups are: UI-thread tweens compose through the core's own replace lookups and know
/// nothing of this. A finished track keeps holding its end value on the server, upstream's <c>persist</c>, so entries live
/// until the animation is canceled, reverted or replaced rather than until it completes.
/// </remarks>
internal static class CompositorRegistry
{
    private static readonly ConditionalWeakTable<Visual, Dictionary<(CompositorTrackKind Kind, AvaloniaProperty? Brush), ICompositorTrackOwner>> s_held = new();

    /// <summary>Hands <paramref name="kind"/> (the composition brush of <paramref name="brush"/>) on <paramref name="visual"/> to <paramref name="owner"/>, releasing whoever held it.</summary>
    public static void Take(Visual visual, CompositorTrackKind kind, ICompositorTrackOwner owner, AvaloniaProperty? brush = null)
    {
        var held = s_held.GetValue(visual, static _ => []);
        // A layout transition retakes the property it already holds on every layout pass, which must not release itself.
        if (held.TryGetValue((kind, brush), out var holder) && !ReferenceEquals(holder, owner))
            holder.Release(visual, kind, brush);
        held[(kind, brush)] = owner;
        if (MovesOrFades(kind))
            ConnectorEnd.Moved(visual);
    }

    /// <summary>Whoever drives <paramref name="kind"/> (the composition brush of <paramref name="brush"/>) on <paramref name="visual"/>, if anyone.</summary>
    public static ICompositorTrackOwner? Holder(Visual visual, CompositorTrackKind kind, AvaloniaProperty? brush = null) =>
        s_held.TryGetValue(visual, out var held) ? held.GetValueOrDefault((kind, brush)) : null;

    /// <summary>Drops <paramref name="owner"/>'s claim on <paramref name="kind"/> (the composition brush of <paramref name="brush"/>), if it still holds it.</summary>
    public static void Drop(Visual visual, CompositorTrackKind kind, ICompositorTrackOwner owner, AvaloniaProperty? brush = null)
    {
        if (!s_held.TryGetValue(visual, out var held) || !held.TryGetValue((kind, brush), out var holder) || holder != owner)
            return;
        held.Remove((kind, brush));
        if (MovesOrFades(kind))
            ConnectorEnd.Moved(visual);
    }

    /// <summary>
    /// Releases every compositor animation driving <paramref name="visual"/>, or only the one driving <paramref name="kind"/>
    /// (the composition brush of <paramref name="brush"/>) when one is named.
    /// </summary>
    public static void Release(Visual visual, CompositorTrackKind? kind, AvaloniaProperty? brush = null)
    {
        if (!s_held.TryGetValue(visual, out var held))
            return;
        // Releasing drops the claim, so the entries are copied first.
        foreach (var ((heldKind, heldBrush), owner) in held.ToArray())
        {
            if (kind == null || (heldKind == kind && heldBrush == brush))
                owner.Release(visual, heldKind, heldBrush);
        }
    }

    /// <summary>Warns when <paramref name="kind"/> starts on a visual the transform shorthands already drive, unless both sides are the element's <paramref name="own"/> motion.</summary>
    [Conditional("DEBUG")]
    public static void WarnIfShorthandsDrive(Visual visual, CompositorTrackKind kind, bool own)
    {
        if (IsTransform(kind) && RenderTransformComposer.Animates(visual, exceptOwn: own))
            Warn(visual, kind.ToString());
    }

    /// <summary>Warns when <paramref name="shorthand"/> starts on a visual a compositor animation already drives, unless both sides are the element's <paramref name="own"/> motion.</summary>
    [Conditional("DEBUG")]
    public static void WarnIfCompositorDrives(Visual visual, TransformShorthand shorthand, bool own)
    {
        if (!s_held.TryGetValue(visual, out var held))
            return;
        foreach (var (key, holder) in held)
        {
            if (!IsTransform(key.Kind) || (own && holder is LayoutTransition or CompositorAnimation { IsOwn: true }))
                continue;
            Warn(visual, shorthand.ToString());
            return;
        }
    }

    public static bool MovesOrFades(CompositorTrackKind kind) => kind is not (CompositorTrackKind.Brush or CompositorTrackKind.Scrim);

    private static bool IsTransform(CompositorTrackKind kind) => kind is not (CompositorTrackKind.Opacity or CompositorTrackKind.Brush or CompositorTrackKind.Scrim);

    private static void Warn(Visual visual, string property) =>
        Logger.TryGet(LogEventLevel.Warning, LogArea.Animations)?.Log(
            visual,
            "Presto animates '{Property}' of this {Type} on the compositor and on the UI thread at once; the render transform and the composition transform multiply rather than replace each other.",
            property,
            visual.GetType().Name);
}
