using Avalonia.Media.Imaging;

namespace MonacoLabs.Presto.Rendering;

/// <summary>
/// A bitmap that source programs sample, kept by a host per bitmap and render scaling and retained by each of its draw operations.
/// The backend's copy of its pixels is made once, on the thread that renders, and released with the last reference.
/// </summary>
/// <remarks>The bitmap itself is not disposed: its owner keeps it alive while any reference is held.</remarks>
internal sealed class SourceImage(Bitmap bitmap) : IDisposable
{
    private int _references = 1;
    private IDisposable? _copy;
    private int _copies;

    public Bitmap Bitmap => bitmap;

    /// <summary>The backend's copy of the pixels, or null before the first draw and after the release.</summary>
    internal IDisposable? Copy => _copy;

    /// <summary>How many copies backends have kept of the pixels.</summary>
    internal int Copies => _copies;

    /// <summary>The backend's copy of the pixels, made by <paramref name="copy"/> on the first call; of two first calls at once, one copy is kept.</summary>
    public IDisposable CopyWith(Func<Bitmap, IDisposable> copy)
    {
        if (Volatile.Read(ref _copy) is { } kept)
            return kept;
        var made = copy(bitmap);
        if (Interlocked.CompareExchange(ref _copy, made, null) is { } winner)
        {
            made.Dispose();
            return winner;
        }
        Interlocked.Increment(ref _copies);
        return made;
    }

    /// <summary>Adds a reference, which the holder disposes.</summary>
    public SourceImage Retain()
    {
        Interlocked.Increment(ref _references);
        return this;
    }

    public void Dispose()
    {
        if (Interlocked.Decrement(ref _references) == 0)
            Interlocked.Exchange(ref _copy, null)?.Dispose();
    }
}
