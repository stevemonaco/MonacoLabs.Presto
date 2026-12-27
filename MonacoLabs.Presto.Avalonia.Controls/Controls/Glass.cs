using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Shaders;

namespace MonacoLabs.Presto.Controls;

/// <summary>
/// A decorator whose background is the live content behind it, bent through a rounded slab of glass with a beveled edge. The child
/// is drawn on top, unbent. A <see cref="ShaderEffect"/> replaces the built-in look with a program of your own.
/// </summary>
/// <remarks>
/// Where shaders do not draw or the backdrop cannot be read, such as under an <c>Effect</c> or <c>OpacityMask</c>, the glass's own
/// included, it is a frosted panel: <see cref="Tint"/> over a blur of <see cref="Frost"/>. In a <see cref="GlassGroup"/> it flows into
/// the panels near it.
/// </remarks>
public sealed partial class Glass : Decorator
{
    // By hand, since a generated property's default has to be a constant.
    /// <summary>The color laid over the backdrop at its own alpha; a faint white by default. A stronger one keeps text legible over any backdrop.</summary>
    public static readonly StyledProperty<Color> TintProperty =
        AvaloniaProperty.Register<Glass, Color>(nameof(Tint), Color.FromArgb(0x30, 255, 255, 255));

    private static readonly AvaloniaProperty[] s_look;

    private readonly Control _marker = CreateMarker();
    private GlassGroup? _group;

    static Glass()
    {
        CornerRadiusProperty.OverrideDefaultValue<Glass>(new CornerRadius(20));
        s_look =
        [
            CornerRadiusProperty, ThicknessProperty, BevelProperty, DispersionProperty, FrostProperty, TintProperty, RimProperty,
            LightAngleProperty, ShaderEffectProperty,
        ];
        AffectsRender<Glass>(s_look);
    }

    /// <summary>Creates a pane of clear glass.</summary>
    public Glass() => VisualChildren.Add(_marker);

    /// <summary>The corners of the slab; 20 by default. The child is not clipped to them.</summary>
    [GeneratedStyledProperty(AddOwnerFrom = typeof(Border))]
    public partial CornerRadius CornerRadius { get; set; }

    /// <summary>How thick the slab is, in DIPs, which sets how far its edge bends light; 24 by default, and 0 bends nothing.</summary>
    [GeneratedStyledProperty(DefaultValue = 24d, ValidateMethodName = nameof(IsFinite), CoerceMethodName = nameof(NotNegative))]
    public partial double Thickness { get; set; }

    /// <summary>How far in from the edge the slab curves, in DIPs, at most to its middle; 16 by default. The rest is flat and bends nothing.</summary>
    [GeneratedStyledProperty(DefaultValue = 16d, ValidateMethodName = nameof(IsFinite), CoerceMethodName = nameof(NotNegative))]
    public partial double Bevel { get; set; }

    /// <summary>The color fringe where the edge bends light: the share, 0 to 1, by which red bends less and blue more; 0.1 by default.</summary>
    [GeneratedStyledProperty(DefaultValue = .1, ValidateMethodName = nameof(IsFinite), CoerceMethodName = nameof(Share))]
    public partial double Dispersion { get; set; }

    /// <summary>The radius of the blur over what is behind the glass, in DIPs; 2 by default.</summary>
    [GeneratedStyledProperty(DefaultValue = 2d, ValidateMethodName = nameof(IsFinite), CoerceMethodName = nameof(NotNegative))]
    public partial double Frost { get; set; }

    /// <inheritdoc cref="TintProperty"/>
    public Color Tint
    {
        get => GetValue(TintProperty);
        set => SetValue(TintProperty, value);
    }

    /// <summary>The strength, 0 to 1, of the light on the edge; 0.7 by default.</summary>
    [GeneratedStyledProperty(DefaultValue = .7, ValidateMethodName = nameof(IsFinite), CoerceMethodName = nameof(Share))]
    public partial double Rim { get; set; }

