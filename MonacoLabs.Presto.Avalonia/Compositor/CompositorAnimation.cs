using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Rendering.Composition;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Effects;
using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.Compositor;

/// <summary>
/// A <see cref="CompositorAnimationParams"/> compiled into composition key frame
/// animations and started on each target's own composition visual and brushes, or on the visuals of glyphs, words and lines, so it keeps running while the UI thread is busy.
/// </summary>
/// <remarks>
/// The paused Presto <see cref="Animation"/> the key frames were sampled from runs alongside as the playback model, so the
/// timing and the callbacks match the same animation played on the UI thread. It is a model rather than the animation itself: while the UI thread is
/// blocked it falls behind what the render thread draws, and catches up once the thread is free again.
/// </remarks>
public sealed class CompositorAnimation : IRevertible, IReleasable, ICompositorTrackOwner
{
    private CompositorPart[] _parts;
    private Timer? _control;
    private readonly Action<Timer>? _onComplete;
    private TaskCompletionSource<CompositorAnimation>? _completion;
    private Action<CompositorAnimation>? _onResolve;
    private TaskCompletionSource<CompositorAnimation>? _orCancel;
    private bool _canceled;
    private Action? _onEnd;
    private bool _moving;
    private Timer? _finishedWhileMoving;
    private bool _released;

    internal CompositorAnimation(object? targets, CompositorAnimationParams parameters)
        : this(Supported(targets), null, parameters)
    {
    }

    /// <summary>Animates <paramref name="target"/> alone, resolving function values and staggers as member <paramref name="index"/> of <paramref name="allTargets"/>, and sharing tracks through <paramref name="tracks"/>.</summary>
    internal CompositorAnimation(Visual target, int index, IReadOnlyList<object> allTargets, CompositorAnimationParams parameters, AnimationBuilder builder, TrackCache? tracks)
        : this([target], [CompositorCompiler.Compile(index, allTargets, parameters, tracks, builder)], parameters)
    {
    }

    private CompositorAnimation(IReadOnlyList<object> targets, (Animation Mirror, CompiledTrack[] Tracks)[]? compiled, CompositorAnimationParams parameters)
    {
        _onComplete = parameters.OnComplete;
        var parts = new List<CompositorPart>(targets.Count);
        if (targets.Any(target => target is GlyphPiece))
            parts.Add(new GlyphTracks(this, targets, parameters));
        compiled ??= CompositorCompiler.Compile(targets, parameters);
        for (var i = 0; i < targets.Count; i++)
        {
            if (targets[i] is Visual visual)
                parts.Add(new TargetAnimation(this, visual, compiled[i].Mirror, compiled[i].Tracks));
        }
        _parts = [.. parts];

        foreach (var part in _parts)
            part.Clock.OnComplete = part.OnComplete;
        foreach (var target in Targets)
            target.ReportMoves();
        _control = LastToFinish();
        foreach (var part in _parts)
        {
            if (part.Clock != _control)
                part.Clock.OnBegin = null;
        }

        Engine.Current.CurrentScope?.Register(this);
        if (parameters.Autoplay ?? Engine.Current.Defaults.Autoplay)
        {
            foreach (var part in _parts)
                part.Start();
        }
    }

    /// <inheritdoc cref="Timer.CurrentTime"/>
    public double CurrentTime => _control?.CurrentTime ?? 0;

    /// <inheritdoc cref="Timer.Progress"/>
    public double Progress
    {
        get => _control?.Progress ?? 0;
        set => Seek((_control?.Duration ?? 0) * value);
    }

    /// <inheritdoc cref="Timer.Began"/>
    public bool Began => _control?.Began ?? false;

    /// <summary>True once every target has finished in the current direction (upstream <c>_completed</c> reaching <c>animations.length</c>).</summary>
    public bool Completed
    {
        get
        {
            foreach (var part in _parts)
            {
                if (!part.Clock.Completed)
                    return false;
            }
            return true;
        }
    }

    /// <summary>Whether no target is playing: paused, completed or not started.</summary>
    internal bool Paused
    {
        get
        {
            foreach (var part in _parts)
            {
                if (!part.Clock.Paused)
                    return false;
            }
            return true;
        }
    }

