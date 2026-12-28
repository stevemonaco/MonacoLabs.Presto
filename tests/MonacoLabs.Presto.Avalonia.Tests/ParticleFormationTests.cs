using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Text;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="ParticleFormation"/>s held on points in a <see cref="ParticleScene"/>, and <see cref="Recipes.Disintegrate"/> and <see cref="Recipes.Assemble"/> built on them.</summary>
public sealed class ParticleFormationTests : CompositorTestBase
{
    private static readonly Point[] Line = [new(10, 32), new(20, 32), new(30, 32), new(40, 32)];

    [AvaloniaFact]
    public void AFormationSpringsOntoItsPointsAndDrawsThere()
    {
        var (scene, canvas) = ShowScene();
        ParticleFormation? formation = null;

        canvas.Invoke<ParticleScene>(s => formation = s.AddFormation(Line, Line.Select(p => p + new Vector(0, 25)).ToArray(), Colors.White, 4, null, null));
        Tick();
        Assert.All(formation!.Dots.ToArray(), d => Assert.True(d.Y > 50));

        Assert.True(Pump(() => AtTargets(formation), 120), "the formation never reached its points");
        Assert.Equal(4, scene.Live);
        Assert.True(CountPixels(canvas, new Rect(8, 30, 4, 4), Colors.Black) > 0, "nothing drew on the first point");
    }

    [AvaloniaFact]
    public void ARepelPointPushesOnlyTheParticlesWithinItsRadius()
    {
        var (_, canvas) = ShowScene();
        ParticleFormation? formation = null;
        canvas.Invoke<ParticleScene>(s => formation = s.AddFormation(Line, Colors.White));
        Tick();

        canvas.Invoke<ParticleScene>(_ =>
        {
            formation!.Repel = new Point(8, 32);
            formation.RepelRadius = 15;
        });
        TickFor(1000);

        var dots = formation!.Dots.ToArray();
        Assert.True(dots[0].X > 12, $"the particle 2 DIPs from the repel point sits at {dots[0].X}");
        Assert.True(dots[1].X > 20.5, $"the particle 12 DIPs from the repel point sits at {dots[1].X}");
        Assert.Equal(30, dots[2].X, 0.01);
        Assert.Equal(40, dots[3].X, 0.01);

        canvas.Invoke<ParticleScene>(_ => formation.Repel = null);
        Assert.True(Pump(() => AtTargets(formation), 120), "the particles never sprang back");
    }

    [AvaloniaFact]
    public void DurationScalesTheSpringInTime()
    {
        var down = Line.Select(p => p + new Vector(0, 150)).ToArray();
        var (slow, fast) = (new ParticleScene().AddFormation(Line, Colors.White), new ParticleScene().AddFormation(Line, Colors.White));
        fast.Duration = 200;
        slow.Retarget(down);
        fast.Retarget(down);

        for (var t = 0; t < 10; t++)
            slow.Step(16);
        // Half the step at half the duration integrates the same curve in half the time.
        for (var t = 0; t < 10; t++)
            fast.Step(8);

        Assert.Equal(slow.Dots[0].Y, fast.Dots[0].Y, 6);
        Assert.Throws<ArgumentOutOfRangeException>(() => fast.Duration = 0);
    }

    [AvaloniaFact]
    public void SweepSetsParticlesOffLeftToRight()
    {
        var formation = new ParticleScene().AddFormation(Line, Colors.White);

        formation.Retarget(Line.Select(p => p + new Vector(0, 100)).ToArray(), FormationTransition.Sweep);
        for (var t = 0; t < 4; t++)
            formation.Step(16);

        var dots = formation.Dots.ToArray().OrderBy(d => d.TargetX).ToArray();
        Assert.True(dots[0].Y > 32, "the leftmost particle has not set off");
        Assert.Equal(32, dots[^1].Y);
    }

