using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto.Transforms;

/// <summary>
/// The transform properties the bridge composes into a render transform: upstream's <c>shortTransforms</c> and
/// <c>validTransforms</c> narrowed to the ones an Avalonia <see cref="Avalonia.Media.Transform"/> can hold.
/// </summary>
internal enum TransformShorthand
{
    X,
    Y,
    Rotate,
    Scale,
    ScaleX,
    ScaleY,
    SkewX,
    SkewY,
    RotateX,
    RotateY,
    Perspective,
}

internal static class TransformShorthands
{
    [ThreadStatic] private static DecomposedValue? s_angle;

    /// <summary>What a tween reads for a <paramref name="shorthand"/> that holds <paramref name="value"/>.</summary>
    public static object ToTweenValue(TransformShorthand shorthand, double value) =>
        // Read back with the unit so a "1turn" end value converts instead of being taken as 360 turns.
        IsAngle(shorthand) ? JsNumber.Format(value) + "deg" : value;

    /// <summary>The value a <paramref name="shorthand"/> holds for the <paramref name="number"/> that <paramref name="tween"/> writes.</summary>
    public static double FromTween(TransformShorthand shorthand, double number, Tween tween) =>
        IsAngle(shorthand) ? ToDegrees(number, tween._unit) : number;

    /// <summary>Converts an angle carrying a unit of its own (<c>"1turn"</c>, <c>".5rad"</c>) into the degrees a transform holds.</summary>
    public static double ToDegrees(double number, string? unit)
    {
        if (unit is null or "deg")
            return number;
        var angle = s_angle ??= new DecomposedValue();
        angle.Kind = ValueKind.Unit;
        angle.Number = number;
        angle.Unit = unit;
        UnitConverter.Convert(angle, "deg");
        return angle.Number;
    }

    public static TransformShorthand? Parse(string name) => name switch
    {
        "X" => TransformShorthand.X,
        "Y" => TransformShorthand.Y,
        "Rotate" => TransformShorthand.Rotate,
        "Scale" => TransformShorthand.Scale,
        "ScaleX" => TransformShorthand.ScaleX,
        "ScaleY" => TransformShorthand.ScaleY,
        "SkewX" => TransformShorthand.SkewX,
        "SkewY" => TransformShorthand.SkewY,
        "RotateX" => TransformShorthand.RotateX,
        "RotateY" => TransformShorthand.RotateY,
        "Perspective" => TransformShorthand.Perspective,
        _ => null,
    };

    private static bool IsAngle(TransformShorthand shorthand) =>
        shorthand is TransformShorthand.Rotate or TransformShorthand.SkewX or TransformShorthand.SkewY or TransformShorthand.RotateX or TransformShorthand.RotateY;
}
