using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="CompositorCanvasExtensions"/>: particle effects started from the UI thread in a canvas of the app's own.</summary>
public sealed class ParticleCanvasTests : CompositorTestBase
{
    private static readonly EmitterParams Still = new()
    {
        Speed = (0, 0),
        Size = new(8, 8),
        Opacity = new(1, 1),
        Lifetime = (60000, 60000),
        Burst = 1,
        Seed = 1,
    };

    private static readonly EmitterParams Stream = Still with { Burst = 0, Rate = 200, Speed = (0.02, 0.02), Lifetime = (200, 200) };

    private static readonly Point Origin = new(32, 32);

    [AvaloniaFact]
    public void OriginsAreInCanvasCoordinatesUnderAScaledAndMovedParent()
    {
        var canvas = new CompositorCanvas { Scene = new ParticleScene(), Width = 64, Height = 64 };
        var board = new Border
        {
            Child = canvas,
            RenderTransformOrigin = RelativePoint.TopLeft,
            RenderTransform = new MatrixTransform(Matrix.CreateScale(2, 2) * Matrix.CreateTranslation(20, 10)),
        };
        new Window { Content = new Canvas { Children = { board } }, Background = Brushes.Black, Width = 200, Height = 200 }.Show();
        Tick();

        var effect = canvas.Emit([(Still, new Point(10, 10)), (Still, new Point(40, 30))]);
        Pump(() => false, 3);

        Assert.Equal([(10d, 10d), (40d, 30d)], effect.Systems.Select(system => (system.X, system.Y)));
        var drawn = Extent(canvas, pixel => pixel != Colors.Black)!.Value;
        Assert.InRange(drawn.Left, 31, 33);
        Assert.InRange(drawn.Top, 21, 23);
        Assert.InRange(drawn.Right, 107, 109);
        Assert.InRange(drawn.Bottom, 77, 79);
    }

    [AvaloniaFact]
    public void ThenCompletesOnceTheLastSystemFinishes()
    {
        var (_, canvas) = ShowScene(new ParticleScene());

        var effect = canvas.Emit([(Still with { Lifetime = (100, 100) }, Origin), (Still with { Lifetime = (400, 400) }, Origin)]);
        TickFor(250);
        Assert.True(effect.Systems[0].IsFinished);
        Assert.False(effect.Then().IsCompleted);

        Assert.True(Pump(() => effect.Then().IsCompleted, 30), "the effect never completed");
    }

    [AvaloniaFact]
    public void AnEmptyListIsAlreadyComplete() =>
        Assert.True(new CompositorCanvas().Emit([]).Then().IsCompleted);

    [AvaloniaFact]
    public void StopLetsTheLiveParticlesFinish()
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var effect = canvas.Emit(Stream, Origin);
        TickFor(100);

        effect.Stop();
        Tick();
        Assert.True(effect.Systems[0].Live > 0);
        Assert.False(effect.Then().IsCompleted);

        Assert.True(Pump(() => effect.Then().IsCompleted, 30), "the stopped effect never finished");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancelAndCompleteClearTheParticlesAtOnce(bool complete)
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var effect = canvas.Emit(Stream, Origin);
        TickFor(100);

        if (complete)
            effect.Complete();
        else
            effect.Cancel();

