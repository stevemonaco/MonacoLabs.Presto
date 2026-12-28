using Avalonia;
using Avalonia.Media;
using MonacoLabs.Presto.Core;
using MonacoLabs.Presto.Effects;
using MonacoLabs.Presto.Targets;
using MonacoLabs.Presto.Transforms;
using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto.Compositor;

/// <summary>
/// The transform, opacity, scrim and brushes a compiled animation's mirror writes to instead of the control,
/// seeded from where the control stands so a relative or inherited value starts where the UI thread would have started it.
/// </summary>
internal sealed class CompositorScratch : IMemberTarget
{
    // Named as the control's own tweens are, so a mirror can change targets.
    private static readonly Dictionary<string, IPropertyAccessor> s_members = new()
    {
        [nameof(X)] = ObjectTargetAdapter.MemberAccessor.Of<CompositorScratch, double>(scratch => scratch.X, (scratch, value) => scratch.X = value),
        [nameof(Y)] = ObjectTargetAdapter.MemberAccessor.Of<CompositorScratch, double>(scratch => scratch.Y, (scratch, value) => scratch.Y = value),
        [nameof(Rotate)] = new AngleAccessor(),
        [nameof(Scale)] = ObjectTargetAdapter.MemberAccessor.Of<CompositorScratch, double>(scratch => scratch.Scale, (scratch, value) => scratch.Scale = value),
        [nameof(ScaleX)] = ObjectTargetAdapter.MemberAccessor.Of<CompositorScratch, double>(scratch => scratch.ScaleX, (scratch, value) => scratch.ScaleX = value),
        [nameof(ScaleY)] = ObjectTargetAdapter.MemberAccessor.Of<CompositorScratch, double>(scratch => scratch.ScaleY, (scratch, value) => scratch.ScaleY = value),
        ["Visual.Opacity"] = ObjectTargetAdapter.MemberAccessor.Of<CompositorScratch, double>(scratch => scratch.Opacity, (scratch, value) => scratch.Opacity = value),
        [nameof(Scrim)] = ObjectTargetAdapter.MemberAccessor.Of<CompositorScratch, double>(scratch => scratch.Scrim, (scratch, value) => scratch.Scrim = value),
    };

    private Dictionary<string, IPropertyAccessor>? _members;

    public double X { get; set; }

    public double Y { get; set; }

    /// <summary>Always in degrees, whatever unit the value carried, since a plain double accessor would write <c>"1turn"</c> as the number 1.</summary>
    public double Rotate { get; set; }

    public double Scale { get; set; }

    public double ScaleX { get; set; }

    public double ScaleY { get; set; }

    public double Opacity { get; set; }

    public double Scrim { get; set; }

    internal (double X, double Y, double Rotate, double Scale, double ScaleX, double ScaleY, double Opacity, double Scrim) Key
    {
        get => (X, Y, Rotate, Scale, ScaleX, ScaleY, Opacity, Scrim);
        set => (X, Y, Rotate, Scale, ScaleX, ScaleY, Opacity, Scrim) = value;
    }

    IReadOnlyDictionary<string, IPropertyAccessor> IMemberTarget.Members => _members ?? s_members;

    /// <summary>
    /// Adds a member mirroring <paramref name="property"/> of <paramref name="visual"/>, named as the target adapter encodes it,
    /// seeded as <see cref="Seed(Visual)"/> seeds the transform and tweened through the registered brush codec, as the UI thread tweens it.
    /// </summary>
    internal BrushSlot AddBrush(Visual visual, AvaloniaProperty property)
    {
        var channel = AvaloniaObjectTargetAdapter.Encode(property);
        _members ??= new(s_members);
        if (_members.TryGetValue(channel, out var existing))
            return (BrushSlot)existing;
        var slot = new BrushSlot(property, StartOf(visual, property));
        _members[channel] = slot;
        return slot;
    }

    /// <summary>The slot mirroring <paramref name="property"/>.</summary>
    internal BrushSlot Brush(AvaloniaProperty property) => (BrushSlot)_members![AvaloniaObjectTargetAdapter.Encode(property)];