    [AvaloniaFact]
    public void BurstThrowsEveryParticleOutwardBeforeItGathers()
    {
        var square = new Point[] { new(0, 0), new(100, 0), new(100, 100), new(0, 100) };
        var formation = new ParticleScene().AddFormation(square, Colors.White);

        formation.Retarget(square, FormationTransition.Burst);
        for (var t = 0; t < 6; t++)
            formation.Step(16);

        Assert.All(formation.Dots.ToArray(), d => Assert.True(Point.Distance(new Point(d.X, d.Y), new Point(50, 50)) > Point.Distance(new Point(0, 0), new Point(50, 50))));
    }

    [AvaloniaFact]
    public void SwarmPairsBySeededShuffleRatherThanDistance()
    {
        var row = Enumerable.Range(0, 40).Select(i => new Point(i * 10, 0)).ToArray();
        var (first, second) = (new ParticleScene().AddFormation(row, Colors.White), new ParticleScene().AddFormation(row, Colors.White));

        first.Retarget(row, FormationTransition.Swarm);
        second.Retarget(row, FormationTransition.Swarm);

        var targets = first.Dots.ToArray().Select(d => d.TargetX).ToArray();
        Assert.Equal(targets, second.Dots.ToArray().Select(d => d.TargetX));
        Assert.Contains(targets.Select((x, i) => (x, i)), t => t.x != row[t.i].X);
        Assert.Equal(row.Select(p => p.X).Order(), targets.Order());
    }

    [AvaloniaFact]
    public void RetargetPairsAsAFullNearestScanWouldWithTiesToTheLowerIndex()
    {
        var random = new Random(7);
        Point Next() => new(Math.Round(random.NextDouble() * 400), Math.Round(random.NextDouble() * 120));
        var from = Enumerable.Range(0, 1500).Select(_ => Next()).ToArray();
        var to = Enumerable.Range(0, 1200).Select(_ => Next()).Concat(from.Take(50)).ToArray();
        var formation = new ParticleScene().AddFormation(from, Colors.White);

        formation.Retarget(to);

        var taken = new bool[from.Length];
        var expected = new Point?[from.Length];
        foreach (var point in to)
        {
            var (nearest, best) = (-1, double.MaxValue);
            for (var i = 0; i < from.Length; i++)
            {
                var distance = ((Vector)(from[i] - point)).SquaredLength;
                if (!taken[i] && distance < best)
                    (nearest, best) = (i, distance);
            }
            if (nearest < 0)
                continue;
            taken[nearest] = true;
            expected[nearest] = point;
        }
        var dots = formation.Dots.ToArray();
        for (var i = 0; i < from.Length; i++)
        {
            if (expected[i] is { } target)
                Assert.Equal(target, new Point(dots[i].TargetX, dots[i].TargetY));
        }
    }

    [AvaloniaFact]
    public void RetargetPairsNearestAndSpawnsOrFadesTheDifference()
    {
        var (scene, canvas) = ShowScene();
        ParticleFormation? formation = null;
        canvas.Invoke<ParticleScene>(s => formation = s.AddFormation(Line, Colors.White));
        Tick();

        Point[] six = [new(41, 40), new(31, 40), new(21, 40), new(11, 40), new(50, 50), new(55, 50)];
        canvas.Invoke<ParticleScene>(_ => formation!.Retarget(six));
        Tick();
        var dots = formation!.Dots.ToArray();
        Assert.Equal(6, formation.Count);
        Assert.Equal([11d, 21, 31, 41, 50, 55], dots.Select(d => d.TargetX));
        Assert.All(dots[4..], d => Assert.True(d.Opacity < 1));
        Assert.True(Pump(() => AtTargets(formation), 120), "the retargeted formation never settled");

        canvas.Invoke<ParticleScene>(_ => formation.Retarget(six[..2]));
        Tick();
        Assert.Equal(6, scene.Live);
        Pump(() => false, (int)(ParticleFormation.FadeTime / Frame) + 2);
        Assert.Equal(2, formation.Count);

        canvas.Invoke<ParticleScene>(_ => formation.Retarget([]));
        Pump(() => false, (int)(ParticleFormation.FadeTime / Frame) + 2);
        Assert.Equal(0, scene.Live);
    }