    /// <summary>Whether <see cref="MoveToUIThread"/> has moved it.</summary>
    internal bool OnUIThread => Targets.Any(target => target.OnUIThread);

    /// <summary>Whether it is an element's own arrival, exit, trigger or state rather than one started through code.</summary>
    internal bool IsOwn => _control is { } mirror && ThreadChoice.IsOwn(mirror);

    /// <summary>The playback model of the target that finishes last; null without a target.</summary>
    internal Timer? Clock => _control;

    /// <summary>Whether any target is past its delay, where <see cref="Began"/> speaks for the one that finishes last.</summary>
    internal bool Underway => Array.Exists(_parts, static part => part.Underway);

    /// <summary>When the target that finishes last ends, its delay included.</summary>
    internal double End => _control == null ? 0 : _control._delay + _control.Duration;

    /// <summary>Whether any track is still on its composition visual, or the control after <see cref="MoveToUIThread"/>, which a finished one is until it is released.</summary>
    internal bool Running
    {
        get
        {
            foreach (var part in _parts)
            {
                if (part.Running)
                    return true;
            }
            return false;
        }
    }

    /// <summary>How fast the animation plays (upstream <c>playbackRate</c>); setting it recompiles from the current position.</summary>
    public double Speed
    {
        get => _control?.Speed ?? 1;
        set => Move(model => model.Speed = value);
    }

    /// <summary>
    /// Stops every composition property the animation drives, holding the mirror's exact current value (upstream
    /// <c>waapi.pause</c>).
    /// </summary>
    /// <remarks>
    /// A <c>KeyFrameAnimation</c> has no pause, so pausing detaches the server animations and <see cref="Resume"/> starts
    /// freshly compiled ones. The mirror moves now and the render thread follows at the next commit, which re-anchors a
    /// playing mirror so the two carry on in step.
    /// </remarks>
    public CompositorAnimation Pause()
    {
        foreach (var part in _parts)
            part.Pause();
        return this;
    }

    /// <summary>Carries on from the current position in the current direction (upstream <c>waapi.resume</c>).</summary>
    /// <inheritdoc cref="Pause" path="/remarks"/>
    public CompositorAnimation Resume()
    {
        foreach (var part in _parts)
            part.Resume();
        return this;
    }

    /// <inheritdoc cref="Timer.Play"/>
    public CompositorAnimation Play()
    {
        if (_control is { Reversed: true })
            Alternate();
        return Resume();
    }

    /// <inheritdoc cref="Timer.Reverse"/>
    public CompositorAnimation Reverse()
    {
        if (_control is { Reversed: false })
            Alternate();
        return Resume();
    }

    /// <inheritdoc cref="Timer.Alternate"/>
    public CompositorAnimation Alternate() => Move(static model => model.Alternate());

    /// <inheritdoc cref="Timer.Seek"/>
    /// <inheritdoc cref="Pause" path="/remarks"/>
    public CompositorAnimation Seek(double time, bool muteCallbacks = false) => Move(model => model.Seek(time, muteCallbacks));

    /// <inheritdoc cref="Timer.Restart"/>
    public CompositorAnimation Restart() => Move(Rewind).Resume();

    /// <summary>Seeks every target to its end, firing <see cref="CompositorAnimationParams.OnComplete"/> and resolving <see cref="Then"/> (upstream <c>waapi.complete</c>).</summary>
    public CompositorAnimation Complete() => Move(static model => model.Seek(model.Duration));

    /// <summary>
    /// Detaches the animation from the render thread, leaving every property it animated where it stands, and releases its
    /// hold on <see cref="Visual.Opacity"/>, so the control's own opacity applies again; a brush property keeps the brush it
    /// stands on until the animation is reverted or replaced.
    /// </summary>
    public CompositorAnimation Cancel()
    {
        foreach (var part in _parts)
            part.Cancel();
        Interrupt();
        return this;
    }

    /// <summary>Cancels the animation and puts the composition properties it took over back the way it found them.</summary>
    public CompositorAnimation Revert()
    {
        foreach (var part in _parts)
            part.Revert();
        _released = true;
        Interrupt();
        return this;
    }

    void IRevertible.Revert() => Revert();