    internal IEnumerable<BrushSlot> Brushes => _members?.Values.OfType<BrushSlot>() ?? [];

    /// <remarks>A property another compositor animation drives starts from where that animation's mirror stands, as upstream reads a running WAAPI animation's computed style.</remarks>
    public static CompositorScratch Seed(Visual visual)
    {
        var scratch = new CompositorScratch
        {
            X = RenderTransformComposer.Get(visual, TransformShorthand.X),
            Y = RenderTransformComposer.Get(visual, TransformShorthand.Y),
            Rotate = RenderTransformComposer.Get(visual, TransformShorthand.Rotate),
            Scale = RenderTransformComposer.Get(visual, TransformShorthand.Scale),
            ScaleX = RenderTransformComposer.Get(visual, TransformShorthand.ScaleX),
            ScaleY = RenderTransformComposer.Get(visual, TransformShorthand.ScaleY),
            Opacity = visual.Opacity,
            Scrim = DrawnScrim(visual),
        };
        if (Held(visual, CompositorTrackKind.Translation) is { } translation)
            (scratch.X, scratch.Y) = (translation.X, translation.Y);
        if (Held(visual, CompositorTrackKind.Scale) is { } scale)
            (scratch.Scale, scratch.ScaleX, scratch.ScaleY) = (scale.Scale, scale.ScaleX, scale.ScaleY);
        if (Held(visual, CompositorTrackKind.RotationAngle) is { } rotation)
            scratch.Rotate = rotation.Rotate;
        if (Held(visual, CompositorTrackKind.Opacity) is { } opacity)
            scratch.Opacity = opacity.Opacity;
        return scratch;
    }

    /// <summary>The same, with the brushes among <paramref name="properties"/> added.</summary>
    public static CompositorScratch Seed(Visual visual, IEnumerable<string> properties)
    {
        var scratch = Seed(visual);
        foreach (var name in properties)
        {
            if (CompositorProperty.Resolve(name, visual) is { Brush: { } brush })
                scratch.AddBrush(visual, brush);
        }
        return scratch;
    }

    /// <summary>
    /// Runs <paramref name="revert"/>, which takes the compositor animation off <paramref name="visual"/>, and stands the
    /// visual's own properties where this mirror was, so a UI-thread animation starts from there. With
    /// <paramref name="onCompositor"/> its composition properties stand there instead, where the next compositor animation seeds from.
    /// </summary>
    /// <returns>The set values, to revert later, or null when the visual already stands there.</returns>
    internal IRevertible? HandOver(Visual visual, Action revert, bool onCompositor = false)
    {
        // Read before the revert, which winds the mirror back to its start.
        var stood = Key;
        var stand = new AnimationParams { HostLifetime = ThreadChoice.Own, ImmediateRender = true };
        // Snapshotted, since the codec reuses the mirror's brush.
        var brushes = Brushes.Select(slot => (slot.Property, Drawn: slot.Value, Stood: slot.Value?.ToImmutable())).ToArray();
        revert();
        foreach (var (property, drawn, brush) in brushes)
        {
            // Another animation may hold the brush, and goes on with it.
            if (brush != null && StartOf(visual, property) != drawn)
                stand.Properties[AvaloniaObjectTargetAdapter.Encode(property)] = At(TweenValue.Of(brush));
        }

        var own = Seed(visual).Key;
        Stand(nameof(X), stood.X, own.X);
        Stand(nameof(Y), stood.Y, own.Y);
        Stand(nameof(Rotate), stood.Rotate, own.Rotate);
        Stand(nameof(Scale), stood.Scale, own.Scale);
        Stand(nameof(ScaleX), stood.ScaleX, own.ScaleX);
        Stand(nameof(ScaleY), stood.ScaleY, own.ScaleY);
        Stand(nameof(Opacity), stood.Opacity, own.Opacity);
        Stand(nameof(Scrim), stood.Scrim, own.Scrim);
        if (stand.Properties.Count == 0)
            return null;
        return onCompositor ? PrestoAvalonia.RunOnCompositor(visual, stand with { Duration = 0 }) : Presto.Set(visual, stand);

        void Stand(string property, double at, double from)
        {
            if (at != from)
                stand.Properties[property] = At(at);
        }

        // A track lasts at least 1 ms, so it needs the value at both ends.
        TweenValue At(TweenValue value) => onCompositor ? TweenValue.FromTo(value, value) : value;
    }

