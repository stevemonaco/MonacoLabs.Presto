using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace PrestoGallery.Showcase.Pages;

/// <summary>Where the world's land is, read from the equirectangular <c>Assets/Globe/land.png</c>.</summary>
internal sealed class LandMask
{
    private readonly bool[] _land;
    private readonly int _width;
    private readonly int _height;

    private LandMask(Bitmap bitmap)
    {
        (_width, _height) = (bitmap.PixelSize.Width, bitmap.PixelSize.Height);
        _land = new bool[_width * _height];

        // Copied through a known format, since what a 1-bit PNG decodes to is up to the backend.
        using var pixels = new WriteableBitmap(bitmap.PixelSize, new Vector(96, 96), PixelFormat.Rgba8888, AlphaFormat.Premul);
        using var locked = pixels.Lock();
        bitmap.CopyPixels(locked);
        for (var i = 0; i < _land.Length; i++)
            _land[i] = Marshal.ReadByte(locked.Address, (i / _width * locked.RowBytes) + (i % _width * 4)) > 127;
    }

    /// <summary>The mask, read on first use, which must be on the UI thread.</summary>
    public static LandMask World => field ??= Load();

    /// <summary>Whether a place, in degrees, is land; the longitude wraps and the latitude stops at the poles.</summary>
    public bool IsLand(double latitude, double longitude)
    {
        var column = (int)Math.Floor((longitude + 180) / 360 * _width) % _width;
        if (column < 0)
            column += _width;
        var row = Math.Clamp((int)((90 - latitude) / 180 * _height), 0, _height - 1);
        return _land[(row * _width) + column];
    }

    private static LandMask Load()
    {
        using var stream = AssetLoader.Open(new Uri("avares://PrestoGallery/Assets/Globe/land.png"));
        using var bitmap = new Bitmap(stream);
        return new(bitmap);
    }
}
