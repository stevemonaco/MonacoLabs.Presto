using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using Avalonia.VisualTree;
using MonacoLabs.Presto;
using MonacoLabs.Presto.Compositor;
using MonacoLabs.Presto.Tests;
using PrestoGallery.Showcase;

namespace PrestoGallery.Tests;

/// <summary>
/// Shows headless content and reads back the frames it rendered, so a test can say where a control was drawn
/// rather than where layout put it. The bridge's own
/// <c>CompositorTestBase</c> has the same helpers; they are copied because that base class belongs to the
/// bridge's test project and drags its fixture along.
/// </summary>
internal static class SceneHarness
{
    /// <summary>
    /// Points the engine at the test frame source, shows <paramref name="content"/> in a window of the given size and
    /// ticks, which is when the first layout pass and the batched compositor attach reach the screen.
    /// </summary>
    public static Window Show(Control content, double width, double height, int frames = 1)
    {
        TestFrames.Install();
        var window = new Window { Content = Hosted(content, height), Width = width, Height = height };
        window.Show();
        TestFrames.Tick(frames);
        return window;
    }

    // A gallery page sits as MainView hosts it: in a vertical scroller and at least the viewport tall, unless it fills the viewport.
    private static Control Hosted(Control content, double height)
    {
        if (content is not UserControl || content.GetType().Namespace is not ("PrestoGallery.Pages" or "PrestoGallery.Builder" or "PrestoGallery.Showcase.Pages"))
            return content;
        if (content is ShowcasePage { FillsViewport: true })
            return content;
        content.MinHeight = height;
        return new ScrollViewer { Content = content, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    }

    /// <inheritdoc cref="Show(Control, double, double, int)"/>
    public static Window Show(CompositorCanvas canvas) => Show(canvas, canvas.Width, canvas.Height);

    public static void Close(Window window)
    {
        window.Content = null;
        window.Close();
    }

    /// <summary>Opens or closes the notes and code of every sample section of <paramref name="page"/> and lays them out; false when it has none.</summary>
    public static bool FoldSections(Visual page, bool open)
    {
        var sections = page.GetLogicalDescendants().OfType<SampleSection>().ToList();
        if (sections.Count == 0)
            return false;
        foreach (var section in sections)
        {
            section.IsNotesOpen = open;
            section.IsCodeOpen = open;
        }
        TestFrames.Tick(2);
        return true;
    }

    /// <summary>Clicks the center of <paramref name="target"/> with real pointer input and ticks the frame it schedules.</summary>
    public static void Click(Window window, Visual target) => Click(window, Center(target, window));

    /// <summary>Clicks <paramref name="at"/>, in <paramref name="window"/>'s coordinates, with real pointer input and ticks the frame it schedules.</summary>
    public static void Click(Window window, Point at)
    {
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        TestFrames.Tick();
    }

    /// <summary>
    /// Drags from <paramref name="grab"/>, after resting there for <paramref name="rest"/> frames, and holds still before letting go,
    /// so the release carries no throw.
    /// </summary>
    public static void Drag(Window window, Point grab, Vector by, bool touch = false, int rest = 0)
    {
        var finger = touch ? window.TouchBegin(grab) : null;
        if (finger is null)
            window.MouseDown(grab, MouseButton.Left);
        TestFrames.Tick(rest);
        for (var i = 1; i <= 18; i++)
        {
            var at = grab + (by * Math.Min(i, 10) / 10);
            if (finger is null)
                window.MouseMove(at);
            else
                window.TouchMove(finger, at);
            TestFrames.Tick();
        }
        if (finger is null)
            window.MouseUp(grab + by, MouseButton.Left);
        else
            window.TouchEnd(finger, grab + by);
        TestFrames.Tick();
    }

    /// <summary>Ticks until <paramref name="until"/> holds or <paramref name="rounds"/> run out; it never waits, as each tick moves both clocks.</summary>
    public static Task<bool> Pump(Func<bool> until, int rounds = 60)
    {
        for (var i = 0; i < rounds && !until(); i++)
            TestFrames.Tick();
        return Task.FromResult(until());
    }

    /// <summary>
    /// Ticks a frame per 16 ms of wall-clock time until <paramref name="until"/> holds or 5 s pass,
    /// for a flow that waits on <see cref="Task.Delay(int)"/>, which test frames do not advance.
    /// </summary>
    public static bool WaitFor(Func<bool> until)
    {
        var clock = Stopwatch.StartNew();
        while (!until() && clock.ElapsedMilliseconds < 5000)
        {
            Thread.Sleep(16);
            TestFrames.Tick();
        }
        return until();
    }

    /// <summary>
    /// Ticks at least once, then until no engine or compositor animation is running, which is the only way to wait for every
    /// card of a reflow at once; <paramref name="rounds"/> caps it, for a page that never comes to rest.
    /// </summary>
    public static Task Settle(int rounds = 120)
    {
        TestFrames.Tick();
        return Pump(Idle, rounds - 1);
    }

    private static bool Idle() => !Presto.Engine.IsRunning && !CompositorClock.IsAnimating();

    /// <summary>Renders <paramref name="frames"/> frames on the compositor's clock alone, as while the UI thread is blocked and the main engine never ticks.</summary>
    public static void AdvanceCompositorOnly(int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            CompositorClock.Advance(16);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    /// <summary>Ticks until <paramref name="card"/> is drawn in the slot layout has given it, which is both its entry and its reflow finishing.</summary>
    public static Task<bool> Settles(Visual page, Window window, Border card) =>
        Pump(() => Extent(page, CardColor(card)) is { } box && Near(box, Slot(card, window)), rounds: 140);

    /// <summary>The overlay canvases the particle recipes draw into over <paramref name="visual"/>'s window.</summary>
    public static CompositorCanvas[] ParticleOverlays(Visual visual) =>
        OverlayLayer.GetOverlayLayer(visual)!.Children.OfType<CompositorCanvas>().ToArray();

    /// <summary>The systems in <paramref name="canvas"/>'s particle scene; none before the first emission gives it one.</summary>
    public static List<ParticleSystem> ParticleSystems(CompositorCanvas canvas) =>
        canvas.Scene is ParticleScene scene ? [.. SystemsOf(scene).Select(entry => entry.System)] : [];

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_systems")]
    private static extern ref List<(ParticleSystem System, Action? Finished)> SystemsOf(ParticleScene scene);

    /// <summary>The overlay hosts Presence draws exit ghosts into over <paramref name="visual"/>'s window.</summary>
    public static IEnumerable<Canvas> Ghosts(Visual visual) => OverlayLayer.GetOverlayLayer(visual)!.Children.OfType<Canvas>();

    /// <summary>Each exit ghost's delay, keyed by the item it stands in for.</summary>
    public static Dictionary<T, double> GhostDelays<T>(Visual page) where T : notnull =>
        Ghosts(page).SelectMany(host => host.GetVisualDescendants().OfType<Image>())
            .Where(ghost => ghost.DataContext is T).ToDictionary(ghost => (T)ghost.DataContext!, ghost => Assert.Single(Presto.GetAnimations(ghost)).Delay);

    /// <summary>The number a readout is showing.</summary>
    public static double Number(TextBlock text) => double.Parse(text.Text!, CultureInfo.InvariantCulture);

    /// <summary>Asserts <paramref name="block"/> shows <paramref name="text"/> unsplit, as a text recipe leaves it when it ends.</summary>
    public static void AssertPlain(TextBlock block, string text)
    {
        Assert.Equal(text, block.Text);
        Assert.True(block.Inlines is null or [], $"{block.Name} is still split");
    }

    public static IEnumerable<Border> Cards(Visual page) =>
        page.GetLogicalDescendants().OfType<Border>().Where(border => border.Classes.Contains("card"));

    /// <summary>The RGBA pixels of the last frame the window holding <paramref name="visual"/> rendered, with the row stride.</summary>
    public static (byte[] Pixels, int Stride) Capture(Visual visual)
    {
        var window = TopLevel.GetTopLevel(visual)!;
        if (HeadlessDrawing.Resume())
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using var frame = window.GetLastRenderedFrame() ?? throw new InvalidOperationException("The window has not rendered yet.");
        using var locked = frame.Lock();
        var pixels = new byte[locked.RowBytes * locked.Size.Height];
        Marshal.Copy(locked.Address, pixels, 0, pixels.Length);
        for (var i = 0; i < pixels.Length; i += 4)
            (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);
        return (pixels, locked.RowBytes);
    }

    /// <summary>The RGBA pixels of the last frame inside <paramref name="control"/>'s slot, row after row.</summary>
    public static byte[] Pixels(Control control, Window window)
    {
        var slot = Slot(control, window);
        Assert.True(slot.Bottom <= window.Height, $"{control.Name} lies below the window");
        return Crop(Capture(window), slot);
    }

    /// <summary>The pixels of a <see cref="Capture"/> inside <paramref name="box"/>, row after row.</summary>
    public static byte[] Crop((byte[] Pixels, int Stride) frame, Rect box)
    {
        var (left, width) = ((int)box.X * 4, (int)box.Width * 4);
        return [.. Enumerable.Range((int)box.Y, (int)box.Height).SelectMany(row => frame.Pixels.AsSpan((row * frame.Stride) + left, width).ToArray())];
    }

    /// <summary>The box <paramref name="color"/> fills in the last frame, in the window's coordinates, or null when nothing holds it.</summary>
    public static Rect? Extent(Visual visual, Color color)
    {
        var (pixels, stride) = Capture(visual);
        double left = int.MaxValue, top = int.MaxValue, right = -1, bottom = -1;
        for (var y = 0; y < pixels.Length / stride; y++)
        {
            for (var x = 0; (x * 4) + 3 < stride; x++)
            {
                var i = (y * stride) + (x * 4);
                if (pixels[i] != color.R || pixels[i + 1] != color.G || pixels[i + 2] != color.B)
                    continue;
                left = Math.Min(left, x);
                top = Math.Min(top, y);
                right = Math.Max(right, x + 1);
                bottom = Math.Max(bottom, y + 1);
            }
        }
        return right < 0 ? null : new Rect(left, top, right - left, bottom - top);
    }

    /// <summary>
    /// Paints a whole card one color, text included: subpixel glyph antialiasing writes a channel at a time, so a
    /// neighbor's text over its own background can land on another card's exact tint and widen its extent.
    /// </summary>
    public static void Flood(Border card, Color color)
    {
        var brush = new ImmutableSolidColorBrush(color);
        card.Background = brush;
        foreach (var text in card.GetLogicalDescendants().OfType<TextBlock>())
            text.Foreground = brush;
    }

    /// <summary>The color <see cref="Flood"/> painted <paramref name="card"/> with.</summary>
    public static Color CardColor(Border card) => ((ImmutableSolidColorBrush)card.Background!).Color;

    /// <summary>A color per card that no palette entry uses, so one card's pixels can be told from another's.</summary>
    public static Color Tint(int index) => Color.FromRgb(255, 0, (byte)(23 + (index * 53 % 197)));

    /// <summary>The box layout has given <paramref name="control"/>, in <paramref name="window"/>'s coordinates.</summary>
    public static Rect Slot(Control control, Visual window) =>
        new(control.TranslatePoint(default, window)!.Value, control.Bounds.Size);

    /// <summary>The center of <paramref name="control"/>, in <paramref name="window"/>'s coordinates.</summary>
    public static Point Center(Visual control, Visual window) =>
        control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;

    /// <summary>The animated transform of <paramref name="layer"/> along <paramref name="axis"/>, rounded so that a layer at rest reads as exactly 0.</summary>
    public static double At(Control layer, string axis = "X") => Math.Round(Convert.ToDouble(Presto.Get(layer, axis, withUnit: false)), 3);

    /// <summary>The WCAG relative luminance, 0 to 1.</summary>
    public static double Luminance(Color color)
    {
        return (.2126 * Linear(color.R)) + (.7152 * Linear(color.G)) + (.0722 * Linear(color.B));

        static double Linear(byte channel) => channel / 255d is var c && c <= .04045 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4);
    }

    /// <summary>The lowest WCAG contrast of <paramref name="ink"/>, the lighter color, with the captured pixels at <paramref name="places"/>.</summary>
    public static double Contrast(Color ink, byte[] pixels, int[] places) =>
        (Luminance(ink) + .05) / (places.Max(i => Luminance(PixelAt(pixels, i))) + .05);

    /// <summary>The color of the <paramref name="i"/>th pixel of a <see cref="Capture"/>.</summary>
    public static Color PixelAt(byte[] pixels, int i) => Color.FromRgb(pixels[i * 4], pixels[(i * 4) + 1], pixels[(i * 4) + 2]);

    /// <summary>A card's background stops inside its one pixel border, so a slot it fills is a few pixels wider than its pixels.</summary>
    public static bool Near(Rect box, Rect slot) =>
        Math.Abs(box.X - slot.X) <= 3 && Math.Abs(box.Y - slot.Y) <= 3 &&
        Math.Abs(box.Width - slot.Width) <= 4 && Math.Abs(box.Height - slot.Height) <= 4;

    /// <summary>The pixels of the last frame inside <paramref name="box"/> that hold something other than <paramref name="background"/>.</summary>
    public static int CountPixels(Visual visual, Rect box, Color background)
    {
        var (pixels, stride) = Capture(visual);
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
}
