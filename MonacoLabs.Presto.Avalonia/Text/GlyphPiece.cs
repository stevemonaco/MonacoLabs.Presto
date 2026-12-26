using System.Numerics;
using Avalonia;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Transforms;

namespace MonacoLabs.Presto.Text;

/// <summary>One glyph, word or line of an <see cref="AnimatedText"/>, shown by a composition visual rather than a control.</summary>
/// <remarks>
/// A glyph is a shaped cluster: one character with its marks, or the several characters of a ligature. A piece animates by
/// name as a control does, through <c>X</c>, <c>Y</c>, <c>Scale</c>, <c>ScaleX</c>, <c>ScaleY</c>, <c>Rotate</c>, <c>RotateX</c>,
/// <c>RotateY</c>, <c>SkewX</c>, <c>SkewY</c>, <c>Opacity</c> and <c>Foreground</c>, and has no other members.
/// </remarks>
public sealed class GlyphPiece : IMemberTarget
{
    private static readonly Dictionary<string, IPropertyAccessor> s_members = new()
    {
        ["X"] = new TransformAccessor(TransformShorthand.X),
        ["Y"] = new TransformAccessor(TransformShorthand.Y),
        ["Scale"] = new TransformAccessor(TransformShorthand.Scale),
        ["ScaleX"] = new TransformAccessor(TransformShorthand.ScaleX),
        ["ScaleY"] = new TransformAccessor(TransformShorthand.ScaleY),
        ["Rotate"] = new TransformAccessor(TransformShorthand.Rotate),
        ["RotateX"] = new TransformAccessor(TransformShorthand.RotateX),
        ["RotateY"] = new TransformAccessor(TransformShorthand.RotateY),
        ["SkewX"] = new TransformAccessor(TransformShorthand.SkewX),
        ["SkewY"] = new TransformAccessor(TransformShorthand.SkewY),
        ["Opacity"] = new OpacityAccessor(),
        ["Foreground"] = new ForegroundAccessor(),
    };

    internal static CompositorTrackKind[] Slots { get; } = Enum.GetValues<CompositorTrackKind>();

    private readonly double[] _transforms = [.. RenderTransformComposer.Identities];
    private readonly GlyphPiece[] _parts; // the glyphs of a word or the words of a line
    private GlyphPiece? _parent;
    private double _opacity = 1;
    private IImmutableBrush? _foreground;
    private GlyphVisualHandler? _handler;
    private bool _queued;
    private GlyphTrack?[]? _holders; // the compositor animation of each slot

    internal GlyphPiece(AnimatedText owner, int index, int wordIndex, int lineIndex, int indexInLine, string text, Rect slot, GlyphPiece[] parts)
    {
        Owner = owner;
        Index = index;
        WordIndex = wordIndex;
        LineIndex = lineIndex;
        IndexInLine = indexInLine;
        Text = text;
        Slot = slot;
        _parts = parts;
        foreach (var part in parts)
            part._parent = this;
    }

    /// <summary>The position of the piece in its list, in reading order.</summary>
    public int Index { get; }

    /// <summary>The index of the word the piece belongs to; for a line, of its first word.</summary>
    public int WordIndex { get; }

    /// <summary>The index of the line the piece sits on.</summary>
    public int LineIndex { get; }

    /// <summary>The position of a glyph or word among its kind on its line; 0 for a line.</summary>
    public int IndexInLine { get; }

    /// <summary>The text the piece stands for, without a line's trailing whitespace.</summary>
    public string Text { get; }

    /// <summary>The layout box of the piece in the control's coordinates, which animating it does not move.</summary>
    public Rect Slot { get; }

    internal AnimatedText Owner { get; }

    /// <summary>What a glyph draws; null for a word or line.</summary>
    internal GlyphDrawing? Drawing { get; init; }

    /// <summary>The visual showing the piece; null while the control is outside the visual tree.</summary>
    internal CompositionContainerVisual? Visual { get; private set; }

    IReadOnlyDictionary<string, IPropertyAccessor> IMemberTarget.Members => s_members;

    /// <summary>Compares pieces by where their own members stand.</summary>
    internal static IEqualityComparer<GlyphPiece> StandAlike { get; } = new StandComparer();

    internal static IEnumerable<string> Members => s_members.Keys;

