namespace MonacoLabs.Presto.Tests;

public sealed class ParticleSystemTests
{
    private static readonly EmitterParams Straight = new()
    {
        Burst = 1,
        Speed = (0.4, 0.4),
        Angle = 30,
        Spread = 0,
        Lifetime = (10000, 10000),
        Seed = 1,
    };

    // A MotionPath measures its arc length in 64 chords per segment.
    private const double PathTolerance = .02;

    private static readonly EmitterParams Trail = Straight with { Burst = 0, Rate = 100, Speed = (0, 0) };

    private static readonly MotionPath Corner = MotionPath.Through([(0, 0), (100, 0), (100, 100)], curviness: 0);

    [Fact]
    public void BurstSpawnsItsCount()
    {
        var system = new ParticleSystem(new() { Burst = 40, Seed = 1 });

        system.Start();

        Assert.Equal(40, system.Live);
        Assert.Equal(40, system.Particles.Length);
    }

    [Fact]
    public void NeverExceedsMaxParticles()
    {
        var system = new ParticleSystem(new() { Burst = 80, Rate = 1000, MaxParticles = 50, Seed = 1 });

        system.Start();
        Assert.Equal(50, system.Live);
        for (var i = 0; i < 100; i++)
        {
            system.Step(16);
            Assert.True(system.Live <= 50);
        }
    }

