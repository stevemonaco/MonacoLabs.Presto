using MonacoLabs.Presto.Shaders;

namespace PrestoGallery.Showcase;

/// <summary>The gallery's SkSL assets as presets: the Shader lab's programs and the Photo viewer's transitions.</summary>
public static class ShaderPresets
{
    /// <summary>The Shader lab's presets, generators first, then the source effects.</summary>
    public static readonly IReadOnlyList<ShaderPreset> Lab =
    [
        Preset("Noise field", "noise-field.sksl", onCanvas: true, defaults: effect =>
        {
            effect.Set("warp", 1.4);
            effect.Set("deep", Palette.Background.Color);
            effect.Set("mid", Palette.AccentDim.Color);
            effect.Set("glow", Palette.Aqua.Color);
        }),
        Preset("Plasma", "plasma.sksl", onCanvas: true, defaults: effect =>
        {
            effect.Set("scale", 3);
            effect.Set("low", Palette.AccentDeep.Color);
            effect.Set("mid", Palette.Violet.Color);
            effect.Set("high", Palette.Amber.Color);
        }),
        Preset("CRT scanlines", "crt-scanlines.sksl", effect =>
        {
            effect.Set("curvature", .12);
            effect.Set("spacing", 3);
        }),
        Preset("Chromatic split", "chromatic-split.sksl", effect => effect.Set("amount", 6)),
        Preset("Swirl", "swirl.sksl", effect =>
        {
            effect.Set("progress", .5);
            effect.Set("turns", 1.5);
        }),
        Preset("Ripple", "ripple.sksl", effect =>
        {
            effect.Set("progress", .4);
            effect.Set("amplitude", 8);
            effect.Set("wavelength", 28);
        }),
        Preset("Burn", "burn.sksl", effect =>
        {
            effect.Set("progress", .45);
            effect.Set("ember", Palette.Amber.Color);
        }),
    ];

    /// <summary>The Photo viewer's transitions, each showing only <c>from</c> at progress 0 and only <c>to</c> at 1.</summary>
    public static readonly IReadOnlyList<ShaderPreset> Transitions =
    [
        Preset("Burn", "burn-transition.sksl", effect => effect.Set("ember", Palette.Amber.Color)),
        Preset("Swirl", "swirl-transition.sksl", effect => effect.Set("turns", 1)),
        Preset("Directional warp", "warp-transition.sksl"),
        Preset("Ripple", "ripple-transition.sksl"),
        Preset("Glitch", "glitch-transition.sksl"),
    ];

    private static ShaderPreset Preset(string name, string file, Action<ShaderEffect>? defaults = null, bool onCanvas = false)
    {
        var asset = $"avares://PrestoGallery/Assets/Shaders/{file}";
        #region snippet ShaderPresetPrograms
        var program = ShaderProgram.Load(new(asset));
        #endregion
        return new(name, asset, program, defaults, onCanvas);
    }
}