    [AvaloniaFact]
    public void FormationsCountAgainstTheSceneCap()
    {
        var scene = new ParticleScene { MaxLive = 10 };
        var (_, canvas) = ShowScene(scene);
        ParticleFormation? formation = null;
        var points = Enumerable.Range(0, 15).Select(i => new Point(i * 4, 10)).ToArray();

        canvas.Invoke<ParticleScene>(s => formation = s.AddFormation(points, Colors.White));
        canvas.Invoke<ParticleScene>(s => s.Add(new EmitterParams { Burst = 5, Lifetime = (60000, 60000) }, new Point(32, 32)));
        Tick();
        Assert.Equal(10, formation!.Count);
        Assert.Equal(10, scene.Live);

        canvas.Invoke<ParticleScene>(_ => formation.Retarget([.. points, .. points]));
        Tick();
        Assert.Equal(10, scene.Live);
    }

    [AvaloniaFact]
    public void ACappedFormationThinsItsPointsEvenly()
    {
        var row = Enumerable.Range(0, 40).Select(i => new Point(i * 4, 0)).ToArray();
        var formation = new ParticleScene { MaxLive = 10 }.AddFormation(row, Colors.White);

        Assert.Equal(Enumerable.Range(0, 10).Select(i => i * 16d), formation.Dots.ToArray().Select(d => d.TargetX));

        formation.Retarget(row.Select(p => p + new Vector(0, 50)).ToArray());

        Assert.Equal(10, formation.Count);
        Assert.Equal(Enumerable.Range(0, 10).Select(i => i * 16d), formation.Dots.ToArray().Select(d => d.TargetX).Order());
    }

    [AvaloniaFact]
    public void DisintegrateHidesTheBlockAndBlowsItsFillPointsAway()
    {
        var block = ShowText();
        var letters = new Rect(block.TranslatePoint(default, TopLevel.GetTopLevel(block)!)!.Value, block.Bounds.Size);

        var effect = Recipes.Disintegrate(block);
        Tick();

        Assert.Equal(0, block.Opacity);
        var dots = effect.Formation!.Dots.ToArray();
        Assert.True(dots.Length > 20, $"{dots.Length} particles");
        Assert.All(dots, d => Assert.True(letters.Inflate(4).Contains(new Point(d.X, d.Y)), $"({d.X}, {d.Y}) is off the letters"));
        TickFor(Recipes.Tokens.Long);
        Assert.Contains(effect.Formation.Dots.ToArray(), d => !letters.Inflate(10).Contains(new Point(d.X, d.Y)));

        Assert.True(Pump(() => effect.Then().IsCompleted, 200), "the particles never faded out");
        Assert.Equal(0, block.Opacity);
    }

    [AvaloniaFact]
    public void AssembleConvergesOnTheLettersThenShowsTheBlock()
    {
        var block = ShowText();

        var effect = Recipes.Assemble(block);
        Tick();

        Assert.Equal(0, block.Opacity);
        Assert.True(effect.Formation!.Count > 20);
        Assert.True(Pump(() => effect.Then().IsCompleted, 200), "the particles never settled and faded");
        RunUntil(() => block.Opacity == 1);
        Assert.Equal(1, block.Opacity);
    }

    [AvaloniaTheory]
    [InlineData(700)]
    [InlineData(2500)]
    public void AssembleGivenADurationLastsExactlyThatLong(double duration)
    {
        var block = ShowText();

        var effect = Recipes.Assemble(block, duration);

        Assert.InRange(Length(effect), duration, duration + Latency);
        RunUntil(() => block.Opacity == 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => Recipes.Assemble(block, ParticleFormation.FadeTime));
    }

    [AvaloniaFact]
    public void SettleBySnapsAStragglerOntoItsPointAtTheDeadline()
    {
        var formation = new ParticleScene().AddFormation(Line, Line.Select(p => p + new Vector(0, 1500)).ToArray(), Colors.White, 4, () => { }, null);
        formation.SettleBy(200);
        Assert.Equal(200, formation.Duration);

        for (var t = 0; t < 12; t++)
            Assert.Null(formation.Step(16));
        Assert.Contains(formation.Dots.ToArray(), d => Math.Abs(d.Y - d.TargetY) > 0.5 || Math.Abs(d.VelocityY) > 0.02);
        Assert.NotNull(formation.Step(16));

        Assert.True(AtTargets(formation));
        Assert.All(formation.Dots.ToArray(), d => Assert.Equal((0d, 0d, 1d), (d.VelocityX, d.VelocityY, d.Opacity)));
        for (var t = 0; t < 18; t++)
            formation.Step(16);
        Assert.Equal(4, formation.Count);
        formation.Step(16);
        Assert.Equal(0, formation.Count);
    }

