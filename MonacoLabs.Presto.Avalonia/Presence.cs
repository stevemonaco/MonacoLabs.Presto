using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace MonacoLabs.Presto;

/// <summary>
/// Lifecycle animations: what plays when an element appears with its view (<see cref="InitialProperty"/>), arrives on its
/// own into a view that has loaded (<see cref="EnterProperty"/>), either of those (<see cref="ArriveProperty"/>), is
/// scrolled into view (<see cref="RevealProperty"/>), or leaves on its own
/// (<see cref="ExitProperty"/>). An element that leaves with its whole view, such as a page navigated away, plays nothing. Every arrival and departure is classified once, by one rule, so they never disagree about what happened.
/// </summary>
/// <remarks>
/// <para>
/// A removed control cannot be kept, since an items container may be recycled and a panel child re-added the moment it
/// leaves, so an exit plays on a ghost: a snapshot of the element shown in the nearest <see cref="OverlayLayer"/>, where
/// the element was drawn and clipped as it was. The ghost is an <see cref="Image"/>, so an exit animates the transform
/// shorthands and <c>Opacity</c>, and content that was animating inside the element holds still. The transform the
/// shorthands hold moves onto the ghost; any other render transform, such as a style's pressed scale, is drawn into the
/// snapshot, which is cropped to the element's untransformed box.
/// </para>
/// <para>
/// Elements that arrive in one pass under the same panel form a batch, and each one's position in it is the index its
/// animation resolves function values and <see cref="Presto.Stagger"/> with, so <c>Delay(Presto.Stagger(40))</c> ripples
/// a list in, and rows a scroll reveals together ripple the same way. A stagger that depends on the whole batch, such as
/// one from <see cref="StaggerFrom.Center"/> or <see cref="StaggerFrom.Last"/>, a range or a grid, plays once the layout
/// pass that forms the batch ends, before anything is drawn; a function value alone sees the arrivals so far as its
/// total. Exits under one panel in one dispatcher turn form a batch too, whose ghosts stand as drawn until the turn ends
/// and then start their exits ordered by where they stand, top to bottom, so their staggers know the whole batch too.
/// </para>
/// <para>
/// A host whose <see cref="ModeProperty"/> is <see cref="PresenceMode.Wait"/> holds what arrives or is shown under it at
/// opacity 0, its entrance not yet played, while a ghost of something that left it is still exiting. A show waits for exits
/// that start later in the same dispatcher turn too, so an empty-state line bound to a list's <c>Count</c> appears once
/// the last row has left.
/// </para>
/// <para>
/// An element's own <see cref="Visual.IsVisible"/> flip is a moment too: shown, it plays <see cref="EnterProperty"/>, or
/// <see cref="InitialProperty"/> while its view is still loading; hidden while drawn on screen, it plays
/// <see cref="ExitProperty"/> as <see cref="HideModeProperty"/> says. Only flips of the value set below
/// <see cref="BindingPriority.Animation"/> count, so Presto's own visibility writes play nothing.
/// A host with <see cref="EnterOnShowProperty"/> shown also replays the entrances of the descendants it reveals, and one
/// with <see cref="ExitOnHideProperty"/> hidden first plays the exits of those it shows.
/// </para>
/// <para>
/// <see cref="Animate.OnAttachedProperty"/> is the raw trigger beside these: it plays on every attach, unclassified.
/// </para>
/// </remarks>
public static partial class Presence
{
    /// <summary>
    /// Plays the builder on the element when it appears as part of a view's initial load: the window's first show, a page
    /// navigated in, the items a list is realized with during its first layout, or a view shown again.
    /// </summary>
    /// <remarks>
    /// An arrival is initial unless the element's first host that is already loaded (<see cref="Control.IsLoaded"/>) is
    /// reached through ancestors that are new and wrap only it; see <see cref="EnterProperty"/>. The animation reverts when
    /// the element detaches.
    /// </remarks>
    public static readonly AttachedProperty<AnimationBuilder?> InitialProperty =
        AvaloniaProperty.RegisterAttached<Control, AnimationBuilder?>("Initial", typeof(Presence));

