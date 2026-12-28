using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace MonacoLabs.Presto.Draggables;

public sealed partial class Draggable
{
    internal static double ClampScroll(double value, double extent, double viewport) =>
        Utils.Clamp(value, 0, Math.Max(0, extent - viewport));

    /// <summary>How far one frame scrolls <paramref name="viewport"/> for a pointer at <paramref name="point"/>, which ramps up across the edge bands.</summary>
    internal static Vector EdgeScroll(Point point, Size viewport, double speed, double threshold) => new Vector(
        Utils.Clamp((point.X - threshold) / threshold, -1, 0) + Utils.Clamp((point.X - (viewport.Width - threshold)) / threshold, 0, 1),
        Utils.Clamp((point.Y - threshold) / threshold, -1, 0) + Utils.Clamp((point.Y - (viewport.Height - threshold)) / threshold, 0, 1)) * (speed * 10);

    private void AutoScroll()
    {
        if (_scrollLocked || _scrollSpeed == 0 || _scrollThreshold == 0)
            return;
        if (_scroller is not { } scroller)
            return;
        if (TopLevel.GetTopLevel(scroller) is not { } root || root.TranslatePoint(new Point(_pointerX, _pointerY), scroller) is not { } point)
            return;
        var viewport = scroller.Viewport;
        // A copy leaves the list, which must not scroll on while it is over a zone outside.
        if (_copy is not null && !new Rect(viewport).Contains(point))
            return;
        var delta = EdgeScroll(point, viewport, _scrollSpeed, _scrollThreshold);
        if (delta.X == 0 && delta.Y == 0)
            return;
        var offset = scroller.Offset;
        var x = OffX ? offset.X : ClampScroll(offset.X + delta.X, scroller.Extent.Width, viewport.Width);
        var y = OffY ? offset.Y : ClampScroll(offset.Y + delta.Y, scroller.Extent.Height, viewport.Height);
        if (_copy is null)
        {
            // The content slides under the pointer, so the target follows it to stay where the pointer left it.
            var followed = new Point(x - offset.X, y - offset.Y) * Linear(scroller, _target.GetVisualParent()!);
            _coordX += followed.X;
            _coordY += followed.Y;
        }
        scroller.Offset = new Vector(x, y);
    }

    private void HoverZones()
    {
        if (!_hovering || _parameters.DropGroup is not { } group || TopLevel.GetTopLevel(_dragging) is not { } root)
            return;
        var zone = FindZone(group, root);
        if (zone == Zone)
            return;
        MoveZone(zone);
        _parameters.OnZoneChange?.Invoke(this);
    }

    // Subscribed only while a zone is held, so the static event never keeps an idle draggable alive.
    private void MoveZone(Control? zone)
    {
        if (Zone is { } left)
        {
            ((IPseudoClasses)left.Classes).Set(":dragover", false);
            DropZones.Left -= HandleZoneLeft;
        }
        if (zone is not null)
        {
            ((IPseudoClasses)zone.Classes).Set(":dragover", true);
            DropZones.Left += HandleZoneLeft;
        }
        Zone = zone;
    }

    private void EndDrop()
    {
        _hovering = false;
        MoveZone(null);
    }

    private void HandleZoneLeft(Control zone)
    {
        if (zone != Zone)
            return;
        MoveZone(null);
        _parameters.OnZoneChange?.Invoke(this);
    }

    // Zones are walked in registration order, so on a tie the one registered last wins.
    private Control? FindZone(string group, TopLevel root)
    {
        if (DropZones.Of(root) is not { } zones || Drawn(_dragging, root) is not { } drawn)
            return null;
        var hit = _parameters.DropHit;
        var point = hit == DropHit.Pointer ? new Point(_pointerX, _pointerY) : drawn.Center;
        Control? found = null;
        var largest = 0d;
        for (var i = 0; i < zones.Count; i++)
        {
            var zone = zones[i];
            if (!DropZones.IsUsable(zone, group) || zone == _dragging || _dragging.IsVisualAncestorOf(zone))
                continue;
            if (Drawn(zone, root) is not { } bounds)
                continue;
            if (hit == DropHit.Overlap)
            {
                var overlap = bounds.Intersect(drawn);
                var area = overlap.Width * overlap.Height;
                if (area <= 0 || area < largest || !Accepts(zone))
                    continue;
                largest = area;
                found = zone;
            }
            else if (bounds.Contains(point) && Accepts(zone))
            {
                found = zone;
            }
        }
        return found;
    }

    private bool Accepts(Control zone) => _parameters.CanDrop?.Invoke(this, zone) ?? true;

    private static Rect? Drawn(Visual visual, Visual within) =>
        OverlayLayers.Between(visual, within) is { } transform ? new Rect(visual.Bounds.Size).TransformToAABB(transform) : null;
}
