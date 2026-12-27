using System.Runtime.InteropServices;
using Avalonia.Media;
using Avalonia.Rendering.Composition.Transport;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Text;
using MonacoLabs.Presto.Transforms;
using AvaloniaCompositor = Avalonia.Rendering.Composition.Compositor;

namespace MonacoLabs.Presto.Compositor;

/// <summary>One glyph, word or line in a <see cref="GlyphTracks"/>, which the piece holds for each member it plays there.</summary>
internal sealed class GlyphTrack(GlyphTracks tracks, GlyphPiece piece, GlyphGroup group)
{
    public GlyphTracks Tracks => tracks;

    public GlyphPiece Piece => piece;

    public GlyphGroup Group => group;

    public double Delay { get; set; }

    /// <summary>How far ahead of the clock the piece is.</summary>
    public double Lead { get; set; }

    /// <summary>The slots other animations have taken over, as bits, which a revert leaves to them.</summary>
    public int Lost { get; set; }

    /// <summary>Whether the UI thread draws the piece where the clock has it, because an animation there combines with this one.</summary>
    public bool OnUIThread { get; set; }

    /// <summary>The transform members the UI thread writes itself, as bits.</summary>
    public int Written { get; set; }

    /// <summary>Whether the UI thread writes <paramref name="shorthand"/> itself.</summary>
    public bool HasWritten(TransformShorthand shorthand) => (Written & (1 << (int)shorthand)) != 0;
}

/// <summary>Pieces whose animation differs only in its delay, with the tracks they share.</summary>
internal sealed class GlyphGroup(int index)
{
    private GlyphPiece? _scratch;
    private double _speed;

    /// <summary>The longest delay among the pieces, which is the mirror's.</summary>
    public double Delay { get; set; } = double.NegativeInfinity;

    /// <summary>The paused animation of a copy of the pieces, sampled into the tracks and read for where one of them stands.</summary>
    public Animation Mirror { get; private set; } = null!;

    public SharedTrack[] Tracks { get; private set; } = [];

    /// <summary>The direction the tracks were compiled in.</summary>
    public bool Reversed { get; private set; }

    public void Prepare(IReadOnlyList<object> targets, CompositorAnimationParams parameters)
    {
        _scratch = ((GlyphPiece)targets[index]).Copy();
        Mirror = CompositorCompiler.GlyphMirror(_scratch, index, targets, parameters, Delay);
        Compile();
    }

    /// <summary>Compiles the tracks unless they still fit the mirror's direction and speed.</summary>
    public void Compile()
    {
        if (Tracks.Length > 0 && Reversed == Mirror._reversed && _speed == Mirror._speed)
            return;
        (Reversed, _speed) = (Mirror._reversed, Mirror._speed);

        var kinds = new HashSet<CompositorTrackKind>();
        for (var tween = Mirror._headTween; tween != null; tween = tween._next)
            kinds.Add(CompositorProperty.KindOf(tween.Property)!.Value);
        if ((_scratch!.Turned || kinds.Contains(CompositorTrackKind.Orientation)) && kinds.Remove(CompositorTrackKind.RotationAngle))
            kinds.Add(CompositorTrackKind.Orientation);
        var brushes = new List<IImmutableBrush?>();
        Tracks = Array.ConvertAll(
            CompositorCompiler.Build(Mirror, address => _scratch.Read(address.Kind, brushes), [.. kinds.Select(kind => new TrackAddress(kind))]),
            track => new SharedTrack(track, brushes));
    }

    /// <summary>The copy of the pieces where one at <paramref name="position"/> of the run stands.</summary>
    public GlyphPiece At(double position)
    {
        Renderer.Tick(Mirror, position + Mirror._delay, muteCallbacks: true, internalRender: false, TickMode.Force);
        return _scratch!;
    }
}

