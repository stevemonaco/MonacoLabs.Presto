using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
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
        var transform = RenderTransformComposer.Untransformed(visual, () => snapshot = Render(visual, scaling));
        if (transform is null)
            snapshot = Render(visual, scaling);
        var image = ImageOf(snapshot, scaling, transform);
        image.RenderTransformOrigin = visual.RenderTransformOrigin;
        return image;
    }

    /// <summary>
    /// A picture of <paramref name="visual"/> for an image, which is never mirrored. A visual renders as its parent lays it out, so under a
    /// parent that is drawn mirrored the picture is turned to how the window shows it.
    /// </summary>
    public static WriteableBitmap Render(Visual visual, double scaling)
    {
        var rendered = VisualSnapshot.Render(visual, scaling);
        if (visual.GetVisualParent() is not { } parent || !OverlayLayers.IsMirrored(parent))
            return rendered;
        using (rendered)
        {
            return VisualSnapshot.Render(visual.Bounds.Size, scaling, bitmap =>
            {
                using var context = bitmap.CreateDrawingContext();
                using (context.PushTransform(OverlayLayers.Mirror(true, visual.Bounds.Width)))
                    context.DrawImage(rendered, new Rect(VisualSnapshot.SizeOf(rendered, scaling)));
            });
        }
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
