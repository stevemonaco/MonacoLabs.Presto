using Avalonia;

namespace MonacoLabs.Presto;

/// <summary>A projectile for <see cref="CompositorCanvasExtensions.Launch(Compositor.CompositorCanvas, ProjectileParams, Action{ProjectileParams}?)"/>: a head that flies along a path, a trail it leaves and an impact where it lands.</summary>
/// <remarks>Points and paths are in canvas coordinates. Give a <see cref="Path"/>, or both <see cref="From"/> and <see cref="To"/>.</remarks>
public sealed record ProjectileParams
{
    /// <summary>The path to fly, in place of <see cref="From"/>, <see cref="To"/> and <see cref="Arc"/>.</summary>
    public MotionPath? Path { get; init; }

    /// <summary>Where the projectile starts.</summary>
    public Point? From { get; init; }

    /// <summary>Where the projectile lands.</summary>
    public Point? To { get; init; }

    /// <summary>How far above the middle of the line from <see cref="From"/> to <see cref="To"/> the path passes; 0 flies straight and a negative arc passes below.</summary>
    public double Arc { get; init; }

    /// <summary>Milliseconds of flight.</summary>
    public required double Duration { get; init; }

    /// <summary>Shapes the progress along the path's length; linear when unset.</summary>
    public EaseValue Ease { get; init; }

    /// <summary>Milliseconds before the projectile appears and flies.</summary>
    public double Delay { get; init; }

    /// <summary>The object that flies.</summary>
    public required ProjectileHead Head { get; init; }

    /// <summary>Emitted along the path and left behind; its <see cref="EmitterParams.Angle"/> is measured from the heading, so 180 points backwards.</summary>
    public EmitterParams? Trail { get; init; }

    /// <summary>Started where the path ends as the head lands; its emission has to end by itself.</summary>
    public EmitterParams? Impact { get; init; }
}
