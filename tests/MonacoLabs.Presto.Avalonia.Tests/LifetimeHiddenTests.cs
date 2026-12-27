using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Lottie;
using MonacoLabs.Presto.Platform;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// The bridge drives <see cref="Engine.Hidden"/> from minimized or hidden windows and Background activations. The headless platform minimizes and hides
/// windows but has no lifetime to list them, so each test hands <see cref="HiddenSignal"/> its own windows.
/// </summary>
public sealed class LifetimeHiddenTests : CompositorTestBase
{
    private readonly Func<IReadOnlyList<Window>?> _lifetimeWindows = HiddenSignal.Windows;
    private readonly List<Window> _windows = [];

    public LifetimeHiddenTests() => HiddenSignal.Windows = () => _windows;

    public override void Dispose()
    {
        HiddenSignal.Windows = _lifetimeWindows;
        HiddenSignal.OnActivation(ActivationKind.Background, activated: true);
        HiddenSignal.Update();
        base.Dispose();
    }

    [AvaloniaFact]
    public void MinimizingTheOnlyWindowPausesAndRestoringResumesAtTheSameProgress()
    {
        var (window, animation) = Looping();
        Frames.Advance(160, 16);
        var progress = animation.CurrentTime;

        window.WindowState = WindowState.Minimized;
        Frames.Advance(5000, 16);

        Assert.True(Presto.Engine.Paused);
        Assert.False(Frames.IsRunning);
        Assert.Equal(progress, animation.CurrentTime);

        window.WindowState = WindowState.Normal;
        Frames.Advance(16);

        Assert.Equal(progress + 16, animation.CurrentTime);
    }

    [AvaloniaFact]
    public void OneOfTwoWindowsMinimizedKeepsTicking()
    {
        var (window, animation) = Looping();
        _windows.Add(Show(new Border()));
        Frames.Advance(160, 16);
        var progress = animation.CurrentTime;

        window.WindowState = WindowState.Minimized;
        Frames.Advance(16);

        Assert.False(Presto.Engine.Hidden);
        Assert.Equal(progress + 16, animation.CurrentTime);
    }

    [AvaloniaFact]
    public void HidingTheOnlyWindowPausesAndShowingResumesAtTheSameProgress()
    {
        var (window, animation) = Looping();
        Frames.Advance(160, 16);
        var progress = animation.CurrentTime;

        window.Hide();
        Frames.Advance(5000, 16);

        Assert.True(Presto.Engine.Paused);
        Assert.False(Frames.IsRunning);
        Assert.Equal(progress, animation.CurrentTime);

        window.Show();
        Frames.Advance(16);

        Assert.Equal(progress + 16, animation.CurrentTime);
    }

    [AvaloniaFact]
    public void AHiddenMainWindowBesideAShownOneKeepsTicking()
    {
        var (window, animation) = Looping();
        _windows.Add(Show(new Border()));
        Frames.Advance(160, 16);
        var progress = animation.CurrentTime;

        window.Hide();
        Frames.Advance(16);

        Assert.False(Presto.Engine.Hidden);
        Assert.Equal(progress + 16, animation.CurrentTime);
    }

    [AvaloniaFact]
    public void OneWindowHiddenAndTheOtherMinimizedPauses()
    {
        var (window, _) = Looping();
        var other = Show(new Border());
        _windows.Add(other);

        window.Hide();
        other.WindowState = WindowState.Minimized;
        Assert.True(Presto.Engine.Hidden);

        window.Show();
        Assert.False(Presto.Engine.Hidden);
    }
    [AvaloniaFact]
    public void AToolWindowLeftOpenDoesNotKeepTheEngineTicking()
    {
        var (window, _) = Looping();
        var tool = new ToolWindow();
        tool.Show();
        _windows.Add(tool);

        window.WindowState = WindowState.Minimized;
        Assert.True(Presto.Engine.Hidden);

        window.WindowState = WindowState.Normal;
        tool.WindowState = WindowState.Minimized;
        Assert.False(Presto.Engine.Hidden);
        tool.Close();
    }

    private sealed class ToolWindow : Window, IToolWindow;

