namespace MonacoLabs.Presto.Draggables;

/// <summary>What a draggable does when its release settles over no drop zone.</summary>
public enum DropMiss
{
    /// <summary>The target stays where it came to rest; a carried copy fades out there.</summary>
    Stay,

    /// <summary>
    /// The target springs back to where it was grabbed, with the release spring; a carried copy to its source as drawn then,
    /// or it fades where that is gone, recycled or out of view, and under <see cref="PrestoDefaults.ReducedMotion"/>.
    /// </summary>
    ReturnHome,
}
