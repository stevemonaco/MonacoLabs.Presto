using MonacoLabs.Presto.Values;

namespace MonacoLabs.Presto;

/// <summary>
/// A pooled particle emitter simulated by <see cref="Step"/> rather than tweened, so particles can be spawned and retired
/// every frame without allocating. Emitted particles cannot be sought or reversed.
/// </summary>
public sealed class ParticleSystem
{
    private readonly ParticleState[] _particles;
    private readonly RandomGenerator _random;
    private readonly ParticleCurve? _colorMix;
    private readonly PrestoColor _endColor;
    private readonly Ease _alongEase = Eases.None;
    private readonly double _laps;
    private Origin _origin;
    private double _time;
    private double _pathStart;
    private bool _emitting;
    private double _pending;

    /// <summary>Creates a stopped system emitting from (<paramref name="x"/>, <paramref name="y"/>).</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <see cref="EmitterParams.MaxParticles"/> is negative, <see cref="EmitterParams.Lifetime"/>'s minimum is not
    /// positive or its maximum is below its minimum, <see cref="EmitterParams.Along"/>'s duration is not positive and
    /// finite or its offset is negative or not finite, or <see cref="EmitterParams.Rate"/> or
    /// <see cref="EmitterParams.InheritVelocity"/> is not finite.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <see cref="EmitterParams.Colors"/> is empty, <see cref="EmitterParams.ColorOverLife"/> is set together with
    /// <see cref="EmitterParams.ColorMix"/> or <see cref="EmitterParams.EndColor"/>, or <see cref="EmitterParams.InheritVelocity"/> with <see cref="EmitterParams.Attached"/>.
    /// </exception>
    public ParticleSystem(EmitterParams parameters, double x = 0, double y = 0)
    {
        if (parameters.MaxParticles < 0)
            throw new ArgumentOutOfRangeException(nameof(parameters), parameters.MaxParticles, "MaxParticles must not be negative.");
        if (!(parameters.Lifetime.Min > 0) || !(parameters.Lifetime.Max >= parameters.Lifetime.Min))
            throw new ArgumentOutOfRangeException(nameof(parameters), parameters.Lifetime, "Lifetime must be positive with Max at least Min.");
        if (!double.IsFinite(parameters.Rate))
            throw new ArgumentOutOfRangeException(nameof(parameters), parameters.Rate, "Rate must be finite.");
        if (parameters.Colors.Count == 0)
            throw new ArgumentException("Colors must not be empty.", nameof(parameters));
        if (parameters.ColorOverLife is not null && (parameters.ColorMix is not null || parameters.EndColor is not null))
            throw new ArgumentException("ColorOverLife cannot be combined with ColorMix or EndColor.", nameof(parameters));
        if (parameters.Along is { } along)
        {
            if (!(along.Duration > 0) || !double.IsFinite(along.Duration))
                throw new ArgumentOutOfRangeException(nameof(parameters), along.Duration, "Along.Duration must be positive and finite.");
            if (!(along.Offset >= 0) || !double.IsFinite(along.Offset))
                throw new ArgumentOutOfRangeException(nameof(parameters), along.Offset, "Along.Offset must be finite and not negative.");
            _alongEase = along.Ease.Resolve(this, 0, 1, out _);
            _laps = along.Loop.IsInfinite ? double.PositiveInfinity : 1 + along.Loop.Value;
        }
        if (!double.IsFinite(parameters.InheritVelocity))
            throw new ArgumentOutOfRangeException(nameof(parameters), parameters.InheritVelocity, "InheritVelocity must be finite.");
        if (parameters.Attached && parameters.InheritVelocity != 0)
            throw new ArgumentException("InheritVelocity cannot be combined with Attached.", nameof(parameters));
        Params = parameters;
        X = x;
        Y = y;
        _particles = new ParticleState[parameters.MaxParticles];
        _random = Utils.CreateSeededRandom(parameters.Seed);
        if (parameters is { ColorMix: { } mix, EndColor: { } end })
        {
            _colorMix = mix;
            _endColor = end;
        }
    }

    /// <summary>The parameters the system was built from.</summary>
    public EmitterParams Params { get; }

    /// <summary>The horizontal origin new particles spawn around; a change is spread over the next step, and <see cref="EmitterParams.Along"/> overwrites it.</summary>
    public double X { get; set; }

