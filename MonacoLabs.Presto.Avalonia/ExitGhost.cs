using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Diagnostics;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto;

/// <summary>
/// A ghost standing in the overlay, and the exit that plays on it once started. Departures under one panel in one
/// dispatcher turn join one batch, whose exits start together, in the order the ghosts stand, from one
/// <see cref="DispatcherPriority.Send"/> job.
/// </summary>
internal sealed class ExitGhost
{
    private static readonly Dictionary<Visual, List<ExitGhost>> s_open = [];
    private static readonly Comparer<ExitGhost> s_inLine = Comparer<ExitGhost>.Create((a, b) =>
        a._box.X != b._box.X ? (a._rightToLeft ? b._box.X.CompareTo(a._box.X) : a._box.X.CompareTo(b._box.X)) : a._order.CompareTo(b._order));

    private readonly TopLevel _top;
    private readonly OverlayLayer _overlay;
    private readonly Canvas _host;
    private readonly Image[] _ghosts;
    private readonly AnimationBuilder _exit;
    private readonly AnimationParams _parameters;
    private readonly bool _split;
    private readonly bool _onCompositor;
    private readonly Action? _onDismissed;
    private readonly Scope? _scope = Engine.Current.CurrentScope;
    private ThreadedAnimation? _animation;
    private List<ExitGhost>? _batch;
    private Control? _element;
    private Control? _container;
    private Rect _box;
    private bool _rightToLeft;
    private int _order;
    private bool _dismissed;

    private ExitGhost(TopLevel top, OverlayLayer overlay, Canvas host, Image[] ghosts, AnimationBuilder exit, AnimationParams parameters, bool split, bool onCompositor, Action? onDismissed)
    {
        _top = top;
        _overlay = overlay;
        _host = host;
        _ghosts = ghosts;
        _exit = exit;
        _parameters = parameters;
        _split = split;
        _onCompositor = onCompositor;
        _onDismissed = onDismissed;
        overlay.DetachedFromVisualTree += HandleLayerDetached;
        Animate.AddVisibilityHandler(overlay, HandleLayerVisibility);
    }

    /// <summary>
    /// Whether the exit joins a batch: split text is its own, and an exit that <see cref="PrestoDefaults.ReduceAll"/>
    /// makes instant completes inside the departure.
    /// </summary>
    public bool Batches => !_split && (_parameters.IsReducedMotion || !Engine.Current.Defaults.ReduceAll);

