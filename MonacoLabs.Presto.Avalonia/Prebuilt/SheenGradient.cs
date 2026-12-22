using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using MonacoLabs.Presto.Targets;

namespace MonacoLabs.Presto.Prebuilt;

/// <summary>
/// The brushes a sheen sweeps between: a highlight <paramref name="band"/> DIPs wide, its gradient axis turned by
/// <paramref name="angle"/> degrees, over the target's own color.
/// </summary>
internal sealed class SheenGradient(Color? highlight, double band, double angle)
{
    private readonly Vector _axis = new(Math.Cos(angle * Math.PI / 180), Math.Sin(angle * Math.PI / 180));

    /// <summary>
    /// The brush at the start of the travel over <paramref name="area"/>, in <paramref name="target"/>'s coordinates, the band
    /// just short of it, or at the end, the band a third of the area's width past it.
    /// </summary>
    public TweenValue At(Visual target, Visual area, bool end)
    {
        var (x, y) = (area.Bounds.Width * _axis.X, area.Bounds.Height * _axis.Y);
        var at = end ? Math.Max(x, 0) + Math.Max(y, 0) + Math.Abs(x) / 3 : Math.Min(x, 0) + Math.Min(y, 0) - band;
        // Null while the target is scaled to nothing, where no band can show.
        var toTarget = area.TransformToVisual(target) ?? Matrix.Identity;
        var color = BaseOf(target) ?? Colors.Gray;
        var lit = highlight ?? color.ToPresto().ShiftOklch(0.06).ToAvalonia();
        return TweenValue.Of(new ImmutableLinearGradientBrush(
            [new(0, color), new(0.5, lit), new(1, color)],
            startPoint: Place(at), endPoint: Place(at + band)));

        RelativePoint Place(double along) => new((Point)(_axis * along) * toTarget, RelativeUnit.Absolute);
    }

    /// <summary>The property a sheen sweeps on <paramref name="target"/>, or null when it has none.</summary>
    public static StyledProperty<IBrush?>? FillOf(Visual target) =>
        AvaloniaObjectTargetAdapter.ResolveProperty(target.GetType(), "Background") as StyledProperty<IBrush?>;

    /// <summary>The color of <paramref name="target"/>'s own solid brush, even while an animation holds the property with one of its own, or null without one.</summary>
    public static Color? BaseOf(Visual target) =>
        FillOf(target) is { } fill && target.GetBaseValue(fill).GetValueOrDefault() is ISolidColorBrush { Color: var color, Opacity: var opacity }
            ? (color.ToPresto() with { A = color.A / 255d * opacity }).ToAvalonia()
            : null;
}
