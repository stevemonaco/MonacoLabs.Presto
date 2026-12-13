using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using MonacoLabs.Presto.Targets;

namespace MonacoLabs.Presto.Tests;

/// <summary>Initializes the bridge, then resets the engine exactly as <see cref="Tests.EngineTestBase"/> does so tests tick deterministically.</summary>
public abstract class BridgeTestBase : MonacoLabs.Presto.Tests.EngineTestBase
{
    protected static readonly FontFamily Inter = new("avares://Avalonia.Fonts.Inter/Assets#Inter");

    /// <summary>Archivo's variable face: <c>wght</c> 100–900 (default 600) and <c>wdth</c> 62–125 (default 100).</summary>
    protected static readonly FontFamily ArchivoVariable = new("avares://MonacoLabs.Presto.Avalonia.Tests/Fonts/Variable#Archivo");

    protected BridgeTestBase()
    {
        // A plain [Fact] resets the engine off the UI thread, canceling an earlier test's leftovers from the wrong thread.
        Assert.True(Dispatcher.UIThread.CheckAccess(), $"{GetType().Name} touches Avalonia; mark its tests [AvaloniaFact] or [AvaloniaTheory].");
        PrestoAvalonia.EnsureInitialized();
        Presto.Engine.FrameSource = Frames; // EnsureInitialized installs the Avalonia source over the base's manual one
        Presto.Engine._timeOffset = 0;
        Presto.Engine.TimerCreated = DetachTracker.Track; // the base clears the hook EnsureInitialized installed
        PrestoAvalonia.WhenDetached = WhenDetached.Pause;
        // Earlier tests leave their windows open, and their triggers would replay on this test's flag changes.
        Followers(Presto.Engine).Clear();
    }

    /// <summary>The triggers and states registered for <paramref name="engine"/>'s reduced-motion signal.</summary>
    protected static List<Action> Followers(Engine engine) => ReducedMotionFollowers.Of(engine);

    /// <summary>Shows <paramref name="content"/> in a 200x200 window and runs the queued jobs.</summary>
    protected static Window Show(Control content)
    {
        var window = new Window { Content = content, Width = 200, Height = 200 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    /// <summary>A red 50x50 border pinned to the top left.</summary>
    protected static Border Box() => new()
    {
        Width = 50, Height = 50, Background = Brushes.Red,
        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
    };

    /// <summary>Builds a paused linear 100ms animation and seeks it to <paramref name="progress"/>.</summary>
    protected static Animation Seeked(Visual visual, AnimationParams parameters, double progress = 1)
    {
        var animation = Presto.Animate(visual, parameters with { Duration = 100, Ease = "linear", Autoplay = false });
        animation.Seek(animation.Duration * progress);
        return animation;
    }

    protected static Point Center(Control control, Window window) =>
        control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;

    /// <summary>Renders two frames so the compositor commits removed visuals, then forces a full GC cycle.</summary>
    protected static void FlushAndCollect(Window window)
    {
        window.CaptureRenderedFrame()?.Dispose();
        window.CaptureRenderedFrame()?.Dispose();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }
}
