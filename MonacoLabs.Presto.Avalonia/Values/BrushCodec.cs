using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using MonacoLabs.Presto.Targets;

namespace MonacoLabs.Presto.Values;

/// <summary>
/// Tweens solid brushes as colors, their opacity folded into the alpha, and linear, radial and conic gradients as complex values: a header of discrete fields,
/// the opacity, six geometry numbers and one <c>(offset, r, g, b, a)</c> run per stop. Two ends of different shapes are
/// reconciled first: a solid, or missing, brush takes the gradient's shape, and two gradients are resampled onto the
/// union of their stop offsets.
/// </summary>
/// <remarks>
/// The kind, spread method and units are discrete and come from the end value, so a tween between two kinds of gradient
/// snaps its geometry to the end value's while its stops interpolate. A gradient eased to a solid brush ends on a
/// <see cref="SolidColorBrush"/>. The end brush's <see cref="Brush.Transform"/>, <see cref="Brush.TransformOrigin"/> and
/// <see cref="Brush.RelativeTransform"/> are discrete too, carried in <see cref="DecomposedValue.Discrete"/> to every brush written.
/// Additive and offset values take their group's base shape: a color spreads over every stop, a gradient is resampled onto the
/// base's offsets, and the discrete fields stay the base's.
/// </remarks>
internal sealed class BrushCodec : IAdditiveValueCodec
{
    private const int Kind = 0;
    private const int Spread = 1;
    internal const int Units = 2;
    internal const int Opacity = 3;
    internal const int Geometry = 4;
    internal const int Stops = 10;
    internal const int StopSize = 5;

    internal const int Solid = 0;
    internal const int Linear = 1;
    internal const int Radial = 2;
    internal const int Conic = 3;

    private readonly ConditionalWeakTable<Tween, IBrush> _brushes = new();

    public bool TryDecode(object value, DecomposedValue into)
    {
        switch (value)
        {
            case ISolidColorBrush solid:
                into.Kind = ValueKind.Color;
                into.Numbers = solid.Color.ToPresto().ToChannels();
                into.Numbers[3] *= solid.Opacity;
                into.Discrete = BrushTransforms.Of(solid);
                return true;
            case IGradientBrush gradient when Decompose(gradient) is { } numbers:
                ValueParser.Decompose(numbers, into);
                into.Discrete = BrushTransforms.Of(gradient);
                return true;
            default:
                return false;
        }
    }

    public bool TryParse(string text, DecomposedValue into) => false;

    public void Reconcile(DecomposedValue from, DecomposedValue to)
    {
        var transforms = to.Discrete;
        var fromGradient = IsGradient(from);
        var toGradient = IsGradient(to);
        if (fromGradient && toGradient)
        {
            Resample(from, to);
        }
        else if (toGradient)
        {
            Shape(from, to);
        }
        else if (fromGradient)
        {
            Shape(to, from);
            to.Numbers![Kind] = Solid;
        }
        // Reshaping decomposes afresh, which clears the end's transforms.
        to.Discrete = transforms;
    }

    public void Reshape(DecomposedValue baseValue, DecomposedValue value, bool amount)
    {
        var (baseTransforms, transforms) = (baseValue.Discrete, value.Discrete);
        if (ColorOf(value) is { } color)
        {
            value.Kind = ValueKind.Color;
            value.Numbers = color;
        }

        if (IsGradient(value))
        {
            if (baseValue.Kind == ValueKind.Color)
            {
                Shape(baseValue, value);
                // A solid has no geometry, so a gradient amount's own places it rather than adding to it.
                if (amount)
                    Array.Clear(baseValue.Numbers!, Geometry, Stops - Geometry);
            }
            if (!IsGradient(baseValue))
                return;
            Align(baseValue.Numbers!, value, amount);
        }
        else if (IsGradient(baseValue))
        {
            if (!amount)
            {
                Shape(value, baseValue);
            }
            else if (value.Kind == ValueKind.Color)
            {
                var numbers = new double[baseValue.Numbers!.Length];
                for (var at = Stops; at < numbers.Length; at += StopSize)
                    value.Numbers!.CopyTo(numbers, at + 1);
                ValueParser.Decompose(numbers, value);
            }
        }
        baseValue.Discrete = baseTransforms;
        value.Discrete = transforms;
    }

