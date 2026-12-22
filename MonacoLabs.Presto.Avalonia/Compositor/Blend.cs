namespace MonacoLabs.Presto.Compositor;

/// <summary>How a drawing's colors combine with what is under it.</summary>
public enum Blend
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
