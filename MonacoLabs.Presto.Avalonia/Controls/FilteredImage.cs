using Avalonia;
using Avalonia.Media;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Rendering;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// An <see cref="Avalonia.Controls.Image"/> with animatable CSS-style color filters such as <see cref="PrestoImageBase.Grayscale"/>
/// and <see cref="PrestoImageBase.HueRotate"/>, which can swap its source through an <see cref="ImageTransition"/>.
/// </summary>
public sealed class FilteredImage : PrestoImageBase
{
    /// <summary>Defines the <see cref="SourceTransition"/> property.</summary>
    public static readonly StyledProperty<ImageTransition?> SourceTransitionProperty =
        AvaloniaProperty.Register<FilteredImage, ImageTransition?>(nameof(SourceTransition), coerce: static (_, t) => t?.Validated(nameof(SourceTransition)));

    /// <summary>Defines the <see cref="ShaderEffect"/> property.</summary>
    public static readonly StyledProperty<ShaderEffect?> ShaderEffectProperty =
        AvaloniaProperty.Register<FilteredImage, ShaderEffect?>(nameof(ShaderEffect), coerce: CoerceShaderEffect);

    /// <summary>
    /// How far the running transition has come, from 0 (the outgoing image) to 1 (only <see cref="PrestoImageBase.Source"/>).
    /// Internal: only <see cref="TransitionTo(IImage?, ImageTransition)"/> and <see cref="SourceTransition"/> animate it, and a revert returns it to its default of 1.
    /// </summary>
    internal static readonly StyledProperty<double> TransitionProgressProperty =
        AvaloniaProperty.Register<FilteredImage, double>(nameof(TransitionProgress), 1);

    private IImage? _incoming;
    private IImage? _outgoing;
    private Raster? _snapshot;
    private ImageTransition? _transition;
    private Animation? _animation;
    private bool _swapping;

    static FilteredImage() => AffectsRender<FilteredImage>(TransitionProgressProperty, ShaderEffectProperty);

    /// <summary>
    /// The transition played from the old image whenever <see cref="PrestoImageBase.Source"/> changes while attached, including
    /// through a binding; null, the default, snaps as <see cref="Avalonia.Controls.Image"/> does.
    /// </summary>
    /// <exception cref="ArgumentException">Set to a <see cref="ImageTransitionKind.Shader"/> transition without a transition program.</exception>
    public ImageTransition? SourceTransition
    {
        get => GetValue(SourceTransitionProperty);
        set => SetValue(SourceTransitionProperty, value);
    }

    /// <summary>
    /// A <see cref="ShaderProgramKind.ColorFilter"/> program that maps each pixel, or a <see cref="ShaderProgramKind.Shader"/> program whose
    /// alpha masks the image, applied after every other filter and effect; its <c>p</c> is in DIPs from the image's top left, and a
    /// declared <c>float2 size</c> is the drawn image's size. A <c>Shader</c> that declares <c>uniform shader content;</c> draws instead
    /// of the image and samples it, as the other filters and effects left it, through <c>content.eval(p)</c>, past its edges by
    /// <see cref="ShaderEffect.TileMode"/>. Null, the default, applies none.
    /// </summary>
    /// <exception cref="ArgumentException">Set to an effect whose program is a <see cref="ShaderProgramKind.Blender"/>.</exception>
    public ShaderEffect? ShaderEffect
    {
        get => GetValue(ShaderEffectProperty);
        set => SetValue(ShaderEffectProperty, value);
    }

    internal double TransitionProgress => GetValue(TransitionProgressProperty);

    internal IImage? Outgoing => _outgoing;

