using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// A band of light laid over other content: a gradient of <see cref="Stops"/> filling <see cref="Data"/> or its own
/// rounded bounds, which <see cref="Position"/> moves across. With its default stops it is a white glint; with rainbow stops
/// and <see cref="SpreadMethod"/> set to repeat, it is a foil. A <see cref="ShaderEffect"/> replaces the band with a program, and
/// <see cref="Blend"/> combines it with the content beneath.
/// </summary>
/// <remarks>
/// Bind <see cref="Position"/> to a <see cref="MotionValue"/> with
/// <see cref="Follow.Bind(AvaloniaObject, AvaloniaProperty, MotionValue, FollowParams?)"/>, animate it by name, or set
/// <see cref="TiltOf"/> to have a tilted control move it. It takes the size it is given and no input.
/// </remarks>
public sealed class Shine : Control
{
    /// <summary>The colors across the band; null, the default, is a soft white glint.</summary>
    public static readonly StyledProperty<GradientStops?> StopsProperty =
        AvaloniaProperty.Register<Shine, GradientStops?>(nameof(Stops));

    /// <summary>What is drawn outside the band: its end colors by default, or the band repeated or mirrored.</summary>
    public static readonly StyledProperty<GradientSpreadMethod> SpreadMethodProperty =
        AvaloniaProperty.Register<Shine, GradientSpreadMethod>(nameof(SpreadMethod));

    /// <summary>The band's width as a share of the shine's extent along <see cref="Angle"/>; 0.4 by default.</summary>
    public static readonly StyledProperty<double> BandProperty =
        AvaloniaProperty.Register<Shine, double>(nameof(Band), .4);

    /// <summary>The direction the band moves in, in degrees clockwise from the right; 20 by default.</summary>
    public static readonly StyledProperty<double> AngleProperty =
        AvaloniaProperty.Register<Shine, double>(nameof(Angle), 20);

    /// <summary>Where the band is: 0 just outside the leading edge, 0.5, the default, in the center, 1 just outside the trailing edge.</summary>
    public static readonly StyledProperty<double> PositionProperty =
        AvaloniaProperty.Register<Shine, double>(nameof(Position), .5);

    /// <summary>The shape the shine fills, in its own coordinates; null, the default, fills its bounds.</summary>
    public static readonly StyledProperty<Geometry?> DataProperty =
        AvaloniaProperty.Register<Shine, Geometry?>(nameof(Data));

    /// <summary>The corners of the bounds the shine fills while <see cref="Data"/> is null.</summary>
    public static readonly StyledProperty<CornerRadius> CornerRadiusProperty =
        Border.CornerRadiusProperty.AddOwner<Shine>();

    /// <summary>A control with <see cref="Tilt"/> whose lean moves <see cref="Position"/>, its center standing for a flat control.</summary>
    public static readonly StyledProperty<Control?> TiltOfProperty =
        AvaloniaProperty.Register<Shine, Control?>(nameof(TiltOf));

    /// <summary>
    /// How much of the shine shows while <see cref="TiltOf"/> is flat, rising to all of it at full tilt: 0, the default, suits a
    /// glint and 1 a foil. Without <see cref="TiltOf"/> the shine always shows.
    /// </summary>
    public static readonly StyledProperty<double> RestOpacityProperty =
        AvaloniaProperty.Register<Shine, double>(nameof(RestOpacity), coerce: (_, value) => Math.Clamp(value, 0, 1));

    /// <summary>How the shine combines with what is under it; <see cref="Blend.Normal"/>, the default, is plain alpha, as is any blend on a renderer that cannot blend.</summary>
    public static readonly StyledProperty<Blend> BlendProperty =
        AvaloniaProperty.Register<Shine, Blend>(nameof(Blend));

