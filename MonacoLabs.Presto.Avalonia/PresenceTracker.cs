using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Media;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Diagnostics;
using MonacoLabs.Presto.Events;
using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto;

/// <summary>Owns an element's lifecycle animations, so a departure snapshots its exit before reverting its entrance.</summary>
internal sealed class PresenceTracker : IHideExit
{
    // Elements outside virtualizing lists that crossed their reveal threshold this frame.
    private static readonly List<PresenceTracker> s_scrolledIn = [];

    // Elements shown under a Wait host this turn, whose entrances wait for the turn's exits to be known.
    private static readonly List<PresenceTracker> s_shown = [];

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

    public PresenceTracker(Control control)
    {
        _control = control;
        _baseVisible = BaseVisible(control);
        control.AttachedToVisualTree += HandleAttached;
        control.DetachedFromVisualTree += HandleDetached;
        Motion.TrackerOf(control)?.SubscribeLast();
        control.PropertyChanged += HandleProperty;
    }

    public Control Control => _control;

    public AnimationBuilder? Exit => Presence.GetExit(_control);

    /// <summary>Whether the element has an opacity to show, which its mirror knows and it does not during a compositor fade.</summary>
    public bool IsDrawn => CompositorScratch.Seed(_control).Opacity != 0;

    public bool IsLeaving => _hide is not null || _batch is not null || _joined is not null;

    /// <summary>The exit a style setter held until the element left the logical tree, on its way to the visual detach.</summary>
    public AnimationBuilder? Withdrawn { get; set; }

    /// <summary>Whether the element was marked with <see cref="Presence.IsOriginProperty"/> until it left the logical tree, as <see cref="Withdrawn"/> is for its exit.</summary>
    public bool OriginWithdrawn { get; set; }

    /// <summary>Whether the element was marked as it last arrived or left.</summary>
    public bool IsOrigin { get; private set; }

    public void ReadOrigin() => IsOrigin = Presence.GetIsOrigin(_control);

    public void Release()
    {
        _control.AttachedToVisualTree -= HandleAttached;
        _control.DetachedFromVisualTree -= HandleDetached;
        _control.PropertyChanged -= HandleProperty;
        Presence.CancelRevealed(_control);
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
        if (_recording || ItemContainers.ItemContainerOf(_control.GetVisualParent()) is not { } container || container.GetVisualParent() is not VirtualizingPanel)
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
        if (Presence.GetReveal(_control) is not null && PlainScroller(_control) is { } scroller)
            Watch(scroller);
        if (Presence.GetExit(_control) is not null)
            StartRecording();
    }