    /// <summary>The foreground where the UI thread last wrote or read it.</summary>
    internal IImmutableBrush? Foreground => _foreground ?? (_parent is { } parent ? parent.Foreground : Owner.Brush);

    /// <summary>Whether the piece is turned in 3D, which makes its flat turn part of its orientation.</summary>
    internal bool Turned => this[TransformShorthand.RotateX] != 0 || this[TransformShorthand.RotateY] != 0;

    /// <summary>Where the members of the piece put it, about its center.</summary>
    internal Matrix Transform
    {
        get
        {
            var turn = Matrix4x4.CreateFromQuaternion(Turn);
            return Matrix.CreateScale(Scale.X, Scale.Y) * new Matrix(turn.M11, turn.M12, turn.M21, turn.M22, 0, 0)
                * Matrix.CreateTranslation(this[TransformShorthand.X], this[TransformShorthand.Y]);
        }
    }

    // The 3D turn, then the flat one, as RenderTransformComposer orders them.
    private Quaternion Turn =>
        Quaternion.CreateFromAxisAngle(Vector3.UnitZ, Radians(TransformShorthand.Rotate))
        * Quaternion.CreateFromAxisAngle(Vector3.UnitY, Radians(TransformShorthand.RotateY))
        * Quaternion.CreateFromAxisAngle(Vector3.UnitX, Radians(TransformShorthand.RotateX));

    private Vector3D Scale =>
        new(this[TransformShorthand.Scale] * this[TransformShorthand.ScaleX], this[TransformShorthand.Scale] * this[TransformShorthand.ScaleY], 1);

    // The skews of the glyph, its word and its line, each about its own center.
    private Matrix Skew
    {
        get
        {
            var skew = Matrix.Identity;
            for (var piece = this; piece is not null; piece = piece._parent)
            {
                if (piece.OwnSkew is { X: 0, Y: 0 })
                    continue;
                skew *= piece.OwnSkew.Matrix;
            }
            return skew;
        }
    }

    private GlyphPlayback.PieceSkew OwnSkew => new(Slot.Center, this[TransformShorthand.SkewX], this[TransformShorthand.SkewY]);

    private double this[TransformShorthand shorthand]
    {
        get => _transforms[(int)shorthand];
        set
        {
            Claim(SlotOf(shorthand), shorthand);
            Put(shorthand, value);
        }
    }

    /// <summary>Shows the piece and those inside it through new visuals in <paramref name="parent"/>, where their members put them.</summary>
    internal void Show(CompositionContainerVisual parent)
    {
        Sync();
        _handler = Drawing is { } drawing ? new GlyphVisualHandler(drawing, Skew, Foreground) : null;
        Visual = _handler is null ? parent.Compositor.CreateContainerVisual() : parent.Compositor.CreateCustomVisual(_handler);
        // Ink overhangs the slots, and a composition visual clips to its size by default.
        Visual.ClipToBounds = false;
        Visual.CenterPoint = new Vector3D(Slot.Center.X, Slot.Center.Y, 0);
        Apply(CompositorTrackKind.Opacity);
        Apply(CompositorTrackKind.Translation);
        Apply(CompositorTrackKind.Scale);
        Apply(CompositorTrackKind.RotationAngle);
        parent.Children.Add(Visual);
        foreach (var part in _parts)
            part.Show(Visual);
        foreach (var slot in Slots)
        {
            if (HolderOf(slot) is { } track)
                track.Tracks.Shown(track, slot);
        }
    }

    /// <summary>Drops the visuals of the piece and those inside it, and adds the compositor animations that play on them to <paramref name="playing"/>.</summary>
    internal void Hide(HashSet<GlyphTracks> playing)
    {
        (Visual, _handler) = (null, null);
        foreach (var slot in Slots)
        {
            if (HolderOf(slot) is { } track)
                playing.Add(track.Tracks);
        }
        foreach (var part in _parts)
            part.Hide(playing);
    }

    /// <summary>The composition property <paramref name="kind"/> shares an owner under: the flat and the 3D turn are one.</summary>
    internal static CompositorTrackKind SlotOf(CompositorTrackKind kind) => kind == CompositorTrackKind.Orientation ? CompositorTrackKind.RotationAngle : kind;

