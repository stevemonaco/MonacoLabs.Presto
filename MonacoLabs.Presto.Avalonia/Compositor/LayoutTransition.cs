using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Diagnostics;

namespace MonacoLabs.Presto.Compositor;

/// <summary>
/// A layout transition played as FLIP on the compositor (COMPOSITOR-PLAN §4.4): where the control was and where
/// layout has just put it are measured on the UI thread, the move is inverted onto the composition <c>Translation</c>, and
/// the render thread eases that back to identity, so the transition keeps running while the UI thread is busy. A move that carries
/// one end of a connector is eased on the UI thread instead, in step with the line.
/// </summary>
/// <remarks>
/// Layout itself stays immediate — <see cref="Visual.Bounds"/> is right in the same pass and only the pixels lag behind —
/// so the control is hit where layout put it while it is still drawn on the way there. A paused Presto
/// <see cref="Animation"/> over a scratch object times the move, which is what lets an interrupted one invert from where
/// the control is drawn rather than from the slot it has left, and what <see cref="Then"/> resolves on.
/// </remarks>
public sealed class LayoutTransition : IRevertible, IReleasable, ICompositorTrackOwner
{
    // Matches the Toolkit's ConnectedAnimationService, which discards a prepared animation not started within about three seconds.
    private static readonly TimeSpan s_preparedLifetime = TimeSpan.FromSeconds(3);
    private static readonly ConditionalWeakTable<Control, LayoutTransition> s_live = new();
    private static readonly Dictionary<string, (Rect OnScreen, AnimationBuilder? Motion, object? Token, WeakReference<TopLevel>? Root, long At)> s_prepared = new();
    private static readonly Vector3D s_one = new(1, 1, 1);

    internal static TimeProvider TimeProvider { get; set; } = TimeProvider.System;

    private readonly Control _control;
    private readonly LayoutMotion _motion;
    private readonly LayoutAnimateMode _mode;
    private readonly string? _origin = PrestoDiagnostics.CurrentOrigin;
    private readonly CompositorScratch _scratch = new() { Scale = 1, ScaleX = 1, ScaleY = 1 };

    private Rect? _first;
    private Control? _carrier;
    private Rect? _firstWithin;
    private bool _firstOnScreen;
    private bool _armed = true;
    private TaskCompletionSource? _firstPass;
    private Animation? _mirror;
    private bool _translating;
    private bool _scaling;
    private bool _onUIThread;
    private List<(Visual Child, CompositionVisual Element)>? _corrected;
    private bool _reverted;

    // An on-screen first is moved into this control's layout frame at its first pass, once its own scroll offset is known.
    // With recordFirst and no first, that pass only records; unscoped is for a transition whose owner reverts it.
    internal LayoutTransition(
        Control control, Rect? first, bool firstOnScreen, LayoutMotion motion, LayoutAnimateMode mode, bool once,
        bool recordFirst = false, bool scoped = true)
    {
        _control = control;
        _motion = motion;
        _mode = mode;
        Once = once;
        // Measuring now rather than on the first layout pass is what lets the very next move ease instead of only recording.
        if (first is null)
            Record(recordFirst ? null : Measure(control));
        else
            _first = first;
        _firstOnScreen = first != null && firstOnScreen;

        s_live.TryGetValue(control, out var replaced);
        replaced?.Revert();
        s_live.AddOrUpdate(control, this);
        control.LayoutUpdated += OnLayoutUpdated;
        if (scoped)
            Engine.Current.CurrentScope?.Register(this);
        replaced?.Replaced?.Invoke(this);
    }

    /// <inheritdoc cref="Timer.Progress"/>
    public double Progress => _mirror?.Progress ?? 0;

    /// <inheritdoc cref="Timer.Completed"/>
    public bool Completed => _mirror?.Completed ?? true;

    /// <summary>True from creation until the first move it plays has finished, unlike <see cref="Completed"/>, which is true until that move starts.</summary>
    internal bool InFlight => _armed || _mirror is { Completed: false };

    /// <summary>
    /// True from when a one-shot's move lands in one frame because its builder's reduced form is instant until the dispatcher's
    /// next job; a move with no distance to cover, or instant for another reason, never sets it.
    /// </summary>
    internal bool LandedReduced { get; private set; }

    /// <summary>Handles the layout pass being reported now if no pass has been handled yet, and returns whether a move is under way or <see cref="LandedReduced"/>.</summary>
    internal bool Settle()
    {
        if (_armed)
            OnLayoutUpdated(null, EventArgs.Empty);
        return LandedReduced || _mirror is { Completed: false };
    }