    /// <summary>
    /// Sets <see cref="PrestoImageBase.Source"/> to <paramref name="source"/> now and plays <paramref name="transition"/> from the
    /// previous image, or from what is on screen when a transition is already running. Reverting the animation snaps to
    /// <paramref name="source"/>; the same source with no transition running changes nothing and only runs the timing.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="transition"/> is a <see cref="ImageTransitionKind.Shader"/> transition without a transition program.</exception>
    public Animation TransitionTo(IImage? source, ImageTransition transition)
    {
        transition.Validated(nameof(transition));
        if (_transition is null && source == Source)
            return this.Animate(transition.Timing);

        var previous = Source;
        _swapping = true;
        try
        {
            Source = source;
        }
        finally
        {
            _swapping = false;
        }
        return Begin(previous, transition);
    }

    /// <inheritdoc cref="TransitionTo(IImage?, ImageTransition)"/>
    public Animation TransitionTo(IImage? source, ImageTransitionKind kind = ImageTransitionKind.Crossfade, AnimationBuilder? builder = null) =>
        TransitionTo(source, new ImageTransition { Kind = kind, Builder = builder });

    /// <inheritdoc cref="TransitionTo(IImage?, ImageTransition)"/>
    public Animation TransitionTo(IImage? source, ImageTransitionKind kind, Action<AnimationBuilder> build) =>
        TransitionTo(source, kind, Presto.Build(build));

    // Source has already changed, so a snapshot draws the composite from _incoming.
    private Animation Begin(IImage? previous, ImageTransition transition)
    {
        var snapshot = _transition is not null && Bounds.Width > 0 && Bounds.Height > 0 ? Snapshot() : null;
        var outgoing = snapshot?.Bitmap ?? previous;
        _animation?.Cancel();
        (_incoming, _outgoing, _snapshot, _transition) = (Source, outgoing, snapshot, transition);
        if (this.IsAttachedToVisualTree())
            Resubscribe(null, TransitionEffect, OnShaderChanged);
        var animation = this.Animate(transition.Timing.With(b => b.Property(TransitionProgressProperty, from: 0.0, to: 1.0)));
        _animation = animation;
        animation.WhenEnded(Release);
        return animation;
    }

    /// <inheritdoc/>
    protected override IImage? CurrentImage => _incoming;

    private protected override ImageEffect ImageEffect =>
        ShaderEffect is { } shader ? base.ImageEffect with { Shader = FilterElement.Program.Of(shader) } : base.ImageEffect;

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        if (_transition is not { } transition)
        {
            base.Render(context);
            return;
        }

