using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using PrestoGallery.Showcase;
using Timer = MonacoLabs.Presto.Timer;

namespace PrestoGallery.Tests;

/// <summary>The shared kit the showcase demos are built from: the page base's scope and the transport bar.</summary>
public sealed class ShowcaseKitTests
{
    [AvaloniaFact]
    public void ShowcasePageRevertsItsScopeOnceWhenDetached()
    {
        var page = new ProbePage();
        var window = new Window { Content = page, Width = 400, Height = 300 };
        window.Show();

        Assert.Equal(1, page.Builds);
        Assert.Equal(0, page.Reverts);

        window.Content = null;
        window.Close();

        Assert.Equal(1, page.Reverts);
    }

    [AvaloniaFact]
    public void APageThatFollowsReducedMotionReplaysOnAFlipAndStopsListeningOnceDetached()
    {
        var follower = new ProbePage { FollowsReducedMotion = true };
        var other = new ProbePage();
        var window = new Window { Content = new StackPanel { Children = { follower, other } }, Width = 400, Height = 300 };
        window.Show();
        try
        {
            Presto.Defaults.ReducedMotion = true;
            Assert.Equal(2, follower.Builds);
            Assert.Equal(1, follower.Reverts);
            Assert.Equal(1, other.Builds);
            Assert.Equal(0, other.Reverts);

            window.Content = null;
            Assert.Equal(2, follower.Reverts);
            Assert.Equal(1, other.Reverts);

            Presto.Defaults.ReducedMotion = false;
            Assert.Equal(2, follower.Builds);
            Assert.Equal(2, follower.Reverts);
        }
        finally
        {
            Presto.Defaults.ReducedMotion = false;
            window.Close();
        }
    }

    [AvaloniaFact]
    public void AReplayRunsThePlacementsOnAttachedMadeAfterArrangeAgain()
    {
        var page = new ProbePage { FollowsReducedMotion = true };
        var window = new Window { Content = page, Width = 400, Height = 300 };
        window.Show();
        try
        {
            window.UpdateLayout();
            Assert.Equal(1, page.Placements);

            Presto.Defaults.ReducedMotion = true;
            Assert.Equal(1, page.Placements);
            window.UpdateLayout();
            Assert.Equal(2, page.Placements);
        }
        finally
        {
            Presto.Defaults.ReducedMotion = false;
            window.Content = null;
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ANotesPanelShowsItsContentOnlyOnceItsHeaderIsToggled()
    {
        var text = new TextBlock { Text = "why" };
        var notes = new NotesPanel { Content = text };
        var window = SceneHarness.Show(notes, 400, 300);

        Assert.False(text.IsAttachedToVisualTree() && text.IsEffectivelyVisible);

        notes.GetVisualDescendants().OfType<ToggleButton>().Single().IsChecked = true;
        TestFrames.Tick();

        Assert.True(notes.IsExpanded);
        Assert.True(text.IsAttachedToVisualTree() && text.IsEffectivelyVisible);
        SceneHarness.Close(window);
    }

    [AvaloniaFact]
    public void TransportBarFollowsItsTimerAndSeeksIt()
    {
        TestFrames.Install();

        var bar = new TransportBar();
        var window = new Window { Content = bar, Width = 720, Height = 200 };
        window.Show();

        var updates = 0;
        Action<Timer> onUpdate = _ => updates++;
        var timer = Presto.CreateTimer(new() { Duration = 1000, OnUpdate = onUpdate });
        bar.Timer = timer;
        var scrubber = bar.GetControl<Slider>("Scrubber");
        for (var i = 0; i < 20; i++)
            TestFrames.Tick();

        Assert.True(timer.Progress > 0.2);
        Assert.Equal(timer.Progress, scrubber.Value, 3);
        Assert.True(updates > 0);

        scrubber.Value = 0.75;
        Assert.Equal(0.75, timer.Progress, 3);

        bar.Timer = null;
        Assert.Same(onUpdate, timer.OnUpdate);

        window.Content = null;
        window.Close();
        timer.Revert();
    }

    [AvaloniaFact]
    public void TransportBarLoopTogglesTheLoopCountLiveAndPutsItBack()
    {
        TestFrames.Install();

        var bar = new TransportBar();
        var window = new Window { Content = bar, Width = 720, Height = 200 };
        window.Show();

        var timer = Presto.CreateTimer(new() { Duration = 200, Loop = 1 });
        bar.Timer = timer;
        var loop = bar.GetControl<ToggleButton>("LoopToggle");

        loop.IsChecked = true;
        Assert.True(timer.Loop.IsInfinite);
        TestFrames.Tick(40);
        Assert.False(timer.Completed);
        Assert.Equal(timer.IterationProgress, bar.GetControl<Slider>("Scrubber").Value, 3);

        loop.IsChecked = false;
        Assert.Equal(1, timer.Loop.Value);
        Assert.Equal(400, timer.Duration);
        Assert.InRange(timer.CurrentTime, 200, 400);
        TestFrames.Tick(20);
        Assert.True(timer.Completed);
        Assert.Equal(1, bar.GetControl<Slider>("Scrubber").Value);

        loop.IsChecked = true;
        bar.Timer = null;
        Assert.Equal(1, timer.Loop.Value);

        window.Content = null;
        window.Close();
        timer.Revert();
    }

    [AvaloniaFact]
    public void FpsMeterCountsUiFramesAndShowsTheSceneRateItIsGiven()
    {
        TestFrames.Install();

        var meter = new FpsMeter();
        var window = new Window { Content = meter, Width = 300, Height = 100 };
        window.Show();

        var readouts = meter.GetLogicalDescendants().OfType<TextBlock>().ToList();
        Assert.Equal("ui 0 fps", readouts[0].Text);
        Assert.False(readouts[1].IsVisible);

        for (var i = 0; i < 40; i++)
            TestFrames.Tick();
        Assert.NotEqual("ui 0 fps", readouts[0].Text);

        meter.SceneFps = 118;
        Assert.Equal("scene 118 fps", readouts[1].Text);
        Assert.True(readouts[1].IsVisible);

        window.Content = null;
        window.Close();
    }

    private sealed class ProbePage : ShowcasePage
    {
        public int Builds { get; private set; }

        public int Reverts { get; private set; }

        public int Placements { get; private set; }

        protected override void OnAttached()
        {
            Builds++;
            Scope.Add(_ => () => Reverts++);
            PrestoAvalonia.AfterArrange(this, () => Placements++);
        }
    }
}
