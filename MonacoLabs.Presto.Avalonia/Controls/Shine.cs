using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// A band of light laid over other content: a gradient of <see cref="Stops"/> filling <see cref="Data"/> or its own
/// rounded bounds, which <see cref="Position"/> moves across. With its default stops it is a white glint; with rainbow stops
/// and <see cref="SpreadMethod"/> set to repeat, it is a foil.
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

    private readonly LinearGradientBrush _brush = new();
    private Control? _followed;

    static Shine()
    {
        IsHitTestVisibleProperty.OverrideDefaultValue<Shine>(false);
        AffectsRender<Shine>(DataProperty, CornerRadiusProperty);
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

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        if (Data is { } data) context.DrawGeometry(_brush, null, data);
        else context.DrawRectangle(_brush, null, new RoundedRect(new Rect(Bounds.Size), CornerRadius));
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PositionProperty || change.Property == BandProperty || change.Property == BoundsProperty) Place();
        else if (change.Property == AngleProperty || change.Property == RestOpacityProperty) Lean();
        else if (change.Property == StopsProperty) _brush.GradientStops = Stops ?? Glint();
        else if (change.Property == SpreadMethodProperty) _brush.SpreadMethod = SpreadMethod;
        else if (change.Property == TiltOfProperty && VisualRoot != null) Listen(TiltOf);
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Listen(TiltOf);
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Listen(null);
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
        if (_followed != null) Tilt.Unlisten(_followed, Lean);
        _followed = control;
        if (control != null) Tilt.Listen(control, Lean);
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
    }
}