        var p = TransitionProgress;
        var clamped = Math.Clamp(p, 0, 1);
        var incoming = ImageEffect;
        // A snapshot already shows the filters it was taken with.
        var outgoing = _snapshot is null ? incoming
            : new ImageEffect(ColorMatrix.Identity, 0, incoming.RippleScale, 1, 0, incoming.DissolveScale, incoming.DissolveSoftness, incoming.Seed);
        switch (transition.Kind)
        {
            case ImageTransitionKind.Dissolve:
                DrawOutgoing(context, outgoing);
                DrawIncoming(context, incoming with { Dissolve = 1 - clamped });
                break;
            case ImageTransitionKind.Wipe:
                DrawOutgoing(context, outgoing);
                DrawIncoming(context, incoming with { Wipe = clamped, WipeAngle = transition.Angle, WipeFeather = transition.Feather });
                break;
            case ImageTransitionKind.Pixelate:
                var blocks = Math.Max(1, 1 + (transition.PeakPixelate - 1) * (1 - Math.Abs(2 * p - 1)));
                if (p < 0.5)
                    DrawOutgoing(context, outgoing with { Pixelate = blocks });
                else
                    DrawIncoming(context, incoming with { Pixelate = blocks });
                break;
            case ImageTransitionKind.Shader:
                DrawShader(context, transition.Effect!, outgoing, incoming, clamped);
                break;
            default:
                if (transition.Kind == ImageTransitionKind.Ripple)
                {
                    var ripple = transition.PeakRipple * double.SinPi(p);
                    (outgoing, incoming) = (outgoing with { Ripple = ripple }, incoming with { Ripple = ripple });
                }
                DrawOutgoing(context, outgoing);
                using (context.PushOpacity(clamped))
                    DrawIncoming(context, incoming);
                break;
        }
    }

    // A snapshot is the size of the control, so it fills it rather than being placed by Stretch.
    private (Stretch Stretch, StretchDirection Direction) OutgoingStretch =>
        _snapshot is null ? (Stretch, StretchDirection) : (Stretch.Fill, StretchDirection.Both);

    private void DrawOutgoing(DrawingContext context, in ImageEffect effect)
    {
        if (_outgoing is null)
            return;
        var (stretch, direction) = OutgoingStretch;
        DrawImage(context, _outgoing, SourceRect(_outgoing), stretch, direction, effect, _snapshot);
    }

    private void DrawIncoming(DrawingContext context, in ImageEffect effect)
    {
        if (_incoming is { } source)
            DrawImage(context, source, SourceRect(source), Stretch, StretchDirection, effect);
    }

    // A source effect would need a child of its own inside each child, so the compiler leaves it out there.
    private void DrawShader(DrawingContext context, ShaderEffect effect, in ImageEffect outgoing, in ImageEffect incoming, double progress)
    {
        if (Bounds.Width <= 0 || Bounds.Height <= 0)
            return;
        (SourceChild, IDisposable?)? from = null, to = null;
        if (_outgoing is not null)
        {
            var (stretch, direction) = OutgoingStretch;
            from = ChildOf("from", _outgoing, SourceRect(_outgoing), stretch, direction, outgoing, _snapshot);
        }
        if (_incoming is { } source)
            to = ChildOf("to", source, SourceRect(source), Stretch, StretchDirection, incoming);
        var program = FilterElement.Program.Of(effect) with { Uniforms = effect.SnapshotWith(("progress", ShaderUniformType.Float, (float)progress, 0)) };
        var operation = new ImageTransitionDrawOperation(new Rect(Bounds.Size), program, from, to, progress);
        context.Custom(operation);
        // An offscreen context renders custom operations synchronously and never disposes them.
        if (operation.Rendered)
            operation.Dispose();
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SourceProperty && !_swapping)
        {
            if (SourceTransition is { } transition && change.OldValue is IImage previous && this.IsAttachedToVisualTree())
                Begin(previous, transition);
            else
                _incoming = Source;
        }
        else if (change.Property == ShaderEffectProperty && this.IsAttachedToVisualTree())
        {
            Resubscribe(change.OldValue as ShaderEffect, change.NewValue as ShaderEffect, OnShaderChanged);
        }
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Resubscribe(null, ShaderEffect, OnShaderChanged);
        Resubscribe(null, TransitionEffect, OnShaderChanged);
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _animation?.Complete();
        Resubscribe(ShaderEffect, null, OnShaderChanged);
    }

    private void OnShaderChanged(ShaderEffect effect) => InvalidateVisual();

    private static ShaderEffect? CoerceShaderEffect(AvaloniaObject host, ShaderEffect? effect) =>
        effect?.Program.Kind == ShaderProgramKind.Blender
            ? throw new ArgumentException("A ShaderEffect host takes a ColorFilter or a Shader program, not a Blender.", nameof(ShaderEffect))
            : effect;

    /// <summary>Moves <paramref name="handler"/> from <paramref name="old"/>'s <see cref="ShaderEffect.Changed"/> to <paramref name="new"/>'s, for each host of a shader effect.</summary>
    internal static void Resubscribe(ShaderEffect? old, ShaderEffect? @new, Action<ShaderEffect> handler)
    {
        if (old is not null)
            old.Changed -= handler;
        if (@new is not null)
            @new.Changed += handler;
    }

    private ShaderEffect? TransitionEffect => _transition is { Kind: ImageTransitionKind.Shader, Effect: { } effect } ? effect : null;

    private void Release()
    {
        var hadTransition = _transition is not null;
        Resubscribe(TransitionEffect, null, OnShaderChanged);
        _snapshot?.Dispose();
        (_outgoing, _snapshot, _transition, _animation) = (null, null, null, null);
        if (hadTransition)
            InvalidateVisual();
    }
}