/// <summary>
/// The glyphs, words and lines of a <see cref="CompositorAnimation"/>. One clock ticks for all of them, and where one stands is worked
/// out only when something asks, so the UI thread pays the same per frame however many there are.
/// </summary>
/// <remarks>
/// A piece has one owner per composition property, its <see cref="GlyphTrack"/> or the UI thread, since both write the same visual. Whoever
/// starts on a driven property takes it over where it stands.
/// </remarks>
internal sealed class GlyphTracks : CompositorPart
{
    private readonly CompositorAnimation _owner;
    private readonly List<GlyphTrack> _pieces = [];
    private readonly List<GlyphGroup> _groups;
    private readonly List<CompositorTrackKind> _slots;
    private readonly List<TransformShorthand> _transforms;
    private readonly Timer _follow;
    private int _held;
    private bool _started;
    private bool _waiting;
    private bool _playing;
    private CompositionBatch? _batch;
    private double _startedAt;

    public GlyphTracks(CompositorAnimation owner, IReadOnlyList<object> targets, CompositorAnimationParams parameters)
    {
        _owner = owner;
        _slots = [.. parameters.Properties.Keys.Select(CompositorProperty.KindOf).OfType<CompositorTrackKind>().Select(GlyphPiece.SlotOf).Distinct()];
        _transforms = Transforms(parameters.Properties.Keys);

        var groups = new Dictionary<GlyphPiece, GlyphGroup>(CompositorCompiler.DifferOnlyInDelay(parameters) ? GlyphPiece.StandAlike : null);
        for (var i = 0; i < targets.Count; i++)
        {
            if (targets[i] is not GlyphPiece piece)
                continue;
            piece.Sync();
            ref var group = ref CollectionsMarshal.GetValueRefOrAddDefault(groups, piece, out _);
            group ??= new GlyphGroup(i);
            var delay = CompositorCompiler.DelayOf(i, targets, parameters);
            group.Delay = Math.Max(group.Delay, delay);
            _pieces.Add(new GlyphTrack(this, piece, group) { Lead = -delay });
        }
        _groups = [.. groups.Values];
        foreach (var group in _groups)
            group.Prepare(targets, parameters);
        // The mirror's delay leaves out what it has to, such as all of it under ReduceAll.
        foreach (var track in _pieces)
        {
            track.Lead += track.Group.Delay - track.Group.Mirror._delay;
            track.Delay = -track.Lead;
        }

        var last = _pieces.MaxBy(track => Left(track, track.Lead))!;
        var mirror = last.Group.Mirror;
        Clock = Presto.CreateTimer(new()
        {
            Duration = mirror.IterationDuration,
            Delay = last.Delay,
            Loop = mirror.Loop,
            LoopDelay = mirror._loopDelay,
            Alternate = mirror._alternate,
            Reversed = mirror._reversed,
            PlaybackRate = mirror._speed,
            OnBegin = parameters.OnBegin,
            Autoplay = false,
            HostLifetime = parameters.HostLifetime,
        });
        foreach (var track in _pieces)
            track.Lead -= Clock.CurrentTime;
        // The clock calls nothing during its delay, which is the last piece's. After it, so the two are in step.
        _follow = new Timer(new() { OnUpdate = _ => Follow(), Priority = TimerParams.DefaultPriority + 1, HostLifetime = ThreadChoice.Own }, null, 0);
    }

    public override Timer Clock { get; }

    public override bool Running => _held != 0;

    public override bool Underway => _pieces.Exists(track => PositionOf(track) > 0);

    /// <summary>
    /// Why <see cref="AnimationThread.PreferCompositor"/> plays <paramref name="properties"/> of <paramref name="pieces"/> on the UI thread:
    /// a brush the codec cannot decode. Null when the render thread can play them.
    /// </summary>
    public static string? FallbackReason(IReadOnlyList<object> pieces, OrderedDictionary<string, TweenValue> properties)
    {
        var codec = Presto.Codecs[typeof(IBrush)];
        foreach (var (name, value) in properties)
        {
            if (CompositorProperty.KindOf(name) != CompositorTrackKind.Foreground)
                continue;
            if (!CompositorCompiler.Decodes(value.Raw, codec) || pieces.Any(piece => !CompositorCompiler.Decodes(((GlyphPiece)piece).Foreground, codec)))
                return name;
        }
        return null;
    }

