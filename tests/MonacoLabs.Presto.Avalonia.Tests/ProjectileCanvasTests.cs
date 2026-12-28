using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Tests;

/// <summary><c>CompositorCanvas.Launch</c>: projectiles whose head, trail and impact run on the scene's clock.</summary>
public sealed class ProjectileCanvasTests : CompositorTestBase
{
    // What a Tick(Frame) moves the scene's clock by.
    private const double Step = Frame + .001;

    private static readonly EmitterParams Puff = new() { Speed = (0, 0), Lifetime = (100, 100), Seed = 1 };

    private static readonly ProjectileParams Shot = new()
    {
        From = new(10, 32),
        To = new(50, 32),
        Duration = 160,
        Head = new() { Shape = ParticleShape.Circle, Size = 6, Color = Colors.White },
    };

    [AvaloniaFact]
    public void TheHeadLeavesAfterTheDelayAndArrivesAtTheEndPointOnTheScenesClock()
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var landed = 0;
        var effect = canvas.Launch(Shot with { Delay = 48 }, _ => landed++);
        var head = effect.Systems;
        Arrive();

        for (var time = Step; time < 208; time += Step)
        {
            Tick(Frame);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, landed);
            Assert.Equal(time < 48 ? 0 : 1, head[0].Live);
            if (time < 48)
                continue;
            var particle = head[0].Particles[0];
            Assert.Equal(10 + (40 * (time - 48) / 160), particle.X, .01);
            Assert.Equal(32, particle.Y, .01);
            Assert.Equal((6, 1), (particle.Size, particle.Opacity));
        }

        Tick(Frame);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, landed);
        Assert.Equal((50, 32, 0), (head[0].X, head[0].Y, head[0].Live));
        Assert.True(effect.Then().IsCompleted);
    }

    [AvaloniaFact]
    public void TheHeadTurnsWithThePathAndTheTrailIsAimedFromItsHeadingAndLeftBehind()
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var down = MotionPath.Through([(32, 0), (32, 60)]);
        var trail = Puff with { Rate = 200, Speed = (.01, .01), Angle = 180, Spread = 0, Lifetime = (1000, 1000) };
        var effect = canvas.Launch(Shot with { Path = down, Trail = trail });
        Arrive();
        for (var i = 0; i < 5; i++)
            Tick(Frame);

        Assert.Equal(90, effect.Systems[1].Particles[0].Rotation, 6);
        var left = effect.Systems[0].Particles.ToArray();
        Assert.InRange(left.Length, 15, 16);
        Assert.All(left, particle =>
        {
            Assert.Equal(32, particle.X, 6);
            Assert.Equal(-.01, particle.VelocityY, 6);
            Assert.Equal((60 * ((5 * Step) - particle.Age) / 160) - (.01 * particle.Age), particle.Y, .01);
        });
    }

    [AvaloniaFact]
    public void TheEaseShapesTheFlight()
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var effect = canvas.Launch(Shot with { Ease = Eases.InQuad });
        Arrive();
        for (var i = 0; i < 5; i++)
            Tick(Frame);

        Assert.Equal(10 + (40 * Math.Pow(5 * Step / 160, 2)), effect.Systems[0].Particles[0].X, .01);
    }

    [AvaloniaFact]
    public void EachHeadArrivesOnceOnTheUIThreadWithItsProjectile()
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var salvo = Enumerable.Range(0, 3).Select(i => Shot with { Delay = i * 40 }).ToArray();
        var arrivals = new List<(ProjectileParams, bool)>();
        var effect = canvas.Launch(salvo.Select(shot => shot), shot => arrivals.Add((shot, Dispatcher.UIThread.CheckAccess())));

        Assert.True(Pump(() => effect.Then().IsCompleted, 30), "the salvo never completed");
        TickFor(100);

        Assert.Equal(salvo.Select(shot => (shot, true)), arrivals);
    }

    [AvaloniaFact]
    public void AHeadWithNoRoomInTheSceneStillArrives()
    {
        var (_, canvas) = ShowScene(new ParticleScene { MaxLive = 0 });
        var landed = 0;
        var effect = canvas.Launch(Shot, _ => landed++);

        Assert.True(Pump(() => effect.Then().IsCompleted, 30), "the effect never completed");
        Assert.Equal(1, landed);
    }

    [AvaloniaFact]
    public void TheImpactStartsAtTheEndPointAsTheHeadLands()
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var effect = canvas.Launch(Shot with { Impact = Puff with { Burst = 4 } });
        Arrive();

        Assert.True(Pump(() => effect.Systems[1].Live > 0, 20), "the impact never started");

        Assert.Equal(0, effect.Systems[0].Live);
        Assert.All(effect.Systems[1].Particles.ToArray(), particle =>
        {
            Assert.Equal((50, 32), (particle.X, particle.Y));
            Assert.Equal((10 * Step) - 160, particle.Age, 6);
        });
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheEffectCompletesOnceTheLastTrailOrImpactParticleHasDied(bool impact)
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var smoke = Puff with { Burst = 1, Lifetime = (400, 400) };
        var effect = canvas.Launch([Shot, impact ? Shot with { Impact = smoke } : Shot with { Trail = smoke }]);
        TickFor(240);
        Assert.False(effect.Then().IsCompleted);

        Assert.True(Pump(() => effect.Then().IsCompleted, 40), "the effect never completed");
        Assert.All(effect.Systems, system => Assert.True(system.IsFinished));
    }

    [AvaloniaFact]
    public void AStillPendingLaunchKeepsTheSceneAwakeAndTheEffectRunning()
    {
        var scene = new ParticleScene();
        var (_, canvas) = ShowScene(scene);
        var effect = canvas.Launch(Shot with { Delay = 400 });
        TickFor(300);

        Assert.Equal(0, scene.SystemCount);
        Assert.True(scene.Engine.IsRunning);
        Assert.False(effect.Then().IsCompleted);

        Assert.True(Pump(() => effect.Then().IsCompleted, 40), "the effect never completed");
        Tick(Frame);
        Assert.False(scene.Engine.IsRunning);
    }

    [AvaloniaTheory]
    [InlineData(100)]
    [InlineData(0)]
    public void PauseFreezesTheDelayAndTheFlightAndResumeContinuesThem(double delay)
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var effect = canvas.Launch(Shot with { Delay = delay });
        Arrive();
        TickFor(64);

        effect.Pause();
        Tick();
        var frozen = effect.Systems[0].Particles.ToArray();
        TickFor(400);
        Assert.Equal(frozen, effect.Systems[0].Particles.ToArray());
        Assert.False(effect.Then().IsCompleted);

        effect.Resume();
        Tick();
        TickFor(64);
        Assert.Equal(10 + (40 * ((8 * Step) - delay) / 160), effect.Systems[0].Particles[0].X, .01);
    }

    [AvaloniaFact]
    public void StopDropsPendingProjectilesAndEndsTrailsWhileHeadsInFlightLand()
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var shot = Shot with { Trail = Puff with { Rate = 500 }, Impact = Puff with { Rate = 500, Duration = 40 } };
        var late = shot with { Delay = 100 };
        var arrivals = new List<ProjectileParams>();
        var effect = canvas.Launch([shot, late], arrivals.Add);
        Tick();
        TickFor(64);

        effect.Stop();
        Tick();
        var live = effect.Systems[0].Live;
        TickFor(32);
        Assert.InRange(effect.Systems[0].Live, 1, live);
        Assert.Equal(1, effect.Systems[1].Live);

        Assert.True(Pump(() => effect.Systems[2].Live > 0, 20), "the impact never started");
        Assert.True(Pump(() => effect.Then().IsCompleted, 30), "the stopped effect never completed");
        Assert.Equal([shot], arrivals);
        Assert.Equal(50, effect.Systems[1].X);
        Assert.Equal(0, effect.Systems[4].X);
    }

    [AvaloniaFact]
    public void StopRightAfterALaunchWithoutDelayLetsItFly()
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var landed = 0;
        var effect = canvas.Launch(Shot, _ => landed++);
        effect.Stop();

        Assert.True(Pump(() => effect.Then().IsCompleted, 30), "the effect never completed");
        Assert.Equal(1, landed);
    }

    [AvaloniaTheory]
    [InlineData(0, false)]
    [InlineData(200, false)]
    [InlineData(0, true)]
    [InlineData(200, true)]
    public void CancelAndADetachClearEverythingAndNothingMoreArrives(double delay, bool detach)
    {
        var scene = new ParticleScene();
        var (panel, canvas) = ShowScene(scene);
        var landed = 0;
        var effect = canvas.Launch(Shot with { Delay = delay, Trail = Puff with { Rate = 500 }, Impact = Puff with { Burst = 4 } }, _ => landed++);
        TickFor(64);

        if (detach)
            panel.Children.Remove(canvas);
        else
            effect.Cancel();
        Assert.True(effect.Then().IsCompleted);
        Tick();
        if (detach)
            panel.Children.Add(canvas);
        TickFor(500);

        Assert.Equal((0, 0), (scene.Live, landed));
        Assert.False(scene.Engine.IsRunning);
    }

    [AvaloniaFact]
    public void ACancelAsTheHeadLandsSuppressesTheArrival()
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var landed = 0;
        var effect = canvas.Launch(Shot with { Impact = Puff with { Burst = 1 } }, _ => landed++);
        while (effect.Systems is not [_, { Live: 1 }])
            Tick(Frame);

        effect.Cancel();
        TickFor(100);

        Assert.Equal(0, landed);
    }

    [AvaloniaTheory]
    [InlineData(10, 40, 50, 40, 20, 30, 20)]
    [InlineData(50, 40, 10, 40, 20, 30, 20)]
    [InlineData(10, 40, 50, 40, -20, 30, 60)]
    [InlineData(10, 10, 40, 50, 10, 33, 24)]
    [InlineData(30, 10, 30, 50, 20, 50, 30)]
    [InlineData(30, 50, 30, 10, 20, 10, 30)]
    [InlineData(30, 30, 30, 30, 20, 30, 10)]
    [InlineData(10, 40, 50, 40, 0, 30, 40)]
    public void AnArcPassesThroughThePointThatFarAboveTheMiddleOfTheLine(double fromX, double fromY, double toX, double toY, double arc, double x, double y)
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var effect = canvas.Launch(Shot with { From = new(fromX, fromY), To = new(toX, toY), Arc = arc });
        Tick();

        var path = effect.Systems[0].Params.Along!.Path;
        path.Sample(path.Length / 2, out var midX, out var midY, out _);
        Assert.Equal((x, y), (Math.Round(midX, 3), Math.Round(midY, 3)));
        path.Sample(path.Length, out var endX, out var endY, out _);
        Assert.Equal((toX, toY), (endX, endY));
    }

    [AvaloniaFact]
    public void AProjectileThatGoesNowhereStaysPutAndLands()
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var effect = canvas.Launch(Shot with { To = Shot.From });
        Tick();
        TickFor(64);
        Assert.Equal((10, 32), (effect.Systems[0].Particles[0].X, effect.Systems[0].Particles[0].Y));

        Assert.True(Pump(() => effect.Then().IsCompleted, 30), "the effect never completed");
    }

    [AvaloniaFact]
    public void AnInvalidProjectileThrowsAtTheCallAndLaunchesNone()
    {
        var scene = new ParticleScene();
        var (_, canvas) = ShowScene(scene);

        Throws<ArgumentException>(Shot with { From = null });
        Throws<ArgumentException>(Shot with { To = null });
        foreach (var duration in new[] { 0, -1, double.NaN, double.PositiveInfinity })
            Throws<ArgumentOutOfRangeException>(Shot with { Duration = duration });
        foreach (var delay in new[] { -1, double.NaN, double.PositiveInfinity })
            Throws<ArgumentOutOfRangeException>(Shot with { Delay = delay });
        Throws<ArgumentException>(Shot with { Trail = Puff with { Attached = true } });
        Throws<ArgumentException>(Shot with { Trail = Puff with { Along = new() { Path = MotionPath.Through([(0, 0), (1, 1)]), Duration = 100 } } });
        Throws<ArgumentException>(Shot with { Impact = Puff with { Rate = 10 } });
        Throws<ArgumentException>(Shot with { Impact = Puff with { Rate = 10, Along = new() { Path = MotionPath.Through([(0, 0), (1, 1)]), Duration = 100, Loop = true } } });
        Throws<ArgumentOutOfRangeException>(Shot with { Impact = Puff with { Lifetime = (0, 0) } });
        Tick();

        Assert.Equal(0, scene.SystemCount);

        void Throws<T>(ProjectileParams bad) where T : Exception => Assert.Throws<T>(() => canvas.Launch([Shot, bad]));
    }

    [AvaloniaFact]
    public void ALaunchTreatsItsCanvasAsEmitDoes()
    {
        Assert.True(new CompositorCanvas().Launch([]).Then().IsCompleted);
        Assert.Throws<InvalidOperationException>(() => new CompositorCanvas { Scene = new ProbeScene() }.Launch(Shot));

        var canvas = new CompositorCanvas { Width = 64, Height = 64 };
        var effect = canvas.Launch(Shot);
        Assert.Empty(effect.Systems);
        Show(canvas);

        Assert.Equal(1, Assert.IsType<ParticleScene>(canvas.Scene).Live);
        Assert.True(Pump(() => effect.Then().IsCompleted, 30), "the effect never completed");
    }

    [AvaloniaFact]
    public void LaunchIgnoresReducedMotion()
    {
        Presto.Defaults.ReducedMotion = true;
        var (_, canvas) = ShowScene(new ParticleScene());

        var effect = canvas.Launch(Shot);
        Tick();

        Assert.Equal(1, effect.Systems[0].Live);
    }

    [AvaloniaFact]
    public void MoveToLeavesProjectilesOnTheirPaths()
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var effect = canvas.Launch(Shot with { Impact = Puff with { Burst = 1 } });
        effect.MoveTo(new Point(0, 0));

        Assert.True(Pump(() => effect.Systems is [_, { Live: 1 }], 20), "the impact never started");
        Assert.Equal((50, 32), (effect.Systems[1].X, effect.Systems[1].Y));
    }

    /// <summary>Hands a launch to the idle scene, whose first step after it takes no time.</summary>
    private static void Arrive()
    {
        Tick();
        Tick(Frame);
    }
}