    // An amount's header and offsets are zeroed so the sum keeps the base's; geometry of another kind means nothing on the base.
    private static void Align(double[] baseNumbers, DecomposedValue value, bool amount)
    {
        var numbers = value.Numbers!;
        if (numbers[Kind] != baseNumbers[Kind])
        {
            if (amount)
                Array.Clear(numbers, Geometry, Stops - Geometry);
            else
                Array.Copy(baseNumbers, Geometry, numbers, Geometry, Stops - Geometry);
        }
        Array.Copy(baseNumbers, numbers, Opacity);
        if (numbers.Length != baseNumbers.Length || !SameOffsets(numbers, baseNumbers))
        {
            var offsets = new double[(baseNumbers.Length - Stops) / StopSize];
            for (var i = 0; i < offsets.Length; i++)
                offsets[i] = baseNumbers[Stops + i * StopSize];
            numbers = Restop(numbers, offsets);
        }
        if (amount)
        {
            Array.Clear(numbers, 0, Opacity);
            for (var at = Stops; at < numbers.Length; at += StopSize)
                numbers[at] = 0;
        }
        ValueParser.Decompose(numbers, value);
    }

    // A gradient of kind Solid is how Reconcile shapes a color end against a gradient.
    private static double[]? ColorOf(DecomposedValue value)
    {
        if (value.Kind == ValueKind.Color)
            return value.Numbers;
        if (!IsGradient(value) || (int)value.Numbers![Kind] != Solid)
            return null;
        return value.Numbers.Length >= Stops + StopSize ? value.Numbers[(Stops + 1)..(Stops + StopSize)] : new double[4];
    }

    /// <summary>Recolors or restops one brush per tween; the brush being animated from is often immutable or shared, so it is never touched.</summary>
    public object Encode(double number, Tween tween)
    {
        var numbers = tween._numbers;
        if (tween._valueType == ValueKind.Color)
            return SolidBrush(tween, PrestoColor.FromChannels(numbers).ToAvalonia());
        if (DrawnKind(tween) is not { } kind)
            return SolidBrush(tween, Colors.Transparent);

        if ((int)tween._toNumbers[Kind] == Solid && tween._currentTime >= tween._changeDuration)
        {
            var color = numbers.Length >= Stops + StopSize
                ? PrestoColor.FromChannels(numbers.AsSpan(Stops + 1, 4)).ToAvalonia()
                : Colors.Transparent;
            return SolidBrush(tween, color);
        }
        return GradientBrush(tween, kind);
    }

    /// <summary>
    /// The kind <paramref name="tween"/> draws until its last frame, or null when it tweens no brush: a gradient eased to a
    /// solid brush draws the gradient.
    /// </summary>
    internal static int? DrawnKind(Tween tween)
    {
        if (tween._valueType == ValueKind.Color)
            return Solid;
        if (tween._valueType != ValueKind.Complex || tween._toNumbers.Length < Stops)
            return null;
        var kind = (int)tween._toNumbers[Kind];
        return kind == Solid ? (int)tween._fromNumbers[Kind] : kind;
    }

    /// <summary>How many stops a gradient tween's reconciled numbers carry, or 0 for a color.</summary>
    internal static int StopCount(Tween tween) =>
        tween._valueType == ValueKind.Complex ? (tween._toNumbers.Length - Stops) / StopSize : 0;

    /// <summary>Gives <paramref name="brush"/> the spread method and transforms of <paramref name="tween"/>'s end value, which never interpolate.</summary>
    internal static void ApplyDiscrete(Tween tween, CompositionBrush brush)
    {
        if (tween._toObject is BrushTransforms transforms)
        {
            brush.Transform = transforms.Transform;
            brush.TransformOrigin = transforms.Origin;
            brush.RelativeTransform = transforms.Relative;
        }
        if (brush is CompositionGradientBrush gradient)
            gradient.SpreadMethod = (GradientSpreadMethod)(int)tween._toNumbers[Spread];
    }

    private IBrush SolidBrush(Tween tween, Color color)
    {
        if (_brushes.TryGetValue(tween, out var existing) && existing is SolidColorBrush brush)
        {
            brush.Color = color;
        }
        else
        {
            brush = new SolidColorBrush(color);
            _brushes.AddOrUpdate(tween, brush);
            TargetOwner.Record(brush, tween.Target);
        }
        BrushTransforms.Apply(tween._toObject as BrushTransforms, brush);
        return brush;
    }