    /// <summary>
    /// Takes the animation off the render thread in this turn's commit: its mirror writes the control's own properties instead, going on
    /// from the values it resolved, or holding them when it has completed.
    /// </summary>
    /// <remarks>
    /// The handle stays the same, with its playback, callbacks and <see cref="Then"/>, so whoever holds it keeps it. The control
    /// shows as animated on the UI thread, where a replacing animation that takes over every property ends this one. Properties another
    /// compositor animation has taken over stay with it, and an animation that never started, or was canceled, does not move.
    /// </remarks>
    internal void MoveToUIThread()
    {
        foreach (var target in Targets)
            target.MoveToUIThread();
    }

    /// <summary>Returns an animation <see cref="MoveToUIThread"/> moved, such as a loop, to the render thread at its current phase, unless it has ended.</summary>
    internal void MoveToCompositor()
    {
        foreach (var target in Targets)
            target.MoveToCompositor();
    }

    /// <summary>Reverts the track <paramref name="property"/> feeds alone, and with the last track gone the animation.</summary>
    internal void RevertTrack(string property)
    {
        foreach (var target in Targets)
        {
            if (CompositorProperty.Resolve(property, target.Visual) is { } resolved)
                target.RevertTrack(resolved);
        }
        if (!Running)
            Revert();
    }

    /// <summary>
    /// Cancels the animation and counts it as released to its scope, for targets that are gone for good. Unlike
    /// <see cref="Revert"/> it leaves a completed animation completed, so <see cref="Then"/> still resolves.
    /// </summary>
    internal void Discard()
    {
        Cancel();
        foreach (var part in _parts)
            part.Clock._released = true;
        _released = true;
    }

    /// <summary>Reverts <paramref name="visual"/> alone and lets go of it, which a finished animation would otherwise keep alive.</summary>
    internal void Drop(Visual visual)
    {
        foreach (var target in Targets)
        {
            if (target.Visual != visual)
                continue;
            target.Revert();
            target.Clock.OnComplete = null;
        }
        _parts = Array.FindAll(_parts, part => (part as TargetAnimation)?.Visual != visual);
        _control = LastToFinish();
    }

    bool IReleasable.IsReleased => _released;

    /// <summary>Completes when the target that finishes last in the current direction finishes; an already completed animation resolves immediately.</summary>
    /// <inheritdoc cref="Timer.Then" path="/param"/>
    public Task<CompositorAnimation> Then(Action<CompositorAnimation>? callback = null)
    {
        if (Completed)
        {
            callback?.Invoke(this);
            return Task.FromResult(this);
        }
        _completion ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
        _onResolve += callback;
        return _completion.Task;
    }

    /// <summary>
    /// Completes when <see cref="Then"/> would resolve, but is canceled when the animation is canceled first (<see cref="Cancel"/>,
    /// <see cref="Revert"/>, or losing its last track to a takeover or <see cref="Presto.Remove"/>), so code that must not hang can wait on it.
    /// </summary>
    /// <param name="cancellationToken">Cancels the wait only; the animation keeps playing.</param>
    public Task<CompositorAnimation> ThenOrCancel(CancellationToken cancellationToken = default)
    {
        if (Completed)
            return Task.FromResult(this);
        if (_canceled)
            return Task.FromCanceled<CompositorAnimation>(new CancellationToken(canceled: true));
        _orCancel ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
        return cancellationToken.CanBeCanceled ? _orCancel.Task.WaitAsync(cancellationToken) : _orCancel.Task;
    }

    /// <inheritdoc cref="Timer.GetAwaiter"/>
    public TaskAwaiter<CompositorAnimation> GetAwaiter() => Then().GetAwaiter();

    /// <summary>
    /// Runs <paramref name="ended"/> once, after <see cref="CompositorAnimationParams.OnComplete"/> and <see cref="Then"/>, when the
    /// animation completes, is canceled or reverted, or loses its last track; at once when it already completed.
    /// </summary>
    internal void WhenEnded(Action ended)
    {
        if (Completed)
        {
            ended();
            return;
        }
        Debug.Assert(_onEnd == null || _onEnd == ended, "An animation keeps one end callback, and this one would replace another that has yet to run.");
        _onEnd = ended;
    }

    /// <inheritdoc cref="Timer.ForgetEnd"/>
    internal void ForgetEnd(Action ended)
    {
        if (_onEnd == ended)
            _onEnd = null;
    }

