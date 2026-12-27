using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
using MonacoLabs.Presto.Platform;

namespace MonacoLabs.Presto.Tests;

public sealed class PrestoAvaloniaTests : BridgeTestBase
{
    [AvaloniaFact]
    public void EnsureInitializedInstallsOneAvaloniaFrameSource()
    {
        PrestoAvalonia.Initialized = false;

        PrestoAvalonia.EnsureInitialized();
        var installed = Presto.Engine.FrameSource;
        PrestoAvalonia.EnsureInitialized();

        Assert.IsType<AvaloniaFrameSource>(installed);
        Assert.Same(installed, Presto.Engine.FrameSource);
    }

    [AvaloniaFact]
    public void EnsureInitializedLeavesAnApplicationsOwnEngineOnItsFrameSource()
    {
        var frames = new ManualFrameSource();
        var own = new Engine(frames);
        PrestoAvalonia.Initialized = false;

        PrestoAvalonia.EnsureInitialized();

        Assert.Same(frames, own.FrameSource);
        Assert.IsType<AvaloniaFrameSource>(Presto.Engine.FrameSource);
    }

    [AvaloniaFact]
    public void GetAnimationsInstallsTheBridge()
    {
        PrestoAvalonia.Initialized = false;

        PrestoAvalonia.GetAnimations(new Border(), Border.OpacityProperty);

        Assert.True(PrestoAvalonia.Initialized);
    }

    [AvaloniaFact]
    public void TimerRunsToCompletionOnTheUiThread()
    {
        var completedOnUiThread = false;
        var timer = Presto.CreateTimer(new() { Duration = 100, OnComplete = _ => completedOnUiThread = Dispatcher.UIThread.CheckAccess() });

        RunUntil(() => timer.Completed);

        Assert.True(timer.Completed);
        Assert.True(completedOnUiThread);
    }

    [AvaloniaFact]
    public void ArmedWarmUpsRunOnceWhenTheFirstTopLevelLoads()
    {
        RenderWarmUp.Arm(new PrestoOptions().WarmUpCompositor().WarmUpFilters());

        var first = Show(new Border());
        Assert.IsType<CompositionCustomVisual>(ElementComposition.GetElementChildVisual(first));

        var second = Show(new Border());
        Assert.Null(ElementComposition.GetElementChildVisual(second));
    }

    [AvaloniaFact]
    public void OptionsNamingNothingRunNothingAndAddNoVisual()
    {
        RenderWarmUp.Arm(new PrestoOptions());

        var window = Show(new Border());

        Assert.Null(ElementComposition.GetElementChildVisual(window));
    }

    [AvaloniaFact]
    public void TheWarmUpVisualDrawsInOneRenderedFrameAndIsGoneAfter()
    {
        RenderWarmUp.LayersDrawn = 0;
        RenderWarmUp.Arm(new PrestoOptions().WarmUpFilters());

        var window = Show(new Border());
        // The first tick commits the visual, a later one renders it.
        for (var frames = 0; RenderWarmUp.LayersDrawn == 0 && frames < 3; frames++)
        {
            Assert.NotNull(ElementComposition.GetElementChildVisual(window));
            Tick();
        }

        Assert.Equal(8, RenderWarmUp.LayersDrawn);
        Assert.Null(ElementComposition.GetElementChildVisual(window));
    }

    private static void Tick()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
    }
}