    /// <summary>
    /// Whether an animation of <paramref name="members"/> of the pieces among <paramref name="targets"/> has to play on the UI thread with one it combines with:
    /// one that plays there, or one on the render thread that moves another member of a composition property it would take over, such as <c>Y</c> beside <c>X</c>, and leave standing midway.
    /// </summary>
    public static bool JoinsUIThread(IReadOnlyList<object> targets, ICollection<string> members)
    {
        if (!targets.Any(static target => target is GlyphPiece))
            return false;
        HashSet<object>? set = null;
        var combined = members.Select(CompositorProperty.KindOf).OfType<CompositorTrackKind>().Select(Combined).ToHashSet();
        if (AnyTween(Engine.Current, tween => combined.Contains(Combined(CompositorProperty.KindOf(tween.Property)!.Value)) && (set ??= [.. targets]).Contains(tween.Target)))
            return true;

        var transforms = Transforms(members);
        var covered = transforms.Sum(static shorthand => 1 << (int)shorthand);
        var taken = transforms.Select(GlyphPiece.SlotOf).ToHashSet();
        foreach (var target in targets)
        {
            foreach (var slot in GlyphPiece.Slots)
            {
                if (!combined.Contains(Combined(slot)) || (target as GlyphPiece)?.HolderOf(slot) is not { Tracks: { Clock.Completed: false } tracks } track)
                    continue;
                if (track.OnUIThread || (taken.Contains(slot) && tracks.Moves(slot, covered)))
                    return true;
            }
        }
        return false;
    }

    public override void Start()
    {
        if (!_started)
            Take();
        _started = true;
        _waiting = !_pieces.Exists(track => track.Piece.Visual is not null);
        if (_waiting)
            return;
        _owner.Revive();
        Place(playing: true);
        Clock.Resume();
    }

    public override void Pause()
    {
        _waiting = false;
        if (Clock.Paused)
            return;
        Clock.Pause();
        Place(playing: false);
    }

    public override void Resume()
    {
        if (!Clock.Paused)
            return;
        if (!_started || Running)
            Start();
    }

    /// <remarks>Every piece moves by itself, as the targets of an animation of visuals do, and the clock follows the one that finishes last from there.</remarks>
    public override void Move(Action<Timer> move)
    {
        var playing = !Clock.Paused;
        Clock.Pause();
        var last = _pieces[0];
        var (lastAt, lastLeft) = (0d, double.NegativeInfinity);
        foreach (var track in _pieces)
        {
            var mirror = track.Group.Mirror;
            var at = PositionOf(track);
            mirror._reversed = track.Group.Reversed;
            mirror.Seek(at, muteCallbacks: true);
            // A restart rewinds through the delay, which the mirror has from the last of its pieces.
            var delay = mirror._delay;
            mirror._delay = track.Delay;
            move(mirror);
            mirror._delay = delay;
            track.Lead = mirror.CurrentTime;
            if (Left(track, track.Lead) <= lastLeft)
                continue;
            (last, lastAt, lastLeft) = (track, at, Left(track, track.Lead));
        }

        // Moved from where that piece was, so it fires the callbacks the piece's own mirror would.
        Clock._reversed = last.Group.Reversed;
        Clock._delay = last.Delay;
        Clock.IterationDuration = last.Group.Mirror.IterationDuration;
        Clock.UpdateDuration();
        Clock.Seek(lastAt, muteCallbacks: true);
        move(Clock);
        foreach (var track in _pieces)
            track.Lead -= Clock.CurrentTime;
        foreach (var group in _groups)
            group.Compile();

        playing &= !Clock.Completed;
        if (Running)
            Place(playing);
        if (playing)
            Clock.Resume();
    }