    [AvaloniaFact]
    public void WithoutPauseOnHiddenAMinimizedWindowKeepsTicking()
    {
        Presto.Engine.PauseOnHidden = false;
        var (window, animation) = Looping();
        Frames.Advance(160, 16);
        var progress = animation.CurrentTime;

        window.WindowState = WindowState.Minimized;
        Frames.Advance(16);

        Assert.True(Presto.Engine.Hidden);
        Assert.Equal(progress + 16, animation.CurrentTime);
    }

    [AvaloniaFact]
    public void BackgroundingPausesAndForegroundingResumesAtTheSameProgress()
    {
        var (_, animation) = Looping();
        Frames.Advance(160, 16);
        var progress = animation.CurrentTime;

        HiddenSignal.OnActivation(ActivationKind.Background, activated: false);
        Frames.Advance(5000, 16);

        Assert.True(Presto.Engine.Hidden);
        Assert.True(Presto.Engine.Paused);
        Assert.Equal(progress, animation.CurrentTime);

        HiddenSignal.OnActivation(ActivationKind.Background, activated: true);
        Frames.Advance(16);

        Assert.False(Presto.Engine.Hidden);
        Assert.Equal(progress + 16, animation.CurrentTime);
    }

    [AvaloniaFact]
    public void ALifetimeFoundAfterInstallIsHookedOnceFromTheNextEntryPoint()
    {
        using var lifetime = FakeActivatableLifetime.Install();
        PrestoAvalonia.EnsureInitialized();
        lifetime.Found = true;

        PrestoAvalonia.EnsureInitialized();
        PrestoAvalonia.EnsureInitialized();
        lifetime.Background(activated: false);

        Assert.Equal(1, lifetime.DeactivatedHandlers);
        Assert.True(Presto.Engine.Hidden);

        lifetime.Background(activated: true);

        Assert.False(Presto.Engine.Hidden);
    }

    [AvaloniaTheory]
    [InlineData(ActivationKind.File, false)]
    [InlineData(ActivationKind.File, true)]
    [InlineData(ActivationKind.OpenUri, false)]
    [InlineData(ActivationKind.OpenUri, true)]
    public void FileAndOpenUriActivationsChangeNothing(ActivationKind kind, bool activated)
    {
        var (_, animation) = Looping();
        Frames.Advance(160, 16);
        var progress = animation.CurrentTime;

        HiddenSignal.OnActivation(kind, activated);
        Frames.Advance(16);

        Assert.False(Presto.Engine.Hidden);
        Assert.Equal(progress + 16, animation.CurrentTime);
    }

    [AvaloniaFact]
    public void AnInitialBackgroundActivationWithNothingHiddenChangesNothing()
    {
        var (_, animation) = Looping();
        Frames.Advance(160, 16);
        var progress = animation.CurrentTime;
        var changes = 0;
        void Count() => changes++;
        HiddenSignal.Changed += Count;
        try
        {
            HiddenSignal.OnActivation(ActivationKind.Background, activated: true);
            Frames.Advance(16);
        }
        finally
        {
            HiddenSignal.Changed -= Count;
        }

        Assert.Equal(0, changes);
        Assert.False(Presto.Engine.Hidden);
        Assert.Equal(progress + 16, animation.CurrentTime);
    }

    [AvaloniaFact]
    public void MinimizedAndBackgroundedStaysHiddenUntilBothClear()
    {
        var (window, animation) = Looping();
        Frames.Advance(160, 16);
        var progress = animation.CurrentTime;

        window.WindowState = WindowState.Minimized;
        HiddenSignal.OnActivation(ActivationKind.Background, activated: false);
        window.WindowState = WindowState.Normal;
        Frames.Advance(160, 16);

        Assert.True(Presto.Engine.Hidden);
        Assert.Equal(progress, animation.CurrentTime);

        window.WindowState = WindowState.Minimized;
        HiddenSignal.OnActivation(ActivationKind.Background, activated: true);
        Frames.Advance(160, 16);

        Assert.True(Presto.Engine.Hidden);
        Assert.Equal(progress, animation.CurrentTime);

        window.WindowState = WindowState.Normal;
        Frames.Advance(16);

        Assert.False(Presto.Engine.Hidden);
        Assert.Equal(progress + 16, animation.CurrentTime);
    }

