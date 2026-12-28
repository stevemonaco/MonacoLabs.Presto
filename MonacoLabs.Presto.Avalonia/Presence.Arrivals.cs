using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Prebuilt;

namespace MonacoLabs.Presto;

public static partial class Presence
{
    // EnterOnShow hosts shown and waiting for the layout pass that reveals their descendants.
    private static readonly HashSet<Control> s_revealing = [];

    /// <summary>
    /// The control of a surface that turns on <paramref name="property"/>, <see cref="EnterOnShowProperty"/> or
    /// <see cref="ExitOnHideProperty"/>: <paramref name="presenter"/>, else the root of its content, whose
    /// <see cref="HideOrderProperty"/> then counts too. Null when neither does.
    /// </summary>
    internal static Control? SurfaceHost(Control presenter, AttachedProperty<bool> property)
    {
        if (presenter.GetValue(property))
            return presenter;
        var root = presenter switch
        {
            ContentControl control => ContentRoot(control),
            Decorator decorator => decorator.Child,
            _ => null,
        };
        return root is not null && root.GetValue(property) ? root : null;
    }

    private static Control? ContentRoot(ContentControl control)
    {
        // A flyout asks before its presenter's first layout pass, which is what builds a templated root.
        if (control.Presenter?.Child is null && control.ContentTemplate is not null)
        {
            control.ApplyTemplate();
            control.Presenter?.ApplyTemplate();
        }
        return control.Presenter?.Child ?? control.Content as Control;
    }

    /// <summary>
    /// Replays the entrances inside <paramref name="presenter"/>, whose popup opens, as <see cref="EnterOnShowProperty"/> does:
    /// in the layout pass that shows them, or at once when that has run.
    /// </summary>
    internal static void EnterOnOpen(Control presenter)
    {
        if (presenter.IsAttachedToVisualTree() && presenter.IsArrangeValid)
            EnterUnder(presenter);
        else
            EnterOnLayout(presenter);
    }

    internal static void EnterOnLayout(Control host)
    {
        if (s_revealing.Add(host))
            host.LayoutUpdated += EnterRevealed;
    }

    internal static void CancelRevealed(Control host)
    {
        if (s_revealing.Remove(host))
            host.LayoutUpdated -= EnterRevealed;
    }

    private static void EnterRevealed(object? sender, EventArgs e)
    {
        var host = (Control)sender!;
        CancelRevealed(host);
        if (!host.IsEffectivelyVisible)
            return;
        // A host shown in the same pass as one above it is part of that one's batch.
        for (var visual = host.GetVisualParent(); visual is not null; visual = visual.GetVisualParent())
        {
            if (visual is Control above && s_revealing.Contains(above))
                return;
        }
        EnterUnder(host);
    }

    private static void EnterUnder(Control host)
    {
        EnterUnder(host, host);
        ArrivalBatch.ResolveLaidOut();
    }

    private static void EnterUnder(Visual parent, Control batchKey)
    {
        foreach (var child in parent.GetVisualChildren())
        {
            if (!child.IsVisible || child is not Control control)
                continue;
            CancelRevealed(control);
            TrackerOf(control)?.Reenter(batchKey);
            EnterUnder(control, batchKey);
        }
    }

    /// <summary>Whether <paramref name="target"/>, a member of a batch or its ghost, was marked with <see cref="IsOriginProperty"/> as it arrived or left.</summary>
    internal static bool IsBatchOrigin(object target) => target is Control control && (TrackerOf(control)?.IsOrigin ?? GetIsOrigin(control));