    [AvaloniaFact]
    public void DisintegrateGivenADurationLastsExactlyThatLongAndTravelsAsFar()
    {
        var (slow, fast) = (ShowText(), ShowText());
        var full = 2 * Recipes.Tokens.Long;

        var slowEffect = Recipes.Disintegrate(slow);
        TickFor(64 * Frame);
        var slowTravel = Travel(slowEffect.Formation!);
        Assert.True(Pump(() => slowEffect.Then().IsCompleted, 200), "the default disintegration never finished");
        var fastEffect = Recipes.Disintegrate(fast, full / 2);
        TickFor(32 * Frame);
        var fastTravel = Travel(fastEffect.Formation!);

        Assert.True(slowTravel > 10, $"the particles moved {slowTravel} DIPs");
        Assert.InRange(fastTravel, 0.85 * slowTravel, 1.15 * slowTravel);
        Assert.InRange(32 * Frame + Length(fastEffect), full / 2, full / 2 + Latency);
        Assert.Throws<ArgumentOutOfRangeException>(() => Recipes.Disintegrate(fast, 0));

        static double Travel(ParticleFormation formation) => formation.Dots.ToArray().Average(d => d.X - d.TargetX);
    }

    [AvaloniaTheory]
    [InlineData(190)]
    [InlineData(30)]
    public void DisintegratesParticlesStartOnTheLettersOfAScaledBlock(double width)
    {
        var (block, letters, scale) = ShowScaled(width, layered: true);

        var effect = Recipes.Disintegrate(block);
        Tick();

        var formation = effect.Formation!;
        Assert.Equal(Math.Max(2, block.FontSize * scale / 24), formation.Size, 6);
        AssertCovers(letters, Extent(block, Colors.Teal)!.Value, formation.Size);
        var window = WindowOf(block);
        Assert.Equal(Matrix.Identity, Assert.Single(Overlays(window)).TransformToVisual(window));
    }

    [AvaloniaTheory]
    [InlineData(190)]
    [InlineData(30)]
    public void AssemblesParticlesConvergeOnTheLettersOfAScaledBlock(double width)
    {
        var (block, letters, scale) = ShowScaled(width, layered: false);

        var effect = Recipes.Assemble(block);
        Tick();
        var formation = effect.Formation!;
        Assert.Equal(Math.Max(2, block.FontSize * scale / 24), formation.Size, 6);
        Assert.True(Pump(() => effect.Fade is not null, 200), "the particles never settled");

        var points = formation.Dots.ToArray().Select(d => new Point(d.X, d.Y)).ToArray();
        var around = new Rect(new Point(points.Min(p => p.X), points.Min(p => p.Y)), new Point(points.Max(p => p.X), points.Max(p => p.Y)));
        AssertCovers(letters, around, formation.Size);
    }

    [AvaloniaFact]
    public void AnUnscaledBlocksParticlesAreItsFillPointsAsWideAsTheirSpacing()
    {
        var block = ShowText();
        block.FontSize = 72;
        Tick();
        var origin = SlotOf(block).Position;
        var first = GlyphPoints.Sample(PrestoAvalonia.GlyphOutline(block, 0), 3, GlyphSampling.Fill);

        var effect = Recipes.Disintegrate(block);
        Tick();

        var formation = effect.Formation!;
        Assert.Equal(3, formation.Size);
        Assert.Equal(first.Select(p => origin + p), formation.Dots[..first.Count].ToArray().Select(d => new Point(d.TargetX, d.TargetY)));
    }
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void StartingAgainMidEffectCancelsTheFirst(bool disintegrate)
    {
        var block = ShowText();
        var first = disintegrate ? Recipes.Disintegrate(block) : Recipes.Assemble(block);
        TickFor(Recipes.Tokens.Short);

        var second = disintegrate ? Recipes.Disintegrate(block) : Recipes.Assemble(block);
        Tick();

        Assert.True(first.Then().IsCompleted);
        Assert.Equal(0, first.Formation!.Count);
        Assert.True(second.Formation!.Count > 20);
        Assert.Equal(0, block.Opacity);
        Assert.True(Pump(() => second.Then().IsCompleted, 200), "the second effect never finished");
        RunUntil(() => block.Opacity == (disintegrate ? 0 : 1));
    }