    /// <summary>
    /// Snapshots <paramref name="element"/> into the overlay layer nearest <paramref name="anchor"/> at <paramref name="position"/> in its window,
    /// clipped to the boxes of <paramref name="anchor"/> and its ancestors that clip, where it stands until started.
    /// A <see cref="TextBlock"/> or <see cref="Controls.AnimatedText"/> with <see cref="TextReveal.PiecesProperty"/> leaves as one ghost per piece, the exit's
    /// targets in reading order, unless <paramref name="exit"/> is a reduced form or there are more than <see cref="PieceGhosts.Max"/>.
    /// The exit plays on <paramref name="thread"/>, or the one <paramref name="element"/> asks for when null, but always on the UI thread for pieces.
    /// The ghost is mirrored as <paramref name="mirrored"/> says, or as <paramref name="anchor"/> is when null.
    /// </summary>
    /// <returns>Null when there is nothing to draw or nowhere to draw it.</returns>
    public static ExitGhost? Place(Control element, Visual anchor, Point position, AnimationBuilder exit, Action? dismissed, AnimationThread? thread = null, bool? mirrored = null)
    {
        var size = element.Bounds.Size;
        if (size.Width <= 0 || size.Height <= 0 || TopLevel.GetTopLevel(anchor) is not { } top || OverlayLayers.Of(anchor) is not { } overlay)
            return null;
        // The layer fills its manager from the corner, and unlike it the manager is laid out by now.
        var layer = overlay.FindAncestorOfType<VisualLayerManager>()!;
        if (top.TranslatePoint(position, layer) is not { } drawnAt)
            return null;

        var parameters = exit.Resolve() with { HostLifetime = null };
        var context = element.DataContext;
        var depth = 0d;
        // Mirrored as the element's parent is, so what the exit moves goes the way it would have moved the element.
        mirrored ??= OverlayLayers.IsMirrored(anchor);
        Control ghost = null!;
        Image[] ghosts = [];
        var split = false;
        try
        {
            Styled(element, anchor, () =>
            {
                // Cut from its parent, a removed branch still has the mirroring it had there.
                InvalidateMirrorTransform(element.GetSelfAndVisualAncestors().Last());
                LayOutText(element);
                depth = Parallax.GetDepth(element);
                thread ??= PrestoAvalonia.GetThread(element);
                if (TextReveal.PiecesOf(element) is var pieces and not TextPieces.None && !parameters.IsReducedMotion &&
                    PieceGhosts.Snapshot(element, pieces, top.RenderScaling) is { } pieceGhosts)
                {
                    (ghost, ghosts) = pieceGhosts;
                    split = true;
                    return;
                }
                var whole = Snapshots.Snapshot(element, top.RenderScaling);
                (ghost, ghosts) = (whole, [whole]);
            });
            foreach (var image in ghosts)
            {
                image.DataContext = context;
                image.SetValue(Parallax.GhostDepthProperty, depth);
            }
            var onCompositor = !split && ThreadChoice.IsCompositor(thread!.Value, element, ghosts[0], exit, parameters, "Presence");

            // An item container leaves with its item, or is recycled for another, so only what is outside it clips the ghost.
            var clipping = ItemContainers.ItemContainerOf(anchor)?.GetVisualParent() ?? anchor;
            var path = new GhostPath(clipping, layer);
            var from = Origin() ?? default;
            var clips = Clips(clipping, layer, top);
            var box = new Canvas { ClipToBounds = clips.Length > 0, Children = { ghost } };
            var flips = mirrored != OverlayLayers.IsMirrored(layer);
            // A canvas of no height draws its children unclipped, so this host lays out the same whether or not the overlay positions it.
            var host = new Canvas { IsHitTestVisible = false, FlowDirection = mirrored.Value ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Children = { box } };
            Place(from);
            // A scroll moves the anchor and its clip by a layout pass; the handler leaves with the host.
            host.LayoutUpdated += (_, _) =>
            {
                if (Origin() is { } at)
                    Place(at);
            };
            overlay.Children.Add(host);
            return new ExitGhost(top, overlay, host, ghosts, exit, parameters, split, onCompositor, dismissed);

            Point? Origin() => path.ToLayer(clipping)?.Transform(default);

            void Place(Point at)
            {
                host.Width = layer.Bounds.Width;
                var toHost = OverlayLayers.Mirror(flips, host.Width);
                var clip = Clip(clips, path, toHost);
                var stands = (drawnAt + at - from).Transform(toHost);
                Canvas.SetLeft(ghost, stands.X - clip.X);
                Canvas.SetTop(ghost, stands.Y - clip.Y);
                box.Width = clip.Width;
                box.Height = clip.Height;
                Canvas.SetLeft(box, clip.X);
                Canvas.SetTop(box, clip.Y);
            }
        }
        catch
        {
            DisposeBitmaps(ghosts);
            throw;
        }
    }

    /// <summary>Adds this ghost of <paramref name="element"/>, standing at <paramref name="at"/>, to the batch of <paramref name="anchor"/>, as its origin when <paramref name="isOrigin"/>.</summary>
    public void Join(Control element, Visual anchor, Point at, bool isOrigin)
    {
        var key = Presence.BatchKey(anchor)!;
        if (isOrigin)
            Presence.SetIsOrigin(_ghosts[0], true);
        Presence.EndTurnLater();
        if (!s_open.TryGetValue(key, out var batch))
            s_open[key] = batch = [];
        _box = new Rect(at, element.Bounds.Size);
        _rightToLeft = _host.FlowDirection == FlowDirection.RightToLeft;
        _order = batch.Count == 0 ? 0 : batch[^1]._order + 1;
        _batch = batch;
        _element = element;
        _container = ItemContainers.ContainerLeftWith(element, anchor);
        batch.Add(this);
    }

    public static void StartBatches()
    {
        var batches = s_open.Values.ToArray();
        s_open.Clear();
        ExceptionDispatchInfo? failure = null;
        foreach (var batch in batches)
        {
            ByLine(batch);
            var targets = new object[batch.Count];
            for (var i = 0; i < batch.Count; i++)
                targets[i] = batch[i]._ghosts[0];
            if (batch.Exists(ghost => Presence.NeedsLayout(ghost._parameters)))
                LayOut(batch);
            var tracks = batch.Count > 1 ? new TrackCache() : null;
            for (var i = 0; i < batch.Count; i++)
            {
                batch[i]._batch = null;
                batch[i]._element = null;
                batch[i]._container = null;
                try
                {
                    batch[i].Start(i, targets, tracks);
                }
                catch (Exception ex)
                {
                    failure ??= ExceptionDispatchInfo.Capture(ex);
                }
            }
        }
        failure?.Throw();
    }