    public override void Cancel()
    {
        _waiting = false;
        foreach (var track in _pieces)
        {
            foreach (var slot in _slots)
            {
                if (track.Piece.HolderOf(slot) == track)
                    LetGo(track, slot);
            }
        }
        Clock.Cancel();
        _follow.Cancel();
    }

    public override void Revert()
    {
        foreach (var track in _pieces)
        {
            foreach (var slot in _slots)
            {
                if (track.Piece.HolderOf(slot) == track)
                    LetGo(track, slot);
                if (_started && (track.Lost & (1 << (int)slot)) == 0 && track.Piece.HolderOf(slot) == null)
                    track.Piece.Rest(track, slot);
            }
            track.Lost = -1;
        }
        Clock.Seek(0, muteCallbacks: true).Cancel();
        Clock._released = true;
        _follow.Cancel();
        _waiting = false;
    }

    public override void OnComplete(Timer finished) => _owner.OnTargetComplete(finished);

    /// <summary>The copy of <paramref name="track"/>'s piece where the render thread draws it.</summary>
    public GlyphPiece Read(GlyphTrack track) => track.Group.At(PositionOf(track));

    /// <summary>What <paramref name="track"/> plays of <paramref name="kind"/>, or null when its piece stands still.</summary>
    public PlayedTrack? Played(GlyphTrack track, CompositorTrackKind kind) =>
        _batch is { } batch && !track.OnUIThread ? new(Array.Find(track.Group.Tracks, shared => shared.Kind == kind)!, batch, DelayOf(track)) : null;

    /// <summary>Gives <paramref name="slot"/> of a piece to whoever takes it over, leaving it where it stands; without a slot left anywhere the animation is over.</summary>
    public void Release(GlyphTrack track, CompositorTrackKind slot)
    {
        LetGo(track, slot);
        track.Lost |= 1 << (int)slot;
        if (!_owner.Running)
            _owner.Cancel();
    }

    /// <summary>Whether it moves a transform member of <paramref name="slot"/> that is not among <paramref name="others"/>, which are bits.</summary>
    public bool Moves(CompositorTrackKind slot, int others)
    {
        foreach (var shorthand in _transforms)
        {
            if (GlyphPiece.SlotOf(shorthand) == slot && (others & (1 << (int)shorthand)) == 0)
                return true;
        }
        return false;
    }

    /// <summary>Has the UI thread draw the piece of <paramref name="track"/> from where it is now on, whole, so that it keeps step with an animation there.</summary>
    public void MoveToUIThread(GlyphTrack track)
    {
        if (track.OnUIThread)
            return;
        track.OnUIThread = true;
        foreach (var slot in _slots)
            Place(track, slot);
    }

    /// <summary>The control of <paramref name="track"/>'s piece has given it a visual.</summary>
    public void Shown(GlyphTrack track, CompositorTrackKind slot)
    {
        if (_waiting)
            Start();
        else
            Place(track, slot);
    }

    /// <summary>The control of some of the pieces has dropped their visuals. With none left to show, a loop stops its clock, which would otherwise keep them all alive.</summary>
    public void Hidden()
    {
        if (Clock.Paused || !double.IsPositiveInfinity(Clock.IterationCount) || _pieces.Exists(track => track.Piece.Visual is not null))
            return;
        Clock.Pause();
        _waiting = true;
    }

    private static double Left(GlyphTrack track, double position) => track.Group.Mirror.Duration - position;

    // A piece ahead of the clock may have finished, and all have with it, even where rounding leaves the clock of an instant run at 0.
    private double PositionOf(GlyphTrack track) =>
        Clock.Completed ? track.Group.Mirror.Duration : Math.Min(Clock.CurrentTime + track.Lead, track.Group.Mirror.Duration);

    // Counted from the commit that started the tracks, whatever the clock has ticked since.
    private TimeSpan DelayOf(GlyphTrack track) =>
        TimeSpan.FromMilliseconds(-Math.Min(_startedAt + track.Lead, track.Group.Mirror.Duration) * CompositorCompiler.WallClock(Clock));

