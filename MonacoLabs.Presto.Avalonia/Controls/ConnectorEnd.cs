using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// One end of a connector: where a control is drawn, seen from the visual that draws the line. While it lives, whatever moves or fades one
/// of the two without the other redraws the line, and a layout transition that does is eased on the UI thread, so the control and the line
/// land in the same frame. A <see cref="GlassGroup"/> follows its panels with it as well, being their "line".
/// </summary>
/// <remarks>An end keeps its visuals alive until it is disposed, so its owner holds one only while attached.</remarks>
internal sealed class ConnectorEnd : IDisposable
{
    private static readonly List<ConnectorEnd> s_ends = [];

    private readonly Visual _end;
    private readonly Visual _line;
    private readonly EventHandler _transformChanged;
    // Whatever stands between the two and their nearest common ancestor, with the transform listened to on each.
    private readonly List<(Visual Visual, IMutableTransform? Transform)> _path = [];

    public ConnectorEnd(Visual end, Visual line)
    {
        _end = end;
        _line = line;
        _transformChanged = (_, _) => _line.InvalidateVisual();
        s_ends.Add(this);
        end.AttachedToVisualTree += OnEndMovedInTree;
        end.DetachedFromVisualTree += OnEndMovedInTree;
        Watch();
    }

    public void Dispose()
    {
        s_ends.Remove(this);
        _end.AttachedToVisualTree -= OnEndMovedInTree;
        _end.DetachedFromVisualTree -= OnEndMovedInTree;
        Unwatch();
    }

    /// <summary>Redraws the lines that follow <paramref name="visual"/>, whose composition offset, scale or opacity has changed, which raises no property change.</summary>
    public static void Moved(Visual visual)
    {
        foreach (var end in s_ends)
        {
            if (end.Follows(visual))
                end._line.InvalidateVisual();
        }
    }

    /// <summary>Whether moving <paramref name="control"/> moves an end or its line, but not both alike.</summary>
    public static bool IsCarriedBy(Control control)
    {
        foreach (var end in s_ends)
        {
            if (Carries(control, end._end) != Carries(control, end._line))
                return true;
        }
        return false;
    }

    /// <summary>The box the control is drawn in, in the line's coordinates, or null when the two are not on screen together.</summary>
    /// <remarks>
    /// Read it as late in a frame as <see cref="Visual.Render"/>: a layout transition inverts a move in its <c>LayoutUpdated</c>
    /// handler, which may run after the reader's own. A compositor animation is read from its mirror, which trails the render thread.
    /// </remarks>
    public Rect? Measure()
    {
        if (Place() is not { } place)
            return null;
        var box = new Rect(_end.Bounds.Size).TransformToAABB(place);
        // A move that starts from no size counter-scales a child by infinity.
        return double.IsFinite(box.X + box.Y + box.Width + box.Height) ? box : null;
    }

    /// <summary>What takes the control's own coordinates to the line's as drawn, or null as for <see cref="Measure"/>, whose remarks apply.</summary>
    public Matrix? Place()
    {
        if (_end.FindCommonVisualAncestor(_line) is not { } common)
            return null;
        // Hiding the common ancestor hides the line with it, and showing it again raises nothing here to redraw on.
        for (var visual = _end; visual != common; visual = visual.GetVisualParent()!)
        {
            if (!visual.IsVisible)
                return null;
        }
        if (!ToAncestor(_line, common).TryInvert(out var toLine))
            return null;
        return ToAncestor(_end, common) * toLine;
    }

    /// <summary>The opacity the control is drawn at beyond that of the ancestor it shares with the line, which is attached with it.</summary>
    public double Opacity()
    {
        var common = _end.FindCommonVisualAncestor(_line);
        var opacity = 1d;
        for (var visual = _end; visual != common; visual = visual.GetVisualParent()!)
            opacity *= CompositorScratch.Held(visual, CompositorTrackKind.Opacity)?.Opacity ?? visual.Opacity;
        return opacity;
    }

