using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using MonacoLabs.Presto.Compositor;

namespace MonacoLabs.Presto.Tests;

/// <summary><see cref="TimelineExtensions.AddEffect"/>: particle effects started, paused, completed and undone by a timeline.</summary>
public sealed class TimelineEffectTests : CompositorTestBase
{
    private const double Start = 100;
    private const double Before = 0.6;

    private readonly List<ParticleEffect> _effects = [];
    private TextBlock _block = null!;

    private ParticleEffect Latest => _effects[^1];

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void PlayingPastThePositionStartsTheEffect(bool disintegrate)
    {
        var timeline = Show(disintegrate).Add(new TimerParams { Duration = 500 }, 0);
        Play(Start - 20);
        Assert.Empty(_effects);
        Assert.Equal(Before, _block.Opacity);

        Play(40);

        Assert.False(Assert.Single(_effects).Then().IsCompleted);
        Assert.True(Latest.Formation!.Count > 20);
        Assert.Equal(0, _block.Opacity);
        Assert.Equal(500, timeline.Duration);
    }

    [AvaloniaFact]
    public void PausingAndResumingTheTimelineFreezesAndContinuesTheEffect()
    {
        var timeline = Show(disintegrate: false).Add(new TimerParams { Duration = 5000 }, 0);
        Play(Start + 100);

        timeline.Pause();
        Tick();
        var frozen = Latest.Formation!.Dots.ToArray();
        Play(200);
        Assert.Equal(frozen, Latest.Formation.Dots.ToArray());

        timeline.Resume();
        Play(50);
        Assert.NotEqual(frozen, Latest.Formation.Dots.ToArray());
        Play(2000);
        Assert.True(Assert.Single(_effects).Then().IsCompleted);
        Assert.Equal(1, _block.Opacity);
    }

    [AvaloniaFact]
    public void ATimelinePausedByACallbackAtThePositionStartsTheEffectOnResume()
    {
        Show(null);
        var timeline = Presto.CreateTimeline().Call(timeline => timeline.Pause(), Start);
        timeline.AddEffect(() => Create(false), Start).Add(new TimerParams { Duration = 500 }, 0);
        Play(300);
        Assert.Empty(_effects);

        timeline.Resume();
        Play(20);

        Assert.Single(_effects);
    }

    [AvaloniaFact]
    public void APausePointAtThePositionStartsTheEffectOnResume()
    {
        var timeline = Show(disintegrate: false).AddPause(Start).Add(new TimerParams { Duration = 500 }, 0);
        Play(300);
        Assert.True(timeline.Paused);
        Assert.Empty(_effects);

        timeline.Resume();
        Play(20);

        Assert.Single(_effects);
    }