    /// <summary>
    /// What <paramref name="control"/>, which has just attached, arrived as. The content of an item container enters only
    /// when its item was just added: a virtualizing list realizes and recycles containers as it scrolls, which is neither.
    /// </summary>
    internal static PresenceMoment ClassifyArrival(Control control)
    {
        var moment = LoadMoment(control);
        if (ItemContainers.OwnerOfItem(control.GetVisualParent()) is not { } owner || moment == PresenceMoment.Initial)
            return moment;
        // Confirmed only at the container's first layout pass; a decline plays the entrance then (EnterDeclined).
        if (control.DataContext is { } item && ItemTransfers.IsTransferredIn(owner, item))
            return PresenceMoment.Move;
        if (ItemChanges.Of(owner) is not { } changes || changes.Added.Contains(control.DataContext!))
            return moment;
        if (changes.Moved.Contains(control.DataContext!))
            return PresenceMoment.Move;
        return changes.Reset ? PresenceMoment.Initial : PresenceMoment.Realize;
    }

    internal static PresenceMoment LoadMoment(Control control)
    {
        for (var visual = control.GetVisualParent(); visual is not null; visual = visual.GetVisualParent())
        {
            if (visual is not Control ancestor)
                continue;
            if (IsPrestoPage(ancestor))
                return PresenceMoment.Initial;
            // The surface moves the content it swaps in itself; what is inside that content arrives with it.
            if (ancestor is IContentStage and Control { IsLoaded: true })
                return control.GetVisualParent() is IContentSlot ? PresenceMoment.Move : PresenceMoment.Initial;
            if (IsContainerPart(ancestor))
                continue;
            if (ancestor.IsLoaded)
                return PresenceMoment.Enter;
            // A panel realizing its first item has one child for a moment, so only a child count outside panels means a wrapper.
            // A layer manager's layers, made on first use, are visual children beside the one it wraps.
            if (ancestor is Panel || (ancestor is not VisualLayerManager && ancestor.GetVisualChildren().Count() != 1))
                break;
        }
        return PresenceMoment.Initial;
    }

    /// <summary>
    /// What <paramref name="control"/>, which has just detached from <paramref name="parent"/>, left as, and for an exit
    /// where it was, in its window's coordinates. The content of an item container exits only when its item was just
    /// removed or its list reset.
    /// </summary>
    internal static (PresenceMoment Moment, Point Position) ClassifyDeparture(Control control, Visual? parent)
    {
        if (parent is null || !parent.IsAttachedToVisualTree() || TopLevel.GetTopLevel(parent) is not { } top)
            return (PresenceMoment.Unload, default);
        // A view shown again re-creates its item containers before it has loaded, which is part of its load and not an exit.
        if (parent.FindAncestorOfType<Control>(includeSelf: true) is { IsLoaded: false })
            return (PresenceMoment.Unload, default);
        if (IsPrestoPage(parent) || !IsOnScreen(parent))
            return (PresenceMoment.Unload, default);
        if (ItemContainers.OwnerOfItem(parent) is { } owner &&
            ((ItemChanges.Of(owner) is { Reset: false } changes && (control.DataContext is not { } item || !changes.Removed.Contains(item))) ||
             (control.DataContext is { } left && ItemTransfers.IsClaimed(owner, left))))
        {
            return (PresenceMoment.Recycle, default);
        }

        // The removed subtree has not been laid out again, so its bounds still hold where it sat in the parent it was cut from.
        var position = default(Point);
        Visual visual = control;
        while (true)
        {
            // What hid with a host above it is not drawn either.
            if (visual.Opacity == 0 || (visual != control && !visual.IsVisible))
                return (PresenceMoment.Unload, default);
            position += visual.Bounds.Position;
            if (visual.GetVisualParent() is not { } above)
                break;
            if (above is VisualLayerManager manager ? manager.Child != visual : above.GetVisualChildren().Count() != 1)
                return (PresenceMoment.Unload, default);
            visual = above;
        }
        // Content its popup waits for has left by now, and goes with the popup when that could not wait.
        if (visual is Control { Parent: Popup } presenter && SurfaceHost(presenter, ExitOnHideProperty) is not null)
            return (PresenceMoment.Unload, default);
        return parent.TranslatePoint(position, top) is { } onScreen ? (PresenceMoment.Exit, onScreen) : (PresenceMoment.Unload, default);
    }

