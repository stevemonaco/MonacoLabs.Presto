#if DEBUG
using System.Diagnostics;

namespace MonacoLabs.Presto.Tests;

internal sealed class FailedAssertException(string? message) : Exception(message);

/// <summary>Turns a failed <see cref="Debug.Assert(bool)"/> into a <see cref="FailedAssertException"/> until disposed.</summary>
internal sealed class ThrowingAsserts : TraceListener
{
    private readonly TraceListener[] _previous;

    public ThrowingAsserts()
    {
        _previous = [.. Trace.Listeners.Cast<TraceListener>()];
        Trace.Listeners.Clear();
        Trace.Listeners.Add(this);
    }

    public override void Fail(string? message, string? detailMessage) => throw new FailedAssertException(message);

    public override void Write(string? message) { }

    public override void WriteLine(string? message) { }

    protected override void Dispose(bool disposing)
    {
        Trace.Listeners.Remove(this);
        Trace.Listeners.AddRange(_previous);
        base.Dispose(disposing);
    }
}
#endif
