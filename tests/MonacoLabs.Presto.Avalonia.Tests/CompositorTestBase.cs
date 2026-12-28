using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Rendering.Composition;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Controls;

namespace MonacoLabs.Presto.Tests;

/// <summary>
/// Drives compositor frames from a headless test: the render timer runs a whole compositor frame synchronously on the
/// UI thread, and the compositor's clock is frozen, so the pumps move it on by <see cref="Frame"/> per frame instead of waiting.
/// The engine's frame source still moves only on <c>Frames.Advance</c>, so a test that needs the two in step advances both.
/// </summary>
public abstract class CompositorTestBase : BridgeTestBase, IDisposable
{
    protected const double Frame = 16;

    protected readonly Func<Action, Action> DispatcherPolling = PopoverRun.StartPolling;

    protected CompositorTestBase() => CompositorClock.Install();

    public virtual void Dispose()
    {
        PopoverRun.StartPolling = DispatcherPolling;
        CompositorClock.Uninstall();
    }

    /// <summary>Steps a held popup's poll with the engine's frames instead of real time, until the test ends.</summary>
    protected static void StepPopoverPolling() => PopoverRun.StartPolling = poll =>
    {
        var timer = Presto.CreateTimer(new TimerParams { OnUpdate = _ => poll() });
        return () => timer.Cancel();
    };

    /// <summary>Shows <paramref name="canvas"/> in a window and ticks once, which is when the batched attach message reaches the handler.</summary>
    protected static (StackPanel Panel, CompositorCanvas Canvas) Show(CompositorCanvas canvas)
    {
        var panel = new StackPanel { Children = { canvas } };
        new Window { Content = panel, Width = 100, Height = 100 }.Show();
        Tick();
        return (panel, canvas);
    }

    /// <inheritdoc cref="Show"/>
    protected static (StackPanel Panel, CompositorCanvas Canvas) ShowScene(CompositorScene scene) =>
        Show(new CompositorCanvas { Scene = scene, Width = 64, Height = 64 });

    /// <summary>The kind and name of each <see cref="RenderThreadWork"/> entry hosted by <paramref name="host"/>.</summary>
    protected static string[] WorkOf(Control host) =>
        [.. RenderThreadWork.Entries.Where(entry => entry.Host.TryGetTarget(out var listed) && listed == host).Select(entry => $"{entry.Kind} {entry.Name}")];

    /// <summary>Shows a large teal "OB" at the top left of a 200x200 window, ticked once.</summary>
    protected static TextBlock ShowText(double opacity = 1)
    {
        var block = new TextBlock { Text = "OB", FontSize = 40, Foreground = Brushes.Teal, Opacity = opacity };
        new Window { Content = new StackPanel { Children = { block } }, Width = 200, Height = 200 }.Show();
        Tick();
        return block;
    }

    /// <summary>The compositor canvases in the overlay layer of the window holding <paramref name="visual"/>.</summary>
    protected static CompositorCanvas[] Overlays(Visual visual) => OverlayLayer.GetOverlayLayer(visual)!.Children.OfType<CompositorCanvas>().ToArray();

    /// <summary>Shows a red 40x20 bar at (30, 40) of a 100x100 window, ticked once so that it has a composition visual.</summary>
    protected static Border ShowBar()
    {
        var bar = new Border { Background = Brushes.Red, Width = 40, Height = 20 };
        Canvas.SetLeft(bar, 30);
        Canvas.SetTop(bar, 40);
        new Window { Content = new Canvas { Children = { bar } }, Background = Brushes.White, Width = 100, Height = 100 }.Show();
        Tick();
        return bar;
    }

    /// <summary>The pixel at the middle of a <see cref="ShowBar"/> bar that has not moved.</summary>
    protected static Color Center(Border bar) => Row(bar, 50)[50];

    /// <summary>Long enough that neither the rendered move nor the mirror gets anywhere while the test looks at them.</summary>
    protected const double Held = 600000;

    protected static AnimationBuilder HeldMove => Presto.Build().Duration(Held).Ease(Eases.None);

    protected static AnimationBuilder SlideIn => Presto.Build().X(from: 100).Duration(100).Ease("linear");

    /// <summary>Swaps <paramref name="host"/>'s content and lays its window out, which is when the host starts its page transition.</summary>
    protected static void Swap(TransitioningContentControl host, Control next)
    {
        host.Content = next;
        ((Window)TopLevel.GetTopLevel(host)!).UpdateLayout();
    }

