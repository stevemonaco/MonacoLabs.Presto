using System.Runtime.CompilerServices;
using Avalonia;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.Targets;

/// <summary>
/// Maps a tween target back to the <see cref="Visual"/> it draws on, for <see cref="DetachTracker"/> and inspectors: a
/// visual is its own owner, and the brushes and transforms the bridge creates for a visual are recorded as they are made.
/// Split text pieces are visuals inside their block, and a <see cref="GlyphPiece"/> knows its control, so they need no record.
/// </summary>
internal static class TargetOwner
{
    private static readonly ConditionalWeakTable<object, WeakReference<Visual>> s_owners = new();

    public static Visual? Find(object target) =>
        target as Visual ?? (target as GlyphPiece)?.Owner ?? (s_owners.TryGetValue(target, out var owner) && owner.TryGetTarget(out var visual) ? visual : null);

    public static void Record(object owned, object owner)
    {
        if (owner is Visual visual)
            s_owners.AddOrUpdate(owned, new WeakReference<Visual>(visual));
    }
}