    [AvaloniaTheory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void CompletingTheTimelineShowsTheEndState(bool disintegrate, bool started)
    {
        var timeline = Show(disintegrate).Add(new TimerParams { Duration = 500 }, 0);
        Play(started ? Start + 50 : Start - 50);
        Assert.Equal(started, _effects.Count == 1);

        timeline.Complete();

        AssertEnded(disintegrate);
    }

    [AvaloniaTheory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public void SeekingPastThePositionShowsTheEndState(bool started, bool mute, bool backwards)
    {
        var timeline = Show(disintegrate: false).Add(new TimerParams { Duration = 500 }, 0);
        if (started)
            Play(backwards ? 300 : Start + 50);

        timeline.Seek(250, mute);

        AssertEnded(disintegrate: false);
        Play(500);
        Assert.Single(_effects);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void SeekingBackBeforeThePositionUndoesTheEffectAndPlayingOnStartsANewOne(bool mute, bool ended)
    {
        var timeline = Show(disintegrate: true).Add(new TimerParams { Duration = 5000 }, 0);
        Play(ended ? 3000 : Start + 50);
        Assert.Equal(ended, Latest.Then().IsCompleted);

        timeline.Seek(50, mute);

        Assert.Equal(Before, _block.Opacity);
        Assert.False(_block.IsAnimating(Visual.OpacityProperty));
        Tick();
        Assert.Equal(0, Latest.Formation!.Count);
        Assert.True(Latest.Then().IsCompleted);

        Play(100);
        Assert.Equal(2, _effects.Count);
        Assert.False(Latest.Then().IsCompleted);
        Assert.Equal(0, _block.Opacity);
    }

    [AvaloniaTheory]
    [InlineData(false, Start)]
    [InlineData(true, Start)]
    [InlineData(false, 0)]
    public void SeekingToTheEndAndBackBeforePlayingLeavesNothingBehind(bool mute, double position)
    {
        Show(null);
        var timeline = Presto.CreateTimeline(new() { Autoplay = false }).AddEffect(() => Create(false), position);

        timeline.Seek(timeline.Duration, mute).Seek(0, mute);
        Assert.Equal(Before, _block.Opacity);
        Assert.True(Latest.Then().IsCompleted);

        timeline.Play();
        Play(Start + 20);
        Assert.Equal(2, _effects.Count);
        Assert.False(Latest.Then().IsCompleted);
    }

    [AvaloniaFact]
    public void AnEffectStillRunningWhenTheTimelineEndsFinishesByItself()
    {
        var timeline = Show(disintegrate: false);
        Assert.Equal(Start, timeline.Duration);
        Play(Start + 50);
        Assert.True(timeline.Completed);
        Assert.False(Assert.Single(_effects).Then().IsCompleted);

        Play(2000);

        Assert.True(Assert.Single(_effects).Then().IsCompleted);
        Assert.Equal(1, _block.Opacity);
    }

    [AvaloniaFact]
    public void CompletingAnEndedTimelineCompletesTheEffectStillRunning()
    {
        var timeline = Show(disintegrate: false);
        Play(Start + 50);
        Assert.True(timeline.Completed);

        timeline.Complete();

        AssertEnded(disintegrate: false);
    }

    [AvaloniaFact]
    public void ADurationReservesRoomAndASeekIntoItShowsTheEndState()
    {
        Show(null);
        var timeline = Presto.CreateTimeline(new() { Autoplay = false }).AddEffect(() => Create(false, 400), Start, duration: 400);
        Assert.Equal(Start + 400, timeline.Duration);

        timeline.Seek(Start);
        Assert.Empty(_effects);
        timeline.Seek(Start + 200);

        AssertEnded(disintegrate: false);
    }

    [AvaloniaTheory]
    [InlineData(Start)]
    [InlineData(0)]
    public void ALoopingTimelineRestartsTheEffectEachIteration(double position)
    {
        Show(null);
        Presto.CreateTimeline(new() { Loop = 2 }).AddEffect(() => Create(true), position).Add(new TimerParams { Duration = 300 }, 0);
        Play(250);
        Assert.Single(_effects);

        Play(300);
        Assert.Equal(2, _effects.Count);
        Assert.True(_effects[0].Then().IsCompleted);
        Assert.Equal(0, _effects[0].Formation!.Count);
        Play(300);

        Assert.Equal(3, _effects.Count);
        Assert.False(Latest.Then().IsCompleted);
    }

    [AvaloniaFact]
    public void AnIterationPlayedBackwardsShowsTheEndStateAndThenUndoesIt()
    {
        Show(null);
        Presto.CreateTimeline(new() { Loop = 1, Alternate = true }).AddEffect(() => Create(true), Start).Add(new TimerParams { Duration = 300 }, 0);
        Play(350);
        Assert.True(Assert.Single(_effects).Then().IsCompleted);
        Assert.Equal(0, _block.Opacity);

        Play(200);

        Assert.Single(_effects);
        Assert.Equal(Before, _block.Opacity);
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RevertingTheTimelineOrItsScopeUndoesTheEffect(bool scoped, bool ended)
    {
        Show(null);
        Timeline timeline = null!;
        var scope = Presto.CreateScope().Add(_ => timeline = Presto.CreateTimeline().AddEffect(() => Create(false), Start));
        if (!ended)
            timeline.Add(new TimerParams { Duration = 500 }, 0);
        Play(Start + 50);
        Assert.Equal(ended, timeline.Completed);

        if (scoped)
            scope.Revert();
        else
            timeline.Revert();

        Assert.Equal(Before, _block.Opacity);
        Assert.False(_block.IsAnimating(Visual.OpacityProperty));
        Assert.True(Assert.Single(_effects).Then().IsCompleted);
        Tick();
        Assert.Equal(0, Latest.Formation!.Count);
        Play(ParticleOverlay.IdleTime + 100);
        Assert.Empty(Overlays(_block));
        Assert.Equal(Before, _block.Opacity);
    }

    [AvaloniaTheory]
    [InlineData("Seek")]
    [InlineData("Revert")]
    [InlineData("Loop")]
    public void UndoingTwoEffectsOnOneBlockGivesBackTheOpacityItHadBeforeTheFirst(string undo)
    {
        Show(null);
        var timeline = Presto.CreateTimeline(new() { Loop = undo == "Loop" ? 1 : 0 })
            .AddEffect(() => Create(true), 100)
            .AddEffect(() => Create(false), 2000)
            .Add(new TimerParams { Duration = 2500 }, 0);
        timeline.Seek(1000);
        Assert.Equal(0, _block.Opacity);
        timeline.Seek(2300);
        Assert.Equal(2, _effects.Count);
        Assert.Equal(1, _block.Opacity);

        if (undo == "Seek")
        {
            timeline.Seek(0);
        }
        else if (undo == "Revert")
        {
            timeline.Revert();
        }
        else
        {
            timeline.Resume();
            Play(250);
            Assert.Equal(1, timeline.CurrentIteration);
        }

        Assert.Equal(Before, _block.Opacity);
        Assert.False(_block.IsAnimating(Visual.OpacityProperty));
        Assert.Equal(2, _effects.Count);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancelingTheTimelineCompletesTheEffectRatherThanLeaveItFrozen(bool paused)
    {
        var timeline = Show(disintegrate: false).Add(new TimerParams { Duration = 500 }, 0);
        Play(Start + 50);
        if (paused)
            timeline.Pause();

        timeline.Cancel();

        AssertEnded(disintegrate: false);
    }

    [AvaloniaFact]
    public void ATimelinePausedByItsTargetsLeavingTheTreeCompletesTheEffect()
    {
        Show(disintegrate: false).Add(_block, b => b.X(50).Duration(500), 0);
        Play(Start + 50);

        ((Panel)_block.Parent!).Children.Remove(_block);

        Assert.True(Assert.Single(_effects).Then().IsCompleted);
        Tick();
        Assert.Equal(0, Latest.Formation!.Count);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTimelinesOwnFadesOfTheBlockSurviveTheEffect(bool reduced)
    {
        Show(null);
        Presto.Defaults.ReducedMotion = reduced;
        var timeline = Presto.CreateTimeline(new() { Defaults = new() { Ease = "linear" } })
            .Add(_block, b => b.Opacity(from: 0, to: 0.5).Duration(200), 0)
            .AddEffect(() => Create(false), 300)
            .Add(_block, b => b.Opacity(from: 1, to: 0).Duration(200), 600);
        Play(50);

        foreach (var (time, opacity) in ((double, double)[])[(900, 0), (700, 0.5), (250, 0.5), (100, 0.25), (500, 1), (250, 0.5), (700, 0.5), (0, 0)])
        {
            timeline.Seek(time);
            Assert.Equal(opacity, _block.Opacity, 4);
        }
        timeline.Revert();
        Assert.Equal(Before, _block.Opacity);
    }

    [AvaloniaFact]
    public void AssemblesClosingFadeLeavesTheTimelinesOwnFadeWhole()
    {
        Show(null);
        var timeline = Presto.CreateTimeline()
            .Add(_block, b => b.Opacity(from: 0, to: 0.5).Duration(2000).Ease("linear"), 0)
            .AddEffect(() => Create(false, 1500), 2100, duration: 1500);
        timeline.Seek(2090);
        Play(1800);
        Assert.Equal(1, _block.Opacity);

        timeline.Seek(1500);

        Assert.Equal(0.375, _block.Opacity, 4);
    }

    [AvaloniaFact]
    public void ReducedTheTimelinePausesAndResumesTheFade()
    {
        Presto.Defaults.ReducedMotion = true;
        var timeline = Show(disintegrate: false).Add(new TimerParams { Duration = 500 }, 0);
        Play(Start + 50);

        timeline.Pause();
        var opacity = _block.Opacity;
        Assert.InRange(opacity, 0.01, 0.99);
        Play(100);
        Assert.Equal(opacity, _block.Opacity);

        timeline.Resume();
        Play(300);
        Assert.Equal(1, _block.Opacity);
        Assert.Empty(Overlays(_block));
    }

    [AvaloniaTheory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void ReducedTheTimelineCompletesAndUndoesTheFade(bool disintegrate, bool started)
    {
        Presto.Defaults.ReducedMotion = true;
        var timeline = Show(disintegrate).Add(new TimerParams { Duration = 500 }, 0);
        Play(started ? Start + 50 : Start - 50);

        timeline.Seek(250);
        Assert.Equal(disintegrate ? 0 : 1, _block.Opacity);
        timeline.Seek(50);
        Assert.Equal(Before, _block.Opacity);
        timeline.Complete();
        Assert.Equal(disintegrate ? 0 : 1, _block.Opacity);
        timeline.Revert();
        Assert.Equal(Before, _block.Opacity);

        Play(300);
        Assert.Equal(Before, _block.Opacity);
        Assert.Equal(2, _effects.Count);
    }

    [AvaloniaFact]
    public void AnEmitterIsCanceledByACompleteAndSpawnsNothingWhenSoughtPast()
    {
        Show(null);
        var timeline = Presto.CreateTimeline().AddEffect(() => Track(Recipes.Confetti(_block)), Start).Add(new TimerParams { Duration = 500 }, 0);
        Play(Start + 50);
        Assert.All(Latest.Systems, system => Assert.True(system.Live > 0));

        timeline.Complete();
        timeline.Seek(0);
        timeline.Seek(250);
        Tick();

        Assert.Equal(2, _effects.Count);
        Assert.All(_effects.SelectMany(effect => effect.Systems), system => Assert.Equal(0, system.Live));
        Assert.Equal(Before, _block.Opacity);
    }

    [AvaloniaFact]
    public void AnEffectEndedByItsAnchorLeavesTheTimelinePlaying()
    {
        var timeline = Show(disintegrate: false).Add(new TimerParams { Duration = 500 }, 0);
        var page = (Panel)_block.Parent!;
        Play(Start + 50);

        page.IsVisible = false;
        Play(50);
        Assert.True(Latest.Then().IsCompleted);
        Assert.Equal(1, _block.Opacity);
        Assert.False(timeline.Completed);
        Play(500);
        Assert.True(timeline.Completed);
        Assert.Single(_effects);

        page.IsVisible = true;
        timeline.Seek(50);
        Assert.Equal(Before, _block.Opacity);
        timeline.Play();
        Play(100);
        Assert.Equal(2, _effects.Count);
        Assert.False(Latest.Then().IsCompleted);
        Assert.Equal(0, _block.Opacity);
    }

    [AvaloniaFact]
    public void AnEmittersReducedFormFollowsTheTimelineToo()
    {
        Show(null);
        Presto.Defaults.ReducedMotion = true;
        var timeline = Presto.CreateTimeline()
            .AddEffect(() => Track(Recipes.Burst(_block, reduced: Presto.Build().Opacity(0).Duration(100))), Start)
            .Add(new TimerParams { Duration = 500 }, 0);
        Play(Start + 50);
        Assert.InRange(_block.Opacity, 0.01, Before - 0.01);

        timeline.Seek(50);
        Assert.Equal(Before, _block.Opacity);
        timeline.Seek(250);
        Assert.Equal(0, _block.Opacity);
    }

    [AvaloniaFact]
    public void InATimelineSyncedIntoAnotherTheEffectShowsItsEndState()
    {
        Show(null);
        var inner = Presto.CreateTimeline().AddEffect(() => Create(false), Start).Add(new TimerParams { Duration = 500 }, 0);
        var outer = Presto.CreateTimeline().Sync(inner, 0);
        Play(Start + 50);

        AssertEnded(disintegrate: false);
        outer.Seek(50);
        Assert.Equal(Before, _block.Opacity);
    }

    /// <summary>Shows the block and, unless <paramref name="disintegrate"/> is null, returns a playing timeline with that effect at <see cref="Start"/>.</summary>
    private Timeline Show(bool? disintegrate)
    {
        _block = ShowText(Before);
        return disintegrate is { } vanish ? Presto.CreateTimeline().AddEffect(() => Create(vanish), Start) : null!;
    }

    private ParticleEffect Create(bool disintegrate, double? duration = null) => Track(disintegrate ? Recipes.Disintegrate(_block, duration) : Recipes.Assemble(_block, duration));

    private ParticleEffect Track(ParticleEffect effect)
    {
        _effects.Add(effect);
        return effect;
    }

    /// <summary>Asserts that the one effect created is over, with no particle left and the block as it leaves it.</summary>
    private void AssertEnded(bool disintegrate)
    {
        Assert.True(Assert.Single(_effects).Then().IsCompleted);
        Assert.Equal(disintegrate ? 0 : 1, _block.Opacity);
        Tick();
        Assert.Equal(0, Latest.Formation!.Count);
        Play(ParticleOverlay.IdleTime + 100);
        Assert.Empty(Overlays(_block));
        Assert.Equal(disintegrate ? 0 : 1, _block.Opacity);
    }
}