    protected static double X(Visual visual) => Convert.ToDouble(PrestoAvalonia.Get(visual, "X"));

    /// <summary>Where <paramref name="visual"/> is drawn on either thread, read from the mirror while the compositor moves it.</summary>
    internal static CompositorScratch MirrorOf(Visual visual) => CompositorScratch.Seed(visual);

    protected static double XOf(Visual visual) => MirrorOf(visual).X;

    /// <summary>The compositor animations holding a composition or brush property of <paramref name="visual"/>, finished ones included.</summary>
    internal static List<CompositorAnimation> Holders(Visual visual) =>
    [
        .. Enum.GetValues<CompositorTrackKind>().Select(kind => CompositorRegistry.Holder(visual, kind))
            .Append(CompositorRegistry.Holder(visual, CompositorTrackKind.Brush, Border.BackgroundProperty))
            .OfType<CompositorAnimation>().Distinct(),
    ];

    /// <summary>The animations playing on <paramref name="visual"/> on either thread.</summary>
    protected static List<object> PlayingOn(Visual visual) => [.. Presto.GetAnimations(visual), .. Holders(visual).Where(animation => !animation.Paused)];

    /// <summary>Asserts that no animation, hold, render transform or composition transform is left on <paramref name="visual"/>.</summary>
    protected static void AssertNothingLeft(Visual visual)
    {
        Assert.Empty(Presto.GetAnimations(visual));
        Assert.Empty(Holders(visual));
        Assert.Null(visual.RenderTransform);
        Assert.False(visual.IsAnimating(Visual.OpacityProperty));
        Assert.False(visual.IsAnimating(Border.BackgroundProperty));
        var element = ElementComposition.GetElementVisual(visual)!;
        Assert.Equal(default, element.Translation);
        Assert.Equal(new Vector3D(1, 1, 1), element.Scale);
        Assert.Equal(0, element.RotationAngle);
        Assert.Equal(default, element.CenterPoint);
        Assert.Equal(visual.Opacity, element.Opacity, 5);
    }

    /// <summary>Advances frames, running the dispatcher's jobs after each, until <paramref name="done"/> holds.</summary>
    protected void Settle(Func<bool> done) => RunUntil(() =>
    {
        Dispatcher.UIThread.RunJobs();
        return done();
    });

    /// <summary>
    /// Commits what the UI thread has queued for the compositor, as a real frame does, then runs one compositor frame
    /// <paramref name="ms"/> after the commit.
    /// </summary>
    protected static void Tick(double ms = 0)
    {
        Dispatcher.UIThread.RunJobs();
        // Avalonia draws a key frame animation at exactly zero elapsed as its last key, so no frame lands on its commit.
        CompositorClock.Advance(ms + .001);
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    }

    /// <summary>Ticks through <paramref name="ms"/> of virtual time.</summary>
    protected static void TickFor(double ms)
    {
        for (var elapsed = 0d; elapsed < ms; elapsed += Frame)
            Tick(Frame);
    }