    /// <summary>
    /// Watches the list whose item <paramref name="control"/> shows, which keeps a virtualized list's realizations from
    /// classifying as entering; null when it shows no list item.
    /// </summary>
    internal static ItemChanges? WatchOwnerList(Control control) =>
        control.DataContext is not null && ItemContainers.OwnerOfItem(control.GetVisualParent()) is { } owner ? ItemChanges.For(owner) : null;

    // What the theme builds between an item's content and its container; an items panel in there groups rows of its own.
    private static bool IsContainerPart(Control control) =>
        control is not Panel { IsItemsHost: true } && ItemContainers.ItemContainerOf(control) is { } container && container != control;

    /// <summary>What keys the batch of an element whose parent is <paramref name="from"/>: its nearest panel, else the top level.</summary>
    internal static Visual? BatchKey(Visual? from)
    {
        for (var visual = from; visual is not null; visual = visual.GetVisualParent())
        {
            if (visual is TopLevel || (visual is Panel panel && !IsContainerPart(panel)))
                return visual;
        }
        return null;
    }

    // A page navigated in or away under a Presto transition is part of that transition, not an arrival or exit of its own.
    private static bool IsPrestoPage(Visual host) => ((host as Control)?.TemplatedParent switch
    {
        TransitioningContentControl owner => owner.PageTransition,
        NavigationPage owner => owner.PageTransition,
        TabControl owner when host is ContentPresenter => owner.PageTransition,
        _ => ItemContainers.OwnerOfItem(host) is Carousel carousel ? carousel.PageTransition : null,
    }) is PrestoPageTransition;

    internal static bool IsOnScreen(Visual from)
    {
        if (!from.IsEffectivelyVisible)
            return false;
        for (Visual? visual = from; visual is not null; visual = visual.GetVisualParent())
        {
            if (visual.Opacity == 0)
                return false;
        }
        return true;
    }

    /// <summary>The items of <paramref name="list"/> whose rows have been shown, which <see cref="RevealOnceProperty"/> does not reveal again.</summary>
    internal static IReadOnlySet<object> Seen(ItemsControl list) => ItemChanges.For(list).Seen;

    /// <summary>Whether a value comes out wrong before the whole batch is there and laid out.</summary>
    internal static bool NeedsLayout(AnimationParams parameters) => Contains(parameters, static raw => raw is Stagger { NeedsGroup: true } or FunctionValue { Target: FoldOffset });

    internal static void Remeasure(AnimationParams parameters, Func<Visual, Visual?>? replace = null) => Contains(parameters, raw =>
    {
        if (raw is Stagger stagger)
            stagger.Remeasure(stagger.Origin is Visual origin ? replace?.Invoke(origin) : null);
        return false;
    });

    private static bool Contains(AnimationParams parameters, Func<object?, bool> matches)
    {
        if (CompositorCompiler.Contains(parameters.Delay, matches) || CompositorCompiler.Contains(parameters.Duration, matches))
            return true;
        var properties = MotionTracker.Expand(parameters);
        for (var i = 0; i < properties.Count; i++)
        {
            if (CompositorCompiler.Contains(properties[i].Value, matches))
                return true;
        }
        return false;
    }

    /// <summary>Reveals <paramref name="row"/>, which its list held from its realization until a layout pass showed it.</summary>
    internal static void RevealHeld(Control row) => row.GetValue(TrackerProperty)?.Reveal();

    /// <summary>Plays the arrivals that a transfer, declined at its first layout pass, withheld from <paramref name="container"/> and its content.</summary>
    internal static void EnterDeclined(Visual container)
    {
        (container as Control)?.GetValue(TrackerProperty)?.EnterDeclined();
        foreach (var child in container.GetVisualChildren())
            EnterDeclined(child);
    }

    /// <summary>Reverts the arrival of <paramref name="control"/>, for another entrance to play instead.</summary>
    internal static void RevertArrival(Control control) => control.GetValue(TrackerProperty)?.RevertArrival();
}