    [AvaloniaFact]
    public async Task ASecondDisintegrateCancelsTheFirstsThenOrCancel()
    {
        var block = ShowText();
        var first = Recipes.Disintegrate(block);
        TickFor(Recipes.Tokens.Short);
        var wait = first.ThenOrCancel();

        var second = Recipes.Disintegrate(block);
        Tick();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait);
        Assert.False(second.ThenOrCancel().IsCompleted, "the second effect's wait ended with the first");
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReducedTheBlockFadesAndNothingSpawns(bool disintegrate)
    {
        var block = ShowText();
        Presto.Defaults.ReducedMotion = true;

        var effect = disintegrate ? Recipes.Disintegrate(block) : Recipes.Assemble(block);
        Frames.Advance(Recipes.Tokens.Short / 2);

        Assert.True(effect.Then().IsCompleted);
        Assert.Empty(Overlays(block));
        Assert.InRange(block.Opacity, 0.01, 0.99);
        RunUntil(() => block.Opacity is 0 or 1);
        Assert.Equal(disintegrate ? 0 : 1, block.Opacity);
    }

    [AvaloniaFact]
    public void PauseAndResumeFreezeAndContinueAFormationAndStopLeavesItRunning()
    {
        var block = ShowText();
        var effect = Recipes.Disintegrate(block);
        TickFor(Recipes.Tokens.Long / 2);

        effect.Pause();
        Tick();
        var frozen = effect.Formation!.Dots.ToArray();
        TickFor(200);
        Assert.Equal(frozen, effect.Formation.Dots.ToArray());

        effect.Resume();
        effect.Stop();
        TickFor(50);
        Assert.NotEqual(frozen, effect.Formation.Dots.ToArray());
        Assert.False(effect.Then().IsCompleted);
        Assert.True(Pump(() => effect.Then().IsCompleted, 200), "the stopped formation never finished");
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancelAndRevertRemoveAFormationsParticles(bool revert)
    {
        var block = ShowText();
        var effect = Recipes.Assemble(block);
        Tick();
        Assert.True(effect.Formation!.Count > 20);

        if (revert)
            effect.Revert();
        else
            effect.Cancel();
        Tick();

        Assert.True(effect.Then().IsCompleted);
        Assert.Equal(0, effect.Formation.Count);
    }

    [AvaloniaTheory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void CompleteRemovesTheParticlesAndLeavesTheBlockInItsEndState(bool disintegrate, bool drawn)
    {
        var block = ShowText();
        var effect = disintegrate ? Recipes.Disintegrate(block) : Recipes.Assemble(block);
        if (drawn)
            TickFor(Recipes.Tokens.Short);
        double? seen = null;
        effect.Then(_ => seen = block.Opacity);

        effect.Complete();
        Assert.True(effect.Then().IsCompleted);
        Assert.Equal(disintegrate ? 0 : 1, block.Opacity);
        Assert.Equal(block.Opacity, seen);
        Tick();
        Assert.Equal(0, effect.Formation!.Count);

        Presto.Set(block, b => b.Opacity(0.5));
        effect.Complete();
        Play(500);
        Assert.Equal(0.5, block.Opacity);
    }

    [AvaloniaFact]
    public void CompleteAndCancelEndAssemblesClosingFade()
    {
        var (completed, canceled) = (ShowText(), ShowText());
        ParticleEffect[] effects = [Recipes.Assemble(completed), Recipes.Assemble(canceled)];
        Assert.True(Pump(() => effects.All(effect => effect.Fade is not null), 200), "the particles never settled");
        Frames.Advance(50);
        var opacity = canceled.Opacity;
        Assert.InRange(opacity, 0.01, 0.99);

        effects[0].Complete();
        effects[1].Cancel();
        Assert.Equal(1, completed.Opacity);
        Presto.Set(completed, b => b.Opacity(0.5));
        Play(500);

        Assert.All(effects, effect => Assert.True(effect.Then().IsCompleted));
        Assert.Equal(0.5, completed.Opacity);
        Assert.Equal(opacity, canceled.Opacity);
    }

    [AvaloniaFact]
    public void PauseHoldsAssemblesClosingFade()
    {
        var block = ShowText();
        var effect = Recipes.Assemble(block);
        Assert.True(Pump(() => effect.Fade is not null, 200), "the particles never settled");
        Frames.Advance(50);

        effect.Pause();
        var opacity = block.Opacity;
        Play(500);
        Assert.Equal(opacity, block.Opacity);

        effect.Resume();
        Play(500);
        Assert.Equal(1, block.Opacity);
        Assert.True(effect.Then().IsCompleted);
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void PauseResumeAndCompleteReachTheReducedFade(bool disintegrate)
    {
        var block = ShowText();
        Presto.Defaults.ReducedMotion = true;
        var effect = disintegrate ? Recipes.Disintegrate(block) : Recipes.Assemble(block);
        Frames.Advance(50);

        effect.Pause();
        var opacity = block.Opacity;
        Assert.InRange(opacity, 0.01, 0.99);
        Frames.Advance(50);
        Assert.Equal(opacity, block.Opacity);

        effect.Resume();
        Frames.Advance(16);
        Assert.NotEqual(opacity, block.Opacity);

        effect.Complete();
        Assert.Equal(disintegrate ? 0 : 1, block.Opacity);
    }

    /// <summary>Shows a teal "OB" scaled to <paramref name="width"/> by a <see cref="Viewbox"/>, with the box its letters are drawn in and their scale.</summary>
    private static (TextBlock Block, Rect Letters, double Scale) ShowScaled(double width, bool layered)
    {
        var block = new TextBlock { Text = "OB", FontSize = 40, Foreground = Brushes.Teal };
        ShowWhite(new Viewbox { Child = layered ? new VisualLayerManager { Child = block } : block, Width = width });
        return (block, Extent(block, Colors.Teal)!.Value, width / block.Bounds.Width);
    }

    private static void AssertCovers(Rect letters, Rect particles, double size)
    {
        Assert.Equal(letters.Left, particles.Left, size);
        Assert.Equal(letters.Top, particles.Top, size);
        Assert.Equal(letters.Right, particles.Right, size);
        Assert.Equal(letters.Bottom, particles.Bottom, size);
    }
    private static (ParticleScene Scene, CompositorCanvas Canvas) ShowScene(ParticleScene? scene = null)
    {
        scene ??= new ParticleScene();
        var canvas = new CompositorCanvas { Scene = scene, Width = 64, Height = 64 };
        new Window { Content = canvas, Background = Brushes.Black, Width = 64, Height = 64 }.Show();
        Tick();
        return (scene, canvas);
    }

    // Frames lost reaching the render thread, to its first zero step, to steps that overrun a time, and posting back.
    private const double Latency = 5 * Frame;

    /// <summary>Ticks a <see cref="Frame"/> at a time until <paramref name="effect"/> completes, and returns how long that took.</summary>
    private static double Length(ParticleEffect effect)
    {
        var elapsed = 0d;
        for (; !effect.Then().IsCompleted && elapsed < 10000; elapsed += Frame)
            Tick(Frame);
        return elapsed;
    }

    private static bool AtTargets(ParticleFormation formation)
    {
        foreach (var dot in formation.Dots)
        {
            if (Math.Abs(dot.X - dot.TargetX) + Math.Abs(dot.Y - dot.TargetY) > 0.1)
                return false;
        }
        return true;
    }
}