    /// <summary>The compositor animation playing <paramref name="slot"/>, or null when the UI thread writes it.</summary>
    internal GlyphTrack? HolderOf(CompositorTrackKind slot) => _holders?[(int)slot];

    internal void Hold(CompositorTrackKind slot, GlyphTrack? track) => (_holders ??= new GlyphTrack?[Slots.Length])[(int)slot] = track;

    /// <summary>Reads where the render thread has the members of <paramref name="slot"/>, for the UI thread to go on from.</summary>
    internal void Sync(CompositorTrackKind slot)
    {
        if (slot == CompositorTrackKind.Foreground)
            _parent?.Sync(slot);
        if (HolderOf(slot) is not { } track)
            return;
        var drawn = track.Tracks.Read(track);
        for (var i = 0; i < _transforms.Length; i++)
        {
            if (SlotOf((TransformShorthand)i) == slot && !track.HasWritten((TransformShorthand)i))
                _transforms[i] = drawn._transforms[i];
        }
        if (slot == CompositorTrackKind.Opacity)
            _opacity = drawn._opacity;
        if (slot == CompositorTrackKind.Foreground)
            _foreground = drawn._foreground;
    }

    internal void Sync()
    {
        if (_holders is null && _parent?._holders is null && _parent?._parent?._holders is null)
            return;
        foreach (var slot in Slots)
            Sync(slot);
    }

    /// <summary>Writes the members of <paramref name="slot"/> where they stand, which also ends any track still on the visual.</summary>
    internal void Stand(CompositorTrackKind slot)
    {
        if (Visual is null)
            return;
        if (slot is CompositorTrackKind.Skew or CompositorTrackKind.Foreground)
        {
            Redraw();
            return;
        }
        CompositorTracks.Write(Visual, slot, Read(slot));
        if (slot == CompositorTrackKind.RotationAngle)
            CompositorTracks.Write(Visual, CompositorTrackKind.Orientation, Turned ? Read(CompositorTrackKind.Orientation) : [0, 0, 0, 1]);
    }

    /// <summary>Puts the members of <paramref name="slot"/> that <paramref name="track"/> still animates back to rest.</summary>
    internal void Rest(GlyphTrack track, CompositorTrackKind slot)
    {
        for (var tween = track.Group.Mirror._headTween; tween != null; tween = tween._next)
        {
            if (SlotOf(CompositorProperty.KindOf(tween.Property)!.Value) != slot || (TransformShorthands.Parse(tween.Property) is { } shorthand && track.HasWritten(shorthand)))
                continue;
            tween.Accessor.Revert(this, null);
        }
        Stand(slot);
    }

    /// <summary>A piece standing where this one does that nothing shows, for a compositor animation to sample.</summary>
    internal GlyphPiece Copy()
    {
        var copy = new GlyphPiece(Owner, Index, WordIndex, LineIndex, IndexInLine, Text, Slot, []) { _opacity = _opacity, _foreground = Foreground };
        _transforms.CopyTo(copy._transforms, 0);
        return copy;
    }

    /// <summary>The value of a track of <paramref name="kind"/> where the piece stands; a foreground is added to <paramref name="brushes"/> and gives its place there.</summary>
    internal double[] Read(CompositorTrackKind kind, List<IImmutableBrush?>? brushes = null)
    {
        switch (kind)
        {
            case CompositorTrackKind.Translation:
                return [this[TransformShorthand.X], this[TransformShorthand.Y], 0];
            case CompositorTrackKind.Scale:
                return [Scale.X, Scale.Y, 1];
            case CompositorTrackKind.RotationAngle:
                return [Turned ? 0 : Radians(TransformShorthand.Rotate)];
            case CompositorTrackKind.Orientation:
                return [Turn.X, Turn.Y, Turn.Z, Turn.W];
            case CompositorTrackKind.Skew:
                return [this[TransformShorthand.SkewX], this[TransformShorthand.SkewY]];
            case CompositorTrackKind.Foreground:
                brushes!.Add(_foreground);
                return [brushes.Count - 1];
            default:
                return [_opacity];
        }
    }

    /// <summary>Has the glyphs of the piece drawn again in this frame's message.</summary>
    internal void Redraw()
    {
        foreach (var part in _parts)
            part.Redraw();
        if (_handler is null || _queued)
            return;
        _queued = true;
        Owner.Redraw(this);
    }