    /// <summary>How far from its slot the move has the control.</summary>
    internal (double X, double Y) Offset => (_scratch.X, _scratch.Y);

    /// <summary>How large the move draws the control, as a factor of the size of its slot.</summary>
    internal (double X, double Y) Scale => (_scratch.ScaleX, _scratch.ScaleY);

    /// <summary>Whether this is a one-shot that stops easing once its first move is under way, such as a shared element flight.</summary>
    internal bool Once { get; }

    /// <summary>Stops the move in flight, leaving the control in the slot layout gave it.</summary>
    public LayoutTransition Cancel()
    {
        _mirror?.Cancel();
        _mirror = null;
        Identity();
        return this;
    }

    /// <summary>Cancels the move and stops easing later layout changes, so the control moves in one frame again.</summary>
    public LayoutTransition Revert()
    {
        Cancel();
        Disarm();
        _control.LayoutUpdated -= OnLayoutUpdated;
        if (s_live.TryGetValue(_control, out var live) && live == this)
            s_live.Remove(_control);
        _reverted = true;
        return this;
    }

    void IRevertible.Revert() => Revert();

    bool IReleasable.IsReleased => _reverted && !Displaced;

    /// <summary>Set while a draggable's flight has reverted this transition and will <see cref="Rearm"/> it on landing.</summary>
    internal bool Displaced { get; set; }

    internal void Rearm()
    {
        _reverted = Displaced = false;
        s_live.AddOrUpdate(_control, this);
        _control.LayoutUpdated += OnLayoutUpdated;
        Record(Measure(_control));
    }

    private void Disarm()
    {
        _armed = false;
        _firstPass?.TrySetResult();
    }

    /// <summary>Called with the transition that has just reverted this one by arming on the same control.</summary>
    internal Action<LayoutTransition>? Replaced { get; set; }

    /// <summary>
    /// The list of the item container this eases; a pass that scrolls it without a pending item change, or that scroll
    /// anchoring compensates, moves the container in one frame.
    /// </summary>
    internal ItemChanges? List { get; init; }

    /// <summary>Asked once, at the first layout pass, whether the move should play; when it answers false the transition reverts.</summary>
    internal Func<bool>? Confirm { get; set; }

