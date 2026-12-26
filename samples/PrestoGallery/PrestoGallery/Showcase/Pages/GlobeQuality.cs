namespace PrestoGallery.Showcase.Pages;

/// <summary>Judges from its frame times when a scene should draw less.</summary>
internal sealed class GlobeQuality
{
    private const double Window = 2000;
    private const double LongFrame = 22;
    private const double Gap = 250;

    private double _elapsed;
    private int _frames;
    private int _long;

    /// <summary>Takes the time since the last frame, in milliseconds, and says whether most frames of the last two seconds ran long.</summary>
    public bool RanLong(double frame)
    {
        // A pause, such as a hidden app, says nothing about the speed of the frames around it.
        if (frame > Gap)
        {
            (_elapsed, _frames, _long) = (0, 0, 0);
            return false;
        }
        _elapsed += frame;
        _frames++;
        if (frame > LongFrame)
            _long++;
        if (_elapsed < Window)
            return false;
        var ranLong = _long * 2 > _frames;
        (_elapsed, _frames, _long) = (0, 0, 0);
        return ranLong;
    }
}
