using Avalonia;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.Prebuilt;

/// <summary>How far an element scaled to 0 about its origin must move to have <paramref name="edge"/> where it was, which only holds once it is laid out.</summary>
internal sealed class FoldOffset(Edge edge)
{
    public static (string Scale, string Offset, FunctionValue Distance) For(Edge edge)
    {
        var (scale, offset) = edge is Edge.Left or Edge.Right ? ("ScaleX", "X") : ("ScaleY", "Y");
        return (scale, offset, new FoldOffset(edge).Of);
    }

    private TweenValue Of(object target, int index, int total)
    {
        var (size, origin) = target is GlyphPiece { Slot: var slot }
            ? (slot.Size, slot.Center - slot.Position)
            : (((Visual)target).Bounds.Size, ((Visual)target).RenderTransformOrigin.ToPixels(((Visual)target).Bounds.Size));
        return edge switch
        {
            Edge.Left => -origin.X,
            Edge.Right => size.Width - origin.X,
            Edge.Top => -origin.Y,
            _ => size.Height - origin.Y,
        };
    }
}
