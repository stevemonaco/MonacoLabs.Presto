namespace MonacoLabs.Presto;

/// <summary>What <c>Then</c> waits on in a handle that completes only once.</summary>
internal sealed class Completion<T>(T handle)
{
    private readonly TaskCompletionSource<T> _done = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Action<T>? _onResolve;

    /// <summary>Set by the handle before <see cref="Resolve"/>, so that a callback already sees it complete.</summary>
    public bool IsCompleted { get; set; }

    /// <summary>Runs <paramref name="callback"/> and completes the task on <see cref="Resolve"/>, or at once when complete.</summary>
    public Task<T> Then(Action<T>? callback)
    {
        if (IsCompleted)
        {
            callback?.Invoke(handle);
            return Task.FromResult(handle);
        }
        _onResolve += callback;
        return _done.Task;
    }

    /// <summary>Runs the callbacks, then completes the task even when one of them throws.</summary>
    public void Resolve()
    {
        try
        {
            _onResolve?.Invoke(handle);
        }
        finally
        {
            _done.SetResult(handle);
        }
    }
}
