using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using MonacoLabs.Presto.Controls;
using MonacoLabs.Presto.Effects;
using MonacoLabs.Presto.Targets;

namespace MonacoLabs.Presto.Compositor;

/// <summary>The composition properties Presto compiles animations into (COMPOSITOR-PLAN §2.2), one key frame track each.</summary>
internal enum CompositorTrackKind
{
    Translation,
    Scale,
    RotationAngle,
    Opacity,
    Brush,

    /// <summary>The 3D turn of a glyph, word or line, its flat one included, which a control has no shorthand for on the compositor.</summary>
    Orientation,

    /// <summary>Drawn by a glyph's handler rather than composed, as <see cref="Foreground"/> is.</summary>
    Skew,

    /// <summary>The place of a brush among those sampled for the track.</summary>
    Foreground,

    /// <summary>The opacity of the overlay <c>Scrim</c> draws over a visual, a composition visual of its own rather than a property of the visual's.</summary>
    Scrim,
}

/// <summary>
/// An animated property name resolved to the composition property it feeds and the mirror member it drives there; a
/// brush property also carries the <see cref="AvaloniaProperty"/> whose composition brush it animates.
/// </summary>
internal readonly record struct CompositorProperty(CompositorTrackKind Kind, string Channel, AvaloniaProperty? Brush = null)
{
    /// <summary>Resolves <paramref name="property"/> on <paramref name="target"/>, a brush property by its key or name.</summary>
    /// <exception cref="NotSupportedException">The property has no composition counterpart, so it can only be animated on the UI thread.</exception>
    public static CompositorProperty Parse(string property, Visual target) => Resolve(property, target) ?? throw Unsupported(property);

    /// <summary>Resolves <paramref name="property"/> on <paramref name="target"/> as <see cref="Parse"/> does, or null when it has no composition counterpart.</summary>
    public static CompositorProperty? Resolve(string property, Visual target)
    {
        if (Find(property) is { } found)
            return found;
        // An opacity mask and the glyphs' foreground are converted to an immutable brush, which a composition brush is not.
        if (AvaloniaObjectTargetAdapter.ResolveProperty(target.GetType(), property) is { } brush
            && brush.PropertyType == typeof(IBrush)
            && brush != Visual.OpacityMaskProperty
            && !(target is AnimatedText && brush == AnimatedText.ForegroundProperty))
        {
            return new(CompositorTrackKind.Brush, AvaloniaObjectTargetAdapter.Encode(brush), brush);
        }

        return null;
    }

    /// <summary>
    /// Whether <paramref name="property"/>, a plain or owner-qualified name, names a registered brush property other than
    /// <c>OpacityMask</c> on some type, which is all a check without a target can know.
    /// </summary>
    public static bool NamesBrush(string property)
    {
        var dot = property.IndexOf('.');
        var name = property.AsSpan(dot + 1);
        // DrawingGroup registers a brush property named OpacityMask too.
        if (name.SequenceEqual(Visual.OpacityMaskProperty.Name))
            return false;
        foreach (var registered in RegisteredProperties(AvaloniaPropertyRegistry.Instance))
        {
            if (registered.PropertyType == typeof(IBrush) && name.SequenceEqual(registered.Name)
                && (dot < 0 || property.AsSpan(0, dot).SequenceEqual(registered.OwnerType.Name)))
            {
                return true;
            }
        }
        return false;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Properties")]
    private static extern IReadOnlyCollection<AvaloniaProperty> RegisteredProperties(AvaloniaPropertyRegistry registry);

    /// <summary>The composition property <paramref name="property"/> feeds among the transform, opacity and scrim keys, or null when it is not one.</summary>
    public static CompositorProperty? Find(string property) => property switch
    {
        "X" or "Y" => new(CompositorTrackKind.Translation, property),
        "Scale" or "ScaleX" or "ScaleY" => new(CompositorTrackKind.Scale, property),
        "Rotate" => new(CompositorTrackKind.RotationAngle, property),
        "Opacity" or "Visual.Opacity" => new(CompositorTrackKind.Opacity, "Visual.Opacity"),
        EffectShorthands.Scrim => new(CompositorTrackKind.Scrim, property),
        _ => null,
    };

    /// <summary>What <paramref name="member"/> of a mirror feeds, a <see cref="Text.GlyphPiece"/>'s own members included, or null when it feeds no track. Beside a 3D turn <c>Rotate</c> is part of the <see cref="CompositorTrackKind.Orientation"/>.</summary>
    public static CompositorTrackKind? KindOf(string member) => Find(member)?.Kind ?? member switch
    {
        "RotateX" or "RotateY" => CompositorTrackKind.Orientation,
        "SkewX" or "SkewY" => CompositorTrackKind.Skew,
        "Foreground" => CompositorTrackKind.Foreground,
        _ => null,
    };

    public static NotSupportedException Unsupported(string property) => new(
        $"'{property}' has no composition property. The compositor animates X, Y, Rotate, Scale, ScaleX, ScaleY, Opacity, Scrim and brush properties only.");
}
