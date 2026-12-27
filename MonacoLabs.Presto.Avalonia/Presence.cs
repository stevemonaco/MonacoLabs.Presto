using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Diagnostics;
using MonacoLabs.Presto.Events;
using MonacoLabs.Presto.Prebuilt;
using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Text;
using MonacoLabs.Presto.Transforms;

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
public static class Presence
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

    private static readonly AttachedProperty<Tracker?> TrackerProperty =
        AvaloniaProperty.RegisterAttached<Control, Tracker?>("Tracker", typeof(Presence));

    private static readonly AttachedProperty<Waiting?> WaitingProperty =
        AvaloniaProperty.RegisterAttached<Control, Waiting?>("Waiting", typeof(Presence));

    // Arrivals under one panel in one pass; cleared once the pass has rendered.
    private static readonly Dictionary<Visual, ArrivalBatch> s_batches = [];

    // Batches of elements already laid out that wait for the loop playing them to end.
    private static readonly List<ArrivalBatch> s_laidOut = [];

    // EnterOnShow hosts shown and waiting for the layout pass that reveals their descendants.
    private static readonly HashSet<Control> s_revealing = [];

    // Elements outside virtualizing lists that crossed their reveal threshold this frame.
    private static readonly List<Tracker> s_scrolledIn = [];

    // Elements shown under a Wait host this turn, whose entrances wait for the turn's exits to be known.
    private static readonly List<Tracker> s_shown = [];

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
                host.GetValue(WaitingProperty)?.Release();
        });
        // Its constructor watches popups open, and a popup may carry only EnterOnShow or ExitOnHide.
        RuntimeHelpers.RunClassConstructor(typeof(Popover).TypeHandle);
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

    private static void EnterOnLayout(Control host)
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
        ResolveLaidOut();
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

    internal static Tracker? TrackerOf(Visual visual) => visual.GetValue(TrackerProperty);

    /// <summary>
    /// What <paramref name="control"/>, which has just attached, arrived as. The content of an item container enters only
    /// when its item was just added: a virtualizing list realizes and recycles containers as it scrolls, which is neither.
    /// </summary>
    internal static PresenceMoment ClassifyArrival(Control control)
    {
        var moment = LoadMoment(control);
        if (OwnerOfItem(control.GetVisualParent()) is not { } owner || moment == PresenceMoment.Initial)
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

    private static PresenceMoment LoadMoment(Control control)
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
        if (OwnerOfItem(parent) is { } owner &&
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
    /// The list whose item <paramref name="parent"/> hosts as content: <paramref name="parent"/> is a list's items panel, an
    /// item container, or part of one's template, such as a <see cref="ListBoxItem"/>'s presenter. Null for anything else.
    /// </summary>
    internal static ItemsControl? OwnerOfItem(Visual? parent) =>
        // Found through the panel: a container being recycled has already lost the logical parent ItemsControlFromItemContainer reads.
        (parent is Panel { IsItemsHost: true } ? parent : ItemContainerOf(parent)?.GetVisualParent())?.FindAncestorOfType<ItemsControl>();

    /// <summary>
    /// Watches the list whose item <paramref name="control"/> shows, which keeps a virtualized list's realizations from
    /// classifying as entering; null when it shows no list item.
    /// </summary>
    internal static ItemChanges? WatchOwnerList(Control control) =>
        control.DataContext is not null && OwnerOfItem(control.GetVisualParent()) is { } owner ? ItemChanges.For(owner) : null;

    /// <summary>The item container <paramref name="parent"/> is, or is part of the template of; null for anything else.</summary>
    internal static Control? ItemContainerOf(Visual? parent)
    {
        if (parent is not Control host)
            return null;
        var container = IsItemContainer(host) ? host : host.TemplatedParent as Control;
        return container is not null && IsItemContainer(container) ? container : null;
    }

    /// <summary>The item container <paramref name="element"/> left with when it, or the container itself, was cut from <paramref name="cutFrom"/>; null for anything else.</summary>
    internal static Control? ContainerLeftWith(Control element, Visual? cutFrom) =>
        cutFrom is Panel { IsItemsHost: true } ? element.GetSelfAndVisualAncestors().Last() as Control : ItemContainerOf(cutFrom);

    // What the theme builds between an item's content and its container; an items panel in there groups rows of its own.
    private static bool IsContainerPart(Control control) =>
        control is not Panel { IsItemsHost: true } && ItemContainerOf(control) is { } container && container != control;

    /// <summary>What keys the batch of an element whose parent is <paramref name="from"/>: its nearest panel, else the top level.</summary>
    private static Visual? BatchKey(Visual? from)
    {
        for (var visual = from; visual is not null; visual = visual.GetVisualParent())
        {
            if (visual is TopLevel || (visual is Panel panel && !IsContainerPart(panel)))
                return visual;
        }
        return null;
    }

    private static Control? ModeHost(Visual? from)
    {
        for (var visual = from; visual is not null; visual = OwnerOfItem(visual) ?? visual.GetVisualParent())
        {
            if (visual is Control host && host.IsSet(ModeProperty))
                return host;
        }
        return null;
    }

    private static bool IsItemContainer(Control control) => control.GetVisualParent() is Panel { IsItemsHost: true };

    // A page navigated in or away under a Presto transition is part of that transition, not an arrival or exit of its own.
    private static bool IsPrestoPage(Visual host) => ((host as Control)?.TemplatedParent switch
    {
        TransitioningContentControl owner => owner.PageTransition,
        NavigationPage owner => owner.PageTransition,
        TabControl owner when host is ContentPresenter => owner.PageTransition,
        _ => OwnerOfItem(host) is Carousel carousel ? carousel.PageTransition : null,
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

    internal static bool HasPendingBatch(Visual key) => s_batches.ContainsKey(key);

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
        if (IsUnused(control))
        {
            tracker?.Release();
            control.ClearValue(TrackerProperty);
            return;
        }
        if (tracker is null)
            control.SetValue(TrackerProperty, tracker = new Tracker(control));
        if (e.Property == InitialProperty || e.Property == EnterProperty || e.Property == ArriveProperty)
            tracker.ArrivalChanged();
        else if (e.Property == RevealProperty)
            tracker.Restart();
    }

    private static bool IsBeingRemoved(Control control) => control.IsAttachedToVisualTree() && !((ILogical)control).IsAttachedToLogicalTree;

    // Send priority: after a collection change has detached all its containers, before layout.
    private static void EndTurnLater()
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
                var shown = s_shown.ToArray();
                s_shown.Clear();
                foreach (var tracker in shown)
                    tracker.EnterShown();
            }
        }
    }

    private static bool IsUnused(Control control) =>
        GetInitial(control) is null && GetEnter(control) is null && GetArrive(control) is null && GetReveal(control) is null && GetExit(control) is null &&
        !GetEnterOnShow(control) && !GetExitOnHide(control);

    private static AnimationBuilder? ArrivalBuilder(Control control, PresenceMoment moment) => moment switch
    {
        PresenceMoment.Initial => GetInitial(control) ?? GetArrive(control),
        PresenceMoment.Enter => GetEnter(control) ?? GetArrive(control),
        PresenceMoment.Realize => GetReveal(control),
        _ => null,
    };

    /// <summary>Resolves the batches formed by elements that were laid out already, which no later layout pass does.</summary>
    internal static void ResolveLaidOut()
    {
        if (s_laidOut.Count == 0)
            return;
        var batches = s_laidOut.ToArray();
        s_laidOut.Clear();
        foreach (var batch in batches)
            batch.Resolve();
    }

    /// <summary>Whether a value comes out wrong before the whole batch is there and laid out.</summary>
    private static bool NeedsLayout(AnimationParams parameters) => Contains(parameters, static raw => raw is Stagger { NeedsGroup: true } or FunctionValue { Target: FoldOffset });

    private static void Remeasure(AnimationParams parameters, Func<Visual, Visual?>? replace = null) => Contains(parameters, raw =>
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

    /// <summary>The arrivals under <paramref name="key"/> in one pass, in order, and the tracks they share.</summary>
    internal sealed class ArrivalBatch(Visual key)
    {
        private bool _waits;

        public List<object> Elements { get; } = [];

        public TrackCache Tracks { get; } = [];

        /// <summary>Resolves the batch once it is complete: after the layout pass that forms it, or the loop that does when <paramref name="laidOut"/>.</summary>
        public void ResolveLater(bool laidOut)
        {
            if (_waits)
                return;
            _waits = true;
            if (laidOut)
                s_laidOut.Add(this);
            else
                ItemChanges.AfterLayout((Layoutable)key, Resolve, posted: false);
        }

        public void Close()
        {
            if (s_batches.GetValueOrDefault(key) == this)
                s_batches.Remove(key);
        }

        /// <summary>Plays the members that waited for the whole batch and its layout, each with its place among those still in it.</summary>
        public void Resolve()
        {
            Close();
            if (!key.IsAttachedToVisualTree())
                return;
            Tracker[] members = [.. Elements.Select(element => TrackerOf((Visual)element)).Where(tracker => tracker?.IsIn(this) == true)!];
            var targets = Array.ConvertAll(members, object (member) => member.Control);
            // All stand-ins go first, so positions are measured where the elements rest and not at their start values.
            foreach (var member in members)
                member.EndStandIn();
            for (var i = 0; i < members.Length; i++)
                members[i].PlayResolved(i, targets);
        }
    }

    /// <summary>Owns an element's lifecycle animations, so a departure snapshots its exit before reverting its entrance.</summary>
    internal sealed class Tracker : IHideExit
    {
        private readonly Control _control;
        private IRevertible? _arrival;
        // What the arrival moves, unless it plays on pieces.
        private string[]? _arrivalMoves;
        // What the arrival plays once its batch is complete, while it stands at its start values until then.
        private (ArrivalBatch Batch, AnimationBuilder Builder, AnimationParams Parameters, Scope? Scope)? _standsFor;
        // Has the states join an arrival on the UI thread, until it is reverted.
        private StateLoan? _arrivalLoan;
        private PresenceMoment _moment;
        // Whether _moment is this attach's: a tracker made after its control attached classifies at its first arrival builder.
        private bool _classified;
        private ItemChanges? _list;
        private ExitGhost? _ghost;
        private Point? _slot;
        private bool _recording;
        private bool _baseVisible;
        // The held exit: an Animation or CompositorAnimation of the element, or a PieceTargets of its split pieces.
        private IRevertible? _hide;
        private string[]? _exitMoves;
        private StateLoan? _exitLoan;
        private Action? _exitEnded;
        private Timer? _baseWatcher;
        // The exits of an ExitOnHide host and of what is inside it, from its hide to its end.
        private HideBatch? _batch;
        // The batch of a host above, which plays this element's exit.
        private HideBatch? _joined;
        // A show's entrance queued for the end of the turn under a Wait host.
        private AnimationBuilder? _shown;
        private ScrollObserver? _watch;
        // Holds an element outside a virtualizing list hidden until it is scrolled into view.
        private IDisposable? _unseen;

        public Tracker(Control control)
        {
            _control = control;
            _baseVisible = BaseVisible(control);
            control.AttachedToVisualTree += HandleAttached;
            control.DetachedFromVisualTree += HandleDetached;
            Motion.TrackerOf(control)?.SubscribeLast();
            control.PropertyChanged += HandleProperty;
        }

        public Control Control => _control;

        public AnimationBuilder? Exit => GetExit(_control);

        /// <summary>Whether the element has an opacity to show, which its mirror knows and it does not during a compositor fade.</summary>
        public bool IsDrawn => CompositorScratch.Seed(_control).Opacity != 0;

        public bool IsLeaving => _hide is not null || _batch is not null || _joined is not null;

        /// <summary>The exit a style setter held until the element left the logical tree, on its way to the visual detach.</summary>
        public AnimationBuilder? Withdrawn { get; set; }

        /// <summary>Whether the element was marked with <see cref="IsOriginProperty"/> until it left the logical tree, as <see cref="Withdrawn"/> is for its exit.</summary>
        public bool OriginWithdrawn { get; set; }

        /// <summary>Whether the element was marked as it last arrived or left.</summary>
        public bool IsOrigin { get; private set; }

        public void ReadOrigin() => IsOrigin = GetIsOrigin(_control);

        public void Release()
        {
            _control.AttachedToVisualTree -= HandleAttached;
            _control.DetachedFromVisualTree -= HandleDetached;
            _control.PropertyChanged -= HandleProperty;
            CancelRevealed(_control);
            CancelShown();
            Unwatch();
            _joined?.Leave(this);
            EndHide();
            Leave();
            StopRecording();
            RevertArrival();
        }

        /// <summary>
        /// A virtualizing panel moves the container of a removed item before its content detaches, so a row there records
        /// where it is drawn after every layout pass instead of being measured on the way out.
        /// </summary>
        private void StartRecording()
        {
            if (_recording || ItemContainerOf(_control.GetVisualParent()) is not { } container || container.GetVisualParent() is not VirtualizingPanel)
                return;
            _recording = true;
            _control.LayoutUpdated += RecordSlot;
            RecordSlot(null, EventArgs.Empty);
        }

        private void StopRecording()
        {
            if (!_recording)
                return;
            _recording = false;
            _control.LayoutUpdated -= RecordSlot;
            _slot = null;
        }

        private void RecordSlot(object? sender, EventArgs e)
        {
            // Kept in the layer's space, since a layer slid by a render transform brings no layout pass to record a slot again.
            if (_control.GetVisualParent() is { } parent && parent.FindAncestorOfType<VisualLayerManager>() is { } layer)
                _slot = parent.TranslatePoint(_control.Bounds.Position, layer);
        }

        private void HandleAttached(object? sender, VisualTreeAttachmentEventArgs e)
        {
            // A template binding activating on attach can set the base value the control already shows, which raises no change.
            _baseVisible = BaseVisible(_control);
            // The ghost stood in for this control, which is back.
            _ghost?.Cancel();
            _ghost = null;
            RevertArrival();
            ReadOrigin();
            Classify();
            if (_moment is PresenceMoment.Initial or PresenceMoment.Enter)
                PlayArrival(laidOut: false);
            if (GetReveal(_control) is not null && PlainScroller(_control) is { } scroller)
                Watch(scroller);
            if (GetExit(_control) is not null)
                StartRecording();
        }

        private void Classify()
        {
            _classified = true;
            var changes = WatchOwnerList(_control);
            _moment = ClassifyArrival(_control);
            // A container being recycled first hosts its template built for no item, which is not a row to reveal.
            if (_moment == PresenceMoment.Realize && changes is { Jumped: false } && GetReveal(_control) is not null &&
                (GetRevealOnce(_control) ? !changes.Seen.Contains(_control.DataContext!) : !changes.KeptInView(_control.DataContext!)))
            {
                // A panel re-estimating after a change above can realize rows out of view, so the pass that shows the row reveals it.
                _list = changes;
                changes.Held.Add(_control);
            }
            else
            {
                changes?.Seen.Add(_control.DataContext!);
            }
        }

        /// <summary>
        /// Plays the arrival a builder set between the attach and <see cref="Control.Loaded"/> calls for, as if it had been set
        /// at the attach, unless an arrival has played since; otherwise replays a running arrival (<see cref="Restart"/>).
        /// </summary>
        public void ArrivalChanged()
        {
            if (!_control.IsAttachedToVisualTree() || _control.IsLoaded || _arrival is not null || _shown is not null)
            {
                Restart();
                return;
            }
            ReadOrigin();
            if (!_classified)
                Classify();
            if (_moment is PresenceMoment.Initial or PresenceMoment.Enter)
                PlayArrival(laidOut: false);
        }

        private void PlayArrival(bool laidOut)
        {
            var builder = ArrivalBuilder(_control, _moment);
            if (ModeHost(_control.GetVisualParent())?.GetValue(WaitingProperty) is { } waiting)
            {
                waiting.Hold(_control, builder is null ? null : () => _arrival = Arrive(builder, laidOut: true));
            }
            else if (builder is not null)
            {
                _arrival = Arrive(builder, laidOut);
            }
        }

        /// <summary>
        /// Animates the element as the next arrival of its panel's batch, which gives the animation its index and
        /// the arrivals so far as the targets function values and staggers resolve against. When a value depends on the
        /// whole batch or its layout the element only stands at its start values, and plays once the batch is complete.
        /// </summary>
        /// <remarks>
        /// The panel, not the ancestor that classified the arrival, keys the batch: an item container that has loaded classifies
        /// its own content, and an <see cref="EnterOnShowProperty"/> host keys what it reveals. A text reveal
        /// (<see cref="TextReveal"/>) plays on its pieces instead, which are its own batch.
        /// </remarks>
        private IRevertible Arrive(AnimationBuilder builder, bool laidOut = false, Visual? batchKey = null)
        {
            PrestoAvalonia.EnsureInitialized();
            var parameters = builder.Resolve() with { HostLifetime = ThreadChoice.Own };
            using var origin = PrestoDiagnostics.Origin("Presence");
            if (PieceTargets.Play(_control, builder, parameters, PrestoAvalonia.GetThread(_control), "Presence") is { } reveal)
                return reveal;
            var key = batchKey ?? BatchKey(_control.GetVisualParent()) ?? _control;
            if (!s_batches.TryGetValue(key, out var batch))
            {
                s_batches[key] = batch = new ArrivalBatch(key);
                // Called from LayoutUpdated, AfterLayout would keep the batch open until the next pass.
                if (laidOut)
                    Dispatcher.UIThread.Post(batch.Close, DispatcherPriority.Background);
                else
                    ItemChanges.AfterLayout((Layoutable)key, batch.Close);
            }
            var elements = batch.Elements;
            // Content moved between two hosts in one pass attaches twice.
            var index = elements.IndexOf(_control);
            if (index < 0)
            {
                index = elements.Count;
                elements.Add(_control);
            }
            if (!NeedsLayout(parameters))
                return Play(builder, parameters, index, elements.ToArray(), batch.Tracks);

            _standsFor = (batch, builder, parameters, Engine.Current.CurrentScope);
            batch.ResolveLater(laidOut);
            // A replay from a changed builder brings no layout pass of its own.
            if (!laidOut)
                _control.InvalidateArrange();
            // Alone it has no distance to any origin, and the stagger's own may not have attached yet, which would throw.
            Remeasure(parameters, _ => _control);
            return Play(builder, parameters, 0, [_control], batch.Tracks, standIn: true);
        }

        private IRevertible Play(AnimationBuilder builder, AnimationParams parameters, int index, IReadOnlyList<object> targets, TrackCache tracks, bool standIn = false)
        {
            _arrivalMoves = MotionTracker.Moved(parameters);
            var thread = PrestoAvalonia.GetThread(_control);
            var compositor = ThreadChoice.IsCompositor(_control, builder, parameters, "Presence") && !ThreadChoice.JoinsUIThread(_control, thread, _arrivalMoves);
            if (standIn)
                parameters = parameters with { OnBegin = null, OnBeforeUpdate = null, OnUpdate = null, OnLoop = null, OnPause = null, OnComplete = null, OnRender = null };
            // The render thread draws nothing before the batch resolves, so a stand-in there need not pause.
            if (compositor)
                return PrestoAvalonia.RunOnCompositor(_control, parameters, index, targets, builder, tracks);
            StateLoan? loan = null;
            if (thread != AnimationThread.UIThread)
            {
                ThreadChoice.JoinUIThread(_control, _arrivalMoves);
                loan = _arrivalLoan = new StateLoan(_control, _arrivalMoves);
            }
            var arrival = new Animation(_control, parameters, null, 0, index: index, allTargets: targets).Init();
            if (loan is not null)
                arrival.WhenEnded(loan.Settle);
            if (standIn)
                arrival.Pause();
            return arrival;
        }

        /// <summary>Whether the element, which arrived in <paramref name="batch"/>, has not left it since.</summary>
        public bool IsIn(ArrivalBatch batch) => _standsFor is { } standIn ? standIn.Batch == batch : _control.IsAttachedToVisualTree();

        /// <summary>Takes the stand-in off the element, keeping of what it stands for the properties nothing has taken over since.</summary>
        public void EndStandIn()
        {
            if (_standsFor is not var (batch, builder, parameters, scope))
                return;
            _standsFor = null;
            var properties = new OrderedDictionary<string, TweenValue>(MotionTracker.Expand(parameters).Where(property => Drives(property.Key)));
            if (properties.Count == 0)
                return;
            // Reverted, it would put what was taken over back too.
            if (_arrival is Animation standIn)
                standIn.DropOverlapped();
            RevertArrival();
            Remeasure(parameters);
            _standsFor = (batch, builder, parameters with { Keyframes = null, Properties = properties }, scope);

            bool Drives(string property) => _arrival switch
            {
                CompositorAnimation arrival => arrival.Drives(_control, property),
                // An instant one has let go of its tweens, so nothing that took one over shows on it.
                Animation { Completed: true } => Motion.TrackerOf(_control)?.Drives(Presto.Canonicalize(_control, property)) != true,
                Animation arrival => arrival.Drives(Presto.Canonicalize(_control, property)),
                _ => false,
            };
        }

        /// <summary>Plays what the stand-in stood for, as member <paramref name="index"/> of <paramref name="targets"/> and in the scope of the arrival.</summary>
        public void PlayResolved(int index, IReadOnlyList<object> targets)
        {
            if (_standsFor is not var (batch, builder, parameters, arrivedIn))
                return;
            _standsFor = null;
            using var origin = PrestoDiagnostics.Origin("Presence");
            var engine = Engine.Current;
            var scope = engine.CurrentScope;
            engine.CurrentScope = arrivedIn;
            try
            {
                _arrival = Play(builder, parameters, index, targets, batch.Tracks);
            }
            finally
            {
                engine.CurrentScope = scope;
            }
        }

        public void EnterDeclined()
        {
            if (_moment != PresenceMoment.Move)
                return;
            _moment = PresenceMoment.Enter;
            PlayArrival(laidOut: true);
        }

        public void RevertArrival()
        {
            _arrival?.Revert();
            _arrival = null;
            _arrivalLoan?.End();
            _arrivalLoan = null;
            _standsFor = null;
        }

        public void Reveal()
        {
            if (GetReveal(_control) is not { } builder)
                return;
            _moment = PresenceMoment.Realize;
            ReadOrigin();
            _arrival = Arrive(builder, laidOut: true);
        }

        /// <summary>Replays a running arrival from the builders now set, or reverts it when its moment has none left.</summary>
        public void Restart()
        {
            if (_arrival is not (Animation { Completed: false } or CompositorAnimation { Completed: false } or PieceTargets { Animation: Animation { Completed: false } or CompositorAnimation { Completed: false } }))
                return;
            RevertArrival();
            _arrival = ArrivalBuilder(_control, _moment) is { } builder ? Arrive(builder) : null;
        }

        private void Watch(ScrollViewer scroller)
        {
            _unseen = Unseen(_control);
            using var origin = PrestoDiagnostics.Origin("Presence");
            _watch = PrestoAvalonia.OnScroll(new ScrollObserverParams
            {
                Target = _control,
                Container = scroller,
                Enter = GetRevealThreshold(_control) is { } threshold ? threshold : (ScrollThreshold?)null,
                OnEnter = _ => ScrolledIn(),
                OnLeave = _ => ScrolledOut(),
            });
        }

        private void ScrolledIn()
        {
            if (s_scrolledIn.Count == 0)
                Utils.Sync(_ => RevealScrolledIn());
            s_scrolledIn.Add(this);
        }

        private void ScrolledOut()
        {
            s_scrolledIn.Remove(this);
            if (_unseen is not null)
                return;
            RevertArrival();
            _unseen = Unseen(_control);
        }

        private static void RevealScrolledIn()
        {
            var crossed = s_scrolledIn.ToArray();
            s_scrolledIn.Clear();
            var at = Array.ConvertAll(crossed, tracker => tracker._control.TranslatePoint(default, tracker.Window) ?? default);
            Array.Sort(at, crossed, Comparer<Point>.Create((a, b) => a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X)));
            foreach (var tracker in crossed)
                tracker.RevealScrolled();
            ResolveLaidOut();
            // Each crossing is its own batch, so the next one does not stagger on from this one's last index.
            foreach (var tracker in crossed)
                s_batches.Remove(tracker.Window);
        }

        private Visual Window => TopLevel.GetTopLevel(_control) ?? _control;

        private void RevealScrolled()
        {
            if (GetRevealOnce(_control))
                Unwatch();
            _unseen?.Dispose();
            _unseen = null;
            RevertArrival();
            _moment = PresenceMoment.Realize;
            ReadOrigin();
            _arrival = GetReveal(_control) is { } builder ? Arrive(builder, laidOut: true, Window) : null;
        }

        private void Unwatch()
        {
            s_scrolledIn.Remove(this);
            _watch?.Revert();
            _watch = null;
            _unseen?.Dispose();
            _unseen = null;
        }

        private void Leave()
        {
            if (_list is not { } list)
                return;
            list.Held.Remove(_control);
            // A panel re-estimating for the scroll anchor recycles rows the reader has not seen revealed.
            if (list.Anchoring && _arrival is Animation { Completed: false } or CompositorAnimation { Completed: false } && _control.DataContext is { } item)
                list.Seen.Remove(item);
            _list = null;
        }

        private void HandleDetached(object? sender, VisualTreeAttachmentEventArgs e)
        {
            CancelRevealed(_control);
            CancelShown();
            Unwatch();
            var left = _joined is { Back: false };
            _joined?.Leave(this);
            EndHide();
            Leave();
            var withdrawn = Withdrawn;
            Withdrawn = null;
            IsOrigin = GetIsOrigin(_control) || OriginWithdrawn;
            OriginWithdrawn = false;
            var leaving = _baseVisible && !left ? GetExit(_control) ?? withdrawn : null;
            if (leaving is not null)
                StandWhereDrawn();
            if (leaving is { } exit && ClassifyDeparture(_control, e.AttachmentPoint) is (PresenceMoment.Exit, var position))
            {
                if (_slot is { } slot && e.AttachmentPoint!.FindAncestorOfType<VisualLayerManager>() is { } layer)
                    position = layer.TranslatePoint(slot, TopLevel.GetTopLevel(layer)!) ?? position;
                _ghost = PlayGhost(e.AttachmentPoint!, position, exit, batched: true);
                if (_ghost is { } ghost && _control.DataContext is { } item && OwnerOfItem(e.AttachmentPoint) is { } owner && Animate.GetItemGroup(owner) is not null)
                    ItemTransfers.Claim(owner, item, ghost);
            }
            StopRecording();
            RevertArrival();
            ReturnStates();
            if (!IsUnused(_control))
                return;
            Release();
            _control.ClearValue(TrackerProperty);
        }

        private ExitGhost? PlayGhost(Visual anchor, Point position, AnimationBuilder exit, bool batched)
        {
            var waiting = ModeHost(anchor) is { } host && GetMode(host) == PresenceMode.Wait ? Waiting.Start(host, anchor) : null;
            ExitGhost? ghost;
            try
            {
                ghost = ExitGhost.Place(_control, anchor, position, exit, waiting is null ? null : waiting.Ended);
            }
            catch
            {
                waiting?.Ended();
                throw;
            }
            if (ghost is null)
                waiting?.Ended();
            else if (batched && ghost.Batches)
                ghost.Join(_control, anchor, position, IsOrigin);
            else
                ghost.Start(0, null);
            return ghost;
        }

        private void HandleProperty(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == Visual.IsVisibleProperty && e.Priority != BindingPriority.Animation)
                Sync();
        }

        // A hold hides base flips from notifications, so the base watcher calls this each frame.
        public void Sync()
        {
            var visible = BaseVisible(_control);
            if (visible == _baseVisible)
                return;
            _baseVisible = visible;
            CancelShown();
            if (!_control.IsAttachedToVisualTree())
                return;
            if (_joined is { } joined)
            {
                HoldLeaving(!joined.Back);
                return;
            }
            if (visible)
            {
                Show();
                return;
            }
            var exit = GetExit(_control);
            var withContent = _batch is not null || (_hide is null && GetExitOnHide(_control) && GetHideMode(_control) != PresenceHideMode.Ghost);
            if (exit is null && !withContent)
                return;
            if (!_control.IsLoaded || !IsDrawn || _control.GetVisualParent() is not { } parent || !IsOnScreen(parent))
                return;
            if (!withContent)
                Hide(exit!);
            else if (_batch is not null || exit is not null || HideBatch.HasExits(_control))
                HideWithContent(exit);
        }

        // A ghost's snapshot and a UI-thread exit read the element's own properties, which compositor arrivals and states never write.
        private void StandWhereDrawn()
        {
            if (_arrival is CompositorAnimation { OnUIThread: false } arrival)
                HandOver(arrival);
            else
                LendStates();
        }

        /// <summary>
        /// Moves the arrival and the held exit to the UI thread, from where they are drawn, when they combine with an animation of
        /// <paramref name="starting"/> about to play there, or with the other of the two once that has moved.
        /// </summary>
        public void JoinUIThread(IEnumerable<string> starting)
        {
            if (Move(_arrival, _arrivalMoves) is { } arrival)
            {
                _arrivalLoan = new StateLoan(_control, _arrivalMoves, arrival);
                ThreadChoice.JoinUIThread(_control, _arrivalMoves!);
            }
            if (Move(_hide, _exitMoves) is not null)
            {
                LendStates();
                ThreadChoice.JoinUIThread(_control, _exitMoves!);
            }

            CompositorAnimation? Move(IRevertible? own, string[]? moves)
            {
                if (own is not CompositorAnimation { Running: true, OnUIThread: false } animation || !ThreadChoice.Combine(_control, moves!, starting))
                    return null;
                animation.MoveToUIThread();
                return animation;
            }
        }

        private void LendStates() => _exitLoan ??= new StateLoan(_control, null);

        private void ReturnStates()
        {
            _exitLoan?.End();
            _exitLoan = null;
        }

        private void HandOver(CompositorAnimation arrival, CompositorAnimation? exit = null)
        {
            _arrival = CompositorScratch.Seed(_control, _arrivalMoves!).HandOver(_control, () =>
            {
                exit?.Revert();
                arrival.Revert();
                if (exit is null)
                    LendStates();
            }, onCompositor: exit is { OnUIThread: false });
            if (_arrival is Animation)
                (_arrivalLoan ??= new StateLoan(_control, _arrivalMoves)).Settle();
        }

        private void Show()
        {
            if (_hide is not null || _batch is not null)
            {
                VisibilityHold.Release(_control, this);
                if (_batch is { } batch)
                    batch.PlayBack();
                else
                    PlayBack();
                return;
            }
            _ghost?.Cancel();
            _ghost = null;
            RevertArrival();
            _moment = LoadMoment(_control);
            ReadOrigin();
            if (ArrivalBuilder(_control, _moment) is { } builder)
            {
                if (ModeHost(_control.GetVisualParent()) is not { } host || GetMode(host) != PresenceMode.Wait || Engine.Current.Defaults.ReduceAll)
                {
                    _arrival = Arrive(builder);
                }
                else if (host.GetValue(WaitingProperty) is { } waiting)
                {
                    HoldShown(waiting, builder);
                }
                else
                {
                    // An exit under the host can still start this turn: a list's Count changes before its items do.
                    _shown = builder;
                    s_shown.Add(this);
                    EndTurnLater();
                }
            }
            if (GetEnterOnShow(_control))
                EnterOnLayout(_control);
        }

        public void EnterShown()
        {
            if (_shown is not { } builder)
                return;
            _shown = null;
            if (ModeHost(_control.GetVisualParent())?.GetValue(WaitingProperty) is { } waiting)
                HoldShown(waiting, builder);
            else
                _arrival = Arrive(builder);
        }

        private void HoldShown(Waiting waiting, AnimationBuilder builder) =>
            waiting.Hold(_control, () => _arrival = Arrive(builder, laidOut: true));

        private void CancelShown()
        {
            if (_shown is null)
                return;
            _shown = null;
            s_shown.Remove(this);
        }

        public void Reenter(Visual batchKey)
        {
            if (IsLeaving || ArrivalBuilder(_control, PresenceMoment.Enter) is not { } builder)
                return;
            _moment = PresenceMoment.Enter;
            ReadOrigin();
            RevertArrival();
            _arrival = Arrive(builder, laidOut: true, batchKey);
        }

        private void Hide(AnimationBuilder exit)
        {
            VisibilityHold.Hold(_control, this, true);
            if (GetHideMode(_control) == PresenceHideMode.Ghost)
            {
                StandWhereDrawn();
                // Held for the snapshot only, since a hidden element draws nothing.
                var parent = _control.GetVisualParent()!;
                if (parent.TranslatePoint(_control.Bounds.Position, TopLevel.GetTopLevel(_control)!) is { } position)
                    _ghost = PlayGhost(parent, position, exit, batched: false);
                VisibilityHold.Release(_control, this);
                RevertArrival();
                ReturnStates();
                return;
            }
            if (_hide is not null)
            {
                PlayForward();
                return;
            }
            try
            {
                StartExit(exit, PrestoAvalonia.GetThread(_control), 0, [_control], null, EndHide);
            }
            catch
            {
                VisibilityHold.Release(_control, this);
                throw;
            }
            if (_hide is not null)
                WatchBase();
        }

        private void HideWithContent(AnimationBuilder? exit)
        {
            VisibilityHold.Hold(_control, this, true);
            if (_batch is not null)
            {
                _batch.PlayForward();
                return;
            }
            _batch = new HideBatch(_control, GetHideOrder(_control), PrestoAvalonia.GetThread(_control), exit is null ? null : this, EndHide);
            // Its exits complete inside their creation, so the hide ends in the same call.
            if (Engine.Current.Defaults.ReduceAll)
            {
                StartBatch();
                return;
            }
            HideBatch.Enqueue(this);
            EndTurnLater();
        }

        public void StartBatch()
        {
            _batch!.Start();
            if (_batch is not null)
                WatchBase();
        }

        /// <summary>Puts this element under <paramref name="batch"/>; a pending host gives up its own, but stays held.</summary>
        public void Join(HideBatch batch)
        {
            if (HideBatch.Drop(this))
                _batch = null;
            _joined = batch;
        }

        public void Part()
        {
            _joined = null;
            HoldLeaving(false);
        }

        /// <summary>Holds an element that has hidden itself while a batch plays its exit, or lets its own value show.</summary>
        public void HoldLeaving(bool hold)
        {
            _baseVisible = BaseVisible(_control);
            if (!hold)
                VisibilityHold.Release(_control, this);
            else if (!_baseVisible && (Exit is not null || GetExitOnHide(_control)))
                VisibilityHold.Hold(_control, this, true);
        }

        /// <summary>Pauses an entrance that has shown nothing yet, so nothing appears in a host that is hiding, or carries it on.</summary>
        public void PauseArrival(bool paused)
        {
            switch (_arrival)
            {
                case Animation { Completed: false } arrival when paused:
                    arrival.Pause();
                    break;
                // Resume would revive one that was canceled meanwhile.
                case Animation { Completed: false, Canceled: false } arrival:
                    arrival.Resume();
                    break;
                case CompositorAnimation { Completed: false } arrival when paused:
                    arrival.Pause();
                    break;
                case CompositorAnimation { Completed: false } arrival:
                    arrival.Resume();
                    break;
                case PieceTargets reveal:
                    reveal.Paused = paused;
                    break;
            }
        }

        /// <summary>
        /// Plays <paramref name="exit"/> on the live element as member <paramref name="index"/> of <paramref name="targets"/>;
        /// <paramref name="ended"/> runs each time it ends, in either direction.
        /// </summary>
        public void StartExit(AnimationBuilder exit, AnimationThread thread, int index, IReadOnlyList<object> targets, TrackCache? tracks, Action ended)
        {
            using var origin = PrestoDiagnostics.Origin("Presence");
            PrestoAvalonia.EnsureInitialized();
            var parameters = exit.Resolve() with { HostLifetime = ThreadChoice.Own };
            // A block still split by its reveal would split its emptied text again.
            if (_arrival is PieceTargets)
                RevertArrival();
            _exitEnded = ended;
            _hide = PieceTargets.Play(_control, exit, parameters, thread, "Presence", ended) ?? PlayHeld(exit, parameters, thread, index, targets, tracks);
            WhenExitEnds();
            EndIfGone();
        }

        private IRevertible PlayHeld(AnimationBuilder exit, AnimationParams parameters, AnimationThread thread, int index, IReadOnlyList<object> targets, TrackCache? tracks)
        {
            _exitMoves = MotionTracker.Moved(parameters);
            if (ThreadChoice.IsCompositor(thread, _control, _control, exit, parameters, "Presence") && !ThreadChoice.JoinsUIThread(_control, thread, _exitMoves))
                return PrestoAvalonia.RunOnCompositor(_control, parameters, index, targets, exit, tracks);
            StandWhereDrawn();
            ThreadChoice.JoinUIThread(_control, _exitMoves);
            return new Animation(_control, parameters, null, 0, index: index, allTargets: targets).Init();
        }

        private void WhenExitEnds()
        {
            var animation = HideAnimation;
            if (animation is CompositorAnimation exit)
                exit.WhenEnded(Ended);
            else
                (animation as Animation)?.WhenEnded(Ended);

            void Ended()
            {
                // New pieces revert the animation they replace, which does not end the exit.
                if (HideAnimation == animation)
                    _exitEnded!();
            }
        }

        // A re-split replaces the animation within its call, so one still gone was reverted with its scope.
        public void EndIfGone()
        {
            if (_hide is PieceTargets { Animation: null })
                _exitEnded!();
        }

        void IHideExit.Start(Action ended)
        {
            if (GetExit(_control) is { } exit)
                StartExit(exit, PrestoAvalonia.GetThread(_control), 0, [_control], null, ended);
            else
                ended();
        }

        public void PlayBack()
        {
            // Reversed inside its delay, a timer completes and then plays on over the reverted values.
            if (HideAnimation is CompositorAnimation { Underway: false } or Animation { Began: false })
            {
                _exitEnded!();
                return;
            }
            if (HideAnimation is CompositorAnimation exit)
                exit.Reverse();
            else
                (HideAnimation as Animation)?.Reverse();
            WhenExitEnds();
        }

        public void PlayForward()
        {
            if (HideAnimation is CompositorAnimation exit)
                exit.Play();
            else
                (HideAnimation as Animation)?.Play();
            WhenExitEnds();
        }

        private void WatchBase()
        {
            // Outside the caller's scope, whose revert would stop the watcher under a hold that is still on.
            var engine = Engine.Current;
            var scope = engine.CurrentScope;
            engine.CurrentScope = null;
            using var origin = PrestoDiagnostics.Origin("Presence");
            _baseWatcher = Presto.CreateTimer(new TimerParams
            {
                OnUpdate = _ =>
                {
                    EndIfGone();
                    _batch?.Poll();
                    Sync();
                },
            });
            engine.CurrentScope = scope;
        }

        private IRevertible? HideAnimation => _hide is PieceTargets pieces ? pieces.Animation : _hide;

        private void EndHide()
        {
            if (_hide is null && _batch is null)
                return;
            HideBatch.Drop(this);
            _baseWatcher?.Cancel();
            _baseWatcher = null;
            VisibilityHold.Release(_control, this);
            if (_batch is { } batch)
            {
                _batch = null;
                batch.Release();
                return;
            }
            Revert(hidden: !_baseVisible);
        }

        /// <summary>Takes the exit off the element, and its arrival with it when <paramref name="hidden"/>.</summary>
        public void Revert(bool hidden)
        {
            if (_hide is not { } hide)
                return;
            _hide = null;
            ReturnStates();
            // On another thread than the exit, an arrival that still holds anything lost nothing to it.
            if (!hidden && hide is CompositorAnimation exit && _arrival is CompositorAnimation { Completed: true } arrival && (arrival.OnUIThread == exit.OnUIThread || !arrival.Running))
            {
                // The exit took the arrival's properties, so reverting it alone would leave the element at its base values.
                HandOver(arrival, exit);
                return;
            }
            if (!hidden && hide is Animation && _arrival is Animation { Completed: true } arrived)
            {
                StandWhereArrived(arrived, hide);
                return;
            }
            hide.Revert();
            if (hidden)
                RevertArrival();
        }

        private void StandWhereArrived(Animation arrival, IRevertible exit)
        {
            var states = Motion.TrackerOf(_control);
            var drawn = new List<(string Property, object? Value)>();
            foreach (var property in _arrivalMoves!)
            {
                // A state that holds the property keeps it, which the arrival's revert would take back.
                if (states?.Drives(Presto.Canonicalize(_control, property)) == true)
                {
                    Presto.Remove(_control, arrival, property);
                    continue;
                }
                var value = Presto.Get(_control, property);
                // Snapshotted, since a reverted tween rewrites the brush it drew.
                drawn.Add((property, value is IBrush brush ? brush.ToImmutable() : value));
            }
            exit.Revert();
            arrival.Revert();
            var stand = new AnimationParams { HostLifetime = ThreadChoice.Own };
            foreach (var (property, value) in drawn)
            {
                if (!Equals(Presto.Get(_control, property), value))
                    stand.Properties[property] = TweenValue.Of(value);
            }
            _arrival = stand.Properties.Count == 0 ? null : Presto.Set(_control, stand);
        }
    }

    private static IDisposable Unseen(Control control) => control.SetValue(Visual.OpacityProperty, 0d, BindingPriority.Animation)!;

    // A virtualizing panel realizes its rows as they scroll in, and those reveal through ItemChanges instead.
    private static ScrollViewer? PlainScroller(Control control)
    {
        for (var visual = control.GetVisualParent(); visual is not null; visual = visual.GetVisualParent())
        {
            if (visual is VirtualizingPanel)
                return null;
            if (visual is ScrollViewer scroller)
                return scroller;
        }
        return null;
    }

    internal static bool BaseVisible(Visual visual) => visual.GetBaseValue(Visual.IsVisibleProperty).GetValueOrDefault(true);

    /// <summary>
    /// The exits in flight under a host in <see cref="PresenceMode.Wait"/>, and what arrived or was shown under it meanwhile, held at
    /// opacity 0 until the last exit ends. A content host's new content is held whether or not it has a lifecycle builder.
    /// </summary>
    private sealed class Waiting(Control host)
    {
        private readonly List<(Control Element, IDisposable Opacity, Action? Play)> _held = [];
        private AvaloniaObject? _content;
        private int _exits;

        public static Waiting Start(Control host, Visual from)
        {
            var waiting = host.GetValue(WaitingProperty);
            if (waiting is null)
            {
                waiting = new Waiting(host);
                host.SetValue(WaitingProperty, waiting);
            }
            waiting._exits++;
            if (waiting._content is null && from is ContentPresenter or Decorator)
            {
                waiting._content = from;
                from.PropertyChanged += waiting.HandleContent;
            }
            return waiting;
        }

        public void Ended()
        {
            if (--_exits == 0)
                Release();
        }

        public void Hold(Control element, Action? play)
        {
            var opacity = element.SetValue(Visual.OpacityProperty, 0d, BindingPriority.Animation)!;
            // An element shown again while held replaces its entrance; a content root's builderless hold keeps it.
            var i = _held.FindIndex(held => held.Element == element);
            if (i >= 0)
            {
                _held[i].Opacity.Dispose();
                _held[i] = (element, opacity, play ?? _held[i].Play);
                return;
            }
            _held.Add((element, opacity, play));
            element.DetachedFromVisualTree += Drop;
        }

        public void Release()
        {
            if (host.GetValue(WaitingProperty) == this)
                host.ClearValue(WaitingProperty);
            if (_content is not null)
                _content.PropertyChanged -= HandleContent;
            _content = null;
            var held = _held.ToArray();
            _held.Clear();
            foreach (var (element, opacity, _) in held)
            {
                element.DetachedFromVisualTree -= Drop;
                opacity.Dispose();
            }
            // Every hold is lifted first, so no entrance starts from a held opacity.
            foreach (var (_, _, play) in held)
                play?.Invoke();
            ResolveLaidOut();
        }

        private void HandleContent(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if ((e.Property == ContentPresenter.ChildProperty || e.Property == Decorator.ChildProperty) && e.NewValue is Control content)
                Hold(content, null);
        }

        private void Drop(object? sender, VisualTreeAttachmentEventArgs e)
        {
            for (var i = _held.Count - 1; i >= 0; i--)
            {
                if (_held[i].Element != sender)
                    continue;
                _held[i].Element.DetachedFromVisualTree -= Drop;
                // Descendants detach after their root and must still see it hidden, so they are not ghosted.
                Dispatcher.UIThread.Post(_held[i].Opacity.Dispose);
                _held.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Snapshots <paramref name="element"/> into the overlay layer nearest <paramref name="anchor"/> at <paramref name="position"/> in its window
    /// and plays <paramref name="exit"/> on it at once, in no batch, on <paramref name="thread"/>; see <see cref="ExitGhost.Place"/>.
    /// </summary>
    /// <returns>The exit animation, whose completion or cancellation removes the ghost; null when there is nothing to draw or nowhere to draw it.</returns>
    internal static ThreadedAnimation? Ghost(Control element, Visual anchor, Point position, AnimationBuilder exit, AnimationThread? thread = null) =>
        ExitGhost.Place(element, anchor, position, exit, null, thread)?.Start(0, null);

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
        /// </summary>
        /// <returns>Null when there is nothing to draw or nowhere to draw it.</returns>
        public static ExitGhost? Place(Control element, Visual anchor, Point position, AnimationBuilder exit, Action? dismissed, AnimationThread? thread = null)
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
            Control ghost = null!;
            Image[] ghosts = [];
            var split = false;
            try
            {
                Styled(element, anchor, () =>
                {
                    depth = Parallax.GetDepth(element);
                    thread ??= PrestoAvalonia.GetThread(element);
                    if (TextReveal.PiecesOf(element) is var pieces and not TextPieces.None && !parameters.IsReducedMotion &&
                        PieceGhosts.Snapshot(element, pieces, top.RenderScaling) is { } pieceGhosts)
                    {
                        (ghost, ghosts) = pieceGhosts;
                        split = true;
                        return;
                    }
                    var whole = Snapshot(element, top.RenderScaling);
                    (ghost, ghosts) = (whole, [whole]);
                });
                foreach (var image in ghosts)
                {
                    image.DataContext = context;
                    image.SetValue(Parallax.GhostDepthProperty, depth);
                }
                var onCompositor = !split && ThreadChoice.IsCompositor(thread!.Value, element, ghosts[0], exit, parameters, "Presence");

                // An item container leaves with its item, or is recycled for another, so only what is outside it clips the ghost.
                var clipping = ItemContainerOf(anchor)?.GetVisualParent() ?? anchor;
                var path = new GhostPath(clipping, layer);
                var from = path.OriginOf(clipping) ?? default;
                var clips = Clips(clipping, layer, top);
                var box = new Canvas { ClipToBounds = clips.Length > 0, Children = { ghost } };
                // A zero-size canvas draws its children unclipped, so this host lays out the same whether or not the overlay positions it.
                var host = new Canvas { IsHitTestVisible = false, Children = { box } };
                Place(from);
                // A scroll moves the anchor and its clip by a layout pass; the handler leaves with the host.
                host.LayoutUpdated += (_, _) =>
                {
                    if (path.OriginOf(clipping) is { } at)
                        Place(at);
                };
                overlay.Children.Add(host);
                return new ExitGhost(top, overlay, host, ghosts, exit, parameters, split, onCompositor, dismissed);

                void Place(Point at)
                {
                    var clip = Clip(clips, path);
                    Canvas.SetLeft(ghost, drawnAt.X + at.X - from.X - clip.X);
                    Canvas.SetTop(ghost, drawnAt.Y + at.Y - from.Y - clip.Y);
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
            var key = BatchKey(anchor)!;
            if (isOrigin)
                SetIsOrigin(_ghosts[0], true);
            EndTurnLater();
            if (!s_open.TryGetValue(key, out var batch))
                s_open[key] = batch = [];
            _box = new Rect(at, element.Bounds.Size);
            _rightToLeft = anchor.FlowDirection == FlowDirection.RightToLeft;
            _order = batch.Count == 0 ? 0 : batch[^1]._order + 1;
            _batch = batch;
            _element = element;
            _container = ContainerLeftWith(element, anchor);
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
                if (batch.Exists(ghost => NeedsLayout(ghost._parameters)))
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

        // Only just added to the overlay, the ghosts have no layout yet to measure.
        private static void LayOut(List<ExitGhost> batch)
        {
            foreach (var ghost in batch)
            {
                ghost._host.Measure(Size.Infinity);
                ghost._host.Arrange(new Rect(ghost._host.DesiredSize));
            }
            foreach (var ghost in batch)
            {
                // An origin that left with the batch, or whose content did, is where its ghost stands.
                Remeasure(ghost._parameters, origin => batch.Find(left => left._container == origin || (left._element is { } element && (element == origin || element.IsVisualAncestorOf(origin))))?._ghosts[0]);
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
                if (allTargets is null && NeedsLayout(_parameters))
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
            _animation?.UIThread?.Complete();
            _animation?.Compositor?.Complete();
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
    }

    /// <summary>
    /// An image of <paramref name="visual"/> cropped to its untransformed box. The transform the shorthands hold moves
    /// onto the image, so an exit animates it on from where it stands.
    /// </summary>
    internal static Image Snapshot(Visual visual, double scaling)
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
    internal static Image ImageOf(WriteableBitmap snapshot, double scaling, Matrix? transform)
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
    /// The intersection of <paramref name="clips"/> where <paramref name="path"/> has them stand now in its layer, empty when there
    /// are none. Each keeps the size it had when the exit started, so a list shrinking as the element leaves does not cut off its ghost.
    /// </summary>
    private static Rect Clip((Visual Visual, Size Size)[] clips, GhostPath path)
    {
        Rect? clip = null;
        foreach (var (visual, size) in clips)
        {
            if (path.OriginOf(visual) is not { } origin)
                continue;
            var box = new Rect(origin, size);
            clip = clip?.Intersect(box) ?? box;
        }
        return clip ?? default;
    }
}