    [AvaloniaFact]
    public async Task AThenStartedBeforeHidingCompletesAfterShowing()
    {
        var box = Box();
        var window = Show(box);
        _windows.Add(window);
        var animation = Presto.Animate(box, new() { ["Opacity"] = 0, Duration = 100 });
        var done = animation.Then();
        Frames.Advance(48, 16);

        window.WindowState = WindowState.Minimized;
        Frames.Advance(5000, 16);
        Dispatcher.UIThread.RunJobs();
        Assert.False(done.IsCompleted);

        window.WindowState = WindowState.Normal;
        RunUntil(() => animation.Completed);
        Dispatcher.UIThread.RunJobs();

        Assert.True(done.IsCompleted);
        await done;
    }

    [AvaloniaFact]
    public void ASceneEnginePausesWhileHiddenAndResumesWhereItWas()
    {
        var scene = new ProbeScene(4000);
        var (_, canvas) = ShowScene(scene);
        var window = WindowOf(canvas);
        _windows.Add(window);
        Assert.True(Pump(() => scene.Target.Opacity < 1), "the scene animation never advanced");

        window.WindowState = WindowState.Minimized;
        Tick();
        var hidden = scene.Target.Opacity;
        TickFor(500);

        Assert.True(scene.Engine.Paused);
        Assert.Equal(hidden, scene.Target.Opacity);

        window.WindowState = WindowState.Normal;
        Tick(Frame);

        Assert.False(scene.Engine.Paused);
        Assert.True(Pump(() => scene.Target.Opacity < hidden), "the scene animation never resumed");
        Assert.InRange(scene.Target.Opacity, hidden - (3 * Frame / 4000), hidden);
    }

    [AvaloniaFact]
    public void RenderThreadLottiePlaybackPausesWhileHiddenAndResumesWhereItWas()
    {
        var view = ShowLottie();
        var window = WindowOf(view);
        _windows.Add(window);
        TickFor(800);
        var handler = view.Handler!;

        window.WindowState = WindowState.Minimized;
        Tick();
        var hidden = handler.Frame;
        TickFor(500);

        Assert.False(handler.Engine!.IsRunning);
        Assert.InRange(hidden, 7, 9);
        Assert.Equal(hidden, handler.Frame);

        window.WindowState = WindowState.Normal;
        TickFor(160);

        Assert.Equal(hidden + 1.6, handler.Frame, tolerance: 0.3);
    }

    [AvaloniaFact]
    public void ACanvasDetachedWhileHiddenIsCollectable() => AssertCollectable(() => ShowScene(new ProbeScene()).Canvas);

    [AvaloniaFact]
    public void ALottieViewDetachedWhileHiddenIsCollectable() => AssertCollectable(ShowLottie);

    // 60 frames at 10 fps.
    private static LottieView ShowLottie() =>
        Lottie.LottieViewTests.Place(new LottieView { Composition = Lottie.LottieSegmentTests.Composition(), Playback = new() });

    private void AssertCollectable(Func<Control> show)
    {
        var control = DetachWhileHidden(show);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(control.IsAlive);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference DetachWhileHidden(Func<Control> show)
    {
        var control = show();
        var window = WindowOf(control);
        _windows.Add(window);
        window.WindowState = WindowState.Minimized;
        Tick();
        window.Content = null;
        Tick();
        return new WeakReference(control);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoLifetimeOrOneWithNoWindowsIsNotMinimized(bool noLifetime)
    {
        var (window, _) = Looping();
        window.WindowState = WindowState.Minimized;
        Assert.True(Presto.Engine.Hidden);

        HiddenSignal.Windows = noLifetime ? () => null : () => [];
        HiddenSignal.Update();

        Assert.False(Presto.Engine.Hidden);
    }

    private (Window Window, Animation Animation) Looping()
    {
        var box = Box();
        var window = Show(box);
        _windows.Add(window);
        return (window, Presto.Animate(box, new() { ["Opacity"] = 0, Duration = 1000, Loop = true, Ease = "linear" }));
    }
}