    /// <summary>
    /// Plays the builder on the element when it arrives on its own into a view that has already loaded: an item added to
    /// its collection, content swapped into a <see cref="ContentControl"/>, a child added to a panel.
    /// </summary>
    /// <remarks>
    /// The element's ancestors are walked up past the ones that are not loaded yet and wrap only it, such as a fresh item
    /// container, whatever its template holds; any other panel stops the walk. The arrival enters when the ancestor that stops the walk is loaded. The
    /// animation reverts when the element detaches, after any exit has snapshotted it.
    /// </remarks>
    public static readonly AttachedProperty<AnimationBuilder?> EnterProperty =
        AvaloniaProperty.RegisterAttached<Control, AnimationBuilder?>("Enter", typeof(Presence));

    /// <summary>
    /// Plays the builder on the element on every classified arrival, initial load and enter alike. A set
    /// <see cref="InitialProperty"/> or <see cref="EnterProperty"/> wins for its own moment.
    /// </summary>
    public static readonly AttachedProperty<AnimationBuilder?> ArriveProperty =
        AvaloniaProperty.RegisterAttached<Control, AnimationBuilder?>("Arrive", typeof(Presence));

    /// <summary>
    /// Plays the builder on the element when it is scrolled into view: a row a virtualizing list realizes for an item it
    /// already had, or any other element inside a <see cref="ScrollViewer"/> crossing <see cref="RevealThresholdProperty"/>.
    /// It never plays on an initial load, an enter or a recycle.
    /// </summary>
    /// <remarks>
    /// <para>
    /// In a virtualizing list it plays in the layout pass that brings the row into view, so a row realized out of view, as
    /// a list does when it re-estimates after a change above, reveals when scrolled to. Rows shown in one pass stagger in
    /// realization order.
    /// </para>
    /// <para>
    /// Anywhere else under a <see cref="ScrollViewer"/>, a list that does not virtualize included, the element is held at
    /// opacity 0 from its attach until it crosses the threshold, one already in view crossing it on its first frame.
    /// Elements that cross in the same frame play as one batch in reading order, a frame later, so
    /// <c>Delay(Presto.Stagger(40))</c> ripples them in. It does nothing outside a <see cref="ScrollViewer"/>.
    /// </para>
    /// <para>The animation reverts when the row is recycled or the element detaches.</para>
    /// </remarks>
    public static readonly AttachedProperty<AnimationBuilder?> RevealProperty =
        AvaloniaProperty.RegisterAttached<Control, AnimationBuilder?>("Reveal", typeof(Presence));

    /// <summary>
    /// Whether <see cref="RevealProperty"/> plays only the first time the element's item is shown, so rows scrolled back
    /// over stay still. Defaults to true. Outside a virtualizing list, an element that does reveal again is held hidden
    /// once it leaves the view.
    /// </summary>
    public static readonly AttachedProperty<bool> RevealOnceProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("RevealOnce", typeof(Presence), defaultValue: true);

    /// <summary>
    /// Where an element outside a virtualizing list counts as scrolled into view, as a <see cref="Events.ScrollThreshold"/>
    /// such as <c>"bottom-=120 top"</c>; unset, its top reaching the viewport's bottom.
    /// </summary>
    public static readonly AttachedProperty<string?> RevealThresholdProperty =
        AvaloniaProperty.RegisterAttached<Control, string?>("RevealThreshold", typeof(Presence));

    /// <summary>
    /// Plays the builder on a ghost of the element each time it leaves the visual tree on its own: its parent stays attached
    /// and has loaded, and every visual between it and the root of what was removed wraps only it. That is an item removed
    /// from a list, a panel child removed or a content swap, and not a whole page navigated away, which takes more than the
    /// element with it, nor the containers a list re-creates while a view it belongs to is loading again.
    /// </summary>
    /// <remarks>
    /// Set it on an item's template root, or on its container through an item container theme or a style. Elements leaving
    /// one panel in one dispatcher turn exit as a batch, indexed by where their ghosts stand, top to bottom, with the
    /// batch's ghosts as the targets staggers resolve against; a ghost's <c>DataContext</c> is its element's. An element
    /// that attaches again while its ghost waits or is still exiting dismisses the ghost, and so does a row's transfer to a list of
    /// its <see cref="Animate.ItemGroupProperty"/>, which plays neither the exit nor the arrival. It also plays when the element's own
    /// <see cref="Visual.IsVisible"/> turns false; see <see cref="HideModeProperty"/>.
    /// </remarks>
    public static readonly AttachedProperty<AnimationBuilder?> ExitProperty =
        AvaloniaProperty.RegisterAttached<Control, AnimationBuilder?>("Exit", typeof(Presence));

