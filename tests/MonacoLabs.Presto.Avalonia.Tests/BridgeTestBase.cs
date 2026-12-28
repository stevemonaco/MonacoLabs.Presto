using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Targets;

namespace MonacoLabs.Presto.Tests;

/// <summary>Initializes the bridge, then resets the engine exactly as <see cref="Tests.EngineTestBase"/> does so tests tick deterministically.</summary>
public abstract class BridgeTestBase : MonacoLabs.Presto.Tests.EngineTestBase
{
    protected static readonly FontFamily Inter = new("avares://Avalonia.Fonts.Inter/Assets#Inter");

    /// <summary>Archivo's variable face: <c>wght</c> 100–900 (default 600) and <c>wdth</c> 62–125 (default 100).</summary>
    protected static readonly FontFamily ArchivoVariable = new("avares://MonacoLabs.Presto.Avalonia.Tests/Fonts/Variable#Archivo");

    /// <summary>Noto Sans Hebrew cut down to the Hebrew letters and points and ASCII, its no-break space made as wide as its space.</summary>
    protected static readonly FontFamily Hebrew = new("avares://MonacoLabs.Presto.Avalonia.Tests/Fonts/Hebrew#Noto Sans Hebrew");

    protected BridgeTestBase()
    {
        // A plain [Fact] resets the engine off the UI thread, canceling an earlier test's leftovers from the wrong thread.
        Assert.True(Dispatcher.UIThread.CheckAccess(), $"{GetType().Name} touches Avalonia; mark its tests [AvaloniaFact] or [AvaloniaTheory].");
        PrestoAvalonia.EnsureInitialized();
        Presto.Engine.FrameSource = Frames; // EnsureInitialized installs the Avalonia source over the base's manual one
        Presto.Engine._timeOffset = 0;
        // The base clears the hooks EnsureInitialized installed.
        Presto.Engine.TimerCreated = DetachTracker.Track;
        Presto.Engine.TimerRevived = DetachTracker.Revive;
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

    /// <summary>Shows <paramref name="content"/> in a layer manager of its own, moved by (40, 30) and, when <paramref name="zoomed"/>, scaled by a <see cref="Viewbox"/>.</summary>
    protected static (Window Window, Border Moved, VisualLayerManager Manager) ShowNested(Control content, bool zoomed = false)
    {
        var manager = new VisualLayerManager { EnableOverlayLayer = true, Child = content };
        // A Viewbox measures with infinite space, which Avalonia's OverlayLayer returns as its own size, and that throws.
        if (zoomed)
            (manager.Width, manager.Height) = (100, 80);
        var moved = new Border { Child = zoomed ? new Viewbox { Child = manager, Width = 150 } : manager, RenderTransform = new TranslateTransform(40, 30) };
        return (Show(moved), moved, manager);
    }

    /// <summary>The compositor animation driving the opacity of <paramref name="visual"/>, or null while the UI thread owns it.</summary>
    internal static CompositorAnimation? FadeOf(Visual visual) => CompositorRegistry.Holder(visual, CompositorTrackKind.Opacity) as CompositorAnimation;

    /// <summary>The opacity of <paramref name="visual"/> on either thread, read from the mirror while the compositor fades it.</summary>
    protected static double OpacityOf(Visual visual) => FadeOf(visual)?.ScratchOf(visual)?.Opacity ?? visual.Opacity;

    /// <summary>The animation fading <paramref name="ghost"/>, its mirror on the compositor, asserting it plays on <paramref name="thread"/>.</summary>
    protected static Animation ExitOf(Visual ghost, AnimationThread thread)
    {
        var compositor = FadeOf(ghost);
        Assert.Equal(thread != AnimationThread.UIThread, compositor is not null);
        return Assert.Single(Presto.GetAnimations(compositor is null ? ghost : compositor.ScratchOf(ghost)!));
    }

    /// <summary>The images of the exit ghosts over the window holding <paramref name="visual"/>.</summary>
    protected static List<Image> GhostImages(Visual visual) =>
        OverlayLayer.GetOverlayLayer(visual)!.Children.OfType<Canvas>().SelectMany(host => host.GetVisualDescendants().OfType<Image>()).ToList();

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

    /// <summary>What <paramref name="stagger"/> gives each of <paramref name="targets"/>.</summary>
    protected static double[] StaggerValues(Stagger stagger, params Control[] targets) =>
        [.. targets.Select((target, i) => stagger.Invoke(target, i, targets, stagger.StartOffset(null)).AsDouble!.Value)];

    protected static Point Center(Control control, Window window) =>
        control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;

    /// <summary>Seeks <paramref name="player"/> forward from <paramref name="start"/>, plays it to its end, then seeks it around, plays it back and asserts <paramref name="state"/> is that of the first pass.</summary>
    protected void AssertSeekable(Timeline player, double start, Func<string> state)
    {
        double[] times = [start, .25, .6, .9, 1];
        for (var i = 1; i < times.Length; i++)
            times[i] = start + ((player.Duration - start) * times[i]);
        string At(double time)
        {
            player.Seek(time);
            return state();
        }
        player.Pause();
        var first = times.Select(At).ToArray();
        player.Restart();
        RunUntil(() => player.Completed);

        Assert.Equal(first[4], state());
        foreach (var i in (int[])[2, 0, 3, 4, 1, 0, 4])
            Assert.Equal(first[i], At(times[i]));
        player.Reverse();
        RunUntil(() => player.Completed);
        Assert.Equal(first[0], state());
        Assert.NotEqual(first[0], first[4]);
    }

    /// <summary>The bounds of the dark pixels <paramref name="window"/> draws.</summary>
    protected static PixelRect Ink(Window window)
    {
        using var frame = window.CaptureRenderedFrame()!;
        var (pixels, stride) = PixelsOf(frame);
        var (width, height) = (frame.PixelSize.Width, frame.PixelSize.Height);
        int left = width, top = height, right = -1, bottom = -1;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var at = (y * stride) + (x * 4);
                if (pixels[at] + pixels[at + 1] + pixels[at + 2] > 300)
                    continue;
                (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
            }
        }
        return new PixelRect(left, top, right - left + 1, bottom - top + 1);
    }

    protected static (byte[] Pixels, int Stride) PixelsOf(WriteableBitmap bitmap)
    {
        using var locked = bitmap.Lock();
        var pixels = new byte[locked.RowBytes * locked.Size.Height];
        Marshal.Copy(locked.Address, pixels, 0, pixels.Length);
        return (pixels, locked.RowBytes);
    }

    protected static (byte[] Pixels, int Stride) PixelsOf(Window window)
    {
        // What was taken out of the tree leaves the scene a frame later.
        window.CaptureRenderedFrame()?.Dispose();
        using var frame = window.CaptureRenderedFrame()!;
        return PixelsOf(frame);
    }

    /// <summary>The box of <paramref name="visual"/> as drawn in <paramref name="window"/>, mirrored or not.</summary>
    protected static Rect WindowRect(Visual visual, Visual window) => new Rect(visual.Bounds.Size).TransformToAABB(visual.TransformToVisual(window)!.Value);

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