    [Fact]
    public void SpawnBudgetDropsSpawns()
    {
        var system = new ParticleSystem(new() { Burst = 20, Seed = 1 }) { SpawnBudget = 5 };

        system.Start();

        Assert.Equal(5, system.Live);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void SameSeedAndStepsGiveIdenticalStates(bool ramp, bool along)
    {
        var parameters = new EmitterParams
        {
            Burst = 30, Rate = 200, Gravity = .001, Drag = 2, Spin = (-1, 1), Flutter = 3, Seed = 7,
            Colors = [new(255, 255, 255), new(255, 200, 200)],
            ColorOverLife = ramp ? new((0, new(255, 200, 0)), (1, new(90, 0, 0))) : null,
            Along = along ? new() { Path = Corner, Duration = 80, Ease = "outQuad", AlignAngle = true } : null,
            InheritVelocity = along ? .5 : 0,
        };
        var a = Run(parameters);
        var b = Run(parameters);
        var c = Run(parameters with { Seed = 8 });

        Assert.Equal(a, b);
        Assert.NotEqual(a, c);

        static ParticleState[] Run(EmitterParams parameters)
        {
            var system = new ParticleSystem(parameters, 100, 200);
            system.Start();
            double[] steps = [16, 7, 33, 16, 16, 4];
            foreach (var dt in steps)
                system.Step(dt);
            return system.Particles.ToArray();
        }
    }

    [Fact]
    public void WithoutForcesParticleTravelsSpeedTimesTimeAlongItsAngle()
    {
        var system = new ParticleSystem(Straight, 10, 20);
        system.Start();

        for (var i = 0; i < 25; i++)
            system.Step(20);

        var p = system.Particles[0];
        var angle = Utils.DegToRad(30);
        Assert.Equal(10 + Math.Cos(angle) * .4 * 500, p.X, 1e-9);
        Assert.Equal(20 + Math.Sin(angle) * .4 * 500, p.Y, 1e-9);
    }

    [Fact]
    public void GravityFollowsTheClosedFormParabola()
    {
        const double g = .002;
        var system = new ParticleSystem(Straight with { Angle = -60, Gravity = g });
        system.Start();
        var angle = Utils.DegToRad(-60);

        for (var t = 1; t <= 1000; t++)
        {
            system.Step(1);
            var p = system.Particles[0];
            Assert.Equal(Math.Cos(angle) * .4 * t, p.X, 1e-6);
            Assert.Equal(Math.Sin(angle) * .4 * t + g * t * t / 2, p.Y, 1e-6);
        }
    }

    [Fact]
    public void DragHalvesSpeedAfterLn2OverDragSecondsAtAnyStepSize()
    {
        var drag = Math.Log(2);

        var at60 = SpeedAfterOneSecond(60);
        var at144 = SpeedAfterOneSecond(144);

        Assert.Equal(.2, at60, 1e-9);
        Assert.Equal(at60, at144, at60 * .01);

        double SpeedAfterOneSecond(int steps)
        {
            var system = new ParticleSystem(Straight with { Drag = drag });
            system.Start();
            for (var i = 0; i < steps; i++)
                system.Step(1000.0 / steps);
            var p = system.Particles[0];
            return Math.Sqrt(p.VelocityX * p.VelocityX + p.VelocityY * p.VelocityY);
        }
    }

    [Fact]
    public void CurvesSampleFromEasedMidpointAndTo()
    {
        var system = new ParticleSystem(Straight with
        {
            Lifetime = (1000, 1000),
            Size = new(4, 12, Eases.OutQuad),
            Opacity = new(1, 0, "inQuad"),
        });
        system.Start();

        Assert.Equal(4, system.Particles[0].Size);
        Assert.Equal(1, system.Particles[0].Opacity);

        system.Step(500);
        Assert.Equal(4 + 8 * Eases.OutQuad(.5), system.Particles[0].Size, 1e-9);
        Assert.Equal(1 - Eases.InQuad(.5), system.Particles[0].Opacity, 1e-9);

        system.Step(499.999999);
        Assert.Equal(12, system.Particles[0].Size, 1e-6);
        Assert.Equal(0, system.Particles[0].Opacity, 1e-6);
    }

    [Fact]
    public void ColorMixesTowardEndColor()
    {
        var system = new ParticleSystem(Straight with
        {
            Lifetime = (1000, 1000),
            Colors = [new(200, 0, 100)],
            ColorMix = new(0, 1),
            EndColor = new(0, 200, 100, 0),
        });
        system.Start();

        system.Step(500);

        Assert.Equal(new(100, 100, 100, .5), system.Particles[0].Color);
        Assert.Equal(new(200, 0, 100), system.Particles[0].BaseColor);
    }

    [Fact]
    public void ColorOverLifeIsTheRampMultipliedByTheBaseColor()
    {
        var ramp = new ParticleGradient((0, new(200, 100, 50)), (1, new(100, 0, 50, 0)));

        Assert.Equal(new(150, 50, 50, .5), Halfway(new(255, 255, 255)));
        Assert.Equal(new(150, 25, 0, .25), Halfway(new(255, 127.5, 0, .5)));

        PrestoColor Halfway(PrestoColor palette)
        {
            var system = new ParticleSystem(Straight with { Lifetime = (1000, 1000), Colors = [palette], ColorOverLife = ramp });
            system.Start();
            system.Step(500);
            Assert.Equal(palette, system.Particles[0].BaseColor);
            return system.Particles[0].Color;
        }
    }

    [Fact]
    public void ColorOverLifeWithColorMixOrEndColorThrows()
    {
        var ramped = Straight with { ColorOverLife = new((0, new(255, 0, 0))) };

        Assert.Throws<ArgumentException>("parameters", () => new ParticleSystem(ramped with { ColorMix = new(0, 1) }));
        Assert.Throws<ArgumentException>("parameters", () => new ParticleSystem(ramped with { EndColor = new(0, 0, 0) }));
    }

    [Fact]
    public void ParticleDiesAtItsLifetimeAndItsSlotIsReused()
    {
        var system = new ParticleSystem(Straight with { Burst = 2, Lifetime = (100, 100), MaxParticles = 2 });
        system.Start();

        system.Step(99);
        Assert.Equal(2, system.Live);
        system.Step(1);
        Assert.Equal(0, system.Live);

        system.Start();
        Assert.Equal(2, system.Live);
        Assert.Equal(0, system.Particles[0].Age);
    }

    [Fact]
    public void RateEmitsForDurationAccumulatingFractions()
    {
        var system = new ParticleSystem(Straight with { Rate = 100, Duration = 1000 });
        system.Start();
        Assert.Equal(1, system.Live);

        for (var i = 0; i < 50; i++)
            system.Step(25);

        Assert.Equal(101, system.Live);
    }

    [Fact]
    public void IsFinishedOnceEmissionStoppedAndNoneIsLive()
    {
        var system = new ParticleSystem(Straight with { Burst = 3, Rate = 50, Duration = 200, Lifetime = (300, 300) });
        system.Start();

        system.Step(200);
        Assert.False(system.IsFinished);
        system.Step(200);
        Assert.False(system.IsFinished);
        system.Step(200);
        Assert.True(system.IsFinished);
    }

    [Fact]
    public void StopEndsEmissionButLetsLiveParticlesFinish()
    {
        var system = new ParticleSystem(Straight with { Rate = 100, Lifetime = (300, 300) });
        system.Start();
        system.Step(100);
        var live = system.Live;

        system.Stop();
        system.Step(100);

        Assert.Equal(live, system.Live);
        Assert.False(system.IsFinished);
        system.Step(300);
        Assert.True(system.IsFinished);
    }

    [Fact]
    public void ConstructorRejectsNegativeMaxParticlesAndNonPositiveOrInvertedLifetime()
    {
        Assert.Throws<ArgumentOutOfRangeException>("parameters", () => new ParticleSystem(Straight with { MaxParticles = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>("parameters", () => new ParticleSystem(Straight with { Lifetime = (0, 100) }));
        Assert.Throws<ArgumentOutOfRangeException>("parameters", () => new ParticleSystem(Straight with { Lifetime = (200, 100) }));

        var empty = new ParticleSystem(Straight with { MaxParticles = 0 });
        empty.Start();
        Assert.Equal(0, empty.Live);
    }

    [Fact]
    public void StepRejectsNegativeDtAndAcceptsZero()
    {
        var system = new ParticleSystem(Straight);
        system.Start();

        Assert.Throws<ArgumentOutOfRangeException>("dt", () => system.Step(-1));
        system.Step(0);
        Assert.Equal(0, system.Particles[0].Age);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void ANonFiniteStepThrows(double dt)
    {
        var system = new ParticleSystem(Straight with { Burst = 3, Rate = 100 });
        system.Start();
        system.Step(16);
        var before = system.Particles.ToArray();

        Assert.Throws<ArgumentOutOfRangeException>("dt", () => system.Step(dt));

        Assert.Equal(before, system.Particles.ToArray());
        Assert.Equal(16, system.PathTime);
        system.Step(16);
        Assert.Equal(32, system.Particles[0].Age);
        Assert.Equal(6, system.Live);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void ANonFiniteRateThrows(double rate) =>
        Assert.Throws<ArgumentOutOfRangeException>("parameters", () => new ParticleSystem(Straight with { Rate = rate }));

    [Fact]
    public void EmptyColorsThrow() =>
        Assert.Throws<ArgumentException>("parameters", () => new ParticleSystem(Straight with { Colors = [] }));

    [Fact]
    public void ANewSystemIsStoppedAndFinished()
    {
        var system = new ParticleSystem(new() { Rate = 1000, Burst = 5, Seed = 1 });

        Assert.Equal(0, system.Live);
        Assert.True(system.IsFinished);

        system.Step(100);

        Assert.Equal(0, system.Live);
        Assert.True(system.IsFinished);
    }

    [Fact]
    public void ParticlesSpawnUniformlyWithinTheAreaCenteredOnTheOrigin()
    {
        var system = new ParticleSystem(Straight with { Burst = 500, MaxParticles = 500, Area = (100, 40) }, 10, 20);
        system.Start();

        var xs = new List<double>();
        var ys = new List<double>();
        foreach (var p in system.Particles)
        {
            xs.Add(p.X);
            ys.Add(p.Y);
        }

        Assert.All(xs, x => Assert.InRange(x, -40, 60));
        Assert.All(ys, y => Assert.InRange(y, 0, 40));
        Assert.True(xs.Min() < -35 && xs.Max() > 55);
        Assert.True(ys.Min() < 2 && ys.Max() > 38);
        Assert.InRange(xs.Average(), 5, 15);
        Assert.InRange(ys.Average(), 18, 22);
    }

    [Fact]
    public void SpinningParticlesStartAtARandomRotationAndEveryParticleAtARandomFlutterPhase()
    {
        var spinning = new ParticleSystem(Straight with { Burst = 50, Spin = (1, 1) });
        var still = new ParticleSystem(Straight with { Burst = 50 });
        spinning.Start();
        still.Start();

        var rotations = new HashSet<double>();
        var phases = new HashSet<double>();
        foreach (var p in spinning.Particles)
        {
            Assert.InRange(p.Rotation, 0, 360);
            rotations.Add(p.Rotation);
        }
        foreach (var p in still.Particles)
        {
            Assert.Equal(0, p.Rotation);
            Assert.InRange(p.FlutterPhase, 0, 2 * Math.PI);
            phases.Add(p.FlutterPhase);
        }

        Assert.Equal(50, rotations.Count);
        Assert.Equal(50, phases.Count);
    }

    [Fact]
    public void RotationAdvancesBySpinAndFlutterPhaseByFlutterTurnsPerSecond()
    {
        var system = new ParticleSystem(Straight with { Spin = (.5, .5), Flutter = 2 });
        system.Start();
        var start = system.Particles[0];

        system.Step(100);
        system.Step(150);

        var p = system.Particles[0];
        Assert.Equal(.5, p.Spin);
        Assert.Equal(start.Rotation + 125, p.Rotation, 1e-9);
        Assert.Equal(start.FlutterPhase + Math.PI, p.FlutterPhase, 1e-9);
    }

    [Fact]
    public void SpinOverLifeScalesTheRateAtTheMidpointOfEachStep()
    {
        var curve = new ParticleCurve(1, 0, "outQuad");
        var system = new ParticleSystem(Straight with { Spin = (.5, .5), SpinOverLife = curve });
        system.Start();
        var start = system.Particles[0].Rotation;

        system.Step(1000);
        Assert.Equal(start + .5 * 1000 * curve.At(.05), system.Particles[0].Rotation, 1e-9);
        system.Step(2000);
        Assert.Equal(start + .5 * 1000 * curve.At(.05) + .5 * 2000 * curve.At(.2), system.Particles[0].Rotation, 1e-9);
    }

    [Theory]
    [InlineData(1000)]
    [InlineData(125)]
    [InlineData(40)]
    public void ALinearSpinCurveTurnsTheSameAtAnyStepSize(double dt)
    {
        var constant = new ParticleSystem(Trail with { Spin = (.5, .5) });
        var settling = new ParticleSystem(Trail with { Spin = (.5, .5), SpinOverLife = new(1, 0) });
        constant.Start();
        settling.Start();

        constant.Step(1000);
        for (var t = 0.0; t < 1000; t += dt)
            settling.Step(dt);

        Assert.Equal(100, settling.Live);
        for (var i = 0; i < settling.Live; i++)
        {
            var age = settling.Particles[i].Age;
            Assert.Equal(constant.Particles[i].Rotation - .5 * age * age / (2 * 10000), settling.Particles[i].Rotation, 1e-9);
        }
    }

    [Fact]
    public void SpinStillReadsTheDrawnRate()
    {
        var spinning = new ParticleSystem(Straight with { Spin = (.5, .5), SpinOverLife = new(1, -1) });
        var still = new ParticleSystem(Straight with { SpinOverLife = new(1, -1) });
        spinning.Start();
        still.Start();
        var start = spinning.Particles[0].Rotation;

        spinning.Step(9000);
        still.Step(9000);

        Assert.Equal(.5, spinning.Particles[0].Spin);
        Assert.Equal(start + .5 * 9000 * .1, spinning.Particles[0].Rotation, 1e-9);
        Assert.Equal(0, still.Particles[0].Rotation);
    }

    [Fact]
    public void ANullSeedTakesTheNextSeedFromTheCounter()
    {
        var parameters = Straight with { Burst = 10, Spread = 45, Speed = (.1, .9), Seed = null };
        var unseeded = new ParticleSystem(parameters);
        var probe = Utils.CreateSeededRandom();
        double[] draws = [probe(0, 1, 9), probe(0, 1, 9), probe(0, 1, 9)];
        var probeSeed = Enumerable.Range(0, 1_000_000).First(s =>
        {
            var candidate = Utils.CreateSeededRandom(s);
            return candidate(0, 1, 9) == draws[0] && candidate(0, 1, 9) == draws[1] && candidate(0, 1, 9) == draws[2];
        });
        var seeded = new ParticleSystem(parameters with { Seed = probeSeed - 1 });

        unseeded.Start();
        seeded.Start();
        unseeded.Step(16);
        seeded.Step(16);

        Assert.Equal(seeded.Particles.ToArray(), unseeded.Particles.ToArray());
    }

    [Fact]
    public void WithoutABurstStartSpawnsNothingAtOnce()
    {
        var system = new ParticleSystem(new() { Rate = 1000, Seed = 1 });

        system.Start();

        Assert.Equal(0, system.Live);
        system.Step(10);
        Assert.Equal(10, system.Live);
    }

    [Fact]
    public void DefaultLifetimeSpeedAndSpreadDrawFromTheirRanges()
    {
        var system = new ParticleSystem(new() { Burst = 500, Angle = 0, Seed = 3 });
        system.Start();

        var lifetimes = new List<double>();
        var speeds = new List<double>();
        var angles = new List<double>();
        foreach (var p in system.Particles)
        {
            lifetimes.Add(p.Lifetime);
            speeds.Add(Math.Sqrt(p.VelocityX * p.VelocityX + p.VelocityY * p.VelocityY));
            angles.Add(Utils.RadToDeg(Math.Atan2(p.VelocityY, p.VelocityX)));
        }

        Assert.All(lifetimes, l => Assert.InRange(l, 800, 1400));
        Assert.True(lifetimes.Min() < 820 && lifetimes.Max() > 1380);
        Assert.All(speeds, s => Assert.InRange(s, .2 - 1e-12, .6 + 1e-12));
        Assert.True(speeds.Min() < .21 && speeds.Max() > .59);
        Assert.All(angles, a => Assert.InRange(a, -60 - 1e-9, 60 + 1e-9));
        Assert.True(angles.Min() < -58 && angles.Max() > 58);
    }

    [Fact]
    public void DefaultAngleLaunchesUp()
    {
        var system = new ParticleSystem(new() { Burst = 20, Spread = 0, Seed = 3 });
        system.Start();

        foreach (var p in system.Particles)
        {
            Assert.Equal(0, p.VelocityX, 1e-12);
            Assert.True(p.VelocityY < 0);
        }
    }

    [Fact]
    public void WithoutSpinOrFlutterParticlesNeitherRotateNorFlutter()
    {
        var system = new ParticleSystem(new() { Burst = 20, Seed = 3 });
        system.Start();
        var phases = system.Particles.ToArray().Select(p => p.FlutterPhase).ToArray();

        system.Step(100);

        for (var i = 0; i < system.Live; i++)
        {
            Assert.Equal(0, system.Particles[i].Spin);
            Assert.Equal(0, system.Particles[i].Rotation);
            Assert.Equal(phases[i], system.Particles[i].FlutterPhase);
        }
    }

    [Fact]
    public void DefaultSizeOpacityAndColorAreSixUnitsLinearFadeAndOpaqueWhite()
    {
        var system = new ParticleSystem(Straight with { Lifetime = (1000, 1000), Burst = 5 });
        system.Start();

        AssertSampled(1);
        system.Step(250);
        AssertSampled(.75);
        system.Step(250);
        AssertSampled(.5);

        void AssertSampled(double opacity)
        {
            foreach (var p in system.Particles)
            {
                Assert.Equal(6, p.Size);
                Assert.Equal(opacity, p.Opacity, 1e-12);
                Assert.Equal(new PrestoColor(255, 255, 255, 1), p.BaseColor);
                Assert.Equal(p.BaseColor, p.Color);
            }
        }
    }

    [Fact]
    public void DefaultMaxParticlesIsFiveHundred()
    {
        var system = new ParticleSystem(new() { Burst = 600, Seed = 1 });

        system.Start();

        Assert.Equal(500, system.Live);
    }

    [Fact]
    public void SpawnsAreSpreadOverTheStepAndAdvancedByTheRestOfIt()
    {
        const double g = .002;
        var system = new ParticleSystem(Straight with { Burst = 0, Rate = 1000, Gravity = g, Spin = (.5, .5) }, 10, 20);
        var dragged = new ParticleSystem(Straight with { Burst = 0, Rate = 1000, Drag = 2, Lifetime = (100, 100) });
        system.Start();
        dragged.Start();

        system.Step(50);
        dragged.Step(50);

        var angle = Utils.DegToRad(30);
        AssertEqual(Enumerable.Range(0, 50).Select(age => (double)age), system.Particles.ToArray().Select(p => p.Age).Order());
        foreach (var p in system.Particles)
        {
            Assert.Equal(10 + Math.Cos(angle) * .4 * p.Age, p.X, 1e-9);
            Assert.Equal(20 + Math.Sin(angle) * .4 * p.Age + g * p.Age * p.Age / 2, p.Y, 1e-9);
        }
        foreach (var p in dragged.Particles)
        {
            Assert.Equal(Math.Cos(angle) * .4 * Math.Exp(-2 * p.Age / 1000), p.VelocityX, 1e-9);
            Assert.Equal(1 - p.Age / 100, p.Opacity, 1e-9);
        }
    }

    [Fact]
    public void AParticleOutlivedByTheRestOfItsStepIsNotLive()
    {
        var system = new ParticleSystem(Trail with { Rate = 1000, Lifetime = (10, 10) });
        system.Start();

        system.Step(50);

        AssertEqual(Enumerable.Range(0, 10).Select(age => (double)age), system.Particles.ToArray().Select(p => p.Age).Order());
    }

    [Fact]
    public void AnOriginMovedBetweenStepsSpacesTheNextStepsSpawnsEvenlyAndLeavesLiveParticles()
    {
        var system = new ParticleSystem(Trail, 0, 10);
        system.Start();

        (system.X, system.Y) = (100, 60);
        system.Step(100);
        system.X = 300;
        system.Step(100);

        var spawns = OldestFirst(system);
        AssertEqual([10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 120, 140, 160, 180, 200, 220, 240, 260, 280, 300], spawns.Select(p => p.X));
        AssertEqual([15, 20, 25, 30, 35, 40, 45, 50, 55, 60], spawns.Take(10).Select(p => p.Y));
        Assert.All(spawns.Skip(10), p => Assert.Equal(60, p.Y));
    }

    [Fact]
    public void AStepOfZeroLeavesAMovedOriginToTheNextStep()
    {
        var system = new ParticleSystem(Trail with { InheritVelocity = 1 });
        system.Start();

        system.X = 100;
        system.Step(0);
        Assert.Equal(0, system.Live);
        system.Step(100);

        var spawns = OldestFirst(system);
        Assert.All(spawns, p => Assert.Equal(1, p.VelocityX, 1e-9));
        AssertEqual(Enumerable.Repeat(100.0, 10), spawns.Select(p => p.X));
    }

    [Theory]
    [InlineData("linear", 1000)]
    [InlineData("linear", 40)]
    [InlineData("inQuad", 1000)]
    [InlineData("inQuad", 40)]
    public void AlongMovesTheOriginByTheEasedArcLengthAtEachEmissionTime(string ease, double dt)
    {
        var system = new ParticleSystem(Trail with { Along = new() { Path = Corner, Duration = 1000, Ease = ease } }, 500, 500);
        system.Start();
        Assert.Equal((0, 0), (system.X, system.Y));

        for (var t = 0.0; t < 1000; t += dt)
            system.Step(dt);

        Assert.Equal(100, system.Live);
        foreach (var p in system.Particles)
        {
            var distance = 200 * EaseParser.Parse(ease)((1000 - p.Age) / 1000);
            Assert.Equal(Math.Min(distance, 100), p.X, PathTolerance);
            Assert.Equal(Math.Max(distance - 100, 0), p.Y, PathTolerance);
        }
        (system.X, system.Y) = (500, 500);
        system.Step(dt);
        Assert.Equal((100, 100), (system.X, system.Y));
    }

    [Theory]
    [InlineData(0, 50)]
    [InlineData(200, 20)]
    [InlineData(800, 80)]
    public void AlongSetsTheEmissionDurationOnlyWhenItIsUnset(double duration, int spawned)
    {
        var system = new ParticleSystem(Trail with { Duration = duration, Along = new() { Path = Corner, Duration = 500 } });
        system.Start();

        for (var i = 0; i < 10; i++)
            system.Step(100);

        Assert.Equal(spawned, system.Live);
        system.Clear();
        Assert.True(system.IsFinished);
    }

    [Theory]
    [InlineData(false, 0, 0)]
    [InlineData(true, 0, 90)]
    [InlineData(true, 20, 90)]
    public void AlignAngleMeasuresTheLaunchAngleFromTheHeading(bool align, double spread, double turn)
    {
        var system = new ParticleSystem(Straight with
        {
            Rate = 100,
            Spread = spread,
            Along = new() { Path = Corner, Duration = 1000, AlignAngle = align },
        });
        system.Start();
        for (var i = 0; i < 10; i++)
            system.Step(100);

        foreach (var p in system.Particles)
        {
            // The path turns the corner at 500 ms, where either heading is right.
            if (Math.Abs(p.Age - 500) < 1)
                continue;
            var heading = p.Age < 500 ? turn : 0;
            Assert.InRange(Utils.RadToDeg(Math.Atan2(p.VelocityY, p.VelocityX)), heading + 30 - spread - 1e-6, heading + 30 + spread + 1e-6);
            Assert.Equal(0, p.Rotation);
        }
    }

    [Fact]
    public void AttachedParticlesMoveWithTheOriginOnTopOfTheirOwnMotion()
    {
        var still = new ParticleSystem(Trail with { Burst = 20, Area = (40, 40), Attached = true });
        var drifting = new ParticleSystem(Straight with { Attached = true, Gravity = .001 });
        var free = new ParticleSystem(Straight with { Gravity = .001 });
        var emitted = new ParticleSystem(Trail with { Attached = true });
        ParticleSystem[] all = [still, drifting, free, emitted];
        foreach (var system in all)
            system.Start();
        var offsets = still.Particles.ToArray();

        foreach (var (x, y) in new[] { (50.0, 10.0), (50.0, 10.0), (-30.0, 200.0) })
        {
            foreach (var system in all)
            {
                (system.X, system.Y) = (x, y);
                system.Step(35);
            }

            AssertEqual(offsets.Select(p => p.X + x), still.Particles[..20].ToArray().Select(p => p.X));
            AssertEqual(offsets.Select(p => p.Y + y), still.Particles[..20].ToArray().Select(p => p.Y));
            Assert.Equal(free.Particles[0].X + x, drifting.Particles[0].X, 1e-9);
            Assert.Equal(free.Particles[0].Y + y, drifting.Particles[0].Y, 1e-9);
            AssertEqual(Enumerable.Repeat(x, emitted.Live), emitted.Particles.ToArray().Select(p => p.X));
        }
        Assert.Equal(10, emitted.Live);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(true, .1)]
    [InlineData(false, .1)]
    public void AnAttachedParticlesRotationFollowsTheHeadingWithAlignAngle(bool align, double spin)
    {
        var system = new ParticleSystem(Straight with
        {
            Rate = 100,
            Spin = (spin, spin),
            Attached = true,
            Along = new() { Path = Corner, Duration = 1000, AlignAngle = align },
        });
        system.Start();
        system.Step(400);
        var before = system.Particles.ToArray();

        system.Step(400);

        for (var i = 0; i < before.Length; i++)
            Assert.Equal(before[i].Rotation + 400 * spin + (align ? 90 : 0), system.Particles[i].Rotation, 1e-9);
        if (spin == 0)
            Assert.All(system.Particles.ToArray(), p => Assert.Equal(90, p.Rotation, 1e-9));
    }

    [Theory]
    [InlineData(0, false, 10)]
    [InlineData(.5, false, 10)]
    [InlineData(.5, false, 100)]
    [InlineData(1, false, 25)]
    [InlineData(0, true, 10)]
    [InlineData(.5, true, 10)]
    [InlineData(.5, true, 100)]
    [InlineData(1, true, 25)]
    public void SpawnsInheritTheirShareOfTheOriginsVelocityAtAnyStepSize(double share, bool along, double dt)
    {
        var system = new ParticleSystem(Straight with
        {
            Burst = 0,
            Rate = 100,
            InheritVelocity = share,
            // Curviness 2 spaces a two-point path evenly, so its arc length has no sampling error.
            Along = along ? new() { Path = MotionPath.Through([(0, 0), (300, 400)], curviness: 2), Duration = 2500 } : null,
        });
        system.Start();

        for (var t = 0.0; t < 500; t += dt)
        {
            if (!along)
                (system.X, system.Y) = (system.X + .12 * dt, system.Y + .16 * dt);
            system.Step(dt);
        }

        var angle = Utils.DegToRad(30);
        Assert.Equal(50, system.Live);
        foreach (var p in system.Particles)
        {
            Assert.Equal(Math.Cos(angle) * .4 + share * .12, p.VelocityX, 1e-9);
            Assert.Equal(Math.Sin(angle) * .4 + share * .16, p.VelocityY, 1e-9);
        }
    }

    [Fact]
    public void AStillEmitterAndTheStartBurstInheritNothing()
    {
        var still = new ParticleSystem(Trail with { InheritVelocity = 1 }, 30, 40);
        var burst = new ParticleSystem(Trail with { Burst = 1, Rate = 0, InheritVelocity = 1, Along = new() { Path = Corner, Duration = 1000 } });
        still.Start();
        burst.Start();
        still.Step(100);
        burst.Step(100);
        burst.Start();
        burst.Step(100);

        Assert.Equal(10, still.Live);
        Assert.Equal(2, burst.Live);
        Assert.All([.. still.Particles, .. burst.Particles], p => Assert.Equal((0, 0), (p.VelocityX, p.VelocityY)));
    }

    [Fact]
    public void RestartingStartsThePathOverWithoutAStreakOrMovingAttachedParticles()
    {
        var parameters = Trail with { Burst = 1, Along = new() { Path = Corner, Duration = 1000 } };
        var trail = new ParticleSystem(parameters);
        var attached = new ParticleSystem(parameters with { Rate = 0, Attached = true });
        trail.Start();
        attached.Start();
        trail.Step(1000);
        attached.Step(1000);
        trail.Clear();

        trail.Start();
        attached.Start();
        Assert.Equal((0, 0), (trail.X, trail.Y));
        trail.Step(100);
        attached.Step(100);

        AssertEqual(Enumerable.Range(0, 11).Select(i => i * 2.0), OldestFirst(trail).Select(p => p.X), PathTolerance);
        AssertEqual([120, 20], attached.Particles.ToArray().Select(p => p.X), PathTolerance);

        var moved = new ParticleSystem(Trail);
        moved.Start();
        moved.X = 100;
        moved.Start();
        moved.Step(100);
        AssertEqual(Enumerable.Repeat(100.0, 10), moved.Particles.ToArray().Select(p => p.X));

        var offset = new ParticleSystem(parameters with { Along = parameters.Along! with { Offset = 500 } });
        offset.Start();
        offset.Step(1000);
        offset.Clear();
        offset.Start();
        Assert.Equal(500, offset.PathTime);
        Assert.Equal(100, offset.X, PathTolerance);
        Assert.Equal(0, offset.Y, PathTolerance);
        offset.Step(100);
        AssertEqual(Enumerable.Range(0, 11).Select(i => i * 2.0), OldestFirst(offset).Select(p => p.Y), PathTolerance);
    }

    [Fact]
    public void ABurstOnlySystemKeepsRidingItsPathAfterStop()
    {
        var system = new ParticleSystem(Trail with { Burst = 1, Rate = 0, Attached = true, Lifetime = (1000, 1000), Along = new() { Path = Corner, Duration = 1000 } });
        system.Start();
        system.Step(250);
        Assert.Equal(50, system.Particles[0].X, 1e-9);

        system.Stop();
        system.Step(500);

        Assert.Equal(100, system.Particles[0].X, 1e-9);
        Assert.Equal(50, system.Particles[0].Y, 1e-9);
        system.Step(250);
        Assert.True(system.IsFinished);
    }

    [Theory]
    [InlineData("linear")]
    [InlineData("inQuad")]
    public void ALoopingPathLapsOnItsClockEasingEachLap(string ease)
    {
        var system = new ParticleSystem(Straight with { Burst = 0, Along = new() { Path = Corner, Duration = 1000, Ease = ease, Loop = 2 } });
        system.Start();

        for (var t = 250; t <= 3500; t += 250)
        {
            system.Step(250);
            var distance = 200 * (t >= 3000 ? 1 : EaseParser.Parse(ease)(t % 1000 / 1000.0));
            Assert.Equal(Math.Min(distance, 100), system.X, PathTolerance);
            Assert.Equal(Math.Max(distance - 100, 0), system.Y, PathTolerance);
        }
    }

    [Fact]
    public void ALoopingPathEmitsUntilItsLastLapOrStop()
    {
        var twice = new ParticleSystem(Trail with { Along = new() { Path = Corner, Duration = 500, Loop = 1 } });
        var forever = new ParticleSystem(Trail with { Along = new() { Path = Corner, Duration = 500, Loop = true } });
        twice.Start();
        forever.Start();

        for (var i = 0; i < 30; i++)
        {
            twice.Step(100);
            forever.Step(100);
        }

        Assert.Equal(100, twice.Live);
        Assert.Equal(300, forever.Live);
        Assert.True(double.IsPositiveInfinity(forever.EmissionDuration));
        twice.Clear();
        forever.Clear();
        Assert.True(twice.IsFinished);
        Assert.False(forever.IsFinished);
        forever.Stop();
        Assert.True(forever.IsFinished);
    }

    [Fact]
    public void OffsetStartsThePathClockAndShortensTheEmission()
    {
        var once = new ParticleSystem(Trail with { Along = new() { Path = Corner, Duration = 1000, Offset = 250 } });
        var twice = new ParticleSystem(Trail with { Along = new() { Path = Corner, Duration = 1000, Loop = 1, Offset = 250 } });
        once.Start();
        twice.Start();
        Assert.Equal(50, once.X, PathTolerance);
        Assert.Equal(0, once.Y, PathTolerance);

        for (var i = 0; i < 20; i++)
        {
            once.Step(100);
            twice.Step(100);
        }

        Assert.Equal(75, once.Live);
        Assert.Equal(175, twice.Live);
        Assert.Equal(52, OldestFirst(once)[0].X, PathTolerance);
    }

    [Fact]
    public void PathTimeCountsOnThroughTheLaps()
    {
        var system = new ParticleSystem(Straight with { Burst = 0, Along = new() { Path = Corner, Duration = 1000, Loop = true, Offset = 250 } });
        var still = new ParticleSystem(Trail);
        Assert.Equal(0, system.PathTime);

        system.Start();
        still.Start();
        Assert.Equal(250, system.PathTime);
        for (var i = 0; i < 3; i++)
            system.Step(1000);
        still.Step(100);

        Assert.Equal(3250, system.PathTime);
        Assert.Equal(50, system.X, PathTolerance);
        Assert.Equal(100, still.PathTime);

        system.Start(1550);
        Assert.Equal(1800, system.PathTime);
        Assert.Equal(100, system.X, PathTolerance);
        Assert.Equal(60, system.Y, PathTolerance);
        system.Step(400);
        Assert.Equal(2200, system.PathTime);
        Assert.Equal(40, system.X, PathTolerance);
    }

    [Fact]
    public void OnAnOpenLoopingPathAttachedParticlesJumpWithTheOriginAndSpawnsInheritOnlyTheMoveAlongIt()
    {
        // Curviness 2 spaces a two-point path evenly, so its arc length has no sampling error.
        var line = new EmitterPath { Path = MotionPath.Through([(0, 0), (300, 400)], curviness: 2), Duration = 1000, Loop = true, Offset = 5 };
        var attached = new ParticleSystem(Straight with { Speed = (0, 0), Attached = true, Along = line });
        var inheriting = new ParticleSystem(Trail with { InheritVelocity = 1, Along = line });
        attached.Start();
        inheriting.Start();

        for (var i = 0; i < 10; i++)
        {
            attached.Step(150);
            inheriting.Step(150);
            Assert.Equal(attached.X, attached.Particles[0].X, 1e-9);
            Assert.Equal(attached.Y, attached.Particles[0].Y, 1e-9);
        }

        Assert.Equal(150, inheriting.Live);
        foreach (var p in inheriting.Particles)
        {
            Assert.Equal(.3, p.VelocityX, 1e-9);
            Assert.Equal(.4, p.VelocityY, 1e-9);
            var lap = (1505 - p.Age) % 1000 / 1000;
            Assert.Equal(300 * lap + .3 * p.Age, p.X, 1e-6);
            Assert.Equal(400 * lap + .4 * p.Age, p.Y, 1e-6);
        }
    }

    [Fact]
    public void ConstructorRejectsABadPathDurationAndInheritVelocity()
    {
        foreach (var duration in new[] { 0, -1, double.NaN, double.PositiveInfinity })
            Assert.Throws<ArgumentOutOfRangeException>("parameters", () => new ParticleSystem(Trail with { Along = new() { Path = Corner, Duration = duration } }));
        foreach (var offset in new[] { -1, double.NaN, double.PositiveInfinity })
            Assert.Throws<ArgumentOutOfRangeException>("parameters", () => new ParticleSystem(Trail with { Along = new() { Path = Corner, Duration = 1000, Offset = offset } }));
        foreach (var share in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            Assert.Throws<ArgumentOutOfRangeException>("parameters", () => new ParticleSystem(Trail with { InheritVelocity = share }));
        Assert.Throws<ArgumentException>("parameters", () => new ParticleSystem(Trail with { InheritVelocity = .5, Attached = true }));
    }


    [Fact]
    public void ClearRemovesLiveParticlesAtOnce()
    {
        var system = new ParticleSystem(Straight with { Burst = 10 });
        system.Start();

        system.Clear();

        Assert.Equal(0, system.Live);
        Assert.True(system.IsFinished);
    }

    private static ParticleState[] OldestFirst(ParticleSystem system) => [.. system.Particles.ToArray().OrderByDescending(p => p.Age)];

    private static void AssertEqual(IEnumerable<double> expected, IEnumerable<double> actual, double tolerance = 1e-9) =>
        Assert.Equal(expected, actual, (a, b) => Math.Abs(a - b) < tolerance);
}
