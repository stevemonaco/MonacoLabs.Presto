namespace MonacoLabs.Presto;

/// <summary>A timeline's children in playback order, for <c>foreach</c> without allocating; see <see cref="Timer.Children"/>.</summary>
public readonly struct TimerChildren
{
    private readonly Timer _timer;

    internal TimerChildren(Timer timer) => _timer = timer;

    /// <summary>Starts at the first child.</summary>
    public Enumerator GetEnumerator() => new(_timer._head);

    /// <summary>Walks the child list from its head.</summary>
    public struct Enumerator
    {
        private Timer? _next;

        internal Enumerator(Timer? head) => _next = head;

        /// <summary>The child at the current position.</summary>
        public Timer Current { get; private set; } = null!;

        /// <summary>Advances to the next child, returning false past the last one.</summary>
        public bool MoveNext()
        {
            if (_next == null)
                return false;
            Current = _next;
            _next = _next._next;
            return true;
        }
    }
}