    /// <summary>
    /// A <see cref="ShaderProgramKind.Shader"/> program drawn in place of the gradient band, its <c>p</c> in DIPs from the filled shape's
    /// top left. A declared <c>float position</c> is <see cref="Position"/>, <c>float2 tilt</c> the relative lean of <see cref="TiltOf"/>
    /// ((0, 0) without it) and <c>float2 size</c> the shine's size. Where shaders are unsupported the gradient band draws instead.
    /// </summary>
    public static readonly StyledProperty<ShaderEffect?> ShaderEffectProperty =
        AvaloniaProperty.Register<Shine, ShaderEffect?>(nameof(ShaderEffect), coerce: ShaderCanvas.CoerceShaderEffect);

    private readonly LinearGradientBrush _brush = new();
    private Control? _followed;

    static Shine()
    {
        IsHitTestVisibleProperty.OverrideDefaultValue<Shine>(false);
        AffectsRender<Shine>(StopsProperty, SpreadMethodProperty, DataProperty, CornerRadiusProperty, BlendProperty, ShaderEffectProperty);
    }

    /// <summary>Creates a glint at rest in the center.</summary>
    public Shine() => _brush.GradientStops = Glint();

    /// <inheritdoc cref="StopsProperty"/>
    public GradientStops? Stops
    {
        get => GetValue(StopsProperty);
        set => SetValue(StopsProperty, value);
    }

    /// <inheritdoc cref="SpreadMethodProperty"/>
    public GradientSpreadMethod SpreadMethod
    {
        get => GetValue(SpreadMethodProperty);
        set => SetValue(SpreadMethodProperty, value);
    }

    /// <inheritdoc cref="BandProperty"/>
    public double Band
    {
        get => GetValue(BandProperty);
        set => SetValue(BandProperty, value);
    }

    /// <inheritdoc cref="AngleProperty"/>
    public double Angle
    {
        get => GetValue(AngleProperty);
        set => SetValue(AngleProperty, value);
    }

    /// <inheritdoc cref="PositionProperty"/>
    public double Position
    {
        get => GetValue(PositionProperty);
        set => SetValue(PositionProperty, value);
    }

    /// <inheritdoc cref="DataProperty"/>
    public Geometry? Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    /// <inheritdoc cref="CornerRadiusProperty"/>
    public CornerRadius CornerRadius
    {
        get => GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    /// <inheritdoc cref="TiltOfProperty"/>
    public Control? TiltOf
    {
        get => GetValue(TiltOfProperty);
        set => SetValue(TiltOfProperty, value);
    }

    /// <inheritdoc cref="RestOpacityProperty"/>
    public double RestOpacity
    {
        get => GetValue(RestOpacityProperty);
        set => SetValue(RestOpacityProperty, value);
    }

    /// <inheritdoc cref="BlendProperty"/>
    public Blend Blend
    {
        get => GetValue(BlendProperty);
        set => SetValue(BlendProperty, value);
    }

    /// <inheritdoc cref="ShaderEffectProperty"/>
    /// <exception cref="ArgumentException">Set to an effect whose program is not a <see cref="ShaderProgramKind.Shader"/>.</exception>
    public ShaderEffect? ShaderEffect
    {
        get => GetValue(ShaderEffectProperty);
        set => SetValue(ShaderEffectProperty, value);
    }

    private bool DrawsCustom => Blend != Blend.Normal || ShaderEffect is not null;

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        var shape = new RoundedRect(new Rect(Bounds.Size), CornerRadius);
        if (DrawsCustom)
        {
            if (Snapshot(shape) is { } operation)
                context.Custom(operation);
        }
        else if (Data is { } data)
        {
            context.DrawGeometry(_brush, null, data);
        }
        else
        {
            context.DrawRectangle(_brush, null, shape);
        }
    }

