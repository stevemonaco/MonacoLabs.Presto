using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Tests;

/// <summary>The confetti, sparkle and burst recipes drawn into a window's shared particle overlay or a canvas of the app's own.</summary>
public sealed class ParticleRecipeTests : CompositorTestBase
{
    [AvaloniaFact]
    public void ConfettiLaunchesFromTheAnchorsCenterInTopLevelCoordinates()
    {
        var anchor = ShowAnchor();

        var effect = Recipes.Confetti(anchor, count: 8);
        Tick();

        Assert.Equal(2, effect.Systems.Count);
        Assert.All(effect.Systems, system => Assert.Equal((50d, 50d), (system.X, system.Y)));
        Assert.Equal(new Size(200, 200), Assert.Single(Overlays(anchor)).Bounds.Size);
    }

    [AvaloniaFact]
    public void OneOverlayIsSharedPerWindowAndRemovedOnceIdle()
    {
        var anchor = ShowAnchor();

        var first = Recipes.Burst(anchor, count: 4);
        var second = Recipes.Burst(anchor, count: 4);
        var overlay = Assert.Single(Overlays(anchor));
        Assert.False(overlay.IsHitTestVisible);
        Tick();
        Assert.False(first.Then().IsCompleted);
        Assert.True(Pump(() => first.Then().IsCompleted && second.Then().IsCompleted, 300), "the bursts never finished");

        RunUntil(() => false, max: ParticleOverlay.IdleTime - 100);
        Assert.Single(Overlays(anchor));
        RunUntil(() => Overlays(anchor).Length == 0, max: 200);
        Assert.Empty(Overlays(anchor));
    }

    [AvaloniaTheory]
    [InlineData("Confetti")]
    [InlineData("Sparkles")]
    [InlineData("Burst")]
    [InlineData("Disintegrate")]
    [InlineData("Assemble")]
    public void AFirstEffectFromInsideANestedLayerUsesTheWindowsWhichPlaysTheNextOneToo(string recipe)
    {
        var anchor = new TextBlock { Text = "OB", FontSize = 40, Foreground = Brushes.White };
        var manager = new VisualLayerManager { EnableOverlayLayer = true, Child = anchor, RenderTransform = new TranslateTransform(100, 80) };
        var panel = new Canvas { Children = { manager } };
        var window = new Window { Content = panel, Background = Brushes.Black, Width = 200, Height = 200 };
        window.Show();
        Tick();
        var slot = SlotOf(anchor).Inflate(1);

        var effect = Play(recipe, anchor);
        Tick();

        Assert.Empty(Overlays(anchor));
        var overlay = Assert.Single(Overlays(window));
        Assert.Equal(Matrix.Identity, overlay.TransformToVisual(window));
        var origins = effect.Formation?.Dots.ToArray().Select(dot => new Point(dot.TargetX, dot.TargetY)) ?? effect.Systems.Select(system => new Point(system.X, system.Y));
        Assert.All(origins, origin => Assert.True(slot.Contains(origin), $"a particle starts at {origin}, off {slot}"));

        var other = new Border { Width = 20, Height = 20 };
        panel.Children[0] = other;
        Tick();
        Assert.True(effect.Then().IsCompleted);
        AssertNothingDrawn(window);

        var later = Recipes.Burst(other, count: 4);
        TickFor(50);
        Assert.Same(overlay, Assert.Single(Overlays(window)));
        Assert.All(later.Systems, system => Assert.Equal(1, system.Live));
    }

    [AvaloniaFact]
    public void SparklesRunUntilStopped()
    {
        var anchor = ShowAnchor();

        var effect = Recipes.Sparkles(anchor, rate: 200);
        Pump(() => false, 10);
        Assert.False(effect.Then().IsCompleted);
        effect.Stop();

        Assert.True(Pump(() => effect.Then().IsCompleted, 300), "the sparkles never finished");
    }

    [AvaloniaFact]
    public void CancelClearsAndCompletesAtOnce()
    {
        var anchor = ShowAnchor();
        var effect = Recipes.Confetti(anchor);
        Tick();

        effect.Cancel();
        Tick();

        Assert.True(effect.Then().IsCompleted);
        Assert.All(effect.Systems, system => Assert.Equal(0, system.Live));
    }

    [AvaloniaTheory]
    [InlineData("died")]
    [InlineData("complete")]
    [InlineData("anchor")]
    [InlineData("reduced")]
    public async Task ThenOrCancelCompletesWhenTheLastParticleDiesOrOnComplete(string ending)
    {
        var (_, page, anchor, _) = ShowPage(into: false);
        Presto.Defaults.ReducedMotion = ending == "reduced";
        var effect = Recipes.Burst(anchor, count: 4);
        var wait = effect.ThenOrCancel();
        if (ending == "reduced")
        {
            Assert.True(wait.IsCompletedSuccessfully, "a reduced effect that emitted nothing left its wait pending");
            return;
        }
        Tick();
        using var abandon = new CancellationTokenSource();
        var abandoned = effect.ThenOrCancel(abandon.Token);
        abandon.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => abandoned);
        Assert.False(effect.Then().IsCompleted, "the token ended the effect");