    /// <summary>Whether it still moves <paramref name="property"/> of <paramref name="visual"/>, on either thread, which nothing has taken over.</summary>
    internal bool Drives(Visual visual, string property)
    {
        var (kind, _, brush) = CompositorProperty.Parse(property, visual);
        return OnUIThread ? ((Animation)_control!).Drives(Presto.Canonicalize(visual, property)) : CompositorRegistry.Holder(visual, kind, brush) == this;
    }

    /// <summary>Where the playback mirror of <paramref name="visual"/> stands, or null when the animation does not drive it.</summary>
    internal CompositorScratch? ScratchOf(Visual visual)
    {
        // Read per frame by whatever follows the visual, so without the iterator behind Targets.
        foreach (var part in _parts)
        {
            if (part is TargetAnimation target && ReferenceEquals(target.Visual, visual))
                return target.Clock._headTween?.Target as CompositorScratch;
        }
        return null;
    }

    /// <summary>
    /// Upstream's <c>removeWAAPIAnimation</c>. Losing the last track leaves nothing to drive, so the animation cancels, as
    /// upstream's <c>_completed</c> counter reaching <c>animations.length</c> does; being replaced is a cancellation rather
    /// than a completion, so <see cref="Then"/> stays unresolved.
    /// </summary>
    void ICompositorTrackOwner.Release(Visual visual, CompositorTrackKind kind, AvaloniaProperty? brush)
    {
        foreach (var target in Targets)
            target.Release(visual, kind, brush);
        if (!Running)
            Cancel();
    }

    private IEnumerable<TargetAnimation> Targets => _parts.OfType<TargetAnimation>();

    // Upstream reports the timing of the animation that finishes last, its controlAnimation.
    private Timer? LastToFinish() => _parts.MaxBy(static part => part.Clock._delay + part.Clock.Duration)?.Clock;

    private static IReadOnlyList<object> Supported(object? targets)
    {
        var parsed = TargetParser.Parse(targets);
        foreach (var target in parsed)
        {
            if (target is not (Visual or GlyphPiece))
                throw new NotSupportedException($"{target.GetType().Name} is not a Visual. The compositor animates Visuals only.");
        }
        return parsed;
    }

    // Turned here because Reset would turn it by a seek, which fires callbacks.
    private static void Rewind(Timer model)
    {
        if (model._reversed && !model._reverse)
            model._reversed = false;
        model.Reset();
    }

    internal CompositorAnimation Move(Action<Timer> move)
    {
        _moving = true;
        foreach (var part in _parts)
            part.Move(move);
        _moving = false;
        if (_finishedWhileMoving is { } finished)
        {
            _finishedWhileMoving = null;
            OnTargetComplete(finished);
        }
        return this;
    }

    /// <summary>Counts the animation as running again in its scope.</summary>
    internal void Revive()
    {
        _released = false;
        _canceled = false;
        Scope.Revived(this);
    }

    internal void OnTargetComplete(Timer mirror)
    {
        // Mid-move, a target yet to be moved may still read completed from the other direction.
        if (_moving)
        {
            _finishedWhileMoving = mirror;
            return;
        }
        if (!Completed)
            return;
        // Taken first: the animation has completed, so a callback that ends or replaces it cancels no wait.
        var orCancel = _orCancel;
        _orCancel = null;
        try
        {
            _onComplete?.Invoke(mirror);
        }
        finally
        {
            orCancel?.SetResult(this);
        }
        var completion = _completion;
        var onResolve = _onResolve;
        _completion = null;
        _onResolve = null;
        onResolve?.Invoke(this);
        completion?.SetResult(this);
        NotifyEnded();
    }

    private void Interrupt()
    {
        _canceled = true;
        if (_orCancel is { } orCancel)
        {
            _orCancel = null;
            orCancel.SetCanceled();
        }
        NotifyEnded();
    }

    private void NotifyEnded()
    {
        var onEnd = _onEnd;
        _onEnd = null;
        onEnd?.Invoke();
    }

    private sealed class TargetAnimation(CompositorAnimation owner, Visual visual, Animation mirror, CompiledTrack[] tracks) : CompositorPart
    {
        private static readonly Vector3D s_one = new(1, 1, 1);