    private void Classify()
    {
        _classified = true;
        var changes = Presence.WatchOwnerList(_control);
        _moment = Presence.ClassifyArrival(_control);
        // A container being recycled first hosts its template built for no item, which is not a row to reveal.
        if (_moment == PresenceMoment.Realize && changes is { Jumped: false } && Presence.GetReveal(_control) is not null &&
            (Presence.GetRevealOnce(_control) ? !changes.Seen.Contains(_control.DataContext!) : !changes.KeptInView(_control.DataContext!)))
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
        if (Waiting is { } waiting)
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
    /// its own content, and an <see cref="Presence.EnterOnShowProperty"/> host keys what it reveals. A text reveal
    /// (<see cref="TextReveal"/>) plays on its pieces instead, which are its own batch.
    /// </remarks>
    private IRevertible Arrive(AnimationBuilder builder, bool laidOut = false, Visual? batchKey = null)
    {
        PrestoAvalonia.EnsureInitialized();
        var parameters = builder.Resolve() with { HostLifetime = ThreadChoice.Own };
        using var origin = PrestoDiagnostics.Origin("Presence");
        if (PieceTargets.Play(_control, builder, parameters, PrestoAvalonia.GetThread(_control), "Presence") is { } reveal)
            return reveal;
        var key = batchKey ?? Presence.BatchKey(_control.GetVisualParent()) ?? _control;
        var batch = ArrivalBatch.Of(key, laidOut);
        var elements = batch.Elements;
        // Content moved between two hosts in one pass attaches twice.
        var index = elements.IndexOf(_control);
        if (index < 0)
        {
            index = elements.Count;
            elements.Add(_control);
        }
        if (!Presence.NeedsLayout(parameters))
            return Play(builder, parameters, index, elements.ToArray(), batch.Tracks);

        _standsFor = (batch, builder, parameters, Engine.Current.CurrentScope);
        batch.ResolveLater(laidOut);
        // A replay from a changed builder brings no layout pass of its own.
        if (!laidOut)
            _control.InvalidateArrange();
        // Alone it has no distance to any origin, and the stagger's own may not have attached yet, which would throw.
        Presence.Remeasure(parameters, _ => _control);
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
        Presence.Remeasure(parameters);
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
        if (Presence.GetReveal(_control) is not { } builder)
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
            Enter = Presence.GetRevealThreshold(_control) is { } threshold ? threshold : (ScrollThreshold?)null,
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
        ArrivalBatch.ResolveLaidOut();
        // Each crossing is its own batch, so the next one does not stagger on from this one's last index.
        foreach (var tracker in crossed)
            ArrivalBatch.Close(tracker.Window);
    }

    private PresenceWaiting? Waiting => ModeHost(_control.GetVisualParent()) is { } host ? PresenceWaiting.Of(host) : null;

    private Visual Window => TopLevel.GetTopLevel(_control) ?? _control;

    private void RevealScrolled()
    {
        if (Presence.GetRevealOnce(_control))
            Unwatch();
        _unseen?.Dispose();
        _unseen = null;
        RevertArrival();
        _moment = PresenceMoment.Realize;
        ReadOrigin();
        _arrival = Presence.GetReveal(_control) is { } builder ? Arrive(builder, laidOut: true, Window) : null;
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
        _moment = Presence.LoadMoment(_control);
        ReadOrigin();
        if (ArrivalBuilder(_control, _moment) is { } builder)
        {
            if (ModeHost(_control.GetVisualParent()) is not { } host || Presence.GetMode(host) != PresenceMode.Wait || Engine.Current.Defaults.ReduceAll)
            {
                _arrival = Arrive(builder);
            }
            else if (PresenceWaiting.Of(host) is { } waiting)
            {
                HoldShown(waiting, builder);
            }
            else
            {
                // An exit under the host can still start this turn: a list's Count changes before its items do.
                _shown = builder;
                s_shown.Add(this);
                Presence.EndTurnLater();
            }
        }
        if (Presence.GetEnterOnShow(_control))
            Presence.EnterOnLayout(_control);
    }

    /// <summary>Plays the entrances of what was shown this turn, now that its exits are known.</summary>
    public static void EnterAllShown()
    {
        var shown = s_shown.ToArray();
        s_shown.Clear();
        foreach (var tracker in shown)
            tracker.EnterShown();
    }

    private void EnterShown()
    {
        if (_shown is not { } builder)
            return;
        _shown = null;
        if (Waiting is { } waiting)
            HoldShown(waiting, builder);
        else
            _arrival = Arrive(builder);
    }

    private void HoldShown(PresenceWaiting waiting, AnimationBuilder builder) =>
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

    private void HandleDetached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        Presence.CancelRevealed(_control);
        CancelShown();
        Unwatch();
        var left = _joined is { Back: false };
        _joined?.Leave(this);
        EndHide();
        Leave();
        var withdrawn = Withdrawn;
        Withdrawn = null;
        IsOrigin = Presence.GetIsOrigin(_control) || OriginWithdrawn;
        OriginWithdrawn = false;
        if (_baseVisible && !left && (Presence.GetExit(_control) ?? withdrawn) is { } exit)
        {
            StandWhereDrawn();
            Depart(exit, e.AttachmentPoint);
        }
        StopRecording();
        RevertArrival();
        ReturnStates();
        Presence.ReleaseUnused(_control);
    }