    /// <summary>Adds how the queued glyph is drawn now to <paramref name="changes"/>.</summary>
    internal void AddTo(GlyphChanges changes)
    {
        _queued = false;
        if (_handler is { } handler)
            changes.Add(handler, Skew, Foreground, Playback());
    }

    /// <summary>
    /// Draws the piece and those inside it in the control's coordinates, each where its members put it, without the motion
    /// of the word or line around it.
    /// </summary>
    internal void Draw(DrawingContext context)
    {
        Sync();
        using (context.PushTransform(AboutCenter(Transform)))
            DrawStill(context);
    }

    /// <summary>Draws as <see cref="Draw"/> does, but leaves out the piece's own <see cref="Transform"/> and the <see cref="Sync()"/> before it.</summary>
    internal void DrawStill(DrawingContext context)
    {
        using (context.PushOpacity(_opacity))
        {
            if (Drawing is { } drawing)
            {
                using (context.PushTransform(Matrix.CreateTranslation(drawing.Origin) * Skew))
                    context.DrawGlyphRun(drawing.Map(Foreground), drawing.Glyphs);
            }
            foreach (var part in _parts)
                part.Draw(context);
        }
    }

    private GlyphPlayback? Playback()
    {
        // The nearest piece with a foreground of its own, still or playing.
        var colored = this;
        while (colored._parent is { } parent && colored._foreground is null && colored.Played(CompositorTrackKind.Foreground) is null)
            colored = parent;
        var foreground = colored.Played(CompositorTrackKind.Foreground);

        var plays = foreground is not null;
        for (var piece = this; piece is not null; piece = piece._parent)
            plays |= piece.Played(CompositorTrackKind.Skew) is not null;
        if (!plays)
            return null;

        var skews = new List<GlyphPlayback.PieceSkew>();
        for (var piece = this; piece is not null; piece = piece._parent)
            skews.Add(piece.OwnSkew with { Track = piece.Played(CompositorTrackKind.Skew) });
        return new([.. skews], Foreground, foreground);
    }

    private PlayedTrack? Played(CompositorTrackKind kind) => HolderOf(kind) is { } track ? track.Tracks.Played(track, kind) : null;

    internal static CompositorTrackKind SlotOf(TransformShorthand shorthand) => shorthand switch
    {
        TransformShorthand.X or TransformShorthand.Y => CompositorTrackKind.Translation,
        TransformShorthand.Scale or TransformShorthand.ScaleX or TransformShorthand.ScaleY => CompositorTrackKind.Scale,
        TransformShorthand.SkewX or TransformShorthand.SkewY => CompositorTrackKind.Skew,
        _ => CompositorTrackKind.RotationAngle,
    };

    /// <summary>Stops the compositor animation playing <paramref name="slot"/>, or only its <paramref name="member"/> when the UI thread draws it, leaving the piece where it is drawn.</summary>
    internal void Stop(CompositorTrackKind slot, TransformShorthand? member = null)
    {
        if (HolderOf(slot) is not { } track)
            return;
        if (track.OnUIThread && member is { } shorthand)
        {
            track.Written |= 1 << (int)shorthand;
            if (track.Tracks.Moves(slot, track.Written))
                return;
        }
        track.Tracks.Release(track, slot);
    }

    // Compositor animations of the piece that combine with the write go on on the UI thread, without the member written.
    private void Claim(CompositorTrackKind slot, TransformShorthand? member = null)
    {
        if (_holders is null)
            return;
        foreach (var other in Slots)
        {
            if (GlyphTracks.Combined(other) == GlyphTracks.Combined(slot) && HolderOf(other) is { } track)
                track.Tracks.MoveToUIThread(track);
        }
        Stop(slot, member);
    }

    private void Put(TransformShorthand shorthand, double value)
    {
        _transforms[(int)shorthand] = value;
        Apply(SlotOf(shorthand));
    }