    /// <summary>
    /// Whether the element is where the stagger of a batch it arrives or leaves in starts, for a recipe extension with
    /// <see cref="RecipeExtension.FromOrigin"/>. With several marked, the last in batch order is; with none, the first element.
    /// </summary>
    /// <remarks>
    /// It is read as the element arrives or leaves, so clearing it later in the same command changes nothing. On its own it plays nothing.
    /// </remarks>
    public static readonly AttachedProperty<bool> IsOriginProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("IsOrigin", typeof(Presence));

    /// <summary>
    /// Whether the list scrolls to keep the first row in view where it is when items are added or removed above it, so a
    /// live list can take inserts while it is read. At the top it does not, and new items stay in view. A scroll that
    /// lands before the list has laid the change out ends the anchoring, so the scroll is kept. Nor does it while
    /// <see cref="Scroll.StickToEndProperty"/> holds the list at its end.
    /// </summary>
    public static readonly AttachedProperty<bool> ScrollAnchorProperty =
        AvaloniaProperty.RegisterAttached<ItemsControl, bool>("ScrollAnchor", typeof(Presence));

    /// <summary>
    /// Whether arrivals and shows under this content host or list wait for its exits to end. The nearest ancestor that
    /// sets it is the one that applies.
    /// </summary>
    /// <remarks>
    /// Under <see cref="PresenceMode.Wait"/>, a show with no exit in flight plays its entrance at the end of the dispatcher
    /// turn, before anything is drawn, held instead when an exit under the host started by then.
    /// </remarks>
    public static readonly AttachedProperty<PresenceMode> ModeProperty =
        AvaloniaProperty.RegisterAttached<Control, PresenceMode>("Mode", typeof(Presence));

    /// <summary>
    /// Where <see cref="ExitProperty"/> plays when the element's own <see cref="Visual.IsVisible"/> turns false. Defaults to
    /// <see cref="PresenceHideMode.Hold"/>.
    /// </summary>
    /// <remarks>
    /// <see cref="PresenceHideMode.Hold"/> keeps the element visible at <see cref="BindingPriority.Animation"/> while the
    /// exit plays on it, then lets the hidden value show; <see cref="Animate.ItemLayoutProperty"/> or
    /// <see cref="Animate.ContentSizeProperty"/> can close the slot afterwards. Showing it again mid-exit plays the exit back
    /// from where it stands. A held hide leaves no ghost, so it starts no <see cref="PresenceMode.Wait"/>.
    /// <see cref="PresenceHideMode.Ghost"/> plays the exit on a ghost, as a departure does, and showing the element again
    /// dismisses the ghost and plays its entrance; <see cref="ExitOnHideProperty"/> does nothing there, since the content
    /// leaves with the picture.
    /// </remarks>
    public static readonly AttachedProperty<PresenceHideMode> HideModeProperty =
        AvaloniaProperty.RegisterAttached<Control, PresenceHideMode>("HideMode", typeof(Presence));

    /// <summary>
    /// Whether the element's own <see cref="Visual.IsVisible"/> turning true replays the entrances of the descendants it
    /// reveals, which get no notification of their own. Defaults to false.
    /// </summary>
    /// <remarks>
    /// Its visible descendants with <see cref="EnterProperty"/> or <see cref="ArriveProperty"/> play that builder as one
    /// batch in visual-tree order once the pass that shows them has laid them out, so <c>Delay(Presto.Stagger(40))</c>
    /// ripples them in. A descendant hidden itself is skipped, and one under a nested host shown in the same pass plays
    /// once. The host's own entrance is not part of the batch and starts in the same frame. Hiding the host plays only its
    /// own <see cref="ExitProperty"/> unless <see cref="ExitOnHideProperty"/> is set. In the Fluent templates set it,
    /// through a <c>/template/</c> style, on the part that collapses: an <see cref="Expander"/>'s
    /// <c>Border#ExpanderContent</c> or a <see cref="TreeViewItem"/>'s <c>PART_ItemsPresenter</c>. A popup opening counts
    /// as a show; see <see cref="Popover"/>.
    /// </remarks>
    public static readonly AttachedProperty<bool> EnterOnShowProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("EnterOnShow", typeof(Presence));