    /// <summary>The vertical origin new particles spawn around; a change is spread over the next step, and <see cref="EmitterParams.Along"/> overwrites it.</summary>
    public double Y { get; set; }

    /// <summary>The number of live particles.</summary>
    public int Live { get; private set; }

    /// <summary>True once emission is over and no particle is live.</summary>
    public bool IsFinished => !_emitting && Live == 0;

    /// <summary>The live particles, in no particular order.</summary>
    public ReadOnlySpan<ParticleState> Particles => _particles.AsSpan(0, Live);

    /// <summary>Spawns remaining under a scene-wide cap; each spawn takes one and none happens at 0.</summary>
    internal int SpawnBudget { get; set; } = int.MaxValue;

    internal bool Paused { get; set; }

    /// <summary>
    /// The path's clock in ms, counting on through its laps: <see cref="EmitterPath.Offset"/> plus the time stepped since
    /// <see cref="Start()"/>, or just that time without <see cref="EmitterParams.Along"/>. Read it on the thread that steps the system.
    /// </summary>
    public double PathTime => _pathStart + _time;

    /// <summary>How long <see cref="EmitterParams.Rate"/> emits from <see cref="Start()"/>, in ms; infinite until <see cref="Stop"/> when nothing bounds it.</summary>
    internal double EmissionDuration => Params.Duration > 0 ? Params.Duration
        : Params.Along is { } along ? Math.Max(0, along.Duration * _laps - _pathStart)
        : double.PositiveInfinity;

    /// <summary>Spawns <see cref="EmitterParams.Burst"/> particles, then emits at <see cref="EmitterParams.Rate"/> for <see cref="EmitterParams.Duration"/>; <see cref="EmitterParams.Along"/> starts over at its offset.</summary>
    public void Start() => Start(0);

    /// <summary>As <see cref="Start()"/>, with the path's clock starting <paramref name="ahead"/> ms past its offset.</summary>
    internal void Start(double ahead)
    {
        _emitting = Params.Rate > 0;
        _pending = 0;
        _time = 0;
        _pathStart = Params.Along is { } along ? along.Offset + ahead : 0;
        _origin = CurrentOrigin();
        for (var i = 0; i < Params.Burst; i++)
            Spawn(_origin, 0, 0, 0);
    }

    /// <summary>Stops emitting and lets the live particles finish.</summary>
    public void Stop() => _emitting = false;

    /// <summary>Removes every live particle at once.</summary>
    public void Clear() => Live = 0;

    /// <summary>Advances every live particle by <paramref name="dt"/> ms, retires the ones past their lifetime and emits new ones.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="dt"/> is negative or not finite.</exception>
    public void Step(double dt)
    {
        if (dt < 0 || !double.IsFinite(dt))
            throw new ArgumentOutOfRangeException(nameof(dt), dt, "The step must be finite and not negative.");
        // An origin moved since the last step stays pending, to be spread over the next one that takes time.
        if (dt == 0)
            return;
        var from = _origin;
        var fromTime = PathTime;
        _time += dt;
        _origin = CurrentOrigin();
        var change = _origin - from;
        var move = Params.Attached ? change : default;
        var damping = Damping(dt);
        var i = 0;
        while (i < Live)
        {
            if (Advance(ref _particles[i], dt, damping, move))
                i++;
            else
                _particles[i] = _particles[--Live];
        }
        if (!_emitting)
            return;
        // A lap's jump back to the start is not motion, so spawns inherit only the move along the path.
        var moved = Params.Along is null || Lap(fromTime) == Lap(PathTime) ? change : change - (PathPoint(0) - PathPoint(1));
        Emit(dt, moved);
    }

    private double Damping(double dt) => Math.Exp(-Params.Drag * dt / 1000);

    private bool Advance(ref ParticleState p, double dt, double damping, Origin move)
    {
        p.Age += dt;
        if (p.Age >= p.Lifetime)
            return false;
        var gravity = Params.Gravity;
        // Half a step of gravity in the position keeps constant acceleration exact at any step size.
        p.X += p.VelocityX * dt + move.X;
        p.Y += (p.VelocityY + gravity * dt / 2) * dt + move.Y;
        p.VelocityY += gravity * dt;
        p.VelocityX *= damping;
        p.VelocityY *= damping;
        var spin = p.Spin;
        if (spin != 0 && Params.SpinOverLife is { } curve)
            spin *= curve.At((p.Age - dt / 2) / p.Lifetime);
        p.Rotation += spin * dt + move.Heading;
        p.FlutterPhase += Params.Flutter * 2 * Math.PI * dt / 1000;
        Sample(ref p);
        return true;
    }

