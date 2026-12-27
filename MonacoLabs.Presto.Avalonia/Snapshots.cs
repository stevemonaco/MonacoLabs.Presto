using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using MonacoLabs.Presto.Transforms;

namespace MonacoLabs.Presto;

/// <summary>Makes the images that stand in for a visual, from a <see cref="VisualSnapshot"/>.</summary>
internal static class Snapshots
{
    /// <summary>
    /// An image of <paramref name="visual"/> cropped to its untransformed box. The transform the shorthands hold moves
    /// onto the image, so an exit animates it on from where it stands.
    /// </summary>
    public static Image Snapshot(Visual visual, double scaling)
    {
        WriteableBitmap snapshot = null!;
        var transform = RenderTransformComposer.Untransformed(visual, () => snapshot = VisualSnapshot.Render(visual, scaling));
        if (transform is null)
            snapshot = VisualSnapshot.Render(visual, scaling);
        var image = ImageOf(snapshot, scaling, transform);
        image.RenderTransformOrigin = visual.RenderTransformOrigin;
        return image;
    }

    /// <summary><paramref name="snapshot"/> at its own size, moved by <paramref name="transform"/> about its center.</summary>
    public static Image ImageOf(WriteableBitmap snapshot, double scaling, Matrix? transform)
    {
        var size = VisualSnapshot.SizeOf(snapshot, scaling);
        return new Image
        {
            Source = snapshot,
            Width = size.Width,
            Height = size.Height,
            RenderTransform = transform is { IsIdentity: false } matrix ? new MatrixTransform(matrix) : null,
        };
    }
}