    /// <summary>
    /// Whether the element's own <see cref="Visual.IsVisible"/> turning false first plays the <see cref="ExitProperty"/> of
    /// the descendants it shows, and keeps it visible until the last of them ends. Defaults to false.
    /// </summary>
    /// <remarks>
    /// They play on the elements themselves as one batch in visual-tree order, whose total is known, so
    /// <c>Presto.Stagger(20, new() { From = StaggerFrom.Last })</c> starts at the last row; <see cref="HideOrderProperty"/>
    /// times the host's own exit against them. A descendant hidden itself is skipped, and a nested host hidden in the same
    /// pass joins the batch. Showing the host again before it has hidden plays every exit back from where it stands. A host
    /// that leaves the visual tree plays none of them. A popup closing counts as a hide; see <see cref="Popover"/>.
    /// </remarks>
    public static readonly AttachedProperty<bool> ExitOnHideProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("ExitOnHide", typeof(Presence));

    /// <summary>
    /// When the host's own <see cref="ExitProperty"/> plays relative to the exits <see cref="ExitOnHideProperty"/> plays
    /// inside it. Defaults to <see cref="MotionOrder.AfterChildren"/>.
    /// </summary>
    public static readonly AttachedProperty<MotionOrder> HideOrderProperty =
        AvaloniaProperty.RegisterAttached<Control, MotionOrder>("HideOrder", typeof(Presence), defaultValue: MotionOrder.AfterChildren);

    private static readonly AttachedProperty<PresenceTracker?> TrackerProperty =
        AvaloniaProperty.RegisterAttached<Control, PresenceTracker?>("Tracker", typeof(Presence));

    private static bool s_endingTurn;

    static Presence()
    {
        InitialProperty.Changed.AddClassHandler<Control>(HandleChanged);
        EnterProperty.Changed.AddClassHandler<Control>(HandleChanged);
        ArriveProperty.Changed.AddClassHandler<Control>(HandleChanged);
        RevealProperty.Changed.AddClassHandler<Control>(HandleChanged);
        ExitProperty.Changed.AddClassHandler<Control>(HandleChanged);
        EnterOnShowProperty.Changed.AddClassHandler<Control>(HandleChanged);
        ExitOnHideProperty.Changed.AddClassHandler<Control>(HandleChanged);
        IsOriginProperty.Changed.AddClassHandler<Control>((control, _) =>
        {
            if (TrackerOf(control) is { } tracker && IsBeingRemoved(control))
                tracker.OriginWithdrawn |= !GetIsOrigin(control);
        });
        ScrollAnchorProperty.Changed.AddClassHandler<ItemsControl>((list, _) => ItemChanges.For(list));
        ModeProperty.Changed.AddClassHandler<Control>((host, _) =>
        {
            if (GetMode(host) != PresenceMode.Wait)
                PresenceWaiting.Of(host)?.Release();
        });
        // It watches popups open, and a popup may carry only EnterOnShow or ExitOnHide.
        Popover.Install();
    }

    /// <summary>Gets the builder played on <paramref name="control"/> when it appears with its view.</summary>
    public static AnimationBuilder? GetInitial(Control control) => control.GetValue(InitialProperty);

    /// <summary>Sets the builder played on <paramref name="control"/> when it appears with its view.</summary>
    public static void SetInitial(Control control, AnimationBuilder? value) => control.SetValue(InitialProperty, value);

    /// <summary>Gets the builder played on <paramref name="control"/> when it arrives on its own.</summary>
    public static AnimationBuilder? GetEnter(Control control) => control.GetValue(EnterProperty);

