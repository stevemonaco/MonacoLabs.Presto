namespace MonacoLabs.Presto;

/// <summary>A motion system's named durations, eases and travel, which every recipe reads through <see cref="Recipes.Tokens"/> instead of literals.</summary>
public sealed record MotionTokens
{
    // Records compare an ease by reference, and OutBack() makes a new one on every call.
    private static readonly Ease s_outBack = Eases.OutBack();

    /// <summary>Milliseconds for exits and reduced-motion fades.</summary>
    public double Short { get; init; } = 200;

    /// <summary>Milliseconds for entrances.</summary>
    public double Medium { get; init; } = 450;

    /// <summary>Milliseconds for large or deliberate moves.</summary>
    public double Long { get; init; } = 650;

    /// <summary>The ease most recipes use.</summary>
    public EaseValue Ease { get; init; } = Eases.OutCubic;

    /// <summary>The ease of recipes that should draw the eye, such as a pop or a flip.</summary>
    public EaseValue EmphasizedEase { get; init; } = s_outBack;

    /// <summary>How far, in DIPs, a fade travels.</summary>
    public double Distance { get; init; } = 24;

    /// <summary>The scale a scaling entrance starts at and a scaling exit ends at.</summary>
    public double Scale { get; init; } = 0.9;

    /// <summary>The blur radius a blur entrance starts at and a blur exit ends at.</summary>
    public double BlurRadius { get; init; } = 12;

    /// <summary>Milliseconds between the elements of a staggered batch.</summary>
    public double StaggerStep { get; init; } = 50;

    /// <summary>The space <see cref="Recipes.Recolor"/> mixes in, through <see cref="TweenKeyframesBuilder.Color(TweenValue, TweenValue, ColorSpace, HueInterpolation, TweenValue?, TweenValue?, EaseValue?, int?)"/>.</summary>
    public ColorSpace ColorSpace { get; init; } = ColorSpace.Oklab;

    /// <summary>The hue arc <see cref="Recipes.Recolor"/> takes when <see cref="ColorSpace"/> is <see cref="ColorSpace.Oklch"/>.</summary>
    public HueInterpolation Hue { get; init; } = HueInterpolation.Shorter;

    /// <summary>Milliseconds a page transition lasts.</summary>
    public double PageDuration { get; init; } = 350;

    /// <summary>The ease a page travels on. A page crosses its whole host, so the presets' never overshoot.</summary>
    public EaseValue PageEase { get; init; } = Eases.OutQuart;

    /// <summary>Brisk, understated motion; the default <see cref="Recipes.Tokens"/>, and what a new instance starts from.</summary>
    public static MotionTokens Standard { get; } = new();

    /// <summary>Slower, farther motion with overshoot.</summary>
    public static MotionTokens Expressive { get; } = new()
    {
        Short = 450,
        Medium = 900,
        Long = 1200,
        Ease = Eases.OutBack(2.2),
        EmphasizedEase = Eases.OutElastic(1, .5),
        Distance = 64,
        Scale = 0.6,
        BlurRadius = 24,
        StaggerStep = 90,
        PageDuration = 500,
        PageEase = Eases.OutQuint,
    };

    /// <summary>Short linear moves with no travel, for an app that tones motion down without <see cref="PrestoDefaults.ReducedMotion"/>.</summary>
    public static MotionTokens Reduced { get; } = new()
    {
        Short = 120,
        Medium = 150,
        Long = 200,
        Ease = Eases.None,
        EmphasizedEase = Eases.None,
        Distance = 0,
        Scale = 1,
        BlurRadius = 0,
        StaggerStep = 0,
        PageDuration = 150,
        PageEase = Eases.None,
    };
}
