using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace PrestoGallery.Showcase.Cards;

/// <summary>The body of the <see cref="MorphoFigure"/>, drawn over the foil of its wings.</summary>
public sealed class MorphoBody : Control
{
    private static readonly IBrush Velvet = Pigment.Vertical(0, 1, ("#FF5C7FB8", 0), ("#FF1C2C5C", .4), ("#FF0A1026", 1));

    public MorphoBody() => CacheMode = new BitmapCache();

    public override void Render(DrawingContext context)
    {
        using var bank = context.PushTransform(MorphoFigure.Bank);
        var night = Pigment.Solid("#FF0E1838");
        context.DrawGeometry(null, new Pen(night, 1.1, lineCap: PenLineCap.Round), Geometry.Parse("M-1,-18 C-4,-32 -11,-42 -21,-47 M1,-18 C5,-32 13,-42 24,-45"));
        context.DrawEllipse(night, null, new Point(-22, -47.4), 1.9, 1.5);
        context.DrawEllipse(night, null, new Point(25, -45.2), 1.9, 1.5);
        context.DrawEllipse(Velvet, null, new Point(0, 13), 2.9, 20);
        context.DrawEllipse(Velvet, null, new Point(0, -6), 4.4, 9);
        context.DrawEllipse(Velvet, null, new Point(0, -16), 3.2, 3.2);
        var band = new Pen(Pigment.Solid("#709CC4F0"), .6);
        for (var i = 0; i < 5; i++)
            context.DrawLine(band, new Point(-2.4, 6 + (i * 5)), new Point(2.4, 6 + (i * 5)));
        foreach (var side in new[] { -1, 1 })
            context.DrawEllipse(Brushes.White, null, new Point(1.9 * side, -17), .8, .8);
    }
}
