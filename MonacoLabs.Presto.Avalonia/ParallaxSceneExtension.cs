using Avalonia.Markup.Xaml;

namespace MonacoLabs.Presto;

/// <summary><c>{presto:ParallaxScene Pointer=24, Scroll=90}</c>: a <see cref="ParallaxScene"/> for <see cref="Parallax.SceneProperty"/>.</summary>
public sealed class ParallaxSceneExtension : MarkupExtension
{
    /// <inheritdoc cref="ParallaxScene.Pointer"/>
    public double Pointer { get; set; }

    /// <inheritdoc cref="ParallaxScene.Scroll"/>
    public double Scroll { get; set; }

    /// <inheritdoc cref="ParallaxScene.Drift"/>
    public double Drift { get; set; }

    /// <inheritdoc cref="ParallaxScene.Shift"/>
    public double Shift { get; set; }

    /// <inheritdoc cref="ParallaxScene.Spring"/>
    public string? Spring { get; set; }

    /// <inheritdoc/>
    public override object ProvideValue(IServiceProvider serviceProvider) => new ParallaxScene { Pointer = Pointer, Scroll = Scroll, Drift = Drift, Shift = Shift, Spring = Spring };
}
