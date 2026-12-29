using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace PrestoGallery.Showcase.Cards;

/// <summary>
/// The printed part of a card: whatever lies under its foil, drawn at <see cref="Face"/>'s size. It is kept as a bitmap, as each
/// figure is, so a card that tilts does not draw its hundreds of shapes again every frame.
/// </summary>
public abstract class CardArt : Control
{
    public static readonly Size Face = new(260, 364);

    private const double Corner = 16;

    protected CardArt()
    {
        Width = Face.Width;
        Height = Face.Height;
        CacheMode = new BitmapCache();
    }

    public sealed override void Render(DrawingContext context)
    {
        using var clip = context.PushClip(new RoundedRect(new Rect(Face), Corner));
        Draw(context, new Rect(Face));
    }

    protected abstract void Draw(DrawingContext context, Rect face);

    /// <summary>Light spreading from <paramref name="center"/> over the circle of <paramref name="radius"/> around it.</summary>
    protected static void Glow(DrawingContext context, Point center, double radius, params (string Color, double At)[] stops) =>
        context.DrawEllipse(Pigment.Radial(stops), null, center, radius, radius);

    /// <summary>A seeded scatter of small stars, so every launch prints the same sky.</summary>
    protected static void Sky(DrawingContext context, int seed, int count, Rect area, Func<Point, bool>? keep = null)
    {
        var random = new Random(seed);
        for (var i = 0; i < count; i++)
        {
            var at = new Point(area.X + (random.NextDouble() * area.Width), area.Y + (random.NextDouble() * area.Height));
            var (size, light) = (.35 + (random.NextDouble() * .9), 60 + random.Next(170));
            if (keep?.Invoke(at) == false)
                continue;
            context.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)light, 0xEC, 0xF2, 0xFF)), null, at, size, size);
        }
    }
}
