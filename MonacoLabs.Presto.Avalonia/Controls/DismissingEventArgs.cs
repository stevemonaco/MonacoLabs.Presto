using System.ComponentModel;

namespace MonacoLabs.Presto.Controls;

/// <summary>A user's request to dismiss an overlay; setting <see cref="CancelEventArgs.Cancel"/> refuses it.</summary>
public sealed class DismissingEventArgs : CancelEventArgs
{
    internal DismissingEventArgs(DismissReason reason) => Reason = reason;

    /// <summary>How the user asked.</summary>
    public DismissReason Reason { get; }
}