    /// <summary>The same for slots whose animations combine, as those of every transform member do.</summary>
    public static CompositorTrackKind Combined(CompositorTrackKind slot) =>
        slot is CompositorTrackKind.Opacity or CompositorTrackKind.Foreground ? slot : CompositorTrackKind.Translation;

    private static List<TransformShorthand> Transforms(IEnumerable<string> members) => [.. members.Select(TransformShorthands.Parse).OfType<TransformShorthand>()];

    private static bool AnyTween(Clock parent, Predicate<Tween> matches)
    {
        for (var child = parent._head; child != null; child = child._next)
        {
            if (child.Completed || child.Canceled)
                continue;
            if (child._head != null && AnyTween(child, matches))
                return true;
            for (var tween = child._headTween; tween != null; tween = tween._next)
            {
                if (tween is { Target: GlyphPiece, _isOverridden: false } && matches(tween))
                    return true;
            }
        }
        return false;
    }

    private void Take()
    {
        foreach (var track in _pieces)
        {
            foreach (var slot in _slots)
            {
                track.Piece.Stop(slot);
                track.Piece.Hold(slot, track);
                _held++;
            }
        }

        // A tween that went on writing would take the property straight back.
        if (!AnyTween(Engine.Current, tween => ((GlyphPiece)tween.Target).HolderOf(GlyphPiece.SlotOf(CompositorProperty.KindOf(tween.Property)!.Value))?.Tracks == this))
            return;
        var pieces = _pieces.ConvertAll(track => (object)track.Piece);
        foreach (var member in GlyphPiece.Members)
        {
            if (_slots.Contains(GlyphPiece.SlotOf(CompositorProperty.KindOf(member)!.Value)))
                Composer.RemoveTargetsFromRenderable(pieces, Engine.Current, member);
        }
    }

    private void LetGo(GlyphTrack track, CompositorTrackKind slot)
    {
        track.Piece.Sync(slot);
        track.Piece.Hold(slot, null);
        track.Piece.Stand(slot);
        _held--;
    }

    private void Place(bool playing)
    {
        _playing = playing;
        _batch = null;
        foreach (var track in _pieces)
        {
            foreach (var slot in _slots)
                Place(track, slot);
        }
    }

    private void Place(GlyphTrack track, CompositorTrackKind slot)
    {
        if (track.Piece.Visual is not { } visual || track.Piece.HolderOf(slot) != track)
            return;
        if (!_playing || track.OnUIThread)
        {
            track.Piece.Sync(slot);
            track.Piece.Stand(slot);
            if (_playing)
                _follow.Resume();
            return;
        }
        Anchor(visual.Compositor);
        foreach (var shared in track.Group.Tracks)
        {
            if (GlyphPiece.SlotOf(shared.Kind) != slot)
                continue;
            if (slot is CompositorTrackKind.Skew or CompositorTrackKind.Foreground)
                track.Piece.Redraw();
            else
                shared.Start(visual, DelayOf(track));
            // The orientation carries the flat turn too.
            if (shared.Kind == CompositorTrackKind.Orientation)
                visual.RotationAngle = 0;
        }
    }

    private void Follow()
    {
        foreach (var track in _pieces)
        {
            if (!track.OnUIThread)
                continue;
            foreach (var slot in _slots)
            {
                if (track.Piece.HolderOf(slot) != track)
                    continue;
                track.Piece.Sync(slot);
                track.Piece.Apply(slot);
            }
        }
        if (Clock.Paused)
            _follow.Pause();
    }

    private void Anchor(AvaloniaCompositor compositor)
    {
        var batch = compositor.RequestCompositionBatchCommitAsync();
        if (batch == _batch)
            return;
        (_batch, _startedAt) = (batch, Clock.CurrentTime);
        CommitAnchor.AtNextCommit(compositor, Clock);
    }
}