        Assert.True(effect.Then().IsCompleted);
        Tick();
        Assert.Equal(0, effect.Systems[0].Live);
    }

    [AvaloniaFact]
    public void PauseFreezesOnlyItsOwnEffectAndResumeContinuesIt()
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var paused = canvas.Emit(Stream, Origin);
        var running = canvas.Emit(Stream, Origin);
        TickFor(100);

        paused.Pause();
        Tick();
        var frozen = paused.Systems[0].Particles.ToArray();
        var moving = running.Systems[0].Particles.ToArray();
        TickFor(100);
        Assert.Equal(frozen, paused.Systems[0].Particles.ToArray());
        Assert.NotEqual(moving, running.Systems[0].Particles.ToArray());

        paused.Resume();
        TickFor(50);
        Assert.NotEqual(frozen, paused.Systems[0].Particles.ToArray());
    }

    [AvaloniaFact]
    public void ACanvasWithAnotherSceneThrowsAndOneWithNoneGetsAParticleScene()
    {
        Assert.Throws<InvalidOperationException>(() => new CompositorCanvas { Scene = new OtherScene() }.Emit(Still, Origin));

        var (_, canvas) = Show(new CompositorCanvas { Width = 64, Height = 64 });
        canvas.Emit(Still, Origin);
        Tick();

        Assert.Equal(1, Assert.IsType<ParticleScene>(canvas.Scene).Live);
    }

    [AvaloniaFact]
    public void ParticlesEmittedBeforeAttachStartOnAttach()
    {
        var scene = new ParticleScene();
        var canvas = new CompositorCanvas { Scene = scene, Width = 64, Height = 64 };

        var effect = canvas.Emit(Still with { Lifetime = (100, 100) }, Origin);
        Assert.Empty(effect.Systems);
        Show(canvas);

        Assert.Equal(1, scene.Live);
        Assert.False(effect.Then().IsCompleted);
        Assert.True(Pump(() => effect.Then().IsCompleted, 30), "the effect never completed");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DetachingTheCanvasCompletesItsEffectsAndAttachingAgainShowsNoneOfThem(bool paused)
    {
        var scene = new ParticleScene();
        var (panel, canvas) = ShowScene(scene);
        var effect = canvas.Emit(Still, Origin);
        Tick();
        if (paused)
            effect.Pause();

        panel.Children.Remove(canvas);
        Assert.True(effect.Then().IsCompleted);
        effect.Resume();
        Tick();
        panel.Children.Add(canvas);
        Tick();

        Assert.Equal(0, scene.Live);
        Assert.True(Pump(() => scene.SystemCount == 0, 3), "the canceled system was kept");
    }

    [AvaloniaFact]
    public void AnEmitAwaitingADetachedEffectPlaysOnTheNextAttach()
    {
        var (panel, canvas) = ShowScene(new ParticleScene());
        ParticleEffect? next = null;
        _ = Repeat();
        Tick();

        panel.Children.Remove(canvas);
        Tick();
        Assert.False(next!.Then().IsCompleted);
        panel.Children.Add(canvas);

        Assert.True(Pump(() => next.Then().IsCompleted, 30), "the second effect never finished");

        async Task Repeat()
        {
            await canvas.Emit(Still, Origin);
            next = canvas.Emit(Still with { Lifetime = (100, 100) }, Origin);
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReplacingTheSceneCompletesItsEffects(bool attached)
    {
        var canvas = new CompositorCanvas { Scene = new ParticleScene(), Width = 64, Height = 64 };
        if (attached)
            Show(canvas);
        var effect = canvas.Emit(Still, Origin);
        if (attached)
            Tick();
        Assert.False(effect.Then().IsCompleted);

        var next = new ParticleScene();
        canvas.Scene = next;

        Assert.True(effect.Then().IsCompleted);
        if (attached)
            Tick();
        else
            Show(canvas);
        Assert.Equal(0, next.Live);
    }

    [AvaloniaFact]
    public void RevertingAControlScopeCancelsItsEffectsAndLeavesOthersRunning()
    {
        var (panel, canvas) = ShowScene(new ParticleScene());
        ParticleEffect emitted = null!, recipe = null!;
        var scope = PrestoAvalonia.CreateScope(panel);
        scope.Execute(_ =>
        {
            emitted = canvas.Emit(Still, Origin);
            recipe = Recipes.Sparkles(canvas);
        });
        var outside = canvas.Emit(Still, Origin);
        Tick();

        scope.Revert();
        Tick();

        Assert.True(emitted.Then().IsCompleted);
        Assert.True(recipe.Then().IsCompleted);
        Assert.Equal(0, emitted.Systems[0].Live);
        Assert.False(outside.Then().IsCompleted);
        Assert.Equal(1, outside.Systems[0].Live);
    }

    [AvaloniaFact]
    public void AScopeDropsCompletedEffects()
    {
        var canvas = new CompositorCanvas();
        var scope = new Scope();

        scope.Execute(_ =>
        {
            canvas.Emit([]);
            Assert.Equal(0, scope.RevertibleCount);
            for (var i = 0; i < 31; i++)
                canvas.Emit(Still, Origin).Cancel();
            canvas.Emit(Still, Origin);
        });

        Assert.Equal(1, scope.RevertibleCount);
    }

    [AvaloniaFact]
    public void EmitIgnoresReducedMotion()
    {
        Presto.Defaults.ReducedMotion = true;
        var (_, canvas) = ShowScene(new ParticleScene());

        var effect = canvas.Emit(Still, Origin);
        Tick();

        Assert.Equal(1, effect.Systems[0].Live);
    }

    [AvaloniaFact]
    public void AnEmitterMovedEveryFrameLeavesNoGapInItsTrail()
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var effect = canvas.Emit(Still with { Burst = 0, Rate = 1000 }, new Point(0, 32));
        Tick();

        for (var i = 1; i <= 8; i++)
        {
            effect.MoveTo(new Point(i * 8, 32));
            Tick(Frame);
        }
        Tick(Frame);

        Assert.Equal(64, effect.Systems[0].X);
        var trail = effect.Systems[0].Particles.ToArray().Select(particle => particle.X).Append(0).Append(64).Order().ToArray();
        Assert.All(trail.Zip(trail.Skip(1), (a, b) => b - a), gap => Assert.InRange(gap, 0, .501));
    }

    [AvaloniaFact]
    public void MoveToMovesEveryEmitterExceptOnesRidingAPath()
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var riding = Still with { Along = new() { Path = MotionPath.Through([(0, 0), (10, 0)]), Duration = 10 } };
        var effect = canvas.Emit([(Still, Origin), (Still with { Attached = true }, Origin), (riding, Origin)]);
        Tick();

        effect.MoveTo(new Point(50, 40));
        Tick(Frame);
        Tick(Frame);

        Assert.Equal([(50, 40), (50, 40), (10, 0)], effect.Systems.Select(system => (system.X, system.Y)));
        Assert.Equal([(32, 32), (50, 40), (0, 0)], effect.Systems.Select(system => (system.Particles[0].X, system.Particles[0].Y)));
    }

    [AvaloniaFact]
    public void MoveToDoesNothingOnACompletedEffect()
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var effect = canvas.Emit(Still, Origin);
        Tick();
        effect.Cancel();

        effect.MoveTo(new Point(50, 40));
        Tick(Frame);

        Assert.Equal(32, effect.Systems[0].X);
    }

    [AvaloniaFact]
    public void AnEffectEmittedInStepWithAnotherRidesItsPathClockPlusItsOffset()
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var lap = new EmitterPath { Path = MotionPath.Through([(0, 0), (100, 0)]), Duration = 1000, Loop = true };
        var lead = canvas.Emit([(Still, Origin), (Still with { Along = lap }, Origin)]);
        TickFor(300);

        var rider = canvas.Emit([(Still, Origin), (Still with { Along = lap with { Offset = 250 } }, Origin)], lead);
        TickFor(900);

        var leadTime = lead.Systems[1].PathTime;
        Assert.InRange(leadTime, 1100, 1300);
        Assert.Equal(leadTime + 250, rider.Systems[1].PathTime, 9);
        Assert.Equal((leadTime + 250) % 1000 / 10, rider.Systems[1].X, 2);
        Assert.InRange(rider.Systems[0].PathTime, 800, 1000);
    }

    [AvaloniaFact]
    public void InStepWithACompleteEffectOrOneOffAPathStartsAtTheOffset()
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var riding = Still with { Along = new() { Path = MotionPath.Through([(0, 0), (100, 0)]), Duration = 1000, Loop = true, Offset = 250 } };
        var offPath = canvas.Emit(Still, Origin);
        var complete = canvas.Emit(riding, Origin);
        TickFor(300);
        complete.Cancel();

        var plain = canvas.Emit(riding, Origin);
        var besideOffPath = canvas.Emit(riding, Origin, offPath);
        var besideComplete = canvas.Emit(riding, Origin, complete);
        TickFor(100);

        Assert.InRange(plain.Systems[0].PathTime, 300, 400);
        Assert.Equal(plain.Systems[0].PathTime, besideOffPath.Systems[0].PathTime);
        Assert.Equal(plain.Systems[0].PathTime, besideComplete.Systems[0].PathTime);
    }

    [AvaloniaFact]
    public void InStepWithAnEffectOfAnotherCanvasThrows()
    {
        var scene = new ParticleScene();
        var (_, canvas) = ShowScene(scene);
        var elsewhere = new CompositorCanvas().Emit(Still, Origin);

        Assert.Throws<ArgumentException>(() => canvas.Emit(Still, Origin, elsewhere));
        Assert.Throws<ArgumentException>(() => canvas.Emit([(Still, Origin)], elsewhere));
        Tick();

        Assert.Equal(0, scene.SystemCount);
    }

    private sealed class OtherScene : CompositorScene
    {
        protected override void OnRender(ImmediateDrawingContext context, Size size)
        {
        }
    }
}