    /// <summary>Where the light on the edge comes from, in degrees clockwise from the right; 225, the top left, by default.</summary>
    [GeneratedStyledProperty(DefaultValue = 225d, ValidateMethodName = nameof(IsFinite))]
    public partial double LightAngle { get; set; }

    /// <summary>
    /// A program drawn in place of the built-in look, in the same corners. Its <c>uniform shader content</c> is the backdrop blurred by
    /// <see cref="Frost"/>, in DIPs from the glass's top left, and a declared <c>float2 size</c> is the glass's size.
    /// </summary>
    /// <exception cref="ArgumentException">Set to an effect whose program is not a <see cref="ShaderProgramKind.Shader"/> with <c>content</c> as its only child.</exception>
    [GeneratedStyledProperty(CoerceMethodName = nameof(CoerceShaderEffect))]
    public partial ShaderEffect? ShaderEffect { get; set; }

    /// <summary>
    /// A child to lay over the whole of a glass: never drawn, but its volatile effect makes Avalonia redraw all that lies under the glass
    /// whenever any of it changes.
    /// </summary>
    internal static Control CreateMarker() => new()
    {
        Opacity = 0,
        IsHitTestVisible = false,
        BackdropEffect = new ImmutableBlurEffect(1),
        BackdropEffectCache = new VolatileBackdropEffectCache(),
    };

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        var shape = new RoundedRect(new Rect(Bounds.Size), CornerRadius);
        if (shape.Rect.Width <= 0 || shape.Rect.Height <= 0)
            return;
        if (_group?.Draws(this) == true)
        {
            // Nothing to see, but the panel still takes hits in its rounded shape.
            context.DrawRectangle(Brushes.Transparent, null, shape);
            return;
        }
        context.Custom(ShaderEffect is { } effect
            ? new GlassDrawOperation(shape, effect.Program,
                effect.SnapshotWith(("size", ShaderUniformType.Float2, (float)shape.Rect.Width, (float)shape.Rect.Height)), effect.TileMode, Frost, Tint)
            : new GlassDrawOperation(shape, GlassProgram.Program, GlassProgram.UniformsOf(this, shape), ShaderTileMode.Clamp, Frost, Tint));
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        _marker.Arrange(new Rect(finalSize));
        return base.ArrangeOverride(finalSize);
    }

    /// <inheritdoc/>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ShaderEffectProperty && VisualRoot != null)
        {
            FilteredImage.Resubscribe(change.OldValue as ShaderEffect, change.NewValue as ShaderEffect, OnShaderChanged);
            JoinGroup(this.FindAncestorOfType<GlassGroup>());
        }
        if (_group is { } group && s_look.Contains(change.Property))
            group.InvalidateVisual();
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        FilteredImage.Resubscribe(null, ShaderEffect, OnShaderChanged);
        JoinGroup(this.FindAncestorOfType<GlassGroup>());
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        FilteredImage.Resubscribe(ShaderEffect, null, OnShaderChanged);
        JoinGroup(null);
    }

    // A program of the app's own has no distance to merge by, so its panel stays out.
    private void JoinGroup(GlassGroup? group)
    {
        if (ShaderEffect != null)
            group = null;
        if (group == _group)
            return;
        _group?.Remove(this);
        _group = group;
        _group?.Add(this);
    }

    private void OnShaderChanged(ShaderEffect effect) => InvalidateVisual();

    private static bool IsFinite(double value) => double.IsFinite(value);

    private static double NotNegative(AvaloniaObject glass, double value) => Math.Max(0, value);

    private static double Share(AvaloniaObject glass, double value) => Math.Clamp(value, 0, 1);

    private static ShaderEffect? CoerceShaderEffect(AvaloniaObject glass, ShaderEffect? effect) =>
        effect is null or { Program.IsSource: true }
            ? effect
            : throw new ArgumentException("A Glass takes a Shader program whose only child is 'uniform shader content'.", nameof(ShaderEffect));
}