        private readonly List<CompositorBrush> _brushes = [];
        private readonly Dictionary<CompositorTrackKind, double[]> _untouched = [];
        private CompositionVisual? _element;
        private AnimatedValue<double>? _opacity;
        private bool _centered;
        private bool _moved;
        private int _running;
        private IRevertible? _stand;

        public override Animation Clock => mirror;

        public Visual Visual => visual;

        public bool OnUIThread { get; private set; }

        /// <summary>Has the connectors that end at the visual, and the glass group it is in, follow the mirror, since the composition visual tells of no change.</summary>
        public void ReportMoves()
        {
            if (Array.Exists(tracks, static track => CompositorRegistry.MovesOrFades(track.Kind)))
                mirror._onRender += _ => ConnectorEnd.Moved(visual);
        }

        /// <summary>Whether any of this target's tracks is still on its composition visual, or its tweens on the control.</summary>
        public override bool Running => _running != 0 || (OnUIThread && (mirror.Completed || !mirror.Canceled));

        public override void Start()
        {
            if (ElementComposition.GetElementVisual(visual) is not { } element)
            {
                // Resuming before the control is in the tree asks for the same subscription again.
                visual.AttachedToVisualTree -= OnAttachedToVisualTree;
                visual.AttachedToVisualTree += OnAttachedToVisualTree;
                return;
            }

            _element = element;
            owner.Revive();
            // Sampling left the mirror sitting completed at the end of its last iteration, unless playback has since moved it.
            if (!_moved)
                mirror.Reset();
            if (Waiting)
                Observe(element);
            CommitAnchor.AtNextCommit(element.Compositor, mirror);
            foreach (var track in Drawn(_moved ? CompositorCompiler.CompileFrom(mirror, tracks) : tracks))
            {
                CompositorRegistry.WarnIfShorthandsDrive(visual, track.Kind, owner.IsOwn);
                // Taking the property over stops whoever held it, which has to happen before this one starts.
                CompositorRegistry.Take(visual, track.Kind, owner, track.Address.Brush);
                if (track.Kind == CompositorTrackKind.Opacity)
                    Own();
                if (track.Kind == CompositorTrackKind.Brush)
                {
                    if (!_brushes.Exists(held => held.Property == track.Address.Brush))
                        _brushes.Add(new CompositorBrush(visual, mirror, track.Address.Brush!));
                    Drive(track, playing: true);
                }
                else if (track.Kind == CompositorTrackKind.Scrim)
                {
                    Dim(track, playing: true);
                }
                else
                {
                    element.StartAnimation(track.Kind.ToString(), CompositorTracks.Build(element, track));
                }

                _running |= 1 << (int)track.Kind;
                _centered |= track.Kind is CompositorTrackKind.Scale or CompositorTrackKind.RotationAngle;
            }

            if (_brushes.Count > 0)
            {
                visual.DetachedFromVisualTree -= OnDetachedWithBrushes;
                visual.DetachedFromVisualTree += OnDetachedWithBrushes;
            }
            if (_centered)
            {
                Pivot(element);
                visual.PropertyChanged -= OnPropertyChanged;
                visual.PropertyChanged += OnPropertyChanged;
            }
            mirror.Resume();
        }

        public override void Pause()
        {
            if (mirror.Paused)
                return;
            mirror.Pause();
            Recompile(playing: false);
        }

        public override void Resume()
        {
            if (!mirror.Paused)
                return;
            if (_element == null)
            {
                Start();
            }
            else if (Running)
            {
                Recompile(playing: true);
                mirror.Resume();
            }
        }

        public override void Cancel()
        {
            // The mirror's brush draws what the render thread stands on, and keeps the property held, as a canceled UI-thread tween does.
            foreach (var brush in _brushes)
                brush.Settle();
            _running &= ~(1 << (int)CompositorTrackKind.Brush);
            Stop();
            mirror.Cancel();
        }

        public override void Revert()
        {
            Stop();
            Release(CompositorTrackKind.Brush);
            if (OnUIThread)
                LeaveUIThread();
            if (_element is { } element)
                Restore(element);
            // Timer.Revert would leave the playhead at minus the delay; the scratch it restores is never read again.
            mirror.Seek(0, muteCallbacks: true).Cancel();
            mirror._released = true;
        }

