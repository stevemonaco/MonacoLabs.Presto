using Avalonia.Threading;

namespace MonacoLabs.Presto.Compositor;

/// <summary>One launched projectile: starts its systems in a <see cref="ParticleScene"/> as they fall due on the scene's clock. Built on the UI thread, then touched only on the render thread.</summary>
internal sealed class ProjectileFlight
{
    private readonly ParticleSystem _head;
    private readonly ParticleSystem? _trail;
    private readonly ParticleSystem? _impact;
    private double _time;
    private bool _launched;
    private bool _landed;

    public ProjectileFlight(ProjectileParams projectile)
    {
        if (!(projectile.Duration > 0) || !double.IsFinite(projectile.Duration))
            throw new ArgumentOutOfRangeException(nameof(projectile), projectile.Duration, "Duration must be positive and finite.");
        if (!(projectile.Delay >= 0) || !double.IsFinite(projectile.Delay))
            throw new ArgumentOutOfRangeException(nameof(projectile), projectile.Delay, "Delay must be finite and not negative.");
        if (projectile.Trail is { Along: not null } or { Attached: true })
            throw new ArgumentException("A Trail is given its own Along and cannot be Attached.", nameof(projectile));

        var path = projectile.Path ?? Lob(projectile);
        var along = new EmitterPath { Path = path, Duration = projectile.Duration, Ease = projectile.Ease, AlignAngle = true };
        var head = projectile.Head;
        _head = new ParticleSystem(new EmitterParams
        {
            Burst = 1,
            MaxParticles = 1,
            Speed = (0, 0),
            Lifetime = (projectile.Duration, projectile.Duration),
            Along = along,
            Attached = true,
            Shape = head.Shape,
            Size = new(head.Size, head.Size),
            Opacity = new(1, 1),
            Colors = [head.Color.ToPresto()],
        });
        if (projectile.Trail is { } trail)
            _trail = new ParticleSystem(trail with { Along = along });
        if (projectile.Impact is { } impact)
        {
            path.Sample(path.Length, out var x, out var y, out _);
            _impact = new ParticleSystem(impact, x, y);
            if (impact.Rate > 0 && double.IsPositiveInfinity(_impact.EmissionDuration))
                throw new ArgumentException("An Impact with a Rate needs a finite Duration.", nameof(projectile));
        }
        Projectile = projectile;
    }

    public ProjectileParams Projectile { get; }

    /// <summary>Runs on the UI thread as the head lands, also when <see cref="ParticleScene.MaxLive"/> left no room for it.</summary>
    public Action? Arrived { get; set; }

    public bool Paused => _head.Paused;

    public IEnumerable<ParticleSystem> Systems => new[] { _trail, _head, _impact }.OfType<ParticleSystem>();

    /// <summary>Moves on by <paramref name="dt"/> ms, starting what falls due part-way through; true once nothing of the projectile is left.</summary>
    public bool Step(ParticleScene scene, double dt)
    {
        _time += dt;
        if (!_launched && _time >= Projectile.Delay)
        {
            _launched = true;
            _time -= Projectile.Delay;
            if (_trail is not null)
                scene.Start(_trail, _time);
            scene.Start(_head, _time);
        }
        if (_launched && !_landed && _time >= Projectile.Duration)
        {
            _landed = true;
            if (_impact is not null)
                scene.Start(_impact, _time - Projectile.Duration);
            if (Arrived is not null)
                Dispatcher.UIThread.Post(Arrived);
        }
        return _landed && _head.IsFinished && _trail is not { IsFinished: false } && _impact is not { IsFinished: false };
    }

    /// <summary>Drops the projectile if it is still in its delay; one in flight goes on to land.</summary>
    public void Stop()
    {
        if (!_launched)
            Cancel();
    }

    /// <summary>Starts nothing more.</summary>
    public void Cancel() => _launched = _landed = true;

    private static MotionPath Lob(ProjectileParams projectile)
    {
        if (projectile is not { From: { } from, To: { } to })
            throw new ArgumentException("A projectile needs a Path, or both From and To.", nameof(projectile));
        var (dx, dy) = (to.X - from.X, to.Y - from.Y);
        var length = Math.Sqrt((dx * dx) + (dy * dy));
        var lift = dx < 0 ? -projectile.Arc : projectile.Arc;
        var (upX, upY) = length > 0 ? (dy / length, -dx / length) : (0, -1);
        return MotionPath.Through(
        [
            (from.X, from.Y),
            (from.X + (dx / 2) + (upX * lift), from.Y + (dy / 2) + (upY * lift)),
            (to.X, to.Y),
        ]);
    }
}
