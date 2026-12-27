using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.VisualTree;

namespace MonacoLabs.Presto.Targets;

/// <summary>
/// Applies <see cref="WhenDetached"/> to a root animation or timeline whose every target resolves to a visual through
/// <see cref="TargetOwner"/>: pausing or reverting it when the last attached one leaves the visual tree, and resuming
/// what it paused when one returns. A timeline gathers the targets of its child animations as it adds them, and
/// continues for good once one of them has a target that is not a visual.
/// </summary>
/// <remarks>
/// The trackers live in an attached value of each visual, never a static table, so a visual that never returns is
/// collected with its paused animation. Trackers of ended animations are dropped at each attach, detach or new track,
/// and come back when their root is revived.
/// </remarks>
internal sealed class DetachTracker(Timer root, WhenDetached mode)
{
    private static readonly AttachedProperty<VisualTrackers?> TrackersProperty =
        AvaloniaProperty.RegisterAttached<DetachTracker, Visual, VisualTrackers?>("Trackers");

    private static readonly ConditionalWeakTable<Timer, DetachTracker> s_roots = new();

    // Counts the visuals whose list holds this tracker and whose flag is set.
    private int _attached;
    private bool _paused;
    private bool _continues;

    public static void Track(Timer timer)
    {
        if (timer.Parent is Timeline parent)
        {
            if (timer is Animation child && s_roots.TryGetValue(parent, out var owner))
                owner.Add(child);
            return;
        }
        if (timer is not (Timeline or Animation { Completed: false }))
            return;
        var mode = timer._hostLifetime as WhenDetached? ?? PrestoAvalonia.WhenDetached;
        if (mode == WhenDetached.Continue)
            return;
        var tracker = new DetachTracker(timer, mode);
        s_roots.Add(timer, tracker);
        if (timer is Animation animation)
            tracker.Add(animation);
    }

    /// <summary>Has a canceled root that plays again follow its visuals again, from the lists it was dropped from.</summary>
    public static void Revive(Timer root)
    {
        if (!s_roots.TryGetValue(root, out var tracker))
            return;
        tracker._paused = false;
        if (root is Animation animation)
        {
            tracker.Add(animation);
            return;
        }
        foreach (var timer in root.Children)
        {
            if (timer is Animation child)
                tracker.Add(child);
        }
    }

    /// <summary>Whether <paramref name="root"/> is paused because its last visual target left the tree.</summary>
    public static bool IsDetachPaused(Timer root) => root.Paused && s_roots.TryGetValue(root, out var tracker) && tracker._paused;

    private void Add(Animation animation)
    {
        if (_continues)
            return;
        var targets = animation.Targets;
        for (var i = 0; i < targets.Count; i++)
        {
            if (TargetOwner.Find(targets[i]) != null)
                continue;
            _continues = true;
            if (_paused)
                Resume();
            return;
        }
        for (var i = 0; i < targets.Count; i++)
            Watch(TargetOwner.Find(targets[i])!);
    }

    private void Watch(Visual visual)
    {
        var trackers = visual.GetValue(TrackersProperty);
        if (trackers != null && trackers.Contains(this))
            return;
        // A detach handler that runs before the shared one finds the visual still counted as attached.
        if (trackers is { Attached: true } && !IsInTree(visual))
        {
            Changed(visual, false);
            trackers = visual.GetValue(TrackersProperty);
        }
        if (trackers == null)
        {
            visual.SetValue(TrackersProperty, trackers = new() { Attached = IsInTree(visual) });
            visual.AttachedToVisualTree += OnAttached;
            visual.DetachedFromVisualTree += OnDetached;
        }
        else
        {
            trackers.Prune();
        }
        trackers.Add(this);
        if (trackers.Attached)
            Changed(1);
    }

    // A visual still reads as attached while its detach is raised; a removal has cut it off from the root by then, and a close has detached the root.
    private static bool IsInTree(Visual visual) =>
        visual.GetPresentationSource()?.RootVisual is { } top && top.IsAttachedToVisualTree() && (top == visual || top.IsVisualAncestorOf(visual));

    private bool Ended => _continues || root.Canceled;

    private static void OnAttached(object? sender, VisualTreeAttachmentEventArgs e) => Changed((Visual)sender!, true);

    private static void OnDetached(object? sender, VisualTreeAttachmentEventArgs e) => Changed((Visual)sender!, false);

    private static void Changed(Visual visual, bool attached)
    {
        // A tracker created in an earlier detach handler, a parent's included, has counted the visual as detached already.
        if (visual.GetValue(TrackersProperty) is not { } trackers || trackers.Attached == attached)
            return;
        trackers.Attached = attached;
        trackers.Notify(attached ? 1 : -1);
        trackers.Prune();
        if (trackers.Count > 0)
            return;
        visual.AttachedToVisualTree -= OnAttached;
        visual.DetachedFromVisualTree -= OnDetached;
        visual.ClearValue(TrackersProperty);
    }

    private void Changed(int change)
    {
        _attached += change;
        if (Ended)
            return;
        if (change > 0)
        {
            if (_attached == 1 && _paused)
                Resume();
        }
        else if (_attached == 0)
        {
            if (mode == WhenDetached.Revert)
            {
                root.Revert();
            }
            else if (!root.Paused)
            {
                _paused = true;
                root.Pause();
                root.OwnerEngine.Additive.Park(root);
            }
        }
    }

    private void Resume()
    {
        _paused = false;
        root.OwnerEngine.Additive.Unpark(root);
        root.Resume();
    }

    private sealed class VisualTrackers : List<DetachTracker>
    {
        private int _notifying;

        public bool Attached { get; set; }

        public void Notify(int change)
        {
            // Trackers added by what these run have counted the change already.
            var count = Count;
            _notifying++;
            try
            {
                for (var i = 0; i < count; i++)
                    this[i].Changed(change);
            }
            finally
            {
                _notifying--;
            }
        }

        public void Prune()
        {
            if (_notifying > 0)
                return;
            for (var i = Count - 1; i >= 0; i--)
            {
                if (!this[i].Ended)
                    continue;
                if (Attached)
                    this[i]._attached--;
                RemoveAt(i);
            }
        }
    }
}