    private GradientBrush GradientBrush(Tween tween, int kind)
    {
        var numbers = tween._numbers;
        var units = (int)tween._toNumbers[Units];
        _brushes.TryGetValue(tween, out var existing);
        GradientBrush brush;
        switch (kind)
        {
            case Radial:
                var radial = existing as RadialGradientBrush ?? new RadialGradientBrush();
                radial.Center = Point(numbers, Geometry, units, 0);
                radial.GradientOrigin = Point(numbers, Geometry + 2, units, 1);
                radial.RadiusX = new RelativeScalar(numbers[Geometry + 4], Unit(units, 2));
                radial.RadiusY = new RelativeScalar(numbers[Geometry + 5], Unit(units, 3));
                brush = radial;
                break;
            case Conic:
                var conic = existing as ConicGradientBrush ?? new ConicGradientBrush();
                conic.Center = Point(numbers, Geometry, units, 0);
                conic.Angle = numbers[Geometry + 2];
                brush = conic;
                break;
            default:
                var linear = existing as LinearGradientBrush ?? new LinearGradientBrush();
                linear.StartPoint = Point(numbers, Geometry, units, 0);
                linear.EndPoint = Point(numbers, Geometry + 2, units, 1);
                brush = linear;
                break;
        }
        if (!ReferenceEquals(brush, existing))
        {
            _brushes.AddOrUpdate(tween, brush);
            TargetOwner.Record(brush, tween.Target);
        }

        BrushTransforms.Apply(tween._toObject as BrushTransforms, brush);
        brush.SpreadMethod = (GradientSpreadMethod)(int)tween._toNumbers[Spread];
        brush.Opacity = Math.Clamp(numbers[Opacity], 0, 1);
        var count = (numbers.Length - Stops) / StopSize;
        var stops = brush.GradientStops;
        while (stops.Count > count)
            stops.RemoveAt(stops.Count - 1);
        while (stops.Count < count)
            stops.Add(new GradientStop());
        for (var i = 0; i < count; i++)
        {
            var at = Stops + i * StopSize;
            stops[i].Offset = numbers[at];
            stops[i].Color = PrestoColor.FromChannels(numbers.AsSpan(at + 1)).ToAvalonia();
        }
        return brush;
    }

    private static double[]? Decompose(IGradientBrush gradient)
    {
        (int Kind, int Units, double[] Geometry)? header = gradient switch
        {
            ILinearGradientBrush linear => (Kind: Linear, Units: Mask(linear.StartPoint.Unit, 0) | Mask(linear.EndPoint.Unit, 1),
                Geometry: [linear.StartPoint.Point.X, linear.StartPoint.Point.Y, linear.EndPoint.Point.X, linear.EndPoint.Point.Y, 0, 0]),
            IRadialGradientBrush radial => (Kind: Radial,
                Units: Mask(radial.Center.Unit, 0) | Mask(radial.GradientOrigin.Unit, 1) | Mask(radial.RadiusX.Unit, 2) | Mask(radial.RadiusY.Unit, 3),
                Geometry: [radial.Center.Point.X, radial.Center.Point.Y, radial.GradientOrigin.Point.X, radial.GradientOrigin.Point.Y, radial.RadiusX.Scalar, radial.RadiusY.Scalar]),
            IConicGradientBrush conic => (Kind: Conic, Units: Mask(conic.Center.Unit, 0),
                Geometry: [conic.Center.Point.X, conic.Center.Point.Y, conic.Angle, 0, 0, 0]),
            _ => null,
        };
        if (header is not { } shape)
            return null;

        var stops = gradient.GradientStops.OrderBy(stop => stop.Offset).ToArray();
        var numbers = new double[Stops + stops.Length * StopSize];
        numbers[Kind] = shape.Kind;
        numbers[Spread] = (int)gradient.SpreadMethod;
        numbers[Units] = shape.Units;
        numbers[Opacity] = gradient.Opacity;
        shape.Geometry.CopyTo(numbers, Geometry);
        for (var i = 0; i < stops.Length; i++)
        {
            var at = Stops + i * StopSize;
            numbers[at] = stops[i].Offset;
            stops[i].Color.ToPresto().ToChannels().CopyTo(numbers, at + 1);
        }
        return numbers;
    }

    private static bool IsGradient(DecomposedValue value) => value.Kind == ValueKind.Complex && value.Numbers is { Length: >= Stops };

    private static void Shape(DecomposedValue value, DecomposedValue gradient)
    {
        var color = value.Kind == ValueKind.Color ? value.Numbers : null;
        if (gradient.Numbers!.Length < Stops + StopSize && color != null)
        {
            var padded = new double[Stops + StopSize];
            Array.Copy(gradient.Numbers, padded, Stops);
            color.CopyTo(padded, Stops + 1);
            padded[Stops + 4] = 0;
            ValueParser.Decompose(padded, gradient);
        }
        var numbers = (double[])gradient.Numbers!.Clone();
        // the solid's opacity is already in its folded alpha
        if (color != null)
            numbers[Opacity] = 1;
        for (var at = Stops; at < numbers.Length; at += StopSize)
        {
            if (color != null)
                color.CopyTo(numbers, at + 1);
            else
                numbers[at + 4] = 0;
        }
        ValueParser.Decompose(numbers, value);
    }