        switch (ending)
        {
            case "died":
                Assert.True(Pump(() => wait.IsCompleted, 300), "the burst never finished");
                break;
            case "complete":
                _ = effect.Complete();
                break;
            default:
                page.IsVisible = false;
                Tick();
                break;
        }

        await wait;
        Assert.True(effect.ThenOrCancel().IsCompletedSuccessfully);
    }

    [AvaloniaTheory]
    [InlineData("cancel")]
    [InlineData("revert")]
    [InlineData("undo")]
    [InlineData("canvas")]
    public async Task ThenOrCancelIsCanceledByCancelRevertAndADetachedCanvas(string ending)
    {
        var (root, _, anchor, canvas) = ShowPage(into: true);
        var effect = Recipes.Confetti(anchor, into: canvas);
        Tick();
        var wait = effect.ThenOrCancel();

        switch (ending)
        {
            case "cancel":
                _ = effect.Cancel();
                break;
            case "revert":
                _ = effect.Revert();
                break;
            case "undo":
                effect.Undo();
                break;
            default:
                root.Children.Remove(canvas!);
                break;
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait);
        Assert.True(effect.Then().IsCompletedSuccessfully);
        Assert.True(effect.ThenOrCancel().IsCanceled);
    }

    [AvaloniaTheory]
    [InlineData("Confetti", false)]
    [InlineData("Confetti", true)]
    [InlineData("Sparkles", false)]
    [InlineData("Sparkles", true)]
    [InlineData("Burst", false)]
    [InlineData("Burst", true)]
    public void CompleteOnAnEmitterClearsAndCompletesAsCancelDoes(string recipe, bool drawn)
    {
        var anchor = ShowAnchor();
        var effect = Play(recipe, anchor);
        if (drawn)
            TickFor(50);

        effect.Complete();
        Assert.True(effect.Then().IsCompleted);
        Tick();
        Assert.All(effect.Systems, system => Assert.Equal(0, system.Live));

        effect.Complete();
        Play(ParticleOverlay.IdleTime + 100);
        Assert.Empty(Overlays(anchor));
    }

    [AvaloniaFact]
    public void UnderReducedMotionNothingSpawnsAndTheReducedFormPlays()
    {
        var anchor = ShowAnchor();
        Presto.Defaults.ReducedMotion = true;

        var effect = Recipes.Confetti(anchor, reduced: Presto.Build().Opacity(0.5).Duration(100));
        RunUntil(() => anchor.Opacity == 0.5);

        Assert.True(effect.Then().IsCompleted);
        Assert.Empty(Overlays(anchor));
        Assert.Equal(0.5, anchor.Opacity);
    }

    [AvaloniaFact]
    public void BurstOnACueEmitsFromItsTarget()
    {
        var anchor = ShowAnchor();
        var cue = new Cue();
        Animate.SetCue(anchor, cue);
        Animate.SetDoOnCue(anchor, (CueAction)new BurstExtension { Count = 4 }.ProvideValue(null!));

        cue.Raise();
        Tick();

        Assert.Single(Overlays(anchor));
    }

    [AvaloniaFact]
    public void BurstOnACuePassesItsDistance()
    {
        var anchor = new Border { Width = 20, Height = 20 };
        new Window { Content = anchor, Background = Brushes.Black, Width = 400, Height = 400 }.Show();
        Tick();
        var cue = new Cue();
        Animate.SetCue(anchor, cue);
        Animate.SetDoOnCue(anchor, (CueAction)new BurstExtension { Color = Colors.White, Distance = 150 }.ProvideValue(null!));

        cue.Raise();
        TickFor(200);

        var reach = Extent(anchor, pixel => pixel != Colors.Black)!.Value;
        Assert.True(reach.Width > 200, $"the sparks reach only {reach.Width} DIPs across");
    }

    [AvaloniaFact]
    public void BurstSparksStartOnTheEdgeOfAScaledAnchorAndTravelTheDistanceBeyondIt()
    {
        var anchor = new Border { Width = 200, Height = 100 };
        new Window { Content = new Viewbox { Width = 100, Child = anchor }, Width = 400, Height = 400 }.Show();
        Tick();
        var drawn = new Rect(anchor.Bounds.Size).TransformToAABB(anchor.TransformToVisual(TopLevel.GetTopLevel(anchor)!)!.Value);
        Assert.Equal(100, drawn.Width, 3);

        var effect = Recipes.Burst(anchor, count: 8, distance: 100);
        Tick();

        Assert.Equal(8, effect.Systems.Count);
        Assert.All(effect.Systems, system =>
        {
            var origin = new Point(system.X, system.Y);
            var onEdge = drawn.Inflate(0.01).Contains(origin) && !drawn.Deflate(0.01).Contains(origin);
            Assert.True(onEdge, $"a spark starts at {origin}, off the edge of {drawn}");
            var aim = Utils.DegToRad(system.Params.Angle);
            Vector outward = origin - drawn.Center;
            Assert.True(Math.Cos(aim) * outward.X + Math.Sin(aim) * outward.Y > 0, $"a spark at {origin} aims at {system.Params.Angle} degrees, into the anchor");
        });
        TickFor(Recipes.Tokens.Medium - 50);
        Assert.All(effect.Systems, system =>
        {
            var spark = Assert.Single(system.Particles.ToArray());
            Assert.InRange(new Vector(spark.X - system.X, spark.Y - system.Y).Length, 80, 110);
        });
    }

    [AvaloniaFact]
    public void BurstSkipsAFirstValueAndThrowsOffAControl()
    {
        var anchor = ShowAnchor();
        var action = (CueAction)new BurstExtension().ProvideValue(null!);

        action.Invoke(anchor, 1, first: true);
        Tick();

        Assert.Empty(Overlays(anchor));
        Assert.Throws<InvalidOperationException>(() => action.Invoke(new Visual(), 1, first: false));
    }

    [AvaloniaTheory]
    [InlineData("Confetti")]
    [InlineData("Sparkles")]
    [InlineData("Burst")]
    public void AnAnchorOutsideAWindowEmitsAndPlaysNothing(string recipe)
    {
        var anchor = new Border { Width = 40, Height = 20 };

        var effect = Play(recipe, anchor);
        Frames.Advance(1000, 16);

        Assert.True(effect.Then().IsCompleted);
        Assert.Empty(effect.Systems);
        Assert.Equal(1, anchor.Opacity);
        Assert.Null(anchor.RenderTransform);
    }

    [AvaloniaTheory]
    [InlineData(Edge.Left, 0, 100, 0, 200)]
    [InlineData(Edge.Top, 100, 0, 200, 0)]
    [InlineData(Edge.Right, 200, 100, 0, 200)]
    [InlineData(Edge.Bottom, 100, 200, 200, 0)]
    public void ConfettiFromAnEdgeLaunchesAlongItAndIntoTheWindow(Edge from, double x, double y, double width, double height)
    {
        var anchor = ShowAnchor();

        var effect = Recipes.Confetti(anchor, count: 8, from: from);
        Tick();

        Assert.Equal(2, effect.Systems.Count);
        Assert.All(effect.Systems, system =>
        {
            Assert.Equal((x, y), (system.X, system.Y));
            Assert.Equal((width, height), system.Params.Area);
            Assert.Equal(20, system.Params.Spread);
            var aim = Utils.DegToRad(system.Params.Angle);
            var inward = new Vector(100 - x, 100 - y);
            Assert.True(Math.Cos(aim) * inward.X + Math.Sin(aim) * inward.Y > 0, $"aimed at {system.Params.Angle} degrees, out of the window");
        });
    }

    [AvaloniaFact]
    public void TheRecipesDefaultToOneHundredTwentyConfettiThirtySparklesASecondAndTwentyFourBurstCircles()
    {
        var anchor = ShowAnchor();

        var confetti = Recipes.Confetti(anchor);
        var sparkles = Recipes.Sparkles(anchor);
        var burst = Recipes.Burst(anchor);
        Tick();

        Assert.Equal([90, 30], confetti.Systems.Select(system => system.Params.Burst));
        Assert.Equal(30, Assert.Single(sparkles.Systems).Params.Rate);
        Assert.Equal(24, burst.Systems.Sum(system => system.Params.Burst));
    }

    [AvaloniaFact]
    public void RevertClearsAndCompletesAtOnceAsCancelDoes()
    {
        var anchor = ShowAnchor();
        var effect = Recipes.Confetti(anchor);
        Tick();
        Assert.All(effect.Systems, system => Assert.True(system.Live > 0));

        effect.Revert();
        Tick();

        Assert.True(effect.Then().IsCompleted);
        Assert.All(effect.Systems, system => Assert.Equal(0, system.Live));
    }

    [AvaloniaFact]
    public void PauseFreezesOnlyItsOwnEffectAndResumeContinuesIt()
    {
        var anchor = ShowAnchor();
        var paused = Recipes.Sparkles(anchor, rate: 200);
        var running = Recipes.Sparkles(anchor, rate: 200);
        TickFor(100);

        paused.Pause();
        Tick();
        var frozen = Snapshot(paused);
        var moving = Snapshot(running);
        TickFor(100);

        Assert.Equal(frozen, Snapshot(paused));
        Assert.NotEqual(moving, Snapshot(running));

        paused.Resume();
        TickFor(50);
        Assert.NotEqual(frozen, Snapshot(paused));
    }

    [AvaloniaFact]
    public void ACompleteEffectIgnoresStopCancelPauseAndResume()
    {
        var outside = Recipes.Burst(new Border());
        outside.Stop();
        outside.Cancel();
        outside.Pause();
        outside.Resume();
        Assert.True(outside.Then().IsCompleted);

        var anchor = ShowAnchor();
        var effect = Recipes.Sparkles(anchor, rate: 200);
        TickFor(50);
        effect.Cancel();
        Tick();

        effect.Pause();
        Tick();
        Assert.All(effect.Systems, system => Assert.False(system.Paused));
    }

    [AvaloniaFact]
    public async Task AwaitingTheEffectCompletesAsThenDoes()
    {
        var anchor = ShowAnchor();
        var effect = Recipes.Burst(anchor, count: 4);
        Tick();
        var awaited = Await(effect);
        Assert.False(awaited.IsCompleted);

        Assert.True(Pump(() => effect.Then().IsCompleted, 300), "the burst never finished");
        await awaited;
        Assert.True(awaited.IsCompletedSuccessfully);

        static async Task Await(ParticleEffect effect) => await effect;
    }

    [AvaloniaFact]
    public async Task ThenNeverResumesInline()
    {
        var effect = Recipes.Burst(ShowAnchor(), count: 4);
        var uiThread = Environment.CurrentManagedThreadId;
        var inline = effect.Then().ContinueWith(_ => Environment.CurrentManagedThreadId == uiThread, TaskContinuationOptions.ExecuteSynchronously);

        _ = effect.Cancel();

        Assert.False(await inline);
    }

    [AvaloniaFact]
    public void TheEffectsMethodsReturnIt()
    {
        var effect = Recipes.Sparkles(ShowAnchor());

        Assert.Same(effect, effect.MoveTo(new Point(1, 2)));
        Assert.Same(effect, effect.Pause());
        Assert.Same(effect, effect.Resume());
        Assert.Same(effect, effect.Stop());
        Assert.Same(effect, effect.Complete());
        Assert.Same(effect, effect.Cancel());
        Assert.Same(effect, effect.Revert());
    }

    [AvaloniaFact]
    public async Task AwaitingAnEffectGivesIt()
    {
        var effect = Recipes.Burst(ShowAnchor(), count: 4);
        var (then, orCancel) = (effect.Then(), effect.ThenOrCancel());

        _ = effect.Complete();

        Assert.Same(effect, await then);
        Assert.Same(effect, await orCancel);
        Assert.Same(effect, await effect);
        Assert.Same(effect, await effect.ThenOrCancel());
    }

    [AvaloniaTheory]
    [InlineData("died")]
    [InlineData("complete")]
    [InlineData("cancel")]
    public void ThenRunsItsCallbackOnceHoweverTheEffectEnds(string ending)
    {
        var effect = Recipes.Burst(ShowAnchor(), count: 4);
        List<ParticleEffect> calls = [];
        Task? then = null;
        then = effect.Then(ended =>
        {
            Assert.False(then!.IsCompleted, "the task completed before the callback ran");
            calls.Add(ended.Cancel());
        });
        Tick();
        Assert.Empty(calls);

        if (ending == "died")
            Assert.True(Pump(() => calls.Count > 0, 300), "the burst never finished");
        else if (ending == "complete")
            effect.Complete();
        else
            effect.Cancel();

        Assert.Equal([effect], calls);
        Assert.True(then.IsCompletedSuccessfully);
        effect.Then(calls.Add);
        Assert.Equal([effect, effect], calls);
    }

    [AvaloniaFact]
    public void BurstFromAPointLaunchesARingFromIt()
    {
        var (_, canvas) = ShowScene(new ParticleScene());

        var effect = Recipes.Burst(canvas, new Rect(20, 30, 0, 0), count: 4);
        Tick();

        Assert.All(effect.Systems, system => Assert.Equal((20d, 30d), (system.X, system.Y)));
        Assert.Equal([0d, 90, 180, 270], effect.Systems.Select(system => Math.Round(system.Params.Angle, 6)));
    }

    [AvaloniaFact]
    public void BurstFromAnAreaStartsOnItsEdge()
    {
        var (_, canvas) = ShowScene(new ParticleScene());

        var effect = Recipes.Burst(canvas, new Rect(10, 20, 40, 20), count: 4);
        Tick();

        AssertOrigins([(50, 30), (30, 40), (10, 30), (30, 20)], effect);
    }

    [AvaloniaFact]
    public void BurstOfNoCirclesFromAnAreaIsAlreadyComplete() =>
        Assert.True(Recipes.Burst(new CompositorCanvas(), default, count: 0).Then().IsCompleted);

    [AvaloniaFact]
    public void AnAnchorInAZoomedAndPannedBoardEmitsIntoItsCanvasInCanvasCoordinates()
    {
        var (canvas, anchor) = ShowBoard();

        var burst = Recipes.Burst(anchor, count: 4, into: canvas);
        var confetti = Recipes.Confetti(anchor, into: canvas);
        var sparkles = Recipes.Sparkles(anchor, into: canvas);
        Tick();

        AssertOrigins([(70, 50), (50, 60), (30, 50), (50, 40)], burst);
        AssertOrigins([(50, 50), (50, 50)], confetti);
        AssertOrigins([(50, 50)], sparkles);
        Assert.Empty(Overlays(anchor));
    }

    [AvaloniaFact]
    public void SparklesFromAnAnchorOutsideAZoomedBoardCoverItsBoundsInCanvasCoordinates()
    {
        var (canvas, _) = ShowBoard();
        var outside = new Border { Width = 40, Height = 20 };
        ((Canvas)WindowOf(canvas).Content!).Children.Add(outside);
        Tick();

        var effect = Recipes.Sparkles(outside, into: canvas);
        Tick();

        AssertOrigins([(0, 0)], effect);
        var (width, height) = effect.Systems[0].Params.Area;
        Assert.Equal(20, width, 6);
        Assert.Equal(10, height, 6);
    }

    [AvaloniaTheory]
    [InlineData(Edge.Left, 0, 60, 0, 120)]
    [InlineData(Edge.Top, 80, 0, 160, 0)]
    [InlineData(Edge.Right, 160, 60, 0, 120)]
    [InlineData(Edge.Bottom, 80, 120, 160, 0)]
    public void ConfettiFromAnEdgeInACanvasUsesTheCanvassEdges(Edge from, double x, double y, double width, double height)
    {
        var (canvas, anchor) = ShowBoard();

        var anchored = Recipes.Confetti(anchor, from: from, into: canvas);
        var placed = Recipes.Confetti(canvas, new Rect(10, 10, 10, 10), from: from);
        Tick();

        Assert.All([.. anchored.Systems, .. placed.Systems], system =>
        {
            Assert.Equal((x, y), (system.X, system.Y));
            Assert.Equal((width, height), system.Params.Area);
        });
    }

    [AvaloniaFact]
    public void SparklesOverAnAreaCoverItUntilStopped()
    {
        var (_, canvas) = ShowScene(new ParticleScene());

        var effect = Recipes.Sparkles(canvas, new Rect(10, 20, 40, 20), rate: 200);
        TickFor(200);

        var system = Assert.Single(effect.Systems);
        Assert.Equal((30d, 30d), (system.X, system.Y));
        Assert.Equal((40d, 20d), system.Params.Area);
        Assert.True(system.Live > 0);
        effect.Stop();
        Assert.True(Pump(() => effect.Then().IsCompleted, 300), "the sparkles never finished");
    }

    [AvaloniaTheory]
    [InlineData("Confetti")]
    [InlineData("Sparkles")]
    [InlineData("Burst")]
    public void AnAnchorInAnotherWindowThanTheCanvasEmitsNothing(string recipe)
    {
        var (_, canvas) = ShowScene(new ParticleScene());
        var anchor = ShowAnchor();

        var effect = Play(recipe, anchor, canvas);
        Tick();

        Assert.True(effect.Then().IsCompleted);
        Assert.Empty(effect.Systems);
        Assert.Empty(Overlays(anchor));
    }

    [AvaloniaFact]
    public void UnderReducedMotionAnAreaEmitsNothingAndAnAnchorPlaysItsReducedForm()
    {
        var (canvas, anchor) = ShowBoard();
        Presto.Defaults.ReducedMotion = true;

        ParticleEffect[] effects =
        [
            Recipes.Confetti(canvas, new Rect(10, 10, 10, 10)),
            Recipes.Sparkles(canvas, new Rect(10, 10, 10, 10)),
            Recipes.Burst(canvas, new Rect(10, 10, 10, 10)),
            Recipes.Burst(anchor, reduced: Presto.Build().Opacity(0.5).Duration(100), into: canvas),
        ];
        RunUntil(() => anchor.Opacity == 0.5);

        Assert.All(effects, effect => Assert.True(effect.Then().IsCompleted));
        Assert.Equal(0, ((ParticleScene)canvas.Scene!).SystemCount);
        Assert.Equal(0.5, anchor.Opacity);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RunningSparklesStopOnceReducedMotionIsSetAndPlayNothing(bool area)
    {
        var anchor = ShowAnchor();
        var (_, canvas) = ShowScene(new ParticleScene());
        var effect = area
            ? Recipes.Sparkles(canvas, new Rect(10, 10, 40, 20), rate: 200)
            : Recipes.Sparkles(anchor, rate: 200, reduced: Presto.Build().Opacity(0.5).Duration(100));
        TickFor(100);

        Presto.Defaults.ReducedMotion = true;
        TickFor(50);

        Assert.True(LiveOf(effect) > 0, "the flip cleared the live sparkles instead of letting them finish");
        Assert.True(Pump(() => effect.Then().IsCompleted, 300), "the sparkles never stopped");
        Assert.Equal(1, anchor.Opacity);
    }

    [AvaloniaFact]
    public void StoppedSparklesStayStoppedWhenTheFlagClears()
    {
        var anchor = ShowAnchor();
        var effect = Recipes.Sparkles(anchor, rate: 200);
        TickFor(100);

        Presto.Defaults.ReducedMotion = true;
        Presto.Defaults.ReducedMotion = false;
        Assert.True(Pump(() => effect.Then().IsCompleted, 300), "the sparkles started again");
        TickFor(100);

        Assert.Equal(0, ((ParticleScene)Assert.Single(Overlays(anchor)).Scene!).Live);
    }

    [AvaloniaTheory]
    [InlineData("stop")]
    [InlineData("cancel")]
    [InlineData("complete")]
    [InlineData("anchor")]
    [InlineData("canvas")]
    [InlineData("flip")]
    public void ACompleteSparklesEffectHoldsNoSignalRegistration(string end)
    {
        var (root, page, anchor, canvas) = ShowPage(into: true);
        var effect = Recipes.Sparkles(anchor, rate: 200, into: canvas);
        TickFor(50);
        Assert.Single(ReducedMotionFollowers.Of(Presto.Engine));

        switch (end)
        {
            case "stop":
                effect.Stop();
                break;
            case "cancel":
                effect.Cancel();
                break;
            case "complete":
                effect.Complete();
                break;
            case "anchor":
                page.IsVisible = false;
                break;
            case "canvas":
                root.Children.Remove(canvas!);
                break;
            default:
                Presto.Defaults.ReducedMotion = true;
                break;
        }
        Assert.True(Pump(() => effect.Then().IsCompleted, 300), "the sparkles never ended");

        Assert.Empty(ReducedMotionFollowers.Of(Presto.Engine));
    }

    /// <summary>Every anchored recipe over the window's overlay and, where it takes one, into a canvas, its anchor hidden and detached.</summary>
    public static TheoryData<string, bool, bool> Anchored => new()
    {
        { "Confetti", false, false }, { "Confetti", true, false }, { "Confetti", false, true }, { "Confetti", true, true },
        { "Sparkles", false, false }, { "Sparkles", true, false }, { "Sparkles", false, true }, { "Sparkles", true, true },
        { "Burst", false, false }, { "Burst", true, false }, { "Burst", false, true }, { "Burst", true, true },
        { "Disintegrate", false, false }, { "Disintegrate", false, true },
        { "Assemble", false, false }, { "Assemble", false, true },
    };

    [AvaloniaTheory]
    [MemberData(nameof(Anchored))]
    public void AnEffectEndsWhenItsAnchorIsHiddenOrDetached(string recipe, bool into, bool detached)
    {
        var (root, page, anchor, canvas) = ShowPage(into);
        var effect = Play(recipe, anchor, canvas);
        TickFor(100);
        Assert.True(LiveOf(effect) > 0);

        if (detached)
            page.Children.Remove(anchor);
        else
            page.IsVisible = false;
        Assert.False(effect.Then().IsCompleted);
        Tick();

        Assert.True(effect.Then().IsCompleted);
        Assert.Equal(0, LiveOf(effect));
        AssertNothingDrawn(root);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AnAnchorShownAgainStartsNothing(bool into, bool detached)
    {
        var (root, page, anchor, canvas) = ShowPage(into);
        var effect = Recipes.Sparkles(anchor, rate: 200, into: canvas);
        TickFor(100);

        if (detached)
            root.Children.Remove(page);
        else
            page.IsVisible = false;
        Tick();
        if (detached)
            root.Children.Insert(0, page);
        else
            page.IsVisible = true;
        TickFor(100);

        Assert.True(effect.Then().IsCompleted);
        Assert.Equal(0, ((ParticleScene)(canvas ?? Assert.Single(Overlays(root))).Scene!).Live);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AnAnchorMovedToAnotherParentKeepsItsEffect(bool into, bool hiddenInstead)
    {
        var (root, page, anchor, canvas) = ShowPage(into);
        var effect = Recipes.Sparkles(anchor, rate: 200, into: canvas);
        TickFor(50);

        if (hiddenInstead)
        {
            page.IsVisible = false;
            page.IsVisible = true;
        }
        else
        {
            page.Children.Remove(anchor);
            root.Children.Add(anchor);
        }
        TickFor(100);
        Assert.False(effect.Then().IsCompleted);
        Assert.True(LiveOf(effect) > 0);

        root.IsVisible = false;
        Tick();
        Assert.True(effect.Then().IsCompleted);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AnAnchorShownInTheTurnOfTheCallGetsItsEffect(bool into, bool staysHidden)
    {
        var (root, page, anchor, canvas) = ShowPage(into);
        page.IsVisible = false;
        Tick();

        var effect = Recipes.Sparkles(anchor, rate: 200, into: canvas);
        page.IsVisible = !staysHidden;
        TickFor(100);

        Assert.Equal(staysHidden, effect.Then().IsCompleted);
        Assert.Equal(staysHidden, LiveOf(effect) == 0);
        if (staysHidden)
            AssertNothingDrawn(root);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFadedOrScrolledAwayAnchorKeepsItsEffect(bool scrolled)
    {
        var anchor = new Border { Width = 40, Height = 20 };
        var viewer = new ScrollViewer { Content = new StackPanel { Children = { anchor, new Border { Height = 1000 } } } };
        Show(viewer);
        Tick();
        var effect = Recipes.Sparkles(anchor, rate: 200);

        if (scrolled)
            viewer.Offset = new Vector(0, 500);
        else
            viewer.Opacity = 0;
        TickFor(100);

        if (scrolled)
            Assert.True(SlotOf(anchor).Bottom < 0);
        Assert.False(effect.Then().IsCompleted);
        Assert.True(LiveOf(effect) > 0);
    }

    [AvaloniaTheory]
    [InlineData("Assemble", false, 1)]
    [InlineData("Assemble", true, 1)]
    [InlineData("Disintegrate", false, 0)]
    public void AnAssembleWhoseBlockIsHiddenLeavesItShown(string recipe, bool closing, double opacity)
    {
        var (_, page, block, _) = ShowPage(into: false);
        var effect = Play(recipe, block);
        TickFor(50);
        if (closing)
        {
            Assert.True(Pump(() => effect.Fade is not null, 200), "the particles never settled");
            Frames.Advance(50);
            Assert.InRange(block.Opacity, 0.01, 0.99);
        }

        page.IsVisible = false;
        Tick();
        Assert.Equal(opacity, block.Opacity);

        page.IsVisible = true;
        Play(500);
        Assert.Equal(opacity, block.Opacity);
    }

    [AvaloniaFact]
    public async Task AwaitingAnEffectEndedByItsAnchorCompletesNormally()
    {
        var (_, page, anchor, _) = ShowPage(into: false);
        var sibling = new Border();
        page.Children.Add(sibling);
        var effect = Recipes.Confetti(anchor);
        Tick();
        var awaited = RemoveSiblingAfterwards();

        page.IsVisible = false;
        Tick();

        await awaited;
        Assert.Same(anchor, Assert.Single(page.Children));

        async Task RemoveSiblingAfterwards()
        {
            await effect;
            page.Children.Remove(sibling);
        }
    }

    [AvaloniaFact]
    public void EffectsWithoutAnAnchorIgnoreHiddenControls()
    {
        var (_, page, _, _) = ShowPage(into: false);
        var canvas = new CompositorCanvas();
        page.Children.Add(canvas);
        Tick();
        ParticleEffect[] effects =
        [
            Recipes.Sparkles(canvas, new Rect(10, 10, 40, 20)),
            canvas.Emit(new EmitterParams { Rate = 100 }, new Point(50, 50)),
            canvas.Launch(new ProjectileParams { From = new Point(0, 0), To = new Point(100, 100), Duration = 5000, Head = new() { Shape = ParticleShape.Circle, Size = 4, Color = Colors.White } }),
        ];

        page.IsVisible = false;
        TickFor(100);

        Assert.All(effects, effect => Assert.False(effect.Then().IsCompleted));
    }

    [AvaloniaTheory]
    [InlineData("finish", false)]
    [InlineData("finish", true)]
    [InlineData("stop", false)]
    [InlineData("stop", true)]
    [InlineData("cancel", false)]
    [InlineData("cancel", true)]
    public void ACompletedEffectLetsGoOfItsAnchor(string end, bool into)
    {
        var (root, _, anchor, canvas) = ShowPage(into);

        var effect = PlayToItsEnd(end, anchor, canvas);
        FlushAndCollect(WindowOf(root));

        Assert.False(effect.IsAlive);
        GC.KeepAlive(anchor);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference PlayToItsEnd(string end, Control anchor, CompositorCanvas? into)
    {
        var effect = end == "finish" ? Recipes.Burst(anchor, into: into) : Recipes.Sparkles(anchor, into: into);
        TickFor(100);
        if (end == "stop")
            effect.Stop();
        else if (end == "cancel")
            effect.Cancel();
        Assert.True(Pump(() => effect.Then().IsCompleted, 300), "the effect never ended");
        TickFor(50);
        return new WeakReference(effect);
    }

    [AvaloniaFact]
    public void TheReducedFormPlaysOnWhenItsAnchorIsHidden()
    {
        var (_, page, anchor, _) = ShowPage(into: false);
        Presto.Defaults.ReducedMotion = true;
        Recipes.Confetti(anchor, reduced: Presto.Build().Opacity(0.5).Duration(200));
        Play(50);

        page.IsVisible = false;
        Play(50);
        Assert.InRange(anchor.Opacity, 0.51, 0.99);
        Play(200);

        Assert.Equal(0.5, anchor.Opacity);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABurstPlaysOnItsAnchorInARightToLeftWindow(bool into)
    {
        var anchor = new Border { Width = 40, Height = 20 };
        Canvas.SetLeft(anchor, 30);
        Canvas.SetTop(anchor, 40);
        var canvas = into ? new CompositorCanvas { Scene = new ParticleScene(), Margin = new Thickness(10, 5, 20, 0), FlowDirection = FlowDirection.LeftToRight } : null;
        var root = new Panel { Children = { new Canvas { Children = { anchor } } } };
        if (canvas is not null)
            root.Children.Add(canvas);
        new Window { Content = root, Background = Brushes.Black, Width = 300, Height = 200, FlowDirection = FlowDirection.RightToLeft }.Show();
        Tick();

        var burst = Recipes.Burst(anchor, count: 4, color: Colors.White, into: canvas);
        Tick();

        var toWindow = (canvas ?? Assert.Single(Overlays(anchor))).TransformToVisual(WindowOf(anchor))!.Value;
        Assert.Equal(into ? Matrix.CreateTranslation(20, 5) : Matrix.Identity, toWindow);
        Assert.Equal([(230d, 50d), (250, 60), (270, 50), (250, 40)], burst.Systems.Select(system => (Math.Round(system.X + toWindow.M31, 6), Math.Round(system.Y + toWindow.M32, 6))));
        TickFor(50);
        var drawn = Extent(root, pixel => pixel != Colors.Black)!.Value;
        Assert.Equal(250, drawn.Center.X, 3d);
        Assert.Equal(50, drawn.Center.Y, 3d);
    }

    private static int LiveOf(ParticleEffect effect) => effect.Formation?.Count ?? effect.Systems.Sum(system => system.Live);

    private static void AssertNothingDrawn(Visual visual) => Assert.Equal(0, CountPixels(visual, new Rect(visual.Bounds.Size), Colors.Black));

    /// <summary>A black 200 × 200 window with a page holding white text and, for <paramref name="into"/>, a canvas over the page.</summary>
    private static (Panel Root, Panel Page, TextBlock Anchor, CompositorCanvas? Into) ShowPage(bool into)
    {
        var anchor = new TextBlock { Text = "OB", FontSize = 40, Foreground = Brushes.White };
        var page = new Panel { Children = { anchor } };
        var root = new Panel { Children = { page } };
        var canvas = into ? new CompositorCanvas() : null;
        if (canvas is not null)
            root.Children.Add(canvas);
        new Window { Content = root, Background = Brushes.Black, Width = 200, Height = 200 }.Show();
        Tick();
        return (root, page, anchor, canvas);
    }

    private static ParticleEffect Play(string recipe, Control anchor, CompositorCanvas? into = null) => recipe switch
    {
        "Confetti" => Recipes.Confetti(anchor, into: into),
        "Sparkles" => Recipes.Sparkles(anchor, into: into),
        "Disintegrate" => Recipes.Disintegrate((TextBlock)anchor),
        "Assemble" => Recipes.Assemble((TextBlock)anchor),
        _ => Recipes.Burst(anchor, into: into),
    };

    private static void AssertOrigins((double X, double Y)[] expected, ParticleEffect effect) =>
        Assert.Equal(expected, effect.Systems.Select(system => (Math.Round(system.X, 6), Math.Round(system.Y, 6))));

    /// <summary>A 160 × 120 canvas and an anchor at (30, 40, 40, 20) on a board zoomed 2× and moved by (20, 10).</summary>
    private static (CompositorCanvas Canvas, Border Anchor) ShowBoard()
    {
        var canvas = new CompositorCanvas { Scene = new ParticleScene(), Width = 160, Height = 120 };
        var anchor = new Border { Width = 40, Height = 20 };
        Canvas.SetLeft(anchor, 30);
        Canvas.SetTop(anchor, 40);
        var board = new Canvas
        {
            Children = { canvas, anchor },
            RenderTransformOrigin = RelativePoint.TopLeft,
            RenderTransform = new MatrixTransform(Matrix.CreateScale(2, 2) * Matrix.CreateTranslation(20, 10)),
        };
        new Window { Content = new Canvas { Children = { board } }, Width = 400, Height = 300 }.Show();
        Tick();
        return (canvas, anchor);
    }

    private static (int Live, double X, double Y)[] Snapshot(ParticleEffect effect) =>
        effect.Systems.Select(system => (system.Live, system.Live > 0 ? system.Particles[0].X : 0, system.Live > 0 ? system.Particles[0].Y : 0)).ToArray();

    private static Border ShowAnchor()
    {
        var anchor = new Border { Width = 40, Height = 20 };
        Canvas.SetLeft(anchor, 30);
        Canvas.SetTop(anchor, 40);
        new Window { Content = new Canvas { Children = { anchor } }, Width = 200, Height = 200 }.Show();
        Tick();
        return anchor;
    }
}
