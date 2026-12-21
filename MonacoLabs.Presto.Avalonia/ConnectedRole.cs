namespace MonacoLabs.Presto;

/// <summary>Which way an element with a <see cref="Connected.KeyProperty"/> flies.</summary>
public enum ConnectedRole
{
    /// <summary>Flies in when it arrives, and gives its place to the next arrival.</summary>
    Both,

    /// <summary>Gives its place to the next arrival and never flies in, as a splash screen does.</summary>
    Source,

    /// <summary>Flies in and never gives its place away, so the view it is in shows at rest when it is rebuilt.</summary>
    Destination,
}
