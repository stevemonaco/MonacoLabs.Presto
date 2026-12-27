namespace MonacoLabs.Presto.Controls;

/// <summary>How the user asked to dismiss an overlay.</summary>
public enum DismissReason
{
    /// <summary>The Escape key.</summary>
    Escape,

    /// <summary>The platform's back request.</summary>
    Back,

    /// <summary>A tap on the scrim.</summary>
    Scrim,

    /// <summary>A drag released where the overlay would close.</summary>
    Drag,
}