    /// <summary>Sets the builder played on <paramref name="control"/> when it arrives on its own.</summary>
    public static void SetEnter(Control control, AnimationBuilder? value) => control.SetValue(EnterProperty, value);

    /// <summary>Gets the builder played on <paramref name="control"/> when it appears with its view or arrives on its own.</summary>
    public static AnimationBuilder? GetArrive(Control control) => control.GetValue(ArriveProperty);

    /// <summary>Sets the builder played on <paramref name="control"/> when it appears with its view or arrives on its own.</summary>
    public static void SetArrive(Control control, AnimationBuilder? value) => control.SetValue(ArriveProperty, value);

    /// <summary>Gets the builder played on <paramref name="control"/> when it is scrolled into view.</summary>
    public static AnimationBuilder? GetReveal(Control control) => control.GetValue(RevealProperty);

    /// <summary>Sets the builder played on <paramref name="control"/> when it is scrolled into view.</summary>
    public static void SetReveal(Control control, AnimationBuilder? value) => control.SetValue(RevealProperty, value);

    /// <summary>Gets whether <paramref name="control"/> reveals only the first time its item is shown.</summary>
    public static bool GetRevealOnce(Control control) => control.GetValue(RevealOnceProperty);

    /// <summary>Sets whether <paramref name="control"/> reveals only the first time its item is shown.</summary>
    public static void SetRevealOnce(Control control, bool value) => control.SetValue(RevealOnceProperty, value);

    /// <summary>Gets where <paramref name="control"/> counts as scrolled into view.</summary>
    public static string? GetRevealThreshold(Control control) => control.GetValue(RevealThresholdProperty);

    /// <summary>Sets where <paramref name="control"/> counts as scrolled into view.</summary>
    public static void SetRevealThreshold(Control control, string? value) => control.SetValue(RevealThresholdProperty, value);

    /// <summary>Gets the builder played on a ghost of <paramref name="control"/> when it leaves.</summary>
    public static AnimationBuilder? GetExit(Control control) => control.GetValue(ExitProperty);

    /// <summary>Sets the builder played on a ghost of <paramref name="control"/> when it leaves.</summary>
    public static void SetExit(Control control, AnimationBuilder? value) => control.SetValue(ExitProperty, value);

    /// <summary>Gets whether the stagger of a batch <paramref name="control"/> is in starts at it.</summary>
    public static bool GetIsOrigin(Control control) => control.GetValue(IsOriginProperty);

    /// <summary>Sets whether the stagger of a batch <paramref name="control"/> is in starts at it.</summary>
    public static void SetIsOrigin(Control control, bool value) => control.SetValue(IsOriginProperty, value);

    /// <summary>Gets whether <paramref name="list"/> keeps its first visible row in place when items change above it.</summary>
    public static bool GetScrollAnchor(ItemsControl list) => list.GetValue(ScrollAnchorProperty);

    /// <summary>Sets whether <paramref name="list"/> keeps its first visible row in place when items change above it.</summary>
    public static void SetScrollAnchor(ItemsControl list, bool value) => list.SetValue(ScrollAnchorProperty, value);

    /// <summary>Gets whether arrivals under <paramref name="host"/> wait for its exits to end.</summary>
    public static PresenceMode GetMode(Control host) => host.GetValue(ModeProperty);

    /// <summary>Sets whether arrivals under <paramref name="host"/> wait for its exits to end.</summary>
    public static void SetMode(Control host, PresenceMode value) => host.SetValue(ModeProperty, value);

    /// <summary>Gets where the exit of <paramref name="control"/> plays when it is hidden.</summary>
    public static PresenceHideMode GetHideMode(Control control) => control.GetValue(HideModeProperty);

    /// <summary>Sets where the exit of <paramref name="control"/> plays when it is hidden.</summary>
    public static void SetHideMode(Control control, PresenceHideMode value) => control.SetValue(HideModeProperty, value);

    /// <summary>Gets whether showing <paramref name="host"/> replays the entrances of the descendants it reveals.</summary>
    public static bool GetEnterOnShow(Control host) => host.GetValue(EnterOnShowProperty);

