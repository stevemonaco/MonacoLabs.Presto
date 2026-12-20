using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using PrestoGallery.Showcase;

namespace PrestoGallery.Tests;

public sealed class StickerTests
{
    [AvaloniaFact]
    public void TheRingIsOneOpenFigureFromTheTopClockwise()
    {
        var ring = new Sticker(StickerKind.All[0]).Ring;
        var (line, center) = (ring.Data!, new Point(ring.Width / 2, ring.Height / 2));
        var radius = line.Bounds.Width / 2;

        Assert.False(Assert.Single(((PathGeometry)line).Figures!).IsClosed);
        Point[] quarters = [new(0, -radius), new(radius, 0), new(0, radius), new(-radius, 0)];
        for (var i = 0; i < 4; i++)
        {
            Assert.True(line.TryGetPointAtDistance(line.ContourLength * i / 4, out var at));
            Assert.True(Point.Distance(center + quarters[i], at) < .2, $"{i} quarters of the way around, the ring is at {at}");
        }
    }

    [AvaloniaFact]
    public void EveryIconsOutlineCoversItsStrokeInsideTheSharedBox() => Assert.All(StickerKind.All, kind =>
    {
        Assert.True(new Rect(0, 0, StickerKind.Box, StickerKind.Box).Contains(kind.Outline.Bounds), $"{kind.Name} spans {kind.Outline.Bounds}");
        Assert.True(kind.Stroke.ContourLength > 0);
        for (var length = 0d; length < kind.Stroke.ContourLength; length++)
        {
            Assert.True(kind.Stroke.TryGetPointAtDistance(length, out var point));
            Assert.True(kind.Outline.FillContains(point), $"{kind.Name}'s stroke shows outside its outline at {point}");
        }
    });

    [AvaloniaTheory]
    [InlineData(64)]
    [InlineData(160)]
    public void EveryLayerScalesWithTheStickerAboutItsCenter(double size)
    {
        var sticker = new Sticker(StickerKind.All[0]) { Width = size, Height = size };
        var window = SceneHarness.Show(sticker, 300, 300);
        var center = SceneHarness.Center(sticker, window);

        foreach (var layer in new Control[] { sticker.Disc, sticker.Gloss, sticker.Ring, sticker.IconStroke, sticker.Icon })
        {
            Assert.True(Point.Distance(center, SceneHarness.Center(layer, window)) < .01, $"{layer.GetType().Name} is off center");
            Assert.Equal(layer.Width * size / 100, layer.TranslatePoint(new(layer.Bounds.Width, 0), window)!.Value.X - layer.TranslatePoint(default, window)!.Value.X, 2);
        }
        SceneHarness.Close(window);
    }
}