    /// <summary>Advances the engine and the compositor together, a <see cref="Frame"/> at a time.</summary>
    protected void Run(int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            Frames.Advance(Frame);
            Tick(Frame);
        }
    }

    /// <summary>Commits what has just started, then advances the engine and the compositor together through <paramref name="ms"/>.</summary>
    protected void Play(double ms, double step = 10)
    {
        Tick();
        for (var elapsed = 0d; elapsed < ms; elapsed += step)
        {
            Frames.Advance(step);
            Tick(step);
        }
    }

    /// <summary>What one frame shows of a <see cref="PlayCard"/> card: the box around everything that is not white, and the color at its middle.</summary>
    protected readonly record struct CardFrame(Rect Box, Color Middle);

    protected static CardFrame FrameOf(Visual card) =>
        Extent(card, pixel => pixel != Colors.White) is { } box ? new(box, Row(card, (int)box.Center.Y)[(int)box.Center.X]) : default;

    /// <summary>
    /// What each of <paramref name="frames"/> shows of a red 40x40 card in the middle of a white window that plays on <paramref name="thread"/>.
    /// <paramref name="act"/> gets the card before each frame.
    /// </summary>
    protected List<CardFrame> PlayCard(AnimationThread thread, int frames, Action<Border, int> act)
    {
        var card = new Border { Width = 40, Height = 40, Background = Brushes.Red, [Canvas.LeftProperty] = 80d, [Canvas.TopProperty] = 80d };
        PrestoAvalonia.SetThread(card, thread);
        new Window { Content = new Canvas { Children = { card } }, Background = Brushes.White, Width = 200, Height = 200 }.Show();
        Tick();
        var drawn = new List<CardFrame>();
        for (var frame = 0; frame < frames; frame++)
        {
            act(card, frame);
            Run(1);
            drawn.Add(FrameOf(card));
        }
        return drawn;
    }

    /// <summary>Asserts that a <see cref="PlayCard"/> card that prefers the compositor is drawn as one on the UI thread is, frame by frame.</summary>
    protected void AssertDrawsAsTheUIThread(int frames, Action<Border, int> act) =>
        AssertDrawnAlike(PlayCard(AnimationThread.UIThread, frames, act), PlayCard(AnimationThread.PreferCompositor, frames, act));

    protected static void AssertDrawnAlike(List<CardFrame> expected, List<CardFrame> actual)
    {
        for (var frame = 0; frame < expected.Count; frame++)
        {
            var (a, b) = (expected[frame].Box, actual[frame].Box);
            Assert.True(
                Math.Abs(a.Left - b.Left) <= 1 && Math.Abs(a.Top - b.Top) <= 1 && Math.Abs(a.Right - b.Right) <= 1 && Math.Abs(a.Bottom - b.Bottom) <= 1,
                $"frame {frame} draws {b} instead of {a}");
            AssertNear(expected[frame].Middle, actual[frame].Middle, 3);
        }
    }

    /// <summary>Commits what has just started on <paramref name="card"/>, and takes back the 12 ms a UI-thread animation starts ahead, so the threads start alike.</summary>
    protected static void Commit(Visual card)
    {
        Tick();
        foreach (var animation in Presto.GetAnimations(card))
            animation.ResetTime();
    }

    /// <summary>Runs the compositor alone for 240 ms, as while the UI thread is blocked, then lets the engine catch up.</summary>
    /// <returns>What <paramref name="card"/> shows at the end of the freeze.</returns>
    protected CardFrame Freeze(Visual card)
    {
        TickFor(240);
        var drawn = FrameOf(card);
        Frames.Advance(240);
        return drawn;
    }

    /// <summary>Ticks a <see cref="Frame"/> at a time until <paramref name="until"/> holds or <paramref name="rounds"/> run out.</summary>
    protected static bool Pump(Func<bool> until, int rounds = 120)
    {
        for (var i = 0; i < rounds && !until(); i++)
            Tick(Frame);
        return until();
    }

    /// <summary>Asserts each channel of <paramref name="actual"/> is within <paramref name="tolerance"/> of <paramref name="expected"/>.</summary>
    protected static void AssertNear(Color expected, Color actual, int tolerance = 2)
    {
        Assert.InRange(actual.R, expected.R - tolerance, expected.R + tolerance);
        Assert.InRange(actual.G, expected.G - tolerance, expected.G + tolerance);
        Assert.InRange(actual.B, expected.B - tolerance, expected.B + tolerance);
    }

    /// <summary>The pixels of the last frame the window holding <paramref name="visual"/> rendered.</summary>
    protected static byte[] Capture(Visual visual) => Read(visual).Pixels;

    /// <summary>
    /// The mean difference per byte between two frames: zero while nothing moves, and rising as a visual fades into or slides
    /// over what is behind it, which is all a compositor animation leaves observable.
    /// </summary>
    protected static double Difference(byte[] first, byte[] second)
    {
        var total = 0L;
        for (var i = 0; i < first.Length; i++)
            total += Math.Abs(first[i] - second[i]);
        return total / (double)first.Length;
    }

    /// <summary>The box the pixels matching <paramref name="color"/> fill in the last rendered frame, or null when it has none.</summary>
    protected static Rect? Extent(Visual visual, Color color) => Extent(visual, pixel => pixel == color);

    /// <summary>The box the pixels <paramref name="matches"/> accepts fill in the last rendered frame, or null when it has none.</summary>
    protected static Rect? Extent(Visual visual, Func<Color, bool> matches)
    {
        var (pixels, stride) = Read(visual);
        return Extent(pixels, stride, matches);
    }

    /// <summary>The box the matching pixels fill, or null when there are none.</summary>
    protected static Rect? Extent(byte[] pixels, int stride, Func<Color, bool> matches)
    {
        double left = int.MaxValue, top = int.MaxValue, right = -1, bottom = -1;
        for (var y = 0; y < pixels.Length / stride; y++)
        {
            for (var x = 0; x * 4 + 3 < stride; x++)
            {
                var i = (y * stride) + (x * 4);
                if (!matches(Color.FromArgb(pixels[i + 3], pixels[i], pixels[i + 1], pixels[i + 2])))
                    continue;
                left = Math.Min(left, x);
                top = Math.Min(top, y);
                right = Math.Max(right, x + 1);
                bottom = Math.Max(bottom, y + 1);
            }
        }
        return right < 0 ? null : new Rect(left, top, right - left, bottom - top);
    }

    /// <summary>The box the red pixels of <paramref name="visual"/> fill in the last rendered frame.</summary>
    protected static Rect Box(Visual visual) =>
        Extent(visual, Colors.Red) ?? throw new InvalidOperationException("The red element is not in the rendered frame.");

    protected static double Top(Visual visual) => Box(visual).Top;

    protected static List<Canvas> Ghosts(Visual visual) => OverlayLayer.GetOverlayLayer(visual)!.Children.OfType<Canvas>().ToList();

    /// <summary>Shows <paramref name="content"/> at the top of a white 200x200 window, ticked once.</summary>
    protected static void ShowWhite(Control content)
    {
        new Window { Content = new StackPanel { Children = { content } }, Background = Brushes.White, Width = 200, Height = 200 }.Show();
        Tick();
    }

    /// <summary>A red <see cref="BridgeTestBase.Box()"/> whose 5 s fade to half opacity plays as it leaves.</summary>
    protected static Border Leaving(Action? completed = null)
    {
        var row = Box();
        Presence.SetExit(row, Presto.Build().Opacity(to: .5).Duration(5000).OnComplete(_ => completed?.Invoke()));
        return row;
    }

    /// <summary>A lime 40x20 bar, the popup content the popup tests look for in the rendered frame.</summary>
    protected static Border Lime() => new() { Width = 40, Height = 20, Background = Brushes.Lime };

    /// <summary>
    /// Two rows that leave with a 160 ms linear fade, a 160 ms stagger apart from the last, under a root whose
    /// <see cref="Presence.ExitOnHideProperty"/> is <paramref name="exitOnHide"/>.
    /// </summary>
    protected static (StackPanel Root, Border[] Rows) LeavingRows(bool exitOnHide = true, MotionOrder? order = null)
    {
        var exit = Presto.Build().Opacity(to: 0).Duration(160).Ease("linear").Delay(Presto.Stagger(160, new() { From = StaggerFrom.Last }));
        Border[] rows = [Lime(), Lime()];
        foreach (var row in rows)
            Presence.SetExit(row, exit);
        var root = new StackPanel { Children = { rows[0], rows[1] } };
        Presence.SetExitOnHide(root, exitOnHide);
        if (order is { } set)
            Presence.SetHideOrder(root, set);
        return (root, rows);
    }

    /// <summary>Asserts that no exit is left on <paramref name="rows"/> and that nothing keeps the engine running.</summary>
    protected void AssertAtRest(Border[] rows)
    {
        Run(1);
        Assert.All(rows, row => Assert.Empty(PlayingOn(row)));
        Assert.Equal([1d, 1d], rows.Select(row => row.Opacity));
        Assert.Null(Presto.Engine._head);
    }

    /// <summary>Shows a white 200x200 window with a 60x30 button at its top left, ticked once.</summary>
    protected static (Window Window, Button Anchor) PopupStage()
    {
        var anchor = new Button { Width = 60, Height = 30, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var window = new Window { Content = new Panel { Children = { anchor } }, Background = Brushes.White, Width = 200, Height = 200 };
        window.Show();
        Tick();
        return (window, anchor);
    }

    protected static void Press(Window window, Point at)
    {
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
    }

    /// <summary>Asks the newest overlay in <paramref name="window"/> to dismiss, pressing <paramref name="scrim"/> for <see cref="DismissReason.Scrim"/>, and returns whether the input reached the window handled.</summary>
    protected static bool Ask(Window window, DismissReason reason, Point scrim)
    {
        if (reason == DismissReason.Scrim)
        {
            var handled = false;
            window.AddHandler(InputElement.TappedEvent, (_, e) => handled = e.Handled, handledEventsToo: true);
            Press(window, scrim);
            return handled;
        }
        var args = reason == DismissReason.Escape
            ? new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = window }
            : new RoutedEventArgs(TopLevel.BackRequestedEvent);
        window.RaiseEvent(args);
        return args.Handled;
    }

    /// <summary>Dismisses an open popup by <paramref name="path"/>: <c>"light"</c> presses outside it, <c>"escape"</c> sends Escape to it, and anything else calls <paramref name="close"/>.</summary>
    protected static void Dismiss(Window window, Control presenter, string path, Action close)
    {
        switch (path)
        {
            case "light":
                Press(window, new Point(150, 150));
                break;
            case "escape":
                var target = presenter is MenuBase menu ? menu.Items.OfType<MenuItem>().First() : presenter;
                target.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape, Source = target });
                break;
            default:
                close();
                break;
        }
    }

    /// <summary>Gives <paramref name="anchor"/> a <see cref="Lime"/> tip with no delay and hovers it open, returning the open <see cref="ToolTip"/>.</summary>
    protected static ToolTip Hover(Window window, Control anchor)
    {
        ToolTip.SetTip(anchor, Lime());
        ToolTip.SetShowDelay(anchor, 0);
        window.MouseMove(new Point(20, 10));
        Tick();
        return window.GetVisualDescendants().OfType<ToolTip>().Single();
    }

    /// <summary>Closes the tip over <paramref name="anchor"/> by <paramref name="path"/>: <c>"local"</c> writes <c>IsOpen</c>, <c>"leave"</c> moves the pointer away, and anything else presses the anchor.</summary>
    protected static void CloseTip(Window window, Control anchor, string path)
    {
        switch (path)
        {
            case "local":
                ToolTip.SetIsOpen(anchor, false);
                break;
            case "leave":
                window.MouseMove(new Point(150, 150));
                break;
            default:
                Press(window, new Point(20, 10));
                break;
        }
    }

    /// <summary>Shows <paramref name="content"/> in a white 100x200 window, ticked once.</summary>
    protected static T ShowInWindow<T>(T content) where T : Control
    {
        new Window { Content = content, Background = Brushes.White, Width = 100, Height = 200 }.Show();
        Tick();
        return content;
    }

    protected const double RowHeight = 20;

    protected static Border Row(ItemsControl list, IBrush background) =>
        list.GetVisualDescendants().OfType<Border>().Single(row => row.Background == background && row.IsEffectivelyVisible);

    /// <summary>A 100-high list box of <see cref="Rows"/> whose containers are exactly as high as their rows.</summary>
    protected static ListBox VirtualizedList(ObservableCollection<string> items, Func<string, double>? height = null, Action<Border>? decorate = null) => new()
    {
        Height = 100,
        VerticalAlignment = VerticalAlignment.Top,
        ItemsSource = items,
        ItemTemplate = Rows(height, decorate),
        Styles =
        {
            new Style(x => x.OfType<ListBoxItem>())
            {
                Setters = { new Setter(TemplatedControl.PaddingProperty, new Thickness(0)), new Setter(Layoutable.MinHeightProperty, 0d) },
            },
        },
    };

    /// <summary>Blue 40-wide rows, but red for the item "red" and a lime 60-wide one for "green"; only red always keeps <see cref="RowHeight"/>.</summary>
    protected static FuncDataTemplate<string> Rows(Func<string, double>? height = null, Action<Border>? decorate = null) => new((item, _) =>
    {
        var row = new Border
        {
            Width = item == "green" ? 60 : 40,
            Height = item is null or "red" ? RowHeight : height?.Invoke(item) ?? RowHeight,
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = item switch { "red" => Brushes.Red, "green" => Brushes.Lime, _ => Brushes.Blue },
        };
        decorate?.Invoke(row);
        return row;
    }, supportsRecycling: false);

    /// <summary>A point inside the "red" row of <see cref="ReorderList"/>.</summary>
    protected static readonly Point OnRed = new(10, 30);

    /// <summary>
    /// Shows rows "a", "red", "green", "d", "e" in a <see cref="VirtualizedList"/> or a non-virtualizing <see cref="ItemsControl"/>,
    /// whose <paramref name="template"/> replaces <see cref="Rows"/>; <paramref name="itemLayout"/> sets <see cref="HeldMove"/> as its item layout.
    /// </summary>
    protected static (ItemsControl List, ObservableCollection<string> Items) ReorderList(
        bool virtualized, bool itemLayout = false, Action<Border>? decorate = null, FuncDataTemplate<string>? template = null)
    {
        ObservableCollection<string> items = ["a", "red", "green", "d", "e"];
        var list = virtualized
            ? VirtualizedList(items, decorate: decorate)
            : new ItemsControl { ItemsSource = items, ItemTemplate = template ?? Rows(decorate: decorate), VerticalAlignment = VerticalAlignment.Top };
        if (itemLayout)
            Animate.SetItemLayout(list, HeldMove);
        return (ShowInWindow(list), items);
    }

    protected static void Place(Control control, double left, double top)
    {
        Canvas.SetLeft(control, left);
        Canvas.SetTop(control, top);
    }

    protected static double LengthOf(IReadOnlyList<Point> points) => points.Zip(points.Skip(1), Point.Distance).Sum();

    protected static Window WindowOf(Visual visual) => (Window)TopLevel.GetTopLevel(visual)!;

    /// <summary>The layout slot of <paramref name="control"/> in window coordinates.</summary>
    protected static Rect SlotOf(Control control) =>
        new(control.TranslatePoint(default, TopLevel.GetTopLevel(control)!)!.Value, control.Bounds.Size);

    /// <summary>The pixels of the last rendered frame inside <paramref name="box"/> that hold something other than <paramref name="background"/>.</summary>
    protected static int CountPixels(Visual visual, Rect box, Color background)
    {
        var (pixels, stride) = Read(visual);
        var clipped = box.Intersect(new Rect(visual.Bounds.Size));
        var count = 0;
        for (var y = (int)clipped.Y; y < (int)Math.Ceiling(clipped.Bottom); y++)
        {
            for (var x = (int)clipped.X; x < (int)Math.Ceiling(clipped.Right); x++)
            {
                var i = (y * stride) + (x * 4);
                if (pixels[i] != background.R || pixels[i + 1] != background.G || pixels[i + 2] != background.B)
                    count++;
            }
        }
        return count;
    }

    /// <summary>Row <paramref name="y"/> of the last frame the window holding <paramref name="visual"/> rendered.</summary>
    protected static Color[] Row(Visual visual, int y)
    {
        var (pixels, stride) = Read(visual);
        var row = new Color[stride / 4];
        for (var x = 0; x < row.Length; x++)
        {
            var i = (y * stride) + (x * 4);
            row[x] = Color.FromRgb(pixels[i], pixels[i + 1], pixels[i + 2]);
        }
        return row;
    }

    private static (byte[] Pixels, int Stride) Read(Visual visual)
    {
        var window = TopLevel.GetTopLevel(visual)!;
        using var frame = window.GetLastRenderedFrame() ?? throw new InvalidOperationException("The window has not rendered yet.");
        return PixelsOf(frame);
    }

    /// <summary>
    /// Records what the render thread hands the scene, and animates a plain target the way a real scene would, so later
    /// frames are observable.
    /// </summary>
    protected sealed class ProbeScene(double duration = 400, bool throwOnAttached = false) : CompositorScene
    {
        internal const string Boom = "boom";

        public SceneTarget Target { get; } = new();

        public List<object> Messages { get; } = [];

        public Engine? InvokedOn { get; set; }

        public Engine? AmbientEngine { get; private set; }

        public int Attachments { get; private set; }

        public double Delay { get; set; }

        public Size? Rendered { get; private set; }

        public void RelayToUI(Action action) => PostToUI(action);

        protected override void OnAttached()
        {
            Attachments++;
            AmbientEngine = Engine.Current;
            Presto.Animate(Target, new() { ["Opacity"] = 0, Duration = duration, Delay = Delay, Ease = "linear" });
            if (throwOnAttached)
                throw new InvalidOperationException(Boom);
        }

        protected override void OnMessage(object message)
        {
            if (message is Boom)
                throw new InvalidOperationException(Boom);
            Messages.Add(message);
        }

        protected override void OnRender(ImmediateDrawingContext context, Size size) => Rendered = size;
    }

    protected sealed class SceneTarget
    {
        public double Opacity { get; set; } = 1;
    }
}