    /// <summary>The brush the mirror driving <paramref name="property"/> of <paramref name="visual"/> stands on, or null when no compositor animation drives it.</summary>
    internal static IBrush? Mirrored(Visual visual, AvaloniaProperty property) =>
        Held(visual, CompositorTrackKind.Brush, property)?.Brush(property).Value;

    /// <summary>Where the scrim of <paramref name="visual"/> is drawn: where the mirror of the compositor animation playing it stands, or else where the UI thread has it.</summary>
    internal static double DrawnScrim(Visual visual) =>
        Math.Clamp(Held(visual, CompositorTrackKind.Scrim)?.Scrim ?? ScrimComposer.Get(visual), 0, 1);

    /// <summary>The brush a compositor animation of <paramref name="property"/> on <paramref name="visual"/> would start from.</summary>
    internal static IBrush? StartOf(Visual visual, AvaloniaProperty property) => Mirrored(visual, property) ?? (IBrush?)visual.GetValue(property);

    internal static CompositorScratch? Held(Visual visual, CompositorTrackKind kind, AvaloniaProperty? brush = null) =>
        (CompositorRegistry.Holder(visual, kind, brush) as CompositorAnimation)?.ScratchOf(visual);

    /// <summary>The tween that is moving <paramref name="property"/> in the mirror of the compositor animation driving it on <paramref name="visual"/>, or null when none is.</summary>
    internal static Tween? Moving(Visual visual, CompositorProperty property) =>
        Held(visual, property.Kind, property.Brush) is { } scratch
            ? Composer.MovingSibling(Composer.GetTweenSiblings(scratch, property.Channel, Engine.Current))
            : null;

    /// <summary>
    /// One brush property's mirror: the tween whose numbers it last rendered, encoded by the brush codec only when
    /// <see cref="Value"/> is read, since the render thread draws the brush and sampling reads <see cref="Rendered"/>.
    /// </summary>
    internal sealed class BrushSlot(AvaloniaProperty property, IBrush? seed) : IPropertyAccessor
    {
        private IBrush? _value = seed;
        private double _number;
        private bool _stale;

        public AvaloniaProperty Property => property;

        public IBrush? Value
        {
            get
            {
                if (_stale)
                {
                    _value = (IBrush?)Codec.Encode(_number, Rendered!);
                    _stale = false;
                }
                return _value;
            }
        }

        public Tween? Rendered { get; private set; }

        public IValueCodec Codec { get; } = Presto.Codecs[typeof(IBrush)];

        public object? GetValue(object target) => Value;

        public void SetValue(object target, double number, Tween tween)
        {
            Rendered = tween;
            _number = number;
            _stale = true;
            // A keyframe rewind resets an ended tween's time without rendering, and the codec reads it to end on a solid brush.
            if (tween._currentTime >= tween._changeDuration)
                _ = Value;
        }

        public void Revert(object target, object? originalValue)
        {
            _value = (IBrush?)originalValue;
            _stale = false;
        }
    }

    private sealed class AngleAccessor : IPropertyAccessor
    {
        public IValueCodec? Codec => null;

        public object GetValue(object target) => TransformShorthands.ToTweenValue(TransformShorthand.Rotate, ((CompositorScratch)target).Rotate);

        public void SetValue(object target, double number, Tween tween) =>
            ((CompositorScratch)target).Rotate = TransformShorthands.ToDegrees(number, tween._unit);

        public void Revert(object target, object? originalValue) =>
            ((CompositorScratch)target).Rotate =
                originalValue is string degrees && ValueParser.TryParseUnit(degrees, out var number, out _) ? number : 0;
    }
}