    /// <summary>Sets whether showing <paramref name="host"/> replays the entrances of the descendants it reveals.</summary>
    public static void SetEnterOnShow(Control host, bool value) => host.SetValue(EnterOnShowProperty, value);

    /// <summary>Gets whether hiding <paramref name="host"/> first plays the exits of the descendants it shows.</summary>
    public static bool GetExitOnHide(Control host) => host.GetValue(ExitOnHideProperty);

    /// <summary>Sets whether hiding <paramref name="host"/> first plays the exits of the descendants it shows.</summary>
    public static void SetExitOnHide(Control host, bool value) => host.SetValue(ExitOnHideProperty, value);

    /// <summary>Gets when the own exit of <paramref name="host"/> plays relative to those inside it.</summary>
    public static MotionOrder GetHideOrder(Control host) => host.GetValue(HideOrderProperty);

    /// <summary>Sets when the own exit of <paramref name="host"/> plays relative to those inside it.</summary>
    public static void SetHideOrder(Control host, MotionOrder value) => host.SetValue(HideOrderProperty, value);

    internal static PresenceTracker? TrackerOf(Visual visual) => visual.GetValue(TrackerProperty);

    /// <summary>
    /// Snapshots <paramref name="element"/> into the overlay layer nearest <paramref name="anchor"/> at <paramref name="position"/> in its window
    /// and plays <paramref name="exit"/> on it at once, in no batch, on <paramref name="thread"/>; see <see cref="ExitGhost.Place"/>.
    /// </summary>
    /// <returns>The exit animation, whose completion or cancellation removes the ghost; null when there is nothing to draw or nowhere to draw it.</returns>
    internal static ThreadedAnimation? Ghost(Control element, Visual anchor, Point position, AnimationBuilder exit, AnimationThread? thread = null, bool? mirrored = null) =>
        ExitGhost.Place(element, anchor, position, exit, null, thread, mirrored)?.Start(0, null);

    // Send priority: after a collection change has detached all its containers, before layout.
    internal static void EndTurnLater()
    {
        if (s_endingTurn)
            return;
        s_endingTurn = true;
        Dispatcher.UIThread.Post(EndTurn, DispatcherPriority.Send);
    }

    private static void EndTurn()
    {
        s_endingTurn = false;
        try
        {
            ExitGhost.StartBatches();
        }
        finally
        {
            try
            {
                HideBatch.StartPending();
            }
            finally
            {
                PresenceTracker.EnterAllShown();
            }
        }
    }

    private static void HandleChanged(Control control, AvaloniaPropertyChangedEventArgs e)
    {
        if (Design.IsDesignMode)
            return;
        var tracker = control.GetValue(TrackerProperty);
        // Leaving the logical tree withdraws style setters before the visual detach that plays the exit.
        if (tracker is not null && IsBeingRemoved(control))
        {
            if (e.Property == ExitProperty && e.OldValue is AnimationBuilder exit)
                tracker.Withdrawn = exit;
            return;
        }
        if (ReleaseUnused(control))
            return;
        if (tracker is null)
            control.SetValue(TrackerProperty, tracker = new PresenceTracker(control));
        if (e.Property == InitialProperty || e.Property == EnterProperty || e.Property == ArriveProperty)
            tracker.ArrivalChanged();
        else if (e.Property == RevealProperty)
            tracker.Restart();
    }

    /// <summary>Lets go of <paramref name="control"/> once no property that needs a tracker is set on it.</summary>
    internal static bool ReleaseUnused(Control control)
    {
        if (!IsUnused(control))
            return false;
        control.GetValue(TrackerProperty)?.Release();
        control.ClearValue(TrackerProperty);
        return true;
    }

    private static bool IsBeingRemoved(Control control) => control.IsAttachedToVisualTree() && !((ILogical)control).IsAttachedToLogicalTree;

    private static bool IsUnused(Control control) =>
        GetInitial(control) is null && GetEnter(control) is null && GetArrive(control) is null && GetReveal(control) is null && GetExit(control) is null &&
        !GetEnterOnShow(control) && !GetExitOnHide(control);
}