    private void Watch()
    {
        if (_end.FindCommonVisualAncestor(_line) is not { } common)
            return;
        // A connector inside its own end moves along with it, but not with its size.
        if (_end == common)
            Watch(_end);
        for (var visual = _end; visual != common; visual = visual.GetVisualParent()!)
            Watch(visual);
        for (var visual = _line; visual != common; visual = visual.GetVisualParent()!)
            Watch(visual);
    }

    private void Watch(Visual visual)
    {
        visual.PropertyChanged += OnPropertyChanged;
        var transform = visual.RenderTransform as IMutableTransform;
        if (transform is not null)
            transform.Changed += _transformChanged;
        _path.Add((visual, transform));
    }

    private void Unwatch()
    {
        foreach (var (visual, transform) in _path)
        {
            visual.PropertyChanged -= OnPropertyChanged;
            if (transform is not null)
                transform.Changed -= _transformChanged;
        }
        _path.Clear();
    }

    private bool Follows(Visual visual)
    {
        foreach (var (followed, _) in _path)
        {
            if (followed == visual)
                return true;
        }
        return false;
    }

    private void OnEndMovedInTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        Unwatch();
        Watch();
        _line.InvalidateVisual();
    }

    private void OnPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Visual.RenderTransformProperty)
        {
            Unwatch();
            Watch();
        }
        else if (e.Property != Visual.BoundsProperty && e.Property != Visual.IsVisibleProperty && e.Property != Visual.OpacityProperty
            && e.Property != Visual.RenderTransformOriginProperty && e.Property != Visual.HasMirrorTransformProperty)
        {
            return;
        }
        _line.InvalidateVisual();
    }

    private static bool Carries(Visual carrier, Visual visual) => carrier == visual || carrier.IsVisualAncestorOf(visual);

    private static Matrix ToAncestor(Visual from, Visual ancestor)
    {
        var matrix = Matrix.Identity;
        for (var visual = from; visual != ancestor; visual = visual.GetVisualParent()!)
            matrix *= ToParent(visual);
        return matrix;
    }

    // The order Avalonia's compositor applies them in: the render transform, then the composition scale, rotation and translation.
    private static Matrix ToParent(Visual visual)
    {
        var bounds = visual.Bounds;
        var matrix = visual.HasMirrorTransform ? new Matrix(-1, 0, 0, 1, bounds.Width, 0) : Matrix.Identity;
        var origin = (Vector)visual.RenderTransformOrigin.ToPixels(bounds.Size);
        if (visual.RenderTransform is { } transform)
            matrix *= About(origin, transform.Value);

        var live = visual is Control control ? LayoutTransition.Live(control) : null;
        if (CompositorScratch.Held(visual, CompositorTrackKind.Scale) is { } scaled)
            matrix *= About(origin, Matrix.CreateScale(scaled.Scale * scaled.ScaleX, scaled.Scale * scaled.ScaleY));
        else if (CompositorRegistry.Holder(visual, CompositorTrackKind.Scale) is LayoutTransition parent && parent != live)
            matrix *= About(CenterOf(visual), Matrix.CreateScale(1 / parent.Scale.X, 1 / parent.Scale.Y));
        else if (live is not null)
            matrix *= Matrix.CreateScale(live.Scale.X, live.Scale.Y);

        if (CompositorScratch.Held(visual, CompositorTrackKind.RotationAngle) is { } turned)
            matrix *= About(origin, Matrix.CreateRotation(Matrix.ToRadians(turned.Rotate)));

        var offset = (Vector)bounds.Position;
        if (CompositorScratch.Held(visual, CompositorTrackKind.Translation) is { } moved)
            offset += new Vector(moved.X, moved.Y);
        else if (live is not null)
            offset += new Vector(live.Offset.X, live.Offset.Y);
        return matrix * Matrix.CreateTranslation(offset);
    }

    private static Matrix About(Vector center, Matrix matrix) => Matrix.CreateTranslation(-center) * matrix * Matrix.CreateTranslation(center);

    // A counter-scaled child is anchored where its parent's transition put it.
    private static Vector CenterOf(Visual visual) =>
        ElementComposition.GetElementVisual(visual) is { } element ? new Vector(element.CenterPoint.X, element.CenterPoint.Y) : default;
}
