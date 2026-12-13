namespace MonacoLabs.Presto;

/// <summary>
/// A raise-only signal carrying a <typeparamref name="T"/> that a view model exposes as a property. It holds no value:
/// <see cref="Raise"/> reaches only the subscribers present when it starts.
/// </summary>
public sealed class Cue<T> : IObservable<T>, ICueSource
{
    private Subscription[] _subscriptions = [];

    /// <summary>Notifies the current subscribers, in subscription order, with <paramref name="value"/>.</summary>
    public void Raise(T value)
    {
        foreach (var subscription in _subscriptions)
            subscription.Observer.OnNext(value);
    }

    /// <inheritdoc/>
    public IDisposable Subscribe(IObserver<T> observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        return Add(new Subscription(this, observer));
    }

    IDisposable ICueSource.Subscribe(Action<object?> sink) => Add(new Subscription(this, new SinkObserver(sink)));

    private Subscription Add(Subscription subscription)
    {
        Subscription[] current;
        do
            current = _subscriptions;
        while (Interlocked.CompareExchange(ref _subscriptions, [.. current, subscription], current) != current);
        return subscription;
    }

    private void Remove(Subscription subscription)
    {
        Subscription[] current, next;
        do
        {
            current = _subscriptions;
            var index = Array.IndexOf(current, subscription);
            if (index < 0)
                return;
            next = new Subscription[current.Length - 1];
            Array.Copy(current, next, index);
            Array.Copy(current, index + 1, next, index, next.Length - index);
        }
        while (Interlocked.CompareExchange(ref _subscriptions, next, current) != current);
    }

    private sealed class Subscription(Cue<T> cue, IObserver<T> observer) : IDisposable
    {
        public readonly IObserver<T> Observer = observer;

        public void Dispose() => cue.Remove(this);
    }

    private sealed class SinkObserver(Action<object?> sink) : IObserver<T>
    {
        public void OnNext(T value) => sink(value);
        public void OnCompleted() { }
        public void OnError(Exception error) { }
    }
}
