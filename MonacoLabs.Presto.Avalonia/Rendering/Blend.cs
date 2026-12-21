namespace MonacoLabs.Presto.Rendering;

/// <summary>How a drawing's colors combine with what is under it.</summary>
internal enum Blend
{
    /// <summary>Drawn over what is under it, by its alpha.</summary>
    Normal,

    /// <summary>Added to it, clamped at white.</summary>
    Add,

    /// <summary>Brightens it without clamping.</summary>
    Screen,

    /// <summary>Darkens it.</summary>
    Multiply,
}