    /// <inheritdoc cref="Animation.Then"/>
    /// <remarks>A one-shot awaited before its first layout pass waits for that pass, and then for the move it starts.</remarks>
    public async Task<LayoutTransition> Then(Action<LayoutTransition>? callback = null)
    {
        // Continuations run after the pass's handler returns, by when its move is under way.
        if (Once && _armed)
            await (_firstPass ??= new(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
        if (_mirror is { } mirror)
            await mirror.Then(callback == null ? null : _ => callback(this));
        else
            callback?.Invoke(this);
        return this;
    }

    /// <summary>
    /// Completes when <see cref="Then"/> would, but is canceled when the move in flight is canceled, reverted, retargeted by a
    /// later layout change or displaced, or the transition is replaced on its control.
    /// </summary>
    /// <param name="cancellationToken">Cancels the wait only; the move keeps playing.</param>
    /// <remarks>A one-shot awaited before its first layout pass waits for that pass, and is canceled if reverted before it.</remarks>
    public async Task<LayoutTransition> ThenOrCancel(CancellationToken cancellationToken = default)
    {
        if (Once && _armed)
        {
            await (_firstPass ??= new(TaskCreationOptions.RunContinuationsAsynchronously)).Task.WaitAsync(cancellationToken);
            if (_reverted)
                throw new OperationCanceledException();
        }
        if (_mirror is { } mirror)
            await mirror.ThenOrCancel(cancellationToken);
        return this;
    }

    /// <inheritdoc cref="Timer.GetAwaiter"/>
    public TaskAwaiter<LayoutTransition> GetAwaiter() => Then().GetAwaiter();

    /// <summary>
    /// The layout slot <paramref name="control"/> has in its window with every scroll offset taken back out, so neither a
    /// scroll nor a render transform reads as a layout move; this is also the frame a move between two parents is measured in.
    /// </summary>
    internal static Rect? Measure(Control control) => Measure(control, onScreen: false);

    /// <summary>
    /// Where <paramref name="control"/> is drawn on screen: its slot with scrolling left in, plus its render transform's
    /// translation and its live transition. This is what a shared element flies from, whatever scrolls around it.
    /// </summary>
    internal static Rect? MeasureDrawn(Control control) => MeasureOnScreen(control) is { } slot ? Drawn(control, slot) : null;

    /// <summary>The layout slot <paramref name="control"/> has on screen, scroll offsets left in.</summary>
    internal static Rect? MeasureOnScreen(Control control) => Measure(control, onScreen: true);

    /// <summary>Where <paramref name="control"/> is drawn given its on-screen <paramref name="slot"/>: moved by its render transform and scaled by its live transition.</summary>
    internal static Rect Drawn(Control control, Rect slot)
    {
        if (control.RenderTransform is { } transform)
        {
            var matrix = transform.Value;
            slot = slot.Translate(new Vector(matrix.M31, matrix.M32));
        }
        if (!s_live.TryGetValue(control, out var live))
            return slot;
        var scratch = live._scratch;
        return new Rect(slot.X + scratch.X, slot.Y + scratch.Y, slot.Width * scratch.ScaleX, slot.Height * scratch.ScaleY);
    }

    /// <summary>The transition last armed on <paramref name="control"/> and not reverted since, if any.</summary>
    internal static LayoutTransition? Live(Control control) => s_live.TryGetValue(control, out var live) ? live : null;

    /// <summary>Records where <paramref name="source"/> is drawn under <paramref name="key"/>, replacing any earlier entry.</summary>
    internal static bool Prepare(string key, Control source)
    {
        if (MeasureDrawn(source) is not { } drawn)
        {
            s_prepared.Remove(key);
            return false;
        }
        Prepare(key, drawn, root: TopLevel.GetTopLevel(source));
        return true;
    }

    /// <summary>
    /// Records <paramref name="drawn"/>, in <paramref name="root"/>'s coordinates, under <paramref name="key"/>, replacing any earlier
    /// entry and dropping expired ones; <paramref name="token"/> lets its owner <see cref="DiscardPrepared"/> it.
    /// </summary>
    internal static void Prepare(string key, Rect drawn, AnimationBuilder? motion = null, object? token = null, TopLevel? root = null)
    {
        foreach (var (other, prepared) in s_prepared)
        {
            if (TimeProvider.GetElapsedTime(prepared.At) > s_preparedLifetime)
                s_prepared.Remove(other);
        }
        s_prepared[key] = (drawn, motion, token, root is null ? null : new(root), TimeProvider.GetTimestamp());
    }

    internal static bool IsPrepared(string key) => s_prepared.ContainsKey(key);

    /// <summary>The motion the element that prepared <paramref name="key"/> asked for, if any; the entry stays until it is taken.</summary>
    internal static AnimationBuilder? PreparedMotion(string key) => s_prepared.GetValueOrDefault(key).Motion;

    /// <summary>
    /// Removes and returns the rect prepared under <paramref name="key"/>, unless there is none or it has expired; an entry
    /// prepared in a top level other than <paramref name="root"/> is left for its own.
    /// </summary>
    internal static Rect? TakePrepared(string key, TopLevel? root = null)
    {
        if (!s_prepared.TryGetValue(key, out var prepared))
            return null;
        if (root is not null && prepared.Root is { } preparedIn && (!preparedIn.TryGetTarget(out var other) || other != root))
            return null;
        s_prepared.Remove(key);
        return TimeProvider.GetElapsedTime(prepared.At) <= s_preparedLifetime ? prepared.OnScreen : null;
    }

    /// <summary>Removes the entry under <paramref name="key"/> if it was prepared with <paramref name="token"/>.</summary>
    internal static void DiscardPrepared(string key, object token)
    {
        if (s_prepared.GetValueOrDefault(key).Token == token)
            s_prepared.Remove(key);
    }

    private static Rect? Measure(Control control, bool onScreen, Visual? within = null)
    {
        if (TopLevel.GetTopLevel(control) is null)
            return null;
        var position = default(Point);
        for (Visual? visual = control; visual is not null and not TopLevel && visual != within; visual = visual.GetVisualParent())
        {
            position += visual.Bounds.Position;
            if (!onScreen && visual.GetVisualParent() is ScrollContentPresenter scroller)
                position += scroller.Offset;
        }
        return new Rect(position, control.Bounds.Size);
    }

    /// <summary>The nearest ancestor whose live transition eases its moves, and so carries <paramref name="control"/> along with it.</summary>
    private static Control? Carrier(Control control)
    {
        for (var visual = control.GetVisualParent(); visual is not null and not TopLevel; visual = visual.GetVisualParent())
        {
            if (visual is Control ancestor && Live(ancestor) is { } live && (!live.Once || live.InFlight))
                return ancestor;
        }
        return null;
    }

    private void Record(Rect? window)
    {
        _first = window;
        _carrier = window is null ? null : Carrier(_control);
        _firstWithin = _carrier is null ? null : Measure(_control, onScreen: false, _carrier);
    }

    /// <summary>
    /// Lets go of a property another owner is taking over, or that <see cref="Presto.Remove"/> has taken away. The stopped
    /// animation leaves its value where it stands, so the control freezes mid-move rather than jumping to its slot; with
    /// nothing left to drive, the move is off.
    /// </summary>
    void ICompositorTrackOwner.Release(Visual visual, CompositorTrackKind kind, AvaloniaProperty? brush)
    {
        if (kind == CompositorTrackKind.Scale && _corrected?.FindIndex(c => c.Child == visual) is >= 0 and var i)
        {
            Restore(_corrected[i].Child, _corrected[i].Element);
            _corrected.RemoveAt(i);
            return;
        }
        if (!ReferenceEquals(visual, _control) || ElementComposition.GetElementVisual(_control) is not { } element)
            return;
        if (kind == CompositorTrackKind.Translation && _translating)
        {
            _translating = false;
        }
        else if (kind == CompositorTrackKind.Scale && _scaling)
        {
            _scaling = false;
            Uncorrect();
        }
        else
        {
            return;
        }

        element.StopAnimation(kind.ToString());
        CompositorRegistry.Drop(_control, kind, this);
        if (_translating || _scaling)
            return;
        _mirror?.Cancel();
        _mirror = null;
    }

    private void OnLayoutUpdated(object? sender, EventArgs e)
    {
        // A transition reverted by an earlier handler of this pass still runs from the event's snapshot.
        if (Live(_control) != this || Measure(_control) is not { } window)
            return;
        if (Confirm is { } confirm)
        {
            Confirm = null;
            if (!confirm())
            {
                Revert();
                return;
            }
        }
        var (first, last) = Slots(window);
        // A flight from an on-screen source covers a move no resize beside it eases.
        var flight = _firstOnScreen;
        _firstOnScreen = false;
        Record(window);
        if (Lands(flight))
        {
            Cancel();
            return;
        }
        if (first is not { } from || ElementComposition.GetElementVisual(_control) is not { } element)
            return;
        Disarm();

        var sizable = _mode != LayoutAnimateMode.Position && !ContentSizeTransition.Eases(_control) && last.Width > 0 && last.Height > 0;
        var scaled = sizable && (from.Size != last.Size || _scratch.ScaleX != 1 || _scratch.ScaleY != 1);
        if (from.Position == last.Position && !scaled)
            return;

        Play(element, from, last, scaled);
        if (Once)
            _control.LayoutUpdated -= OnLayoutUpdated;
    }

    /// <summary>The slots this layout pass moves the control between, which are the same once the pass has been handled.</summary>
    private (Rect? First, Rect Last) Slots(Rect window)
    {
        // Adding this control's own scroll offsets moves an on-screen source into its layout frame.
        if (_firstOnScreen && _first is { } onScreen && Measure(_control, onScreen: true) is { } screenSlot)
            return (onScreen.Translate(window.Position - screenSlot.Position), window);
        // An ancestor easing its own move draws this control along with it, so only the move within that ancestor is left to ease.
        if (_carrier is { } carrier && carrier == Carrier(_control) && Measure(_control, onScreen: false, carrier) is { } within)
            return (_firstWithin, within);
        return (_first, window);
    }

    // A virtualizing panel also repositions realized rows as it corrects estimated sizes during a scroll,
    // and a content size resize beside the control already eases its move, which a flight would trail behind.
    private bool Lands(bool flight) =>
        List is { Scrolled: true, Pending: false } or { Anchoring: true } || (!flight && ContentSizeTransition.ResizingBeside(_control));

    /// <summary>
    /// Eases the control, which this layout pass realized, into its slot from as far away as <paramref name="neighbor"/> is
    /// drawn from its own. Either may handle the pass before or after this.
    /// </summary>
    internal void Join(LayoutTransition neighbor)
    {
        if (Lands(flight: false) || Measure(_control) is not { } slot || Measure(neighbor._control) is not { } neighborSlot)
            return;
        var (first, last) = neighbor.Slots(neighborSlot);
        if (first is not { } from || ElementComposition.GetElementVisual(_control) is not { } element)
            return;
        var offset = from.Position - last.Position + new Vector(neighbor._scratch.X, neighbor._scratch.Y);
        if (offset == default)
            return;
        Play(element, slot.Translate(offset), slot, scaled: false);
    }

    /// <remarks>
    /// The invert is measured against where the control is <em>drawn</em> — its slot plus whatever the mirror still holds —
    /// so a second layout change mid-move carries on from there instead of snapping back to the slot it was leaving.
    /// </remarks>
    private void Play(CompositionVisual element, Rect from, Rect last, bool scaled)
    {
        double[] translation = [from.X - last.X + _scratch.X, from.Y - last.Y + _scratch.Y, 0];
        double[] scale = [from.Width * _scratch.ScaleX / last.Width, from.Height * _scratch.ScaleY / last.Height, 1];

        _scratch.X = translation[0];
        _scratch.Y = translation[1];
        if (scaled)
        {
            _scratch.ScaleX = scale[0];
            _scratch.ScaleY = scale[1];
        }

        var motion = _motion.Current;
        // Avalonia may never evaluate a counter-scale expression started again, so a corrected move stays here until it settles.
        _onUIThread = ConnectorEnd.IsCarriedBy(_control) || (_onUIThread && _corrected is { Count: > 0 });
        var ease = CompositorCompiler.Pure(motion.Ease ?? Engine.Current.Defaults.Ease, _control, 0, 1, out var spring);
        var easeX = Axis(motion.EaseX, ease);
        var easeY = Axis(motion.EaseY, ease);
        var easeScale = Axis(motion.EaseScale, ease);
        var mirrorParams = new AnimationParams
        {
            Duration = spring != null ? (TweenValue)spring.SettlingDuration : motion.Duration,
            Delay = motion.Delay,
            Ease = ease,
            OnComplete = _mode == LayoutAnimateMode.PositionAndSizeCorrected ? _ => Uncorrect() : null,
        };
        mirrorParams.Properties["X"] = new TweenParams { To = 0d, Ease = easeX };
        mirrorParams.Properties["Y"] = new TweenParams { To = 0d, Ease = easeY };
        if (scaled)
        {
            mirrorParams.Properties["ScaleX"] = new TweenParams { To = 1d, Ease = easeScale };
            mirrorParams.Properties["ScaleY"] = new TweenParams { To = 1d, Ease = easeScale };
        }

        _mirror?.Cancel();
        // This pass may run inside another feature's origin, so a null one is restored too.
        using (PrestoDiagnostics.Origin(_origin!))
            _mirror = Presto.Animate(_scratch, mirrorParams);
        _mirror._onRender += _ =>
        {
            if (_onUIThread)
                Draw(element);
            ConnectorEnd.Moved(_control);
        };
        var mirror = _mirror;

        var move = CompositorCompiler.Segment(CompositorTrackKind.Translation, translation, [0, 0, 0], mirror, [easeX, easeY]);
        // A zero-length compositor animation can still draw its first key for a frame, so an instant move is not started.
        if (move.Duration == TimeSpan.Zero && move.Delay == TimeSpan.Zero)
        {
            Cancel();
            if (Once && motion.IsReduced)
            {
                LandedReduced = true;
                Dispatcher.UIThread.Post(() => LandedReduced = false);
            }
            return;
        }
        if (!_onUIThread)
            CommitAnchor.AtNextCommit(element.Compositor, mirror);
        Start(element, move, ref _translating);
        if (!scaled)
            return;
        // The inverse scale is anchored on the corner the offset math used, not on the middle a §4.3 rotation centers on.
        element.StopAnimation("CenterPoint");
        Anchor(element, default);
        Start(element, CompositorCompiler.Segment(CompositorTrackKind.Scale, scale, [1, 1, 1], mirror, [easeScale]), ref _scaling);
        if (_mode == LayoutAnimateMode.PositionAndSizeCorrected)
            Correct(element);
    }

    /// <remarks>
    /// Each child is anchored at the point of itself that sits as far across it as the child sits across the room the
    /// parent leaves it: a child flush top left stays there, a centered one stays centered, and a margin scales with the parent.
    /// </remarks>
    private void Correct(CompositionVisual parent)
    {
        var corrected = _corrected ??= [];
        for (var i = corrected.Count - 1; i >= 0; i--)
        {
            if (corrected[i].Child.GetVisualParent() == _control)
                continue;
            Restore(corrected[i].Child, corrected[i].Element);
            corrected.RemoveAt(i);
        }

        var room = _control.Bounds.Size;
        foreach (var child in _control.GetVisualChildren())
        {
            if (ElementComposition.GetElementVisual(child) is not { } element)
                continue;
            var slot = child.Bounds;
            element.StopAnimation("CenterPoint");
            Anchor(element, new Vector3D(Across(slot.X, slot.Width, room.Width), Across(slot.Y, slot.Height, room.Height), 0));
            var held = CompositorRegistry.Holder(child, CompositorTrackKind.Scale) == this;
            if (!held)
            {
                CompositorRegistry.WarnIfShorthandsDrive(child, CompositorTrackKind.Scale, own: true);
                CompositorRegistry.Take(child, CompositorTrackKind.Scale, this);
                corrected.Add((child, element));
            }
            if (_onUIThread)
            {
                // An expression on a scale that is written rather than animated is first evaluated a frame late.
                CompositorTracks.Write(element, CompositorTrackKind.Scale, [1 / _scratch.ScaleX, 1 / _scratch.ScaleY, 1]);
                continue;
            }
            // A child corrected by the move this one interrupts keeps its expression, which a restore's write would detach.
            if (held)
                continue;
            var counter = element.Compositor.CreateExpressionAnimation("Vector3(1 / parent.Scale.X, 1 / parent.Scale.Y, 1)");
            counter.SetReferenceParameter("parent", parent);
            element.StartAnimation("Scale", counter);
        }
    }

    private static double Across(double offset, double length, double room) => room > length ? offset / (room - length) * length : 0;

    private void Uncorrect()
    {
        if (_corrected == null)
            return;
        foreach (var (child, element) in _corrected)
            Restore(child, element);
        _corrected.Clear();
    }

    private void Restore(Visual child, CompositionVisual element)
    {
        element.StopAnimation("Scale");
        CompositorTracks.Write(element, CompositorTrackKind.Scale, [1, 1, 1]);
        Anchor(element, default);
        CompositorRegistry.Drop(child, CompositorTrackKind.Scale, this);
    }

    private Ease Axis(EaseValue? value, Ease fallback) =>
        value is { } axis ? CompositorCompiler.Pure(axis, _control, 0, 1, out _) : fallback;

    private void Start(CompositionVisual element, CompiledTrack track, ref bool holding)
    {
        // The transition keeps the property across later layout passes, so the collision is worth saying once.
        if (!holding)
            CompositorRegistry.WarnIfShorthandsDrive(_control, track.Kind, own: true);
        CompositorRegistry.Take(_control, track.Kind, this);
        holding = true;
        if (_onUIThread)
            CompositorTracks.Write(element, track.Kind, track.Values[0]);
        else
            element.StartAnimation(track.Kind.ToString(), CompositorTracks.Build(element, track));
    }

    private void Draw(CompositionVisual element)
    {
        if (_translating)
            element.Translation = new Vector3D(_scratch.X, _scratch.Y, 0);
        if (!_scaling)
            return;
        element.Scale = new Vector3D(_scratch.ScaleX, _scratch.ScaleY, 1);
        if (_corrected is null)
            return;
        foreach (var (_, child) in _corrected)
            child.Scale = new Vector3D(1 / _scratch.ScaleX, 1 / _scratch.ScaleY, 1);
    }

    private void Identity()
    {
        if (ElementComposition.GetElementVisual(_control) is { } element)
        {
            if (_translating)
                Stop(element, CompositorTrackKind.Translation, [0, 0, 0], ref _translating);
            if (_scaling)
            {
                Stop(element, CompositorTrackKind.Scale, [1, 1, 1], ref _scaling);
                Anchor(element, default);
            }
        }
        Uncorrect();

        _scratch.X = _scratch.Y = 0;
        _scratch.ScaleX = _scratch.ScaleY = 1;
    }

    private void Stop(CompositionVisual element, CompositorTrackKind kind, double[] identity, ref bool holding)
    {
        holding = false;
        element.StopAnimation(kind.ToString());
        CompositorTracks.Write(element, kind, identity);
        CompositorRegistry.Drop(_control, kind, this);
    }

    // The client setter's equality guard drops an unchanged write, so the discarded first write is what puts the real one on the wire.
    private static void Anchor(CompositionVisual element, Vector3D at)
    {
        element.CenterPoint = at + s_one;
        element.CenterPoint = at;
    }
}