    private void Depart(AnimationBuilder exit, Visual? from)
    {
        // A container whose item was removed has lost its flow direction with its list, though it is still drawn in the panel.
        var container = ItemContainers.ItemContainerOf(from) is { Parent: null } cleared ? cleared : null;
        ((ISetInheritanceParent?)container)?.SetParent(container!.GetVisualParent());
        try
        {
            if (Presence.ClassifyDeparture(_control, from) is not (PresenceMoment.Exit, var position))
                return;
            if (_slot is { } slot && from!.FindAncestorOfType<VisualLayerManager>() is { } layer)
                position = layer.TranslatePoint(slot, TopLevel.GetTopLevel(layer)!) ?? position;
            _ghost = PlayGhost(from!, position, exit, batched: true);
            if (_ghost is { } ghost && _control.DataContext is { } item && ItemContainers.OwnerOfItem(from) is { } owner && Animate.GetItemGroup(owner) is not null)
                ItemTransfers.Claim(owner, item, ghost);
        }
        finally
        {
            ((ISetInheritanceParent?)container)?.SetParent(null);
        }
    }

    private ExitGhost? PlayGhost(Visual anchor, Point position, AnimationBuilder exit, bool batched)
    {
        var waiting = ModeHost(anchor) is { } host && Presence.GetMode(host) == PresenceMode.Wait ? PresenceWaiting.Start(host, anchor) : null;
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
        var exit = Presence.GetExit(_control);
        var withContent = _batch is not null || (_hide is null && Presence.GetExitOnHide(_control) && Presence.GetHideMode(_control) != PresenceHideMode.Ghost);
        if (exit is null && !withContent)
            return;
        if (!_control.IsLoaded || !IsDrawn || _control.GetVisualParent() is not { } parent || !Presence.IsOnScreen(parent))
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

    private void Hide(AnimationBuilder exit)
    {
        VisibilityHold.Hold(_control, this, true);
        if (Presence.GetHideMode(_control) == PresenceHideMode.Ghost)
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
        _batch = new HideBatch(_control, Presence.GetHideOrder(_control), PrestoAvalonia.GetThread(_control), exit is null ? null : this, EndHide);
        // Its exits complete inside their creation, so the hide ends in the same call.
        if (Engine.Current.Defaults.ReduceAll)
        {
            StartBatch();
            return;
        }
        HideBatch.Enqueue(this);
        Presence.EndTurnLater();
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
        else if (!_baseVisible && (Exit is not null || Presence.GetExitOnHide(_control)))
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
        if (_hide is PieceTargets pieces)
            pieces.AwaitEnd();
        else if (_hide is CompositorAnimation exit)
            exit.WhenEnded(HandleExitEnded);
        else
            (_hide as Animation)?.WhenEnded(HandleExitEnded);
    }

    private void HandleExitEnded()
    {
        // Let go of before it is reverted, which does not end it.
        if (_hide is not null)
            _exitEnded!();
    }

    // A re-split replaces the animation within its call, so one still gone was reverted with its scope.
    public void EndIfGone()
    {
        if (_hide is PieceTargets { Animation: null })
            _exitEnded!();
    }

    void IHideExit.Start(Action ended)
    {
        if (Presence.GetExit(_control) is { } exit)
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

    private static Control? ModeHost(Visual? from)
    {
        for (var visual = from; visual is not null; visual = ItemContainers.OwnerOfItem(visual) ?? visual.GetVisualParent())
        {
            if (visual is Control host && host.IsSet(Presence.ModeProperty))
                return host;
        }
        return null;
    }

    private static AnimationBuilder? ArrivalBuilder(Control control, PresenceMoment moment) => moment switch
    {
        PresenceMoment.Initial => Presence.GetInitial(control) ?? Presence.GetArrive(control),
        PresenceMoment.Enter => Presence.GetEnter(control) ?? Presence.GetArrive(control),
        PresenceMoment.Realize => Presence.GetReveal(control),
        _ => null,
    };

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

    public static bool BaseVisible(Visual visual) => visual.GetBaseValue(Visual.IsVisibleProperty).GetValueOrDefault(true);
}