    // Only just added to the overlay, the ghosts have no layout yet to measure, nor may the layer, whose width a right-to-left window mirrors them about.
    private static void LayOut(List<ExitGhost> batch)
    {
        var layer = batch[0]._overlay;
        var size = layer.FindAncestorOfType<VisualLayerManager>()!.Bounds.Size;
        layer.Measure(size);
        layer.Arrange(new Rect(size));
        foreach (var ghost in batch)
        {
            // An origin that left with the batch, or whose content did, is where its ghost stands.
            Presence.Remeasure(ghost._parameters, origin => batch.Find(left => left._container == origin || (left._element is { } element && (element == origin || element.IsVisualAncestorOf(origin))))?._ghosts[0]);
        }
    }

    // Two ghosts share a line when the vertical center of either lies within the other; each line is measured against its topmost, so masonry does not chain.
    private static void ByLine(List<ExitGhost> batch)
    {
        batch.Sort(ByTop);
        for (var start = 0; start < batch.Count;)
        {
            var first = batch[start]._box;
            var end = start + 1;
            for (var i = end; i < batch.Count && batch[i]._box.Top <= first.Bottom; i++)
            {
                var box = batch[i]._box;
                if (!Within(first.Center.Y, box) && !Within(box.Center.Y, first))
                    continue;
                var member = batch[i];
                batch.RemoveAt(i);
                batch.Insert(end++, member);
            }
            batch.Sort(start, end - start, s_inLine);
            start = end;
        }

        static bool Within(double y, Rect box) => y >= box.Top && y <= box.Bottom;
    }

    private static int ByTop(ExitGhost a, ExitGhost b) => a._box.Y != b._box.Y ? a._box.Y.CompareTo(b._box.Y) : a._order.CompareTo(b._order);

    /// <summary>Starts the exit as member <paramref name="index"/> of <paramref name="allTargets"/>, or of its own ghosts when null, sharing compiled tracks through <paramref name="tracks"/>.</summary>
    public ThreadedAnimation Start(int index, IReadOnlyList<object>? allTargets, TrackCache? tracks = null)
    {
        PrestoAvalonia.EnsureInitialized();
        using var origin = PrestoDiagnostics.Origin("Presence");
        // A batch starts after its departures, so its exits register with the scope each departure ran under.
        var engine = Engine.Current;
        var scope = engine.CurrentScope;
        engine.CurrentScope = _scope;
        ThreadedAnimation animation;
        try
        {
            if (allTargets is null && Presence.NeedsLayout(_parameters))
                LayOut([this]);
            // Outside the tree, as when its window has closed, a compositor animation would wait for an attach that never comes.
            animation = _animation = _onCompositor && ElementComposition.GetElementVisual(_ghosts[0]) is not null
                ? new ThreadedAnimation(null, PrestoAvalonia.RunOnCompositor(_ghosts[0], _parameters, index, allTargets ?? _ghosts, _exit, tracks))
                : new ThreadedAnimation((Animation)new Animation(_ghosts, _parameters with { HostLifetime = WhenDetached.Continue }, null, 0, index: index, allTargets: allTargets).Init(), null);
        }
        catch
        {
            engine.CurrentScope = scope;
            Dismiss();
            throw;
        }
        engine.CurrentScope = scope;
        animation.UIThread?.WhenEnded(Dismiss);
        animation.Compositor?.WhenEnded(Dismiss);
        return animation;
    }

    /// <summary>Cancels the exit, or dismisses the ghost with no exit played while its batch has not started.</summary>
    public void Cancel()
    {
        if (_animation is not null)
        {
            _animation.Cancel();
            return;
        }
        _batch?.Remove(this);
        _batch = null;
        Dismiss();
    }

    private void HandleLayerDetached(object? sender, VisualTreeAttachmentEventArgs e) => EndWithLayer();

    private void HandleLayerVisibility(object? sender, EventArgs e)
    {
        if (!_overlay.IsEffectivelyVisible)
            EndWithLayer();
    }

