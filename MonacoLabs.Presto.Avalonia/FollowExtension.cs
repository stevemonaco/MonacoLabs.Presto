using Avalonia;
using Avalonia.Data;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using MonacoLabs.Presto.Bindings;

namespace MonacoLabs.Presto;

/// <summary>
/// Wraps a one-way binding so its property animates to each new value instead of jumping to it, as in
/// <c>Width="{presto:Follow {Binding Level}, Spring=Gentle}"</c>; the code form is <see cref="Follow.Bind(AvaloniaObject, AvaloniaProperty, BindingBase, FollowParams?)"/>.
/// </summary>
/// <remarks>
/// It works on a control's attribute and inside control and data templates, but not in a style <c>Setter</c>, which every matched control shares.
/// A binding that resolves to a <see cref="MotionValue"/> or <see cref="MotionObjectValue"/> follows each value it flushes, and with
/// <c>Duration=0</c> shows them as they are.
/// </remarks>
public sealed class FollowExtension(BindingBase binding) : MarkupExtension
{
    /// <inheritdoc cref="FollowParams.Duration"/>
    public double? Duration { get; set; }

    /// <summary>An ease in the <see cref="EaseParser"/> grammar, such as <c>"outQuint"</c>.</summary>
    public string? Ease { get; set; }

    /// <summary>
    /// A <see cref="Springs"/> preset name, such as <c>"Gentle"</c>, or <c>"bounce,duration"</c>, such as <c>"0.2,400"</c>;
    /// from code, give the <see cref="MonacoLabs.Presto.Spring"/> as <see cref="FollowParams.Ease"/>.
    /// </summary>
    public string? Spring { get; set; }

    /// <inheritdoc cref="FollowParams.Bounce"/>
    public double? Bounce { get; set; }

    /// <inheritdoc cref="FollowParams.Builder"/>
    public AnimationBuilder? Builder { get; set; }

    /// <inheritdoc cref="FollowParams.Token"/>
    public MotionTokens? Token { get; set; }

    /// <inheritdoc cref="FollowParams.AnimateInitial"/>
    public bool AnimateInitial { get; set; }

    /// <inheritdoc cref="FollowParams.WhenReduced"/>
    public AnimationBuilder? WhenReduced { get; set; }

    /// <inheritdoc/>
    /// <exception cref="InvalidOperationException">It is not set on an Avalonia property of an object, such as in a style <c>Setter</c> or from code.</exception>
    /// <exception cref="ArgumentException">The wrapped binding is <c>TwoWay</c> or <c>OneWayToSource</c>, or the timing conflicts.</exception>
    /// <exception cref="FormatException"><see cref="Spring"/> names no spring, or <see cref="Ease"/> no ease.</exception>
    public override object ProvideValue(IServiceProvider serviceProvider) => (serviceProvider?.GetService(typeof(IProvideValueTarget)) as IProvideValueTarget) switch
    {
        { TargetObject: Setter } => throw new InvalidOperationException(
            "{presto:Follow} cannot be used in a style Setter, because one Setter is shared by every control it matches. Set it on the property inside a ControlTemplate or DataTemplate instead."),
        { TargetObject: AvaloniaObject target, TargetProperty: AvaloniaProperty property } => new FollowBinding(target, property, binding, Options(), followsItems: true).ToBinding(),
        _ => throw new InvalidOperationException("{presto:Follow} must be set on an Avalonia property in XAML; from code, use Follow.Bind."),
    };

    private FollowParams Options()
    {
        if (Spring != null && (Builder != null || Bounce != null || Duration != null || Ease != null))
            throw new ArgumentException("Spring gives the whole spring, so Builder, Bounce, Duration and Ease cannot be set with it.");
        return new()
        {
            Duration = Duration,
            Ease = Spring is { } spring ? FollowTiming.ParseSpring(spring) : Ease is { } name ? (EaseValue?)EaseParser.Parse(name) : null,
            Bounce = Bounce,
            Builder = Builder,
            Token = Token,
            AnimateInitial = AnimateInitial,
            WhenReduced = WhenReduced,
        };
    }
}