    /// <summary>What the render thread draws, or null for a <see cref="Data"/> with no figures.</summary>
    internal ShineDrawOperation? Snapshot(RoundedRect shape)
    {
        var data = Data;
        // A Geometry builds its platform geometry on first use and only on the UI thread, so it is built here.
        var outline = data is null ? null : PlatformImpl(data);
        if (data is not null && outline is null)
            return null;
        // What DrawGeometry redraws; Geometry.Bounds leaves out curves without a stroke.
        var bounds = data?.GetRenderBounds(null!) ?? shape.Rect;
        return new ShineDrawOperation(_brush.ToImmutable(), outline, bounds, shape, Blend, ShaderEffect?.Program,
            ShaderEffect is { } effect ? UniformsOf(effect) : default);
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_PlatformImpl")]
    private static extern IGeometryImpl? PlatformImpl(Geometry geometry);

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PositionProperty || change.Property == BandProperty || change.Property == BoundsProperty)
            Place();
        else if (change.Property == AngleProperty || change.Property == RestOpacityProperty)
            Lean();
        else if (change.Property == StopsProperty)
            _brush.GradientStops = Stops ?? Glint();
        else if (change.Property == SpreadMethodProperty)
            _brush.SpreadMethod = SpreadMethod;
        else if (change.Property == TiltOfProperty && VisualRoot != null)
            Listen(TiltOf);
        else if (change.Property == ShaderEffectProperty && VisualRoot != null)
            FilteredImage.Resubscribe(change.OldValue as ShaderEffect, change.NewValue as ShaderEffect, OnShaderChanged);
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Listen(TiltOf);
        FilteredImage.Resubscribe(null, ShaderEffect, OnShaderChanged);
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Listen(null);
        FilteredImage.Resubscribe(ShaderEffect, null, OnShaderChanged);
    }

    private void OnShaderChanged(ShaderEffect effect) => InvalidateVisual();

    // The custom drawing holds a snapshot of the brush, where the default drawing sees the brush change in place.
    private void Redraw()
    {
        if (DrawsCustom)
            InvalidateVisual();
    }

    private ImmutableArray<float> UniformsOf(ShaderEffect effect)
    {
        var tilt = _followed is null ? default : Tilt.RelativeLeanOf(_followed);
        return effect.SnapshotWith(("position", ShaderUniformType.Float, (float)Position, 0),
            ("tilt", ShaderUniformType.Float2, (float)tilt.X, (float)tilt.Y),
            ("size", ShaderUniformType.Float2, (float)Bounds.Width, (float)Bounds.Height));
    }

    private static GradientStops Glint() =>
    [
        new GradientStop(Color.FromArgb(0, 255, 255, 255), 0),
        new GradientStop(Color.FromArgb(0x30, 255, 255, 255), .3),
        new GradientStop(Color.FromArgb(0x90, 255, 255, 255), .5),
        new GradientStop(Color.FromArgb(0x30, 255, 255, 255), .7),
        new GradientStop(Color.FromArgb(0, 255, 255, 255), 1),
    ];

    private void Listen(Control? control)
    {
        if (_followed != null)
            Tilt.Unlisten(_followed, Lean);
        _followed = control;
        if (control != null)
            Tilt.Listen(control, Lean);
        Lean();
    }

    private void Lean()
    {
        if (_followed is null)
        {
            _brush.Opacity = 1;
            Place();
            return;
        }
        var lean = Tilt.RelativeLeanOf(_followed);
        _brush.Opacity = RestOpacity + ((1 - RestOpacity) * Math.Min(1, lean.Length));
        var along = Math.Clamp(Vector.Dot(lean, Direction), -1, 1);
        // Full tilt rests the band's center on the edge, half of it still showing.
        SetCurrentValue(PositionProperty, .5 + (along / (2 * (1 + Math.Max(0, Band)))));
        Place();
    }

    private Vector Direction => new(Math.Cos(Angle * Math.PI / 180), Math.Sin(Angle * Math.PI / 180));

    private void Place()
    {
        var size = Bounds.Size;
        var direction = Direction;
        var extent = Math.Abs(size.Width * direction.X) + Math.Abs(size.Height * direction.Y);
        var band = extent * Math.Max(0, Band);
        var center = new Point(size.Width / 2, size.Height / 2) + (direction * ((Position - .5) * (extent + band)));

        _brush.StartPoint = new RelativePoint(center - (direction * band / 2), RelativeUnit.Absolute);
        _brush.EndPoint = new RelativePoint(center + (direction * band / 2), RelativeUnit.Absolute);
        Redraw();
    }
}
