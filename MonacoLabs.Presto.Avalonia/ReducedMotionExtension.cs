using Avalonia.Markup.Xaml;

namespace MonacoLabs.Presto;

/// <summary>
/// A one-way <c>bool</c> binding that is true while the app asks for reduced motion, as in <c>IsVisible="{presto:ReducedMotion Invert=True}"</c>;
/// the code form is <see cref="PrestoAvalonia.ReducedMotionBinding"/>.
/// </summary>
public sealed class ReducedMotionExtension : MarkupExtension
{
    /// <summary>Whether the value is true while motion is not reduced instead.</summary>
    public bool Invert { get; set; }

    /// <inheritdoc/>
    public override object ProvideValue(IServiceProvider serviceProvider) => PrestoAvalonia.ReducedMotionBinding(Invert);
}