    /// <summary>Writes the members of <paramref name="slot"/> where they stand, for a visual no track is on.</summary>
    internal void Apply(CompositorTrackKind slot)
    {
        if (Visual is null)
            return;
        switch (slot)
        {
            case CompositorTrackKind.Opacity:
                Visual.Opacity = (float)_opacity;
                break;
            case CompositorTrackKind.Translation:
                Visual.Translation = new Vector3D(this[TransformShorthand.X], this[TransformShorthand.Y], 0);
                break;
            case CompositorTrackKind.Scale:
                Visual.Scale = Scale;
                break;
            case CompositorTrackKind.Skew or CompositorTrackKind.Foreground:
                Redraw();
                break;
            default:
                // The compositor turns by the angle before the orientation, so beside a 3D turn the angle has to be part of the orientation.
                Visual.RotationAngle = Turned ? 0 : Radians(TransformShorthand.Rotate);
                Visual.Orientation = Turned ? Turn : Quaternion.Identity;
                break;
        }
    }

    private Matrix AboutCenter(Matrix matrix) => Matrix.CreateTranslation(-Slot.Center) * matrix * Matrix.CreateTranslation(Slot.Center);

    private float Radians(TransformShorthand shorthand) => (float)Matrix.ToRadians(this[shorthand]);

    private sealed class TransformAccessor(TransformShorthand shorthand) : IPropertyAccessor
    {
        public IValueCodec? Codec => null;

        public object GetValue(object target)
        {
            var piece = (GlyphPiece)target;
            piece.Sync(SlotOf(shorthand));
            return TransformShorthands.ToTweenValue(shorthand, piece[shorthand]);
        }

        public void SetValue(object target, double number, Tween tween) =>
            ((GlyphPiece)target)[shorthand] = TransformShorthands.FromTween(shorthand, number, tween);

        public void Revert(object target, object? originalValue)
        {
            var piece = (GlyphPiece)target;
            // A compositor animation that has taken the member over since keeps it.
            if (piece.HolderOf(SlotOf(shorthand)) is not { } track || track.HasWritten(shorthand))
                piece.Put(shorthand, RenderTransformComposer.Identity(shorthand));
        }
    }

    private sealed class OpacityAccessor : IPropertyAccessor
    {
        public IValueCodec? Codec => null;

        public object GetValue(object target)
        {
            var piece = (GlyphPiece)target;
            piece.Sync(CompositorTrackKind.Opacity);
            return piece._opacity;
        }

        public void SetValue(object target, double number, Tween tween)
        {
            ((GlyphPiece)target).Claim(CompositorTrackKind.Opacity);
            Put((GlyphPiece)target, Math.Clamp(number, 0, 1));
        }

        public void Revert(object target, object? originalValue)
        {
            if (((GlyphPiece)target).HolderOf(CompositorTrackKind.Opacity) is null)
                Put((GlyphPiece)target, 1);
        }

        private static void Put(GlyphPiece piece, double opacity)
        {
            piece._opacity = opacity;
            piece.Apply(CompositorTrackKind.Opacity);
        }
    }

    private sealed class ForegroundAccessor : IPropertyAccessor
    {
        public IValueCodec Codec => Presto.Codecs[typeof(IBrush)];

        public object? GetValue(object target)
        {
            var piece = (GlyphPiece)target;
            piece.Sync(CompositorTrackKind.Foreground);
            return piece.Foreground;
        }

        public void SetValue(object target, double number, Tween tween) => Set((GlyphPiece)target, AnimatedText.Immutable((IBrush?)Codec.Encode(number, tween)));

        public void Revert(object target, object? originalValue)
        {
            if (((GlyphPiece)target).HolderOf(CompositorTrackKind.Foreground) is null)
                Set((GlyphPiece)target, null);
        }

        private static void Set(GlyphPiece piece, IImmutableBrush? brush)
        {
            piece.Claim(CompositorTrackKind.Foreground);
            piece._foreground = brush;
            piece.Redraw();
        }
    }

    private sealed class StandComparer : IEqualityComparer<GlyphPiece>
    {
        public bool Equals(GlyphPiece? x, GlyphPiece? y) =>
            x!._transforms.AsSpan().SequenceEqual(y!._transforms) && x._opacity == y._opacity && Equals(x.Foreground, y.Foreground);

        public int GetHashCode(GlyphPiece piece)
        {
            var hash = new HashCode();
            foreach (var value in piece._transforms)
                hash.Add(value);
            hash.Add(piece._opacity);
            return hash.ToHashCode();
        }
    }
}
