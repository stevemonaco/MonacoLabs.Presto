namespace MonacoLabs.Presto.Effects;

internal static class EffectShorthands
{
    public const string BackdropBlur = "BackdropBlur";
    public const string Scrim = "Scrim";

    public static EffectShorthand? Parse(string name) => name switch
    {
        "Blur" => EffectShorthand.Blur,
        "ShadowX" => EffectShorthand.ShadowX,
        "ShadowY" => EffectShorthand.ShadowY,
        "ShadowBlur" => EffectShorthand.ShadowBlur,
        "ShadowColor" => EffectShorthand.ShadowColor,
        "ShadowOpacity" => EffectShorthand.ShadowOpacity,
        _ => null,
    };

    public static ClipShorthand? ParseClip(string name) => name switch
    {
        "ClipInset" => ClipShorthand.ClipInset,
        "ClipCircle" => ClipShorthand.ClipCircle,
        "ClipCircleCenter" => ClipShorthand.ClipCircleCenter,
        _ => null,
    };

    public static MaskShorthand? ParseMask(string name) => name switch
    {
        "MaskSweep" => MaskShorthand.MaskSweep,
        "MaskSweepAngle" => MaskShorthand.MaskSweepAngle,
        "MaskSweepFeather" => MaskShorthand.MaskSweepFeather,
        _ => null,
    };

    /// <summary>Whether one visual cannot animate both <paramref name="name"/> and <paramref name="other"/>: a blur with a shadow, or an inset clip with a circular one.</summary>
    public static bool Exclude(string name, string other) =>
        (Parse(name) is { } effect && Parse(other) is { } otherEffect && effect == EffectShorthand.Blur != (otherEffect == EffectShorthand.Blur))
        || (ParseClip(name) is { } clip && ParseClip(other) is { } otherClip && clip == ClipShorthand.ClipInset != (otherClip == ClipShorthand.ClipInset));
}
