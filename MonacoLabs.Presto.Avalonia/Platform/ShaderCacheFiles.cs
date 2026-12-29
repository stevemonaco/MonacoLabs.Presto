using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace MonacoLabs.Presto.Platform;

/// <summary>
/// Compiled shaders on disk, one file per key, all loaded into memory in the background when constructed. A file it cannot read or
/// that is damaged is a miss, and one it cannot write is dropped, so nothing here throws once constructed.
/// </summary>
internal sealed class ShaderCacheFiles
{
    internal const string Extension = ".shadercache";
    private const long MaxBytes = 8 * 1024 * 1024;

    private readonly string _directory;
    private readonly long _maxBytes;
    private readonly ConcurrentDictionary<string, byte[]> _values = new();
    private readonly Lock _queueing = new();
    private volatile bool _loaded;

    public ShaderCacheFiles(string directory, long maxBytes = MaxBytes)
    {
        _directory = Path.GetFullPath(directory);
        _maxBytes = maxBytes;
        Settled = Task.Run(Load);
    }

    /// <summary>Completes once the files are loaded and the writes asked for so far are done, for tests.</summary>
    internal Task Settled { get; private set; }

    /// <summary>The value of <paramref name="key"/>, from its file only while the files are still loading, or null.</summary>
    public byte[]? Read(ReadOnlySpan<byte> key)
    {
        var name = NameOf(key);
        return _values.TryGetValue(name, out var value) ? value : _loaded ? null : LoadFile(name);
    }

    /// <summary>Writes the file on the thread pool, since the render thread is the one that calls.</summary>
    public void Write(ReadOnlySpan<byte> key, ReadOnlySpan<byte> value)
    {
        var name = NameOf(key);
        var bytes = value.ToArray();
        _values[name] = bytes;
        lock (_queueing)
            Settled = Settled.ContinueWith(_ => Save(name, bytes), TaskScheduler.Default);
    }

    private void Load()
    {
        try
        {
            var directory = new DirectoryInfo(_directory);
            if (!directory.Exists)
                return;
            var kept = 0L;
            foreach (var file in directory.GetFiles("*" + Extension).OrderByDescending(static file => file.LastWriteTimeUtc))
            {
                kept += file.Length;
                if (kept > _maxBytes)
                    file.Delete();
                else
                    LoadFile(Path.GetFileNameWithoutExtension(file.Name));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
        finally
        {
            _loaded = true;
        }
    }

    private byte[]? LoadFile(string name)
    {
        try
        {
            var path = PathOf(name);
            if (!File.Exists(path))
                return null;
            var file = File.ReadAllBytes(path);
            if (file.Length <= SHA256.HashSizeInBytes)
                return null;
            var value = file[SHA256.HashSizeInBytes..];
            // A shader compiled since the launch is newer than its file.
            return file.AsSpan(0, SHA256.HashSizeInBytes).SequenceEqual(SHA256.HashData(value)) ? _values.GetOrAdd(name, value) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void Save(string name, byte[] value)
    {
        try
        {
            Directory.CreateDirectory(_directory);
            // Moved into place, so another process never reads half a file.
            var temporary = PathOf(Guid.NewGuid().ToString("N"));
            using (var file = File.Create(temporary))
            {
                file.Write(SHA256.HashData(value));
                file.Write(value);
            }
            File.Move(temporary, PathOf(name), overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static string NameOf(ReadOnlySpan<byte> key) => Convert.ToHexString(SHA256.HashData(key));

    private string PathOf(string name) => Path.Combine(_directory, name + Extension);
}