    private void Emit(double dt, Origin change)
    {
        var overrun = Math.Max(0, _time - EmissionDuration);
        _pending += Params.Rate * (dt - overrun) / 1000;
        var share = Params.InheritVelocity / dt;
        for (; _pending >= 1; _pending--)
        {
            var sinceEmission = overrun + (_pending - 1) * 1000 / Params.Rate;
            var origin = Params.Along is null
                ? new(_origin.X - change.X * sinceEmission / dt, _origin.Y - change.Y * sinceEmission / dt, 0)
                : PathOrigin(PathTime - sinceEmission);
            Spawn(origin, sinceEmission, change.X * share, change.Y * share);
        }
        if (_time >= EmissionDuration)
            _emitting = false;
    }

    private Origin CurrentOrigin()
    {
        if (Params.Along is null)
            return new(X, Y, 0);
        var origin = PathOrigin(PathTime);
        X = origin.X;
        Y = origin.Y;
        return origin;
    }

    private Origin PathOrigin(double time)
    {
        var duration = Params.Along!.Duration;
        return PathPoint(time >= duration * _laps ? 1 : time / duration - Lap(time));
    }

    private double Lap(double time) => Math.Min(Math.Floor(time / Params.Along!.Duration), _laps - 1);

    private Origin PathPoint(double progress)
    {
        var along = Params.Along!;
        along.Path.Sample(along.Path.Length * _alongEase(progress), out var x, out var y, out var heading);
        return new(x, y, along.AlignAngle ? heading : 0);
    }

    private void Spawn(Origin origin, double sinceEmission, double inheritedX, double inheritedY)
    {
        if (Live >= _particles.Length || SpawnBudget <= 0)
            return;
        SpawnBudget--;
        var parameters = Params;
        ref var p = ref _particles[Live++];
        var angle = Utils.DegToRad(origin.Heading + parameters.Angle + parameters.Spread * (Draw() * 2 - 1));
        var speed = Draw(parameters.Speed);
        var spin = Draw(parameters.Spin);
        var colors = parameters.Colors;
        p.X = origin.X + (Draw() - .5) * parameters.Area.Width;
        p.Y = origin.Y + (Draw() - .5) * parameters.Area.Height;
        p.VelocityX = Math.Cos(angle) * speed + inheritedX;
        p.VelocityY = Math.Sin(angle) * speed + inheritedY;
        p.Age = 0;
        p.Lifetime = Draw(parameters.Lifetime);
        p.Spin = spin;
        p.Rotation = (spin == 0 ? 0 : Draw() * 360) + (parameters.Attached ? origin.Heading : 0);
        p.FlutterPhase = Draw() * 2 * Math.PI;
        p.BaseColor = colors[Math.Min((int)(Draw() * colors.Count), colors.Count - 1)];
        if (!Advance(ref p, sinceEmission, Damping(sinceEmission), parameters.Attached ? _origin - origin : default))
            Live--;
    }

    private void Sample(ref ParticleState p)
    {
        var age = p.Age / p.Lifetime;
        p.Size = Params.Size.At(age);
        p.Opacity = Params.Opacity.At(age);
        if (Params.ColorOverLife is { } ramp)
        {
            var color = ramp.At(age);
            var tint = p.BaseColor;
            p.Color = new(color.R * (tint.R / 255), color.G * (tint.G / 255), color.B * (tint.B / 255), color.A * tint.A);
        }
        else
        {
            p.Color = _colorMix is null ? p.BaseColor : PrestoColor.MixStraight(p.BaseColor, _endColor, _colorMix.At(age));
        }
    }

    private double Draw() => _random(0, 1, 9);

    private double Draw((double Min, double Max) range) => range.Min + (range.Max - range.Min) * Draw();

    private readonly record struct Origin(double X, double Y, double Heading)
    {
        public static Origin operator -(Origin a, Origin b) => new(a.X - b.X, a.Y - b.Y, a.Heading - b.Heading);
    }
}