    private static void Resample(DecomposedValue from, DecomposedValue to)
    {
        var fromNumbers = from.Numbers!;
        var toNumbers = to.Numbers!;
        // Geometry cannot be converted between gradient kinds, so the start takes the end's instead.
        if (fromNumbers[Kind] != toNumbers[Kind])
            Array.Copy(toNumbers, Geometry, fromNumbers, Geometry, Stops - Geometry);

        if (fromNumbers.Length == toNumbers.Length && SameOffsets(fromNumbers, toNumbers))
            return;

        var offsets = new SortedSet<(double Offset, bool Repeats)>();
        foreach (var numbers in new[] { fromNumbers, toNumbers })
        {
            for (var at = Stops; at < numbers.Length; at += StopSize)
                offsets.Add((numbers[at], at > Stops && numbers[at] == numbers[at - StopSize]));
        }
        double[] union = [.. offsets.Select(stop => stop.Offset)];
        ValueParser.Decompose(Restop(fromNumbers, union), from);
        ValueParser.Decompose(Restop(toNumbers, union), to);
    }

    private static bool SameOffsets(double[] a, double[] b)
    {
        for (var at = Stops; at < a.Length; at += StopSize)
        {
            if (a[at] != b[at])
                return false;
        }
        return true;
    }

    /// <summary>
    /// The same gradient with a stop at each of the sorted <paramref name="offsets"/>, colored as the original is at that offset;
    /// where an offset repeats, the first stop takes the color arriving there and the others the color leaving it.
    /// </summary>
    private static double[] Restop(double[] numbers, double[] offsets)
    {
        var result = new double[Stops + offsets.Length * StopSize];
        Array.Copy(numbers, result, Stops);
        for (var i = 0; i < offsets.Length; i++)
        {
            var at = Stops + i * StopSize;
            result[at] = offsets[i];
            ColorAt(numbers, offsets[i], i > 0 && offsets[i] == offsets[i - 1], result.AsSpan(at + 1, 4));
        }
        return result;
    }

    private static void ColorAt(double[] numbers, double offset, bool leaving, Span<double> into)
    {
        var last = numbers.Length - StopSize;
        if (last < Stops)
        {
            into.Clear();
            return;
        }
        if (leaving ? offset < numbers[Stops] : offset <= numbers[Stops])
        {
            numbers.AsSpan(Stops + 1, 4).CopyTo(into);
            return;
        }
        for (var at = Stops; at < last; at += StopSize)
        {
            var next = at + StopSize;
            if (leaving ? offset >= numbers[next] : offset > numbers[next])
                continue;
            var span = numbers[next] - numbers[at];
            var progress = span <= 0 ? 1 : (offset - numbers[at]) / span;
            var (fromAlpha, toAlpha) = (numbers[at + 4], numbers[next + 4]);
            var alpha = fromAlpha + (toAlpha - fromAlpha) * progress;
            var straight = fromAlpha == toAlpha || alpha <= 0;
            for (var channel = 0; channel < 3; channel++)
            {
                var (from, to) = (numbers[at + 1 + channel], numbers[next + 1 + channel]);
                into[channel] = straight
                    ? from + (to - from) * progress
                    : (fromAlpha * from + (toAlpha * to - fromAlpha * from) * progress) / alpha;
            }
            into[3] = alpha;
            return;
        }
        numbers.AsSpan(last + 1, 4).CopyTo(into);
    }

    private static int Mask(RelativeUnit unit, int bit) => unit == RelativeUnit.Absolute ? 1 << bit : 0;

    internal static RelativeUnit Unit(int units, int bit) => (units & (1 << bit)) != 0 ? RelativeUnit.Absolute : RelativeUnit.Relative;

    private static RelativePoint Point(double[] numbers, int at, int units, int bit) => new(numbers[at], numbers[at + 1], Unit(units, bit));

    private sealed record BrushTransforms(ITransform? Transform, RelativePoint Origin, ITransform? Relative)
    {
        public static BrushTransforms? Of(IBrush brush) =>
            brush.Transform == null && brush.RelativeTransform == null && brush.TransformOrigin == default ? null
            : new(brush.Transform, brush.TransformOrigin, brush.RelativeTransform);

        // Compared first, so a frame writing the same transforms raises no property change.
        public static void Apply(BrushTransforms? transforms, Brush brush)
        {
            if (!ReferenceEquals(brush.Transform, transforms?.Transform))
                brush.Transform = transforms?.Transform;
            if (brush.TransformOrigin != (transforms?.Origin ?? default))
                brush.TransformOrigin = transforms?.Origin ?? default;
            if (!ReferenceEquals(brush.RelativeTransform, transforms?.Relative))
                brush.RelativeTransform = transforms?.Relative;
        }
    }
}