        public void MoveToUIThread()
        {
            if (_running == 0)
                return;
            var drawn = CompositorScratch.Seed(visual);
            TweenList.ForEachChildren(mirror, tween =>
            {
                var property = CompositorProperty.Parse(tween.Property, visual);
                if (CompositorRegistry.Holder(visual, property.Kind, property.Brush) != owner)
                    Drop(tween);
            });
            // Stands what a track carried beside its tweens, such as the X another animation left to one of Y.
            _stand = drawn.HandOver(visual, () =>
            {
                Stop();
                Release(CompositorTrackKind.Brush);
                Restore(_element!);
                mirror.Retarget(visual);
            });
            OnUIThread = true;
            // Nothing else tells that a UI-thread animation has replaced every tween.
            mirror.WhenEnded(InterruptIfStopped);
        }

        private void InterruptIfStopped()
        {
            if (!owner.Running)
                owner.Interrupt();
        }

        public void MoveToCompositor()
        {
            if (!OnUIThread || mirror.Completed || mirror.Canceled)
                return;
            var paused = mirror.Paused;
            mirror.Pause();
            LeaveUIThread();
            _moved = true;
            Start();
            if (paused)
                Pause();
        }

        /// <summary>Uncovers the control's own values and points the mirror at a scratch standing where the control was, dropping what another animation has replaced.</summary>
        private void LeaveUIThread()
        {
            var scratch = CompositorScratch.Seed(visual);
            var fed = new HashSet<(CompositorTrackKind, AvaloniaProperty?)>();
            mirror.DropOverlapped();
            TweenList.ForEachChildren(mirror, tween =>
            {
                var property = CompositorProperty.Parse(tween.Property, visual);
                if (property.Brush is { } brush)
                    scratch.AddBrush(visual, brush);
                fed.Add((property.Kind, property.Brush));
                if (!tween._awaitsStart)
                    tween.Accessor.Revert(visual, null);
            });
            tracks = Array.FindAll(tracks, track => fed.Contains((track.Kind, track.Address.Brush)));
            _stand?.Revert();
            _stand = null;
            OnUIThread = false;
            mirror.Retarget(scratch);
        }

        private void Drop(Tween tween)
        {
            Composer.RemoveTweenSiblings(tween);
            TweenList.RemoveChild(mirror, tween);
        }

        public void RevertTrack(CompositorProperty property)
        {
            Release(property.Kind, property.Brush);
            if (_element is { } element)
                Restore(element);
        }

        public override void OnComplete(Timer finished)
        {
            // A finished instance holds its last key frame, which the mirror has just rendered, so pushing it hands ownership over without a jump.
            _opacity?.Push(Math.Clamp(((CompositorScratch)mirror._headTween!.Target).Opacity, 0, 1));
            // A composition brush is never deactivated, so its finished animations would keep the compositor clock busy.
            foreach (var brush in _brushes)
                brush.Settle();
            if ((_running & (1 << (int)CompositorTrackKind.Scrim)) != 0 && Undimmed)
                ScrimComposer.Hide(visual);
            owner.OnTargetComplete(finished);
        }

        /// <summary>Lets go of <paramref name="kind"/> (the composition brush of <paramref name="brush"/>) on <paramref name="target"/>, which another animation is taking over.</summary>
        public void Release(Visual target, CompositorTrackKind kind, AvaloniaProperty? brush)
        {
            if (ReferenceEquals(target, visual))
                Release(kind, brush);
        }

        /// <summary>
        /// Moves the mirror where <paramref name="move"/> puts it, then recompiles the composition animations around its
        /// new position. Sampling seeks the mirror, so it has to be paused for the whole of it.
        /// </summary>
        /// <remarks>
        /// Before the first start there is nothing on the server to recompile, so the move lives on in the mirror alone and
        /// <see cref="Start"/> compiles from there instead of winding back to zero.
        /// </remarks>
        public override void Move(Action<Timer> move)
        {
            if (OnUIThread)
            {
                move(mirror);
                return;
            }
            var playing = !mirror.Paused;
            mirror.Pause();
            move(mirror);
            _moved = true;
            playing &= !mirror.Completed;
            Recompile(playing);
            if (playing)
                mirror.Resume();
        }