    private void EndWithLayer()
    {
        // A closing window hides first, and its exits run to completion.
        if (!_top.IsVisible)
            return;
        if (_animation is null)
            Cancel();
        _animation?.Complete();
    }

    private void Dismiss()
    {
        _animation?.UIThread?._released = true;
        _animation?.Compositor?.Discard();
        if (_dismissed)
            return;
        _dismissed = true;
        _overlay.DetachedFromVisualTree -= HandleLayerDetached;
        Animate.RemoveVisibilityHandler(_overlay, HandleLayerVisibility);
        _overlay.Children.Remove(_host);
        DisposeBitmaps(_ghosts);
        _onDismissed?.Invoke();
    }

    private static void DisposeBitmaps(Image[] ghosts)
    {
        foreach (var ghost in ghosts)
        {
            if (ghost.Source is Bitmap bitmap)
            {
                ghost.Source = null;
                bitmap.Dispose();
            }
        }
    }

    /// <summary>
    /// Runs <paramref name="render"/> with <paramref name="element"/> styled as it was drawn. A removed branch has already left
    /// the logical tree, and with it its styles and dynamic resources, so its logical root is lent to the nearest ancestor
    /// still in the tree for the call, its data context pinned so no binding sees another.
    /// </summary>
    private static void Styled(Control element, Visual anchor, Action render)
    {
        StyledElement root = element;
        while (root.Parent is { } parent)
            root = parent;
        Visual? host = anchor;
        while (host is ILogical { IsAttachedToLogicalTree: false })
            host = host.GetVisualParent();
        if (((ILogical)root).IsAttachedToLogicalTree || host is null)
        {
            render();
            return;
        }

        var pinned = !root.IsSet(StyledElement.DataContextProperty);
        if (pinned)
            root.DataContext = root.DataContext;
        ((ISetLogicalParent)root).SetParent(host);
        // Inherited values such as the font come from where the branch was drawn, not from the ancestor lending it styles.
        if (root is Visual branch && branch != anchor && !branch.IsVisualAncestorOf(anchor))
            ((ISetInheritanceParent)root).SetParent(anchor);
        try
        {
            render();
        }
        finally
        {
            ((ISetLogicalParent)root).SetParent(null);
            if (pinned)
                root.ClearValue(StyledElement.DataContextProperty);
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = nameof(InvalidateMirrorTransform))]
    private static extern void InvalidateMirrorTransform(Visual visual);

    // Losing its inherited values has invalidated the text, which draws left-aligned until it is measured again.
    private static void LayOutText(Control element)
    {
        foreach (var block in element.GetSelfAndVisualDescendants().OfType<TextBlock>())
        {
            if (block.IsMeasureValid || LayoutInformation.GetPreviousMeasureConstraint(block) is not { } constraint || LayoutInformation.GetPreviousArrangeBounds(block) is not { } slot)
                continue;
            block.Measure(constraint);
            block.Arrange(slot);
        }
    }

    private static (Visual Visual, Size Size)[] Clips(Visual anchor, VisualLayerManager layer, TopLevel top)
    {
        var clips = new List<(Visual, Size)>();
        for (Visual? visual = anchor; visual is not null and not TopLevel && visual != layer; visual = visual.GetVisualParent())
        {
            if (visual.ClipToBounds || ContentSizeTransition.Clips(visual))
                clips.Add((visual, visual.Bounds.Size));
        }
        // What is above a nested layer clips the layer itself, which a slide moves without a layout pass.
        if (layer.FindAncestorOfType<VisualLayerManager>() is null)
            clips.Add((top, top.Bounds.Size));
        return clips.ToArray();
    }

    /// <summary>
    /// The intersection of <paramref name="clips"/> where <paramref name="path"/> has them stand now in its layer, mapped by
    /// <paramref name="toHost"/>, empty when there are none. Each but the window keeps the size it had when the exit started, so a list
    /// shrinking as the element leaves does not cut off its ghost.
    /// </summary>
    private static Rect Clip((Visual Visual, Size Size)[] clips, GhostPath path, Matrix toHost)
    {
        Rect? clip = null;
        foreach (var (visual, size) in clips)
        {
            if (path.ToLayer(visual) is not { } toLayer)
                continue;
            var box = new Rect(visual is TopLevel ? visual.Bounds.Size : size).TransformToAABB(toLayer * toHost);
            clip = clip?.Intersect(box) ?? box;
        }
        return clip ?? default;
    }
}