        private void Recompile(bool playing)
        {
            if (_element is not { } element || _running == 0)
                return;
            if (playing)
                CommitAnchor.AtNextCommit(element.Compositor, mirror);
            foreach (var track in Drawn(CompositorCompiler.CompileFrom(mirror, tracks)))
            {
                if ((_running & (1 << (int)track.Kind)) == 0)
                    continue;
                if (track.Kind == CompositorTrackKind.Brush)
                {
                    Drive(track, playing);
                    continue;
                }
                if (track.Kind == CompositorTrackKind.Scrim)
                {
                    Dim(track, playing);
                    continue;
                }
                element.StopAnimation(track.Kind.ToString());
                if (playing)
                    element.StartAnimation(track.Kind.ToString(), CompositorTracks.Build(element, track));
                else
                    Write(element, track.Kind, track.Values[0]);
            }
        }

        private bool Waiting
        {
            get
            {
                for (var tween = mirror._headTween; tween != null; tween = tween._next)
                {
                    if (!tween._awaitsStart)
                        return false;
                }
                return mirror._headTween != null;
            }
        }

        private void Observe(CompositionVisual element)
        {
            var scratch = (CompositorScratch)mirror._headTween!.Target;
            scratch.Key = CompositorScratch.Seed(visual).Key;
            foreach (var track in tracks)
            {
                // Only the mirror of the animation driving it knows where a transform is drawn, and the seed adds the control's own to one nothing drives.
                _untouched[track.Kind] = track.Kind is CompositorTrackKind.Opacity or CompositorTrackKind.Scrim || CompositorRegistry.Holder(visual, track.Kind) is CompositorAnimation
                    ? CompositorCompiler.Read(scratch, track.Address)
                    : CompositorTracks.Read(element, track.Kind);
            }
        }

        private CompiledTrack[] Drawn(CompiledTrack[] compiled) => Waiting ? Array.ConvertAll(compiled, track => track.WaitingAt(_untouched[track.Kind])) : compiled;

        private void Restore(CompositionVisual element)
        {
            foreach (var track in tracks)
            {
                if (track.Kind == CompositorTrackKind.Brush || Taken(track.Kind))
                    continue;
                if (track.Kind == CompositorTrackKind.Scrim)
                {
                    ScrimComposer.Restore(visual);
                    continue;
                }
                // The binding is already gone, so the control's own opacity goes back through the composition visual.
                CompositorTracks.Write(element, track.Kind, track.Kind switch
                {
                    CompositorTrackKind.Opacity => [visual.Opacity],
                    CompositorTrackKind.Scale => [1, 1, 1],
                    _ => [0, 0, 0],
                });
            }

            if (!_centered || PivotTaken)
                return;
            visual.PropertyChanged -= OnPropertyChanged;
            element.StopAnimation("CenterPoint");
            element.CenterPoint = s_one;
            element.CenterPoint = default;
        }

        private void Write(CompositionVisual element, CompositorTrackKind kind, double[] value)
        {
            // Writing the composition visual's own Opacity is what a later property sync would overwrite.
            if (kind == CompositorTrackKind.Opacity)
                _opacity?.Push(value[0]);
            else
                CompositorTracks.Write(element, kind, value);
        }

        private void Own()
        {
            // Avalonia syncs Visual.Opacity to the server every dirty pass; holding it stops a real change removing the animation.
            _opacity = new AnimatedValue<double>(visual, Visual.OpacityProperty);
            _opacity.Push(visual.Opacity);
            // A visual just attached or shown has not synced its opacity, and that sync would be the real change.
            _element!.Opacity = (float)visual.Opacity;
        }

        private void Drive(CompiledTrack track, bool playing)
        {
            // A brush property another animation has taken over is no longer this one's to draw.
            if (_brushes.Find(held => held.Property == track.Address.Brush) is not { } brush)
                return;
            if (mirror.Completed)
                brush.Settle();
            else if (ElementComposition.GetElementVisual(visual) is { } element)
                brush.Play(element.Compositor, track, playing);
        }

        private void Dim(CompiledTrack track, bool playing)
        {
            // At rest on 0 the visual carries no overlay, as it carries none on the UI thread.
            if (mirror.Completed && Undimmed)
                ScrimComposer.Hide(visual);
            else
                ScrimComposer.Play(visual, track, playing);
        }

        private bool Undimmed => ((CompositorScratch)mirror._headTween!.Target).Scrim <= 0;

        private void Stop()
        {
            visual.AttachedToVisualTree -= OnAttachedToVisualTree;
            visual.PropertyChanged -= OnPropertyChanged;
            visual.DetachedFromVisualTree -= OnDetachedWithBrushes;
            visual.AttachedToVisualTree -= OnAttachedWithBrushes;
            if (_element is not { } element)
                return;
            foreach (var track in tracks)
            {
                if (track.Kind != CompositorTrackKind.Brush)
                    Release(track.Kind);
            }
            if (_centered && !PivotTaken)
                element.StopAnimation("CenterPoint");
        }

        // Read once this animation's own claims are dropped.
        private bool Taken(CompositorTrackKind kind) => CompositorRegistry.Holder(visual, kind) != null;

        private bool PivotTaken => Taken(CompositorTrackKind.Scale) || Taken(CompositorTrackKind.RotationAngle);

        private void Release(CompositorTrackKind kind, AvaloniaProperty? brush = null)
        {
            if (kind == CompositorTrackKind.Brush)
            {
                // Cancel clears the brush bit but keeps the holds, so a brush release goes by _brushes rather than _running.
                for (var i = _brushes.Count - 1; i >= 0; i--)
                {
                    // A null brush releases every brush property.
                    if (brush != null && _brushes[i].Property != brush)
                        continue;
                    _brushes[i].Release();
                    CompositorRegistry.Drop(visual, kind, owner, _brushes[i].Property);
                    _brushes.RemoveAt(i);
                }
                if (_brushes.Count == 0)
                    _running &= ~(1 << (int)kind);
                return;
            }

            if ((_running & (1 << (int)kind)) == 0)
                return;
            _running &= ~(1 << (int)kind);
            if (kind == CompositorTrackKind.Scrim)
                ScrimComposer.Stop(visual);
            else
                _element!.StopAnimation(kind.ToString());
            if (kind == CompositorTrackKind.Opacity)
            {
                _opacity?.Dispose();
                _opacity = null;
            }
            CompositorRegistry.Drop(visual, kind, owner);
        }

        private void Pivot(CompositionVisual element)
        {
            var origin = visual.RenderTransformOrigin;
            var (x, y) = origin.Point;
            // An expression on Target.Size keeps a relative origin correct across layout resizes.
            var expression = origin.Unit == RelativeUnit.Relative
                ? FormattableString.Invariant($"Vector3(this.Target.Size.X * {x:0.#########}, this.Target.Size.Y * {y:0.#########}, 0)")
                : FormattableString.Invariant($"Vector3({x:0.#########}, {y:0.#########}, 0)");
            element.StartAnimation("CenterPoint", element.Compositor.CreateExpressionAnimation(expression));
        }

        private void OnPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == Visual.RenderTransformOriginProperty)
                Pivot(_element!);
        }

        private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
        {
            visual.AttachedToVisualTree -= OnAttachedToVisualTree;
            Start();
        }

        private void OnDetachedWithBrushes(object? sender, VisualTreeAttachmentEventArgs e)
        {
            foreach (var brush in _brushes)
                brush.Stop();
            visual.AttachedToVisualTree -= OnAttachedWithBrushes;
            visual.AttachedToVisualTree += OnAttachedWithBrushes;
        }

        private void OnAttachedWithBrushes(object? sender, VisualTreeAttachmentEventArgs e)
        {
            visual.AttachedToVisualTree -= OnAttachedWithBrushes;
            // Re-anchoring would also move the timing of tracks still running on the visual.
            if (!mirror.Paused && _running == 1 << (int)CompositorTrackKind.Brush && ElementComposition.GetElementVisual(visual) is { } element)
                CommitAnchor.AtNextCommit(element.Compositor, mirror);
            foreach (var track in CompositorCompiler.CompileFrom(mirror, tracks))
            {
                if (track.Kind == CompositorTrackKind.Brush)
                    Drive(track, !mirror.Paused);
            }
        }
    }
}
